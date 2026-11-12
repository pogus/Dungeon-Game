using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Camera-local water-volume fog. No global RenderSettings changes; dry cameras enqueue no pass.</summary>
public sealed class UnderwaterEffectV7 : FullScreenPassRendererFeature
{
    public static float DepthAt(Vector3 cameraPosition)
    {
        return SurfaceWaterVolume.Find(cameraPosition, out float surface) ? Mathf.Max(0, surface - cameraPosition.y) : 0;
    }
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        var camera = renderingData.cameraData.camera;
        if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
        float depth = DepthAt(camera.transform.position);
        if (depth <= 0 || !passMaterial) return;
        passMaterial.SetFloat("_V7UnderwaterWeight", Mathf.SmoothStep(0, 1, Mathf.Clamp01(depth / .18f)));
        passMaterial.SetFloat("_V7CameraDepth", depth);
        base.AddRenderPasses(renderer, ref renderingData);
    }
}
