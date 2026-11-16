using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The island's secret cave (Lobby_scene, mouth on the east side near x 176, z 500; NOT the river-side water cave
/// with V8_CaveBlocker). The cave hollow is part of the ground mesh (Ground_CaveLipV8) and was lined with flat green
/// ground planes. This builder does NOT touch that mesh: it generates a separate low-poly rock shell (tunnel ->
/// bend -> rune door -> small secret room) that sits INSIDE the old hollow, with its own MeshCollider, plus
/// stalactites, rock fins, SyntyTemples vines, soft lights and the networked <see cref="SecretCaveDoor"/>.
/// Every shell point is pulled inside the old hollow by rays against the ground triangles (0.3 m margin), so the
/// mountain's outside, the cave mouth and the terrain stay exactly as they were.
/// The old pink "cave_door" slab (child of ground, from ground.fbx) only gets its MeshRenderer disabled.
/// Revert: delete the "SecretCave" root and enable ground/cave_door's MeshRenderer.
/// Menu: Tools/Reliquary/Secret Cave/...
/// </summary>
public static class SecretCaveBuilder
{
    const string Dir = "Assets/_Game/Art/Hub/SecretCave";
    const string RootName = "SecretCave";
    static readonly Vector3 RootPos = new Vector3(150f, 55f, 505f);
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // Centreline (world xz): straight west along z 499.5, a 7.5 m bend to the north, straight to the door at z 510,
    // then the room to z 525.5.
    const float StartX = 173.5f, LaneZ = 499.5f, BendR = 7.5f, DoorX = 125f, DoorZ = 510f, PlateHalf = 0.25f, RoomEndZ = 525.5f;
    const float FloorStart = 63.35f, FloorDoor = 50.3f;
    const float OpenW = 2.8f, OpenH = 3.45f;
    const float Margin = 0.3f;

    static string F(float v) => v.ToString("F2", Inv);
    static string V(Vector3 v) => F(v.x) + "/" + F(v.y) + "/" + F(v.z);

    // ───────────────────────── ground ray tests (two-sided, CPU) ─────────────────────────

    static List<Vector3> groundTris;

    static void LoadGround()
    {
        groundTris = new List<Vector3>();
        var g = GameObject.Find("ground");
        var mesh = g.GetComponent<MeshCollider>().sharedMesh;
        var vs = mesh.vertices; var ts = mesh.triangles; var m = g.transform.localToWorldMatrix;
        var w = new Vector3[vs.Length];
        for (int i = 0; i < vs.Length; i++) w[i] = m.MultiplyPoint3x4(vs[i]);
        for (int i = 0; i < ts.Length; i += 3)
        {
            Vector3 a = w[ts[i]], b = w[ts[i + 1]], c = w[ts[i + 2]];
            float mnx = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), mxx = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
            float mnz = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), mxz = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
            if (mxx < 95f || mnx > 205f || mxz < 470f || mnz > 560f) continue;
            groundTris.Add(a); groundTris.Add(b); groundTris.Add(c);
        }
    }

    /// <summary>Distance along dir (unit) to the nearest ground triangle, either side, or float.MaxValue.</summary>
    static float RayGround(Vector3 o, Vector3 d, float max)
    {
        float best = max;
        for (int i = 0; i < groundTris.Count; i += 3)
        {
            Vector3 a = groundTris[i], e1 = groundTris[i + 1] - a, e2 = groundTris[i + 2] - a;
            Vector3 p = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-7f) continue;
            float inv = 1f / det;
            Vector3 s = o - a;
            float u = Vector3.Dot(s, p) * inv; if (u < 0f || u > 1f) continue;
            Vector3 q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(d, q) * inv; if (v < 0f || u + v > 1f) continue;
            float t = Vector3.Dot(e2, q) * inv;
            if (t > 1e-4f && t < best) best = t;
        }
        return best < max ? best : float.MaxValue;
    }

    static float OldFloorBelow(Vector3 p)
    {
        float t = RayGround(p, Vector3.down, 60f);
        return t == float.MaxValue ? float.MinValue : p.y - t;
    }

    // ───────────────────────── centreline ─────────────────────────

    static float SFront => (StartX - (DoorX + BendR)) + Mathf.PI * 0.5f * BendR + ((DoorZ - PlateHalf) - (LaneZ + BendR));
    static float SBack => SFront + 2f * PlateHalf;
    static float SEnd => SBack + (RoomEndZ - (DoorZ + PlateHalf));

    /// <summary>Centreline point (xz, y = 0) and horizontal tangent at arc length s.</summary>
    static void Centre(float s, out Vector3 p, out Vector3 tan)
    {
        float l1 = StartX - (DoorX + BendR);
        float l2 = Mathf.PI * 0.5f * BendR;
        if (s <= l1) { p = new Vector3(StartX - s, 0f, LaneZ); tan = Vector3.left; return; }
        if (s <= l1 + l2)
        {
            float phi = (s - l1) / BendR;
            Vector3 c = new Vector3(DoorX + BendR, 0f, LaneZ + BendR);
            p = c + new Vector3(-Mathf.Sin(phi), 0f, -Mathf.Cos(phi)) * BendR;
            tan = new Vector3(-Mathf.Cos(phi), 0f, Mathf.Sin(phi));
            return;
        }
        p = new Vector3(DoorX, 0f, LaneZ + BendR + (s - l1 - l2)); tan = Vector3.forward;
    }

    // ───────────────────────── rings ─────────────────────────

    class Ring
    {
        public float s, a, b;
        public Vector3 O, R, T;      // floor centre (world), right, tangent
        public Vector3[] pts;        // closed loop: arch right->left, then floor left->right
        public bool plate;
    }

    const int ArchN = 12, FloorN = 10;

    /// <summary>Designed floor height: an even ~14 deg ramp from the mouth that is level for the last 3 m to the door.</summary>
    static float Design(float s) => s <= SFront ? Mathf.Lerp(FloorStart, FloorDoor, Mathf.Clamp01(s / (SFront - 3f))) : FloorDoor;

    static List<Ring> BuildRings(StringBuilder log)
    {
        var ss = new List<float>();
        int n1 = Mathf.CeilToInt(SFront / 1.2f);
        for (int i = 0; i <= n1; i++) ss.Add(SFront * i / n1);
        ss.Add(SBack);
        float roomLen = SEnd - SBack;
        // finer rings at the rounded end of the room
        for (float u = 1.2f; u < roomLen - 3.2f; u += 1.2f) ss.Add(SBack + u);
        for (int i = 0; i <= 6; i++) ss.Add(SBack + roomLen - 3.2f + 3.2f * i / 6f);
        ss.Sort();
        for (int i = ss.Count - 1; i > 0; i--) if (ss[i] - ss[i - 1] < 0.2f && Mathf.Abs(ss[i] - SBack) > 0.01f && Mathf.Abs(ss[i] - SFront) > 0.01f) ss.RemoveAt(i);

        var rings = new List<Ring>();
        foreach (float s in ss)
        {
            Centre(s, out var c, out var tan);
            var r = new Ring { s = s, T = tan, R = Vector3.Cross(Vector3.up, tan).normalized };
            r.plate = Mathf.Abs(s - SFront) < 0.01f || Mathf.Abs(s - SBack) < 0.01f;
            float design = Design(s);
            float clear = Mathf.Lerp(0.03f, 0.12f, Mathf.Clamp01(s / 2f));
            float old = OldFloorBelow(new Vector3(c.x, Mathf.Max(design, 50f) + 3f, c.z));
            // the mouth sits in a V-shaped gully: start on the old floor, then flatten the walking strip over ~6 m
            Vector3 rr = Vector3.Cross(Vector3.up, tan).normalized;
            float oldMax = old;
            foreach (float x in new[] { -2f, -1f, 1f, 2f })
                oldMax = Mathf.Max(oldMax, OldFloorBelow(new Vector3(c.x, Mathf.Max(design, 50f) + 3f, c.z) + rr * x));
            float flat = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s / 6f));
            r.O = new Vector3(c.x, Mathf.Max(design, Mathf.Lerp(old, oldMax, flat) + clear), c.z);
            // cross-section size
            if (s <= SFront)
            {
                float f = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s / 12f));
                r.a = Mathf.Lerp(14f, 3.2f, f); r.b = Mathf.Lerp(26f, 4.9f, f);
                float doorBlend = Mathf.Clamp01((SFront - s) / 4f);
                r.a = Mathf.Lerp(3.3f, r.a, doorBlend); r.b = Mathf.Lerp(4.7f, r.b, doorBlend);
            }
            else
            {
                float u = s - SBack;
                float g = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 3f));
                r.a = Mathf.Lerp(3.3f, 4.4f, g); r.b = Mathf.Lerp(4.7f, 5.4f, g);
                float endU = roomLen - 4.2f;
                if (u > endU)
                {
                    float k = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((u - endU) / 4.2f, 2f)));
                    k = Mathf.Max(k, 0.08f);
                    r.a *= k; r.b *= Mathf.Max(k, 0.08f);
                }
            }
            rings.Add(r);
        }
        // smooth the floor height, never below the old floor
        for (int pass = 0; pass < 3; pass++)
        {
            var ys = new float[rings.Count];
            for (int i = 0; i < rings.Count; i++)
            {
                float sum = 0; int cnt = 0;
                for (int k = -1; k <= 1; k++) { int j = i + k; if (j < 0 || j >= rings.Count || rings[j].s > SFront + 0.01f != rings[i].s > SFront + 0.01f) continue; sum += rings[j].O.y; cnt++; }
                ys[i] = sum / cnt;
            }
            for (int i = 0; i < rings.Count; i++)
            {
                var r = rings[i];
                float old = OldFloorBelow(new Vector3(r.O.x, ys[i] + 3f, r.O.z));
                float clear = Mathf.Lerp(0.03f, 0.12f, Mathf.Clamp01(r.s / 2f));
                r.O.y = Mathf.Max(ys[i], old + clear);
            }
        }
        foreach (var r in rings) MakeRingPoints(r);
        // slope report
        float maxSlope = 0; float at = 0;
        for (int i = 1; i < rings.Count; i++)
        {
            float dh = Mathf.Abs(rings[i].O.y - rings[i - 1].O.y), ds = Mathf.Max(0.01f, rings[i].s - rings[i - 1].s);
            float sl = Mathf.Atan2(dh, ds) * Mathf.Rad2Deg; if (sl > maxSlope) { maxSlope = sl; at = rings[i].s; }
        }
        log.AppendLine("rings " + rings.Count + " sFront " + F(SFront) + " sEnd " + F(SEnd) + " max floor slope " + F(maxSlope) + " deg at s " + F(at));
        return rings;
    }

    static void MakeRingPoints(Ring r)
    {
        int M = ArchN + 1 + FloorN - 1;
        r.pts = new Vector3[M];
        // floor width limited by the old walls
        float aEff = r.a;
        foreach (float h in new[] { 1.5f, 2.5f })
            foreach (float sg in new[] { 1f, -1f })
            {
                float t = RayGround(r.O + Vector3.up * h, r.R * sg, r.a + 2f);
                if (t != float.MaxValue) aEff = Mathf.Min(aEff, t - Margin - 0.05f);
            }
        aEff = Mathf.Max(aEff, 0.3f);
        float bEff = r.b;
        float noiseAmp = r.plate ? 0f : Mathf.Lerp(0.12f, 0.42f, Mathf.Clamp01(Mathf.Min(Mathf.Abs(r.s - SFront), Mathf.Abs(r.s - SBack)) / 2.5f));
        if (r.a < 1.2f) noiseAmp *= r.a / 1.2f;
        Vector3 Ci = r.O + Vector3.up * Mathf.Min(1.6f, bEff * 0.4f);
        for (int j = 0; j <= ArchN; j++)
        {
            float phi = Mathf.PI * j / ArchN;
            float cx = Mathf.Cos(phi), sy = Mathf.Sin(phi);
            float x = aEff * Mathf.Sign(cx) * Mathf.Pow(Mathf.Abs(cx), 0.75f);
            float y = bEff * Mathf.Pow(Mathf.Abs(sy), 0.85f);
            Vector2 p2 = new Vector2(x, y);
            Vector2 c0 = new Vector2(0f, bEff * 0.3f);
            Vector2 dir = (p2 - c0).normalized;
            float nz = (Mathf.PerlinNoise(r.s * 0.42f + 3.1f, j * 0.77f + 11.3f) - 0.5f) * 2f;
            float amp = noiseAmp * (j == 0 || j == ArchN ? 0.4f : 1f);
            p2 += dir * nz * amp;
            if (j == 0 || j == ArchN) p2.y = 0f;
            Vector3 P = r.O + r.R * p2.x + Vector3.up * p2.y;
            if (j == 0 || j == ArchN)
            {
                float of = OldFloorBelow(P + Vector3.up * 3f);
                P.y = Mathf.Max(P.y, of + 0.12f);
            }
            else
            {
                Vector3 d = P - Ci; float dist = d.magnitude;
                if (dist > 0.01f)
                {
                    float t = RayGround(Ci, d / dist, dist + Margin + 0.5f);
                    if (t != float.MaxValue && t - Margin < dist) P = Ci + d / dist * Mathf.Max(0.2f, t - Margin);
                }
            }
            r.pts[j] = P;
        }
        for (int k = 1; k < FloorN; k++)
        {
            float x = -aEff + 2f * aEff * k / FloorN;
            Vector3 P = r.O + r.R * x;
            // the old floor under this point and half a step to each side (it can be V-shaped between points)
            float of = OldFloorBelow(P + Vector3.up * 3f);
            // (side points only: raising the walking line to the V's sides makes a cross-slope the capsule snags on)
            if (Mathf.Abs(x) >= 1.0f)
            {
                float half = aEff / FloorN;
                of = Mathf.Max(of, OldFloorBelow(P + r.R * half + Vector3.up * 3f), OldFloorBelow(P - r.R * half + Vector3.up * 3f));
                of = Mathf.Max(of, OldFloorBelow(P + r.T * 0.6f + Vector3.up * 3f), OldFloorBelow(P - r.T * 0.6f + Vector3.up * 3f));
            }
            P.y = Mathf.Max(P.y + (Mathf.PerlinNoise(r.s * 0.9f, k * 1.7f) - 0.5f) * 0.06f, of + 0.12f);
            r.pts[ArchN + k] = P;
        }
    }

    // ───────────────────────── triangle collectors ─────────────────────────

    class Tris
    {
        public readonly List<Vector3> v = new List<Vector3>();
        /// <summary>Adds a triangle whose front faces toward 'toward' (or away from it when away = true).</summary>
        public void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 refPoint, bool away = false)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) return;
            Vector3 g = (a + b + c) / 3f;
            bool facesRef = Vector3.Dot(n, refPoint - g) > 0f;
            if (facesRef == away) { var tmp = b; b = c; c = tmp; }
            v.Add(a); v.Add(b); v.Add(c);
        }
        public void AddBoth(Vector3 a, Vector3 b, Vector3 c)
        {
            if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-10f) return;
            v.Add(a); v.Add(b); v.Add(c); v.Add(a); v.Add(c); v.Add(b);
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 refPoint, bool away = false)
        { Add(a, b, c, refPoint, away); Add(a, c, d, refPoint, away); }
    }

    static UnityEngine.Mesh FlatMesh(string name, Tris t)
    {
        var verts = new Vector3[t.v.Count]; var norms = new Vector3[t.v.Count]; var idx = new int[t.v.Count];
        for (int i = 0; i < t.v.Count; i += 3)
        {
            Vector3 a = t.v[i] - RootPos, b = t.v[i + 1] - RootPos, c = t.v[i + 2] - RootPos;
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            verts[i] = a; verts[i + 1] = b; verts[i + 2] = c;
            norms[i] = norms[i + 1] = norms[i + 2] = n;
            idx[i] = i; idx[i + 1] = i + 1; idx[i + 2] = i + 2;
        }
        var m = new UnityEngine.Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.vertices = verts; m.normals = norms; m.triangles = idx; m.RecalculateBounds();
        return m;
    }

    static UnityEngine.Mesh WeldedMesh(string name, Tris t)
    {
        var map = new Dictionary<Vector3, int>(); var verts = new List<Vector3>(); var idx = new List<int>();
        foreach (var p in t.v)
        {
            Vector3 q = p - RootPos;
            if (!map.TryGetValue(q, out int i)) { i = verts.Count; map[q] = i; verts.Add(q); }
            idx.Add(i);
        }
        var m = new UnityEngine.Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(verts); m.SetTriangles(idx, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static UnityEngine.Mesh SaveMesh(UnityEngine.Mesh m, string file)
    {
        string path = Dir + "/" + file + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (existing == null) { AssetDatabase.CreateAsset(m, path); return m; }
        existing.Clear();
        existing.indexFormat = m.indexFormat;
        existing.SetVertices(m.vertices);
        if (m.normals != null && m.normals.Length == m.vertexCount) existing.SetNormals(m.normals);
        if (m.uv != null && m.uv.Length == m.vertexCount) existing.uv = m.uv;
        existing.SetTriangles(m.triangles, 0); existing.RecalculateBounds();
        existing.name = file;
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(m);
        return existing;
    }

    // ───────────────────────── shell, plates, details ─────────────────────────

    static Vector3 Axis(Ring r) => r.O + Vector3.up * Mathf.Max(0.3f, r.b * 0.4f);

    static void BuildShell(List<Ring> rings, Tris shell, Tris plates)
    {
        int M = rings[0].pts.Length;
        for (int i = 0; i < rings.Count - 1; i++)
        {
            Ring r0 = rings[i], r1 = rings[i + 1];
            if (r0.plate && r1.plate) continue; // the pocket between the plates is closed below by the floor band only
            Vector3 axis = (Axis(r0) + Axis(r1)) * 0.5f;
            for (int k = 0; k < M; k++)
            {
                int k1 = (k + 1) % M;
                shell.Quad(r0.pts[k], r0.pts[k1], r1.pts[k1], r1.pts[k], axis);
            }
        }
        // pocket between the plates: outer band (all but the floor under the opening is hidden; keep it closed)
        int fi = rings.FindIndex(r => r.plate);
        {
            Ring r0 = rings[fi], r1 = rings[fi + 1];
            Vector3 axis = (Axis(r0) + Axis(r1)) * 0.5f;
            for (int k = 0; k < M; k++)
            {
                int k1 = (k + 1) % M;
                shell.Quad(r0.pts[k], r0.pts[k1], r1.pts[k1], r1.pts[k], axis);
            }
            Plate(r0, plates); Plate(r1, plates);
            // lintel underside between the plates
            Vector3 o = (r0.O + r1.O) * 0.5f; o.y = FloorDoor;
            Vector3 R = r0.R, T = r0.T;
            Vector3 a = o + R * (-OpenW * 0.5f) + Vector3.up * OpenH - T * PlateHalf;
            Vector3 b = o + R * (OpenW * 0.5f) + Vector3.up * OpenH - T * PlateHalf;
            plates.AddBoth(a, b, b + T * 2f * PlateHalf); plates.AddBoth(a, b + T * 2f * PlateHalf, a + T * 2f * PlateHalf);
        }
        // round end cap
        Ring last = rings[rings.Count - 1];
        Vector3 tip = last.O + last.T * 0.35f + Vector3.up * Mathf.Max(0.1f, last.b * 0.4f);
        Vector3 inside = Axis(rings[rings.Count - 2]);
        for (int k = 0; k < M; k++) shell.Add(last.pts[k], last.pts[(k + 1) % M], tip, inside);
    }

    /// <summary>A double-sided wall across the ring with the door opening (rectangle, floor to OpenH) cut out.</summary>
    static void Plate(Ring r, Tris plates)
    {
        int M = r.pts.Length;
        Vector3 O = new Vector3(r.O.x, FloorDoor, r.O.z);
        var poly = new Vector2[M];
        for (int k = 0; k < M; k++) { Vector3 d = r.pts[k] - O; poly[k] = new Vector2(Vector3.Dot(d, r.R), d.y); }
        Vector2 C = new Vector2(0f, 1.7f);
        float hw = OpenW * 0.5f, bottom = -0.3f;
        var angles = new List<float>();
        foreach (var p in poly) angles.Add(Mathf.Atan2(p.y - C.y, p.x - C.x));
        foreach (var p in new[] { new Vector2(hw, OpenH), new Vector2(-hw, OpenH), new Vector2(-hw, bottom), new Vector2(hw, bottom) })
            angles.Add(Mathf.Atan2(p.y - C.y, p.x - C.x));
        angles.Sort();
        for (int i = 0; i < angles.Count; i++)
        {
            float a0 = angles[i], a1 = i + 1 < angles.Count ? angles[i + 1] : angles[0] + 2f * Mathf.PI;
            if (a1 - a0 < 1e-4f) continue;
            Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
            Vector2 in0 = C + d0 * RayRect(C, d0, hw, bottom, OpenH), in1 = C + d1 * RayRect(C, d1, hw, bottom, OpenH);
            if (in0.y < bottom + 0.01f && in1.y < bottom + 0.01f) continue; // under the opening: no wall
            float o0 = RayPoly(C, d0, poly), o1 = RayPoly(C, d1, poly);
            if (o0 == float.MaxValue || o1 == float.MaxValue) continue;
            Vector2 out0 = C + d0 * o0, out1 = C + d1 * o1;
            System.Func<Vector2, Vector3> W = q => O + r.R * q.x + Vector3.up * q.y;
            plates.AddBoth(W(in0), W(out0), W(out1)); plates.AddBoth(W(in0), W(out1), W(in1));
        }
    }

    static float RayRect(Vector2 c, Vector2 d, float hw, float bottom, float top)
    {
        float best = float.MaxValue;
        if (Mathf.Abs(d.x) > 1e-6f) { float t = ((d.x > 0 ? hw : -hw) - c.x) / d.x; float y = c.y + d.y * t; if (t > 0 && y >= bottom - 1e-4f && y <= top + 1e-4f) best = Mathf.Min(best, t); }
        if (Mathf.Abs(d.y) > 1e-6f) { float t = ((d.y > 0 ? top : bottom) - c.y) / d.y; float x = c.x + d.x * t; if (t > 0 && x >= -hw - 1e-4f && x <= hw + 1e-4f) best = Mathf.Min(best, t); }
        return best;
    }

    static float RayPoly(Vector2 c, Vector2 d, Vector2[] poly)
    {
        float best = float.MaxValue;
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 a = poly[i], b = poly[(i + 1) % poly.Length], e = b - a;
            float den = d.x * e.y - d.y * e.x;
            if (Mathf.Abs(den) < 1e-8f) continue;
            Vector2 ac = a - c;
            float t = (ac.x * e.y - ac.y * e.x) / den;
            float u = (ac.x * d.y - ac.y * d.x) / den;
            if (t > 1e-4f && u >= -1e-4f && u <= 1f + 1e-4f) best = Mathf.Min(best, t);
        }
        return best;
    }

    static void BuildDetails(List<Ring> rings, Tris det, StringBuilder log)
    {
        var rng = new System.Random(20261116);
        int stal = 0, fins = 0;
        for (int i = 1; i < rings.Count - 2; i++)
        {
            var r = rings[i];
            if (r.plate || r.a < 2.4f || r.a > 6f) continue;
            if (Mathf.Abs(r.s - SFront) < 1.5f || Mathf.Abs(r.s - SBack) < 1.5f) continue;
            Vector3 axis = Axis(r);
            // stalactites from the upper arch
            for (int j = 3; j <= ArchN - 3; j++)
            {
                if (rng.NextDouble() > 0.32) continue;
                Vector3 P = Vector3.Lerp(r.pts[j], rings[i + 1].pts[j], (float)rng.NextDouble());
                float room = P.y - r.O.y - 2.75f;
                float L = Mathf.Min(0.5f + (float)rng.NextDouble() * 1.1f, room);
                if (L < 0.35f) continue;
                float rb = 0.16f + (float)rng.NextDouble() * 0.2f;
                Vector3 baseC = P + (axis - P).normalized * 0.05f + Vector3.up * 0.25f;
                Vector3 tipP = P + Vector3.down * L + new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 0.12f;
                float rot = (float)rng.NextDouble() * 6.28f;
                var ring = new Vector3[5];
                for (int q = 0; q < 5; q++) { float an = rot + q * 6.2832f / 5f; ring[q] = baseC + new Vector3(Mathf.Cos(an), 0f, Mathf.Sin(an)) * rb * (0.8f + 0.4f * (float)rng.NextDouble()); }
                Vector3 mid = (baseC + tipP) * 0.5f;
                for (int q = 0; q < 5; q++) det.Add(ring[q], ring[(q + 1) % 5], tipP, mid, true);
                stal++;
            }
            // rock fins on the upper walls (above head height, visual only)
            foreach (int j in new[] { 2, 3, ArchN - 4, ArchN - 3 })
            {
                if (rng.NextDouble() > 0.22) continue;
                Vector3 W1 = r.pts[j], W2 = r.pts[j + 1];
                if (Mathf.Min(W1.y, W2.y) - r.O.y < 2.35f) continue;
                Vector3 n = (axis - (W1 + W2) * 0.5f); n.y = 0; n.Normalize();
                float d = 0.25f + (float)rng.NextDouble() * 0.3f, w = 0.18f;
                Vector3 T = r.T;
                Vector3 A1 = W1 + n * d, A2 = W2 + n * d * 0.5f;
                Vector3 ctr = (W1 + W2) * 0.5f + n * d * 0.3f;
                det.Quad(W1 - T * w, W2 - T * w, A2, A1, ctr, true);
                det.Quad(W1 + T * w, A1, A2, W2 + T * w, ctr, true);
                det.Add(W1 - T * w, A1, W1 + T * w, ctr, true);
                det.Add(W2 - T * w, W2 + T * w, A2, ctr, true);
                fins++;
            }
        }
        log.AppendLine("stalactites " + stal + " fins " + fins);
    }

    // ───────────────────────── materials ─────────────────────────

    static Material CopyMat(string src, string dst, System.Action<Material> edit)
    {
        string path = Dir + "/" + dst + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            if (!AssetDatabase.CopyAsset(src, path)) throw new System.Exception("copy failed " + src);
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
        }
        edit(m); EditorUtility.SetDirty(m);
        return m;
    }

    // ───────────────────────── build ─────────────────────────

    [MenuItem("Tools/Reliquary/Secret Cave/Build (rock shell + rune door + room)")]
    public static void BuildMenu() { Debug.Log(Build()); }

    public static string Build()
    {
        if (EditorApplication.isPlaying) return "stop Play first";
        var log = new StringBuilder();
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Game/Art/Hub", "SecretCave");
        LoadGround();
        log.AppendLine("ground tris in region " + groundTris.Count / 3);

        var rock = CopyMat("Assets/_Game/Art/Hub/Materials/Hub_StoneDamp.mat", "SecretCave_Rock", m =>
        {
            m.SetColor("_BaseColor", new Color(0.46f, 0.47f, 0.48f)); m.SetFloat("_Scale", 0.16f);
            m.SetFloat("_MossAmount", 0.07f); m.SetFloat("_DampBaseY", 52f); m.SetFloat("_DampHeight", 3f); m.SetFloat("_DampAmount", 0.45f);
        });
        var doorStone = CopyMat("Assets/_Game/Art/Hub/Materials/Hub_StoneCarved.mat", "SecretCave_DoorStone", m =>
        {
            m.SetColor("_BaseColor", new Color(0.60f, 0.61f, 0.58f)); m.SetFloat("_MossAmount", 0.05f); m.SetFloat("_DampAmount", 0.1f);
        });
        var runeMat = CopyMat("Assets/_Game/Art/Hub/Runes/RuneAtlasGlow.mat", "SecretCave_RuneEmerald", m =>
        {
            m.SetColor("_Color", new Color(0.22f, 1.55f, 0.62f)); m.SetColor("_DormantColor", new Color(0.17f, 0.24f, 0.21f)); m.SetFloat("_Glow", 0f);
        });
        var runeSolid = CopyMat("Assets/_Game/Art/Hub/Runes/RuneSolidGlow.mat", "SecretCave_RuneSolidEmerald", m =>
        {
            m.SetColor("_Color", new Color(0.22f, 1.55f, 0.62f)); m.SetColor("_DormantColor", new Color(0.17f, 0.24f, 0.21f)); m.SetFloat("_Glow", 0f);
        });
        var emerald = CopyMat("Assets/_Game/Art/Hub/Temple/A4/Materials/A4_Vine.mat", "SecretCave_Emerald", m =>
        {
            m.SetColor("_BaseColor", new Color(0.06f, 0.42f, 0.22f)); m.SetFloat("_Smoothness", 0.55f);
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.1f, 1.1f, 0.45f) * 0.12f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        });
        // the Synty vines sample a brown/gold part of the shared temple atlas: give them a plain leaf-green copy instead
        vineMat = CopyMat("Assets/_Game/Art/Hub/Temple/A4/Materials/A4_Vine.mat", "SecretCave_Vine", m =>
        {
            m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", new Color(0.30f, 0.66f, 0.20f)); m.SetFloat("_Smoothness", 0.15f);
            m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black);
        });
        var dustMat = CopyMat("Assets/_Game/Art/Hub/Materials/Hub_Firefly.mat", "SecretCave_Dust", m =>
        {
            m.SetColor("_BaseColor", new Color(0.86f, 0.80f, 0.68f, 0.55f));
        });

        var rings = BuildRings(log);
        var shell = new Tris(); var plates = new Tris(); var det = new Tris();
        BuildShell(rings, shell, plates);
        BuildDetails(rings, det, log);

        // visual shell = tube + plates (flat shaded); collision = tube + plates (welded, double-sided plates)
        var visual = new Tris(); visual.v.AddRange(shell.v); visual.v.AddRange(plates.v);
        var col = new Tris(); col.v.AddRange(shell.v); col.v.AddRange(plates.v);
        var shellMesh = SaveMesh(FlatMesh("SecretCave_Shell", visual), "SecretCave_Shell");
        var colMesh = SaveMesh(WeldedMesh("SecretCave_ShellCollision", col), "SecretCave_ShellCollision");
        var detMesh = SaveMesh(FlatMesh("SecretCave_Details", det), "SecretCave_Details");
        log.AppendLine("shell tris " + shell.v.Count / 3 + " plate tris " + plates.v.Count / 3 + " detail tris " + det.v.Count / 3);

        // scene
        var old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject(RootName);
        root.transform.position = RootPos;

        var shellGo = new GameObject("Shell");
        shellGo.transform.SetParent(root.transform, false);
        shellGo.AddComponent<MeshFilter>().sharedMesh = shellMesh;
        shellGo.AddComponent<MeshRenderer>().sharedMaterial = rock;
        shellGo.AddComponent<MeshCollider>().sharedMesh = colMesh;

        var detGo = new GameObject("Details_StalactitesFins");
        detGo.transform.SetParent(root.transform, false);
        detGo.AddComponent<MeshFilter>().sharedMesh = detMesh;
        detGo.AddComponent<MeshRenderer>().sharedMaterial = rock;

        PlaceVines(root.transform, rings, log);
        PlaceLights(root.transform, rings);
        var door = BuildDoor(root.transform, doorStone, runeMat, emerald, dustMat, log, out var roomRunes, out var roomInlays, out var roomLight);
        BuildRoom(root.transform, doorStone, runeSolid, emerald, door, roomRunes, roomInlays, roomLight);

        // hide the old pink slab (kept in ground.fbx, untouched)
        var cd = GameObject.Find("ground").transform.Find("cave_door");
        if (cd != null) { var mr = cd.GetComponent<MeshRenderer>(); if (mr.enabled) { mr.enabled = false; log.AppendLine("ground/cave_door MeshRenderer disabled (revert: enable it)"); } }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.scene);
        return log.ToString();
    }

    static void PlaceVines(Transform root, List<Ring> rings, StringBuilder log)
    {
        var parent = new GameObject("Vines").transform; parent.SetParent(root, false);
        string kit = "Assets/_Game/Art/Hub/Kit/SyntyTemples/Prefabs/Props/";
        var rng = new System.Random(5117);
        int count = 0;
        System.Func<string, GameObject> load = n => AssetDatabase.LoadAssetAtPath<GameObject>(kit + n + ".prefab");
        string[] hang = { "ST_Prop_Vine_06", "ST_Prop_Vine_07", "ST_Prop_Vine_04", "ST_Prop_Vine_03" };
        for (int i = 2; i < rings.Count - 3; i++)
        {
            var r = rings[i];
            if (r.plate || r.a > 6f || r.a < 2.5f) continue;
            if (Mathf.Abs(r.s - SFront) < 1.2f || Mathf.Abs(r.s - SBack) < 0.8f) continue;
            Vector3 axis = Axis(r);
            // wall vine every ~5 m, alternating sides
            if (i % 4 == 0)
            {
                bool right = (i / 4) % 2 == 0;
                int j = right ? 1 : ArchN - 1;
                Vector3 W = r.pts[j]; Vector3 n = axis - W; n.y = 0; n.Normalize();
                var go = (GameObject)PrefabUtility.InstantiatePrefab(load("ST_Prop_Vine_Wall_01"), parent);
                go.transform.position = new Vector3(W.x, r.O.y - 0.1f, W.z) + n * 0.12f;
                go.transform.rotation = Quaternion.LookRotation(-n, Vector3.up);
                go.transform.localScale = Vector3.one * (0.5f + 0.15f * (float)rng.NextDouble());
                count++;
            }
            // hanging strands from the upper side walls
            if (i % 3 == 1)
            {
                int j = rng.NextDouble() < 0.5 ? 3 : ArchN - 3;
                Vector3 P = r.pts[j]; Vector3 n = axis - P; n.y = 0; n.Normalize();
                float hangRoom = P.y - r.O.y - 2.25f;
                if (hangRoom < 0.8f) continue;
                var pf = load(hang[rng.Next(hang.Length)]);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
                float h = 4.5f;
                foreach (var rr in go.GetComponentsInChildren<Renderer>()) h = rr.bounds.size.y;
                float sc = Mathf.Clamp(Mathf.Min(hangRoom, 2.4f) / Mathf.Max(0.5f, h), 0.25f, 0.8f);
                go.transform.position = P + n * 0.25f + Vector3.up * 0.15f;
                go.transform.rotation = Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(0f, 0f, 180f);
                go.transform.localScale = Vector3.one * sc;
                count++;
            }
        }
        foreach (var c in parent.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        foreach (var r in parent.GetComponentsInChildren<Renderer>())
        {
            var ms = r.sharedMaterials; for (int k = 0; k < ms.Length; k++) ms[k] = vineMat; r.sharedMaterials = ms;
        }
        log.AppendLine("vines " + count);
    }

    static Material vineMat;

    static Light MakeLight(Transform parent, string name, Vector3 world, Color c, float intensity, float range)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = world;
        var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
        return l;
    }

    static void PlaceLights(Transform root, List<Ring> rings)
    {
        var parent = new GameObject("Lights").transform; parent.SetParent(root, false);
        foreach (var (s, col, inten) in new[] { (8f, new Color(0.85f, 0.88f, 0.95f), 1.2f), (16f, new Color(0.78f, 0.86f, 1f), 1.5f), (30f, new Color(0.72f, 0.92f, 0.85f), 1.7f), (44f, new Color(0.74f, 0.9f, 0.82f), 1.7f) })
        {
            Ring best = rings[0]; foreach (var r in rings) if (Mathf.Abs(r.s - s) < Mathf.Abs(best.s - s)) best = r;
            MakeLight(parent, "CaveLight_" + s.ToString("F0", Inv), best.O + Vector3.up * Mathf.Min(3.4f, best.b * 0.7f), col, inten, 12f);
        }
    }

    static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool collider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name; go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos; go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject Band(Transform parent, string name, RuneLibrary lib, RuneSequence.Registry reg, int len, float h, float gap, bool vertical, Vector3 localPos, Material mat)
    {
        var ids = RuneSequence.Band(len, lib.glyphs.Count, RuneSequence.SeedFrom("SecretCave/" + name), reg);
        var mesh = SaveMesh(RuneMeshBuilder.BuildBand(lib, ids, h, gap, vertical, name), "SecretCave_" + name);
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = localPos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    static SecretCaveDoor BuildDoor(Transform root, Material stone, Material runeMat, Material emerald, Material dustMat, StringBuilder log,
        out List<Renderer> runes, out List<Renderer> inlays, out List<Light> lights)
    {
        var lib = AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset");
        var reg = new RuneSequence.Registry();
        runes = new List<Renderer>(); inlays = new List<Renderer>(); lights = new List<Light>();

        var doorGo = new GameObject("RuneDoor");
        doorGo.transform.SetParent(root, false);
        doorGo.transform.position = new Vector3(DoorX, FloorDoor, DoorZ);
        doorGo.transform.rotation = Quaternion.identity; // tunnel side is -Z
        var d = doorGo.transform;

        float frontZ = -PlateHalf;
        // frame (in front of the front plate): two pillars + lintel, with emerald inlays and a rune band
        var frame = new GameObject("Frame").transform; frame.SetParent(d, false);
        float pw = 0.5f, pd = 0.35f;
        Box(frame, "PillarL", new Vector3(-(OpenW * 0.5f + pw * 0.5f), (OpenH + 0.5f) * 0.5f, frontZ - pd * 0.5f), new Vector3(pw, OpenH + 0.5f, pd), stone, true);
        Box(frame, "PillarR", new Vector3(OpenW * 0.5f + pw * 0.5f, (OpenH + 0.5f) * 0.5f, frontZ - pd * 0.5f), new Vector3(pw, OpenH + 0.5f, pd), stone, true);
        Box(frame, "Lintel", new Vector3(0f, OpenH + 0.3f, frontZ - pd * 0.5f), new Vector3(OpenW + 2f * pw + 0.3f, 0.6f, pd + 0.05f), stone, true);
        foreach (float sx in new[] { -1f, 1f })
            inlays.Add(Box(frame, sx < 0 ? "InlayL" : "InlayR", new Vector3(sx * (OpenW * 0.5f + pw * 0.5f), 1.75f, frontZ - pd - 0.012f), new Vector3(0.07f, 3.0f, 0.02f), emerald, false).GetComponent<Renderer>());
        inlays.Add(Box(frame, "InlayTop", new Vector3(0f, OpenH + 0.06f, frontZ - pd - 0.04f), new Vector3(OpenW + 0.6f, 0.06f, 0.02f), emerald, false).GetComponent<Renderer>());
        runes.Add(Band(frame, "LintelRunes", lib, reg, 7, 0.28f, 0.1f, false, new Vector3(0f, OpenH + 0.33f, frontZ - pd - 0.04f), runeMat).GetComponent<Renderer>());

        // leaves (between the plates), each with a vertical rune band and an emerald seam strip
        var leaves = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            float sx = i == 0 ? -1f : 1f;
            float lw = OpenW * 0.5f + 0.02f;
            var leaf = new GameObject(i == 0 ? "LeafLeft" : "LeafRight").transform;
            leaf.SetParent(d, false); leaf.localPosition = new Vector3(sx * lw * 0.5f, 0f, 0f);
            Box(leaf, "Slab", new Vector3(0f, (OpenH + 0.1f) * 0.5f - 0.05f, 0f), new Vector3(lw, OpenH + 0.1f, 0.3f), stone, true);
            runes.Add(Band(leaf, i == 0 ? "LeafRunesL" : "LeafRunesR", lib, reg, 5, 0.36f, 0.14f, true, new Vector3(0f, 1.85f, -0.161f), runeMat).GetComponent<Renderer>());
            inlays.Add(Box(leaf, "Seam", new Vector3(-sx * (lw * 0.5f - 0.05f), 1.75f, -0.158f), new Vector3(0.04f, 3.1f, 0.012f), emerald, false).GetComponent<Renderer>());
            leaves[i] = leaf;
        }

        // dust that drifts out of the seam and the pockets while the leaves slide
        var dustGo = new GameObject("Dust"); dustGo.transform.SetParent(d, false); dustGo.transform.localPosition = new Vector3(0f, 1.6f, frontZ - 0.25f);
        var ps = dustGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.loop = true; main.playOnAwake = true; main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.18f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.075f);
        main.startColor = new Color(0.88f, 0.82f, 0.70f, 0.6f);
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = -0.004f; main.maxParticles = 220;
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(OpenW + 1.2f, 3.2f, 0.25f);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f); vel.y = new ParticleSystem.MinMaxCurve(-0.03f, 0.05f); vel.z = new ParticleSystem.MinMaxCurve(-0.28f, -0.06f);
        var col = ps.colorOverLifetime; col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var psr = dustGo.GetComponent<ParticleSystemRenderer>(); psr.sharedMaterial = dustMat; psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // lights: a soft constant one so the sealed door reads, an emerald one that fades up with the runes
        MakeLight(d, "DoorAmbient", d.TransformPoint(new Vector3(0f, 2.6f, -2.2f)), new Color(0.75f, 0.9f, 0.85f), 0.9f, 8f);
        lights.Add(MakeLight(d, "DoorGlow", d.TransformPoint(new Vector3(0f, 2.2f, -1.1f)), new Color(0.3f, 1f, 0.55f), 0f, 7f));

        var door = doorGo.AddComponent<SecretCaveDoor>();
        door.Configure(leaves[0], leaves[1], OpenW * 0.5f + 0.06f, runes.ToArray(), inlays.ToArray(), lights.ToArray(), ps,
            new Vector3(0f, 1.2f, frontZ - 1.0f));
        log.AppendLine("door at " + V(doorGo.transform.position) + " opening " + F(OpenW) + " x " + F(OpenH));
        return door;
    }

    static void BuildRoom(Transform root, Material stone, Material runeSolid, Material emerald, SecretCaveDoor door,
        List<Renderer> runes, List<Renderer> inlays, List<Light> lights)
    {
        var lib = AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset");
        var room = new GameObject("SecretRoom").transform; room.SetParent(root, false);
        Vector3 c = new Vector3(DoorX, FloorDoor, 519f);
        room.position = c;

        var ids = RuneSequence.Band(14, lib.glyphs.Count, RuneSequence.SeedFrom("SecretCave/RoomCircle"), null);
        var ringMesh = SaveMesh(RuneMeshBuilder.BuildRing(lib, ids, 1.75f, 0.42f, 0.03f, "SecretCave_RoomRuneCircle"), "SecretCave_RoomRuneCircle");
        var ringGo = new GameObject("RuneCircle"); ringGo.transform.SetParent(room, false);
        ringGo.transform.localPosition = new Vector3(0f, 0.035f, 0f); ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ringGo.AddComponent<MeshFilter>().sharedMesh = ringMesh;
        var rr = ringGo.AddComponent<MeshRenderer>(); rr.sharedMaterial = runeSolid; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        runes.Add(rr);

        // octagonal pedestal with an emerald crystal
        var t = new Tris(); int n = 8; float rad = 0.42f, h = 0.95f;
        Vector3 pc = c + Vector3.up * (h * 0.5f);
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
            float r0 = (i % 2 == 0) ? rad : rad * 0.94f, r1 = ((i + 1) % 2 == 0) ? rad : rad * 0.94f;
            Vector3 b0 = c + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r0, b1 = c + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r1;
            Vector3 t0 = b0 * 0.85f + c * 0.15f + Vector3.up * h, t1 = b1 * 0.85f + c * 0.15f + Vector3.up * h;
            t.Quad(b0, b1, t1, t0, pc, true);
            t.Add(t0, t1, c + Vector3.up * h, c, true);
        }
        var pedMesh = SaveMesh(FlatMesh("SecretCave_Pedestal", t), "SecretCave_Pedestal");
        var ped = new GameObject("Pedestal"); ped.transform.SetParent(room, false); ped.transform.position = RootPos;
        ped.AddComponent<MeshFilter>().sharedMesh = pedMesh; ped.AddComponent<MeshRenderer>().sharedMaterial = stone;
        var cap = ped.AddComponent<CapsuleCollider>(); cap.center = c + Vector3.up * 0.5f - RootPos; cap.radius = rad; cap.height = 1.0f;

        var ct = new Tris(); Vector3 cc = c + Vector3.up * (h + 0.32f);
        Vector3 top = cc + Vector3.up * 0.3f, bot = cc + Vector3.down * 0.22f;
        for (int i = 0; i < 6; i++)
        {
            float a0 = i * Mathf.PI / 3f, a1 = (i + 1) * Mathf.PI / 3f;
            Vector3 p0 = cc + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * 0.14f, p1 = cc + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * 0.14f;
            ct.Add(p0, p1, top, cc, true); ct.Add(p0, p1, bot, cc, true);
        }
        var crysMesh = SaveMesh(FlatMesh("SecretCave_Crystal", ct), "SecretCave_Crystal");
        var crys = new GameObject("Crystal"); crys.transform.SetParent(room, false); crys.transform.position = RootPos;
        crys.AddComponent<MeshFilter>().sharedMesh = crysMesh;
        var crr = crys.AddComponent<MeshRenderer>(); crr.sharedMaterial = emerald; inlays.Add(crr);

        MakeLight(room, "RoomAmbient", c + new Vector3(0f, 3.6f, -2.5f), new Color(0.7f, 0.85f, 0.85f), 0.5f, 10f);
        lights.Add(MakeLight(room, "RoomGlow", c + Vector3.up * 2.2f, new Color(0.3f, 1f, 0.55f), 0f, 9f));

        // re-register the room renderers with the door (one timeline lights both)
        var so = new SerializedObject(door);
        SetArray(so.FindProperty("runeRenderers"), runes.ToArray());
        SetArray(so.FindProperty("inlayRenderers"), inlays.ToArray());
        SetArray(so.FindProperty("glowLights"), lights.ToArray());
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetArray(SerializedProperty p, Object[] items)
    {
        p.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    // ───────────────────────── checks (edit mode) ─────────────────────────

    /// <summary>Waypoints of the walk test (world), mouth outside -> door front -> room, ending before the pedestal.</summary>
    public static List<Vector3> RoutePoints(bool includeRoom)
    {
        var pts = new List<Vector3> { new Vector3(190f, 0f, 500f), new Vector3(178f, 0f, 499.6f) };
        for (float s = 0f; s <= SFront - 1.3f; s += 2f) { Centre(s, out var p, out _); pts.Add(p); }
        Centre(SFront - 1.3f, out var pf, out _); pts.Add(pf);
        if (includeRoom) { pts.Add(new Vector3(DoorX, 0f, DoorZ + 1.5f)); pts.Add(new Vector3(DoorX, 0f, 514f)); pts.Add(new Vector3(DoorX - 0.6f, 0f, 516.4f)); }
        return pts;
    }

    [MenuItem("Tools/Reliquary/Secret Cave/Audit (capsule, holes, leaks)")]
    public static void AuditMenu() { Debug.Log(Audit(false)); }

    /// <summary>Capsule clearance along the walk line (CC r 0.3 + skin 0.08, 2.31 m incl. step lift), free width,
    /// floor holes and inward leaks. doorOpen samples the door fully open first (edit mode only).</summary>
    public static string Audit(bool doorOpen)
    {
        var sb = new StringBuilder();
        var root = GameObject.Find(RootName); if (root == null) return "no SecretCave";
        var door = root.GetComponentInChildren<SecretCaveDoor>();
        if (door != null && !EditorApplication.isPlaying) door.SampleAt(doorOpen ? 99f : 0f);
        Physics.SyncTransforms();
        var shellCol = root.transform.Find("Shell").GetComponent<MeshCollider>();
        LoadGround();
        int blocked = 0, samples = 0, holes = 0, groundHits = 0, leaks = 0, rays = 0;
        float minFree = 99f, minFreeS = 0f, minHead = 99f, minHeadS = 0f;
        var firstBlocks = new List<string>();
        float sStop = doorOpen ? SEnd - 4.5f : SFront - 0.9f;
        for (float s = 0.6f; s <= sStop; s += 0.25f)
        {
            Centre(s, out var c, out var tan);
            Vector3 R = Vector3.Cross(Vector3.up, tan).normalized;
            if (!Physics.Raycast(new Vector3(c.x, 75f, c.z), Vector3.down, out var down, 40f, ~0, QueryTriggerInteraction.Ignore)) { holes++; continue; }
            // the ray from above hits the shell's outside (single-sided -> ignored) or the floor
            float fy = FloorAt(c, s);
            samples++;
            Vector3 p1 = new Vector3(c.x, fy + 0.43f, c.z), p2 = new Vector3(c.x, fy + 2.31f - 0.38f, c.z);
            var hits = Physics.OverlapCapsule(p1, p2, 0.38f, ~0, QueryTriggerInteraction.Ignore);
            var real = new List<Collider>();
            foreach (var h in hits) if (!(h is CharacterController)) real.Add(h);
            if (real.Count > 0) { blocked++; if (firstBlocks.Count < 6) firstBlocks.Add("s " + F(s) + " " + real[0].name + " @" + V(p1)); }
            // headroom straight up from the floor centre
            if (Physics.Raycast(new Vector3(c.x, fy + 0.2f, c.z), Vector3.up, out var up, 30f, ~0, QueryTriggerInteraction.Ignore))
            { float hd = up.point.y - fy; if (hd < minHead) { minHead = hd; minHeadS = s; } }
            // free width for the capsule
            // contiguous free run from the centre outward (a capsule outside the shell would also read "free")
            int free = 0;
            foreach (float sg in new[] { 1f, -1f })
                for (float x = sg > 0 ? 0f : -0.25f; Mathf.Abs(x) <= 4.001f; x += 0.25f * sg)
                {
                    Vector3 o = new Vector3(c.x, 0, c.z) + R * x;
                    float fyx = FloorAt(o, s); if (fyx == float.MinValue) break;
                    var h2 = Physics.OverlapCapsule(new Vector3(o.x, fyx + 0.43f, o.z), new Vector3(o.x, fyx + 1.8f - 0.38f + 0.35f, o.z), 0.38f, ~0, QueryTriggerInteraction.Ignore);
                    bool ok = true; foreach (var hh in h2) if (!(hh is CharacterController)) ok = false;
                    if (!ok) break;
                    free++;
                }
            float fw = free * 0.25f;
            if (fw < minFree) { minFree = fw; minFreeS = s; }
            // floor holes / old ground poking in: rays down from 1 m over the floor across the width
            for (float x = -2.4f; x <= 2.401f; x += 0.6f)
            {
                Vector3 o = new Vector3(c.x, fy + 1.0f, c.z) + R * x;
                if (Physics.Raycast(o, Vector3.down, out var fh, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                { if (fh.collider.name == "ground") groundHits++; }
                else if (s > 2f) holes++;
            }
            // leaks: rays outward in the ring plane must hit our shell (or door/frame/pedestal) first
            if (Mathf.Abs(s - SFront) > 0.8f && s > 4f)
                for (int k = 0; k < 16; k++)
                {
                    float an = k * Mathf.PI / 15f; // 0..pi: right wall, ceiling, left wall
                    Vector3 dir = (R * Mathf.Cos(an) + Vector3.up * Mathf.Sin(an)).normalized;
                    rays++;
                    if (!Physics.Raycast(new Vector3(c.x, fy + 1.4f, c.z), dir, out var lh, 40f, ~0, QueryTriggerInteraction.Ignore)) { leaks++; continue; }
                    if (lh.collider.name == "ground") leaks++;
                }
        }
        sb.AppendLine("audit door " + (doorOpen ? "OPEN" : "CLOSED") + ": samples " + samples + " capsule-blocked " + blocked
            + " | min free width " + F(minFree) + " m at s " + F(minFreeS) + " | min headroom " + F(minHead) + " m at s " + F(minHeadS)
            + " | floor holes " + holes + " old-ground floor hits " + groundHits + " | wall/ceiling rays " + rays + " leaks " + leaks);
        foreach (var f in firstBlocks) sb.AppendLine("  blocked " + f);
        if (door != null && !EditorApplication.isPlaying) door.SampleAt(0f);
        // other scene objects inside the cave hollow (renderers in the cave box that are not ours / ground)
        var box = new Bounds(new Vector3(150f, 56f, 508f), new Vector3(60f, 26f, 40f));
        var others = new List<string>();
        foreach (var r in Object.FindObjectsByType<Renderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (r.transform.IsChildOf(root.transform) || r.name == "ground" || r.name == "cave_door") continue;
            var b = r.bounds; if (b.size.magnitude > 200f) continue;
            if (box.Contains(b.center) && others.Count < 12) others.Add(r.name + "@" + V(b.center));
        }
        sb.AppendLine("other renderers in the cave box: " + (others.Count == 0 ? "none" : string.Join(", ", others)));
        return sb.ToString();
    }

    /// <summary>The walkable floor under (x, z): first collider hit down from 6 m above the design floor.</summary>
    static float FloorAt(Vector3 xz, float s)
    {
        var o = new Vector3(xz.x, Design(s) + 2.0f, xz.z);
        if (Physics.Raycast(o, Vector3.down, out var h, 12f, ~0, QueryTriggerInteraction.Ignore)) return h.point.y;
        return float.MinValue;
    }

    [MenuItem("Tools/Reliquary/Secret Cave/Force-complete all six levels (Play)")]
    public static void ForceCompleteMenu()
    {
        if (!EditorApplication.isPlaying) { Debug.LogWarning("[SecretCave] Enter Play first: progress is session-only."); return; }
        SecretCaveDoor.ForceCompleteAllLevels();
        Debug.Log("[SecretCave] Requested completion of all six levels (host-authoritative through LevelSession).");
    }
}

/// <summary>
/// Play-mode test driver for the secret cave (call by reflection: Type.GetType("SecretCavePlayTest, Assembly-CSharp-Editor")).
/// Walks the local player along waypoints with PlayerController.TestMoveOverride (the keyboard path), steering by
/// snapping the follow camera to the next waypoint, and records stalls.
/// </summary>
public static class SecretCavePlayTest
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static List<Vector3> route; static int wp; static double until, lastCheck; static Vector3 lastPos;
    static readonly StringBuilder trace = new StringBuilder();
    static int stalls; static float maxY, minY; static string endReason = "";

    static string V(Vector3 v) => v.x.ToString("F1", Inv) + "/" + v.y.ToString("F1", Inv) + "/" + v.z.ToString("F1", Inv);
    static PlayerController Me() => LevelSession.LocalPlayer();

    public static string TeleportOutside()
    {
        var me = Me(); if (me == null) return "no player";
        Vector3 p = new Vector3(192f, 80f, 500f);
        if (Physics.Raycast(p, Vector3.down, out var h, 40f, ~0, QueryTriggerInteraction.Ignore)) p.y = h.point.y + 0.15f;
        me.TestTeleport(p, 270f); LevelSession.SnapCamera(270f);
        return "at " + V(p);
    }

    /// <summary>which: "in" (mouth -> door front), "room" (door -> room), "out" (room/door -> outside).</summary>
    public static string Walk(string which, double seconds)
    {
        var me = Me(); if (me == null) return "no player";
        var all = SecretCaveBuilder.RoutePoints(true);
        int doorFront = SecretCaveBuilder.RoutePoints(false).Count - 1;
        if (which == "in") route = all.GetRange(0, doorFront + 1);
        else if (which == "room") route = all.GetRange(doorFront, all.Count - doorFront);
        else { route = new List<Vector3>(all); route.Reverse(); int start = 0; float best = 1e9f; for (int i = 0; i < route.Count; i++) { float d = Flat(route[i] - me.transform.position).sqrMagnitude; if (d < best) { best = d; start = i; } } route = route.GetRange(start, route.Count - start); }
        wp = 0; stalls = 0; trace.Length = 0; endReason = "running";
        maxY = minY = me.transform.position.y; lastPos = me.transform.position;
        until = EditorApplication.timeSinceStartup + seconds; lastCheck = EditorApplication.timeSinceStartup;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        return "walking " + which + " over " + route.Count + " waypoints from " + V(me.transform.position);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    static void Tick()
    {
        var me = Me();
        if (!EditorApplication.isPlaying || me == null) { Stop("not playing"); return; }
        if (EditorApplication.timeSinceStartup > until) { Stop("timeout at wp " + wp + "/" + route.Count); return; }
        Vector3 pos = me.transform.position;
        while (wp < route.Count && Flat(route[wp] - pos).magnitude < 0.9f) wp++;
        if (wp >= route.Count) { Stop("arrived"); return; }
        Vector3 to = Flat(route[wp] - pos);
        float yaw = Quaternion.LookRotation(to.normalized).eulerAngles.y;
        LevelSession.SnapCamera(yaw);
        PlayerController.TestMoveOverride = new Vector2(0f, 1f);
        maxY = Mathf.Max(maxY, pos.y); minY = Mathf.Min(minY, pos.y);
        if (EditorApplication.timeSinceStartup - lastCheck > 1.0)
        {
            float moved = Flat(pos - lastPos).magnitude;
            trace.Append(V(pos)).Append(moved < 0.4f ? " STALL" : "").Append(" | ");
            if (moved < 0.4f) stalls++;
            lastPos = pos; lastCheck = EditorApplication.timeSinceStartup;
        }
    }

    static void Stop(string why) { EditorApplication.update -= Tick; PlayerController.TestMoveOverride = null; endReason = why; }

    public static string Result()
    {
        var me = Me();
        return "walk " + endReason + " pos " + (me != null ? V(me.transform.position) : "-") + " stalls " + stalls + " y " + minY.ToString("F1", Inv) + ".." + maxY.ToString("F1", Inv) + "\n" + trace;
    }

    public static bool Walking() => PlayerController.TestMoveOverride.HasValue;

    /// <summary>Face the door from where the walk ended and report the E prompt + door state.</summary>
    public static string DoorState()
    {
        var door = Object.FindAnyObjectByType<SecretCaveDoor>();
        var di = Object.FindAnyObjectByType<DoorInteractor>();
        string cur = di != null && di.Current != null ? ((Component)di.Current).name + " '" + di.Current.Prompt + "'" : "none";
        var sb = new StringBuilder();
        sb.Append("prompt ").Append(cur);
        if (door != null) sb.Append(" | door open=").Append(door.IsOpen).Append(" progress=").Append(door.OpenProgress.ToString("F2", Inv)).Append(" message=").Append(door.MessageShowing).Append(" allHeads=").Append(SecretCaveDoor.AllHeadsAwake);
        sb.Append(" | completed=");
        for (int i = 0; i < LevelFlow.LevelCount; i++) if (LevelFlow.IsCompleted(i)) sb.Append(i).Append(',');
        return sb.ToString();
    }

    public static string FaceDoor()
    {
        var me = Me(); if (me == null) return "no player";
        var door = Object.FindAnyObjectByType<SecretCaveDoor>(); if (door == null) return "no door";
        Vector3 to = Flat(door.InteractPoint - me.transform.position);
        float yaw = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to.normalized : Vector3.forward).eulerAngles.y;
        me.TestTeleport(me.transform.position, yaw); LevelSession.SnapCamera(yaw);
        return "facing door yaw " + yaw.ToString("F0", Inv) + " dist " + to.magnitude.ToString("F2", Inv);
    }

    public static string PressE()
    {
        var di = Object.FindAnyObjectByType<DoorInteractor>();
        if (di == null || di.Current == null) return "nothing prompted";
        string n = ((Component)di.Current).name; di.Current.Interact();
        return "pressed E on " + n;
    }

    public static string ForceComplete() { SecretCaveDoor.ForceCompleteAllLevels(); return DoorState(); }

    public static string Shoot(string path, int w, int h) => LevelFlowPlayTest.Shoot(path, w, h);
}
