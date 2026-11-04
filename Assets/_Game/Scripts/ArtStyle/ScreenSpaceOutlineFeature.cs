using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using static UnityEngine.Rendering.RenderGraphModule.Util.RenderGraphUtils;

/// <summary>
/// URP Renderer Feature that applies screen-space edge detection outlines
/// using depth and normal buffers. Works consistently on ALL geometry
/// regardless of mesh shape (unlike inverted-hull per-object outlines).
///
/// Setup: Add this feature to your URP Renderer asset via
/// Inspector > Add Renderer Feature > Screen Space Outline.
///
/// The ArtStyleManager can override settings at runtime via the static RuntimeOverride property.
/// </summary>
public class ScreenSpaceOutlineFeature : ScriptableRendererFeature
{
    private const string SHADER_NAME = "Hidden/Reliquary/ScreenSpaceOutline";

    [System.Serializable]
    public class OutlineSettings
    {
        [Tooltip("When in the render pipeline to apply the outline.")]
        public RenderPassEvent renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;

        [Tooltip("Color of the outline. Alpha controls opacity.")]
        public Color outlineColor = new Color(0.1f, 0.1f, 0.1f, 1f);

        [Range(0.5f, 5f)]
        [Tooltip("Width of the edge detection kernel in pixels.")]
        public float outlineWidth = 1f;

        [Range(0.0001f, 2f)]
        [Tooltip("Minimum depth difference to produce an edge. Lower = more edges.")]
        public float depthThreshold = 0.2f;

        [Range(0.0001f, 1.5f)]
        [Tooltip("Minimum normal difference to produce an edge. Lower = more edges.")]
        public float normalThreshold = 0.4f;

        [Range(0.1f, 10f)]
        [Tooltip("Multiplier for depth edge intensity before thresholding.")]
        public float depthMultiplier = 1f;
    }

    [Header("Default Settings")]
    [Tooltip("Settings used when no ArtStyleManager is overriding at runtime.")]
    public OutlineSettings settings = new OutlineSettings();

    [Tooltip("Optional versioned shader; unset keeps the original outline implementation.")]
    public Shader shaderOverride;

    /// <summary>
    /// Static override set by ArtStyleManager at runtime.
    /// When non-null, these settings are used instead of the feature's own settings.
    /// Set to null to revert to default feature settings.
    /// </summary>
    public static OutlineSettings RuntimeOverride { get; set; }

    private ScreenSpaceOutlinePass outlinePass;
    private Material outlineMaterial;

    private static readonly int PROP_OUTLINE_COLOR = Shader.PropertyToID("_OutlineColor");
    private static readonly int PROP_OUTLINE_WIDTH = Shader.PropertyToID("_OutlineWidth");
    private static readonly int PROP_DEPTH_THRESHOLD = Shader.PropertyToID("_DepthThreshold");
    private static readonly int PROP_NORMAL_THRESHOLD = Shader.PropertyToID("_NormalThreshold");
    private static readonly int PROP_DEPTH_MULTIPLIER = Shader.PropertyToID("_DepthMultiplier");

    /// <summary>
    /// Creates the outline material and render pass.
    /// </summary>
    public override void Create()
    {
        Shader shader = shaderOverride != null ? shaderOverride : Shader.Find(SHADER_NAME);
        if (shader == null || !shader.isSupported)
        {
            Debug.LogWarning($"[ScreenSpaceOutline] Shader '{SHADER_NAME}' not found or not supported.");
            return;
        }

        CoreUtils.Destroy(outlineMaterial);
        outlineMaterial = CoreUtils.CreateEngineMaterial(shader);
        outlinePass = new ScreenSpaceOutlinePass(outlineMaterial);
    }

    /// <summary>
    /// Enqueues the outline pass with active settings.
    /// </summary>
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (outlineMaterial == null || outlinePass == null) return;
        if (renderingData.cameraData.cameraType == CameraType.Preview ||
            renderingData.cameraData.cameraType == CameraType.Reflection)
            return;

        OutlineSettings activeSettings = RuntimeOverride ?? settings;

        // Push settings to material
        outlineMaterial.SetColor(PROP_OUTLINE_COLOR, activeSettings.outlineColor);
        outlineMaterial.SetFloat(PROP_OUTLINE_WIDTH, activeSettings.outlineWidth);
        outlineMaterial.SetFloat(PROP_DEPTH_THRESHOLD, activeSettings.depthThreshold);
        outlineMaterial.SetFloat(PROP_NORMAL_THRESHOLD, activeSettings.normalThreshold);
        outlineMaterial.SetFloat(PROP_DEPTH_MULTIPLIER, activeSettings.depthMultiplier);

        outlinePass.renderPassEvent = activeSettings.renderPassEvent;
        outlinePass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);

        renderer.EnqueuePass(outlinePass);
    }

    /// <summary>
    /// Cleans up the material on dispose.
    /// </summary>
    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(outlineMaterial);
    }

    // ── Render Pass (RenderGraph API for URP 17 / Unity 6) ────────────────────

    private class ScreenSpaceOutlinePass : ScriptableRenderPass
    {
        private readonly Material material;
        private static readonly MaterialPropertyBlock sharedPropertyBlock = new MaterialPropertyBlock();

        public ScreenSpaceOutlinePass(Material material)
        {
            this.material = material;
            profilingSampler = new ProfilingSampler("ScreenSpaceOutline");
        }

        /// <summary>
        /// Records the outline pass using URP 17's Render Graph API.
        /// Copies the active color, then blits it back through the edge detection shader.
        /// </summary>
        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null) return;

            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

            if (!resourceData.cameraColor.IsValid()) return;

            // Step 1: Copy active color to a temporary texture (so we can read from it)
            TextureDesc targetDesc = renderGraph.GetTextureDesc(resourceData.cameraColor);
            targetDesc.name = "_SSOutlineTemp";
            targetDesc.clearBuffer = false;

            TextureHandle copiedColor = renderGraph.CreateTexture(targetDesc);
            renderGraph.AddBlitPass(resourceData.activeColorTexture, copiedColor, Vector2.one, Vector2.zero, passName: "SS Outline Copy Color");

            // Step 2: Blit copied color back through outline shader into active color
            TextureHandle destination = resourceData.activeColorTexture;

            using (var builder = renderGraph.AddRasterRenderPass<OutlinePassData>("SS Outline Apply", out var passData, profilingSampler))
            {
                passData.material = material;
                passData.inputTexture = copiedColor;
                // Compute texel size from camera target descriptor
                passData.texelSize = new Vector4(
                    1f / Mathf.Max(targetDesc.width, 1),
                    1f / Mathf.Max(targetDesc.height, 1),
                    targetDesc.width,
                    targetDesc.height
                );

                builder.UseTexture(copiedColor, AccessFlags.Read);

                // Request depth and normals textures
                if (resourceData.cameraDepthTexture.IsValid())
                    builder.UseTexture(resourceData.cameraDepthTexture);

                if (resourceData.cameraNormalsTexture.IsValid())
                    builder.UseTexture(resourceData.cameraNormalsTexture);

                builder.SetRenderAttachment(destination, 0, AccessFlags.Write);

                builder.SetRenderFunc(static (OutlinePassData data, RasterGraphContext rgContext) =>
                {
                    sharedPropertyBlock.Clear();
                    sharedPropertyBlock.SetTexture(Shader.PropertyToID("_BlitTexture"), data.inputTexture);
                    sharedPropertyBlock.SetVector(Shader.PropertyToID("_BlitScaleBias"), new Vector4(1, 1, 0, 0));
                    sharedPropertyBlock.SetVector(Shader.PropertyToID("_TexelSize"), data.texelSize);

                    rgContext.cmd.DrawProcedural(Matrix4x4.identity, data.material, 0, MeshTopology.Triangles, 3, 1, sharedPropertyBlock);
                });
            }
        }

        private class OutlinePassData
        {
            internal Material material;
            internal TextureHandle inputTexture;
            internal Vector4 texelSize;
        }
    }
}

