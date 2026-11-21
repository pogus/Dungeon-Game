using System.Collections.Generic;
using UnityEngine;

/// <summary>Surface swimming uses the actual river triangles, including its sloping water level.</summary>
[ExecuteAlways]
public sealed class SurfaceWaterVolume : MonoBehaviour
{
    public MeshFilter surface;
    [Tooltip("Downstream path for a waterfall. Leave empty for ordinary swimming water.")]
    public WaterSplineData waterfallFlow;
    const float WaterfallDepth = 4f;
    public static readonly HashSet<SurfaceWaterVolume> Active = new HashSet<SurfaceWaterVolume>();
    readonly Dictionary<Vector2Int, List<int>> cells = new Dictionary<Vector2Int, List<int>>();
    Vector3[] vertices;
    int[] triangles;
    const float CellSize = 4f;
    void OnEnable() { Active.Add(this); Rebuild(); }
    void OnDisable() { Active.Remove(this); }
    static Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / CellSize), Mathf.FloorToInt(p.z / CellSize));
    public void Rebuild()
    {
        cells.Clear();
        if (!surface || !surface.sharedMesh) return;
        vertices = surface.sharedMesh.vertices;
        // The waterfall mesh assigns whole stretches of its surface to the foam material.
        triangles = surface.sharedMesh.triangles;
        for (int i = 0; i < vertices.Length; i++) vertices[i] = surface.transform.TransformPoint(vertices[i]);
        for (int i = 0; i < triangles.Length; i += 3)
        {
            var a = vertices[triangles[i]]; var b = vertices[triangles[i + 1]]; var c = vertices[triangles[i + 2]];
            // The shader mesh includes vertical bank skirts. Only the flowing sheet defines water depth.
            if (waterfallFlow && Mathf.Abs(Vector3.Cross(b - a, c - a).normalized.y) < .05f) continue;
            var min = Cell(Vector3.Min(a, Vector3.Min(b, c))); var max = Cell(Vector3.Max(a, Vector3.Max(b, c)));
            for (int x = min.x; x <= max.x; x++) for (int z = min.y; z <= max.y; z++)
            {
                var key = new Vector2Int(x, z);
                if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<int>();
                list.Add(i);
            }
        }
    }
    public bool Sample(Vector3 p, out float height)
    {
        height = float.NegativeInfinity;
        if (!cells.TryGetValue(Cell(p), out var list)) return false;
        foreach (int i in list)
        {
            var a = vertices[triangles[i]]; var b = vertices[triangles[i + 1]]; var c = vertices[triangles[i + 2]];
            float den = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(den) < .000001f) continue;
            float u = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / den;
            float v = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / den;
            if (u < -.0001f || v < -.0001f || u + v > 1.0001f) continue;
            float candidate = u * a.y + v * b.y + (1f - u - v) * c.y;
            if (waterfallFlow && (candidate - p.y > WaterfallDepth || p.y - candidate > .25f)) continue;
            height = Mathf.Max(height, candidate);
        }
        return !float.IsNegativeInfinity(height);
    }
    public static bool Find(Vector3 p, out float height)
    {
        height = float.NegativeInfinity;
        foreach (var volume in Active)
            if (!volume.waterfallFlow && volume.Sample(p, out float h)) height = Mathf.Max(height, h);
        return !float.IsNegativeInfinity(height);
    }

    public static bool FindWaterfall(Vector3 p, out float height, out Vector3 downhill)
    {
        height = float.NegativeInfinity;
        downhill = Vector3.zero;
        foreach (var volume in Active)
        {
            if (!volume.waterfallFlow || !volume.Sample(p, out float h) || h <= height) continue;
            height = h;
            downhill = volume.DownstreamAt(p);
        }
        return !float.IsNegativeInfinity(height);
    }

    Vector3 DownstreamAt(Vector3 p)
    {
        var points = waterfallFlow.Points;
        float nearest = float.PositiveInfinity;
        Vector3 direction = Vector3.zero;
        for (int i = 1; i < points.Count; i++)
        {
            Vector3 start = points[i - 1].position;
            Vector3 step = points[i].position - start;
            step.y = 0f;
            if (step.sqrMagnitude < .0001f) continue;
            Vector3 offset = p - start;
            offset.y = 0f;
            float t = Mathf.Clamp01(Vector3.Dot(offset, step) / step.sqrMagnitude);
            float distance = (offset - step * t).sqrMagnitude;
            if (distance >= nearest) continue;
            nearest = distance;
            direction = step.normalized;
        }
        return direction;
    }
}
