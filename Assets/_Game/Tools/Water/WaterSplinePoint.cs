using UnityEngine;

/// <summary>
/// Represents a single control point on a water spline.
/// Each point has independent left/right width for filling irregular shapes like dams,
/// and a waterHeight that lifts the surface above the painted ground position.
/// </summary>
[System.Serializable]
public class WaterSplinePoint
{
    public Vector3 position;
    public Vector3 normal = Vector3.up;
    public float widthLeft = 1f;
    public float widthRight = 1f;
    [Tooltip("How high above the ground position the water surface sits.")]
    public float waterHeight = 0.3f;

    public WaterSplinePoint() { }

    /// <summary>
    /// Creates a new spline point with the given parameters.
    /// </summary>
    public WaterSplinePoint(Vector3 position, Vector3 normal, float widthLeft, float widthRight, float waterHeight)
    {
        this.position = position;
        this.normal = normal;
        this.widthLeft = widthLeft;
        this.widthRight = widthRight;
        this.waterHeight = waterHeight;
    }

    /// <summary>
    /// Total width of the water at this point.
    /// </summary>
    public float TotalWidth => widthLeft + widthRight;
}
