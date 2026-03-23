using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Runtime manager that applies an ArtStylePreset to the scene.
/// Handles URP Volume color grading (saturation, contrast, temperature, LUT)
/// and iterates renderers to apply shader parameters via MaterialPropertyBlock
/// (avoiding unnecessary material instances).
///
/// Attach to a persistent GameObject in the scene.
/// Requires a URP Volume component on the same GameObject (auto-created if missing).
/// </summary>
[RequireComponent(typeof(Volume))]
public class ArtStyleManager : MonoBehaviour
{
    private const string LOG_PREFIX = "[ArtStyleManager]";

    // ── Configuration ─────────────────────────────────────────────────────────
    [Header("Active Preset")]
    [Tooltip("The art style preset currently applied to the scene.")]
    [SerializeField] private ArtStylePreset activePreset;

    [Header("Behavior")]
    [Tooltip("If true, uses MaterialPropertyBlock to override shader params without instancing materials.")]
    [SerializeField] private bool usePropertyBlocks = true;

    [Tooltip("If true, automatically applies the preset on Start.")]
    [SerializeField] private bool applyOnStart = true;

    [Tooltip("Layer mask for renderers to affect. Use Everything for all.")]
    [SerializeField] private LayerMask affectedLayers = ~0;

    [Header("Shader Filter")]
    [Tooltip("Only renderers using shaders containing these names will be affected. Empty = affect all.")]
    [SerializeField] private string[] targetShaderNames = new string[] { "Reliquary/UnifiedToon" };

    // ── Internal State ────────────────────────────────────────────────────────
    private Volume volume;
    private VolumeProfile managedProfile;
    private ColorAdjustments colorAdjustments;
    private WhiteBalance whiteBalance;
    private Tonemapping tonemapping;
    private ColorLookup colorLookup;

    private MaterialPropertyBlock propertyBlock;
    private readonly List<Renderer> cachedRenderers = new List<Renderer>();

    /// <summary>
    /// The currently active preset. Setting this applies the preset immediately.
    /// </summary>
    public ArtStylePreset ActivePreset
    {
        get => activePreset;
        set
        {
            activePreset = value;
            ApplyPreset();
        }
    }

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    private void Awake()
    {
        propertyBlock = new MaterialPropertyBlock();
        InitializeVolume();
    }

    private void Start()
    {
        if (applyOnStart && activePreset != null)
        {
            ApplyPreset();
        }
    }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Applies the current activePreset to the scene.
    /// Updates Volume overrides and iterates all renderers.
    /// </summary>
    public void ApplyPreset()
    {
        if (activePreset == null)
        {
            Debug.LogWarning($"{LOG_PREFIX} No active preset assigned.");
            return;
        }

        ApplyVolumeSettings();
        ApplyScreenOutlineSettings();
        ApplyToRenderers();

        Debug.Log($"{LOG_PREFIX} Applied preset '{activePreset.displayName}' to {cachedRenderers.Count} renderers.");
    }

    /// <summary>
    /// Applies a specific preset, replacing the current one.
    /// </summary>
    public void ApplyPreset(ArtStylePreset preset)
    {
        ActivePreset = preset;
    }

    /// <summary>
    /// Refreshes renderer list and re-applies current preset.
    /// Call after spawning new objects at runtime.
    /// </summary>
    public void RefreshRenderers()
    {
        ApplyToRenderers();
    }

    /// <summary>
    /// Clears all Volume overrides and property blocks, restoring default look.
    /// </summary>
    public void ClearStyle()
    {
        ClearVolumeOverrides();
        ClearPropertyBlocks();
        ScreenSpaceOutlineFeature.RuntimeOverride = null;
        Debug.Log($"{LOG_PREFIX} Cleared all style overrides.");
    }

    // ── Screen-Space Outline ──────────────────────────────────────────────────

    /// <summary>
    /// Pushes preset outline settings to the ScreenSpaceOutlineFeature via static override.
    /// </summary>
    private void ApplyScreenOutlineSettings()
    {
        if (activePreset == null) return;

        if (activePreset.enableScreenOutline)
        {
            ScreenSpaceOutlineFeature.RuntimeOverride = new ScreenSpaceOutlineFeature.OutlineSettings
            {
                outlineColor = activePreset.screenOutlineColor,
                outlineWidth = activePreset.screenOutlineWidth,
                depthThreshold = activePreset.screenOutlineDepthThreshold,
                normalThreshold = activePreset.screenOutlineNormalThreshold,
                depthMultiplier = activePreset.screenOutlineDepthMultiplier
            };
        }
        else
        {
            // Disable by making outline fully transparent
            ScreenSpaceOutlineFeature.RuntimeOverride = new ScreenSpaceOutlineFeature.OutlineSettings
            {
                outlineColor = Color.clear,
                outlineWidth = 0f,
                depthThreshold = 999f,
                normalThreshold = 999f,
                depthMultiplier = 0f
            };
        }
    }

    // ── Volume Setup ──────────────────────────────────────────────────────────

    private void InitializeVolume()
    {
        volume = GetComponent<Volume>();
        if (volume == null)
        {
            volume = gameObject.AddComponent<Volume>();
        }

        volume.isGlobal = true;
        volume.priority = 100f;

        // Create a runtime profile so we don't modify asset profiles
        managedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        managedProfile.name = "ArtStyleManager_RuntimeProfile";
        volume.profile = managedProfile;

        // Add overrides
        colorAdjustments = managedProfile.Add<ColorAdjustments>(overrides: false);
        whiteBalance = managedProfile.Add<WhiteBalance>(overrides: false);
        tonemapping = managedProfile.Add<Tonemapping>(overrides: false);
        colorLookup = managedProfile.Add<ColorLookup>(overrides: false);
    }

    // ── Volume Application ────────────────────────────────────────────────────

    private void ApplyVolumeSettings()
    {
        if (activePreset == null || managedProfile == null) return;

        // Color Adjustments
        colorAdjustments.active = true;
        colorAdjustments.saturation.overrideState = true;
        colorAdjustments.saturation.value = activePreset.saturation;
        colorAdjustments.contrast.overrideState = true;
        colorAdjustments.contrast.value = activePreset.contrast;
        colorAdjustments.postExposure.overrideState = true;
        colorAdjustments.postExposure.value = activePreset.postExposure;
        colorAdjustments.hueShift.overrideState = true;
        colorAdjustments.hueShift.value = activePreset.hueShift;
        colorAdjustments.colorFilter.overrideState = true;
        colorAdjustments.colorFilter.value = activePreset.colorFilter;

        // White Balance
        whiteBalance.active = true;
        whiteBalance.temperature.overrideState = true;
        whiteBalance.temperature.value = activePreset.temperature;
        whiteBalance.tint.overrideState = true;
        whiteBalance.tint.value = activePreset.tint;

        // Tonemapping
        tonemapping.active = true;
        tonemapping.mode.overrideState = true;
        tonemapping.mode.value = (TonemappingMode)(int)activePreset.tonemapping;

        // Color Lookup (LUT)
        if (activePreset.lutTexture != null)
        {
            colorLookup.active = true;
            colorLookup.texture.overrideState = true;
            colorLookup.texture.value = activePreset.lutTexture;
            colorLookup.contribution.overrideState = true;
            colorLookup.contribution.value = activePreset.lutContribution;
        }
        else
        {
            colorLookup.active = false;
            colorLookup.texture.overrideState = false;
            colorLookup.contribution.overrideState = false;
        }
    }

    private void ClearVolumeOverrides()
    {
        if (colorAdjustments != null) colorAdjustments.active = false;
        if (whiteBalance != null) whiteBalance.active = false;
        if (tonemapping != null) tonemapping.active = false;
        if (colorLookup != null) colorLookup.active = false;
    }

    // ── Renderer Application ──────────────────────────────────────────────────

    private void ApplyToRenderers()
    {
        if (activePreset == null) return;

        GatherRenderers();

        foreach (Renderer renderer in cachedRenderers)
        {
            if (renderer == null) continue;

            if (usePropertyBlocks)
            {
                ApplyWithPropertyBlock(renderer);
            }
            else
            {
                ApplyDirectToMaterials(renderer);
            }
        }
    }

    private void GatherRenderers()
    {
        cachedRenderers.Clear();

        Renderer[] allRenderers = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        foreach (Renderer renderer in allRenderers)
        {
            if (renderer == null) continue;

            // Layer filter
            if ((affectedLayers.value & (1 << renderer.gameObject.layer)) == 0)
                continue;

            // Shader filter
            if (!IsTargetShader(renderer))
                continue;

            cachedRenderers.Add(renderer);
        }
    }

    private bool IsTargetShader(Renderer renderer)
    {
        if (targetShaderNames == null || targetShaderNames.Length == 0)
            return true;

        Material[] mats = renderer.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null) continue;

            string shaderName = mats[i].shader.name;
            for (int j = 0; j < targetShaderNames.Length; j++)
            {
                if (shaderName.Contains(targetShaderNames[j]))
                    return true;
            }
        }

        return false;
    }

    private void ApplyWithPropertyBlock(Renderer renderer)
    {
        renderer.GetPropertyBlock(propertyBlock);
        activePreset.ApplyToPropertyBlock(propertyBlock);
        renderer.SetPropertyBlock(propertyBlock);
    }

    private void ApplyDirectToMaterials(Renderer renderer)
    {
        Material[] mats = renderer.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null) continue;
            activePreset.ApplyShaderParams(mats[i]);
        }
    }

    private void ClearPropertyBlocks()
    {
        GatherRenderers();
        MaterialPropertyBlock emptyBlock = new MaterialPropertyBlock();
        foreach (Renderer renderer in cachedRenderers)
        {
            if (renderer != null)
                renderer.SetPropertyBlock(emptyBlock);
        }
    }

    // ── Cleanup ───────────────────────────────────────────────────────────────

    private void OnDestroy()
    {
        if (managedProfile != null)
        {
            Destroy(managedProfile);
        }
    }
}
