#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// P1 (MASTER_PLAN_1109): the orb platform in front of the temple, rebuilt as scene root "P1_Platform".
/// Low-poly boxes in the altar frame (centre = old N1 altar centre, yaw 30.7 = temple yaw):
///  - raised dais (top H) with two plinth tiers, low mossy block wall, posts at corners and openings;
///  - wide shallow WEST stair + paved landing that meets the circular market plaza (clipped to its arc);
///  - NORTH slab path to the temple front stair; two EAST flights that continue the House_18 stone steps;
///  - engraved rune floor (square band, diamond, glyph ring, centre disc, radial lines) from the rune library;
///  - three pedestals with diamond sockets = the OrbAltar sockets (OrbSocket_1..3, crystal = diamonds[i]).
/// N1_OrbAltar is kept as a disabled archive. P6 conduit segments inside the platform are re-seated on the new top.
/// Rebuild-safe: Tools/Reliquary/Hub/P1 Build Platform replaces only P1_Platform and its own mesh assets.
/// README: Assets/_Game/Art/Hub/Platform/README.md
/// </summary>
public static class PlatformP1
{
    public const string RootName = "P1_Platform";
    public const string Dir = "Assets/_Game/Art/Hub/Platform";
    public static readonly Vector3 Centre = new Vector3(130.977f, 0f, 347.202f);
    public const float Yaw = 30.7f;
    public const float H = 62.75f;      // dais top
    public const float S = 7.1f;        // dais half size
    public const float Bottom = 59.4f;  // buried bottom of every box
    public const float PlazaTop = 61.5f;
    public static readonly Vector3 PlazaCentreWorld = new Vector3(103f, 0f, 349f);
    public const float PlazaRadius = 16.5f;

    // openings / features (altar-local)
    const float WZ0 = -5.5f, WZ1 = 0.5f;            // west stair z range
    const float NX0 = -4.5f, NX1 = 0.5f;            // north path x range (temple axis x = -2)
    const float PathEnd = 10.1f;                    // temple front stair starts at z = 10
    const float PathTop = H + 0.06f;                // terrain reaches 62.77 under the path
    static readonly float[] EastZ = { -6.6f, -4.6f, 0.06f, 2.06f }; // two flights matching House_18 steps
    const float EastTop = 7.565f, EastRun = 0.47f, EastRise = 0.17f; // House_18 pitch, step_0 at x 10.855
    const int WestRisers = 8; const float WestRun = 0.5f;
    public static readonly Vector2[] Pedestals = { new Vector2(4.33f, 2.5f), new Vector2(-4.33f, 2.5f), new Vector2(0f, -5f) };

    public static Quaternion Rot => Quaternion.Euler(0f, Yaw, 0f);
    public static Vector3 ToWorld(Vector3 l) => Centre + Rot * l;
    public static Vector3 ToLocal(Vector3 w) { var l = Quaternion.Inverse(Rot) * (w - Centre); l.y = w.y; return l; }

    // ------------------------------------------------------------------ mesh accumulation
    class MB
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nor, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            n.Add(nor); n.Add(nor); n.Add(nor); n.Add(nor);
            uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nor) => Quad(a, b, c, d, nor, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
    }

    /// <summary>Box without a bottom face (20 verts). m maps the unit box space; min/max in that space.</summary>
    static void Box(MB mb, Matrix4x4 m, Vector3 a, Vector3 b)
    {
        Vector3 P(float x, float y, float z) => m.MultiplyPoint3x4(new Vector3(x, y, z));
        Vector3 N(Vector3 d) => m.MultiplyVector(d).normalized;
        // top (+y)
        mb.Quad(P(a.x, b.y, a.z), P(a.x, b.y, b.z), P(b.x, b.y, b.z), P(b.x, b.y, a.z), N(Vector3.up));
        // -z
        mb.Quad(P(a.x, a.y, a.z), P(a.x, b.y, a.z), P(b.x, b.y, a.z), P(b.x, a.y, a.z), N(Vector3.back));
        // +z
        mb.Quad(P(b.x, a.y, b.z), P(b.x, b.y, b.z), P(a.x, b.y, b.z), P(a.x, a.y, b.z), N(Vector3.forward));
        // -x
        mb.Quad(P(a.x, a.y, b.z), P(a.x, b.y, b.z), P(a.x, b.y, a.z), P(a.x, a.y, a.z), N(Vector3.left));
        // +x
        mb.Quad(P(b.x, a.y, a.z), P(b.x, b.y, a.z), P(b.x, b.y, b.z), P(b.x, a.y, b.z), N(Vector3.right));
    }

    static readonly List<(Vector3 c, Vector3 s)> sCols = new List<(Vector3, Vector3)>();
    static void Box(MB mb, float x0, float y0, float z0, float x1, float y1, float z1, bool collide = true)
    {
        var a = new Vector3(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Min(z0, z1));
        var b = new Vector3(Mathf.Max(x0, x1), Mathf.Max(y0, y1), Mathf.Max(z0, z1));
        Box(mb, Matrix4x4.identity, a, b);
        if (collide) sCols.Add(((a + b) * 0.5f, b - a));
    }

    // glyph quad from the rune atlas (same crop as RuneMeshBuilder.AddGlyphQuad); front side = Cross(up, right)
    static void Glyph(MB mb, RuneLibrary lib, int id, Vector3 c, Vector3 right, Vector3 up, float glyphH)
    {
        float sw = lib.strokeWidthUnits;
        float w = glyphH * (4f + sw * 2f) / 6f, h = glyphH * (6f + sw * 2f) / 6f;
        var r = lib.Get(id).uv;
        float unitsU = (4f + sw * 2f) * (33f / 256f), unitsV = (6f + sw * 2f) * (33f / 256f);
        float u0 = r.x + r.width * (0.5f - unitsU * 0.5f), u1 = r.x + r.width * (0.5f + unitsU * 0.5f);
        float v0 = r.y + r.height * (0.5f - unitsV * 0.5f), v1 = r.y + r.height * (0.5f + unitsV * 0.5f);
        Vector3 hr = right.normalized * w * 0.5f, hu = up.normalized * h * 0.5f;
        mb.Quad(c - hr - hu, c - hr + hu, c + hr + hu, c + hr - hu, Vector3.Cross(up, right).normalized,
            new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
    }

    static float CellW(RuneLibrary lib, float glyphH) => glyphH * (4f + lib.strokeWidthUnits * 2f) / 6f;

    /// <summary>Straight band of glyphs on the floor from a to b (y = height), glyph up = 'up'.</summary>
    static void FloorBand(MB mb, RuneLibrary lib, RuneSequence.Registry reg, string key, Vector2 a, Vector2 b, float y, Vector2 up, float glyphH, float pitch)
    {
        var d = b - a; float len = d.magnitude; int count = Mathf.Max(1, Mathf.FloorToInt(len / pitch));
        var ids = RuneSequence.Band(count, lib.Count, RuneSequence.SeedFrom("P1/" + key), reg);
        var dir = d / len;
        for (int i = 0; i < count; i++)
        {
            var p = a + dir * (len * 0.5f + (i - (count - 1) * 0.5f) * pitch);
            Glyph(mb, lib, ids[i], new Vector3(p.x, y, p.y), new Vector3(dir.x, 0, dir.y), new Vector3(up.x, 0, up.y), glyphH);
        }
    }

    static void FloorLine(MB mb, Vector2 a, Vector2 b, float width, float y)
    {
        var d = (b - a).normalized; var p = new Vector2(-d.y, d.x) * width * 0.5f;
        Vector3 V(Vector2 q) => new Vector3(q.x, y, q.y);
        // winding: front face up
        mb.Quad(V(a - p), V(b - p), V(b + p), V(a + p), Vector3.up);
        FixUp(mb);
    }

    static void FloorRing(MB mb, float r, float width, float y, int segs)
    {
        for (int i = 0; i < segs; i++)
        {
            float a0 = Mathf.PI * 2f * i / segs, a1 = Mathf.PI * 2f * (i + 1) / segs;
            Vector3 P(float a, float rr) => new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr);
            mb.Quad(P(a0, r - width * .5f), P(a0, r + width * .5f), P(a1, r + width * .5f), P(a1, r - width * .5f), Vector3.up);
            FixUp(mb);
        }
    }

    static void FloorDisc(MB mb, float r, float y, int segs)
    {
        int c = mb.v.Count; mb.v.Add(new Vector3(0, y, 0)); mb.n.Add(Vector3.up); mb.uv.Add(new Vector2(.5f, .5f));
        for (int i = 0; i <= segs; i++)
        {
            float a = Mathf.PI * 2f * i / segs;
            mb.v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); mb.n.Add(Vector3.up); mb.uv.Add(Vector2.zero);
        }
        for (int i = 0; i < segs; i++) { mb.t.Add(c); mb.t.Add(c + 2 + i); mb.t.Add(c + 1 + i); }
    }

    /// <summary>Makes the last quad face +y whatever order its corners came in.</summary>
    static void FixUp(MB mb)
    {
        int k = mb.t.Count - 6;
        var a = mb.v[mb.t[k]]; var b = mb.v[mb.t[k + 1]]; var c = mb.v[mb.t[k + 2]];
        if (Vector3.Cross(b - a, c - a).y > 0f) return; // Cross(b-a, c-a) is the front normal in Unity
        int t1 = mb.t[k + 1]; mb.t[k + 1] = mb.t[k + 2]; mb.t[k + 2] = t1;
        t1 = mb.t[k + 4]; mb.t[k + 4] = mb.t[k + 5]; mb.t[k + 5] = t1;
    }

    // ------------------------------------------------------------------ assets
    static Material StoneMat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/" + name + ".mat");

    static Material CopyMat(string src, string name)
    {
        string dst = Dir + "/" + name + ".mat";
        if (!File.Exists(dst)) AssetDatabase.CopyAsset(src, dst);
        return AssetDatabase.LoadAssetAtPath<Material>(dst);
    }

    static UnityEngine.Mesh SaveMesh(string name, MB mb)
    {
        string path = Dir + "/Meshes/P1_" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        bool create = mesh == null;
        if (create) mesh = new UnityEngine.Mesh();
        mesh.Clear();
        mesh.name = "P1_" + name;
        if (mb.v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(mb.v); mesh.SetNormals(mb.n); mesh.SetUVs(0, mb.uv); mesh.SetTriangles(mb.t, 0);
        mesh.RecalculateBounds();
        if (create) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static readonly Dictionary<string, int> sCounts = new Dictionary<string, int>();
    static GameObject Part(Transform parent, string name, MB mb, Material mat, string group)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(name, mb);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        sCounts.TryGetValue(group, out int c); sCounts[group] = c + mb.v.Count;
        return go;
    }

    static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Game/Art/Hub", "Platform");
        if (!AssetDatabase.IsValidFolder(Dir + "/Meshes")) AssetDatabase.CreateFolder(Dir, "Meshes");
    }

    // ------------------------------------------------------------------ geometry helpers
    /// <summary>x where the plaza's east arc crosses local z (plaza is west of the dais).</summary>
    public static float PlazaArcX(float z)
    {
        var c = ToLocal(PlazaCentreWorld);
        float dz = z - c.z; float s = PlazaRadius * PlazaRadius - dz * dz;
        return s <= 0f ? c.x : c.x + Mathf.Sqrt(s);
    }

    static List<Vector2> Subtract(float a, float b, params float[] cuts)
    {
        var res = new List<Vector2> { new Vector2(a, b) };
        for (int k = 0; k + 1 < cuts.Length; k += 2)
        {
            var next = new List<Vector2>();
            foreach (var r in res)
            {
                if (cuts[k + 1] <= r.x || cuts[k] >= r.y) { next.Add(r); continue; }
                if (cuts[k] > r.x) next.Add(new Vector2(r.x, cuts[k]));
                if (cuts[k + 1] < r.y) next.Add(new Vector2(cuts[k + 1], r.y));
            }
            res = next;
        }
        res.RemoveAll(r => r.y - r.x < 0.05f);
        return res;
    }

    /// <summary>One plinth tier ring between half sizes hi..ho, top y, with the stair/path openings cut out.</summary>
    static void Tier(MB mb, float hi, float ho, float top)
    {
        foreach (var r in Subtract(-ho, ho, NX0, NX1)) Box(mb, r.x, Bottom, hi, r.y, top, ho);      // north
        Box(mb, -ho, Bottom, -ho, ho, top, -hi);                                                         // south
        foreach (var r in Subtract(-hi, hi, WZ0 - 0.4f, WZ1 + 0.4f)) Box(mb, -ho, Bottom, r.x, -hi, top, r.y); // west
        foreach (var r in Subtract(-hi, hi, EastZ[0], EastZ[1], EastZ[2], EastZ[3])) Box(mb, hi, Bottom, r.x, ho, top, r.y); // east
    }

    static void WallRun(MB mb, bool alongX, float fixedA, float fixedB, float from, float to, string key)
    {
        float len = to - from; if (len < 0.35f) return;
        int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.25f));
        float gap = 0.05f, bl = (len - gap * (n - 1)) / n;
        var rng = new System.Random(RuneSequence.SeedFrom("P1/wall/" + key));
        for (int i = 0; i < n; i++)
        {
            float s0 = from + i * (bl + gap), s1 = s0 + bl;
            float top = H + 0.52f + (float)(rng.NextDouble() - 0.5) * 0.08f;
            if (alongX) Box(mb, s0, H - 0.05f, fixedA, s1, top, fixedB);
            else Box(mb, fixedA, H - 0.05f, s0, fixedB, top, s1);
        }
    }

    static void Post(MB mb, float x, float z)
    {
        Box(mb, x - 0.35f, H - 0.05f, z - 0.35f, x + 0.35f, H + 0.85f, z + 0.35f);
        Box(mb, x - 0.43f, H + 0.85f, z - 0.43f, x + 0.43f, H + 0.99f, z + 0.43f);
    }

    // ------------------------------------------------------------------ build
    [MenuItem("Tools/Reliquary/Hub/P1 Build Platform")]
    public static void Build()
    {
        var existing = GameObject.Find(RootName);
        if (existing && existing.transform.Find("_Archive_A2"))
        {
            Debug.LogWarning("P1 Build refused: P1_Platform carries the A2 forecourt (see Art/Hub/Platform/A2/README.md). Rebuilding would destroy the sockets, P7 wiring and the A2 layout.");
            return;
        }
        var lib =AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset");
        if (!lib) throw new System.Exception("RuneLibrary.asset missing");
        EnsureFolders();
        var matGlyph = CopyMat("Assets/_Game/Art/Hub/Runes/RuneAtlasGlow.mat", "P1_RuneGlyph");
        var matLine = CopyMat("Assets/_Game/Art/Hub/N1/N1_Rune.mat", "P1_RuneLine");
        var matCrystal = CopyMat("Assets/_Game/Art/Hub/N1/N1_Crystal.mat", "P1_Crystal");
        // dormant look: glyphs dark until the altar drives _Glow; carved lines read as grey grooves, not black holes
        matGlyph.SetFloat("_Glow", 0f); EditorUtility.SetDirty(matGlyph);
        matLine.SetColor("_BaseColor", new Color(0.20f, 0.23f, 0.22f)); EditorUtility.SetDirty(matLine);
        sCounts.Clear(); sCols.Clear();

        var old = GameObject.Find(RootName);
        if (old) Object.DestroyImmediate(old);

        // archive N1 (never delete)
        var n1 = GameObject.Find("N1_OrbAltar");
        if (n1) { var a = n1.GetComponent<OrbAltar>(); if (a) a.EmptyAll(); n1.SetActive(false); }

        var root = new GameObject(RootName).transform;
        root.SetPositionAndRotation(Centre, Rot);
        var reg = new RuneSequence.Registry();

        // ---- dais + plinth tiers
        var dais = new MB();
        Box(dais, -S, Bottom, -S, S, H, S);
        var plinth = new MB();
        Tier(plinth, S, S + 0.5f, H - 0.3f);
        Tier(plinth, S + 0.5f, S + 1.0f, H - 0.6f);

        // ---- west stair to the plaza + cheeks + landing
        var stair = new MB(); var cheeks = new MB(); var landing = new MB();
        float rise = (H - PlazaTop) / WestRisers;
        for (int k = 1; k < WestRisers; k++)
            Box(stair, -(S + (k - 1) * WestRun), Bottom, WZ0, -(S + k * WestRun), H - k * rise, WZ1);
        float stairEnd = S + (WestRisers - 1) * WestRun;
        float half = (stairEnd - S) * 0.5f;
        foreach (var z in new[] { new Vector2(WZ0 - 0.4f, WZ0), new Vector2(WZ1, WZ1 + 0.4f) })
        {
            Box(cheeks, -S, Bottom, z.x, -(S + half), H + 0.2f, z.y);
            Box(cheeks, -(S + half), Bottom, z.x, -stairEnd, H - 4 * rise + 0.2f, z.y);
        }
        {
            float z0 = WZ0 - 0.4f, z1 = WZ1 + 0.4f; int strips = 7; float sw = (z1 - z0) / strips;
            for (int i = 0; i < strips; i++)
            {
                float a = z0 + i * sw, b = a + sw;
                float arc = Mathf.Min(PlazaArcX(a), PlazaArcX(b)) - 0.3f; // run 0.3 m onto the plaza
                if (-stairEnd - arc < 0.3f) continue;
                Box(landing, -stairEnd + 0.01f, 60.6f, a + 0.02f, arc, PlazaTop + 0.02f, b - 0.02f, false);
                sCols.Add((new Vector3((-stairEnd + arc) * 0.5f, (60.6f + PlazaTop + 0.02f) * 0.5f, (a + b) * 0.5f), new Vector3(-stairEnd - arc, PlazaTop + 0.02f - 60.6f, sw)));
            }
        }

        // ---- north slab path to the temple stair
        var path = new MB();
        {
            float zm = (S + PathEnd) * 0.5f, xm = (NX0 + NX1) * 0.5f;
            foreach (var zr in new[] { new Vector2(S, zm), new Vector2(zm, PathEnd) })
                foreach (var xr in new[] { new Vector2(NX0, xm), new Vector2(xm, NX1) })
                    Box(path, xr.x + 0.02f, 61.8f, zr.x + 0.02f, xr.y - 0.02f, PathTop, zr.y - 0.02f, false);
            sCols.Add((new Vector3(xm, (61.8f + PathTop) * 0.5f, (S + PathEnd) * 0.5f), new Vector3(NX1 - NX0, PathTop - 61.8f, PathEnd - S)));
        }

        // ---- east flights continuing House_18 steps
        var east = new MB();
        for (int f = 0; f < 2; f++)
        {
            float z0 = EastZ[f * 2], z1 = EastZ[f * 2 + 1];
            Box(east, S - 0.02f, Bottom, z0, EastTop, H, z1);
            for (int k = 0; k < 7; k++)
                Box(east, EastTop + k * EastRun, Bottom, z0, EastTop + (k + 1) * EastRun, H - 0.14f - k * EastRise, z1);
        }

        // ---- wall + posts
        var wall = new MB(); var posts = new MB();
        float wi = S - 0.45f;
        float pc = S - 0.3f; // post centre line
        Post(posts, -pc, -pc); Post(posts, pc, -pc); Post(posts, -pc, pc); Post(posts, pc, pc);
        Post(posts, -pc, WZ0 - 0.35f); Post(posts, -pc, WZ1 + 0.35f);
        Post(posts, NX0 - 0.35f, pc); Post(posts, NX1 + 0.35f, pc);
        float e = S - 0.65f;
        WallRun(wall, true, -S, -wi, -e, e, "S");
        WallRun(wall, true, wi, S, -e, NX0 - 0.7f, "N0"); WallRun(wall, true, wi, S, NX1 + 0.7f, e, "N1");
        WallRun(wall, false, -S, -wi, WZ1 + 0.7f, e, "W1");
        WallRun(wall, false, -S, -wi, -e, WZ0 - 0.7f, "W0");
        WallRun(wall, false, wi, S, EastZ[1], EastZ[2], "E0"); WallRun(wall, false, wi, S, EastZ[3], e, "E1");

        // ---- rune floor
        var lines = new MB(); var glyphs = new MB(); var beamsMB = new MB(); var stairGlyphs = new MB();
        float yl = H + 0.006f, yg = H + 0.012f;
        float R = 6.2f;
        // outer square band between two lines
        foreach (float rr in new[] { R - 0.3f, R + 0.3f })
        {
            FloorLine(lines, new Vector2(-rr, -rr), new Vector2(rr, -rr), 0.05f, yl); FloorLine(lines, new Vector2(rr, -rr), new Vector2(rr, rr), 0.05f, yl);
            FloorLine(lines, new Vector2(rr, rr), new Vector2(-rr, rr), 0.05f, yl); FloorLine(lines, new Vector2(-rr, rr), new Vector2(-rr, -rr), 0.05f, yl);
        }
        float bh = 0.4f, bp = CellW(lib, bh) + 0.1f, bl2 = R - 0.45f;
        FloorBand(glyphs, lib, reg, "square/N", new Vector2(-bl2, R), new Vector2(bl2, R), yg, Vector2.up, bh, bp);
        FloorBand(glyphs, lib, reg, "square/E", new Vector2(R, bl2), new Vector2(R, -bl2), yg, Vector2.right, bh, bp);
        FloorBand(glyphs, lib, reg, "square/S", new Vector2(bl2, -R), new Vector2(-bl2, -R), yg, Vector2.down, bh, bp);
        FloorBand(glyphs, lib, reg, "square/W", new Vector2(-R, -bl2), new Vector2(-R, bl2), yg, Vector2.left, bh, bp);
        // corner diamonds of the band: small glowing squares
        foreach (var c in new[] { new Vector2(R, R), new Vector2(-R, R), new Vector2(R, -R), new Vector2(-R, -R) })
        {
            FloorLine(lines, c + new Vector2(-0.22f, 0), c + new Vector2(0.22f, 0), 0.3f, yl);
        }
        // diamond inlay
        float D = 4.0f;
        var dc = new[] { new Vector2(D, 0), new Vector2(0, D), new Vector2(-D, 0), new Vector2(0, -D) };
        for (int i = 0; i < 4; i++)
        {
            var a = dc[i]; var b = dc[(i + 1) % 4];
            FloorLine(lines, a, b, 0.07f, yl);
            var mid = (a + b) * 0.5f; var inward = -mid.normalized;
            var a2 = a + inward * 0.32f + (b - a).normalized * 0.5f; var b2 = b + inward * 0.32f - (b - a).normalized * 0.5f;
            FloorBand(glyphs, lib, reg, "diamond/" + i, b2, a2, yg, -inward, 0.3f, CellW(lib, 0.3f) + 0.09f);
        }
        // glyph ring + ring lines + centre disc
        FloorRing(lines, 2.15f, 0.05f, yl, 40); FloorRing(lines, 2.85f, 0.05f, yl, 40); FloorRing(lines, 1.45f, 0.06f, yl, 32);
        FloorDisc(lines, 1.2f, yl, 28);
        {
            float rr = 2.5f, gh = 0.34f; int count = Mathf.FloorToInt(2f * Mathf.PI * rr / (CellW(lib, gh) + 0.08f));
            var ids = RuneSequence.Band(count, lib.Count, RuneSequence.SeedFrom("P1/ring"), reg);
            for (int i = 0; i < count; i++)
            {
                float a = 2f * Mathf.PI * i / count; var up = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Glyph(glyphs, lib, ids[i], up * rr + Vector3.up * yg, new Vector3(up.z, 0, -up.x), up, gh);
            }
        }
        // radial beams centre -> pedestals
        foreach (var p in Pedestals) FloorLine(beamsMB, p.normalized * 1.5f, p - p.normalized * 0.75f, 0.09f, yl + 0.002f);

        // riser glyphs on the west stair (face -x, read from the plaza)
        for (int k = 1; k <= WestRisers; k++)
        {
            float x = -(S + (k - 1) * WestRun) - 0.012f; float y0 = H - k * rise, y1 = y0 + rise;
            if (k == WestRisers) y0 = PlazaTop + 0.02f;
            float gh = Mathf.Min(0.1f, (y1 - y0) * 0.75f), pitch = CellW(lib, gh) + 0.1f;
            int count = Mathf.FloorToInt((WZ1 - WZ0 - 0.3f) / pitch);
            var ids = RuneSequence.Band(count, lib.Count, RuneSequence.SeedFrom("P1/riser/" + k), reg);
            for (int i = 0; i < count; i++)
            {
                float z = (WZ0 + WZ1) * 0.5f - (i - (count - 1) * 0.5f) * pitch;
                Glyph(stairGlyphs, lib, ids[i], new Vector3(x, (y0 + y1) * 0.5f, z), Vector3.back, Vector3.up, gh);
            }
        }

        var shell = new GameObject("Shell").transform; shell.SetParent(root, false);
        Part(shell, "Dais", dais, StoneMat("Hub_StoneLimestone"), "stone");
        Part(shell, "Plinth", plinth, StoneMat("Hub_StoneCarved"), "stone");
        Part(shell, "West_Stair", stair, StoneMat("Hub_StoneLimestone"), "stone");
        Part(shell, "West_Cheeks", cheeks, StoneMat("Hub_StoneCarved"), "stone");
        Part(shell, "Plaza_Landing", landing, StoneMat("Hub_StonePath"), "stone");
        Part(shell, "Temple_Path", path, StoneMat("Hub_StonePath"), "stone");
        Part(shell, "East_Flights", east, StoneMat("Hub_StoneLimestone"), "stone");
        Part(shell, "Border_Wall", wall, StoneMat("Hub_StoneMoss"), "stone");
        Part(shell, "Posts", posts, StoneMat("Hub_StoneCarved"), "stone");

        var runeRoot = new GameObject("RuneFloor").transform; runeRoot.SetParent(root, false);
        var rLines = Part(runeRoot, "Rune_Lines", lines, matLine, "rune").GetComponent<Renderer>();
        var rGlyphs = Part(runeRoot, "Rune_Glyphs", glyphs, matGlyph, "rune").GetComponent<Renderer>();
        var rStair = Part(runeRoot, "Stair_Glyphs", stairGlyphs, matGlyph, "rune").GetComponent<Renderer>();
        var rBeams = Part(runeRoot, "Radial_Beams", beamsMB, matLine, "rune").GetComponent<Renderer>();

        // ---- pedestals / sockets
        var diamonds = new GameObject[3]; var beams = new List<Renderer> { rBeams };
        for (int i = 0; i < 3; i++)
        {
            var p = Pedestals[i];
            var sock = new GameObject("OrbSocket_" + (i + 1)).transform; sock.SetParent(root, false);
            sock.localPosition = new Vector3(p.x, H, p.y);
            var ped = new MB();
            Box(ped, Matrix4x4.identity, new Vector3(-0.8f, -0.05f, -0.8f), new Vector3(0.8f, 0.2f, 0.8f));
            Box(ped, Matrix4x4.identity, new Vector3(-0.62f, 0.2f, -0.62f), new Vector3(0.62f, 0.4f, 0.62f));
            Box(ped, Matrix4x4.identity, new Vector3(-0.4f, 0.4f, -0.4f), new Vector3(0.4f, 2.1f, 0.4f));
            Box(ped, Matrix4x4.identity, new Vector3(-0.56f, 2.1f, -0.56f), new Vector3(0.56f, 2.3f, 0.56f));
            Box(ped, Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0, 45, 0), Vector3.one), new Vector3(-0.42f, 2.3f, -0.42f), new Vector3(0.42f, 2.55f, 0.42f));
            Part(sock, "Pedestal_" + (i + 1), ped, StoneMat("Hub_StoneCarved"), "stone");
            var pg = new MB();
            int f = 0;
            foreach (var dir in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left })
            {
                var ids = RuneSequence.Band(6, lib.Count, RuneSequence.SeedFrom("P1/pedestal/" + i + "/" + f++), reg);
                var right = Vector3.Cross(dir, Vector3.up); // front normal Cross(up, right) = dir
                for (int g = 0; g < 6; g++)
                    Glyph(pg, lib, ids[g], dir * 0.412f + Vector3.up * (1.90f - g * 0.26f), right, Vector3.up, 0.19f);
            }
            beams.Add(Part(sock, "Pedestal_Glyphs_" + (i + 1), pg, matGlyph, "rune").GetComponent<Renderer>());
            // crystal (octahedron, flat shaded)
            var cr = new MB();
            Vector3 top = new Vector3(0, 0.36f, 0), bot = new Vector3(0, -0.30f, 0);
            var ring = new[] { new Vector3(0.24f, 0, 0), new Vector3(0, 0, 0.24f), new Vector3(-0.24f, 0, 0), new Vector3(0, 0, -0.24f) };
            for (int k = 0; k < 4; k++)
            {
                var a = ring[k]; var b = ring[(k + 1) % 4];
                foreach (var tip in new[] { top, bot })
                {
                    int bi = cr.v.Count; var nor = Vector3.Cross(b - a, tip - a).normalized; if (Vector3.Dot(nor, (a + b + tip)) < 0) nor = -nor;
                    cr.v.Add(a); cr.v.Add(tip); cr.v.Add(b); cr.n.Add(nor); cr.n.Add(nor); cr.n.Add(nor); cr.uv.Add(Vector2.zero); cr.uv.Add(Vector2.zero); cr.uv.Add(Vector2.zero);
                    var cross = Vector3.Cross(tip - a, b - a);
                    if (Vector3.Dot(cross, nor) > 0) { cr.t.Add(bi); cr.t.Add(bi + 1); cr.t.Add(bi + 2); } else { cr.t.Add(bi); cr.t.Add(bi + 2); cr.t.Add(bi + 1); }
                }
            }
            var crystal = Part(sock, "Crystal_" + (i + 1), cr, matCrystal, "crystal");
            crystal.transform.localPosition = new Vector3(0, 2.93f, 0);
            crystal.SetActive(false);
            diamonds[i] = crystal;
            var trig = sock.gameObject.AddComponent<SphereCollider>(); trig.isTrigger = true; trig.radius = 1.25f; trig.center = new Vector3(0, 2.0f, 0);
            var bc = sock.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 1.25f, 0); bc.size = new Vector3(1.2f, 2.6f, 1.2f);
        }

        // ---- colliders
        var colGo = new GameObject("Colliders"); colGo.transform.SetParent(root, false);
        foreach (var c in sCols) { var bc = colGo.AddComponent<BoxCollider>(); bc.center = c.c; bc.size = c.s; }

        // ---- altar
        var altar = root.gameObject.AddComponent<OrbAltar>();
        altar.diamonds = diamonds;
        altar.runes = new[] { rLines, rGlyphs, rStair };
        altar.beams = beams.ToArray();

        // ---- P6 hook-up + conduit re-seat
        var p6 = Object.FindAnyObjectByType<TempleAwakeningP6>();
        if (p6) { p6.altar = altar; EditorUtility.SetDirty(p6); if (p6.enabled) { p6.enabled = false; p6.enabled = true; } }
        ReseatConduit();

        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Debug.Log("[P1] built " + RootName + ": stone " + Count("stone") + " v, runes " + Count("rune") + " v, crystals " + Count("crystal") + " v, colliders " + sCols.Count);
    }

    public static int Count(string group) { sCounts.TryGetValue(group, out int c); return c; }

    /// <summary>P6 conduit segments: vertices over the dais / temple path are lifted onto the new top, from the N4 source meshes.</summary>
    public static void ReseatConduit()
    {
        for (int i = 0; i < 12; i++)
        {
            var src = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>("Assets/_Game/Art/Hub/N4/Conduit_" + i + ".asset");
            var dst = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>("Assets/_Game/Art/Hub/Awakening/Meshes/P6_Conduit_" + i + ".asset");
            if (!src || !dst || src.vertexCount != dst.vertexCount) continue;
            var s = src.vertices; var v = dst.vertices; bool changed = false;
            for (int k = 0; k < s.Length; k++)
            {
                var l = ToLocal(s[k]); // P6 conduit objects sit at identity: mesh space = world
                bool onDais = Mathf.Abs(l.x) <= S && Mathf.Abs(l.z) <= S;
                bool onPath = l.x >= NX0 && l.x <= NX1 && l.z > S && l.z <= PathEnd - 0.05f;
                if (!onDais && !onPath) continue;
                float top = onDais ? H : PathTop;
                float baseY = float.MaxValue;
                for (int j = 0; j < s.Length; j++) { if (Mathf.Abs(ToLocal(s[j]).z - l.z) < 0.2f) baseY = Mathf.Min(baseY, s[j].y); }
                v[k] = new Vector3(s[k].x, top + 0.02f + (s[k].y - baseY), s[k].z);
                changed = true;
            }
            if (!changed) continue;
            dst.vertices = v;
            dst.RecalculateBounds();
            EditorUtility.SetDirty(dst);
        }
    }
}
#endif
