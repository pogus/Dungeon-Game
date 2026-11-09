#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu Tools/Reliquary/Runes. Imports RuneAtlas_index.json (written by Source~/make_runes.py) into
/// RuneLibrary.asset, sets the atlas import settings, makes the glow materials, self-tests the seeded
/// assignment rules and bakes sample meshes (a band, a 4x4 square, an extruded portal ring).
/// </summary>
public static class RuneLibraryTools
{
    public const string Dir = "Assets/_Game/Art/Hub/Runes";
    public const string AtlasPath = Dir + "/RuneAtlas.png";
    public const string IndexPath = Dir + "/RuneAtlas_index.json";
    public const string LibraryPath = Dir + "/RuneLibrary.asset";
    const string MeshDir = Dir + "/Meshes";

    [System.Serializable] class JGlyph { public int id; public string name; public float[] uv; public string[] strokes; }
    [System.Serializable] class JIndex { public int size; public int cell; public float strokePx; public float unitPx; public JGlyph[] glyphs; }

    [MenuItem("Tools/Reliquary/Runes/Import Rune Library")]
    public static RuneLibrary Import()
    {
        var imp = AssetImporter.GetAtPath(AtlasPath) as TextureImporter;
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Default;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = true;
            imp.sRGBTexture = true;
            imp.mipmapEnabled = true;
            imp.mipmapFilter = TextureImporterMipFilter.KaiserFilter; // keeps thin strokes readable far away
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 4;
            imp.maxTextureSize = 2048;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }
        var json = JsonUtility.FromJson<JIndex>(File.ReadAllText(IndexPath));
        var lib = AssetDatabase.LoadAssetAtPath<RuneLibrary>(LibraryPath);
        if (lib == null) { lib = ScriptableObject.CreateInstance<RuneLibrary>(); AssetDatabase.CreateAsset(lib, LibraryPath); }
        lib.atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
        lib.strokeWidthUnits = json.strokePx / json.unitPx;
        lib.dotRadiusUnits = json.strokePx * 0.85f / json.unitPx;
        lib.glyphs.Clear();
        foreach (var g in json.glyphs)
            lib.glyphs.Add(new RuneLibrary.Glyph { id = g.id, name = g.name, uv = new Rect(g.uv[0], g.uv[1], g.uv[2], g.uv[3]), strokes = g.strokes });
        EditorUtility.SetDirty(lib);
        MakeMaterial(Dir + "/RuneAtlasGlow.mat", lib.atlas, false);
        MakeMaterial(Dir + "/RuneSolidGlow.mat", null, true);
        AssetDatabase.SaveAssets();
        Debug.Log("[Runes] imported " + lib.glyphs.Count + " glyphs into " + LibraryPath);
        return lib;
    }

    static void MakeMaterial(string path, Texture2D tex, bool solid)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find("Reliquary/RuneAtlasGlow");
        if (sh == null) { Debug.LogError("[Runes] shader Reliquary/RuneAtlasGlow not found"); return; }
        if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = sh;
        mat.SetTexture("_BaseMap", tex);
        mat.SetFloat("_Solid", solid ? 1f : 0f);
        EditorUtility.SetDirty(mat);
    }

    [MenuItem("Tools/Reliquary/Runes/Self-test Sequences")]
    public static bool SelfTest()
    {
        int n = Load()?.Count ?? 64, fails = 0, bands = 0, grids = 0, crossBandPairRepeats = 0;
        var reg = new RuneSequence.Registry();
        var allPairs = new Dictionary<int, int>();
        foreach (int len in new[] { 8, 16, 24, 32, 48, 64, 96 })
            for (int k = 0; k < 6; k++)
            {
                var s = RuneSequence.Band(len, n, RuneSequence.SeedFrom("test/band/" + len + "/" + k), reg);
                bands++;
                if (!RuneSequence.ValidateBand(s, out var why)) { fails++; Debug.LogError("[Runes] band " + len + "/" + k + ": " + why); }
                for (int i = 1; i < s.Length; i++)
                {
                    int key = s[i - 1] * 4096 + s[i];
                    allPairs.TryGetValue(key, out int c); if (c > 0) crossBandPairRepeats++; allPairs[key] = c + 1;
                }
            }
        foreach (int w in new[] { 3, 4, 6, 8, 12 })
            for (int k = 0; k < 6; k++)
            {
                var g = RuneSequence.Grid(w, w, n, RuneSequence.SeedFrom("test/grid/" + w + "/" + k), reg);
                grids++;
                if (!RuneSequence.ValidateGrid(g, w, w, out var why)) { fails++; Debug.LogError("[Runes] grid " + w + "/" + k + ": " + why); }
            }
        // determinism
        var a = RuneSequence.Band(40, n, 1234); var b = RuneSequence.Band(40, n, 1234);
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) { fails++; Debug.LogError("[Runes] not deterministic"); break; }
        string msg = "[Runes] self-test: " + bands + " bands, " + grids + " squares, " + fails + " failures, cross-band pair reuse " + crossBandPairRepeats
            + " (allowed only after the " + (n * (n - 1)) + " fresh pairs run low)";
        if (fails == 0) Debug.Log(msg); else Debug.LogError(msg);
        return fails == 0;
    }

    [MenuItem("Tools/Reliquary/Runes/Bake Sample Meshes")]
    public static void BakeSamples()
    {
        var lib = Load() ?? Import();
        if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder(Dir, "Meshes");
        var reg = new RuneSequence.Registry();
        Save(RuneMeshBuilder.BuildBand(lib, RuneSequence.Band(24, lib.Count, RuneSequence.SeedFrom("sample/band"), reg), 0.6f, 0.12f, false, "RuneBand_Sample24"));
        Save(RuneMeshBuilder.BuildGrid(lib, RuneSequence.Grid(4, 4, lib.Count, RuneSequence.SeedFrom("sample/square"), reg), 4, 4, 0.5f, 0.15f, "RuneSquare_Sample4x4"));
        var ring = RuneMeshBuilder.BuildRing(lib, RuneSequence.Band(16, lib.Count, RuneSequence.SeedFrom("sample/ring"), reg), 3.2f, 0.7f, 0.06f, "RuneRing_Sample16");
        Save(ring);
        var one = RuneMeshBuilder.BuildExtruded(lib, 0, 1f, 0.08f);
        int min = int.MaxValue, max = 0; long sum = 0; string minN = "", maxN = "";
        for (int i = 0; i < lib.Count; i++)
        {
            var m = RuneMeshBuilder.BuildExtruded(lib, i, 1f, 0.08f);
            int vc = m.vertexCount; sum += vc;
            if (vc < min) { min = vc; minN = lib.Get(i).name; }
            if (vc > max) { max = vc; maxN = lib.Get(i).name; }
            Object.DestroyImmediate(m);
        }
        Object.DestroyImmediate(one);
        AssetDatabase.SaveAssets();
        Debug.Log("[Runes] baked samples into " + MeshDir + ". Extruded glyph verts: min " + min + " (" + minN + "), max " + max + " (" + maxN + "), mean "
            + (sum / lib.Count) + ". Ring of 16: " + ring.vertexCount + " verts, " + (ring.triangles.Length / 3) + " tris.");
    }

    static void Save(UnityEngine.Mesh m)
    {
        string p = MeshDir + "/" + m.name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(p);
        if (old != null) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); EditorUtility.SetDirty(old); }
        else AssetDatabase.CreateAsset(m, p);
    }

    public static RuneLibrary Load() => AssetDatabase.LoadAssetAtPath<RuneLibrary>(LibraryPath);
}
#endif
