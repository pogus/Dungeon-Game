using UnityEngine;

/// <summary>
/// Configurable settings for the Water Painter tool.
/// Controls mesh generation, slope detection, materials, and painting behaviour.
/// </summary>
[CreateAssetMenu(fileName = "Water Tool Settings", menuName = "Utility/WaterToolSettings")]
public class SO_WaterToolSettings : ScriptableObject
{
    [Header("Default Point Settings")]
    [Tooltip("Default width on the left side of the spline when placing new points.")]
    public float defaultWidthLeft = 1f;

    [Tooltip("Default width on the right side of the spline when placing new points.")]
    public float defaultWidthRight = 1f;

    [Tooltip("How high above the painted ground level the water surface sits.")]
    public float defaultWaterHeight = 0.3f;

    [Header("Mesh Generation")]
    [Range(4, 40)]
    [Tooltip("Number of interpolation steps between control points. Higher = smoother curves.")]
    public int subdivisions = 16;

    [Header("Slope Detection")]
    [Range(10f, 70f)]
    [Tooltip("Slope angle in degrees above which water is classified as a waterfall.")]
    public float waterfallSlopeThreshold = 40f;

    [Range(5f, 30f)]
    [Tooltip("Width of the transition zone in degrees where foam appears between flat water and waterfall.")]
    public float foamTransitionRange = 15f;

    [Header("UV Settings")]
    [Tooltip("UV tiling across the width of the water ribbon.")]
    public float uvTilingX = 1f;

    [Tooltip("UV tiling along the flow direction of the water.")]
    public float uvTilingY = 0.4f;

    [Header("Painting")]
    [Tooltip("Layer mask for raycasting when painting spline points.")]
    public LayerMask hitMask = 1;

    [Header("Materials")]
    [Tooltip("Material used for steep waterfall sections.")]
    public Material waterfallMaterial;

    [Tooltip("Material used for flat/calm water sections.")]
    public Material flatWaterMaterial;

    [Tooltip("Material used for foam transition zones between waterfall and flat water.")]
    public Material foamMaterial;
}
