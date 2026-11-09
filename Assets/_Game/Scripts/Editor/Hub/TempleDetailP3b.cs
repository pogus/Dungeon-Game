#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// P3b temple detail (2026-11-10): carved relief panels + frieze, extruded silhouettes, braziers + moss, vines.
/// Everything lives under TEMPLE_Expedition/P3_TempleDetail/{P3b_Reliefs, P3b_Braziers, P3b_Vines}.
/// Deterministic (seeded); every Build* call rebuilds only its own group and overwrites its meshes in Temple/Meshes.
/// Coordinates are temple-local (TEMPLE_Expedition): front = -z (door, portal), back = +z, west = -x, east = +x.
/// Measured layout (P3b): plinth x+-34 z-4..65 top 65.15; tier1 x+-30 z0..62 cornice 73.4-74; tier2 x+-25 z4..56
/// cornice 81.4-82; tier3 x+-20 z10..50 cornice 88.4-89; tier4 x+-14 z22..44 cornice 93.4-94. Door alcove x+-8.
/// </summary>
public static class TempleDetailP3b
{
    const string Dir = "Assets/_Game/Art/Hub/Temple";
    const string MeshDir = Dir + "/Meshes";
    const string ReliefDir = Dir + "/Reliefs";
    const string BrazierDir = Dir + "/Braziers";
    const string StoneCarvedPath = "Assets/_Game/Art/Hub/Materials/Hub_StoneCarved.mat";
    const string StemMatPath = "Assets/_Game/Art/Hub/Valley/Materials/VB_BushA.mat";
    const string LeafAMatPath = "Assets/_Game/Art/Hub/Valley/Materials/VB_BushB.mat";
    const string LeafBMatPath = "Assets/_Game/Art/Hub/Valley/Materials/VB_FernA.mat";
    public const int Seed = 11092;
    public const int VineVertBudget = 5900;

    static Transform Temple => TempleDetailP3a.Temple;
    static Transform Root => TempleDetailP3a.Root;

    // ------------------------------------------------------------------ faces

    public struct Face
    {
        public string name; public Vector3 n, right;
        public Vector3 Axis => new Vector3(Mathf.Abs(n.x), 0, Mathf.Abs(n.z));
        /// <summary>Point on this face: u along `right` (as seen from outside), y up, wallCoord = the face's x or z.</summary>
        public Vector3 P(float u, float y, float wallCoord, float outward = 0f) => right * u + Vector3.up * y + Axis * wallCoord + n * outward;
    }
    public static readonly Face Front = new Face { name = "Front", n = new Vector3(0, 0, -1), right = new Vector3(1, 0, 0) };
    public static readonly Face Back = new Face { name = "Back", n = new Vector3(0, 0, 1), right = new Vector3(-1, 0, 0) };
    public static readonly Face West = new Face { name = "West", n = new Vector3(-1, 0, 0), right = new Vector3(0, 0, -1) };
    public static readonly Face East = new Face { name = "East", n = new Vector3(1, 0, 0), right = new Vector3(0, 0, 1) };
    static readonly Face[] Faces = { Front, Back, West, East };

    struct Tier { public string name; public float X, Z0, Z1, top, lip, bottom, overhang; }
    static readonly Tier[] Tiers =
    {
        new Tier { name = "Plinth", X = 34, Z0 = -4, Z1 = 65, top = 65.15f, lip = 65.15f, bottom = 56f, overhang = 0f },
        new Tier { name = "T1", X = 30, Z0 = 0, Z1 = 62, top = 74f, lip = 73.4f, bottom = 65.15f, overhang = 0.18f },
        new Tier { name = "T2", X = 25, Z0 = 4, Z1 = 56, top = 82f, lip = 81.4f, bottom = 74f, overhang = 0.18f },
        new Tier { name = "T3", X = 20, Z0 = 10, Z1 = 50, top = 89f, lip = 88.4f, bottom = 82f, overhang = 0.18f },
        new Tier { name = "T4", X = 14, Z0 = 22, Z1 = 44, top = 94f, lip = 93.4f, bottom = 89f, overhang = 0.18f },
    };
    static float WallCoord(Tier t, Face f) => f.name == "Front" ? t.Z0 : f.name == "Back" ? t.Z1 : f.name == "West" ? -t.X : t.X;
    /// <summary>u range of a tier's face (u = coordinate along face.right).</summary>
    static Vector2 URange(Tier t, Face f) => (f.name == "Front" || f.name == "Back") ? new Vector2(-t.X, t.X)
        : f.name == "West" ? new Vector2(-t.Z1, -t.Z0) : new Vector2(t.Z0, t.Z1);

    // ------------------------------------------------------------------ mesh buffer

    class Buf
    {
        public List<Vector3> v = new List<Vector3>(); public List<Vector3> n = new List<Vector3>();
        public List<Vector2> uv = new List<Vector2>(); public List<Color> col = new List<Color>();
        public List<List<int>> sub = new List<List<int>>();
        public Buf(int subs) { for (int i = 0; i < subs; i++) sub.Add(new List<int>()); }
        public int Add(Vector3 p, Vector3 nn, Vector2 t) { v.Add(p); n.Add(nn); uv.Add(t); col.Add(Color.white); return v.Count - 1; }
        /// <summary>Triangle whose front face points along `want` (Unity front = Cross(b-a, c-a)).</summary>
        public void Tri(int s, int a, int b, int c, Vector3 want)
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), want) < 0) { var x = b; b = c; c = x; }
            sub[s].Add(a); sub[s].Add(b); sub[s].Add(c);
        }
        /// <summary>Flat quad a-b-c-d (in order around the edge), own verts, facing `nn`.</summary>
        public void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn, Vector2 ta, Vector2 tb, Vector2 tc, Vector2 td)
        {
            int i0 = Add(a, nn, ta), i1 = Add(b, nn, tb), i2 = Add(c, nn, tc), i3 = Add(d, nn, td);
            Tri(s, i0, i1, i2, nn); Tri(s, i0, i2, i3, nn);
        }
        public void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn) => Quad(s, a, b, c, d, nn, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        public UnityEngine.Mesh ToMesh(string name, bool tangents)
        {
            var m = new UnityEngine.Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(col);
            m.subMeshCount = sub.Count;
            for (int i = 0; i < sub.Count; i++) m.SetTriangles(sub[i], i);
            m.RecalculateBounds();
            if (tangents) m.RecalculateTangents();
            return m;
        }
    }

    static UnityEngine.Mesh SaveMesh(UnityEngine.Mesh mesh, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        mesh.name = Path.GetFileNameWithoutExtension(path);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static Transform Group(string name)
    {
        var t = Root.Find(name);
        if (t == null) { t = new GameObject(name).transform; t.SetParent(Root, false); }
        for (int i = t.childCount - 1; i >= 0; i--) Object.DestroyImmediate(t.GetChild(i).gameObject);
        t.gameObject.SetActive(true);
        return t;
    }

    static GameObject MeshObject(Transform parent, string name, UnityEngine.Mesh mesh, params Material[] mats)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = mats;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    // ------------------------------------------------------------------ wall probing

    static Collider Body => Temple.Find("Unified_Body").GetComponent<Collider>();

    /// <summary>Exact wall coordinate at (u,y) on a face near `approx`; NaN when the ray misses the body.</summary>
    static float ProbeWall(Face f, float u, float y, float approx)
    {
        var o = Temple.TransformPoint(f.P(u, y, approx, 4f));
        var d = Temple.TransformDirection(-f.n);
        RaycastHit h;
        if (!Body.Raycast(new Ray(o, d), out h, 12f)) return float.NaN;
        var lp = Temple.InverseTransformPoint(h.point);
        return Vector3.Dot(lp, f.Axis);
    }

    /// <summary>Wall is flat (+-4 cm) over the rectangle; returns the outermost wall coordinate or NaN.</summary>
    static float FlatWall(Face f, float u, float y, float w, float h, float approx, out string why)
    {
        why = "";
        float best = float.NaN, lo = float.MaxValue, hi = float.MinValue;
        for (int i = 0; i <= 4; i++)
            for (int j = 0; j <= 4; j++)
            {
                float uu = u + (i / 4f - 0.5f) * w * 0.96f, yy = y + (j / 4f - 0.5f) * h * 0.96f;
                float c = ProbeWall(f, uu, yy, approx);
                if (float.IsNaN(c)) { why = "miss at " + uu.ToString("F1") + "," + yy.ToString("F1"); return float.NaN; }
                float outv = Vector3.Dot(f.Axis, f.n) * c; // larger = further out
                lo = Mathf.Min(lo, outv); hi = Mathf.Max(hi, outv);
                if (float.IsNaN(best) || outv >= Vector3.Dot(f.Axis, f.n) * best) best = c;
            }
        if (hi - lo > 0.3f) { why = "not flat (" + (hi - lo).ToString("F2") + " m)"; return float.NaN; }
        return best;
    }

    // ------------------------------------------------------------------ exclusions (vines never cover these)

    static List<Bounds> exclusions = new List<Bounds>();

    static void AddExcl(Bounds b, float pad) { b.Expand(pad * 2f); exclusions.Add(b); }

    static Bounds LocalBounds(Renderer r)
    {
        var b = r.bounds; var c = b.center; var e = b.extents;
        var lb = new Bounds(Temple.InverseTransformPoint(c), Vector3.zero);
        for (int i = 0; i < 8; i++)
            lb.Encapsulate(Temple.InverseTransformPoint(c + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
        return lb;
    }

    static void CollectExclusions()
    {
        exclusions.Clear();
        // door alcove + portal frame + central block front (tiers 1-3)
        exclusions.Add(new Bounds(new Vector3(0, 77, 6), new Vector3(21.5f, 26f, 18f)));
        // front stairs and the walkway at their top; back stair
        exclusions.Add(new Bounds(new Vector3(0, 61, -9), new Vector3(16f, 12f, 14f)));
        exclusions.Add(new Bounds(new Vector3(0, 76, 76), new Vector3(13f, 42f, 30f)));
        // RuneSquares: per-square renderers; conduit meshes by connected component
        var rs = Root.Find("RuneSquares");
        if (rs != null)
            foreach (var r in rs.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == "Conduits")
                {
                    var mf = r.GetComponent<MeshFilter>();
                    foreach (var bx in TempleDetailP3a.Components(mf.sharedMesh))
                    {
                        var lb = new Bounds(Temple.InverseTransformPoint(r.transform.TransformPoint(bx.b.center)), Vector3.zero);
                        for (int i = 0; i < 8; i++)
                            lb.Encapsulate(Temple.InverseTransformPoint(r.transform.TransformPoint(bx.b.center + Vector3.Scale(bx.b.extents,
                                new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)))));
                        AddExcl(lb, 0.25f);
                    }
                }
                else AddExcl(LocalBounds(r), 0.3f);
            }
        foreach (var g in new[] { "P3b_Reliefs", "P3b_Braziers" })
        {
            var t = Root.Find(g);
            if (t == null) continue;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.StartsWith("Moss")) continue;
                var mf = r.GetComponent<MeshFilter>();
                // merged meshes: use their connected components so the gaps between panels stay free
                foreach (var bx in TempleDetailP3a.Components(mf.sharedMesh))
                {
                    var lb = new Bounds(Temple.InverseTransformPoint(r.transform.TransformPoint(bx.b.center)), Vector3.zero);
                    for (int i = 0; i < 8; i++)
                        lb.Encapsulate(Temple.InverseTransformPoint(r.transform.TransformPoint(bx.b.center + Vector3.Scale(bx.b.extents,
                            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)))));
                    AddExcl(lb, 0.2f);
                }
            }
        }
    }

    static bool Blocked(Bounds b)
    {
        foreach (var e in exclusions) if (e.Intersects(b)) return true;
        return false;
    }

    // ================================================================== (b) RELIEFS

    [System.Serializable] class Cell { public int cell; public string name; public float aspect; public float[] uv; }
    [System.Serializable] class RuneCol { public int[] glyphs; public float[] uv; }
    [System.Serializable] class AtlasIndex { public Cell[] panels; public Cell[] friezes; public RuneCol[] runeColumns; }

    static AtlasIndex LoadIndex()
    {
        var p = ReliefDir + "/P3b_atlas_index.json";
        return JsonUtility.FromJson<AtlasIndex>(File.ReadAllText(p));
    }

    static void ImportAtlas(string path, bool normal)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;
        bool dirty = false;
        if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
        if (!normal && ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
        if (ti.maxTextureSize != 4096) { ti.maxTextureSize = 4096; dirty = true; }
        if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
        if (dirty) ti.SaveAndReimport();
    }

    static Material PanelMaterial(string name, string atlasBase, float normalStrength, float cavity)
    {
        string path = ReliefDir + "/" + name + ".mat";
        ImportAtlas(ReliefDir + "/" + atlasBase + "_N.png", true);
        ImportAtlas(ReliefDir + "/" + atlasBase + "_H.png", false);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var src = AssetDatabase.LoadAssetAtPath<Material>(StoneCarvedPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Reliquary/Hub/StonePanel"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = Shader.Find("Reliquary/Hub/StonePanel");
        // copy the shared carved stone look (the shared material itself is never edited)
        foreach (var t in new[] { "_BaseMap", "_RuneMap" }) mat.SetTexture(t, src.GetTexture(t));
        foreach (var f in new[] { "_Scale", "_Smoothness", "_Contrast", "_MossAmount", "_MossNoiseScale", "_MossUpBias", "_DampBaseY", "_DampHeight", "_DampAmount", "_RuneScale" })
            mat.SetFloat(f, src.GetFloat(f));
        foreach (var c in new[] { "_BaseColor", "_MossColor", "_DampColor", "_RuneColor" }) mat.SetColor(c, src.GetColor(c));
        mat.SetFloat("_RuneStrength", 0f);
        mat.SetTexture("_PanelNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(ReliefDir + "/" + atlasBase + "_N.png"));
        mat.SetTexture("_PanelHeight", AssetDatabase.LoadAssetAtPath<Texture2D>(ReliefDir + "/" + atlasBase + "_H.png"));
        mat.SetFloat("_PanelNormalStrength", normalStrength);
        mat.SetFloat("_Cavity", cavity);
        mat.SetFloat("_CavityGamma", 1.0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Slab proud of the wall: front face carries the atlas rect, the 4 edges sample a flat atlas texel.</summary>
    static void AddSlab(Buf b, int s, Face f, float u, float y, float w, float h, float wall, float proud, float[] uvr, Vector2 flatUV, bool mirrorU = false)
    {
        float u0 = u - w / 2, u1 = u + w / 2, y0 = y - h / 2, y1 = y + h / 2;
        float back = -0.03f; // tuck into the wall
        Vector3 P(float uu, float yy, float o) => f.P(uu, yy, wall, o);
        float ua = uvr[0], ub = uvr[0] + uvr[2];
        if (mirrorU) { var x = ua; ua = ub; ub = x; }
        Vector2 t00 = new Vector2(ua, uvr[1]), t10 = new Vector2(ub, uvr[1]), t11 = new Vector2(ub, uvr[1] + uvr[3]), t01 = new Vector2(ua, uvr[1] + uvr[3]);
        b.Quad(s, P(u0, y0, proud), P(u1, y0, proud), P(u1, y1, proud), P(u0, y1, proud), f.n, t00, t10, t11, t01);
        b.Quad(s, P(u0, y1, back), P(u1, y1, back), P(u1, y1, proud), P(u0, y1, proud), Vector3.up, flatUV, flatUV, flatUV, flatUV);
        b.Quad(s, P(u0, y0, back), P(u1, y0, back), P(u1, y0, proud), P(u0, y0, proud), Vector3.down, flatUV, flatUV, flatUV, flatUV);
        b.Quad(s, P(u0, y0, back), P(u0, y1, back), P(u0, y1, proud), P(u0, y0, proud), -f.right, flatUV, flatUV, flatUV, flatUV);
        b.Quad(s, P(u1, y0, back), P(u1, y1, back), P(u1, y1, proud), P(u1, y0, proud), f.right, flatUV, flatUV, flatUV, flatUV);
    }

    struct PanelDef { public Face f; public float u, y, w, h, approx; public int cell; public string tag; }

    /// <summary>Panel layout: tier 2 / tier 3 bays between the I-pillars. Cell = which Flux image (all different).</summary>
    static List<PanelDef> PanelLayout()
    {
        var L = new List<PanelDef>();
        // cell order chosen so the front carries the strongest silhouettes and no motif repeats anywhere
        int[] frontCells = { 0, 2, 1, 14, 7, 15 };          // serpent, jaguar, eagle, mask | priest, dancer
        L.Add(new PanelDef { f = Front, u = -19.5f, y = 77.8f, w = 3.3f, h = 4.4f, approx = 4f, cell = frontCells[0], tag = "T2" });
        L.Add(new PanelDef { f = Front, u = -14.5f, y = 77.8f, w = 3.3f, h = 4.4f, approx = 4f, cell = frontCells[1], tag = "T2" });
        L.Add(new PanelDef { f = Front, u = 14.5f, y = 77.8f, w = 3.3f, h = 4.4f, approx = 4f, cell = frontCells[2], tag = "T2" });
        L.Add(new PanelDef { f = Front, u = 19.5f, y = 77.8f, w = 3.3f, h = 4.4f, approx = 4f, cell = frontCells[3], tag = "T2" });
        L.Add(new PanelDef { f = Front, u = -14.5f, y = 85.4f, w = 3.0f, h = 3.9f, approx = 10f, cell = frontCells[4], tag = "T3" });
        L.Add(new PanelDef { f = Front, u = 14.5f, y = 85.4f, w = 3.0f, h = 3.9f, approx = 10f, cell = frontCells[5], tag = "T3" });
        var rest = new List<int>();
        for (int i = 0; i < 32; i++) if (System.Array.IndexOf(frontCells, i) < 0) rest.Add(i);
        int k = 0;
        // sides: tier2 bays z 12.4..44.4 (x=+-25), tier3 bays z 18.4..42.4 (x=+-20)
        foreach (var f in new[] { West, East })
        {
            float sgn = f.name == "West" ? -1f : 1f; // u = -z on west, +z on east
            for (int i = 0; i < 5; i++) L.Add(new PanelDef { f = f, u = sgn * (12.4f + 8f * i), y = 77.8f, w = 3.3f, h = 4.4f, approx = 25f * sgn, cell = rest[k++], tag = "T2" });
            for (int i = 0; i < 4; i++) L.Add(new PanelDef { f = f, u = sgn * (18.4f + 8f * i), y = 85.4f, w = 3.0f, h = 3.9f, approx = 20f * sgn, cell = rest[k++], tag = "T3" });
        }
        // back: tier2 z=56 bays x +-11, +-17 ; tier3 z=50 bays x +-11, +-17  (u = -x)
        foreach (var x in new[] { -17f, -11f, 11f, 17f }) L.Add(new PanelDef { f = Back, u = -x, y = 77.8f, w = 3.3f, h = 4.4f, approx = 56f, cell = rest[k++], tag = "T2" });
        foreach (var x in new[] { -17f, -11f, 11f, 17f }) L.Add(new PanelDef { f = Back, u = -x, y = 85.4f, w = 3.0f, h = 3.9f, approx = 50f, cell = rest[k++], tag = "T3" });
        return L;
    }

    public static string BuildReliefs()
    {
        var idx = LoadIndex();
        var grp = Group("P3b_Reliefs");
        var log = new System.Text.StringBuilder();
        var panelMat = PanelMaterial("P3b_ReliefPanel", "P3b_PanelAtlas", 1.25f, 0.5f);
        var friezeMat = PanelMaterial("P3b_ReliefFrieze", "P3b_FriezeAtlas", 1.25f, 0.5f);
        var stone = AssetDatabase.LoadAssetAtPath<Material>(StoneCarvedPath);
        var flatP = new Vector2(0.995f, 0.005f);   // empty corner of the panel atlas (row 4, col 7) = flat
        var flatF = new Vector2(0.5f, 0.002f);     // bottom rows of the last frieze cell row = flat
        int total = 0, panels = 0, strips = 0, columns = 0;

        // --- panels (one merged mesh per face)
        var bufs = new Dictionary<string, Buf>();
        foreach (var f in Faces) bufs[f.name] = new Buf(1);
        foreach (var p in PanelLayout())
        {
            string why;
            float wall = FlatWall(p.f, p.u, p.y, p.w, p.h, p.approx, out why);
            if (float.IsNaN(wall)) { log.AppendLine("SKIP panel " + p.f.name + " u" + p.u + " y" + p.y + ": " + why); continue; }
            AddSlab(bufs[p.f.name], 0, p.f, p.u, p.y, p.w, p.h, wall, 0.12f, idx.panels[p.cell].uv, flatP);
            log.AppendLine("panel " + p.f.name + " " + p.tag + " u" + p.u + " -> " + idx.panels[p.cell].name);
            panels++;
        }
        // --- rune columns: tier2 front corner bays (x+-23.7) and tier3 front outer bays (x+-18.7)
        var colDefs = new[] { new Vector3(-23.7f, 77.8f, 4f), new Vector3(23.7f, 77.8f, 4f), new Vector3(-18.75f, 85.4f, 10f), new Vector3(18.75f, 85.4f, 10f) };
        for (int i = 0; i < colDefs.Length; i++)
        {
            string why; var c = colDefs[i];
            float h = c.y > 80 ? 3.4f : 3.9f, w = h * 160f / 512f;
            float wall = FlatWall(Front, c.x, c.y, w, h, c.z, out why);
            if (float.IsNaN(wall)) { log.AppendLine("SKIP rune column " + i + ": " + why); continue; }
            AddSlab(bufs["Front"], 0, Front, c.x, c.y, w, h, wall, 0.1f, idx.runeColumns[i].uv, flatP);
            columns++;
        }
        foreach (var f in Faces)
        {
            if (bufs[f.name].v.Count == 0) continue;
            var m = SaveMesh(bufs[f.name].ToMesh("P3b_ReliefPanels_" + f.name, true), MeshDir + "/P3b_ReliefPanels_" + f.name + ".asset");
            MeshObject(grp, "Panels_" + f.name, m, panelMat); total += m.vertexCount;
        }

        // --- frieze on tier 4: (face, u0, u1, cell)
        var segs = new List<(Face f, float u0, float u1, float approx, int cell)>
        {
            (Front, -11.1f, -0.1f, 22f, 0), (Front, 0.1f, 11.1f, 22f, 3),
            (West, -33.6f, -27.2f, -14f, 1), (East, 27.2f, 33.6f, 14f, 4),
            (West, -43.6f, -35.2f, -14f, 5), (East, 35.2f, 43.6f, 14f, 2),
            // back: the back stair climbs over the middle (|x| < 5.3), so two strips either side of it
            (Back, -13.0f, -5.6f, 44f, 7), (Back, 5.6f, 13.0f, 44f, 6),
        };
        var fb = new Dictionary<string, Buf>();
        foreach (var f in Faces) fb[f.name] = new Buf(1);
        foreach (var s in segs)
        {
            var cell = idx.friezes[s.cell];
            float W = s.u1 - s.u0, H = 2.2f, u = (s.u0 + s.u1) / 2, y = 91.2f;
            float[] uv = (float[])cell.uv.Clone();
            if (W / H <= cell.aspect) { float frac = (W / H) / cell.aspect; uv[0] += uv[2] * (1 - frac) / 2; uv[2] *= frac; }
            else W = H * cell.aspect;
            string why;
            float wall = FlatWall(s.f, u, y, W, H, s.approx, out why);
            if (float.IsNaN(wall)) { log.AppendLine("SKIP frieze " + s.f.name + " " + s.u0 + ": " + why); continue; }
            AddSlab(fb[s.f.name], 0, s.f, u, y, W, H, wall, 0.1f, uv, flatF);
            log.AppendLine("frieze " + s.f.name + " " + s.u0 + ".." + s.u1 + " -> " + cell.name);
            strips++;
        }
        foreach (var f in Faces)
        {
            if (fb[f.name].v.Count == 0) continue;
            var m = SaveMesh(fb[f.name].ToMesh("P3b_Frieze_" + f.name, true), MeshDir + "/P3b_Frieze_" + f.name + ".asset");
            MeshObject(grp, "Frieze_" + f.name, m, friezeMat); total += m.vertexCount;
        }

        // --- extruded silhouettes (hand-designed, Hub_StoneCarved)
        int sv = BuildSilhouettes(grp, stone, log);
        total += sv;
        EditorSceneManager.MarkSceneDirty(Temple.gameObject.scene);
        return "reliefs: panels " + panels + ", rune columns " + columns + ", frieze strips " + strips + ", silhouette verts " + sv + ", total verts " + total + "\n" + log;
    }

    // ------------------------------------------------------------------ silhouettes

    static List<Vector2> Poly(params float[] xy) { var l = new List<Vector2>(); for (int i = 0; i < xy.Length; i += 2) l.Add(new Vector2(xy[i], xy[i + 1])); return l; }
    static List<Vector2> Circle(Vector2 c, float r, int n, float rot = 0f, float sy = 1f) { var l = new List<Vector2>(); for (int i = 0; i < n; i++) { float a = rot + i * Mathf.PI * 2 / n; l.Add(c + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * sy)); } return l; }

    static float Area(List<Vector2> p) { float a = 0; for (int i = 0; i < p.Count; i++) { var q = p[i]; var r = p[(i + 1) % p.Count]; a += q.x * r.y - r.x * q.y; } return a * 0.5f; }

    /// <summary>Ear clipping; polygon is made CCW first. Returns index triples into p.</summary>
    static List<int> Triangulate(List<Vector2> p)
    {
        var res = new List<int>(); var idx = new List<int>();
        for (int i = 0; i < p.Count; i++) idx.Add(i);
        if (Area(p) < 0) idx.Reverse();
        int guard = 0;
        while (idx.Count > 3 && guard++ < 5000)
        {
            bool cut = false;
            for (int i = 0; i < idx.Count; i++)
            {
                int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                Vector2 A = p[a], B = p[b], C = p[c];
                if ((B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x) <= 1e-6f) continue; // reflex
                bool inside = false;
                foreach (int o in idx)
                {
                    if (o == a || o == b || o == c) continue;
                    var P = p[o];
                    float d1 = (B.x - A.x) * (P.y - A.y) - (B.y - A.y) * (P.x - A.x);
                    float d2 = (C.x - B.x) * (P.y - B.y) - (C.y - B.y) * (P.x - B.x);
                    float d3 = (A.x - C.x) * (P.y - C.y) - (A.y - C.y) * (P.x - C.x);
                    if (d1 >= 0 && d2 >= 0 && d3 >= 0) { inside = true; break; }
                }
                if (inside) continue;
                res.Add(a); res.Add(b); res.Add(c); idx.RemoveAt(i); cut = true; break;
            }
            if (!cut) break;
        }
        if (idx.Count == 3) { res.Add(idx[0]); res.Add(idx[1]); res.Add(idx[2]); }
        return res;
    }

    /// <summary>Extrude a 2D outline (x right, y up, metres before `scale`) from z0 to z1 off the wall.</summary>
    static void Extrude(Buf b, int s, List<Vector2> poly, Face f, Vector3 origin, float scale, bool mirror, float z0, float z1)
    {
        var p = new List<Vector2>();
        foreach (var q in poly) p.Add(new Vector2(mirror ? -q.x : q.x, q.y) * scale);
        Vector3 W(Vector2 q, float z) => origin + f.right * q.x + Vector3.up * q.y + f.n * z;
        var tris = Triangulate(p);
        var cap = new int[p.Count];
        for (int i = 0; i < p.Count; i++) cap[i] = b.Add(W(p[i], z1), f.n, Vector2.zero);
        for (int i = 0; i < tris.Count; i += 3) b.Tri(s, cap[tris[i]], cap[tris[i + 1]], cap[tris[i + 2]], f.n);
        float area = Area(p);
        for (int i = 0; i < p.Count; i++)
        {
            var a = p[i]; var c = p[(i + 1) % p.Count];
            var e = (c - a).normalized;
            var out2 = area > 0 ? new Vector2(e.y, -e.x) : new Vector2(-e.y, e.x);
            var nn = (f.right * out2.x + Vector3.up * out2.y).normalized;
            b.Quad(s, W(a, z0), W(c, z0), W(c, z1), W(a, z1), nn);
        }
    }

    static int BuildSilhouettes(Transform grp, Material stone, System.Text.StringBuilder log)
    {
        var b = new Buf(1);
        // guardian masks on the tier-1 front in the bays between the first and second RuneSquare (x +-15.5), mirrored pair
        // (the door alcove is x +-10 and the first RuneSquares x +-12..14, so nothing fits right beside the door)
        foreach (var sx in new[] { -15.5f, 15.5f })
        {
            string why; float wall = FlatWall(Front, sx, 69.6f, 2.0f, 3.0f, 0f, out why);
            if (float.IsNaN(wall)) { log.AppendLine("SKIP mask " + sx + ": " + why); continue; }
            var o = Front.P(sx, 69.2f, wall);
            float sc = 0.68f; bool mir = sx > 0;
            Extrude(b, 0, Poly(-1.0f, 1.1f, -0.7f, 1.45f, 0f, 1.6f, 0.7f, 1.45f, 1.0f, 1.1f, 1.0f, -0.4f, 0.6f, -1.2f, 0f, -1.5f, -0.6f, -1.2f, -1.0f, -0.4f), Front, o, sc, mir, -0.03f, 0.14f);
            Extrude(b, 0, Poly(-1.35f, 1.25f, 1.35f, 1.25f, 1.15f, 1.85f, -1.15f, 1.85f), Front, o, sc, mir, -0.03f, 0.2f);       // headdress band
            for (int k = -1; k <= 1; k++) Extrude(b, 0, Poly(k * 0.62f - 0.24f, 1.85f, k * 0.62f, 2.45f - Mathf.Abs(k) * 0.12f, k * 0.62f + 0.24f, 1.85f), Front, o, sc, mir, -0.03f, 0.16f); // feathers
            foreach (var ex in new[] { -1.3f, 1.3f }) { Extrude(b, 0, Circle(new Vector2(ex, 0.25f), 0.36f, 10), Front, o, sc, mir, -0.03f, 0.16f); Extrude(b, 0, Circle(new Vector2(ex, 0.25f), 0.16f, 8), Front, o, sc, mir, 0.16f, 0.26f); } // ear spools
            Extrude(b, 0, Poly(-0.85f, 0.62f, -0.12f, 0.52f, -0.12f, 0.74f, -0.85f, 0.9f), Front, o, sc, mir, 0.14f, 0.26f);   // brows
            Extrude(b, 0, Poly(0.85f, 0.62f, 0.85f, 0.9f, 0.12f, 0.74f, 0.12f, 0.52f), Front, o, sc, mir, 0.14f, 0.26f);
            Extrude(b, 0, Poly(-0.75f, 0.28f, -0.45f, 0.42f, -0.15f, 0.28f, -0.45f, 0.16f), Front, o, sc, mir, 0.14f, 0.24f);  // eyes
            Extrude(b, 0, Poly(0.75f, 0.28f, 0.45f, 0.16f, 0.15f, 0.28f, 0.45f, 0.42f), Front, o, sc, mir, 0.14f, 0.24f);
            Extrude(b, 0, Poly(-0.17f, 0.5f, 0.17f, 0.5f, 0.3f, -0.28f, -0.3f, -0.28f), Front, o, sc, mir, 0.14f, 0.3f);      // nose
            Extrude(b, 0, Poly(-0.55f, -0.78f, 0.55f, -0.78f, 0.45f, -0.5f, -0.45f, -0.5f), Front, o, sc, mir, 0.14f, 0.24f); // mouth bar
        }
        // sun (west corner) and crescent moon (east corner) on the tier-1 front, x = -27 / +27
        {
            string why; float wall = FlatWall(Front, -27f, 69.4f, 3.2f, 3.2f, 0f, out why);
            if (float.IsNaN(wall)) log.AppendLine("SKIP sun: " + why);
            else
            {
                var o = Front.P(-27f, 69.4f, wall);
                // chunky on purpose: thin rays and rings turn into black scribbles under the outline post-effect
                Extrude(b, 0, Circle(Vector2.zero, 1.05f, 16), Front, o, 1f, false, -0.03f, 0.14f);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f + Mathf.PI / 8f, a0 = a - 0.3f, a1 = a + 0.3f;
                    Extrude(b, 0, Poly(Mathf.Cos(a0) * 0.95f, Mathf.Sin(a0) * 0.95f, Mathf.Cos(a) * 1.65f, Mathf.Sin(a) * 1.65f, Mathf.Cos(a1) * 0.95f, Mathf.Sin(a1) * 0.95f), Front, o, 1f, false, -0.03f, 0.07f);
                }
                foreach (var ex in new[] { -0.34f, 0.34f }) Extrude(b, 0, Circle(new Vector2(ex, 0.2f), 0.15f, 8), Front, o, 1f, false, 0.14f, 0.2f);
                Extrude(b, 0, Poly(-0.4f, -0.36f, 0.4f, -0.36f, 0.26f, -0.2f, -0.26f, -0.2f), Front, o, 1f, false, 0.14f, 0.19f);
            }
        }
        {
            string why; float wall = FlatWall(Front, 27f, 69.4f, 3.0f, 3.0f, 0f, out why);
            if (float.IsNaN(wall)) log.AppendLine("SKIP moon: " + why);
            else
            {
                var o = Front.P(27f, 69.4f, wall);
                var cres = new List<Vector2>();
                for (int i = 0; i <= 14; i++) { float a = Mathf.Lerp(-2.25f, 2.25f, i / 14f) + Mathf.PI; cres.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.3f); }
                for (int i = 14; i >= 0; i--) { float a = Mathf.Lerp(-1.9f, 1.9f, i / 14f) + Mathf.PI; cres.Add(new Vector2(Mathf.Cos(a) * 0.95f + 0.38f, Mathf.Sin(a) * 0.95f)); }
                Extrude(b, 0, cres, Front, o, 1f, false, -0.03f, 0.16f);
                foreach (var st in new[] { new Vector3(0.8f, 0.8f, 0.4f), new Vector3(1.0f, -0.45f, 0.32f) })
                {
                    var pts = new List<Vector2>();
                    for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f + Mathf.PI / 2f; float r = (i % 2 == 0) ? st.z : st.z * 0.38f; pts.Add(new Vector2(st.x + Mathf.Cos(a) * r, st.y + Mathf.Sin(a) * r)); }
                    Extrude(b, 0, pts, Front, o, 1f, false, -0.03f, 0.09f);
                }
                Extrude(b, 0, Circle(new Vector2(-0.95f, 0.1f), 0.1f, 8), Front, o, 1f, false, 0.16f, 0.24f); // moon eye
            }
        }
        // serpent heads on the plinth face either side of the front stair, pointing at the stair
        foreach (var sx in new[] { -9.6f, 9.6f })
        {
            string why; float wall = FlatWall(Front, sx, 63.8f, 3.4f, 1.6f, -4f, out why);
            if (float.IsNaN(wall)) { log.AppendLine("SKIP serpent " + sx + ": " + why); continue; }
            var o = Front.P(sx, 63.75f, wall); float sc = 1.05f; bool mir = sx > 0; // head points +x (toward the stair) on the west one
            // upper jaw + snout curl, lower jaw (open mouth = wall shows between), forked tongue, fangs, crest, eye
            Extrude(b, 0, Poly(-1.25f, -0.02f, -1.2f, 0.42f, -0.55f, 0.78f, 0.45f, 0.82f, 1.05f, 0.66f, 1.5f, 0.42f, 1.42f, 0.2f, 1.2f, 0.12f, 0.25f, 0.1f), Front, o, sc, mir, -0.03f, 0.18f);
            Extrude(b, 0, Poly(-1.1f, -0.1f, 0.2f, -0.06f, 1.15f, -0.36f, 1.05f, -0.52f, 0.2f, -0.66f, -1.0f, -0.5f), Front, o, sc, mir, -0.03f, 0.16f);
            Extrude(b, 0, Poly(0.95f, -0.12f, 1.75f, -0.08f, 2.05f, 0.08f, 1.88f, -0.12f, 2.05f, -0.3f, 1.75f, -0.18f, 0.95f, -0.22f), Front, o, sc, mir, -0.03f, 0.08f); // tongue
            Extrude(b, 0, Poly(0.82f, 0.14f, 1.02f, 0.14f, 0.93f, -0.16f), Front, o, sc, mir, -0.03f, 0.2f);                    // fangs
            Extrude(b, 0, Poly(0.6f, -0.14f, 0.82f, -0.22f, 0.74f, 0.06f), Front, o, sc, mir, -0.03f, 0.18f);
            for (int k = 0; k < 3; k++) { float x0 = -1.05f + k * 0.42f; Extrude(b, 0, Poly(x0, 0.62f, x0 + 0.16f, 1.12f - k * 0.08f, x0 + 0.36f, 0.72f), Front, o, sc, mir, -0.03f, 0.14f); } // crest
            Extrude(b, 0, Circle(new Vector2(0.48f, 0.5f), 0.17f, 10), Front, o, sc, mir, 0.18f, 0.3f);                     // eye
            Extrude(b, 0, Poly(0.12f, 0.66f, 0.82f, 0.7f, 0.78f, 0.8f, 0.1f, 0.78f), Front, o, sc, mir, 0.18f, 0.27f);         // brow
            Extrude(b, 0, Poly(-0.95f, 0.22f, -0.2f, 0.3f, -0.2f, 0.4f, -0.95f, 0.34f), Front, o, sc, mir, 0.18f, 0.24f);     // scale bands
            Extrude(b, 0, Poly(-0.9f, -0.3f, -0.1f, -0.36f, -0.1f, -0.26f, -0.9f, -0.2f), Front, o, sc, mir, 0.16f, 0.22f);
        }
        if (b.v.Count == 0) return 0;
        var m = SaveMesh(b.ToMesh("P3b_Silhouettes", false), MeshDir + "/P3b_Silhouettes.asset");
        MeshObject(grp, "Silhouettes_Front", m, stone);
        return m.vertexCount;
    }

    // ================================================================== (c) BRAZIERS + MOSS

    static Texture2D FlameTexture()
    {
        string path = BrazierDir + "/P3b_FlameCard.png";
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(BrazierDir);
            int W = 128, H = 256;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W * 2 - 1, v = (y + 0.5f) / H;
                    float halfW = Mathf.Lerp(0.95f, 0.0f, Mathf.Pow(v, 0.8f)) * (v < 0.15f ? Mathf.Sqrt(v / 0.15f) : 1f);
                    float d = halfW > 0 ? Mathf.Abs(u) / halfW : 2f;
                    float a = Mathf.Clamp01(1 - d); a = a * a * (3 - 2 * a);
                    a *= Mathf.Clamp01((1 - v) * 1.6f);
                    float core = Mathf.Clamp01(1 - d * 1.6f) * Mathf.Clamp01(1 - v * 1.4f);
                    var c = Color.Lerp(new Color(1f, 0.42f, 0.12f), new Color(1f, 0.92f, 0.6f), core);
                    tex.SetPixel(x, y, new Color(c.r, c.g, c.b, a));
                }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true; ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material FlameMaterial()
    {
        string path = BrazierDir + "/P3b_FlameCard.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Reliquary/Hub/FlameCard")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("Reliquary/Hub/FlameCard");
        m.SetTexture("_MainTex", FlameTexture());
        m.SetColor("_Color", new Color(1.5f, 0.8f, 0.38f, 1f));
        m.SetFloat("_SwayHz", 0.21f); m.SetFloat("_PulseHz", 0.15f); m.SetFloat("_Sway", 0.06f); m.SetFloat("_Pulse", 0.06f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material EmberMaterial()
    {
        string path = BrazierDir + "/P3b_Embers.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", new Color(0.16f, 0.07f, 0.04f));
        m.SetFloat("_Smoothness", 0.1f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", new Color(1.1f, 0.38f, 0.1f));
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Flat-shaded 8-sided frustum ring between (r0,y0) and (r1,y1).</summary>
    static void Frustum(Buf b, int s, Vector3 c, float r0, float y0, float r1, float y1, int n = 8, bool capTop = false, float capY = float.NaN, float capR = 0f)
    {
        for (int i = 0; i < n; i++)
        {
            float a0 = (i + 0.5f) * Mathf.PI * 2 / n, a1 = (i + 1.5f) * Mathf.PI * 2 / n;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
            var A = c + d0 * r0 + Vector3.up * y0; var B = c + d1 * r0 + Vector3.up * y0; var C = c + d1 * r1 + Vector3.up * y1; var D = c + d0 * r1 + Vector3.up * y1;
            var mid = (d0 + d1).normalized;
            var nn = (mid * (y1 - y0) + Vector3.up * (r0 - r1)).normalized;
            b.Quad(s, A, B, C, D, nn);
        }
        if (capTop)
        {
            int ci = b.Add(c + Vector3.up * capY, Vector3.up, Vector2.zero);
            var ring = new int[n];
            for (int i = 0; i < n; i++) { float a = (i + 0.5f) * Mathf.PI * 2 / n; ring[i] = b.Add(c + new Vector3(Mathf.Cos(a) * capR, capY, Mathf.Sin(a) * capR), Vector3.up, Vector2.zero); }
            for (int i = 0; i < n; i++) b.Tri(s, ci, ring[i], ring[(i + 1) % n], Vector3.up);
        }
    }

    static int brazierVerts, mossVerts, flameVerts;

    public static string BuildBraziers()
    {
        if (!AssetDatabase.IsValidFolder(BrazierDir)) AssetDatabase.CreateFolder(Dir, "Braziers");
        var grp = Group("P3b_Braziers");
        var stone = AssetDatabase.LoadAssetAtPath<Material>(StoneCarvedPath);
        var ember = EmberMaterial(); var flame = FlameMaterial();
        // one brazier mesh (stone submesh 0 + embers submesh 1), pivot at the foot
        var b = new Buf(2);
        Frustum(b, 0, Vector3.zero, 0.62f, 0f, 0.55f, 0.22f);
        Frustum(b, 0, Vector3.zero, 0.55f, 0.22f, 0.55f, 0.3f);
        Frustum(b, 0, Vector3.zero, 0.3f, 0.3f, 0.26f, 0.95f);
        Frustum(b, 0, Vector3.zero, 0.26f, 0.95f, 0.72f, 1.32f);
        Frustum(b, 0, Vector3.zero, 0.76f, 1.32f, 0.76f, 1.44f);
        Frustum(b, 0, Vector3.zero, 0.62f, 1.44f, 0.62f, 1.3f); // inner lip (faces inward)
        Frustum(b, 1, Vector3.zero, 0.62f, 1.3f, 0.3f, 1.42f, 8, true, 1.48f, 0.3f); // ember mound
        // rim top ring
        for (int i = 0; i < 8; i++)
        {
            float a0 = (i + 0.5f) * Mathf.PI / 4, a1 = (i + 1.5f) * Mathf.PI / 4;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
            b.Quad(0, d0 * 0.62f + Vector3.up * 1.44f, d1 * 0.62f + Vector3.up * 1.44f, d1 * 0.76f + Vector3.up * 1.44f, d0 * 0.76f + Vector3.up * 1.44f, Vector3.up);
        }
        var bm = SaveMesh(b.ToMesh("P3b_Brazier", false), MeshDir + "/P3b_Brazier.asset");
        // flame: 3 crossed cards, base at y=0, vertex colour R = phase
        var fbuf = new Buf(1);
        for (int k = 0; k < 3; k++)
        {
            float a = k * Mathf.PI / 3f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            float w = k == 0 ? 0.95f : 0.8f, h = k == 0 ? 1.35f : 1.1f;
            int s0 = fbuf.v.Count;
            fbuf.Quad(0, -d * w / 2, d * w / 2, d * w / 2 + Vector3.up * h, -d * w / 2 + Vector3.up * h, Vector3.Cross(d, Vector3.up), new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
            for (int i = s0; i < fbuf.v.Count; i++) fbuf.col[i] = new Color(k * 0.31f + 0.1f, 0, 0, 1);
        }
        var fm = SaveMesh(fbuf.ToMesh("P3b_FlameCards", false), MeshDir + "/P3b_FlameCards.asset");
        brazierVerts = 0; flameVerts = 0;
        string log = "";
        foreach (var sx in new[] { -9.6f, 9.6f })
        {
            var top = new Vector3(sx, 80f, -2.1f);
            RaycastHit h; float y = 65.15f;
            if (Body.Raycast(new Ray(Temple.TransformPoint(top), Temple.TransformDirection(Vector3.down)), out h, 30f)) y = Temple.InverseTransformPoint(h.point).y;
            var go = MeshObject(grp, sx < 0 ? "Brazier_West" : "Brazier_East", bm, stone, ember);
            go.transform.localPosition = new Vector3(sx, y, -2.1f);
            go.transform.localRotation = Quaternion.Euler(0, 22.5f, 0);
            var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.72f, 0); bc.size = new Vector3(1.3f, 1.44f, 1.3f);
            var fl = new GameObject("Flame"); fl.transform.SetParent(go.transform, false); fl.transform.localPosition = new Vector3(0, 1.4f, 0);
            fl.AddComponent<MeshFilter>().sharedMesh = fm;
            var fr = fl.AddComponent<MeshRenderer>(); fr.sharedMaterial = flame; fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; fr.receiveShadows = false;
            var lg = new GameObject("WarmLight"); lg.transform.SetParent(go.transform, false); lg.transform.localPosition = new Vector3(0, 2.1f, 0);
            var L = lg.AddComponent<Light>(); L.type = LightType.Point; L.color = new Color(1f, 0.62f, 0.32f); L.intensity = 1.6f; L.range = 7f; L.shadows = LightShadows.None;
            brazierVerts += bm.vertexCount; flameVerts += fm.vertexCount;
            log += go.name + " at y " + y.ToString("F2") + "; ";
        }
        mossVerts = BuildMoss(grp);
        EditorSceneManager.MarkSceneDirty(Temple.gameObject.scene);
        return "braziers: 2 x " + bm.vertexCount + " v stone/embers + " + fm.vertexCount + " v flame cards, 2 point lights (1.6, range 7, static, no shadows); moss patches " + mossVerts + " v; " + log;
    }

    /// <summary>Low moss cushions on terrace tops and the plinth walkway, denser toward the corners and the back.</summary>
    static int BuildMoss(Transform grp)
    {
        var rng = new System.Random(Seed + 7);
        var b = new Buf(1);
        int placed = 0, tries = 0;
        while (placed < 46 && tries++ < 2000)
        {
            int ti = rng.Next(0, 4);   // plinth, T1, T2, T3 tops (terrace in front of the next tier)
            var t = Tiers[ti]; var inner = Tiers[ti + 1];
            var f = Faces[rng.Next(0, 4)];
            var ur = URange(t, f);
            float u = Mathf.Lerp(ur.x + 0.6f, ur.y - 0.6f, (float)rng.NextDouble());
            float corner = Mathf.Min(u - ur.x, ur.y - u);
            float wgt = (f.name == "Back" ? 1.4f : f.name == "Front" ? 0.6f : 1f) * (0.35f + Mathf.Exp(-corner / 5f));
            if (rng.NextDouble() > wgt) continue;
            float wall = WallCoord(t, f);
            float depth = Mathf.Abs(WallCoord(t, f) - WallCoord(inner, f)) - (ti == 0 ? 0f : t.overhang);
            float o = -Mathf.Lerp(0.5f, Mathf.Max(0.6f, depth - 0.5f), (float)rng.NextDouble() * 0.6f); // inward from the edge
            var c = f.P(u, t.top, wall, o);
            var bb = new Bounds(c, new Vector3(2.4f, 1f, 2.4f));
            bool bad = false; foreach (var e in exclusions) if (e.Intersects(bb)) { bad = true; break; }
            if (bad) continue;
            RaycastHit h;
            if (!Body.Raycast(new Ray(Temple.TransformPoint(c + Vector3.up * 3f), Temple.TransformDirection(Vector3.down)), out h, 6f)) continue;
            float y = Temple.InverseTransformPoint(h.point).y;
            if (Mathf.Abs(y - t.top) > 0.2f) continue;
            float r = Mathf.Lerp(0.45f, 1.1f, (float)rng.NextDouble());
            int n = 7;
            int ci = b.Add(new Vector3(c.x, y + 0.07f, c.z), Vector3.up, Vector2.zero);
            var ring = new int[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n + (float)rng.NextDouble() * 0.5f;
                float rr = r * Mathf.Lerp(0.65f, 1.15f, (float)rng.NextDouble());
                ring[i] = b.Add(new Vector3(c.x + Mathf.Cos(a) * rr, y + 0.012f, c.z + Mathf.Sin(a) * rr * 0.8f), Vector3.up, Vector2.zero);
            }
            for (int i = 0; i < n; i++) b.Tri(0, ci, ring[i], ring[(i + 1) % n], Vector3.up);
            placed++;
        }
        if (b.v.Count == 0) return 0;
        var m = SaveMesh(b.ToMesh("P3b_Moss", false), MeshDir + "/P3b_Moss.asset");
        m.RecalculateNormals();
        var go = MeshObject(grp, "Moss_Patches", m, AssetDatabase.LoadAssetAtPath<Material>(LeafAMatPath));
        go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return m.vertexCount;
    }

    // ================================================================== (a) VINES

    const int SubStem = 0, SubLeafA = 1, SubLeafB = 2;

    static void Leaf(Buf b, System.Random rng, Vector3 at, Vector3 dir, Vector3 face, float len)
    {
        float wid = len * Mathf.Lerp(0.5f, 0.7f, (float)rng.NextDouble());
        var side = Vector3.Cross(dir, face).normalized;
        var mid = at + dir * len * 0.42f;
        var l = mid + side * wid * 0.5f - face * wid * 0.16f;
        var r = mid - side * wid * 0.5f - face * wid * 0.16f;
        var tip = at + dir * len;
        var n1 = Vector3.Cross(l - at, tip - at).normalized; if (Vector3.Dot(n1, face) < 0) n1 = -n1;
        var n2 = Vector3.Cross(tip - at, r - at).normalized; if (Vector3.Dot(n2, face) < 0) n2 = -n2;
        int s = rng.NextDouble() < 0.55 ? SubLeafA : SubLeafB;
        int i0 = b.Add(at, face, Vector2.zero), i1 = b.Add(l, n1, Vector2.zero), i2 = b.Add(tip, face, Vector2.zero), i3 = b.Add(r, n2, Vector2.zero);
        b.Tri(s, i0, i1, i2, face); b.Tri(s, i0, i2, i3, face);
    }

    static void Ribbon(Buf b, List<Vector3> pts, List<Vector3> normals, float w0, float w1)
    {
        int prev0 = -1, prev1 = -1;
        for (int i = 0; i < pts.Count; i++)
        {
            var t = (i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
            var side = Vector3.Cross(t, normals[i]).normalized;
            float w = Mathf.Lerp(w0, w1, i / (float)(pts.Count - 1)) * 0.5f;
            int a = b.Add(pts[i] + side * w, normals[i], Vector2.zero), c = b.Add(pts[i] - side * w, normals[i], Vector2.zero);
            if (prev0 >= 0) { b.Tri(SubStem, prev0, prev1, c, normals[i]); b.Tri(SubStem, prev0, c, a, normals[i]); }
            prev0 = a; prev1 = c;
        }
    }

    struct Vine { public List<Vector3> pts, nrm; public List<(Vector3 at, Vector3 dir, Vector3 face, float len)> leaves; public float w0, w1; public Face f; public float priority; public string kind; }

    /// <summary>Front 18 %, sides 25 % each, back 32 % of the vine budget.</summary>
    static int FaceShare(string face) => (int)(VineVertBudget * (face == "Front" ? 0.18f : face == "Back" ? 0.32f : 0.25f));

    static int VineVerts(Vine v) => v.pts.Count * 2 + v.leaves.Count * 4;

    static Bounds VineBounds(Vine v)
    {
        var b = new Bounds(v.pts[0], Vector3.zero);
        foreach (var p in v.pts) b.Encapsulate(p);
        foreach (var l in v.leaves) { b.Encapsulate(l.at + l.dir * l.len); }
        return b;
    }

    /// <summary>Hanging vine draped over a cornice/terrace edge: a few leaves on top, then down the wall.</summary>
    static Vine Hanging(System.Random rng, Tier t, Face f, float u, float len)
    {
        float wall = WallCoord(t, f);
        var v = new Vine { pts = new List<Vector3>(), nrm = new List<Vector3>(), leaves = new List<(Vector3, Vector3, Vector3, float)>(), f = f, kind = "hang", w0 = 0.12f, w1 = 0.06f };
        float edge = t.overhang + 0.05f;
        // over the top: from the terrace to the cornice edge, then just below the lip
        v.pts.Add(f.P(u - 0.1f, t.top + 0.03f, wall, -0.45f)); v.nrm.Add(Vector3.up);
        v.pts.Add(f.P(u, t.top + 0.05f, wall, edge)); v.nrm.Add((Vector3.up + f.n).normalized);
        float ph = (float)rng.NextDouble() * 6.28f, amp = Mathf.Lerp(0.12f, 0.35f, (float)rng.NextDouble()), freq = Mathf.Lerp(1.2f, 2.4f, (float)rng.NextDouble());
        int nodes = Mathf.Max(3, Mathf.CeilToInt(len / 0.7f) + 1);
        float lipTop = t.lip - 0.02f;
        for (int i = 0; i < nodes; i++)
        {
            float k = i / (float)(nodes - 1);
            float y = lipTop - len * k;
            float lat = Mathf.Sin(k * freq * Mathf.PI + ph) * amp * k;
            float outv = Mathf.Lerp(edge, 0.1f + 0.06f * Mathf.Sin(k * 7f + ph), Mathf.Clamp01(k * 3f));
            v.pts.Add(f.P(u + lat, y, wall, outv)); v.nrm.Add(f.n);
        }
        // leaves along the hanging part, bigger near the top
        for (int i = 2; i < v.pts.Count; i++)
        {
            float k = (i - 2) / (float)(v.pts.Count - 2);
            int cnt = rng.NextDouble() < 0.25 ? 2 : 1;
            for (int c = 0; c < cnt; c++)
            {
                float side = ((i + c) % 2 == 0) ? 1f : -1f;
                var dir = (-Vector3.up * Mathf.Lerp(0.55f, 0.9f, (float)rng.NextDouble()) + f.right * side * Mathf.Lerp(0.4f, 0.9f, (float)rng.NextDouble()) + f.n * 0.35f).normalized;
                float len2 = Mathf.Lerp(1.0f, 0.62f, k) * Mathf.Lerp(0.85f, 1.15f, (float)rng.NextDouble());
                v.leaves.Add((v.pts[i], dir, (f.n + Vector3.up * 0.15f).normalized, len2));
            }
        }
        // tuft lying on the cornice/terrace top
        for (int c = 0; c < 2; c++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2;
            var dir = (f.right * Mathf.Cos(a) + (-f.n) * Mathf.Abs(Mathf.Sin(a)) * 0.8f + f.n * 0.25f).normalized;
            dir = (dir + Vector3.up * 0.12f).normalized;
            v.leaves.Add((v.pts[0] + Vector3.up * 0.02f, dir, Vector3.up, Mathf.Lerp(0.7f, 1.0f, (float)rng.NextDouble())));
        }
        // tip pair
        var tip = v.pts[v.pts.Count - 1];
        v.leaves.Add((tip, (-Vector3.up + f.right * 0.3f).normalized, f.n, 0.55f));
        return v;
    }

    /// <summary>Climbing vine winding up a vertical corner, swapping between the two faces.</summary>
    static Vine Climber(System.Random rng, Tier t, Face f1, Face f2, Vector3 corner, float y0, float y1)
    {
        var v = new Vine { pts = new List<Vector3>(), nrm = new List<Vector3>(), leaves = new List<(Vector3, Vector3, Vector3, float)>(), f = f1, kind = "climb", w0 = 0.14f, w1 = 0.07f };
        // directions along each face away from the corner
        Vector3 e1 = -f2.n, e2 = -f1.n;
        float ph = (float)rng.NextDouble() * 6.28f;
        int nodes = Mathf.Max(4, Mathf.CeilToInt((y1 - y0) / 0.7f) + 1);
        for (int i = 0; i < nodes; i++)
        {
            float k = i / (float)(nodes - 1);
            float y = Mathf.Lerp(y0, y1, k);
            float s = Mathf.Sin(y * 1.25f + ph) * 0.9f;
            Vector3 p; Vector3 nn;
            if (s < -0.15f) { p = corner + e1 * (-s * 0.75f) + f1.n * 0.1f; nn = f1.n; }
            else if (s > 0.15f) { p = corner + e2 * (s * 0.75f) + f2.n * 0.1f; nn = f2.n; }
            else { p = corner + (f1.n + f2.n) * 0.1f; nn = (f1.n + f2.n).normalized; }
            p.y = y;
            v.pts.Add(p); v.nrm.Add(nn);
        }
        for (int i = 1; i < v.pts.Count; i++)
        {
            float k = i / (float)(v.pts.Count - 1);
            int cnt = rng.NextDouble() < 0.3 ? 2 : 1;
            for (int c = 0; c < cnt; c++)
            {
                var nn = v.nrm[i];
                var tang = Vector3.Cross(Vector3.up, nn).normalized;
                float side = ((i + c) % 2 == 0) ? 1f : -1f;
                var dir = (Vector3.up * Mathf.Lerp(-0.3f, 0.5f, (float)rng.NextDouble()) + tang * side * 0.85f + nn * 0.3f).normalized;
                v.leaves.Add((v.pts[i], dir, nn, Mathf.Lerp(0.8f, 0.5f, k) * Mathf.Lerp(0.85f, 1.15f, (float)rng.NextDouble())));
            }
        }
        return v;
    }

    static float GroundBelow(Vector3 local)
    {
        RaycastHit h;
        var o = Temple.TransformPoint(local + Vector3.up * 2f);
        if (Physics.Raycast(o, Temple.TransformDirection(Vector3.down), out h, 40f, ~0, QueryTriggerInteraction.Ignore)) return Temple.InverseTransformPoint(h.point).y;
        return local.y - 10f;
    }

    public static string BuildVines()
    {
        CollectExclusions();
        var grp = Group("P3b_Vines");
        var rng = new System.Random(Seed);
        var cands = new List<Vine>();
        var log = new System.Text.StringBuilder();
        int skipped = 0, shortened = 0;

        // --- corner climbers: plinth, tier 1 and tier 2 corners (bottom first = higher priority)
        for (int ti = 0; ti <= 2; ti++)
        {
            var t = Tiers[ti];
            var corners = new[] { (Front, West, new Vector3(-t.X, 0, t.Z0)), (Front, East, new Vector3(t.X, 0, t.Z0)), (Back, West, new Vector3(-t.X, 0, t.Z1)), (Back, East, new Vector3(t.X, 0, t.Z1)) };
            foreach (var c in corners)
            {
                float yb = ti == 0 ? GroundBelow(c.Item3 + (c.Item1.n + c.Item2.n) * 0.6f + Vector3.up * t.top) : t.bottom;
                yb = Mathf.Max(yb, t.bottom) + 0.05f;
                float yt = Mathf.Lerp(yb + 1.5f, t.lip - 0.15f, ti == 0 ? 1f : Mathf.Lerp(0.65f, 1f, (float)rng.NextDouble()));
                if (yt - yb < 1.2f) continue;
                var v = Climber(rng, t, c.Item1, c.Item2, new Vector3(c.Item3.x, 0, c.Item3.z), yb, yt);
                v.priority = 10f - ti * 2f + (c.Item1.name == "Back" ? 1f : 0f);
                cands.Add(v);
            }
        }
        // --- hanging vines along every cornice / plinth edge
        float[] tierW = { 1.0f, 0.95f, 0.6f, 0.42f, 0.32f };
        for (int ti = 0; ti < Tiers.Length; ti++)
        {
            var t = Tiers[ti];
            foreach (var f in Faces)
            {
                var ur = URange(t, f);
                float faceW = f.name == "Back" ? 1.45f : f.name == "Front" ? 0.75f : 1.0f;
                for (float u = ur.x + 0.5f; u < ur.y - 0.5f; u += 0.85f)
                {
                    float uu = u + ((float)rng.NextDouble() - 0.5f) * 0.5f;
                    float corner = Mathf.Min(uu - ur.x, ur.y - uu);
                    float boost = 1f + 2.6f * Mathf.Exp(-corner / 3.5f);
                    float pAccept = Mathf.Clamp01(tierW[ti] * faceW * boost * 0.75f);
                    double roll = rng.NextDouble(), lr = rng.NextDouble();
                    if (roll > pAccept) continue;
                    float wallH = t.lip - t.bottom;
                    float len = wallH * Mathf.Lerp(0.22f, 0.85f, Mathf.Pow((float)lr, 0.7f)) * (corner < 4f ? 1.15f : 1f);
                    if (ti == 0)
                    {
                        float g = GroundBelow(f.P(uu, t.top, WallCoord(t, f), 0.8f));
                        len = Mathf.Min(len, t.lip - g - 0.35f);
                    }
                    else len = Mathf.Min(len, wallH - 0.3f);
                    if (len < 0.8f) continue;
                    // shorten until clear of the exclusions
                    Vine v = Hanging(rng, t, f, uu, len); bool ok = !Blocked(VineBounds(v)); bool cut = false;
                    while (!ok && len > 0.9f) { len *= 0.72f; cut = true; v = Hanging(rng, t, f, uu, len); ok = !Blocked(VineBounds(v)); }
                    if (!ok) { skipped++; continue; }
                    if (cut) shortened++;
                    v.priority = tierW[ti] * faceW * boost + (float)rng.NextDouble() * 0.5f;
                    cands.Add(v);
                }
            }
        }
        // climbers: drop the ones that hit an exclusion
        cands.RemoveAll(v => v.kind == "climb" && Blocked(VineBounds(v)) && (++skipped > 0));
        cands.Sort((a, b) => b.priority.CompareTo(a.priority));
        var bufs = new Dictionary<string, Buf>();
        foreach (var f in Faces) bufs[f.name] = new Buf(3);
        int used = 0, nHang = 0, nClimb = 0;
        var faceUsed = new Dictionary<string, int> { { "Front", 0 }, { "Back", 0 }, { "West", 0 }, { "East", 0 } };
        var taken = new List<Bounds>();
        foreach (var v in cands)
        {
            int cost = VineVerts(v);
            // per-face share of the budget so the back (highest weight) cannot eat it all
            if (used + cost > VineVertBudget || faceUsed[v.f.name] + cost > FaceShare(v.f.name)) continue;
            // keep hanging vines at least ~0.6 m apart on the same edge
            var vb = VineBounds(v); var probe = vb; probe.Expand(new Vector3(0.3f, -0.4f, 0.3f));
            bool crowd = false; foreach (var tb in taken) if (tb.Intersects(probe) && v.kind == "hang") { crowd = true; break; }
            if (crowd) continue;
            taken.Add(vb);
            var b = bufs[v.f.name];
            Ribbon(b, v.pts, v.nrm, v.w0, v.w1);
            foreach (var l in v.leaves) Leaf(b, rng, l.at, l.dir, l.face, l.len);
            used += cost; faceUsed[v.f.name] += cost; if (v.kind == "hang") nHang++; else nClimb++;
        }
        var mats = new[] { AssetDatabase.LoadAssetAtPath<Material>(StemMatPath), AssetDatabase.LoadAssetAtPath<Material>(LeafAMatPath), AssetDatabase.LoadAssetAtPath<Material>(LeafBMatPath) };
        int total = 0;
        foreach (var f in Faces)
        {
            if (bufs[f.name].v.Count == 0) continue;
            var m = SaveMesh(bufs[f.name].ToMesh("P3b_Vines_" + f.name, false), MeshDir + "/P3b_Vines_" + f.name + ".asset");
            var go = MeshObject(grp, "Vines_" + f.name, m, mats);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            total += m.vertexCount;
            log.Append(f.name + " " + m.vertexCount + " v; ");
        }
        EditorSceneManager.MarkSceneDirty(Temple.gameObject.scene);
        return "vines: " + nHang + " hanging + " + nClimb + " climbers, " + total + " verts (budget " + VineVertBudget + "), candidates " + cands.Count + ", shortened " + shortened + ", skipped " + skipped + ", exclusions " + exclusions.Count + "\n" + log;
    }

    // ================================================================== all + shots

    public static string BuildAll()
    {
        var a = BuildReliefs();
        CollectExclusions();
        var b = BuildBraziers();
        var c = BuildVines();
        return a + "\n" + b + "\n" + c;
    }

    public static string Shots(string prefix)
    {
        var r = new System.Text.StringBuilder();
        r.Append(P3aShots.Shoot(prefix + "_front", P3aShots.TL(-0.5f, 0, -24f, true), P3aShots.TL(0, 74f, 6f), 60f)).Append(';');
        r.Append(P3aShots.Shoot(prefix + "_34", P3aShots.TL(-30f, 0, -30f, true), P3aShots.TL(-6f, 74f, 10f), 60f)).Append(';');
        r.Append(P3aShots.Shoot(prefix + "_relief_close", P3aShots.TL(-15f, 76f, -9f), P3aShots.TL(-16.5f, 78.5f, 4f), 50f)).Append(';');
        r.Append(P3aShots.Shoot(prefix + "_vines_close", P3aShots.TL(-40f, 0, -12f, true), P3aShots.TL(-31f, 67.5f, 3f), 55f)).Append(';');
        r.Append(P3aShots.Shoot(prefix + "_wide", P3aShots.TL(-55f, 100f, -75f), P3aShots.TL(0, 76f, 25f), 55f)).Append(';');
        r.Append(P3aShots.Shoot(prefix + "_back", P3aShots.TL(18f, 112f, 92f), P3aShots.TL(0, 78f, 45f), 55f));
        return r.ToString();
    }

    [MenuItem("Tools/Reliquary/Temple/P3b Build All (reliefs, braziers, vines)")] static void MAll() => Debug.Log("[P3b] " + BuildAll());
    [MenuItem("Tools/Reliquary/Temple/P3b Build Reliefs")] static void MRel() => Debug.Log("[P3b] " + BuildReliefs());
    [MenuItem("Tools/Reliquary/Temple/P3b Build Braziers + Moss")] static void MBra() { CollectExclusions(); Debug.Log("[P3b] " + BuildBraziers()); }
    [MenuItem("Tools/Reliquary/Temple/P3b Build Vines")] static void MVin() => Debug.Log("[P3b] " + BuildVines());
}
#endif
