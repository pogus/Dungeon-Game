using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// A2 (2026-11-10): the orb platform becomes the temple FORECOURT (layout option 1).
///  - P1_Platform root moved 2 m (local -x) so the altar sits on the temple axis; the forecourt is exactly as wide as the
///    temple front stair (14.2 m) and runs north until it meets that stair, open on the north side.
///  - One wide natural-stone stair west (to the plaza) and one east (to the road), built by the same generator.
///  - Old shell, colliders, riser glyphs and radial beams archived (disabled) under P1_Platform/_Archive_A2;
///    the two copied House_18 step flights disabled; P6 Conduit_wave disabled (replaced by organic veins).
///  - Energy overlay (Reliquary/Hub/EnergyFlow): invisible while dormant, arrives along veins and around the border on
///    the P6 clock (PlatformEnergyA2, driven by TempleAwakeningP6.Evaluate). Reverses exactly.
/// Re-running Build is idempotent: it rebuilds only the A2_* children and never shifts or archives twice.
/// Do NOT run the old "P1 Build" menu afterwards: it destroys P1_Platform (sockets, P7 wiring, this layout).
/// </summary>
public static class PlatformA2
{
    public const string Dir = "Assets/_Game/Art/Hub/Platform/A2";
    const string Seed = "A2/";
    public const float H = 62.75f, S = 7.1f, NorthZ = 9.9f, Bottom = 58.4f, PlazaY = 61.5f;
    public const float StairZ0 = -5f, StairZ1 = 3f;
    public const float WestRise = 1.25f / 8f, EastRise = 0.17f, Run = 0.45f;
    public static readonly Vector3 Shift = new Vector3(-2f, 0f, 0f);       // root move in its own local frame
    public static readonly Vector2[] Pedestals = { new Vector2(4.33f, 2.5f), new Vector2(-4.33f, 2.5f), new Vector2(0f, -5f) };
    public static readonly Vector2 Door = new Vector2(0f, 31.0f);

    [MenuItem("Tools/Reliquary/Hub/A2 Build forecourt + energy")] static void MBuild() { Debug.Log(Build()); }
    [MenuItem("Tools/Reliquary/Hub/A2 Walk tests")] static void MWalk() { Debug.Log(WalkTests()); }
    [MenuItem("Tools/Reliquary/Hub/A2 Render layout options")] static void MOpt() { Debug.Log(RenderOptions()); }

    // ------------------------------------------------------------------ mesh builder
    class MB
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>(), uv1 = new List<Vector2>();
        public readonly List<int> t = new List<int>();
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nor)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) n.Add(nor);
            uv.Add(Vector2.zero); uv.Add(Vector2.up); uv.Add(Vector2.one); uv.Add(Vector2.right);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }
    }

    static readonly List<(Vector3 c, Vector3 s)> sCols = new List<(Vector3, Vector3)>();

    /// <summary>Axis box without a bottom face (20 verts), optional collider.</summary>
    static void Box(MB mb, float x0, float y0, float z0, float x1, float y1, float z1, bool collide = true)
    {
        var a = new Vector3(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Min(z0, z1));
        var b = new Vector3(Mathf.Max(x0, x1), Mathf.Max(y0, y1), Mathf.Max(z0, z1));
        Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        mb.Quad(P(a.x, b.y, a.z), P(a.x, b.y, b.z), P(b.x, b.y, b.z), P(b.x, b.y, a.z), Vector3.up);
        mb.Quad(P(a.x, a.y, a.z), P(a.x, b.y, a.z), P(b.x, b.y, a.z), P(b.x, a.y, a.z), Vector3.back);
        mb.Quad(P(b.x, a.y, b.z), P(b.x, b.y, b.z), P(a.x, b.y, b.z), P(a.x, a.y, b.z), Vector3.forward);
        mb.Quad(P(a.x, a.y, b.z), P(a.x, b.y, b.z), P(a.x, b.y, a.z), P(a.x, a.y, a.z), Vector3.left);
        mb.Quad(P(b.x, a.y, a.z), P(b.x, b.y, a.z), P(b.x, b.y, b.z), P(b.x, a.y, b.z), Vector3.right);
        if (collide) sCols.Add(((a + b) * 0.5f, b - a));
    }

    static void Col(float x0, float y0, float z0, float x1, float y1, float z1)
    {
        var a = new Vector3(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Min(z0, z1));
        var b = new Vector3(Mathf.Max(x0, x1), Mathf.Max(y0, y1), Mathf.Max(z0, z1));
        sCols.Add(((a + b) * 0.5f, b - a));
    }

    static float R01(System.Random r) => (float)r.NextDouble();
    static float Rs(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

    // ------------------------------------------------------------------ scene access
    static Transform Root => GameObject.Find("P1_Platform")?.transform;
    static Vector3 W(Transform root, float x, float y, float z) => root.TransformPoint(new Vector3(x, y, z));

    static bool sIgnoreA2;
    /// <summary>Ground height under root-local (x,z), ignoring triggers; -999 if nothing.</summary>
    static float Ground(Transform root, float x, float z, float from = 90f)
    {
        var w = W(root, x, 0f, z);
        var hits = Physics.RaycastAll(new Vector3(w.x, from, w.z), Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore);
        float best = -999f;
        foreach (var h in hits)
        {
            if (sIgnoreA2 && h.collider.transform.IsChildOf(root)) continue;
            if (h.point.y > best) best = h.point.y;
        }
        return best;
    }

    // ------------------------------------------------------------------ assets
    static Material StoneMat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/" + name + ".mat");

    static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/Platform", "A2");
        if (!AssetDatabase.IsValidFolder(Dir + "/Meshes")) AssetDatabase.CreateFolder(Dir, "Meshes");
    }

    static UnityEngine.Mesh SaveMesh(string name, MB mb, bool withArrival)
    {
        string path = Dir + "/Meshes/A2_" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        bool create = mesh == null;
        if (create) mesh = new UnityEngine.Mesh();
        mesh.Clear();
        mesh.name = "A2_" + name;
        if (mb.v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(mb.v); mesh.SetNormals(mb.n); mesh.SetUVs(0, mb.uv);
        if (withArrival) mesh.SetUVs(1, mb.uv1);
        mesh.SetTriangles(mb.t, 0);
        mesh.RecalculateBounds();
        if (withArrival) { var b = mesh.bounds; b.Expand(0.5f); mesh.bounds = b; }
        if (create) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static int sVerts;
    static GameObject Part(Transform parent, string name, MB mb, Material mat, bool arrival = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(name, mb, arrival);
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        if (arrival) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
        sVerts += mb.v.Count;
        return go;
    }

    static Material EnergyMat(string name, Texture tex)
    {
        string path = Dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find("Reliquary/Hub/EnergyFlow");
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_Color", new Color(0.25f, 1.6f, 1.5f, 1f));
        m.SetFloat("_EnergyTime", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ build
    public static string Build()
    {
        if (EditorApplication.isPlaying) return "A2: stop Play first";
        var log = new StringBuilder();
        var root = Root; if (root == null) return "A2: P1_Platform not found";
        var altar = root.GetComponent<OrbAltar>();
        var p6s = Object.FindObjectsByType<TempleAwakeningP6>(FindObjectsInactive.Include); var p6 = p6s.Length > 0 ? p6s[0] : null;
        EnsureFolders();
        sCols.Clear(); sVerts = 0;

        // ---- 1. archive + shift (once)
        var archive = root.Find("_Archive_A2");
        if (archive == null)
        {
            archive = new GameObject("_Archive_A2").transform; archive.SetParent(root, false);
            void Arc(Transform t) { if (t != null) { t.SetParent(archive, true); log.AppendLine("archived " + t.name); } }
            Arc(root.Find("Shell")); Arc(root.Find("Colliders"));
            var rf = root.Find("RuneFloor");
            if (rf) { Arc(rf.Find("Stair_Glyphs")); Arc(rf.Find("Radial_Beams")); }
            archive.gameObject.SetActive(false);
            root.position += root.rotation * Shift;
            log.AppendLine("root moved by local " + Shift + " -> " + root.position.ToString("F3"));
        }
        // copied house steps on the east (user hand-copied House_18 steps; disabled, not deleted)
        var steps = GameObject.Find("VALLEY_Reclaimed/Buildings/hut_17/House_18_Village_HerbalistHut_Clay/H_StoneSteps");
        if (steps)
            foreach (Transform c in steps.transform)
                if ((c.name == "GameObject" || c.name == "GameObject (1)") && c.gameObject.activeSelf) { c.gameObject.SetActive(false); log.AppendLine("disabled " + c.name + " (House_18 step copy)"); }
        if (p6)
        {
            var cw = p6.transform.Find("Conduit_wave");
            if (cw && cw.gameObject.activeSelf) { cw.gameObject.SetActive(false); log.AppendLine("disabled P6 Conduit_wave (black line)"); }
        }
        // previous A2 build
        foreach (var n in new[] { "A2_Forecourt", "A2_Colliders", "A2_Energy" })
        { var o = root.Find(n); if (o) Object.DestroyImmediate(o.gameObject); }
        Physics.SyncTransforms();

        // ---- 2. forecourt
        var court = new GameObject("A2_Forecourt").transform; court.SetParent(root, false);
        var top = new MB(); var plinth = new MB(); var wall = new MB(); var posts = new MB(); var path = new MB();
        Box(top, -S, 59.4f, -S, S, H, NorthZ);
        // skirt (plinth tier) on the south and east, and on the sides of the northern extension
        float sk = 0.5f, skTop = H - 0.6f;
        Box(plinth, -S - sk, Bottom, -S - sk, S + sk, skTop, -S);
        Box(plinth, S, Bottom, -S, S + sk, skTop, StairZ0 - 0.45f);
        Box(plinth, S, Bottom, StairZ1 + 0.45f, S + sk, skTop, NorthZ);
        Box(plinth, -S - sk, Bottom, StairZ1 + 0.45f, -S, skTop, NorthZ);
        // low mossy walls (as P1) with posts at corners and at both stair openings; north side open to the temple
        float wi = S - 0.45f;
        WallRun(wall, true, -S, -wi, -S + 0.7f, S - 0.7f, "south");
        WallRun(wall, false, -S, -wi, -S + 0.7f, StairZ0 - 0.7f, "west_s");
        WallRun(wall, false, -S, -wi, StairZ1 + 0.7f, NorthZ - 0.7f, "west_n");
        WallRun(wall, false, wi, S, -S + 0.7f, StairZ0 - 0.7f, "east_s");
        WallRun(wall, false, wi, S, StairZ1 + 0.7f, NorthZ - 0.7f, "east_n");
        foreach (var x in new[] { -S + 0.35f, S - 0.35f })
            foreach (var z in new[] { -S + 0.35f, StairZ0 - 0.35f, StairZ1 + 0.35f, NorthZ - 0.35f }) Post(posts, x, z);

        // ---- 3. stairs (same generator both sides)
        var tread = new MB(); var cheek = new MB();
        sIgnoreA2 = true;
        string west = Stair(root, tread, cheek, -1, WestRise, 8, "west");
        string east = Stair(root, tread, cheek, +1, EastRise, 20, "east");
        PlazaApron(root, path, -S - 7 * Run);
        sIgnoreA2 = false;
        log.AppendLine(west); log.AppendLine(east);

        var lime = StoneMat("Hub_StoneLimestone"); var carved = StoneMat("Hub_StoneCarved");
        Part(court, "Forecourt_Top", top, lime);
        Part(court, "Forecourt_Plinth", plinth, carved);
        Part(court, "Forecourt_Wall", wall, StoneMat("Hub_StoneMoss"));
        Part(court, "Forecourt_Posts", posts, carved);
        Part(court, "Stair_Treads", tread, lime);
        Part(court, "Stair_Cheeks", cheek, carved);
        Part(court, "Plaza_Apron", path, StoneMat("Hub_StonePath"));
        var colGo = new GameObject("A2_Colliders"); colGo.transform.SetParent(root, false);
        foreach (var c in sCols) { var bc = colGo.AddComponent<BoxCollider>(); bc.center = c.c; bc.size = c.s; }
        log.AppendLine("stone verts " + sVerts + ", colliders " + sCols.Count);
        Physics.SyncTransforms();

        // ---- 4. energy overlay
        sVerts = 0;
        var energy = new GameObject("A2_Energy").transform; energy.SetParent(root, false);
        var lib = AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset");
        var matLine = EnergyMat("A2_EnergyLine", null);
        var matGlyph = EnergyMat("A2_EnergyGlyph", lib != null ? lib.atlas : null);
        var rends = new List<Renderer>();
        var rfl = root.Find("RuneFloor");
        var lines = rfl ? rfl.Find("Rune_Lines") : null; var glyphs = rfl ? rfl.Find("Rune_Glyphs") : null;
        if (lines) rends.Add(Part(energy, "Energy_RuneLines", Overlay(root, lines, 1f), matLine, true).GetComponent<Renderer>());
        if (glyphs) rends.Add(Part(energy, "Energy_RuneGlyphs", Overlay(root, glyphs, 0.8f), matGlyph, true).GetComponent<Renderer>());
        var veins = new MB();
        for (int i = 0; i < 3; i++)
        {
            var p = Pedestals[i]; var dir = (-p).normalized;
            FlatVein(veins, p + dir * 0.95f, dir * (p.magnitude - 2.15f), 0f, 1.8f, "ped" + i);
        }
        string tv = TempleVein(root, veins);
        log.AppendLine(tv);
        rends.Add(Part(energy, "Energy_Veins", veins, matLine, true).GetComponent<Renderer>());
        var pe = energy.gameObject.AddComponent<PlatformEnergyA2>();
        pe.renderers = rends.ToArray();
        pe.fullyLitAt = 9.5f;
        pe.Evaluate(0f, 0f);
        log.AppendLine("energy verts " + sVerts + " (" + rends.Count + " renderers)");

        // ---- 5. wiring
        if (altar)
        {
            // altar keeps OnAllFilled/OnNoLongerFilled and its pedestal glyph beams; the floor runes no longer glow from the
            // altar (they would light all at once); the arriving overlay does it instead.
            var keep = new List<Renderer>();
            foreach (var b in altar.beams) if (b && b.transform.IsChildOf(root) && !b.transform.IsChildOf(archive)) keep.Add(b);
            foreach (var r in altar.runes) if (r) { r.SetPropertyBlock(null); }
            altar.runes = new Renderer[0];
            altar.beams = keep.ToArray();
            EditorUtility.SetDirty(altar);
            log.AppendLine("altar runes -> none, beams -> " + keep.Count);
        }
        if (p6)
        {
            p6.platformEnergy = pe; EditorUtility.SetDirty(p6);
            if (p6.runeSquares)
            {
                var so = new SerializedObject(p6.runeSquares); var pr = so.FindProperty("dormantGlow");
                if (pr != null) { pr.floatValue = 0f; so.ApplyModifiedProperties(); log.AppendLine("RuneSquareSet dormantGlow -> 0"); }
            }
            EvalP6(p6, 0f);
        }
        // dormant colour of the carved floor glyphs (should not read as blue)
        if (glyphs) { var m = glyphs.GetComponent<Renderer>().sharedMaterial; if (m && m.HasProperty("_DormantColor")) log.AppendLine("P1_RuneGlyph _DormantColor " + m.GetColor("_DormantColor")); }

        // ---- 6. anything foreign inside the new forecourt volume?
        int foreign = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (r.transform.IsChildOf(root) || r is ParticleSystemRenderer) continue;
            var l = root.InverseTransformPoint(r.bounds.center);
            if (Mathf.Abs(l.x) < S && l.z > -S && l.z < NorthZ && r.bounds.min.y < H + 0.3f && r.bounds.max.y > H - 0.5f && r.bounds.size.magnitude < 30f)
            { if (foreign++ < 12) log.AppendLine("  inside forecourt: " + PathOf(r.transform) + " at " + l.ToString("F1")); }
        }
        log.AppendLine("foreign renderers in forecourt volume: " + foreign);

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        AssetDatabase.SaveAssets();
        return "A2 build\n" + log;
    }

    static string PathOf(Transform t) { var s = t.name; while (t.parent) { t = t.parent; s = t.name + "/" + s; } return s; }

    static void EvalP6(TempleAwakeningP6 p6, float s)
    {
        var m = typeof(TempleAwakeningP6).GetMethod("Evaluate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        m.Invoke(p6, new object[] { s, 0f });
    }

    static void WallRun(MB mb, bool alongX, float fixedA, float fixedB, float from, float to, string key)
    {
        float len = to - from; if (len < 0.35f) return;
        int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.25f));
        float gap = 0.05f, bl = (len - gap * (n - 1)) / n;
        var rng = new System.Random(RuneSequence.SeedFrom(Seed + "wall/" + key));
        for (int i = 0; i < n; i++)
        {
            float s0 = from + i * (bl + gap), s1 = s0 + bl;
            float tp = H + 0.52f + Rs(rng) * 0.04f;
            if (alongX) Box(mb, s0, H - 0.05f, fixedA, s1, tp, fixedB);
            else Box(mb, fixedA, H - 0.05f, s0, fixedB, tp, s1);
        }
    }

    static void Post(MB mb, float x, float z)
    {
        Box(mb, x - 0.35f, H - 0.05f, z - 0.35f, x + 0.35f, H + 0.85f, z + 0.35f);
        Box(mb, x - 0.43f, H + 0.85f, z - 0.43f, x + 0.43f, H + 0.99f, z + 0.43f);
    }

    /// <summary>
    /// One wide natural-stone stair leaving the forecourt edge (side -1 = west, +1 = east) across z StairZ0..StairZ1.
    /// Each tread is 2-4 slabs with seeded widths, +-1.5 cm height, +-4 cm nosing and 3 cm joints; one collider per tread.
    /// Stops at maxRisers or where the ground reaches the tread (adaptive on the sloping east side).
    /// </summary>
    static string Stair(Transform root, MB tread, MB cheek, int side, float rise, int maxRisers, string key)
    {
        var rng = new System.Random(RuneSequence.SeedFrom(Seed + "stair/" + key));
        float z0 = StairZ0, z1 = StairZ1;
        int k = 0; float lastTop = H; float edge = side * S;
        for (k = 1; k <= maxRisers; k++)
        {
            float tTop = H - k * rise;
            float xa = edge + side * (k - 1) * Run, xb = edge + side * k * Run;
            // ground under the outer half of this tread (max across the width)
            // lowest ground across the width under the outer half of this tread: the stair runs on until even the lowest
            // side is met (where the ground is higher the outer treads simply sink into it)
            float g = 999f;
            for (float z = z0 + 0.2f; z <= z1 - 0.2f; z += 0.6f) g = Mathf.Min(g, Ground(root, (xa + xb) * 0.5f + side * 0.15f, z));
            bool last = k == maxRisers || g >= tTop - 0.05f;
            if (side < 0 && k == maxRisers) break;   // west: 8th riser lands on the plaza/apron level
            // slabs
            int nSlab = 2 + rng.Next(3);
            var cuts = new List<float> { z0 };
            for (int s = 1; s < nSlab; s++) cuts.Add(Mathf.Lerp(z0, z1, (s + Rs(rng) * 0.3f) / nSlab));
            cuts.Add(z1);
            for (int s = 0; s < nSlab; s++)
            {
                float za = cuts[s] + (s > 0 ? 0.015f : 0f), zb = cuts[s + 1] - (s < nSlab - 1 ? 0.015f : 0f);
                float h = tTop + Rs(rng) * 0.015f, nose = Rs(rng) * 0.04f;
                float xo = xb + side * nose;   // outer (nosing) edge
                Box(tread, Mathf.Min(xa, xo), Bottom, za, Mathf.Max(xa, xo), h, zb, false);
            }
            Col(Mathf.Min(xa, xb), Bottom, z0, Mathf.Max(xa, xb), tTop, z1);   // one walkable collider per tread
            // cheeks
            float ct = tTop + 0.4f;
            Box(cheek, Mathf.Min(xa, xb) - 0.01f, Bottom, z0 - 0.45f, Mathf.Max(xa, xb) + 0.01f, ct, z0, true);
            Box(cheek, Mathf.Min(xa, xb) - 0.01f, Bottom, z1, Mathf.Max(xa, xb) + 0.01f, ct, z1 + 0.45f, true);
            lastTop = tTop;
            if (last) break;
        }
        int treads = side < 0 ? maxRisers - 1 : Mathf.Min(k, maxRisers);
        return key + " stair: " + treads + " treads, rise " + rise.ToString("F3") + ", foot at local x " + (edge + side * treads * Run).ToString("F2") + ", last tread top " + lastTop.ToString("F2");
    }

    /// <summary>Flagstone apron at plaza level from the west stair foot to the plaza rim, only where there is a gap.</summary>
    static void PlazaApron(Transform root, MB mb, float footX)
    {
        var c = root.InverseTransformPoint(PlatformP1.PlazaCentreWorld);
        var rng = new System.Random(RuneSequence.SeedFrom(Seed + "apron"));
        for (float z = StairZ0; z < StairZ1 - 0.01f; z += 1f)
        {
            float zm = z + 0.5f; float dz = zm - c.z; float s2 = PlatformP1.PlazaRadius * PlatformP1.PlazaRadius - dz * dz;
            float arcX = s2 > 0f ? c.x + Mathf.Sqrt(s2) : -999f;
            float end = Mathf.Max(arcX - 0.4f, footX - 5.5f);
            if (end >= footX - 0.05f) continue;
            float x = footX;
            while (x > end + 0.05f)
            {
                float len = Mathf.Min(x - end, 0.9f + R01(rng) * 0.6f);
                Box(mb, x - len + 0.02f, PlazaY - 1.2f, z + 0.02f, x - 0.02f, PlazaY + 0.03f + Rs(rng) * 0.008f, z + 0.98f, false);
                x -= len;
            }
            Col(end, PlazaY - 1.2f, z, footX, PlazaY + 0.03f, z + 1f);
        }
    }

    // ------------------------------------------------------------------ energy overlay
    /// <summary>Arrival second of the energy at a root-local floor point (dais part).</summary>
    public static float Arrival(Vector3 p)
    {
        float ax = Mathf.Abs(p.x), az = Mathf.Abs(p.z);
        if (Mathf.Max(ax, az) < 5.4f)
        {
            float r = new Vector2(p.x, p.z).magnitude;
            return 1.8f + 0.2f * r + Hash(Mathf.Round(p.x * 2f), Mathf.Round(p.z * 2f)) * 0.12f;
        }
        // border band: perimeter coordinate of the 6.2 square, energy enters next to each pedestal and travels both ways
        const float R = 6.2f, L = 8f * R;
        float u;
        if (ax >= az) u = p.x > 0f ? (p.z + R) : (4f * R + (R - p.z));
        else u = p.z > 0f ? (2f * R + (R - p.x)) : (6f * R + (p.x + R));
        float d = 999f;
        foreach (var su in new[] { R + 2.5f, 4f * R + R - 2.5f, 6f * R + R })
        { float dd = Mathf.Abs(u - su); dd = Mathf.Min(dd, L - dd); d = Mathf.Min(d, dd); }
        // seeded per-cell lag (0..0.35 s) so the front breaks up instead of a straight pulse
        return 1.6f + d / 2.6f + Hash(Mathf.Floor(u / 0.9f), 7f) * 0.35f;
    }

    static float Hash(float a, float b)
    {
        float h = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5453f;
        return h - Mathf.Floor(h);
    }

    /// <summary>Copy of a floor rune mesh in root space with per-vertex arrival (per-quad, so a glyph fades as one piece).</summary>
    static MB Overlay(Transform root, Transform src, float bright)
    {
        var mb = new MB();
        var mesh = src.GetComponent<MeshFilter>().sharedMesh;
        var m = root.worldToLocalMatrix * src.localToWorldMatrix;
        var vs = mesh.vertices; var uvs = mesh.uv; var tris = mesh.triangles;
        foreach (var v in vs) { mb.v.Add(m.MultiplyPoint3x4(v) + Vector3.up * 0.004f); mb.n.Add(Vector3.up); }
        if (uvs.Length == vs.Length) mb.uv.AddRange(uvs); else for (int i = 0; i < vs.Length; i++) mb.uv.Add(Vector2.zero);
        var arr = new float[vs.Length]; for (int i = 0; i < arr.Length; i++) arr[i] = -1f;
        for (int t = 0; t < tris.Length; t += 3)
        {
            // triangle centroid decides (quads share 2 tris -> nearly identical value)
            var c = (mb.v[tris[t]] + mb.v[tris[t + 1]] + mb.v[tris[t + 2]]) / 3f; float a = Arrival(c);
            for (int k = 0; k < 3; k++) if (arr[tris[t + k]] < 0f || a > arr[tris[t + k]]) arr[tris[t + k]] = a;
        }
        for (int i = 0; i < arr.Length; i++) mb.uv1.Add(new Vector2(Mathf.Max(0f, arr[i]), bright));
        mb.t.AddRange(tris);
        return mb;
    }

    /// <summary>
    /// Organic vein along a polyline (root space): perpendicular seeded wobble tapering to the ends, varying width,
    /// 2-4 small branches. Arrival interpolates t0..t1 along the length; branches continue at the same speed.
    /// </summary>
    static void Vein(MB mb, List<Vector3> pts, float t0, float t1, string key, float amp, float w0, float w1, int branchMin, int branchMax, float bright = 1f)
    {
        var rng = new System.Random(RuneSequence.SeedFrom(Seed + "vein/" + key));
        int n = pts.Count; if (n < 2) return;
        var cum = new float[n]; for (int i = 1; i < n; i++) cum[i] = cum[i - 1] + Vector3.Distance(pts[i - 1], pts[i]);
        float total = cum[n - 1]; if (total < 0.01f) return;
        float f1 = 0.35f + R01(rng) * 0.25f, f2 = 0.9f + R01(rng) * 0.5f, ph1 = R01(rng) * 6.283f, ph2 = R01(rng) * 6.283f, wph = R01(rng) * 6.283f;
        var centre = new List<Vector3>(); var side = new List<Vector3>(); var width = new List<float>(); var arr = new List<float>();
        for (int i = 0; i < n; i++)
        {
            var d = (i < n - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]); d.y = 0f;
            if (d.sqrMagnitude < 1e-6f) d = i > 0 ? (pts[i] - pts[i - 1]) : Vector3.forward;
            d.y = 0f; if (d.sqrMagnitude < 1e-6f) d = Vector3.forward;
            var sd = Vector3.Cross(Vector3.up, d.normalized);
            float u = cum[i] / total, s = cum[i];
            float taper = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u)) * 0.85f + 0.15f;
            float off = amp * taper * (Mathf.Sin(6.283f * f1 * s / 2f + ph1) * 0.65f + Mathf.Sin(6.283f * f2 * s / 2f + ph2) * 0.35f);
            if (i == 0 || i == n - 1) off = 0f;
            centre.Add(pts[i] + sd * off); side.Add(sd);
            width.Add(Mathf.Lerp(w0, w1, u) * (1f + 0.3f * Mathf.Sin(s * 2.3f + wph)));
            arr.Add(Mathf.Lerp(t0, t1, u));
        }
        Ribbon(mb, centre, side, width, arr, bright);
        // branches
        float speed = total / Mathf.Max(0.01f, t1 - t0);
        int nb = branchMin + rng.Next(branchMax - branchMin + 1);
        for (int b = 0; b < nb; b++)
        {
            int i0 = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(0.2f, 0.8f, (b + 0.5f + Rs(rng) * 0.3f) / nb) * (n - 1)), 1, n - 2);
            if (Mathf.Abs(pts[i0 + 1].y - pts[i0].y) > 0.02f || Mathf.Abs(pts[i0].y - pts[i0 - 1].y) > 0.02f) continue; // flat ground only
            var d = centre[i0 + 1] - centre[i0]; d.y = 0f; d.Normalize();
            float ang = (rng.Next(2) == 0 ? -1f : 1f) * (35f + R01(rng) * 25f);
            var bd = Quaternion.Euler(0f, ang, 0f) * d;
            float len = 0.4f + R01(rng) * 0.8f; int m = Mathf.Max(3, Mathf.CeilToInt(len / 0.2f));
            var bc = new List<Vector3>(); var bs = new List<Vector3>(); var bw = new List<float>(); var ba = new List<float>();
            float bend = Rs(rng) * 25f;
            for (int j = 0; j <= m; j++)
            {
                float u = (float)j / m;
                var dir = Quaternion.Euler(0f, bend * u, 0f) * bd;
                var p = (j == 0 ? centre[i0] : bc[j - 1] + dir * (len / m));
                bc.Add(p); bs.Add(Vector3.Cross(Vector3.up, dir));
                bw.Add(Mathf.Lerp(width[i0] * 0.6f, 0.015f, u));
                ba.Add(arr[i0] + u * len / speed);
            }
            Ribbon(mb, bc, bs, bw, ba, bright * 0.8f);
        }
    }

    static void Ribbon(MB mb, List<Vector3> c, List<Vector3> s, List<float> w, List<float> a, float bright)
    {
        int b = mb.v.Count;
        for (int i = 0; i < c.Count; i++)
        {
            mb.v.Add(c[i] - s[i] * w[i] * 0.5f); mb.v.Add(c[i] + s[i] * w[i] * 0.5f);
            mb.n.Add(Vector3.up); mb.n.Add(Vector3.up);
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

    static void FlatVein(MB mb, Vector2 from, Vector2 delta, float t0, float t1, string key)
    {
        var pts = new List<Vector3>();
        float len = delta.magnitude; int n = Mathf.Max(4, Mathf.CeilToInt(len / 0.25f));
        for (int i = 0; i <= n; i++) { var p = from + delta * ((float)i / n); pts.Add(new Vector3(p.x, H + 0.03f, p.y)); }
        Vein(mb, pts, t0, t1, key, 0.16f, 0.15f, 0.07f, 2, 3);
    }

    /// <summary>Centre -> across the forecourt -> up the temple stair to the door, following the surface (risers included).</summary>
    static string TempleVein(Transform root, MB mb)
    {
        var raw = new List<Vector3>();
        float prevY = H + 0.03f;
        float z = 1.25f;
        sIgnoreA2 = false;
        while (z <= Door.y)
        {
            float g = Ground(root, 0f, z);
            if (g < prevY - 1f || g > prevY + 0.7f) g = prevY - 0.03f; // ignore stray hits (lintels, props)
            float y = g + 0.03f;
            if (raw.Count > 0 && Mathf.Abs(y - raw[raw.Count - 1].y) > 0.04f)
            {
                // riser between the previous sample and this one: find it and climb its face
                float lo = raw[raw.Count - 1].z, hi = z, yl = raw[raw.Count - 1].y - 0.03f;
                for (int it = 0; it < 8; it++) { float mid = (lo + hi) * 0.5f; float gm = Ground(root, 0f, mid); if (Mathf.Abs(gm - yl) < 0.03f) lo = mid; else hi = mid; }
                float zr = lo + (hi - lo) * 0.5f - 0.035f * Mathf.Sign(y - raw[raw.Count - 1].y);
                raw.Add(new Vector3(0f, raw[raw.Count - 1].y, zr));
                raw.Add(new Vector3(0f, y, zr));
            }
            raw.Add(new Vector3(0f, y, z));
            prevY = y;
            z += 0.3f;
        }
        // wobble only sideways (x); the path stays on the axis overall
        Vein(mb, raw, 2.0f, 8.4f, "temple", 0.3f, 0.16f, 0.09f, 3, 4);
        return "temple vein: " + raw.Count + " points, z 1.25.." + Door.y.ToString("F1") + ", top y " + prevY.ToString("F2");
    }

    // ------------------------------------------------------------------ walk tests
    static Vector3 Walk(Transform root, Vector2[] wp, out float stall)
    {
        var go = new GameObject("A2_WalkTest") { hideFlags = HideFlags.HideAndDontSave };
        var cc = go.AddComponent<CharacterController>();
        cc.radius = 0.35f; cc.height = 1.8f; cc.center = new Vector3(0f, 0.9f, 0f); cc.stepOffset = 0.45f; cc.slopeLimit = 55f; cc.skinWidth = 0.03f;
        var s0 = W(root, wp[0].x, 0f, wp[0].y); s0.y = Ground(root, wp[0].x, wp[0].y) + 0.05f;
        go.transform.position = s0; Physics.SyncTransforms();
        float vy = 0f; stall = 0f;
        try
        {
            for (int i = 1; i < wp.Length; i++)
            {
                var tgt = W(root, wp[i].x, 0f, wp[i].y);
                float still = 0f; var last = go.transform.position;
                for (int it = 0; it < 4000; it++)
                {
                    var p = go.transform.position; var d = new Vector3(tgt.x - p.x, 0f, tgt.z - p.z);
                    if (d.magnitude < 0.25f) break;
                    vy = cc.isGrounded ? -2f : vy - 9.81f * 0.02f;
                    cc.Move((d.normalized * 4f + Vector3.up * vy) * 0.02f);
                    if ((go.transform.position - last).magnitude < 0.004f) { still += 0.02f; stall = Mathf.Max(stall, still); if (still > 1.5f) break; } else still = 0f;
                    last = go.transform.position;
                }
            }
            for (int it = 0; it < 50; it++) { vy = cc.isGrounded ? -2f : vy - 9.81f * 0.02f; cc.Move(Vector3.up * vy * 0.02f); }
            return root.InverseTransformPoint(go.transform.position);
        }
        finally { Object.DestroyImmediate(go); }
    }

    public static string WalkTests()
    {
        var root = Root; var sb = new StringBuilder(); int pass = 0, total = 0;
        void T(string name, Vector2[] wp, System.Func<Vector3, bool> ok)
        {
            float st; var e = Walk(root, wp, out st); total++; bool p = ok(e); if (p) pass++;
            sb.AppendLine((p ? "PASS " : "FAIL ") + name + ": end " + e.ToString("F2") + " max stall " + st.ToString("F2") + "s");
        }
        bool Near(Vector3 e, Vector2 t, float tol) => new Vector2(e.x - t.x, e.z - t.y).magnitude < tol;
        T("plaza -> west stair -> forecourt", new[] { new Vector2(-14f, -0.5f), new Vector2(-12f, -0.5f), new Vector2(-2f, -0.5f) }, e => Near(e, new Vector2(-2f, -0.5f), 0.5f) && Mathf.Abs(e.y - H) < 0.1f);
        T("forecourt -> west stair -> plaza", new[] { new Vector2(-2f, -0.5f), new Vector2(-14f, -0.5f) }, e => Near(e, new Vector2(-14f, -0.5f), 0.5f) && e.y < 61.7f);
        T("west stair north edge (z 2.6) up", new[] { new Vector2(-12.5f, 2.6f), new Vector2(-5.5f, 2.6f) }, e => Near(e, new Vector2(-5.5f, 2.6f), 0.5f) && Mathf.Abs(e.y - H) < 0.1f);
        T("forecourt -> temple stair (top)", new[] { new Vector2(1.5f, -2f), new Vector2(0f, 4f), new Vector2(0f, 9.5f), new Vector2(0f, 21f) }, e => e.z > 20.5f && e.y > 64.9f);
        T("temple stair -> forecourt", new[] { new Vector2(0f, 21f), new Vector2(0f, 6f) }, e => Near(e, new Vector2(0f, 6f), 0.5f) && Mathf.Abs(e.y - H) < 0.1f);
        T("forecourt -> east stair -> road", new[] { new Vector2(3f, -1f), new Vector2(12.5f, -1f) }, e => Near(e, new Vector2(12.5f, -1f), 0.5f) && e.y < 61.2f);
        T("road -> east stair -> forecourt", new[] { new Vector2(12.5f, -1f), new Vector2(3f, -1f) }, e => Near(e, new Vector2(3f, -1f), 0.5f) && Mathf.Abs(e.y - H) < 0.1f);
        T("east stair south edge (z -4.6) up", new[] { new Vector2(12.5f, -4.6f), new Vector2(5f, -4.6f) }, e => Near(e, new Vector2(5f, -4.6f), 0.5f) && Mathf.Abs(e.y - H) < 0.1f);
        T("plaza -> forecourt -> temple (full procession)", new[] { new Vector2(-14f, -0.5f), new Vector2(-6f, -0.5f), new Vector2(-1f, 4f), new Vector2(0f, 21f) }, e => e.z > 20.5f && e.y > 64.9f);
        return "A2 walk tests " + pass + "/" + total + "\n" + sb;
    }

    // ------------------------------------------------------------------ layout options render
    /// <summary>
    /// Temporary blockouts (HideAndDontSave, never saved) of the three layout options over the real valley with the P1
    /// platform hidden, top + 3/4 view each, composed side by side into reports/A2/layout_options.png.
    /// Coordinates are in the ORIGINAL P1 frame (run before Build, or it subtracts the A2 shift).
    /// </summary>
    public static string RenderOptions()
    {
        var root = Root; var log = new StringBuilder();
        bool shifted = root.Find("_Archive_A2") != null;
        // original frame -> world
        Vector3 O(float x, float y, float z) => PlatformP1.ToWorld(new Vector3(x, y, z));
        var hidden = new List<Renderer>();
        foreach (var r in root.GetComponentsInChildren<Renderer>()) if (!r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
        var steps = GameObject.Find("VALLEY_Reclaimed/Buildings/hut_17/House_18_Village_HerbalistHut_Clay/H_StoneSteps");
        if (steps) foreach (var r in steps.GetComponentsInChildren<Renderer>()) if (!r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
        var temp = new List<Object>();
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        Material Mat(Color c) { var m = new Material(unlit) { hideFlags = HideFlags.HideAndDontSave }; m.SetColor("_BaseColor", c); temp.Add(m); return m; }
        var sand = Mat(new Color(0.86f, 0.76f, 0.55f)); var stair = Mat(new Color(0.98f, 0.93f, 0.8f)); var cause = Mat(new Color(0.72f, 0.6f, 0.44f));
        var mark = Mat(new Color(0.75f, 0.18f, 0.12f)); var walk = Mat(new Color(0.15f, 0.55f, 0.25f));
        GameObject Blk(PrimitiveType t, Vector3 c, Vector3 size, float yaw, Material m)
        {
            var g = GameObject.CreatePrimitive(t); g.hideFlags = HideFlags.HideAndDontSave; Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.position = c; g.transform.rotation = PlatformP1.Rot * Quaternion.Euler(0f, yaw, 0f); g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m; temp.Add(g); return g;
        }
        GameObject BoxO(float x0, float z0, float x1, float z1, float top, float bottom, Material m) =>
            Blk(PrimitiveType.Cube, O((x0 + x1) * 0.5f, (top + bottom) * 0.5f, (z0 + z1) * 0.5f), new Vector3(Mathf.Abs(x1 - x0), top - bottom, Mathf.Abs(z1 - z0)), 0f, m);
        void Ped(float x, float z, float y) => Blk(PrimitiveType.Cylinder, O(x, y + 0.6f, z), new Vector3(1.1f, 0.6f, 1.1f), 0f, mark);
        void Route(List<Vector2> pts, float y)
        {
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                var a = pts[i]; var b = pts[i + 1]; var mid = (a + b) * 0.5f; var d = b - a;
                float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                Blk(PrimitiveType.Cube, O(mid.x, y, mid.y), new Vector3(0.5f, 0.12f, d.magnitude), yaw, walk);
            }
        }
        var pc = PlatformP1.ToLocal(PlatformP1.PlazaCentreWorld);
        var shots = new List<Color32[]>(); int TW = 720, TH = 720;
        string[] names = { "1 forecourt", "2 dais in plaza", "3 square + causeways" };
        using (var sh = new A2Shots.Shooter(TW, TH))
        {
            for (int opt = 1; opt <= 3; opt++)
            {
                var before = temp.Count;
                if (opt == 1)
                {
                    BoxO(-9.1f, -7.1f, 5.1f, 9.9f, 62.75f, 59f, sand);
                    BoxO(-12.7f, -5f, -9.1f, 3f, 62.1f, 59f, stair);
                    BoxO(5.1f, -5f, 10.6f, 3f, 61.7f, 58.5f, stair);
                    Ped(2.33f, 2.5f, 62.75f); Ped(-6.33f, 2.5f, 62.75f); Ped(-2f, -5f, 62.75f);
                    Route(new List<Vector2> { new Vector2(pc.x + 6f, pc.y + 6f), new Vector2(-14f, -0.5f), new Vector2(-2f, -0.5f), new Vector2(-2f, 30f) }, 62.9f);
                }
                else if (opt == 2)
                {
                    Blk(PrimitiveType.Cylinder, O(pc.x, 62.1f, pc.y), new Vector3(14f, 0.65f, 14f), 0f, sand);
                    for (int i = 0; i < 3; i++) { float a = i * 2.094f + 0.6f; Ped(pc.x + Mathf.Cos(a) * 6f, pc.y + Mathf.Sin(a) * 6f, 62.75f); }
                    var a0 = new Vector2(pc.x, pc.y); var b0 = new Vector2(-2f, 10f); var mid = (a0 + b0) * 0.5f; var d = b0 - a0;
                    Blk(PrimitiveType.Cube, O(mid.x, 62.2f, mid.y), new Vector3(6f, 0.8f, d.magnitude - 14f), Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, cause);
                    Route(new List<Vector2> { a0, b0, new Vector2(-2f, 30f) }, 62.95f);
                }
                else
                {
                    BoxO(-7.1f, -7.1f, 7.1f, 7.1f, 62.75f, 59f, sand);
                    BoxO(-9f, 7.1f, 5f, 10f, 62.8f, 59f, cause);
                    BoxO(-14f, -5.5f, -7.1f, 0.5f, 62.7f, 59f, cause);
                    BoxO(5.1f, -5f, 10.6f, 3f, 61.7f, 58.5f, stair);
                    Ped(4.33f, 2.5f, 62.75f); Ped(-4.33f, 2.5f, 62.75f); Ped(0f, -5f, 62.75f);
                    Route(new List<Vector2> { new Vector2(pc.x + 6f, pc.y + 6f), new Vector2(-14f, -2.5f), new Vector2(0f, -2.5f), new Vector2(0f, 7f), new Vector2(-2f, 9f), new Vector2(-2f, 30f) }, 62.9f);
                }
                var t1 = sh.Shot(O(-10f, 150f, -1f), O(-10f, 60f, -0.99f), 60f, 30f); shots.Add(t1.GetPixels32());
                var t2 = sh.Shot(O(22f, 92f, -42f), O(-10f, 62f, 0f), 50f); shots.Add(t2.GetPixels32());
                for (int i = temp.Count - 1; i >= before; i--) { if (temp[i] is GameObject) { Object.DestroyImmediate(temp[i]); temp.RemoveAt(i); } }
                log.AppendLine("rendered option " + names[opt - 1]);
            }
        }
        foreach (var o in temp) if (o) Object.DestroyImmediate(o);
        foreach (var r in hidden) if (r) r.forceRenderingOff = false;

        // compose: columns = options, rows = top / 3/4, a white tally (1..3 squares) in each column's corner
        var outTex = new Texture2D(TW * 3, TH * 2, TextureFormat.RGB24, false);
        for (int opt = 0; opt < 3; opt++)
            for (int row = 0; row < 2; row++)
            {
                var px = shots[opt * 2 + row];
                outTex.SetPixels32(opt * TW, (1 - row) * TH, TW, TH, px);
            }
        for (int opt = 0; opt < 3; opt++)
            for (int k = 0; k <= opt; k++)
                for (int y = 0; y < 22; y++) for (int x = 0; x < 22; x++) outTex.SetPixel(opt * TW + 20 + k * 32 + x, TH * 2 - 42 + y, Color.white);
        for (int y = 0; y < TH * 2; y++) for (int k = 1; k < 3; k++) { outTex.SetPixel(k * TW, y, Color.black); outTex.SetPixel(k * TW - 1, y, Color.black); }
        outTex.Apply();
        Directory.CreateDirectory(A2Shots.Out);
        string file = A2Shots.Out + "/layout_options.png";
        File.WriteAllBytes(file, outTex.EncodeToPNG());
        Object.DestroyImmediate(outTex);
        return "A2 options -> " + file + (shifted ? " (WARNING: P1 already shifted)" : "") + "\n" + log;
    }
}
