using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// MonoBehaviour that stores water spline control points and manages the generated mesh.
/// Attach to a GameObject with MeshFilter and MeshRenderer (auto-added via RequireComponent).
/// Supports upstream/downstream connections to chain splines together.
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class WaterSplineData : MonoBehaviour
{
    [SerializeField]
    private List<WaterSplinePoint> splinePoints = new();

    [Header("Connected Splines")]
    [Tooltip("The spline that feeds into this one (water flows from upstream to here).")]
    public WaterSplineData upstream;

    [Tooltip("The spline that this one feeds into (water flows from here to downstream).")]
    public WaterSplineData downstream;

    public List<WaterSplinePoint> Points => splinePoints;
    public int PointCount => splinePoints.Count;

    /// <summary>
    /// Appends a control point at the end of the spline.
    /// </summary>
    public void AddPoint(WaterSplinePoint point)
    {
        splinePoints.Add(point);
    }

    /// <summary>
    /// Inserts a control point at the given index.
    /// </summary>
    public void InsertPoint(int index, WaterSplinePoint point)
    {
        index = Mathf.Clamp(index, 0, splinePoints.Count);
        splinePoints.Insert(index, point);
    }

    /// <summary>
    /// Removes the control point at the given index.
    /// </summary>
    public void RemovePoint(int index)
    {
        if (index >= 0 && index < splinePoints.Count)
            splinePoints.RemoveAt(index);
    }

    /// <summary>
    /// Removes all control points from the spline.
    /// </summary>
    public void ClearPoints()
    {
        splinePoints.Clear();
    }

    /// <summary>
    /// Applies a generated mesh and materials to this GameObject's MeshFilter and MeshRenderer.
    /// </summary>
    public void ApplyMesh(Mesh mesh, Material[] materials)
    {
        var meshFilter = GetComponent<MeshFilter>();
        var meshRenderer = GetComponent<MeshRenderer>();

        if (meshFilter.sharedMesh != null && meshFilter.sharedMesh != mesh)
            DestroyImmediate(meshFilter.sharedMesh);

        meshFilter.sharedMesh = mesh;
        meshRenderer.sharedMaterials = materials;
    }

    /// <summary>
    /// Computes a horizontal binormal vector perpendicular to the given tangent.
    /// Handles the edge case of nearly vertical tangents (waterfalls).
    /// </summary>
    public static Vector3 ComputeBinormal(Vector3 tangent)
    {
        if (Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) > 0.99f)
            return Vector3.Cross(tangent, Vector3.forward).normalized;
        return Vector3.Cross(tangent, Vector3.up).normalized;
    }

    private void OnDrawGizmosSelected()
    {
        if (splinePoints.Count == 0) return;

        for (int i = 0; i < splinePoints.Count; i++)
        {
            WaterSplinePoint pt = splinePoints[i];

            // Draw point sphere
            Gizmos.color = Color.cyan;
            Gizmos.DrawSphere(pt.position, 0.1f);

            // Draw connection to next point
            if (i < splinePoints.Count - 1)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(pt.position, splinePoints[i + 1].position);
            }

            // Draw width indicators
            Vector3 tangent = GetTangentAtIndex(i);
            Vector3 binormal = ComputeBinormal(tangent);

            Gizmos.color = Color.blue;
            Vector3 left = pt.position - binormal * pt.widthLeft;
            Vector3 right = pt.position + binormal * pt.widthRight;
            Gizmos.DrawLine(left, right);
        }

        // Draw upstream connection
        if (upstream != null && upstream.PointCount > 0)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(splinePoints[0].position,
                upstream.Points[upstream.PointCount - 1].position);
        }

        // Draw downstream connection
        if (downstream != null && downstream.PointCount > 0)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(splinePoints[splinePoints.Count - 1].position,
                downstream.Points[0].position);
        }
    }

    /// <summary>
    /// Gets the tangent direction at the given control point index.
    /// </summary>
    public Vector3 GetTangentAtIndex(int index)
    {
        if (splinePoints.Count < 2) return Vector3.forward;

        if (index < splinePoints.Count - 1)
            return (splinePoints[index + 1].position - splinePoints[index].position).normalized;

        return (splinePoints[index].position - splinePoints[index - 1].position).normalized;
    }
}
