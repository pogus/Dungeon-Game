#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// P3a temple detail (2026-11-10). Everything new lives under TEMPLE_Expedition/P3_TempleDetail; replaced things are kept
/// disabled under P3_TempleDetail/_Archive_P3a. See Assets/_Game/Art/Hub/Temple/README.md.
///  1. Body R3: Unified_Body uses Temple/Meshes/Unified_Body_R3.asset (merge by distance + limited dissolve of R2).
///  2. I-pillars: base slabs (and caps where missing) for the upper-floor pilasters, one mesh Temple_IPillar_Additions.
///  3. RuneSquares: one rotatable rune square per bottom-floor recess panel (28), each with its own seeded rune grid and
///     4 edge connectors; static conduits between neighbours line up only in the solved orientation.
/// Menu: Tools/Reliquary/Temple/...
/// </summary>
public static class TempleDetailP3a
{
    const string TempleName = "TEMPLE_Expedition";
    const string RootName = "P3_TempleDetail";
    const string MeshDir = "Assets/_Game/Art/Hub/Temple/Meshes";
    const string R2Path = "Assets/_Game/Art/Hub/ExpeditionB/Unified_Body_R2.asset";
    const string R3Path = MeshDir + "/Unified_Body_R3.asset";
    const string StoneCarved = "Assets/_Game/Art/Hub/Materials/Hub_StoneCarved.mat";
    const string AtlasMat = "Assets/_Game/Art/Hub/Runes/RuneAtlasGlow.mat";
    const string SolidMat = "Assets/_Game/Art/Hub/Runes/RuneSolidGlow.mat";
    const string LibPath = "Assets/_Game/Art/Hub/Runes/RuneLibrary.asset";

    // rune square layout (metres)
    public const float Tile = 1.8f, TileDepth = 0.09f, FrameInset = 0.2f, Line = 0.06f, SlotStep = 0.42f;
    public const float GlyphH = 0.30f, GlyphRowGap = 0.06f;

    public static Transform Temple => GameObject.Find(TempleName).transform;

    public static Transform Root
    {
        get
        {
            var t = Temple.Find(RootName);
            if (t == null)
            {
                t = new GameObject(RootName).transform;
                t.SetParent(Temple, false);
            }
            return t;
        }
    }

    static Transform Child(Transform parent, string name, bool active = true)
    {
        var t = parent.Find(name);
        if (t == null) { t = new GameObject(name).transform; t.SetParent(parent, false); }
        t.gameObject.SetActive(active);
        return t;
    }

    static T SaveMesh<T>(T mesh, string path) where T : UnityEngine.Object
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (existing != null && mesh is UnityEngine.Mesh m)
        {
            existing.Clear();
            EditorUtility.CopySerialized(m, existing);
            existing.name = Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(existing);
            return existing as T;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // ------------------------------------------------------------------ 1. body R3

    /// <summary>Unified_Body renders R3; R2 stays as a disabled archive copy. collider=true also swaps the MeshCollider.</summary>
    public static string ApplyR3(bool collider)
    {
        var body = Temple.Find("Unified_Body");
        var r2 = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(R2Path);
        var r3 = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(R3Path);
        var arch = Child(Root, "_Archive_P3a", false);
        if (arch.Find("Unified_Body_R2_archive") == null)
        {
            var copy = Object.Instantiate(body.gameObject, arch);
            copy.name = "Unified_Body_R2_archive";
            copy.transform.localPosition = Vector3.zero; copy.transform.localRotation = Quaternion.identity; copy.transform.localScale = Vector3.one;
            copy.GetComponent<MeshFilter>().sharedMesh = r2;
            var mc0 = copy.GetComponent<MeshCollider>(); if (mc0) { mc0.sharedMesh = r2; mc0.enabled = false; }
            var mr0 = copy.GetComponent<MeshRenderer>(); if (mr0) mr0.enabled = false;
        }
        Undo.RecordObject(body.GetComponent<MeshFilter>(), "R3");
        body.GetComponent<MeshFilter>().sharedMesh = r3;
        var mc = body.GetComponent<MeshCollider>();
        if (collider && mc) { Undo.RecordObject(mc, "R3"); mc.sharedMesh = r3; }
        EditorSceneManager.MarkSceneDirty(body.gameObject.scene);
        return "body mesh=" + r3.name + " v" + r3.vertexCount + " t" + r3.triangles.Length / 3 + " collider=" + (mc ? mc.sharedMesh.name : "none");
    }

    // ------------------------------------------------------------------ helpers: connected boxes in a mesh

    public struct Box { public Bounds b; public int verts; }

    public static List<Box> Components(UnityEngine.Mesh m)
    {
        var v = m.vertices; var t = m.triangles;
        var key = new Dictionary<long, int>(); var pid = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            long k = ((long)Mathf.RoundToInt(v[i].x * 100) + 100000) * 10000000000L + ((long)Mathf.RoundToInt(v[i].y * 100) + 100000) * 100000L + (Mathf.RoundToInt(v[i].z * 100) + 50000);
            int id; if (!key.TryGetValue(k, out id)) { id = key.Count; key[k] = id; }
            pid[i] = id;
        }
        var par = new int[key.Count]; for (int i = 0; i < par.Length; i++) par[i] = i;
        System.Func<int, int> find = null;
        find = x => { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; };
        for (int i = 0; i < t.Length; i += 3)
        {
            int a = find(pid[t[i]]), b = find(pid[t[i + 1]]), c = find(pid[t[i + 2]]);
            par[b] = a; par[find(c)] = find(a);
        }
        var map = new Dictionary<int, int>(); var list = new List<Box>();
        for (int i = 0; i < v.Length; i++)
        {
            int r = find(pid[i]); int idx;
            if (!map.TryGetValue(r, out idx)) { idx = list.Count; map[r] = idx; list.Add(new Box { b = new Bounds(v[i], Vector3.zero) }); }
            var bx = list[idx]; bx.b.Encapsulate(v[i]); bx.verts++; list[idx] = bx;
        }
        return list;
    }

    // box with 5 faces (the face against -n, i.e. the wall, is skipped). n = outward axis.
    static void AddBox(List<Vector3> v, List<Vector3> nn, List<Vector2> uv, List<int> t, Vector3 min, Vector3 max, Vector3 skipNormal)
    {
        Vector3[] c = { new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(min.x, max.y, min.z),
                        new Vector3(min.x, min.y, max.z), new Vector3(max.x, min.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(min.x, max.y, max.z) };
        int[][] faces = { new[] { 0, 3, 2, 1 }, new[] { 5, 6, 7, 4 }, new[] { 4, 7, 3, 0 }, new[] { 1, 2, 6, 5 }, new[] { 3, 7, 6, 2 }, new[] { 4, 0, 1, 5 } };
        Vector3[] fn = { Vector3.back, Vector3.forward, Vector3.left, Vector3.right, Vector3.up, Vector3.down };
        for (int f = 0; f < 6; f++)
        {
            if (Vector3.Dot(fn[f], skipNormal) > 0.9f) continue;
            int b = v.Count;
            foreach (var i in faces[f])
            {
                v.Add(c[i]); nn.Add(fn[f]);
                var p = c[i]; var a = new Vector3(Mathf.Abs(fn[f].x), Mathf.Abs(fn[f].y), Mathf.Abs(fn[f].z));
                uv.Add(a.y > 0.5f ? new Vector2(p.x, p.z) : (a.x > 0.5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)));
            }
            t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
        }
    }

    static UnityEngine.Mesh MakeMesh(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
    {
        var m = new UnityEngine.Mesh { name = name };
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v); m.SetNormals(n); if (uv != null) m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateBounds(); if (uv != null) m.RecalculateTangents();
        return m;
    }

    // ------------------------------------------------------------------ 2. I-pillars

    /// <summary>Adds a base slab under every upper-floor pilaster (and a cap where it has none), so T reads as I.</summary>
    public static string BuildIPillars()
    {
        var frieze = Temple.Find("Carved_Upper_Frieze");
        var mesh = frieze.GetComponent<MeshFilter>().sharedMesh;
        var comps = Components(mesh);
        var shafts = new List<Bounds>(); var caps = new List<Bounds>();
        foreach (var c in comps) { if (c.b.size.y > 2f) shafts.Add(c.b); else if (c.b.size.y < 0.6f) caps.Add(c.b); }
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        int bases = 0, newCaps = 0; float minGap = 99f, maxGap = 0f;
        foreach (var s in shafts)
        {
            // outward axis = the thin axis, sign away from the temple's centre line
            bool thinX = s.size.x < s.size.z;
            Vector3 outN = thinX ? new Vector3(Mathf.Sign(s.center.x), 0, 0) : new Vector3(0, 0, s.center.z < 31f ? -1f : 1f);
            Bounds cap = default; bool hasCap = false;
            foreach (var c in caps)
                if (Mathf.Abs(c.center.x - s.center.x) < 0.3f && Mathf.Abs(c.center.z - s.center.z) < 0.3f && c.min.y > s.center.y) { cap = c; hasCap = true; }
            if (!hasCap)
            {
                // derive a cap like the front/side ones: 0.7-1.0 m wider than the shaft, 0.05 m prouder, top-aligned, 0.4 tall
                Vector3 size = s.size; float widen = 0.8f;
                if (thinX) size.z += widen; else size.x += widen;
                if (thinX) size.x += 0.04f; else size.z += 0.05f;
                size.y = 0.4f;
                Vector3 ctr = new Vector3(s.center.x, s.max.y - 0.2f, s.center.z) + outN * 0.02f;
                cap = new Bounds(ctr, size);
                AddBox(v, n, uv, t, cap.min, cap.max, -outN); newCaps++;
            }
            // base = the cap mirrored to the shaft's foot, extended down to the terrace if the shaft floats above it
            float baseTop = s.min.y + cap.size.y;
            float floor = s.min.y;
            var probe = Temple.TransformPoint(new Vector3(s.center.x, s.min.y + 0.05f, s.center.z) + outN * (Mathf.Max(cap.extents.x, cap.extents.z) * 0f + 0.6f));
            RaycastHit h;
            if (Physics.Raycast(probe, Vector3.down, out h, 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                float gy = Temple.InverseTransformPoint(h.point).y; float gap = s.min.y - gy;
                minGap = Mathf.Min(minGap, gap); maxGap = Mathf.Max(maxGap, gap);
                if (gap > 0.02f && gap < 1.0f) floor = gy; // sit the plinth on the terrace
            }
            var bmin = new Vector3(cap.min.x, floor, cap.min.z); var bmax = new Vector3(cap.max.x, Mathf.Max(baseTop, floor + 0.4f), cap.max.z);
            AddBox(v, n, uv, t, bmin, bmax, -outN); bases++;
        }
        var m = SaveMesh(MakeMesh("Temple_IPillar_Additions", v, n, uv, t), MeshDir + "/Temple_IPillar_Additions.asset");
        var go = Child(Root, "IPillar_Additions");
        var mf = go.GetComponent<MeshFilter>();
        if (mf == null) mf = go.gameObject.AddComponent<MeshFilter>();
        mf.sharedMesh = m;
        var mr = go.GetComponent<MeshRenderer>(); if (mr == null) mr = go.gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(StoneCarved);
        EditorSceneManager.MarkSceneDirty(go.gameObject.scene);
        return "shafts=" + shafts.Count + " bases=" + bases + " newCaps=" + newCaps + " v=" + m.vertexCount + " t=" + m.triangles.Length / 3 +
               " gap to terrace min/max=" + minGap.ToString("F2") + "/" + maxGap.ToString("F2");
    }

    // ------------------------------------------------------------------ 3. rune squares

    class Panel
    {
        public Bounds b; public Vector3 outN, right; public string face; public float along; public float halfW, halfH, thick;
        public Vector3 Face => b.center + outN * thick * 0.5f;
    }

    static List<List<Panel>> FindPanelChains()
    {
        var panels = Temple.Find("Carved_Recess_Panels").GetComponent<MeshFilter>().sharedMesh;
        var list = new List<Panel>();
        foreach (var c in Components(panels))
        {
            var b = c.b; var p = new Panel { b = b };
            bool thinX = b.size.x < b.size.z;
            if (thinX) { p.outN = new Vector3(Mathf.Sign(b.center.x), 0, 0); p.face = b.center.x < 0 ? "West" : "East"; p.thick = b.size.x; p.halfW = b.extents.z; }
            else { p.outN = new Vector3(0, 0, b.center.z < 31f ? -1f : 1f); p.face = b.center.z < 31f ? "Front" : "Back"; p.thick = b.size.z; p.halfW = b.extents.x; }
            p.halfH = b.extents.y;
            p.right = Vector3.Cross(Vector3.up, -p.outN); // the viewer's right when facing the wall
            p.along = Vector3.Dot(b.center, p.right);
            list.Add(p);
        }
        var chains = new List<List<Panel>>();
        foreach (var face in new[] { "Front", "East", "Back", "West" })
        {
            var f = list.FindAll(p => p.face == face);
            f.Sort((a, b) => a.along.CompareTo(b.along));
            List<Panel> cur = null;
            for (int i = 0; i < f.Count; i++)
            {
                if (cur == null || f[i].along - f[i - 1].along > 8f) { cur = new List<Panel>(); chains.Add(cur); }
                cur.Add(f[i]);
            }
        }
        return chains;
    }

    // slot positions in the square's own frame (clockwise convention, see RuneSquare.WorldEdgeCode)
    static Vector2 SlotPoint(int side, int slot, float half)
    {
        float o = slot * SlotStep;
        switch (side)
        {
            case 0: return new Vector2(o, half);
            case 1: return new Vector2(half, -o);
            case 2: return new Vector2(-o, -half);
            default: return new Vector2(-half, o);
        }
    }

    static void AddQuad2D(List<Vector3> v, List<int> t, Vector2 min, Vector2 max, float z)
    {
        int b = v.Count;
        v.Add(new Vector3(min.x, min.y, z)); v.Add(new Vector3(min.x, max.y, z)); v.Add(new Vector3(max.x, max.y, z)); v.Add(new Vector3(max.x, min.y, z));
        t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3); // faces -Z
    }

    static UnityEngine.Mesh CircuitMesh(int[] codes, string name)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        float half = Tile * 0.5f, f = half - FrameInset, w = Line * 0.5f, z = -TileDepth * 0.5f - 0.006f;
        // inner frame (4 bars, corners overlap)
        AddQuad2D(v, t, new Vector2(-f - w, f - w), new Vector2(f + w, f + w), z);
        AddQuad2D(v, t, new Vector2(-f - w, -f - w), new Vector2(f + w, -f + w), z);
        AddQuad2D(v, t, new Vector2(-f - w, -f + w), new Vector2(-f + w, f - w), z);
        AddQuad2D(v, t, new Vector2(f - w, -f + w), new Vector2(f + w, f - w), z);
        // 4 connector stubs from the frame to the tile edge, each with a small square node on the frame
        for (int side = 0; side < 4; side++)
        {
            var p = SlotPoint(side, codes[side], half);
            var q = SlotPoint(side, codes[side], f);
            var mn = Vector2.Min(p, q) - new Vector2(w, w); var mx = Vector2.Max(p, q) + new Vector2(w, w);
            AddQuad2D(v, t, mn, mx, z);
            AddQuad2D(v, t, q - new Vector2(w * 2.2f, w * 2.2f), q + new Vector2(w * 2.2f, w * 2.2f), z - 0.001f);
        }
        var m = new UnityEngine.Mesh { name = name }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static UnityEngine.Mesh TileMesh()
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        float h = Tile * 0.5f, d = TileDepth * 0.5f;
        AddBox(v, n, uv, t, new Vector3(-h, -h, -d), new Vector3(h, h, d), Vector3.forward);
        return MakeMesh("RuneSquare_Tile", v, n, uv, t);
    }

    static UnityEngine.Mesh GlyphMesh(RuneLibrary lib, int[] ids, string name)
    {
        // 3 rows built as bands so the column gap can be wider than the row gap (square formation)
        var combine = new CombineInstance[3];
        float cellH = GlyphH * (6f + lib.strokeWidthUnits * 2f) / 6f, cellW = GlyphH * (4f + lib.strokeWidthUnits * 2f) / 6f;
        float inner = (Tile * 0.5f - FrameInset - Line) * 2f - 0.12f;            // usable width inside the frame
        float gapX = Mathf.Max(0.04f, (inner - 3f * cellW) / 2f);
        float pitch = cellH + GlyphRowGap;
        for (int r = 0; r < 3; r++)
        {
            var row = new[] { ids[r * 3], ids[r * 3 + 1], ids[r * 3 + 2] };
            combine[r].mesh = RuneMeshBuilder.BuildBand(lib, row, GlyphH, gapX, false);
            combine[r].transform = Matrix4x4.Translate(new Vector3(0f, (1 - r) * pitch, -TileDepth * 0.5f - 0.004f));
        }
        var m = new UnityEngine.Mesh { name = name };
        m.CombineMeshes(combine, true, true);
        foreach (var c in combine) Object.DestroyImmediate(c.mesh);
        return m;
    }

    static void AddWallBox(List<Vector3> v, List<int> t, Panel p, Vector2 a, Vector2 b, float zBack, float zFront)
    {
        // a/b in panel 2D coords (right, up) relative to panel centre; z = outward distance from the panel face
        Vector3 Ctr = p.b.center + p.outN * (p.thick * 0.5f);
        var min2 = Vector2.Min(a, b) - new Vector2(Line * 0.5f, Line * 0.5f); var max2 = Vector2.Max(a, b) + new Vector2(Line * 0.5f, Line * 0.5f);
        System.Func<float, float, float, Vector3> P = (x, y, z) => Ctr + p.right * x + Vector3.up * y + p.outN * z;
        // front face (towards the viewer), top, bottom, left, right faces
        Vector3[] q =
        {
            P(min2.x, min2.y, zFront), P(min2.x, max2.y, zFront), P(max2.x, max2.y, zFront), P(max2.x, min2.y, zFront),
            P(min2.x, min2.y, zBack), P(min2.x, max2.y, zBack), P(max2.x, max2.y, zBack), P(max2.x, min2.y, zBack)
        };
        int[][] faces = { new[] { 0, 1, 2, 3 }, new[] { 1, 5, 6, 2 }, new[] { 4, 0, 3, 7 }, new[] { 4, 5, 1, 0 }, new[] { 3, 2, 6, 7 } };
        foreach (var f in faces)
        {
            int bi = v.Count; foreach (var i in f) v.Add(q[i]);
            // winding: make the face point away from the box centre
            var c = (q[0] + q[6]) * 0.5f; var fc = (q[f[0]] + q[f[2]]) * 0.5f;
            var nrm = Vector3.Cross(q[f[1]] - q[f[0]], q[f[2]] - q[f[0]]);
            bool flip = Vector3.Dot(nrm, fc - c) > 0f; // Unity front faces are clockwise -> cross points inward
            if (!flip) { t.Add(bi); t.Add(bi + 1); t.Add(bi + 2); t.Add(bi); t.Add(bi + 2); t.Add(bi + 3); }
            else { t.Add(bi); t.Add(bi + 2); t.Add(bi + 1); t.Add(bi); t.Add(bi + 3); t.Add(bi + 2); }
        }
    }

    /// <summary>Builds (or rebuilds) all rune squares. Old inlays (Ancient_Glyph_Inlays) are disabled and parented to the archive.</summary>
    public static string BuildRuneSquares(int seedBase = 1109)
    {
        var lib = AssetDatabase.LoadAssetAtPath<RuneLibrary>(LibPath);
        var tileMat = AssetDatabase.LoadAssetAtPath<Material>(StoneCarved);
        var atlasMat = AssetDatabase.LoadAssetAtPath<Material>(AtlasMat);
        var solidMat = AssetDatabase.LoadAssetAtPath<Material>(SolidMat);
        var root = Root;
        var old = root.Find("RuneSquares"); if (old != null) Object.DestroyImmediate(old.gameObject); // only our own generated objects
        var setT = Child(root, "RuneSquares");
        var meshDir = MeshDir + "/RuneSquares";
        Directory.CreateDirectory(meshDir);
        var tileMesh = SaveMesh(TileMesh(), meshDir + "/RuneSquare_Tile.asset");

        var chains = FindPanelChains();
        var registry = new RuneSequence.Registry();
        var squares = new List<RuneSquare>(); var conduitRenderers = new List<Renderer>();
        var rng = new System.Random(seedBase);
        var log = new System.Text.StringBuilder();
        int idx = 0; var usedGrids = new List<int[]>();
        foreach (var chain in chains)
        {
            string face = chain[0].face;
            var faceT = Child(setT, "Floor1_" + face);
            int chainNo = 0; foreach (Transform c in faceT) if (c.name.StartsWith("Chain")) chainNo++;
            var chainT = Child(faceT, "Chain" + chainNo);
            int n = chain.Count;
            // solved layout: shared levels between neighbours, free top/bottom/outer ends
            var codes = new int[n][];
            for (int i = 0; i < n; i++) codes[i] = new int[4];
            for (int i = 0; i < n; i++) { codes[i][0] = rng.Next(3) - 1; codes[i][2] = rng.Next(3) - 1; }
            codes[0][3] = rng.Next(3) - 1; codes[n - 1][1] = rng.Next(3) - 1;
            for (int i = 0; i + 1 < n; i++) { int lvl = rng.Next(3) - 1; codes[i][1] = -lvl; codes[i + 1][3] = lvl; }
            var vC = new List<Vector3>(); var tC = new List<int>();
            int[] prevGrid = null;
            for (int i = 0; i < n; i++)
            {
                var p = chain[i];
                // make sure a quarter turn visibly breaks at least 2 connections (re-roll free slots if not)
                int scramble = rng.Next(2) == 0 ? 1 : 3;
                for (int tries = 0; tries < 20 && Mismatches(codes[i], scramble) < 3; tries++)
                {
                    codes[i][0] = rng.Next(3) - 1; codes[i][2] = rng.Next(3) - 1;
                    if (i == 0) codes[i][3] = rng.Next(3) - 1;
                    if (i == n - 1) codes[i][1] = rng.Next(3) - 1;
                    if (tries > 10) scramble = 4 - scramble;
                }
                // rune grid: own seed, no glyph shared with the previous square of the chain or any earlier identical grid
                int[] grid = null;
                for (int k = 0; k < 50; k++)
                {
                    grid = RuneSequence.Grid(3, 3, lib.Count, RuneSequence.SeedFrom("Temple/Floor1/" + face + "/" + chainNo + "/" + i + "/" + k, seedBase), registry);
                    if (!Shares(grid, prevGrid)) break;
                }
                prevGrid = grid; usedGrids.Add(grid);

                string nm = "RuneSquare_" + face + "_" + chainNo + "_" + i;
                var sq = new GameObject(nm).transform; sq.SetParent(chainT, false);
                sq.localPosition = p.Face + p.outN * (TileDepth * 0.5f + 0.002f);
                sq.localRotation = Quaternion.LookRotation(-p.outN, Vector3.up);
                var table = new GameObject("Turntable").transform; table.SetParent(sq, false);
                var tile = new GameObject("Tile"); tile.transform.SetParent(table, false);
                tile.AddComponent<MeshFilter>().sharedMesh = tileMesh; tile.AddComponent<MeshRenderer>().sharedMaterial = tileMat;
                var runes = new GameObject("Runes"); runes.transform.SetParent(table, false);
                var gm = SaveMesh(GlyphMesh(lib, grid, nm + "_Runes"), meshDir + "/" + nm + "_Runes.asset");
                runes.AddComponent<MeshFilter>().sharedMesh = gm; var rr = runes.AddComponent<MeshRenderer>(); rr.sharedMaterial = atlasMat;
                var circ = new GameObject("Circuit"); circ.transform.SetParent(table, false);
                var cm = SaveMesh(CircuitMesh(codes[i], nm + "_Circuit"), meshDir + "/" + nm + "_Circuit.asset");
                circ.AddComponent<MeshFilter>().sharedMesh = cm; var cr = circ.AddComponent<MeshRenderer>(); cr.sharedMaterial = solidMat;
                foreach (var r in new Renderer[] { rr, cr }) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
                var rs = sq.gameObject.AddComponent<RuneSquare>();
                rs.Setup(table, new Renderer[] { rr, cr }, (int[])codes[i].Clone(), grid, 0, scramble);
                squares.Add(rs);
                log.Append(nm).Append(" codes ").Append(string.Join(",", codes[i])).Append(" scramble ").Append(scramble).Append(" glyphs ").Append(string.Join(",", grid)).Append('\n');

                // static conduits for this panel: top + bottom stubs to the panel edge; outer ends; bridge to the next panel
                float half = Tile * 0.5f, zF = TileDepth + 0.008f, zPlate = 0f, zWall = -p.thick;
                var top = SlotPoint(0, codes[i][0], half); AddWallBox(vC, tC, p, top, new Vector2(top.x, p.halfH - 0.08f), zPlate, zF);
                var bot = SlotPoint(2, codes[i][2], half); AddWallBox(vC, tC, p, bot, new Vector2(bot.x, -p.halfH + 0.08f), zPlate, zF);
                if (i == 0) { var l = SlotPoint(3, codes[i][3], half); AddWallBox(vC, tC, p, l, new Vector2(-p.halfW + 0.08f, l.y), zPlate, zF); }
                if (i == n - 1) { var r = SlotPoint(1, codes[i][1], half); AddWallBox(vC, tC, p, r, new Vector2(p.halfW - 0.08f, r.y), zPlate, zF); }
                if (i + 1 < n)
                {
                    var q = chain[i + 1];
                    var a = SlotPoint(1, codes[i][1], half);
                    float dist = Vector3.Dot(q.b.center - p.b.center, p.right);
                    AddWallBox(vC, tC, p, a, new Vector2(dist - half, a.y), zWall, zF);
                }
            }
            var cmesh = new UnityEngine.Mesh { name = "Conduits_" + face + "_" + chainNo };
            cmesh.SetVertices(vC); cmesh.SetTriangles(tC, 0); cmesh.RecalculateNormals(); cmesh.RecalculateBounds();
            cmesh = SaveMesh(cmesh, meshDir + "/Conduits_" + face + "_" + chainNo + ".asset");
            var cgo = new GameObject("Conduits"); cgo.transform.SetParent(chainT, false);
            cgo.AddComponent<MeshFilter>().sharedMesh = cmesh;
            var crr = cgo.AddComponent<MeshRenderer>(); crr.sharedMaterial = solidMat; crr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            conduitRenderers.Add(crr);
            idx++;
        }
        var set = setT.GetComponent<RuneSquareSet>(); if (set == null) set = setT.gameObject.AddComponent<RuneSquareSet>();
        set.Setup(squares.ToArray(), conduitRenderers.ToArray(), new Vector3(0f, 69.5f, 0f));
        set.SetT(0f);

        // archive the old identical L-glyph inlays (replaced by the squares)
        var inl = Temple.Find("Ancient_Glyph_Inlays");
        if (inl != null)
        {
            var arch = Child(root, "_Archive_P3a", false);
            Undo.SetTransformParent(inl, arch, "archive inlays");
            inl.gameObject.SetActive(false);
        }
        File.WriteAllText("Docs/Hub/Overnight/reports/P3a_runesquares.txt", log.ToString());
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        return "squares=" + squares.Count + " chains=" + chains.Count;
    }

    static int Mismatches(int[] codes, int scramble)
    {
        int m = 0;
        for (int s = 0; s < 4; s++) if (codes[RuneSquare.Mod4(s + scramble)] != codes[s]) m++;
        return m;
    }

    static bool Shares(int[] a, int[] b)
    {
        if (a == null || b == null) return false;
        foreach (var x in a) foreach (var y in b) if (x == y) return true;
        return false;
    }

    // ------------------------------------------------------------------ checks

    /// <summary>Counts solved connections: for each chain neighbour pair, A.right == -B.left at the current rotations.</summary>
    public static string CheckAlignment()
    {
        var set = Root.Find("RuneSquares");
        int pairs = 0, ok = 0;
        foreach (Transform face in set)
            foreach (Transform chain in face)
            {
                var sq = chain.GetComponentsInChildren<RuneSquare>();
                for (int i = 0; i + 1 < sq.Length; i++) { pairs++; if (sq[i].WorldEdgeCode(1) == -sq[i + 1].WorldEdgeCode(3)) ok++; }
            }
        return "aligned " + ok + "/" + pairs;
    }

    /// <summary>Walks a CharacterController capsule along fixed temple paths; returns end points (temple-local) for comparison.</summary>
    public static string WalkTest()
    {
        var paths = new[]
        {
            new[] { new Vector3(0f, 0f, -30f), new Vector3(0f, 0f, 3f) },          // plaza -> front stair -> door landing
            new[] { new Vector3(-34f, 0f, -16f), new Vector3(-34f, 0f, 60f) },     // west foot of the temple
            new[] { new Vector3(34f, 0f, -16f), new Vector3(34f, 0f, 60f) },       // east foot
            new[] { new Vector3(-8f, 0f, -2f), new Vector3(-8f, 0f, 60f) },        // into the front wall (must be blocked)
            new[] { new Vector3(6f, 0f, -20f), new Vector3(-6f, 0f, 2f) },         // diagonal up the stair
        };
        var sb = new System.Text.StringBuilder();
        var go = new GameObject("P3aWalker") { hideFlags = HideFlags.HideAndDontSave };
        var cc = go.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.45f; cc.slopeLimit = 55f; cc.skinWidth = 0.05f;
        try
        {
            foreach (var path in paths)
            {
                var a = P3aShots.TL(path[0].x, 0, path[0].z, true) - Vector3.up * 1.6f;
                var b = P3aShots.TL(path[1].x, 0, path[1].z);
                go.transform.position = a; Physics.SyncTransforms();
                float vy = 0f; float maxY = a.y;
                for (int k = 0; k < 1200; k++)
                {
                    var d = b - go.transform.position; d.y = 0f;
                    if (d.magnitude < 0.2f) break;
                    vy = cc.isGrounded ? -1f : vy - 9.81f * 0.02f;
                    cc.Move(d.normalized * 4f * 0.02f + Vector3.up * vy * 0.02f);
                    maxY = Mathf.Max(maxY, go.transform.position.y);
                }
                var e = Temple.InverseTransformPoint(go.transform.position);
                sb.Append(e.x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                  .Append(e.y.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                  .Append(e.z.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)).Append(" | ");
            }
        }
        finally { Object.DestroyImmediate(go); }
        return sb.ToString();
    }

    [MenuItem("Tools/Reliquary/Temple/P3a Apply Body R3")] static void MApplyR3() => Debug.Log("[P3a] " + ApplyR3(true));
    [MenuItem("Tools/Reliquary/Temple/P3a Build I-Pillars")] static void MPillars() => Debug.Log("[P3a] " + BuildIPillars());
    [MenuItem("Tools/Reliquary/Temple/P3a Build Rune Squares")] static void MSquares() => Debug.Log("[P3a] " + BuildRuneSquares());
    [MenuItem("Tools/Reliquary/Temple/P3a Check Square Alignment")] static void MCheck() => Debug.Log("[P3a] " + CheckAlignment());
}
#endif
