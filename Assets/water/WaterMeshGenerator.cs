using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates a volumetric water mesh from spline control points.
/// Creates an elevated top surface with soft transparent edges and side walls.
/// Uses smoothed binormals to prevent corner artifacts.
/// Vertex color channels: R = foam zone, G = slope, B = edge distance, A = surface flag.
/// Produces 3 submeshes by slope: waterfall (0), flat water (1), foam transition (2).
/// </summary>
public static class WaterMeshGenerator
{
    private const float SOFT_EDGE_WIDTH = 0.2f;

    private struct InterpolatedPoint
    {
        public Vector3 position;
        public Vector3 normal;
        public float widthLeft;
        public float widthRight;
        public float waterHeight;
    }

    /// <summary>
    /// Generates a volumetric water mesh with soft edges, side walls, and end caps.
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

        // Compute and smooth binormals to prevent corner glitches
        Vector3[] tangentArr = new Vector3[pointCount];
        Vector3[] binormals = new Vector3[pointCount];
        ComputeSmoothedFrame(points, tangentArr, binormals);

        // 6 verts per point:
        // 0: softLeft (transparent edge)  1: topLeft (opaque)
        // 2: topRight (opaque)            3: softRight (transparent edge)
        // 4: bottomLeft (side wall)       5: bottomRight (side wall)
        int vertsPerPoint = 6;
        int vertCount = pointCount * vertsPerPoint;

        Vector3[] vertices = new Vector3[vertCount];
        Vector3[] normals = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        Vector4[] tangentsOut = new Vector4[vertCount];
        Color[] colors = new Color[vertCount];

        float accumulatedDist = 0f;
        float softEdge = SOFT_EDGE_WIDTH;

        for (int i = 0; i < pointCount; i++)
        {
            InterpolatedPoint pt = points[i];
            Vector3 tan = tangentArr[i];
            Vector3 bin = binormals[i];

            float slopeAngle = Mathf.Asin(Mathf.Abs(tan.y)) * Mathf.Rad2Deg;
            float foamIntensity = ComputeFoamIntensity(slopeAngle, settings);

            Vector3 topCenter = pt.position + Vector3.up * pt.waterHeight;
            Vector3 topLeft = topCenter - bin * pt.widthLeft;
            Vector3 topRight = topCenter + bin * pt.widthRight;
            Vector3 softLeft = topCenter - bin * (pt.widthLeft + softEdge);
            Vector3 softRight = topCenter + bin * (pt.widthRight + softEdge);
            Vector3 bottomLeft = pt.position - bin * pt.widthLeft;
            Vector3 bottomRight = pt.position + bin * pt.widthRight;

            int b = i * vertsPerPoint;
            vertices[b + 0] = softLeft;
            vertices[b + 1] = topLeft;
            vertices[b + 2] = topRight;
            vertices[b + 3] = softRight;
            vertices[b + 4] = bottomLeft;
            vertices[b + 5] = bottomRight;

            normals[b + 0] = Vector3.up;
            normals[b + 1] = Vector3.up;
            normals[b + 2] = Vector3.up;
            normals[b + 3] = Vector3.up;
            normals[b + 4] = -bin;
            normals[b + 5] = bin;

            Vector4 flowTan = new Vector4(tan.x, tan.y, tan.z, 1f);
            for (int j = 0; j < vertsPerPoint; j++)
                tangentsOut[b + j] = flowTan;

            if (i > 0)
                accumulatedDist += Vector3.Distance(points[i - 1].position, pt.position);

            float v = accumulatedDist * settings.uvTilingY;
            float uScale = settings.uvTilingX;
            float totalW = pt.widthLeft + pt.widthRight;
            float edgeU = softEdge / Mathf.Max(0.01f, totalW + 2f * softEdge);

            uvs[b + 0] = new Vector2(-edgeU * uScale, v);
            uvs[b + 1] = new Vector2(0f, v);
            uvs[b + 2] = new Vector2(uScale, v);
            uvs[b + 3] = new Vector2(uScale + edgeU * uScale, v);
            uvs[b + 4] = new Vector2(-0.1f, v);
            uvs[b + 5] = new Vector2(uScale + 0.1f, v);

            float slopeNorm = slopeAngle / 90f;
            // R=foam, G=slope, B=edge distance (0=transparent, 1=opaque), A=surface flag
            colors[b + 0] = new Color(foamIntensity, slopeNorm, 0f, 1f);
            colors[b + 1] = new Color(foamIntensity, slopeNorm, 1f, 1f);
            colors[b + 2] = new Color(foamIntensity, slopeNorm, 1f, 1f);
            colors[b + 3] = new Color(foamIntensity, slopeNorm, 0f, 1f);
            colors[b + 4] = new Color(foamIntensity, slopeNorm, 0.3f, 0.3f);
            colors[b + 5] = new Color(foamIntensity, slopeNorm, 0.3f, 0.3f);
        }

        List<int> waterfallTris = new();
        List<int> flatTris = new();
        List<int> foamTris = new();

        for (int i = 0; i < pointCount - 1; i++)
        {
            int cur = i * vertsPerPoint;
            int nxt = (i + 1) * vertsPerPoint;

            float slope = Mathf.Asin(Mathf.Abs(tangentArr[i].y)) * Mathf.Rad2Deg;
            List<int> tgt = Classify(slope, settings, waterfallTris, flatTris, foamTris);

            // Left soft edge (softLeft -> topLeft)
            AddDoubleSidedQuad(tgt, cur + 0, nxt + 0, cur + 1, nxt + 1);
            // Top surface (topLeft -> topRight)
            AddDoubleSidedQuad(tgt, cur + 1, nxt + 1, cur + 2, nxt + 2);
            // Right soft edge (topRight -> softRight)
            AddDoubleSidedQuad(tgt, cur + 2, nxt + 2, cur + 3, nxt + 3);
            // Left wall (bottomLeft -> topLeft)
            AddDoubleSidedQuad(tgt, cur + 4, nxt + 4, cur + 1, nxt + 1);
            // Right wall (topRight -> bottomRight)
            AddDoubleSidedQuad(tgt, cur + 2, nxt + 2, cur + 5, nxt + 5);
        }

        // End caps
        if (pointCount >= 2)
        {
            float sf = Mathf.Asin(Mathf.Abs(tangentArr[0].y)) * Mathf.Rad2Deg;
            List<int> fl = Classify(sf, settings, waterfallTris, flatTris, foamTris);
            fl.AddRange(new[] { 1, 4, 2, 2, 4, 5 });
            fl.AddRange(new[] { 2, 4, 1, 5, 4, 2 });

            int e = (pointCount - 1) * vertsPerPoint;
            float sb = Mathf.Asin(Mathf.Abs(tangentArr[pointCount - 1].y)) * Mathf.Rad2Deg;
            List<int> bl = Classify(sb, settings, waterfallTris, flatTris, foamTris);
            bl.AddRange(new[] { e + 2, e + 4, e + 1, e + 5, e + 4, e + 2 });
            bl.AddRange(new[] { e + 1, e + 4, e + 2, e + 2, e + 4, e + 5 });
        }

        Mesh mesh = new Mesh();
        mesh.name = "WaterSplineMesh";
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.tangents = tangentsOut;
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

        var points = InterpolateCatmullRom(controlPoints, Mathf.Max(2, settings.subdivisions / 2));
        int count = points.Count;

        Vector3[] tans = new Vector3[count];
        Vector3[] bins = new Vector3[count];
        ComputeSmoothedFrame(points, tans, bins);

        var outline = new List<Vector3>();
        for (int i = 0; i < count; i++)
        {
            InterpolatedPoint pt = points[i];
            Vector3 topCenter = pt.position + Vector3.up * pt.waterHeight;
            outline.Add(topCenter - bins[i] * pt.widthLeft);
            outline.Add(topCenter + bins[i] * pt.widthRight);
        }
        return outline;
    }

    /// <summary>
    /// Raycasts sideways from each control point to auto-detect channel width.
    /// </summary>
    public static void AutoDetectWidths(List<WaterSplinePoint> controlPoints, SO_WaterToolSettings settings)
    {
        if (controlPoints == null || controlPoints.Count < 2) return;

        const float MAX_WIDTH = 5f;
        const float STEP = 0.05f;

        for (int i = 0; i < controlPoints.Count; i++)
        {
            WaterSplinePoint pt = controlPoints[i];
            Vector3 tangent = (i < controlPoints.Count - 1)
                ? (controlPoints[i + 1].position - pt.position).normalized
                : (pt.position - controlPoints[i - 1].position).normalized;

            Vector3 binormal = ComputeBinormal(tangent);
            Vector3 probeOrigin = pt.position + Vector3.up * (pt.waterHeight * 0.5f);

            float leftW = settings.defaultWidthLeft;
            for (float d = STEP; d <= MAX_WIDTH; d += STEP)
            {
                Vector3 probePos = probeOrigin - binormal * d;
                if (Physics.Raycast(probePos + Vector3.up * 0.5f, Vector3.down, 2f, settings.hitMask))
                    leftW = d;
                else
                    break;
            }

            float rightW = settings.defaultWidthRight;
            for (float d = STEP; d <= MAX_WIDTH; d += STEP)
            {
                Vector3 probePos = probeOrigin + binormal * d;
                if (Physics.Raycast(probePos + Vector3.up * 0.5f, Vector3.down, 2f, settings.hitMask))
                    rightW = d;
                else
                    break;
            }

            pt.widthLeft = Mathf.Max(0.1f, leftW - 0.05f);
            pt.widthRight = Mathf.Max(0.1f, rightW - 0.05f);
        }
    }

    // ── Helpers ──

    private static void AddDoubleSidedQuad(List<int> tris, int a0, int a1, int b0, int b1)
    {
        tris.Add(a0); tris.Add(a1); tris.Add(b0);
        tris.Add(b0); tris.Add(a1); tris.Add(b1);
        tris.Add(b0); tris.Add(a1); tris.Add(a0);
        tris.Add(b1); tris.Add(a1); tris.Add(b0);
    }

    private static void ComputeSmoothedFrame(
        List<InterpolatedPoint> points, Vector3[] outTangents, Vector3[] outBinormals)
    {
        int count = points.Count;

        for (int i = 0; i < count; i++)
        {
            outTangents[i] = ComputeTangent(points, i);
            outBinormals[i] = ComputeBinormal(outTangents[i]);
        }

        // Smooth binormals with weighted average to prevent direction flips at sharp corners
        const int SMOOTH_RADIUS = 3;
        Vector3[] smoothed = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            Vector3 sum = outBinormals[i] * (SMOOTH_RADIUS + 1);
            float totalWeight = SMOOTH_RADIUS + 1;

            for (int r = 1; r <= SMOOTH_RADIUS; r++)
            {
                float weight = SMOOTH_RADIUS + 1 - r;
                if (i - r >= 0)
                {
                    sum += outBinormals[i - r] * weight;
                    totalWeight += weight;
                }
                if (i + r < count)
                {
                    sum += outBinormals[i + r] * weight;
                    totalWeight += weight;
                }
            }

            smoothed[i] = (sum / totalWeight).normalized;
            smoothed[i] = Vector3.ProjectOnPlane(smoothed[i], outTangents[i]).normalized;
            if (smoothed[i].sqrMagnitude < 0.001f)
                smoothed[i] = outBinormals[i];
        }

        System.Array.Copy(smoothed, outBinormals, count);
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

                // Auto-increase subdivisions for sharp turns
                Vector3 dir0 = (p1.position - p0.position).normalized;
                Vector3 dir1 = (p2.position - p1.position).normalized;
                float angleDelta = Vector3.Angle(dir0, dir1);
                int actualSubs = subdivisions + Mathf.FloorToInt(angleDelta / 15f) * 2;
                if (s >= actualSubs) break;
                t = s / (float)actualSubs;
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
