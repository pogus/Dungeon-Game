#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// B1 (2026-11-08): river surface remake, called from ValleyRiverV3.Apply / ApplySurfaceOnly.
// The old V3 mesh (V2 ribbon + 1 m cells) only serves as the in-memory LEVEL SOURCE. The new surface is built on a 0.5 m grid:
//   level  W(x,z) = L(s): s = geodesic distance from the waterfall foot (cap line of the user's WaterSpline_new pool) through the old
//          coverage, carried to the banks from the nearest old water; L(s) = median old level per 1 m of s, Gaussian-smoothed.
//          So the water is level across the river and changes smoothly along it.
//   extent F = W + Bury - ground (marching squares, linear edge interpolation): the mesh edge lies where the terrain is Bury metres
//          above the water, i.e. just inside the bank, so the visible shoreline is the exact water/terrain intersection. Intersected
//          with the cap line (no waterfall parts) and a Reach limit from the old coverage (no flooding of the lowland); only the part
//          connected to the waterfall foot is kept. One heightfield layer: no overlapping tris, watertight by construction
//          (shared edge vertices), boundary relaxed with Chaikin weights (1/4,1/2,1/4) with a flip guard.
// Vertex data: color.g shore proximity (1 within 1 m of the visible shore, 0 beyond 3.5 m; as before), color.a cap fade (as before),
//   color.r depth01 = (water - ground)/4 m, color.b flow speed01, uv1 (TEXCOORD1) = downstream flow direction * speed01, uv0 = world xz*0.1.
// Also fades the PackageF GroundPaint overlay under the water (its lighter grid squares showed through the transparent water).
// Deterministic: same scene in -> same mesh out (Hash in the log). Sources (V2 ribbon, GroundPaint_F_Colors) are never written.
public static class ValleyRiverB1
{
    public const string MeshPath = "Assets/_Game/Art/Hub/Valley/Hub_RiverSurface_B1.asset";
    const string PaintSource = "Assets/_Game/Art/Hub/PackageF/GroundPaint_F_Colors.asset";
    const string PaintOut = "Assets/_Game/Art/Hub/PackageF/GroundPaint_F_River_B1.asset";
    const float Res = .5f, Bury = .15f, Reach = 8f, MaxWaterY = 66f, DepthRange = 4f;
    // N8 2026-11-09: cap the pool at the waterfall foot so the flat meadow NE of it (ground 59.85-59.9) stays dry.
    // The smoothed profile peaked at 60.50 there and reaches 59.5 by itself around s=15 m, so only the first reach is flattened.
    const float FootMaxLevel = 59.55f;
    public static string LastStats = "";

    // last built field (for the paint fade and for measuring)
    static int nx, nz; static float x0, z0;
    static float[] W, Gnd; static bool[] Inside;

    static float Smooth01(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
    static float GroundY(MeshCollider g, float x, float z) => g.Raycast(new Ray(new Vector3(x, 400, z), Vector3.down), out var h, 700) ? h.point.y : float.NaN;

    // chamfer distance with value carry. dist[] seeded (0 at sources, +inf elsewhere); mask limits propagation (null = everywhere)
    static void Chamfer(float[] dist, float[] carry, bool[] mask)
    {
        float d1 = Res, d2 = Res * 1.41421356f;
        int[] fdx = { -1, -1, 0, 1 }, fdz = { 0, -1, -1, -1 }; float[] fw = { d1, d2, d1, d2 };
        for (int it = 0; it < 400; it++)
        {
            bool changed = false;
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
            {
                int k = j * nx + i; if (mask != null && !mask[k]) continue;
                for (int n = 0; n < 4; n++)
                {
                    int a = i + fdx[n], b = j + fdz[n]; if (a < 0 || a >= nx || b < 0) continue;
                    int q = b * nx + a; float c = dist[q] + fw[n];
                    if (c < dist[k] - 1e-5f) { dist[k] = c; if (carry != null) carry[k] = carry[q]; changed = true; }
                }
            }
            for (int j = nz - 1; j >= 0; j--) for (int i = nx - 1; i >= 0; i--)
            {
                int k = j * nx + i; if (mask != null && !mask[k]) continue;
                for (int n = 0; n < 4; n++)
                {
                    int a = i - fdx[n], b = j - fdz[n]; if (a < 0 || a >= nx || b >= nz) continue;
                    int q = b * nx + a; float c = dist[q] + fw[n];
                    if (c < dist[k] - 1e-5f) { dist[k] = c; if (carry != null) carry[k] = carry[q]; changed = true; }
                }
            }
            if (!changed) return;
        }
    }

    static float Bil(float[] f, float x, float z)
    {
        float fx = (x - x0) / Res, fz = (z - z0) / Res;
        int i = Mathf.Clamp(Mathf.FloorToInt(fx), 0, nx - 2), j = Mathf.Clamp(Mathf.FloorToInt(fz), 0, nz - 2);
        float tx = Mathf.Clamp01(fx - i), tz = Mathf.Clamp01(fz - j);
        float sum = 0, wsum = 0;
        void Add(int a, int b, float w) { float v = f[b * nx + a]; if (!float.IsNaN(v) && !float.IsInfinity(v) && w > 0) { sum += v * w; wsum += w; } }
        Add(i, j, (1 - tx) * (1 - tz)); Add(i + 1, j, tx * (1 - tz)); Add(i, j + 1, (1 - tx) * tz); Add(i + 1, j + 1, tx * tz);
        if (wsum <= 0) { Add(i, j, 1); Add(i + 1, j, 1); Add(i, j + 1, 1); Add(i + 1, j + 1, 1); }
        return wsum > 0 ? sum / wsum : float.NaN;
    }

    public static Mesh Build(Transform rs, MeshCollider ground, List<Vector3> v3Local, List<int> v3Tris, out string log)
    {
        // ---- 1. old V3 surface in world space, waterfall-height tris ignored
        var wv = new Vector3[v3Local.Count]; for (int i = 0; i < wv.Length; i++) wv[i] = rs.TransformPoint(v3Local[i]);
        float minx = float.MaxValue, maxx = float.MinValue, minz = float.MaxValue, maxz = float.MinValue; int skipped = 0;
        var tris = new List<int>();
        for (int t = 0; t < v3Tris.Count; t += 3)
        {
            Vector3 a = wv[v3Tris[t]], b = wv[v3Tris[t + 1]], c = wv[v3Tris[t + 2]];
            if (Mathf.Max(a.y, b.y, c.y) >= MaxWaterY) { skipped++; continue; }
            tris.Add(v3Tris[t]); tris.Add(v3Tris[t + 1]); tris.Add(v3Tris[t + 2]);
            minx = Mathf.Min(minx, a.x, b.x, c.x); maxx = Mathf.Max(maxx, a.x, b.x, c.x); minz = Mathf.Min(minz, a.z, b.z, c.z); maxz = Mathf.Max(maxz, a.z, b.z, c.z);
        }
        float pad = Reach + 3f;
        x0 = Mathf.Floor(minx - pad); z0 = Mathf.Floor(minz - pad);
        nx = Mathf.CeilToInt((maxx + pad - x0) / Res) + 1; nz = Mathf.CeilToInt((maxz + pad - z0) / Res) + 1;
        int N = nx * nz;
        Vector3 P(int k) => new Vector3(x0 + (k % nx) * Res, 0, z0 + (k / nx) * Res);

        Gnd = new float[N];
        for (int k = 0; k < N; k++) { var p = P(k); float g = GroundY(ground, p.x, p.z); Gnd[k] = float.IsNaN(g) ? 1000f : g; }

        // ---- 2. rasterise the old surface (max level per node)
        var lraw = new float[N]; for (int k = 0; k < N; k++) lraw[k] = float.NaN;
        for (int t = 0; t < tris.Count; t += 3)
        {
            Vector3 a = wv[tris[t]], b = wv[tris[t + 1]], c = wv[tris[t + 2]];
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(d) < 1e-9f) continue;
            int i0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x, c.x) - x0) / Res)), i1 = Mathf.Min(nx - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x, c.x) - x0) / Res));
            int j0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, b.z, c.z) - z0) / Res)), j1 = Mathf.Min(nz - 1, Mathf.CeilToInt((Mathf.Max(a.z, b.z, c.z) - z0) / Res));
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
            {
                float px = x0 + i * Res, pz = z0 + j * Res;
                float l1 = ((b.z - c.z) * (px - c.x) + (c.x - b.x) * (pz - c.z)) / d, l2 = ((c.z - a.z) * (px - c.x) + (a.x - c.x) * (pz - c.z)) / d, l3 = 1 - l1 - l2;
                if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                float y = l1 * a.y + l2 * b.y + l3 * c.y; int k = j * nx + i;
                if (float.IsNaN(lraw[k]) || y > lraw[k]) lraw[k] = y;
            }
        }
        var covered = new bool[N]; int nCov = 0; for (int k = 0; k < N; k++) if (!float.IsNaN(lraw[k])) { covered[k] = true; nCov++; }

        // ---- 3. geodesic s from the waterfall foot through the old coverage
        var s = new float[N]; int nSrc = 0;
        // sources: old water at the pool cap SEGMENT A-B only (the infinite cap line runs on past B over a lowland; seeding there lifted its level)
        var capAB = ValleyRiverV3.CapB - ValleyRiverV3.CapA;
        bool OnCap(Vector3 p) { float t = Vector2.Dot(new Vector2(p.x, p.z) - ValleyRiverV3.CapA, capAB) / capAB.sqrMagnitude; return t >= -.05f && t <= 1.05f && ValleyRiverV3.CapSide(p) >= -1f; }
        for (int k = 0; k < N; k++) { s[k] = float.PositiveInfinity; if (covered[k] && OnCap(P(k))) { s[k] = 0; nSrc++; } }
        if (nSrc == 0) throw new System.InvalidOperationException("B1: no water at the waterfall foot cap line.");
        Chamfer(s, null, covered);
        var river = new bool[N]; float sMax = 0;
        for (int k = 0; k < N; k++) if (covered[k] && !float.IsInfinity(s[k])) { river[k] = true; sMax = Mathf.Max(sMax, s[k]); }
        // carry s to every node from its nearest river node; d = distance to old water
        var dRiver = new float[N]; var sc = new float[N];
        for (int k = 0; k < N; k++) { dRiver[k] = river[k] ? 0 : float.PositiveInfinity; sc[k] = river[k] ? s[k] : float.NaN; }
        Chamfer(dRiver, sc, null);
        // interior of the old coverage (to keep its lowered/hovering edges out of the level profile)
        var dEdge = new float[N]; for (int k = 0; k < N; k++) dEdge[k] = covered[k] ? float.PositiveInfinity : 0;
        Chamfer(dEdge, null, null);

        // ---- 4. level profile L(s): median per 1 m bin, gaps interpolated, Gaussian sigma 3 m
        int bins = Mathf.CeilToInt(sMax) + 2; var lists = new List<float>[bins]; var fallback = new List<float>[bins];
        for (int b = 0; b < bins; b++) { lists[b] = new List<float>(); fallback[b] = new List<float>(); }
        for (int k = 0; k < N; k++) if (river[k]) { int b = Mathf.Min(bins - 1, Mathf.FloorToInt(s[k])); fallback[b].Add(lraw[k]); if (dEdge[k] > 1.5f) lists[b].Add(lraw[k]); }
        var prof = new float[bins];
        for (int b = 0; b < bins; b++)
        {
            var l = lists[b].Count > 0 ? lists[b] : fallback[b];
            if (l.Count == 0) { prof[b] = float.NaN; continue; }
            l.Sort(); prof[b] = l[l.Count / 2];
        }
        { int first = -1; for (int b = 0; b < bins; b++) if (!float.IsNaN(prof[b])) { if (first < 0) for (int q = 0; q < b; q++) prof[q] = prof[b]; else for (int q = first + 1; q < b; q++) prof[q] = Mathf.Lerp(prof[first], prof[b], (q - first) / (float)(b - first)); first = b; }
          for (int q = first + 1; q < bins; q++) prof[q] = prof[first]; }
        var L = new float[bins];
        for (int b = 0; b < bins; b++) { float sum = 0, wsum = 0; for (int o = -9; o <= 9; o++) { int q = Mathf.Clamp(b + o, 0, bins - 1); float w = Mathf.Exp(-o * o / 18f); sum += prof[q] * w; wsum += w; } L[b] = Mathf.Min(sum / wsum, FootMaxLevel); }
        float Level(float sv) { if (float.IsNaN(sv)) return float.NaN; float f = Mathf.Clamp(sv, 0, bins - 1.001f); int b = (int)f; return Mathf.Lerp(L[b], L[b + 1], f - b); }
        float Slope(float sv) { float f = Mathf.Clamp(sv, 1, bins - 2.001f); int b = (int)f; return Mathf.Abs(L[b + 1] - L[b - 1]) * .5f; }

        // ---- 5. inside field
        W = new float[N]; var F = new float[N];
        for (int k = 0; k < N; k++)
        {
            W[k] = dRiver[k] <= Reach + 2f ? Level(sc[k]) : float.NaN;
            if (float.IsNaN(W[k])) { F[k] = -1; continue; }
            float f = W[k] + Bury - Gnd[k];
            f = Mathf.Min(f, (Reach - dRiver[k]) * .5f);
            f = Mathf.Min(f, ValleyRiverV3.CutOverlap - ValleyRiverV3.CapSide(P(k)));
            if (Mathf.Abs(f) < 1e-4f) f = -1e-4f;
            F[k] = f;
        }
        // keep only what connects to the waterfall foot
        Inside = new bool[N]; var queue = new Queue<int>();
        for (int k = 0; k < N; k++) if (river[k] && s[k] == 0 && F[k] > 0) { Inside[k] = true; queue.Enqueue(k); }
        while (queue.Count > 0)
        {
            int k = queue.Dequeue(), i = k % nx, j = k / nx;
            void Visit(int a, int b) { if (a < 0 || a >= nx || b < 0 || b >= nz) return; int q = b * nx + a; if (!Inside[q] && F[q] > 0) { Inside[q] = true; queue.Enqueue(q); } }
            Visit(i + 1, j); Visit(i - 1, j); Visit(i, j + 1); Visit(i, j - 1);
        }
        int dropped = 0, reachCut = 0;
        for (int k = 0; k < N; k++)
        {
            if (F[k] > 0 && !Inside[k]) { F[k] = -.05f; dropped++; }
            if (Inside[k] && !float.IsNaN(W[k]) && W[k] - Gnd[k] > .02f && dRiver[k] > Reach - 1f) reachCut++;
        }

        // ---- 6. marching squares
        var pos = new List<Vector3>(); var isEdge = new List<bool>(); var triOut = new List<int>();
        var nodeId = new int[N]; var hId = new int[N]; var vId = new int[N];
        for (int k = 0; k < N; k++) { nodeId[k] = -1; hId[k] = -1; vId[k] = -1; }
        int NodeV(int i, int j) { int k = j * nx + i; if (nodeId[k] < 0) { nodeId[k] = pos.Count; pos.Add(new Vector3(x0 + i * Res, W[k], z0 + j * Res)); isEdge.Add(false); } return nodeId[k]; }
        int EdgeV(int i, int j, bool vertical)
        {
            int k = j * nx + i; int q = vertical ? k + nx : k + 1; var ids = vertical ? vId : hId;
            if (ids[k] >= 0) return ids[k];
            float t = Mathf.Clamp(F[k] / (F[k] - F[q]), .02f, .98f);
            float wa = float.IsNaN(W[k]) ? W[q] : W[k], wb = float.IsNaN(W[q]) ? wa : W[q];
            var a = new Vector3(x0 + i * Res, 0, z0 + j * Res); var b = vertical ? a + new Vector3(0, 0, Res) : a + new Vector3(Res, 0, 0);
            var p = Vector3.Lerp(a, b, t); p.y = Mathf.Lerp(wa, wb, t);
            ids[k] = pos.Count; pos.Add(p); isEdge.Add(true); return ids[k];
        }
        var poly = new List<int>(8);
        void Fan() { for (int q = 1; q + 1 < poly.Count; q++) { triOut.Add(poly[0]); triOut.Add(poly[q + 1]); triOut.Add(poly[q]); } }
        for (int j = 0; j < nz - 1; j++) for (int i = 0; i < nx - 1; i++)
        {
            int k0 = j * nx + i, k1 = k0 + 1, k2 = k0 + nx + 1, k3 = k0 + nx;
            bool a = F[k0] > 0, b = F[k1] > 0, c = F[k2] > 0, d = F[k3] > 0;
            if (!a && !b && !c && !d) continue;
            bool saddle = (a && c && !b && !d) || (b && d && !a && !c);
            if (saddle && (F[k0] + F[k1] + F[k2] + F[k3]) <= 0)
            {
                if (a) { poly.Clear(); poly.Add(NodeV(i, j)); poly.Add(EdgeV(i, j, false)); poly.Add(EdgeV(i, j, true)); Fan();
                         poly.Clear(); poly.Add(NodeV(i + 1, j + 1)); poly.Add(EdgeV(i, j + 1, false)); poly.Add(EdgeV(i + 1, j, true)); Fan(); }
                else   { poly.Clear(); poly.Add(NodeV(i + 1, j)); poly.Add(EdgeV(i + 1, j, true)); poly.Add(EdgeV(i, j, false)); Fan();
                         poly.Clear(); poly.Add(NodeV(i, j + 1)); poly.Add(EdgeV(i, j, true)); poly.Add(EdgeV(i, j + 1, false)); Fan(); }
                continue;
            }
            poly.Clear();
            if (a) poly.Add(NodeV(i, j)); if (a != b) poly.Add(EdgeV(i, j, false));
            if (b) poly.Add(NodeV(i + 1, j)); if (b != c) poly.Add(EdgeV(i + 1, j, true));
            if (c) poly.Add(NodeV(i + 1, j + 1)); if (c != d) poly.Add(EdgeV(i, j + 1, false));
            if (d) poly.Add(NodeV(i, j + 1)); if (d != a) poly.Add(EdgeV(i, j, true));
            Fan();
        }
        int nV = pos.Count;

        // ---- 7. boundary: Chaikin-weight relaxation with flip guard; manifold checks
        var edgeCount = new Dictionary<long, int>();
        long Key(int p, int q) => p < q ? ((long)p << 32) | (uint)q : ((long)q << 32) | (uint)p;
        for (int t = 0; t < triOut.Count; t += 3) for (int e = 0; e < 3; e++) { long key = Key(triOut[t + e], triOut[t + (e + 1) % 3]); edgeCount.TryGetValue(key, out int cnt); edgeCount[key] = cnt + 1; }
        var nb = new List<int>[nV]; int nonManifold = 0, boundaryEdges = 0;
        foreach (var kv in edgeCount)
        {
            if (kv.Value > 2) nonManifold++;
            if (kv.Value != 1) continue; boundaryEdges++;
            int p = (int)(kv.Key >> 32), q = (int)(kv.Key & 0xffffffff);
            (nb[p] ??= new List<int>()).Add(q); (nb[q] ??= new List<int>()).Add(p);
        }
        int badBoundary = 0; for (int v = 0; v < nV; v++) if (nb[v] != null && nb[v].Count != 2) badBoundary++;
        var vt = new List<int>[nV]; for (int t = 0; t < triOut.Count; t++) (vt[triOut[t]] ??= new List<int>()).Add(t / 3);
        float Area(int t) { var a = pos[triOut[t * 3]]; var b = pos[triOut[t * 3 + 1]]; var c = pos[triOut[t * 3 + 2]]; return (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x); }
        int reverted = 0; float maxMove = 0;
        for (int round = 0; round < 2; round++)
        {
            var np = new Dictionary<int, Vector3>();
            for (int v = 0; v < nV; v++) if (nb[v] != null && nb[v].Count == 2 && isEdge[v])
            {
                var p = pos[v]; var a = pos[nb[v][0]]; var b = pos[nb[v][1]];
                np[v] = new Vector3(.25f * a.x + .5f * p.x + .25f * b.x, p.y, .25f * a.z + .5f * p.z + .25f * b.z);
            }
            var keys = new List<int>(np.Keys); keys.Sort();
            var old = new Dictionary<int, Vector3>(); foreach (int v in keys) { old[v] = pos[v]; }
            var signBefore = new Dictionary<int, float>(); foreach (int v in keys) foreach (int t in vt[v]) if (!signBefore.ContainsKey(t)) signBefore[t] = Area(t);
            foreach (int v in keys) pos[v] = np[v];
            for (int pass = 0; pass < 6; pass++)
            {
                bool any = false;
                foreach (int v in keys)
                {
                    if (pos[v] == old[v]) continue;
                    foreach (int t in vt[v]) { float a1 = Area(t); if (a1 * Mathf.Sign(signBefore[t]) < 1e-4f) { foreach (int w in new[] { triOut[t * 3], triOut[t * 3 + 1], triOut[t * 3 + 2] }) if (old.ContainsKey(w) && pos[w] != old[w]) { pos[w] = old[w]; reverted++; } any = true; } }
                }
                if (!any) break;
            }
            foreach (int v in keys) maxMove = Mathf.Max(maxMove, (pos[v] - old[v]).magnitude);
        }

        // ---- 8. vertex data
        var dryDist = new float[N];
        for (int k = 0; k < N; k++)
        {
            bool pool = ValleyRiverV3.CapSide(P(k)) > ValleyRiverV3.CutOverlap - .5f;
            bool dry = !pool && (float.IsNaN(W[k]) || W[k] - Gnd[k] <= 0 || !Inside[k]);
            dryDist[k] = dry ? 0 : float.PositiveInfinity;
        }
        Chamfer(dryDist, null, null);
        for (int k = 0; k < N; k++) if (float.IsInfinity(dryDist[k])) dryDist[k] = 99f;
        var cols = new List<Color>(nV); var uv0 = new List<Vector2>(nV); var uv1 = new List<Vector2>(nV); var local = new List<Vector3>(nV);
        float FieldS(int i, int j) { i = Mathf.Clamp(i, 0, nx - 1); j = Mathf.Clamp(j, 0, nz - 1); return sc[j * nx + i]; }
        int hovering = 0, hoverCap = 0, hoverReach = 0; float maxHover = 0;
        for (int v = 0; v < nV; v++)
        {
            var p = pos[v];
            float side = ValleyRiverV3.CapSide(p);
            float alpha = side > ValleyRiverV3.CutOverlap - ValleyRiverV3.FadeIn ? Mathf.SmoothStep(0, 1, Mathf.Clamp01((ValleyRiverV3.CutOverlap - side) / ValleyRiverV3.FadeIn)) : 1f;
            float dd = Bil(dryDist, p.x, p.z); float prox = 1f - Smooth01(1f, 3.5f, dd);
            float g = Bil(Gnd, p.x, p.z); float depth01 = Mathf.Clamp01((p.y - g) / DepthRange);
            int i = Mathf.RoundToInt((p.x - x0) / Res), j = Mathf.RoundToInt((p.z - z0) / Res);
            float sv = FieldS(i, j);
            var dir = new Vector2(FieldS(i + 2, j) - FieldS(i - 2, j), FieldS(i, j + 2) - FieldS(i, j - 2));
            if (float.IsNaN(dir.x) || float.IsNaN(dir.y) || dir.sqrMagnitude < 1e-8f) dir = Vector2.zero; else dir.Normalize();
            float speed01 = Mathf.Clamp01(.15f + Slope(sv) * 10f);
            if (nb[v] != null)
            {
                float gr = GroundY(ground, p.x, p.z);
                if (!float.IsNaN(gr) && p.y > gr + .01f)
                {
                    // cap edge: meets the user's pool (faded by alpha), leave it. Anywhere else: skirt the edge vertex down into the ground
                    if (side > ValleyRiverV3.CutOverlap - .6f) hoverCap++;
                    else
                    {
                        if (Bil(dRiver, p.x, p.z) > Reach - 1.5f) hoverReach++; else hovering++;
                        maxHover = Mathf.Max(maxHover, p.y - gr); p.y = gr - Bury; pos[v] = p;
                    }
                }
            }
            cols.Add(new Color(depth01, prox, speed01, alpha));
            uv0.Add(new Vector2(p.x * .1f, p.z * .1f)); uv1.Add(dir * speed01);
            local.Add(rs.InverseTransformPoint(p));
        }

        var mesh = new Mesh { name = "Hub_RiverSurface_B1", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(local); mesh.SetUVs(0, uv0); mesh.SetUVs(1, uv1); mesh.SetColors(cols); mesh.SetTriangles(triOut, 0);
        mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        int down = 0; var nrm = mesh.normals; foreach (var n in nrm) if (n.y <= 0) down++;

        // hash (rebuild check)
        uint h = 2166136261;
        void HF(float f) { h = (h ^ (uint)System.BitConverter.SingleToInt32Bits(f)) * 16777619; }
        foreach (var p in local) { HF(p.x); HF(p.y); HF(p.z); }
        foreach (var c in cols) { HF(c.r); HF(c.g); HF(c.b); HF(c.a); }
        foreach (var u in uv1) { HF(u.x); HF(u.y); }
        foreach (int t in triOut) h = (h ^ (uint)t) * 16777619;

        // level profile for the report
        var sb = new System.Text.StringBuilder("s_m,level_raw_median,level_smoothed\n");
        for (int b = 0; b < bins; b++) sb.Append(b).Append(',').Append(prof[b].ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(L[b].ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
        LastProfileCsv = sb.ToString();

        int insideN = 0; for (int k = 0; k < N; k++) if (Inside[k]) insideN++;
        LastStats = "grid " + nx + "x" + nz + " @" + Res + " m; old coverage nodes " + nCov + " (" + skipped + " waterfall-height tris ignored); river length s " + sMax.ToString("F0") + " m; level "
            + L[0].ToString("F2") + " -> " + L[bins - 1].ToString("F2") + "; inside nodes " + insideN + " (" + dropped + " unconnected dropped); verts " + nV + " tris " + triOut.Count / 3
            + "; boundary edges " + boundaryEdges + ", boundary verts with degree!=2: " + badBoundary + ", non-manifold edges " + nonManifold + ", down normals " + down
            + "; Chaikin moved max " + maxMove.ToString("F3") + " m, " + reverted + " moves reverted by flip guard"
            + "; shore verts above terrain (skirted down into the ground): " + hovering + " + " + hoverReach + " at the reach limit (max lift " + maxHover.ToString("F3") + " m); at the pool cap line (left, faded) " + hoverCap + "; wet nodes at reach limit " + reachCut
            + "; hash " + h.ToString("X8");
        log = LastStats;
        return mesh;
    }
    public static string LastProfileCsv = "";
    public static Mesh LastMesh;   // dry-run result (not an asset)

    // Fade the PackageF ground-paint overlay where the B1 water covers it (its lighter grid squares showed through the water).
    public static string FadePaintUnderWater()
    {
        if (Inside == null) return "no B1 field";
        var go = GameObject.Find("VALLEY_Reclaimed/GroundPaint"); if (!go) return "GroundPaint missing";
        var src = AssetDatabase.LoadAssetAtPath<Mesh>(PaintSource); if (!src) return "paint source missing";
        int N = nx * nz; var wl = new float[N]; for (int k = 0; k < N; k++) wl[k] = Inside[k] ? W[k] : float.NaN;
        var m = Object.Instantiate(src); m.name = "GroundPaint_F_River_B1";
        var v = m.vertices; var c = m.colors; int faded = 0;
        for (int i = 0; i < v.Length; i++)
        {
            var p = go.transform.TransformPoint(v[i]);
            if (p.x < x0 || p.z < z0 || p.x > x0 + (nx - 1) * Res || p.z > z0 + (nz - 1) * Res) continue;
            float w = Bil(wl, p.x, p.z); if (float.IsNaN(w)) continue;
            float keep = 1f - Smooth01(-.25f, .05f, w - p.y);
            if (keep < .999f) { c[i].a *= keep; faded++; }
        }
        m.colors = c;
        var mf = go.GetComponent<MeshFilter>(); Undo.RecordObject(mf, "River B1 paint");
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(PaintOut);
        if (old) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); EditorUtility.SetDirty(old); mf.sharedMesh = old; }
        else { AssetDatabase.CreateAsset(m, PaintOut); mf.sharedMesh = m; }
        EditorUtility.SetDirty(mf);
        return faded + " paint verts faded under water (source " + PaintSource + " untouched)";
    }
}
#endif
