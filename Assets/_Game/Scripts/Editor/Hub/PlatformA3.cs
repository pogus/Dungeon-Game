#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// A3 (2026-11-10): pillars, centre circle and the travelling temple-wall energy. Idempotent builder:
///  1. Pedestals: each OrbSocket_i gets A3_PedestalGlow (soft additive wash on the shaft faces, glowing seam bands on the cap and
///     the top socket, a pool on the steps/floor; shader Reliquary/Hub/PedestalGlow) and A3_PedestalLight (small point light).
///     OrbAltar drives them per pedestal (own eased value, pedestalFadeSeconds 1.2 s) together with that pedestal's glyph ring.
///  2. Centre circle: the floor rune meshes (carved lines/glyphs, from the P1 source assets) and the A2 energy overlay are split at
///     r = SplitRadius. The outer part stays where it was (MeshFilter swapped to an A3 copy), the centre part goes under
///     RuneFloor/A3_CentreCircle, which PlatformCircleA3 turns on the P6 clock (eases in, ~20 s, eases out, stops).
///  3. Temple walls: the six straight P3a conduit lines are archived (disabled). A3_TempleEnergy (scene root, same pose as
///     P6_TempleAwakening) holds organic veins on EnergyFlow: they start where the forecourt vein reaches the temple terrace,
///     run along the terrace floor, climb the front wall, run past every RuneSquare, round the front and back corners and end
///     at the back, with seeded wobble, varying width, twigs, forks and climbers. Arrival seconds are per vertex (uv1.x), so
///     the front travels, dormant draws nothing, reverse retracts exactly. Each RuneSquare turns when the energy reaches it
///     (RuneSquareSet.SetArrival).
/// Menu: Tools/Reliquary/Hub/A3 Build, A3 Tests, A3 Render checks.
/// </summary>
public static class PlatformA3
{
    public const string Dir = "Assets/_Game/Art/Hub/Platform/A3";
    public const string Reports = "Docs/Hub/Overnight/reports/A3";
    public const float SplitRadius = 4.5f;
    const string Seed = "A3/";

    [MenuItem("Tools/Reliquary/Hub/A3 Build pedestals + circle + temple energy")] static void MBuild() { Debug.Log(Build()); }
    [MenuItem("Tools/Reliquary/Hub/A3 Tests")] static void MTests() { Debug.Log(Tests()); }
    [MenuItem("Tools/Reliquary/Hub/A3 Render checks")] static void MRender() { Debug.Log(RenderChecks()); }

    // ------------------------------------------------------------------ mesh builder
    class MB
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>(), uv1 = new List<Vector2>();
        public readonly List<Color> col = new List<Color>();
        public readonly List<Vector4> tan = new List<Vector4>();
        public readonly List<int> t = new List<int>();
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nor, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color k)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int q = 0; q < 4; q++) { n.Add(nor); col.Add(k); }
            uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }
    }

    static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/Platform", "A3");
        if (!AssetDatabase.IsValidFolder(Dir + "/Meshes")) AssetDatabase.CreateFolder(Dir, "Meshes");
    }

    static UnityEngine.Mesh SaveMesh(string name, MB mb, float boundsPad = 0f)
    {
        string path = Dir + "/Meshes/A3_" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        bool create = mesh == null;
        if (create) mesh = new UnityEngine.Mesh();
        mesh.Clear();
        mesh.name = "A3_" + name;
        if (mb.v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(mb.v);
        if (mb.n.Count == mb.v.Count) mesh.SetNormals(mb.n);
        if (mb.tan.Count == mb.v.Count) mesh.SetTangents(mb.tan);
        if (mb.uv.Count == mb.v.Count) mesh.SetUVs(0, mb.uv);
        if (mb.uv1.Count == mb.v.Count) mesh.SetUVs(1, mb.uv1);
        if (mb.col.Count == mb.v.Count) mesh.SetColors(mb.col);
        mesh.SetTriangles(mb.t, 0);
        mesh.RecalculateBounds();
        if (boundsPad > 0f) { var b = mesh.bounds; b.Expand(boundsPad); mesh.bounds = b; }
        if (create) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static GameObject Part(Transform parent, string name, UnityEngine.Mesh mesh, Material mat, bool fx)
    {
        var old = parent.Find(name); if (old) Object.DestroyImmediate(old.gameObject);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        if (fx) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; }
        return go;
    }

    static Material Mat(string name, string shader, System.Action<Material> init)
    {
        string path = Dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find(shader);
        if (sh == null) throw new System.Exception("shader not found: " + shader);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh; init(m); EditorUtility.SetDirty(m);
        return m;
    }

    static float R01(System.Random r) => (float)r.NextDouble();
    static float Rs(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
    static string F(float f) => f.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
    static string V(Vector3 p) => "(" + F(p.x) + ", " + F(p.y) + ", " + F(p.z) + ")";

    static Transform Root => GameObject.Find("P1_Platform")?.transform;
    static TempleAwakeningP6 P6 { get { var a = Object.FindObjectsByType<TempleAwakeningP6>(FindObjectsInactive.Include); return a.Length > 0 ? a[0] : null; } }

    // ------------------------------------------------------------------ build
    public static string Build()
    {
        if (EditorApplication.isPlaying) return "A3: stop Play first";
        var root = Root; if (!root) return "A3: P1_Platform not found";
        var p6 = P6; if (!p6) return "A3: P6_TempleAwakening not found";
        var altar = root.GetComponent<OrbAltar>(); if (!altar) return "A3: no OrbAltar";
        EnsureFolders();
        var log = new StringBuilder("A3 build\n");
        p6.PreviewReset();   // dormant while building (transforms at rest)

        log.AppendLine(BuildPedestals(root, altar));
        log.AppendLine(BuildCircle(root, p6));
        log.AppendLine(BuildTempleEnergy(root, p6));

        EditorUtility.SetDirty(altar); EditorUtility.SetDirty(p6);
        p6.PreviewReset();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    // ------------------------------------------------------------------ 1. pedestals
    static string BuildPedestals(Transform root, OrbAltar altar)
    {
        var sb = new StringBuilder();
        var mat = Mat("A3_PedestalGlow", "Reliquary/Hub/PedestalGlow", m => { m.SetColor("_Color", new Color(0.25f, 1.6f, 1.5f, 1f)); m.SetFloat("_Glow", 0f); m.SetFloat("_Breath", 0.08f); });
        var glows = new List<Renderer>(); var lights = new List<Light>();
        int verts = 0;
        for (int i = 0; i < 3; i++)
        {
            var socket = altar.diamonds[i] ? altar.diamonds[i].transform.parent : root.Find("OrbSocket_" + (i + 1));
            if (!socket) { sb.AppendLine("socket " + i + " missing"); continue; }
            // shaft half-width from the glyph ring (its quads sit on the shaft faces)
            float hw = 0.4f;
            var gl = socket.Find("Pedestal_Glyphs_" + (i + 1));
            if (gl)
            {
                float mn = 99f;
                foreach (var v in gl.GetComponent<MeshFilter>().sharedMesh.vertices) mn = Mathf.Min(mn, Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.z)));
                hw = mn;
            }
            var mb = new MB();
            Color wash = new Color(0f, 0f, 0f, 0.42f), band = new Color(0.5f, 0f, 0f, 0.55f), top = new Color(0.5f, 0f, 0f, 1f), pool = new Color(1f, 0f, 0f, 0.5f);
            // shaft faces: wash rising to the top
            Faces(mb, hw + 0.006f, 0.42f, 2.09f, wash, 0f, 1f);
            // cap seam (cap slab y 2.10..2.30, half 0.56) and top socket block (y 2.30..2.55, half 0.42)
            Faces(mb, 0.56f + 0.008f, 2.07f, 2.33f, band, 0f, 1f);
            Faces(mb, 0.42f + 0.008f, 2.28f, 2.57f, top, 0f, 1f);
            // top of the socket: pool from the crystal outwards
            Ring(mb, 0f, 0.42f, 2.556f, 0f, 1f, top * new Color(1f, 1f, 1f, 0.8f) + new Color(0.5f, 0, 0, 0));
            // steps and floor: pool fading outward
            Ring(mb, hw, 0.62f, 0.406f, 0.0f, 0.35f, pool);
            Ring(mb, 0.62f, 0.80f, 0.206f, 0.35f, 0.55f, pool);
            Ring(mb, 0.80f, 1.85f, 0.012f, 0.55f, 1f, pool);
            var mesh = SaveMesh("PedestalGlow_" + (i + 1), mb, 0.1f);
            var go = Part(socket, "A3_PedestalGlow", mesh, mat, true);
            var r = go.GetComponent<Renderer>();
            var mpb = new MaterialPropertyBlock(); r.GetPropertyBlock(mpb); mpb.SetFloat("_Phase", i * 2.1f); r.SetPropertyBlock(mpb);
            r.forceRenderingOff = true;
            glows.Add(r); verts += mb.v.Count;

            var oldL = socket.Find("A3_PedestalLight"); if (oldL) Object.DestroyImmediate(oldL.gameObject);
            var lgo = new GameObject("A3_PedestalLight"); lgo.transform.SetParent(socket, false); lgo.transform.localPosition = new Vector3(0f, 2.75f, 0f);
            var l = lgo.AddComponent<Light>(); l.type = LightType.Point; l.range = 3.6f; l.color = new Color(0.35f, 1f, 0.95f); l.intensity = 0f; l.shadows = LightShadows.None; l.enabled = false;
            lights.Add(l);
            sb.AppendLine("pedestal " + (i + 1) + ": shaft half-width " + F(hw) + ", glow verts " + mb.v.Count);
        }
        altar.pedestalGlows = glows.ToArray();
        altar.pedestalLights = lights.ToArray();
        // beams: keep the 3 glyph rings; they are now per pedestal through ownership
        int owned = 0; foreach (var b in altar.beams) if (b && altar.OwnerOf(b.transform) >= 0) owned++;
        sb.Append("pedestal glow verts " + verts + ", glyph rings owned per pedestal " + owned + "/" + altar.beams.Length);
        altar.ApplyVisual(altar.AllFilled ? 1f : 0f, altar.IsFilled(0) ? 1f : 0f, altar.IsFilled(1) ? 1f : 0f, altar.IsFilled(2) ? 1f : 0f);
        return sb.ToString();
    }

    /// <summary>Four vertical quads around a square of half-width h (uv.x across, uv.y up from y0 to y1).</summary>
    static void Faces(MB mb, float h, float y0, float y1, Color k, float v0, float v1)
    {
        Vector3[] nrm = { Vector3.right, Vector3.forward, Vector3.left, Vector3.back };
        foreach (var nn in nrm)
        {
            var side = Vector3.Cross(Vector3.up, nn); // along the face
            var c = nn * h;
            mb.Quad(c - side * h + Vector3.up * y0, c - side * h + Vector3.up * y1, c + side * h + Vector3.up * y1, c + side * h + Vector3.up * y0, nn,
                new Vector2(0, v0), new Vector2(0, v1), new Vector2(1, v1), new Vector2(1, v0), k);
        }
    }

    /// <summary>Flat square ring between half-widths h0 and h1 at height y (uv.y = v0 inside to v1 outside).</summary>
    static void Ring(MB mb, float h0, float h1, float y, float v0, float v1, Color k)
    {
        Vector3[] nrm = { Vector3.right, Vector3.forward, Vector3.left, Vector3.back };
        foreach (var nn in nrm)
        {
            var side = Vector3.Cross(Vector3.up, nn);
            Vector3 a = nn * h0 - side * h0, b = nn * h0 + side * h0, c = nn * h1 + side * h1, d = nn * h1 - side * h1;
            a.y = b.y = c.y = d.y = y;
            mb.Quad(a, d, c, b, Vector3.up, new Vector2(0, v0), new Vector2(0, v1), new Vector2(1, v1), new Vector2(1, v0), k);
        }
    }

    // ------------------------------------------------------------------ 2. centre circle
    /// <summary>Triangles of a mesh (in root space via m) whose centroid radius is inside (centre=true) or outside SplitRadius.</summary>
    static MB Split(UnityEngine.Mesh mesh, Matrix4x4 m, bool centre)
    {
        var mb = new MB();
        var vs = mesh.vertices; var ns = mesh.normals; var uv0 = mesh.uv; var uv1 = mesh.uv2; var cs = mesh.colors; var ts = mesh.tangents; var tri = mesh.triangles;
        var map = new Dictionary<int, int>();
        for (int k = 0; k < tri.Length; k += 3)
        {
            var c = (m.MultiplyPoint3x4(vs[tri[k]]) + m.MultiplyPoint3x4(vs[tri[k + 1]]) + m.MultiplyPoint3x4(vs[tri[k + 2]])) / 3f;
            bool inside = new Vector2(c.x, c.z).magnitude < SplitRadius;
            if (inside != centre) continue;
            for (int q = 0; q < 3; q++)
            {
                int src = tri[k + q], dst;
                if (!map.TryGetValue(src, out dst))
                {
                    dst = mb.v.Count; map[src] = dst;
                    mb.v.Add(vs[src]);
                    if (ns.Length == vs.Length) mb.n.Add(ns[src]);
                    if (uv0.Length == vs.Length) mb.uv.Add(uv0[src]);
                    if (uv1.Length == vs.Length) mb.uv1.Add(uv1[src]);
                    if (cs.Length == vs.Length) mb.col.Add(cs[src]);
                    if (ts.Length == vs.Length) mb.tan.Add(ts[src]);
                }
                mb.t.Add(dst);
            }
        }
        return mb;
    }

    static int Tris(UnityEngine.Mesh m) => m ? m.triangles.Length / 3 : 0;

    static string BuildCircle(Transform root, TempleAwakeningP6 p6)
    {
        var sb = new StringBuilder();
        var rf = root.Find("RuneFloor"); if (!rf) return "circle: RuneFloor missing";
        if (rf.localPosition.sqrMagnitude > 1e-6f || Quaternion.Angle(rf.localRotation, Quaternion.identity) > 0.01f) return "circle: RuneFloor is not at the root origin, refusing";
        var energy = root.Find("A2_Energy");
        var pivotT = rf.Find("A3_CentreCircle");
        if (pivotT) Object.DestroyImmediate(pivotT.gameObject);
        var pivot = new GameObject("A3_CentreCircle").transform; pivot.SetParent(rf, false);

        // carved floor: always split the P1 source assets (outer stays on the floor object, centre goes on the pivot)
        string[] carved = { "Rune_Lines", "Rune_Glyphs" };
        string[] srcPath = { "Assets/_Game/Art/Hub/Platform/Meshes/P1_Rune_Lines.asset", "Assets/_Game/Art/Hub/Platform/Meshes/P1_Rune_Glyphs.asset" };
        var centreCarved = new List<(UnityEngine.Mesh mesh, Material mat, string name, float bright)>();
        for (int k = 0; k < 2; k++)
        {
            var t = rf.Find(carved[k]); var src = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(srcPath[k]);
            if (!t || !src) { sb.AppendLine("circle: missing " + carved[k]); continue; }
            var m = Matrix4x4.identity; // RuneFloor and its children sit at the root origin (checked)
            if (t.localPosition.sqrMagnitude > 1e-6f) { sb.AppendLine("circle: " + carved[k] + " not at origin, skipped"); continue; }
            var outer = SaveMesh(carved[k] + "_Outer", Split(src, m, false));
            var cen = SaveMesh(carved[k] + "_Centre", Split(src, m, true));
            t.GetComponent<MeshFilter>().sharedMesh = outer;
            var r = t.GetComponent<Renderer>();
            Part(pivot, "Centre_" + carved[k], cen, r.sharedMaterial, false).GetComponent<Renderer>().shadowCastingMode = r.shadowCastingMode;
            centreCarved.Add((cen, r.sharedMaterial, carved[k], k == 0 ? 1f : 0.8f));
            sb.AppendLine("circle: " + carved[k] + " tris " + Tris(src) + " -> outer " + Tris(outer) + " + centre " + Tris(cen));
        }

        // A2 energy overlay: drop its centre triangles (if A2 was rebuilt from the outer meshes this is a no-op)
        var rends = new List<Renderer>();
        if (energy)
        {
            string[] en = { "Energy_RuneLines", "Energy_RuneGlyphs" };
            for (int k = 0; k < 2; k++)
            {
                var t = energy.Find(en[k]); if (!t) continue;
                var mf = t.GetComponent<MeshFilter>(); var cur = mf.sharedMesh;
                var outerMb = Split(cur, Matrix4x4.identity, false);
                int before = Tris(cur);
                var outer = SaveMesh(en[k] + "_Outer", outerMb, 0.5f);
                mf.sharedMesh = outer;
                // centre energy = the carved centre copy with A2 arrival times (same function as A2), lifted 4 mm
                if (k < centreCarved.Count)
                {
                    var cc = centreCarved[k];
                    var mb = new MB();
                    var vs = cc.mesh.vertices; var uvs = cc.mesh.uv; var tris = cc.mesh.triangles;
                    foreach (var v in vs) { mb.v.Add(v + Vector3.up * 0.004f); mb.n.Add(Vector3.up); }
                    if (uvs.Length == vs.Length) mb.uv.AddRange(uvs); else for (int q = 0; q < vs.Length; q++) mb.uv.Add(Vector2.zero);
                    var arr = new float[vs.Length]; for (int q = 0; q < arr.Length; q++) arr[q] = -1f;
                    for (int q = 0; q < tris.Length; q += 3)
                    {
                        var c = (mb.v[tris[q]] + mb.v[tris[q + 1]] + mb.v[tris[q + 2]]) / 3f; float a = PlatformA2.Arrival(c);
                        for (int z = 0; z < 3; z++) if (arr[tris[q + z]] < 0f || a > arr[tris[q + z]]) arr[tris[q + z]] = a;
                    }
                    for (int q = 0; q < arr.Length; q++) mb.uv1.Add(new Vector2(Mathf.Max(0f, arr[q]), cc.bright));
                    mb.t.AddRange(tris);
                    var go = Part(pivot, "Centre_" + en[k], SaveMesh(en[k] + "_Centre", mb, 0.5f), t.GetComponent<Renderer>().sharedMaterial, true);
                    rends.Add(go.GetComponent<Renderer>());
                    sb.AppendLine("circle: " + en[k] + " tris " + before + " -> outer " + Tris(outer) + " + centre " + (tris.Length / 3));
                }
            }
        }
        var pe = pivot.gameObject.AddComponent<PlatformEnergyA2>();
        pe.renderers = rends.ToArray(); pe.fullyLitAt = 3f;
        var circle = pivot.gameObject.AddComponent<PlatformCircleA3>();
        circle.pivot = pivot; circle.restRotation = pivot.localRotation; circle.energy = pe;
        // 150 degrees in all: speed * (spinIn half + hold + spinOut half)
        float travel = 180f;   // a multiple of 90: the square frame of the circle lines up with the platform again when it stops
        float eff = (circle.spinIn.y - circle.spinIn.x) * 0.5f + (circle.spinOut.x - circle.spinIn.y) + (circle.spinOut.y - circle.spinOut.x) * 0.5f;
        circle.degPerSecond = travel / eff;
        circle.Evaluate(0f, 0f);
        p6.platformCircle = circle;
        sb.Append("circle: pivot RuneFloor/A3_CentreCircle, " + F(circle.degPerSecond) + " deg/s, in " + F(circle.spinIn.x) + "-" + F(circle.spinIn.y) + " s, out " + F(circle.spinOut.x) + "-" + F(circle.spinOut.y) + " s, total " + F(circle.Angle(40f)) + " deg");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ 3. temple wall energy
    // Temple (P6) local frame. Tier-1 wall faces measured by rays: front z = 0 for 10 <= |x| <= 30 (door alcove |x| < 10),
    // sides x = +-30 from z 0 to the back face, back face z = ZB (measured), squares at y 69.5 (front/back) and 70 (sides).
    const float FrontX0 = 10f, SideX = 30f, BackEndX = 4.5f, WallTop = 73.6f, Off = 0.035f;

    class Side
    {
        public int sgn; public float zb, fw, sw, bw;
        public readonly List<float> d = new List<float>(), y = new List<float>(), arr = new List<float>();
    }

    static void Map(Side s, float d, float y, out Vector3 p, out Vector3 nrm)
    {
        if (d < s.fw) { p = new Vector3(s.sgn * (FrontX0 + d), y, -Off); nrm = Vector3.back; }
        else if (Mathf.Approximately(d, s.fw)) { p = new Vector3(s.sgn * (SideX + Off), y, -Off); nrm = (Vector3.back + Vector3.right * s.sgn).normalized; }
        else if (d < s.fw + s.sw) { p = new Vector3(s.sgn * (SideX + Off), y, d - s.fw); nrm = Vector3.right * s.sgn; }
        else if (Mathf.Approximately(d, s.fw + s.sw)) { p = new Vector3(s.sgn * (SideX + Off), y, s.zb + Off); nrm = (Vector3.forward + Vector3.right * s.sgn).normalized; }
        else { p = new Vector3(s.sgn * (SideX - (d - s.fw - s.sw)), y, s.zb + Off); nrm = Vector3.forward; }
    }

    static float Speed(Side s, float d) => Mathf.Lerp(6f, 10f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.fw - 4f, s.fw + 6f, d)));

    static void Ribbon(MB mb, List<Vector3> c, List<Vector3> nrm, List<float> w, List<float> a, float bright)
    {
        if (c.Count < 2) return;
        int b = mb.v.Count;
        for (int i = 0; i < c.Count; i++)
        {
            var tg = (i < c.Count - 1 ? c[i + 1] - c[i] : c[i] - c[i - 1]);
            if (tg.sqrMagnitude < 1e-8f) tg = Vector3.up;
            var sd = Vector3.Cross(nrm[i], tg.normalized).normalized;
            mb.v.Add(c[i] - sd * w[i] * 0.5f); mb.v.Add(c[i] + sd * w[i] * 0.5f);
            mb.n.Add(nrm[i]); mb.n.Add(nrm[i]);
            mb.uv.Add(new Vector2(0.5f, 0.5f)); mb.uv.Add(new Vector2(0.5f, 0.5f));
            mb.uv1.Add(new Vector2(a[i], bright)); mb.uv1.Add(new Vector2(a[i], bright));
        }
        for (int i = 0; i < c.Count - 1; i++)
        {
            int i0 = b + i * 2;
            mb.t.Add(i0); mb.t.Add(i0 + 2); mb.t.Add(i0 + 1);
            mb.t.Add(i0 + 1); mb.t.Add(i0 + 2); mb.t.Add(i0 + 3);
        }
    }

    /// <summary>Unfolded (d, y) polyline on one side's wall band -> 3D ribbon with arrival from t0 at the given speed scale.</summary>
    static void WallRibbon(MB mb, Side s, List<Vector2> pts, List<float> w, float t0, float bright, out List<float> arrivals)
    {
        // insert exact corner samples so a ribbon never cuts through a corner
        var P = new List<Vector2>(); var W = new List<float>();
        for (int i = 0; i < pts.Count; i++)
        {
            if (i > 0)
                foreach (var cd in new[] { s.fw, s.fw + s.sw })
                {
                    float a = pts[i - 1].x, b = pts[i].x;
                    if ((a - cd) * (b - cd) < 0f) { float u = (cd - a) / (b - a); P.Add(new Vector2(cd, Mathf.Lerp(pts[i - 1].y, pts[i].y, u))); W.Add(Mathf.Lerp(w[i - 1], w[i], u)); }
                }
            P.Add(pts[i]); W.Add(w[i]);
        }
        var c = new List<Vector3>(); var n = new List<Vector3>(); var arr = new List<float>();
        float t = t0;
        for (int i = 0; i < P.Count; i++)
        {
            Vector3 p, nr; Map(s, P[i].x, P[i].y, out p, out nr);
            if (i > 0) t += Vector3.Distance(p, c[i - 1]) / Speed(s, P[i].x);
            c.Add(p); n.Add(nr); arr.Add(t);
        }
        Ribbon(mb, c, n, W, arr, bright);
        arrivals = arr;
    }

    static float FootY(Transform T, Side s, float d)
    {
        Vector3 p, n; Map(s, d, 0f, out p, out n);
        var w = T.TransformPoint(p + n * 0.45f);
        RaycastHit h;
        if (Physics.Raycast(new Vector3(w.x, T.position.y + 80f, w.z), Vector3.down, out h, 40f, ~0, QueryTriggerInteraction.Ignore))
        {
            float y = T.InverseTransformPoint(h.point).y;
            if (y > 60f && y < 69f) return y;
        }
        return 65.15f;
    }

    static float Arr(Side s, float d)
    {
        // main-line arrival at unfolded d (linear between samples)
        var D = s.d; var A = s.arr;
        if (d <= D[0]) return A[0];
        for (int i = 1; i < D.Count; i++) if (D[i] >= d) return Mathf.Lerp(A[i - 1], A[i], Mathf.InverseLerp(D[i - 1], D[i], d));
        return A[A.Count - 1];
    }
    static float MainY(Side s, float d)
    {
        var D = s.d; var Y = s.y;
        if (d <= D[0]) return Y[0];
        for (int i = 1; i < D.Count; i++) if (D[i] >= d) return Mathf.Lerp(Y[i - 1], Y[i], Mathf.InverseLerp(D[i - 1], D[i], d));
        return Y[Y.Count - 1];
    }

    static string BuildTempleEnergy(Transform root, TempleAwakeningP6 p6)
    {
        var sb = new StringBuilder();
        var T = p6.transform;
        var set = p6.runeSquares;
        Physics.SyncTransforms();

        // back face z (two rays from behind at square height)
        float zb = 0f; int nzb = 0;
        foreach (float x in new[] { -20f, 20f, -12f, 12f })
        {
            RaycastHit h;
            if (Physics.Raycast(T.TransformPoint(new Vector3(x, 68.5f, 110f)), T.TransformDirection(Vector3.back), out h, 80f, ~0, QueryTriggerInteraction.Ignore))
            { float z = T.InverseTransformPoint(h.point).z; if (z > 58f && z < 66f) { zb += z; nzb++; } }
        }
        zb = nzb > 0 ? zb / nzb : 62.4f;
        sb.AppendLine("temple: back face z " + F(zb) + " (" + nzb + " rays)");

        // entry: where the forecourt vein reaches the temple terrace (P6 local z ~ -3.6 on the axis)
        float entryT = 6f; Vector3 entry = new Vector3(0f, 65.18f, -3.6f);
        var veins = root.Find("A2_Energy/Energy_Veins");
        if (veins)
        {
            var vm = veins.GetComponent<MeshFilter>().sharedMesh; var vs = vm.vertices; var u1 = new List<Vector2>(); vm.GetUVs(1, u1);
            float best = 99f; Vector3 bp = entry; float bt = entryT;
            for (int i = 0; i < vs.Length; i++)
            {
                var pl = T.InverseTransformPoint(root.TransformPoint(vs[i]));
                if (Mathf.Abs(pl.x) > 1.2f) continue;
                float dz = Mathf.Abs(pl.z - (-3.6f)) + Mathf.Abs(pl.y - 65.2f);
                if (dz < best) { best = dz; bp = pl; bt = u1[i].x; }
            }
            if (best < 0.6f) { entry = bp; entryT = bt; }
            sb.AppendLine("temple: entry on the forecourt vein at " + V(entry) + ", arrival " + F(entryT) + " s (match " + F(best) + ")");
        }

        var mb = new MB();
        var squareArr = new float[set ? set.Squares.Length : 0];
        for (int q = 0; q < squareArr.Length; q++) squareArr[q] = -1f;
        float lastArrival = 0f; int branches = 0;

        foreach (int sgn in new[] { 1, -1 })
        {
            var rng = new System.Random(RuneSequence.SeedFrom(Seed + "temple/" + (sgn > 0 ? "east" : "west")));
            var s = new Side { sgn = sgn, zb = zb, fw = SideX - FrontX0, sw = zb, bw = SideX - BackEndX };

            // squares of this side in unfolded d
            var anchors = new List<Vector3>(); // (d, y, squareIndex)
            for (int q = 0; q < squareArr.Length; q++)
            {
                var sq = set.Squares[q]; if (!sq) continue;
                var pl = T.InverseTransformPoint(sq.transform.position);
                if (Mathf.Sign(pl.x) != sgn) continue;
                float d;
                if (pl.z < 3f) d = Mathf.Abs(pl.x) - FrontX0;
                else if (Mathf.Abs(pl.x) > SideX - 1f) d = s.fw + pl.z;
                else d = s.fw + s.sw + (SideX - Mathf.Abs(pl.x));
                anchors.Add(new Vector3(d, pl.y, q));
            }
            anchors.Sort((a, b) => a.x.CompareTo(b.x));

            // ---- floor run: entry -> wall foot beside the door alcove
            float d0 = 0.6f;
            float foot0 = FootY(T, s, d0);
            var floorC = new List<Vector3>(); var floorN = new List<Vector3>(); var floorW = new List<float>(); var floorA = new List<float>();
            Vector3 f0 = entry + Vector3.up * 0.03f, f2 = new Vector3(sgn * (FrontX0 + d0), foot0 + 0.03f, -0.14f);
            Vector3 f1 = new Vector3(sgn * 5.5f, foot0 + 0.03f, -3.4f + Rs(rng) * 0.4f);
            float tf = entryT; int nf = 40; float wph = R01(rng) * 6.28f, fph = R01(rng) * 6.28f;
            for (int i = 0; i <= nf; i++)
            {
                float u = i / (float)nf;
                var p = (1 - u) * (1 - u) * f0 + 2 * (1 - u) * u * f1 + u * u * f2;
                var tg = 2 * (1 - u) * (f1 - f0) + 2 * u * (f2 - f1); tg.y = 0f; tg.Normalize();
                var sd = Vector3.Cross(Vector3.up, tg);
                p += sd * (0.22f * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(u * 9f + fph));
                RaycastHit h;
                var wp = T.TransformPoint(p);
                if (Physics.Raycast(new Vector3(wp.x, T.position.y + 80f, wp.z), Vector3.down, out h, 40f, ~0, QueryTriggerInteraction.Ignore))
                { float gy = T.InverseTransformPoint(h.point).y; if (Mathf.Abs(gy - foot0) < 0.6f) p.y = gy + 0.03f; }
                if (i > 0) tf += Vector3.Distance(p, floorC[i - 1]) / 6f;
                floorC.Add(p); floorN.Add(Vector3.up); floorA.Add(tf);
                floorW.Add(Mathf.Lerp(0.2f, 0.18f, u) * (1f + 0.25f * Mathf.Sin(u * 13f + wph)));
            }
            Ribbon(mb, floorC, floorN, floorW, floorA, 1f);

            // ---- main line on the wall: climb from the foot, then through every square, round both corners, curl up at the back
            float dEnd = s.fw + s.sw + s.bw;
            var key = new List<Vector2> { new Vector2(d0, foot0 + 0.1f) };
            foreach (var a in anchors) key.Add(new Vector2(a.x, a.y));
            key.Add(new Vector2(dEnd, 72.6f));
            var pts = new List<Vector2>(); var wid = new List<float>();
            float wph2 = R01(rng) * 6.28f;
            for (int k = 0; k < key.Count - 1; k++)
            {
                var A = key[k]; var B = key[k + 1];
                float len = B.x - A.x; int m = Mathf.Max(3, Mathf.CeilToInt(len / 0.25f));
                float amp = (k == 0 ? 0.6f : 0.35f + R01(rng) * 0.55f) * (rng.Next(2) == 0 ? -1f : 1f);
                float f1n = 0.6f + R01(rng) * 0.5f, ph1 = R01(rng) * 6.28f, f2n = 1.7f + R01(rng) * 0.8f, ph2 = R01(rng) * 6.28f;
                for (int j = (k == 0 ? 0 : 1); j <= m; j++)
                {
                    float u = j / (float)m, d = Mathf.Lerp(A.x, B.x, u);
                    float yb;
                    if (k == 0) { float e = u * u * (3f - 2f * u); yb = Mathf.Lerp(A.y, B.y, Mathf.Pow(e, 0.8f)); }   // climb
                    else yb = Mathf.Lerp(A.y, B.y, u);
                    float wob = Mathf.Sin(Mathf.PI * u) * (amp * 0.7f + 0.3f * Mathf.Abs(amp) * Mathf.Sin(d * f1n + ph1)) + 0.12f * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(d * f2n + ph2);
                    float y = Mathf.Clamp(yb + wob, FootY(T, s, d) + 0.3f, WallTop - 0.4f);
                    if (k == 0 && j == 0) y = A.y;
                    pts.Add(new Vector2(d, y));
                    float uu = (d - d0) / (dEnd - d0);
                    wid.Add(0.19f * (1f + 0.3f * Mathf.Sin(d * 1.3f + wph2)) * Mathf.Lerp(1f, 0.45f, Mathf.Clamp01((uu - 0.85f) / 0.15f)));
                }
            }
            List<float> mainArr;
            WallRibbon(mb, s, pts, wid, tf, 1f, out mainArr);
            // record the main line (unfolded d, y, arrival) - WallRibbon added corner samples, so rebuild d per sample from pts
            s.d.Clear(); s.y.Clear(); s.arr.Clear();
            {
                // recompute arrivals at the pts (same integration as WallRibbon, corner samples only change distances negligibly)
                float t = tf; Vector3 prev = Vector3.zero;
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector3 p, nr; Map(s, pts[i].x, pts[i].y, out p, out nr);
                    if (i > 0) t += Vector3.Distance(p, prev) / Speed(s, pts[i].x);
                    prev = p; s.d.Add(pts[i].x); s.y.Add(pts[i].y); s.arr.Add(t);
                }
            }
            lastArrival = Mathf.Max(lastArrival, s.arr[s.arr.Count - 1]);
            foreach (var a in anchors) squareArr[(int)a.z] = Arr(s, a.x) - 0.2f;

            // ---- branches: twigs (up/down), forks and climbers to the wall top; extra climbers at both corners
            var starts = new List<(float d, int kind)>();
            for (float d = d0 + 1.5f + R01(rng) * 1.5f; d < dEnd - 1f; d += 2.2f + R01(rng) * 2.6f) starts.Add((d, -1));
            starts.Add((s.fw - 0.6f - R01(rng) * 0.6f, 2)); starts.Add((s.fw + s.sw + 0.5f + R01(rng) * 0.6f, 2));
            foreach (var st in starts)
            {
                // keep clear of the squares (the vein enters them; twigs would overlap the carved tile)
                bool near = false; foreach (var a in anchors) if (Mathf.Abs(a.x - st.d) < 1.1f) near = true;
                if (near && st.kind < 0) continue;
                int kind = st.kind >= 0 ? st.kind : (R01(rng) < 0.5f ? 0 : (R01(rng) < 0.6f ? 1 : 2));  // 0 twig, 1 fork, 2 climber
                float y0 = MainY(s, st.d), t0 = Arr(s, st.d);
                float wBase = 0.12f;
                Grow(mb, s, rng, T, st.d, y0, t0, kind, wBase, ref branches);
            }
        }

        // ---- scene objects
        var holder = GameObject.Find("A3_TempleEnergy");
        if (holder) Object.DestroyImmediate(holder);
        holder = new GameObject("A3_TempleEnergy");
        holder.transform.SetPositionAndRotation(T.position, T.rotation);
        var mat = Mat("A3_TempleEnergy", "Reliquary/Hub/EnergyFlow", m => { m.SetTexture("_BaseMap", null); m.SetColor("_Color", new Color(0.25f, 1.6f, 1.5f, 1f)); m.SetFloat("_EnergyTime", 0f); m.SetFloat("_Ramp", 0.7f); m.SetFloat("_Edge", 0.8f); m.SetFloat("_Shimmer", 0.12f); });
        var mesh = SaveMesh("TempleWallEnergy", mb, 0.5f);
        var go = Part(holder.transform, "Energy_TempleWalls", mesh, mat, true);
        var pe = holder.AddComponent<PlatformEnergyA2>();
        pe.renderers = new[] { go.GetComponent<Renderer>() };
        pe.fullyLitAt = lastArrival + 0.7f;
        pe.Evaluate(0f, 0f);
        p6.templeEnergy = pe;
        sb.AppendLine("temple: wall energy verts " + mb.v.Count + ", branches " + branches + ", last arrival " + F(lastArrival) + " s");

        // ---- old straight conduits: archived (disabled, nothing deleted)
        if (set)
        {
            var so = new SerializedObject(set); var cond = so.FindProperty("conduits");
            for (int i = 0; i < cond.arraySize; i++)
            {
                var r = cond.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
                if (r && r.gameObject.activeSelf) { r.gameObject.SetActive(false); sb.AppendLine("temple: archived (disabled) " + PathOf(r.transform)); }
            }
            float mn = 999f, mx = 0f; foreach (var a in squareArr) { mn = Mathf.Min(mn, a); mx = Mathf.Max(mx, a); }
            bool all = true; foreach (var a in squareArr) if (a < 0f) all = false;
            if (all) { set.SetArrival(squareArr, 2.2f); EditorUtility.SetDirty(set); sb.Append("temple: " + squareArr.Length + " RuneSquares turn as the energy arrives, " + F(mn) + " .. " + F(mx + 2.2f) + " s"); }
            else sb.Append("temple: WARNING some squares had no arrival; RuneSquareSet left in window mode");
        }
        return sb.ToString();
    }

    /// <summary>A seeded branch from the main line in the unfolded (d, y) plane: 0 twig, 1 fork (twig + sub-twig), 2 climber.</summary>
    static void Grow(MB mb, Side s, System.Random rng, Transform T, float d0, float y0, float t0, int kind, float w0, ref int count)
    {
        float dir = rng.Next(2) == 0 ? -1f : 1f;                  // along d
        float up = kind == 2 ? 1f : (rng.Next(3) == 0 ? -1f : 1f); // twigs mostly go up
        float ang = kind == 2 ? (68f + R01(rng) * 18f) : (30f + R01(rng) * 40f);
        float len = kind == 2 ? (WallTop - 0.25f - y0) / Mathf.Sin(ang * Mathf.Deg2Rad) * 1.15f : (0.6f + R01(rng) * 1.1f);
        if (len < 0.4f) return;
        float a = ang * Mathf.Deg2Rad;
        var heading = new Vector2(Mathf.Cos(a) * dir, Mathf.Sin(a) * up);
        var pts = new List<Vector2> { new Vector2(d0, y0) }; var w = new List<float> { w0 };
        int m = Mathf.Max(3, Mathf.CeilToInt(len / 0.2f));
        float bend = Rs(rng) * (kind == 2 ? 10f : 16f);
        var p = new Vector2(d0, y0);
        for (int j = 1; j <= m; j++)
        {
            float u = j / (float)m;
            float turn = (bend + Rs(rng) * 9f) * Mathf.Deg2Rad * 0.35f;
            heading = new Vector2(heading.x * Mathf.Cos(turn) - heading.y * Mathf.Sin(turn), heading.x * Mathf.Sin(turn) + heading.y * Mathf.Cos(turn)).normalized;
            if (kind == 2 && heading.y < 0.5f) heading = new Vector2(heading.x, 0.5f).normalized;   // climbers keep climbing
            var np = p + heading * (len / m);
            float foot = FootY(T, s, np.x) + 0.25f;
            if (np.y < foot || np.y > WallTop - 0.2f || np.x < 0.2f || np.x > s.fw + s.sw + s.bw - 0.2f) break;
            p = np; pts.Add(p); w.Add(Mathf.Lerp(w0, 0.016f, u));
        }
        if (pts.Count < 3) return;
        List<float> arr;
        WallRibbon(mb, s, pts, w, t0, kind == 2 ? 0.9f : 0.8f, out arr);
        count++;
        // fork: one sub-twig from the middle; climbers get 1-2 short side twigs
        int subs = kind == 1 ? 1 : (kind == 2 ? 1 + rng.Next(2) : 0);
        for (int k = 0; k < subs; k++)
        {
            int i0 = Mathf.Clamp((int)((0.35f + R01(rng) * 0.4f) * (pts.Count - 1)), 1, pts.Count - 2);
            var sp = pts[i0]; float st0 = arr[Mathf.Min(i0, arr.Count - 1)];
            var hd = (pts[i0 + 1] - pts[i0]).normalized;
            float sa = (rng.Next(2) == 0 ? -1f : 1f) * (35f + R01(rng) * 25f) * Mathf.Deg2Rad;
            var sh = new Vector2(hd.x * Mathf.Cos(sa) - hd.y * Mathf.Sin(sa), hd.x * Mathf.Sin(sa) + hd.y * Mathf.Cos(sa));
            var sp2 = new List<Vector2> { sp }; var sw2 = new List<float> { w[i0] * 0.8f };
            float sl = 0.35f + R01(rng) * 0.6f; int sm = 4;
            var q = sp;
            for (int j = 1; j <= sm; j++)
            {
                var nq = q + sh * (sl / sm);
                if (nq.y < FootY(T, s, nq.x) + 0.25f || nq.y > WallTop - 0.2f) break;
                q = nq; sp2.Add(q); sw2.Add(Mathf.Lerp(w[i0] * 0.8f, 0.014f, j / (float)sm));
            }
            if (sp2.Count >= 3) { List<float> a2; WallRibbon(mb, s, sp2, sw2, st0, 0.75f, out a2); count++; }
        }
    }

    static string PathOf(Transform t) { var s = t.name; while (t.parent) { t = t.parent; s = t.name + "/" + s; } return s; }

    // ------------------------------------------------------------------ tests
    public static string Tests()
    {
        var sb = new StringBuilder("A3 tests\n");
        var p6 = P6; var root = Root; if (!p6 || !root) return "A3 tests: scene objects missing";
        var altar = root.GetComponent<OrbAltar>();
        // circle
        var c = p6.platformCircle;
        if (c)
        {
            p6.PreviewReset();
            bool rest = c.pivot.localRotation == c.restRotation;
            float maxSpeed = 0f, maxJerk = 0f, prev = 0f;
            for (float s = 0f; s <= 30f; s += 0.05f) { float v = c.Speed(s); maxSpeed = Mathf.Max(maxSpeed, v); maxJerk = Mathf.Max(maxJerk, Mathf.Abs(v - prev) / 0.05f); prev = v; }
            sb.AppendLine("circle: rest at s=0 " + rest + ", max speed " + F(maxSpeed) + " deg/s, max accel " + F(maxJerk) + " deg/s2, speed at 24 s " + F(c.Speed(24f)) + ", total turn " + F(c.Angle(36f)) + " deg, angle(0)=" + F(c.Angle(0f)));
        }
        else sb.AppendLine("circle: NOT WIRED");
        // pedestals: ownership
        if (altar)
        {
            string own = "";
            foreach (var r in altar.beams) own += (r ? r.name + "->" + altar.OwnerOf(r.transform) : "null") + " ";
            foreach (var r in altar.pedestalGlows) own += (r ? r.transform.parent.name + "/glow->" + altar.OwnerOf(r.transform) : "null") + " ";
            foreach (var l in altar.pedestalLights) own += (l ? l.transform.parent.name + "/light->" + altar.OwnerOf(l.transform) : "null") + " ";
            sb.AppendLine("pedestal ownership: " + own);
        }
        // temple energy dormant / awake
        if (p6.templeEnergy)
        {
            p6.SetState(0f, 0f); bool off0 = p6.templeEnergy.renderers[0].forceRenderingOff;
            p6.SetState(12f / p6.duration, 0f); bool on12 = !p6.templeEnergy.renderers[0].forceRenderingOff;
            var m = p6.templeEnergy.renderers[0].GetComponent<MeshFilter>().sharedMesh; var u1 = new List<Vector2>(); m.GetUVs(1, u1);
            float mn = 999f, mx = 0f; foreach (var u in u1) { mn = Mathf.Min(mn, u.x); mx = Mathf.Max(mx, u.x); }
            sb.AppendLine("temple energy: dormant hidden " + off0 + ", drawn at 12 s " + on12 + ", verts " + m.vertexCount + ", arrival " + F(mn) + " .. " + F(mx) + " s");
            p6.PreviewReset();
        }
        else sb.AppendLine("temple energy: NOT WIRED");
        if (p6.runeSquares) sb.AppendLine("rune squares arrival mode " + p6.runeSquares.HasArrival);
        return sb.ToString();
    }

    // ------------------------------------------------------------------ renders
    class Shooter : System.IDisposable
    {
        readonly GameObject go; public readonly Camera cam; readonly RenderTexture rt; readonly Texture2D tex; readonly bool async; readonly int w, h;
        public Shooter(int w, int h)
        {
            this.w = w; this.h = h;
            async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            var main = Camera.main;
            go = new GameObject("A3RenderCam") { hideFlags = HideFlags.HideAndDontSave };
            cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            var src = main != null ? main.GetComponent("UniversalAdditionalCameraData") : null;
            if (src != null) { var dst = go.AddComponent(src.GetType()); EditorUtility.CopySerialized(src, dst); }
            cam.farClipPlane = 1500f; cam.nearClipPlane = 0.1f; cam.useOcclusionCulling = false;
            rt = new RenderTexture(w, h, 24) { antiAliasing = 1 };
            tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
        }
        public Texture2D Shot(Vector3 pos, Vector3 look, float fov)
        {
            cam.transform.position = pos; cam.transform.LookAt(look, Vector3.up); cam.fieldOfView = fov;
            cam.Render(); cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }
        public void Dispose()
        {
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
            ShaderUtil.allowAsyncCompilation = async;
        }
    }

    static void Save(Texture2D t, string name) { File.WriteAllBytes(Path.Combine(Reports, name + ".png"), t.EncodeToPNG()); }

    /// <summary>Crystals 0..3 (pedestal light per crystal), the circle mid-spin, the temple wall energy at three times. No state is
    /// changed for good: crystals and glows are put back, the awakening goes back to where it was.</summary>
    public static string RenderChecks(int w = 1280, int h = 720)
    {
        var p6 = P6; var root = Root; if (!p6 || !root) return "A3 render: scene objects missing";
        var altar = root.GetComponent<OrbAltar>();
        Directory.CreateDirectory(Reports);
        float t0 = p6.T, i0 = p6.IdleSeconds; bool aw = p6.Awakened;
        bool[] was = new bool[3]; for (int i = 0; i < 3; i++) was[i] = altar.diamonds[i] && altar.diamonds[i].activeSelf;
        var names = new List<string>();
        // root-local -> world helpers
        System.Func<float, float, float, Vector3> R = (x, y, z) => root.TransformPoint(new Vector3(x, y, z));
        System.Func<float, float, float, Vector3> Tp = (x, y, z) => p6.transform.TransformPoint(new Vector3(x, y, z));
        try
        {
            using (var sh = new Shooter(w, h))
            {
                // 1. crystals 0..3 at the dormant temple (s = 0); order of placement 1, 2, 3
                int[] order = { 2, 0, 1 };
                for (int k = 0; k <= 3; k++)
                {
                    p6.SetState(0f, 0f);
                    var g = new float[3];
                    for (int j = 0; j < 3; j++) { bool on = System.Array.IndexOf(order, j) < k; g[j] = on ? 1f : 0f; if (altar.diamonds[j]) altar.diamonds[j].SetActive(on); }
                    altar.ApplyVisual(k == 3 ? 1f : 0f, g[0], g[1], g[2]);
                    Save(sh.Shot(R(1.2f, 65.3f, -12.2f), R(0.3f, 64.1f, 0.2f), 52f), "crystals_" + k); names.Add("crystals_" + k);
                }
                // half-faded pedestal (0.5 of the 1.2 s ease) for the record
                altar.ApplyVisual(0f, Mathf.SmoothStep(0, 1, 0.5f), 0f, 0f);
                for (int j = 0; j < 3; j++) if (altar.diamonds[j]) altar.diamonds[j].SetActive(j == 0);
                Save(sh.Shot(R(4.33f - 2.4f, 64.7f, 2.5f - 2.8f), R(4.33f, 64.2f, 2.5f), 50f), "pedestal_fade_half"); names.Add("pedestal_fade_half");
                altar.ApplyVisual(0f, 1f, 0f, 0f);
                Save(sh.Shot(R(4.33f - 2.4f, 64.7f, 2.5f - 2.8f), R(4.33f, 64.2f, 2.5f), 50f), "pedestal_close_lit"); names.Add("pedestal_close_lit");

                // 2. circle: all crystals placed, awakening running; top-down-ish views at several seconds
                for (int j = 0; j < 3; j++) if (altar.diamonds[j]) altar.diamonds[j].SetActive(true);
                altar.ApplyVisual(1f, 1f, 1f, 1f);
                foreach (float s in new[] { 1.5f, 6f, 12f, 26f })
                {
                    p6.SetState(s / p6.duration, 0f);
                    string n = "circle_s" + ((int)(s * 10f)).ToString("000");
                    Save(sh.Shot(R(0f, 71.5f, -6.5f), R(0f, 62.75f, 0f), 55f), n); names.Add(n);
                }

                // 3. temple wall energy at three times (+ dormant), two views
                foreach (float s in new[] { 0f, 9f, 13f, 18f, 24f })
                {
                    p6.SetState(s / p6.duration, 0f);
                    string a = "temple_s" + ((int)s).ToString("00");
                    Save(sh.Shot(Tp(0f, 78f, -38f), Tp(0f, 70f, 10f), 60f), a + "_front"); names.Add(a + "_front");
                    Save(sh.Shot(Tp(52f, 80f, -18f), Tp(20f, 70f, 20f), 60f), a + "_east"); names.Add(a + "_east");
                }
                p6.SetState(24f / p6.duration, 0f);
                Save(sh.Shot(Tp(-50f, 82f, 90f), Tp(-18f, 70f, 45f), 60f), "temple_s24_westback"); names.Add("temple_s24_westback");
            }
        }
        finally
        {
            for (int i = 0; i < 3; i++) if (altar.diamonds[i]) altar.diamonds[i].SetActive(was[i]);
            altar.ApplyVisual(altar.AllFilled ? 1f : 0f, altar.IsFilled(0) ? 1f : 0f, altar.IsFilled(1) ? 1f : 0f, altar.IsFilled(2) ? 1f : 0f);
            p6.SetAwakened(aw); p6.SetState(t0, i0);
        }
        return names.Count + " renders in " + Path.GetFullPath(Reports) + ": " + string.Join(", ", names);
    }
}
#endif
