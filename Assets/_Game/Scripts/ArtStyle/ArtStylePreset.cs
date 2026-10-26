using UnityEngine;

/// <summary>
/// Defines a complete art style configuration including global color grading
/// (applied via URP Volume) and per-material shader parameters.
/// Create instances via Assets > Create > Reliquary > Art Style Preset.
/// </summary>
[CreateAssetMenu(fileName = "NewArtStylePreset", menuName = "Reliquary/Art Style Preset", order = 100)]
public class ArtStylePreset : ScriptableObject
{
    // ── Identity ──────────────────────────────────────────────────────────────
    [Header("Preset Identity")]
    [Tooltip("Display name shown in editor tools and runtime UI.")]
    public string displayName = "New Style";

    [TextArea(2, 4)]
    [Tooltip("Optional description of this style's visual intent.")]
    public string description = "";

    // ── Global Color Grading (applied via URP Volume) ─────────────────────────
    [Header("Global Color Grading")]
    [Range(-100f, 100f)]
    [Tooltip("Color saturation adjustment. 0 = no change, -100 = grayscale, 100 = vivid.")]
    public float saturation = 0f;

    [Range(-100f, 100f)]
    [Tooltip("Contrast adjustment. 0 = no change.")]
    public float contrast = 0f;

    [Range(-100f, 100f)]
    [Tooltip("White balance temperature shift. Negative = cool/blue, Positive = warm/yellow.")]
    public float temperature = 0f;

    [Range(-100f, 100f)]
    [Tooltip("White balance tint shift. Negative = green, Positive = magenta.")]
    public float tint = 0f;

    [Range(-5f, 5f)]
    [Tooltip("Post-exposure adjustment in EV stops.")]
    public float postExposure = 0f;

    [Range(-180f, 180f)]
    [Tooltip("Hue rotation in degrees.")]
    public float hueShift = 0f;

    [Tooltip("Global color filter applied to the final image.")]
    public Color colorFilter = Color.white;

    // ── LUT (Color Lookup Table) ──────────────────────────────────────────────
    [Header("LUT (Color Lookup)")]
    [Tooltip("Optional LUT texture for cinematic color grading. Must be a valid strip LUT.")]
    public Texture lutTexture;

    [Range(0f, 1f)]
    [Tooltip("Blend contribution of the LUT. 0 = no LUT, 1 = full LUT.")]
    public float lutContribution = 1f;

    // ── Tonemapping ───────────────────────────────────────────────────────────
    [Header("Tonemapping")]
    [Tooltip("Tonemapping mode. None = linear, ACES = filmic, Neutral = balanced.")]
    public TonemappingPresetMode tonemapping = TonemappingPresetMode.Neutral;

    // ── Shader Parameters (per-material via UnifiedToon) ──────────────────────
    [Header("Shader — Shading")]
    [Tooltip("0 = Realistic (smooth), 1 = Toon (cel-shaded), 2 = Flat (unlit).")]
    [Range(0f, 2f)]
    public float shadingMode = 1f;

    [Range(1, 8)]
    [Tooltip("Number of discrete lighting bands for cel-shading.")]
    public int celBands = 3;

    [Range(0f, 1f)]
    [Tooltip("How dark shadows appear. 0 = pitch black, 1 = fully lit.")]
    public float shadowIntensity = 0.4f;

    [Range(0.001f, 0.5f)]
    [Tooltip("Edge sharpness between cel-shading bands. Lower = sharper.")]
    public float shadowSharpness = 0.02f;

    [Range(1f, 3f)]
    [Tooltip("Color saturation boost in shader. 1 = original, 3 = very vivid.")]
    public float colorBoost = 1.5f;

    [Range(0f, 32f)]
    [Tooltip("Posterize color steps. 0 = off, 4 = extreme cartoon, 8 = moderate, 16+ = subtle.")]
    public float posterizeSteps = 0f;

    [Range(0f, 1f)]
    [Tooltip("Flatten textures toward the base color. 0 = original texture, 1 = completely flat/unified.")]
    public float textureFlatten = 0f;

    // ── Shader Parameters — Rim Light ─────────────────────────────────────────
    [Header("Shader — Rim Light")]
    [Range(0.1f, 8f)]
    [Tooltip("Controls rim light tightness. Higher = thinner edge highlight.")]
    public float rimPower = 3f;

    [Range(0f, 1f)]
    [Tooltip("Brightness of rim lighting effect. 0 = off.")]
    public float rimIntensity = 0.3f;

    [Tooltip("Color of the rim light effect.")]
    public Color rimColor = Color.white;

    // ── Screen-Space Outline (applied via ScreenSpaceOutlineFeature) ──────────
    [Header("Screen-Space Outline")]
    [Tooltip("Enable screen-space edge detection outline. Requires ScreenSpaceOutlineFeature on the URP Renderer.")]
    public bool enableScreenOutline = true;

    [Range(0.5f, 5f)]
    [Tooltip("Width of the outline in pixels.")]
    public float screenOutlineWidth = 1f;

    [Tooltip("Color and opacity of the screen-space outline.")]
    public Color screenOutlineColor = new Color(0.1f, 0.1f, 0.1f, 1f);

    [Range(0.0001f, 2f)]
    [Tooltip("Depth edge threshold. Lower = more depth-based edges.")]
    public float screenOutlineDepthThreshold = 0.2f;

    [Range(0.0001f, 1.5f)]
    [Tooltip("Normal edge threshold. Lower = more normal-based edges.")]
    public float screenOutlineNormalThreshold = 0.4f;

    [Range(0.1f, 10f)]
    [Tooltip("Multiplier for depth edge sensitivity.")]
    public float screenOutlineDepthMultiplier = 1f;

    // ── Per-Object Outline (legacy, for special cases) ────────────────────────
    [Header("Per-Object Outline (Legacy)")]
    [Tooltip("Per-object inverted-hull outline. Only use for organic/round meshes.")]
    public bool enableObjectOutline = false;

    // ── Shader Parameters — Surface Override ──────────────────────────────────
    [Header("Shader — Surface Override")]
    [Tooltip("If true, overrides smoothness and metallic on all affected materials.")]
    public bool overrideSurface = false;

    [Range(0f, 1f)]
    public float smoothnessOverride = 0.5f;

    [Range(0f, 1f)]
    public float metallicOverride = 0f;

    // ── Shader Parameters — Emission ──────────────────────────────────────────
    [Header("Shader — Emission")]
    public bool enableEmission = false;

    [ColorUsage(false, true)]
    public Color emissionColor = Color.black;

    // ── Extension Data ────────────────────────────────────────────────────────
    [Header("Extensibility")]
    [Tooltip("Additional float parameters for custom shader features. Key = property name.")]
    public ArtStyleExtraFloat[] extraFloats = new ArtStyleExtraFloat[0];

    [Tooltip("Additional color parameters for custom shader features. Key = property name.")]
    public ArtStyleExtraColor[] extraColors = new ArtStyleExtraColor[0];

    /// <summary>
    /// Applies all shader-related parameters from this preset to the given material.
    /// Does NOT modify the material's shader assignment.
    /// </summary>
    public void ApplyShaderParams(Material mat)
    {
        if (mat == null) return;

        SetFloatSafe(mat, "_ShadingMode", shadingMode);
        SetFloatSafe(mat, "_CelBands", celBands);
        SetFloatSafe(mat, "_ShadowIntensity", shadowIntensity);
        SetFloatSafe(mat, "_ShadowSharpness", shadowSharpness);
        SetFloatSafe(mat, "_ColorBoost", colorBoost);
        SetFloatSafe(mat, "_Posterize", posterizeSteps);
        SetFloatSafe(mat, "_TextureFlatten", textureFlatten);
        SetFloatSafe(mat, "_RimPower", rimPower);
        SetFloatSafe(mat, "_RimIntensity", rimIntensity);

        if (mat.HasProperty("_RimColor"))
            mat.SetColor("_RimColor", rimColor);

        if (enableObjectOutline)
        {
            SetFloatSafe(mat, "_OutlineEnabled", 1f);
            SetFloatSafe(mat, "_OutlineWidth", screenOutlineWidth * 0.02f);
            if (mat.HasProperty("_OutlineColor"))
                mat.SetColor("_OutlineColor", screenOutlineColor);
            mat.EnableKeyword("_OUTLINE_ON");
        }
        else
        {
            SetFloatSafe(mat, "_OutlineEnabled", 0f);
            SetFloatSafe(mat, "_OutlineWidth", 0f);
            mat.DisableKeyword("_OUTLINE_ON");
        }

        if (overrideSurface)
        {
            SetFloatSafe(mat, "_Smoothness", smoothnessOverride);
            SetFloatSafe(mat, "_Metallic", metallicOverride);
        }

        if (enableEmission)
        {
            mat.EnableKeyword("_EMISSION");
            SetFloatSafe(mat, "_EmissionEnabled", 1f);
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", emissionColor);
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            SetFloatSafe(mat, "_EmissionEnabled", 0f);
        }

        foreach (ArtStyleExtraFloat extra in extraFloats)
        {
            SetFloatSafe(mat, extra.propertyName, extra.value);
        }

        foreach (ArtStyleExtraColor extra in extraColors)
        {
            if (mat.HasProperty(extra.propertyName))
                mat.SetColor(extra.propertyName, extra.value);
        }
    }

    /// <summary>
    /// Applies shader parameters to a MaterialPropertyBlock (avoids instancing shared materials).
    /// </summary>
    public void ApplyToPropertyBlock(MaterialPropertyBlock block)
    {
        if (block == null) return;

        block.SetFloat("_ShadingMode", shadingMode);
        block.SetFloat("_CelBands", celBands);
        block.SetFloat("_ShadowIntensity", shadowIntensity);
        block.SetFloat("_ShadowSharpness", shadowSharpness);
        block.SetFloat("_ColorBoost", colorBoost);
        block.SetFloat("_Posterize", posterizeSteps);
        block.SetFloat("_TextureFlatten", textureFlatten);
        block.SetFloat("_RimPower", rimPower);
        block.SetFloat("_RimIntensity", rimIntensity);
        block.SetColor("_RimColor", rimColor);
        block.SetFloat("_OutlineEnabled", enableObjectOutline ? 1f : 0f);
        block.SetFloat("_OutlineWidth", enableObjectOutline ? screenOutlineWidth * 0.02f : 0f);
        block.SetColor("_OutlineColor", screenOutlineColor);

        if (overrideSurface)
        {
            block.SetFloat("_Smoothness", smoothnessOverride);
            block.SetFloat("_Metallic", metallicOverride);
        }
    }

    private static void SetFloatSafe(Material mat, string property, float value)
    {
        if (mat.HasProperty(property))
            mat.SetFloat(property, value);
    }
}

/// <summary>
/// Tonemapping modes matching URP's TonemappingMode enum names.
/// </summary>
public enum TonemappingPresetMode
{
    None = 0,
    Neutral = 1,
    ACES = 2
}

/// <summary>
/// Serializable key-value pair for extensible float shader parameters.
/// </summary>
[System.Serializable]
public struct ArtStyleExtraFloat
{
    [Tooltip("Shader property name (e.g. '_CustomParam').")]
    public string propertyName;
    public float value;
}

/// <summary>
/// Serializable key-value pair for extensible color shader parameters.
/// </summary>
[System.Serializable]
public struct ArtStyleExtraColor
{
    [Tooltip("Shader property name (e.g. '_CustomColor').")]
    public string propertyName;
    public Color value;
}
