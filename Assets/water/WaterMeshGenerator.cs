using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates a volumetric water mesh from spline control points.
/// Creates an elevated top surface plus side walls so water fills channels properly.
/// UVs are oriented so V runs along the flow direction for correct shader scrolling.
/// Produces 3 submeshes by slope: waterfall (0), flat water (1), foam transition (2).
/// </summary>
public static class WaterMeshGenerator
{
    private struct InterpolatedPoint
    {
        public Vector3 position;
        public Vector3 normal;
        public float widthLeft;
        public float widthRight;
        public float waterHeight;
    }

    /// <summary>
    /// Generates a volumetric water mesh with top surface and side walls.
    /// </summary>
    public static Mesh Generate(List<WaterSplinePoint> controlPoints, SO_WaterToolSettings settings)
    {
        if (controlPoints == null || controlPoints.Count < 2)
        {
            Debug.LogWarning("[WaterMeshGenerator] Need at least 2 control points.");
            return null;
        }

        List<InterpolatedPoint> points = InterpolateCatmullRom(controlPoints, settings.subdivisions);
        int pointCount = points.Count;

        // 4 verts per point: topLeft, topRight, bottomLeft, bottomRight
        int vertCount = pointCount * 4;
        Vector3[] vertices = new Vector3[vertCount];
        Vector3[] normals = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        Vector4[] tangentsArr = new Vector4[vertCount];
        Color[] colors = new Color[vertCount];

        float accumulatedDist = 0f;

        for (int i = 0; i < pointCount; i++)
        {
            InterpolatedPoint pt = points[i];
            Vector3 tangent = ComputeTangent(points, i);
            Vector3 binormal = ComputeBinormal(tangent);
            float slopeAngle = Mathf.Asin(Mathf.Abs(tangent.y)) * Mathf.Rad2Deg;

            // Top surface elevated above ground
            Vector3 topCenter = pt.position + Vector3.up * pt.waterHeight;
            Vector3 topLeft = topCenter - binormal * pt.widthLeft;
            Vector3 topRight = topCenter + binormal * pt.widthRight;

            // Bottom edges at ground level (side walls)
            Vector3 bottomLeft = pt.position - binormal * pt.widthLeft;
            Vector3 bottomRight = pt.position + binormal * pt.widthRight;

            int b = i * 4;
            vertices[b + 0] = topLeft;
            vertices[b + 1] = topRight;
            vertices[b + 2] = bottomLeft;
            vertices[b + 3] = bottomRight;

            normals[b + 0] = Vector3.up;
            normals[b + 1] = Vector3.up;
            normals[b + 2] = -binormal;
            normals[b + 3] = binormal;

            Vector4 flowTangent = new Vector4(tangent.x, tangent.y, tangent.z, 1f);
            tangentsArr[b + 0] = flowTangent;
            tangentsArr[b + 1] = flowTangent;
            tangentsArr[b + 2] = flowTangent;
            tangentsArr[b + 3] = flowTangent;

            if (i > 0)
                accumulatedDist += Vector3.Distance(points[i - 1].position, pt.position);

            float v = accumulatedDist * settings.uvTilingY;
            float uScale = settings.uvTilingX;

            uvs[b + 0] = new Vector2(0f, v);
            uvs[b + 1] = new Vector2(uScale, v);
            uvs[b + 2] = new Vector2(-0.15f, v);
            uvs[b + 3] = new Vector2(uScale + 0.15f, v);

            float foamIntensity = ComputeFoamIntensity(slopeAngle, settings);
            Color c = new Color(foamIntensity, slopeAngle / 90f, 0f, 1f);
            colors[b + 0] = c;
            colors[b + 1] = c;
            colors[b + 2] = c;
            colors[b + 3] = c;
        }

        // Triangle lists per submesh
        List<int> waterfallTris = new();
        List<int> flatTris = new();
        List<int> foamTris = new();

        for (int i = 0; i < pointCount - 1; i++)
        {
            int cur = i * 4;
            int nxt = (i + 1) * 4;
            float slope = Mathf.Asin(Mathf.Abs(ComputeTangent(points, i).y)) * Mathf.Rad2Deg;
            List<int> tgt = Classify(slope, settings, waterfallTris, flatTris, foamTris);

            // Top surface (double-sided)
            tgt.AddRange(new[] { cur, nxt, cur + 1, cur + 1, nxt, nxt + 1 });
            tgt.AddRange(new[] { cur + 1, nxt, cur, nxt + 1, nxt, cur + 1 });

            // Left wall (double-sided)
            tgt.AddRange(new[] { cur + 2, nxt + 2, cur, cur, nxt + 2, nxt });
            tgt.AddRange(new[] { cur, nxt + 2, cur + 2, nxt, nxt + 2, cur });

            // Right wall (double-sided)
            tgt.AddRange(new[] { cur + 1, nxt + 1, cur + 3, cur + 3, nxt + 1, nxt + 3 });
            tgt.AddRange(new[] { cur + 3, nxt + 1, cur + 1, nxt + 3, nxt + 1, cur + 3 });
        }

        // End caps
        if (pointCount >= 2)
        {
            float slopeFront = Mathf.Asin(Mathf.Abs(ComputeTangent(points, 0).y)) * Mathf.Rad2Deg;
            List<int> fl = Classify(slopeFront, settings, waterfallTris, flatTris, foamTris);
            fl.AddRange(new[] { 0, 2, 1, 1, 2, 3 });
            fl.AddRange(new[] { 1, 2, 0, 3, 2, 1 });

            int e = (pointCount - 1) * 4;
            float slopeBack = Mathf.Asin(Mathf.Abs(ComputeTangent(points, pointCount - 1).y)) * Mathf.Rad2Deg;
            List<int> bl = Classify(slopeBack, settings, waterfallTris, flatTris, foamTris);
            bl.AddRange(new[] { e + 1, e + 2, e, e + 3, e + 2, e + 1 });
            bl.AddRange(new[] { e, e + 2, e + 1, e + 1, e + 2, e + 3 });
        }

        Mesh mesh = new Mesh();
        mesh.name = "WaterSplineMesh";
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.tangents = tangentsArr;
        mesh.colors = colors;
        mesh.subMeshCount = 3;
        mesh.SetTriangles(waterfallTris, 0);
        mesh.SetTriangles(flatTris, 1);
        mesh.SetTriangles(foamTris, 2);
        mesh.RecalculateBounds();

        int total = (waterfallTris.Count + flatTris.Count + foamTris.Count) / 3;
        Debug.Log($"[WaterMeshGenerator] {mesh.vertexCount} verts, {total} tris");
        return mesh;
    }

    /// <summary>
    /// Generates outline points for live preview in the editor.
    /// Returns pairs of (left, right) points along the elevated surface.
    /// </summary>
    public static List<Vector3> GeneratePreviewOutline(
        List<WaterSplinePoint> controlPoints, SO_WaterToolSettings settings)
    {
        if (controlPoints == null || controlPoints.Count < 2)
            return new List<Vector3>();

        var points = InterpolateCatmullRom(controlPoints, Mathf.Max(1, settings.subdivisions / 2));
        var outline = new List<Vector3>();

        for (int i = 0; i < points.Count; i++)
        {
            InterpolatedPoint pt = points[i];
            Vector3 tangent = ComputeTangent(points, i);
            Vector3 binormal = ComputeBinormal(tangent);
            Vector3 topCenter = pt.position + Vector3.up * pt.waterHeight;

            outline.Add(topCenter - binormal * pt.widthLeft);
            outline.Add(topCenter + binormal * pt.widthRight);
        }
        return outline;
    }

    private static List<int> Classify(float slope, SO_WaterToolSettings s,
        List<int> waterfall, List<int> flat, List<int> foam)
    {
        float wt = s.waterfallSlopeThreshold;
        if (slope >= wt) return waterfall;
        if (slope <= wt - s.foamTransitionRange) return flat;
        return foam;
    }

    private static Vector3 ComputeTangent(List<InterpolatedPoint> points, int i)
    {
        if (i < points.Count - 1)
            return (points[i + 1].position - points[i].position).normalized;
        return (points[i].position - points[i - 1].position).normalized;
    }

    private static Vector3 ComputeBinormal(Vector3 tangent)
    {
        if (Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) > 0.99f)
            return Vector3.Cross(tangent, Vector3.forward).normalized;
        return Vector3.Cross(tangent, Vector3.up).normalized;
    }

    private static float ComputeFoamIntensity(float slopeAngle, SO_WaterToolSettings settings)
    {
        float wt = settings.waterfallSlopeThreshold;
        float ft = wt - settings.foamTransitionRange;
        if (slopeAngle <= ft || slopeAngle >= wt) return 0f;
        return Mathf.InverseLerp(ft, wt, slopeAngle);
    }

    private static List<InterpolatedPoint> InterpolateCatmullRom(
        List<WaterSplinePoint> controlPoints, int subdivisions)
    {
        List<InterpolatedPoint> result = new();
        int count = controlPoints.Count;

        for (int i = 0; i < count - 1; i++)
        {
            WaterSplinePoint p0 = controlPoints[Mathf.Max(0, i - 1)];
            WaterSplinePoint p1 = controlPoints[i];
            WaterSplinePoint p2 = controlPoints[i + 1];
            WaterSplinePoint p3 = controlPoints[Mathf.Min(count - 1, i + 2)];

            for (int s = 0; s < subdivisions; s++)
            {
                float t = s / (float)subdivisions;
                result.Add(new InterpolatedPoint
                {
                    position = CatmullRom(p0.position, p1.position, p2.position, p3.position, t),
                    normal = Vector3.Slerp(p1.normal, p2.normal, t),
                    widthLeft = Mathf.Lerp(p1.widthLeft, p2.widthLeft, t),
                    widthRight = Mathf.Lerp(p1.widthRight, p2.widthRight, t),
                    waterHeight = Mathf.Lerp(p1.waterHeight, p2.waterHeight, t)
                });
            }
        }

        WaterSplinePoint last = controlPoints[count - 1];
        result.Add(new InterpolatedPoint
        {
            position = last.position,
            normal = last.normal,
            widthLeft = last.widthLeft,
            widthRight = last.widthRight,
            waterHeight = last.waterHeight
        });

        return result;
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * (
            (2f * p1) +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3
        );
    }
}
