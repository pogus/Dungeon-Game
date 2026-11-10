#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// P4 portal remake (2026-11-10). Builds TEMPLE_Expedition/P4_Portal: a big square stone frame with rune columns, a rune
/// header and 8 gem studs; a swirling square energy core; 3 counter-rotating rings of extruded library runes; light shafts
/// and GPU motes; all driven by <see cref="PortalFX"/>.Activation (0 = completely off). The original portal
/// (HUB_KeepersCourt/.../ExpeditionPortal) and N4 are not modified; PortalFX only hides the original's visuals while active.
/// Portal-local space = the original ExpeditionPortal pose: x right, y up from the threshold, front = -z.
/// Rebuild clears only P4_Portal's own children and overwrites Assets/_Game/Art/Hub/Portal/Meshes/*.asset.
/// </summary>
public static class PortalP4
{
    const string ArtDir = "Assets/_Game/Art/Hub/Portal";
    const string OriginalPath = "HUB_KeepersCourt/Layout/Portal/ExpeditionPortal";
    public const float CoreHalfW = 5.25f, CoreBottom = 0.3f, CoreTop = 12.25f, CoreZ = -0.9f, RingZ = -1.2f;
    public static float CoreCentreY => (CoreBottom + CoreTop) * 0.5f;
    public static readonly float[] RingRadii = { 2.0f, 3.15f, 4.35f };
    public static readonly int[] RingCounts = { 10, 14, 18 };
    public static readonly float[] RingGlyphH = { 0.72f, 0.82f, 0.92f };
    public const float RingStrokeScale = 1.4f; // thicker strokes than the wall runes so the spinning glyphs read at phone size
    static readonly string[] HideNames = { "PlinthL", "PlinthR", "PillarL", "PillarR", "CapL", "CapR", "Lintel", "LintelTop", "RuneBandLintel", "RuneBandL", "RuneBandR", "DoorWall", "PortalDisc", "RingOuter", "RingInner", "Gem0", "Gem1", "Gem2", "Gem3", "Gem4", "Gem5", "Gem6", "Gem7" };

    [MenuItem("Tools/Reliquary/Temple/P4 Build Portal")]
    static void MenuBuild() { Debug.Log(Build()); }

    // ---------------------------------------------------------------- build
    public static string Build()
    {
        if (!GameObject.Find(OriginalPath)) return "Legacy P4 rebuild requires the removed ExpeditionPortal. The current V3 portal is maintained in place by TempleFrontA4; restore the archived prefab only for an intentional legacy rebuild.";
        var log = new StringBuilder();
        var lib = AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset");
        var temple = GameObject.Find("TEMPLE_Expedition").transform;
        var original = GameObject.Find(OriginalPath).transform;
        EnsureFolder(ArtDir + "/Meshes"); EnsureFolder(ArtDir + "/Materials");

        // root
        var rootT = temple.Find("P4_Portal");
        if (rootT == null) { rootT = new GameObject("P4_Portal").transform; rootT.SetParent(temple, false); }
        var fx = rootT.GetComponent<PortalFX>();
        if (fx) fx.SetState(0f, 0f, 0f);
        for (int i = rootT.childCount - 1; i >= 0; i--) Object.DestroyImmediate(rootT.GetChild(i).gameObject);
        rootT.position = original.position; rootT.rotation = original.rotation; rootT.localScale = Vector3.one;
        if (!fx) fx = rootT.gameObject.AddComponent<PortalFX>();

        var visuals = new GameObject("Visuals"); visuals.transform.SetParent(rootT, false);
        var frame = new GameObject("Frame"); frame.transform.SetParent(visuals.transform, false);

        // materials
        var mCarved = StoneCopy("Hub_StoneCarved", "P4_Stone_Carved");
        var mLime = StoneCopy("Hub_StoneLimestone", "P4_Stone_Limestone");
        var mDamp = StoneCopy("Hub_StoneDamp", "P4_Stone_Panel");
        var mFrameRunes = RuneMat("P4_FrameRunes", false, lib.atlas, new Color(0.30f, 1.55f, 1.45f), new Color(0.07f, 0.10f, 0.10f), 0f);
        var mRings = RuneMat("P4_RingRunes", true, null, new Color(1.05f, 1.75f, 1.6f), new Color(0.05f, 0.2f, 0.22f), 1f);
        var mGems = RuneMat("P4_Gems", true, null, new Color(0.35f, 1.6f, 1.5f), new Color(0.05f, 0.12f, 0.13f), 0f);
        mGems.SetFloat("_SideShade", 0.55f);
        var mCore = Mat("P4_Core", "Reliquary/Portal/Core");
        mCore.SetVector("_Size", new Vector4(CoreHalfW * 2f, CoreTop - CoreBottom, 0, 0));
        mCore.SetVector("_RingRadii", new Vector4(RingRadii[0], RingRadii[1], RingRadii[2], 0));
        mCore.SetColor("_Deep", new Color(0.008f, 0.035f, 0.07f)); mCore.SetColor("_Mid", new Color(0.02f, 0.17f, 0.26f));
        mCore.SetColor("_Bright", new Color(0.12f, 0.62f, 0.70f)); mCore.SetColor("_CentreColor", new Color(0.9f, 1.35f, 1.3f));
        mCore.SetColor("_RimColor", new Color(0.25f, 1.1f, 1.05f));
        var mShaft = Mat("P4_Shafts", "Reliquary/Portal/Soft"); mShaft.SetFloat("_Mode", 0f); mShaft.SetColor("_Color", new Color(0.26f, 0.42f, 0.38f));
        var mMotes = Mat("P4_Motes", "Reliquary/Portal/Soft"); mMotes.SetFloat("_Mode", 1f); mMotes.SetColor("_Color", new Color(0.5f, 1.3f, 1.2f));
        mMotes.SetVector("_MoteArea", new Vector4(CoreCentreY, 12f, -1.8f, 0));
        mCore.renderQueue = 3000; mRings.renderQueue = 3005; mFrameRunes.renderQueue = 3002; mGems.renderQueue = 3002; mShaft.renderQueue = 3010; mMotes.renderQueue = 3012;

        // ---- frame stone: 3 submeshes (carved, limestone, panel)
        var fb = new BoxMesh(3);
        float W = 8.3f, O = CoreHalfW - 0.05f; // outer half width, opening half width (5.2)
        fb.Box(0, -8.6f, 0f, -2.8f, 8.6f, 0.3f, 1.2f, 1);                        // sill
        for (int s = -1; s <= 1; s += 2)
        {
            fb.BoxX(s, 5.0f, 8.7f, 0.3f, 1.5f, -2.7f, 1.2f, 1);                 // jamb plinth
            fb.BoxX(s, 6.1f, W, 1.5f, 12.6f, -2.3f, 1.0f, 0);                   // jamb
            fb.BoxX(s, 5.6f, 6.1f, 1.5f, 12.6f, -1.9f, 1.0f, 0);                // reveal step 1
            fb.BoxX(s, O, 5.6f, 0.3f, 12.2f, -1.5f, 1.0f, 0);                   // reveal step 2
            fb.BoxX(s, 5.0f, 8.7f, 12.6f, 13.1f, -2.6f, 1.1f, 1);               // capital
            fb.BoxX(s, 6.45f, 7.95f, 2.0f, 12.1f, -2.38f, -2.0f, 2);            // rune column panel
        }
        fb.Box(0, -8.5f, 13.1f, -2.5f, 8.5f, 15.7f, 1.0f, 0);                    // header
        fb.Box(0, -6.1f, 12.6f, -1.9f, 6.1f, 13.1f, 1.0f, 0);                    // header reveal 1
        fb.Box(0, -5.6f, 12.2f, -1.5f, 5.6f, 12.6f, 1.0f, 0);                    // header reveal 2
        fb.Box(0, -8.9f, 15.7f, -2.9f, 8.9f, 16.2f, 1.2f, 1);                    // cornice
        fb.Box(0, -8.3f, 16.2f, -2.6f, 8.3f, 16.6f, 1.0f, 1);                    // cornice top
        fb.Box(0, -6.6f, 13.45f, -2.58f, 6.6f, 15.35f, -2.2f, 2);                // header rune panel
        fb.Box(0, -O - 0.1f, CoreBottom, 1.0f, O + 0.1f, CoreTop + 0.1f, 1.3f, 2); // back plate behind the core
        var frameMesh = SaveMesh(fb.ToMesh("P4_FrameStone"), "P4_FrameStone");
        var stoneGo = MeshGo("Frame_Stone", frame.transform, frameMesh, new[] { mCarved, mLime, mDamp });
        log.AppendLine("Frame_Stone " + frameMesh.vertexCount + " v / " + frameMesh.triangles.Length / 3 + " t (" + fb.boxes + " boxes)");

        // ---- frame runes (atlas quads, all different, seeded)
        var framePerm = Perm(lib.Count, RuneSequence.SeedFrom("Temple/Portal/Frame"));
        int colN = 7, headN = 9, k = 0;
        var runeParts = new List<CombineInstance>(); var orders = new List<float[]>();
        for (int s = -1; s <= 1; s += 2)
        {
            var ids = new int[colN]; for (int i = 0; i < colN; i++) ids[i] = framePerm[k++];
            var band = RuneMeshBuilder.BuildBand(lib, ids, 1.0f, 0.28f, true);
            var ord = new float[colN]; for (int i = 0; i < colN; i++) ord[i] = (colN - 1 - i) / (float)(colN - 1) * 0.6f; // bottom-up
            runeParts.Add(new CombineInstance { mesh = band, transform = Matrix4x4.Translate(new Vector3(s * 7.2f, 7.05f, -2.40f)) }); orders.Add(ord);
        }
        {
            var ids = new int[headN]; for (int i = 0; i < headN; i++) ids[i] = framePerm[k++];
            var band = RuneMeshBuilder.BuildBand(lib, ids, 1.1f, 0.45f, false);
            var ord = new float[headN]; for (int i = 0; i < headN; i++) ord[i] = 0.62f + Mathf.Abs(i - (headN - 1) * 0.5f) / ((headN - 1) * 0.5f) * 0.38f; // centre out
            runeParts.Add(new CombineInstance { mesh = band, transform = Matrix4x4.Translate(new Vector3(0f, 14.4f, -2.60f)) }); orders.Add(ord);
        }
        var runeMesh = SaveMesh(CombineWithOrder(runeParts, orders, "P4_FrameRunes"), "P4_FrameRunes");
        var runesGo = MeshGo("Frame_Runes", frame.transform, runeMesh, new[] { mFrameRunes });
        log.AppendLine("Frame_Runes " + runeMesh.vertexCount + " v / " + runeMesh.triangles.Length / 3 + " t (" + (colN * 2 + headN) + " glyphs, ids " + string.Join(",", Sub(framePerm, 0, colN * 2 + headN)) + ")");

        // ---- gems: 8-sided bipyramid studs (16 tris) on the inner reveal
        var gemPos = new List<Vector3>();
        foreach (float y in new[] { 1.4f, 6.3f, 11.3f }) { gemPos.Add(new Vector3(-5.85f, y, -1.9f)); gemPos.Add(new Vector3(5.85f, y, -1.9f)); }
        gemPos.Add(new Vector3(-2.6f, 12.85f, -1.9f)); gemPos.Add(new Vector3(2.6f, 12.85f, -1.9f));
        var gemMesh = SaveMesh(Gems(gemPos, 0.26f, 0.08f, 0.24f), "P4_Gems");
        var gemsGo = MeshGo("Frame_Gems", frame.transform, gemMesh, new[] { mGems });
        log.AppendLine("Frame_Gems " + gemMesh.vertexCount + " v / " + gemMesh.triangles.Length / 3 + " t (8 x 16 tris)");

        // ---- core
        var coreMesh = SaveMesh(Quad(CoreHalfW, CoreBottom, CoreTop, CoreZ), "P4_Core");
        var coreGo = MeshGo("Core", visuals.transform, coreMesh, new[] { mCore });
        log.AppendLine("Core " + coreMesh.vertexCount + " v / 2 t");

        // ---- rune rings (extruded glyphs, all 48 different)
        var ringPerm = Perm(lib.Count, RuneSequence.SeedFrom("Temple/Portal/Rings"));
        var ringTs = new Transform[3]; var ringRs = new Renderer[3]; int rk = 0; string[] names = { "Inner", "Mid", "Outer" };
        int ringV = 0;
        for (int r = 0; r < 3; r++)
        {
            var ids = new int[RingCounts[r]]; for (int i = 0; i < ids.Length; i++) ids[i] = ringPerm[rk++];
            UnityEngine.Mesh built; float sw = lib.strokeWidthUnits, dr = lib.dotRadiusUnits;
            try { lib.strokeWidthUnits = sw * RingStrokeScale; lib.dotRadiusUnits = dr * RingStrokeScale; built = Ring(lib, ids, RingRadii[r], RingGlyphH[r], 0.12f, r % 2 == 1, "P4_Ring_" + ids.Length); }
            finally { lib.strokeWidthUnits = sw; lib.dotRadiusUnits = dr; }
            var m = SaveMesh(built, "P4_Ring_" + ids.Length);
            var go = MeshGo("RuneRing_" + names[r], visuals.transform, m, new[] { mRings });
            go.transform.localPosition = new Vector3(0f, CoreCentreY, RingZ - 0.02f * r);
            ringTs[r] = go.transform; ringRs[r] = go.GetComponent<Renderer>(); ringV += m.vertexCount;
            log.AppendLine("RuneRing_" + names[r] + " r " + RingRadii[r] + " " + ids.Length + " glyphs: " + m.vertexCount + " v / " + m.triangles.Length / 3 + " t, ids " + string.Join(",", ids));
        }

        // ---- light shafts (3 x 2 crossed soft cards)
        var shaftMesh = SaveMesh(Shafts(), "P4_Shafts");
        var shaftGo = MeshGo("LightShafts", visuals.transform, shaftMesh, new[] { mShaft });
        log.AppendLine("LightShafts " + shaftMesh.vertexCount + " v / " + shaftMesh.triangles.Length / 3 + " t");

        // ---- motes (GPU, 48 quads)
        var moteMesh = SaveMesh(Motes(48), "P4_Motes");
        var moteGo = MeshGo("Motes", visuals.transform, moteMesh, new[] { mMotes });
        log.AppendLine("Motes " + moteMesh.vertexCount + " v (48 motes, cap 64)");

        // ---- light
        var lgo = new GameObject("GlowLight"); lgo.transform.SetParent(visuals.transform, false);
        lgo.transform.localPosition = new Vector3(0f, CoreCentreY, -3.5f);
        var light = lgo.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(0.35f, 0.95f, 0.9f); light.range = 18f; light.intensity = 0f; light.shadows = LightShadows.None;

        foreach (var r in visuals.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = r == stoneGo.GetComponent<Renderer>() ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = r == stoneGo.GetComponent<Renderer>();
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        // ---- wire PortalFX
        fx.visuals = visuals; fx.frame = frame.transform; fx.frameHiddenOffset = new Vector3(0f, -17f, 0f);
        fx.frameStone = new[] { stoneGo.GetComponent<Renderer>() };
        fx.frameRunes = runesGo.GetComponent<Renderer>(); fx.gems = gemsGo.GetComponent<Renderer>();
        fx.core = coreGo.GetComponent<Renderer>(); fx.shafts = shaftGo.GetComponent<Renderer>(); fx.motes = moteGo.GetComponent<Renderer>();
        fx.rings = ringTs; fx.ringRenderers = ringRs; fx.ringSpeeds = new[] { 10f, -7f, 4f };
        fx.glowLight = light; fx.lightMax = 3f;
        var hide = new List<Renderer>();
        foreach (Transform c in original) foreach (var n in HideNames) if (c.name == n) { var rr = c.GetComponent<Renderer>(); if (rr) hide.Add(rr); }
        fx.hideWhenActive = hide.ToArray();
        var ol = original.Find("PortalLight"); fx.lightsHideWhenActive = ol ? new[] { ol.GetComponent<Light>() } : new Light[0];
        fx.SetState(0f, 0f, 0f);
        log.AppendLine("hideWhenActive " + hide.Count + " renderers + " + fx.lightsHideWhenActive.Length + " light");
        log.AppendLine("Portal total excl. rings " + (frameMesh.vertexCount + runeMesh.vertexCount + gemMesh.vertexCount + coreMesh.vertexCount + shaftMesh.vertexCount + moteMesh.vertexCount) + " v; rings " + ringV + " v");

        EditorUtility.SetDirty(fx);
        EditorSceneManager.MarkSceneDirty(rootT.gameObject.scene);
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    // ---------------------------------------------------------------- shots
    /// <summary>Portal-local camera point; eye=true snaps y to ground + 1.7 m (ray from far above).</summary>
    public static Vector3 PL(float x, float y, float z, bool eye)
    {
        var o = GameObject.Find(OriginalPath).transform;
        var p = o.TransformPoint(new Vector3(x, y, z));
        if (eye)
        {
            RaycastHit h;
            if (Physics.Raycast(p + Vector3.up * 300f, Vector3.down, out h, 600f, ~0, QueryTriggerInteraction.Ignore)) p.y = h.point.y + 1.7f;
        }
        return p;
    }

    /// <summary>Render the review set at the given activations. Shoots with fixed clocks so frames are reproducible.</summary>
    public static string Shots(string prefix, float[] acts, bool dark)
    {
        var fx = GameObject.Find("TEMPLE_Expedition/P4_Portal").GetComponent<PortalFX>();
        var o = GameObject.Find(OriginalPath).transform;
        var sb = new StringBuilder();
        Color amb = RenderSettings.ambientLight; float ambI = RenderSettings.ambientIntensity; var sun = RenderSettings.sun; float sunI = sun ? sun.intensity : 0f;
        Color ambSky = RenderSettings.ambientSkyColor, ambEq = RenderSettings.ambientEquatorColor, ambGr = RenderSettings.ambientGroundColor;
        try
        {
            if (dark)
            {
                RenderSettings.ambientSkyColor = ambSky * 0.3f; RenderSettings.ambientEquatorColor = ambEq * 0.3f; RenderSettings.ambientGroundColor = ambGr * 0.3f;
                RenderSettings.ambientLight = amb * 0.3f; RenderSettings.ambientIntensity = ambI * 0.3f; if (sun) sun.intensity = sunI * 0.25f;
            }
            foreach (float a in acts)
            {
                fx.SetState(a, 4f, 12f);
                string tag = prefix + "_A" + Mathf.RoundToInt(a * 100).ToString("000");
                Vector3 look = o.TransformPoint(new Vector3(0f, 7.5f, 0f));
                sb.AppendLine(P3aShots.Shoot(tag + "_front", PL(0f, 0f, -24f, true), look, 60f));
                sb.AppendLine(P3aShots.Shoot(tag + "_34", PL(-8f, 1.7f, -9f, false), o.TransformPoint(new Vector3(0f, 7f, 0f)), 65f));
                sb.AppendLine(P3aShots.Shoot(tag + "_close", PL(0f, 1.7f, -8f, false), o.TransformPoint(new Vector3(0f, 6.3f, 0f)), 75f));
            }
        }
        finally
        {
            RenderSettings.ambientLight = amb; RenderSettings.ambientIntensity = ambI; if (sun) sun.intensity = sunI;
            RenderSettings.ambientSkyColor = ambSky; RenderSettings.ambientEquatorColor = ambEq; RenderSettings.ambientGroundColor = ambGr;
            fx.SetState(0f, 0f, 0f);
        }
        return sb.ToString();
    }

    // ---------------------------------------------------------------- helpers
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static Material FindMat(string name)
    {
        foreach (var g in AssetDatabase.FindAssets(name + " t:Material"))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Material>(p);
        }
        return null;
    }

    static Material GetOrCreateMat(string name, Shader shader)
    {
        string p = ArtDir + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) { m = new Material(shader) { name = name }; AssetDatabase.CreateAsset(m, p); }
        else m.shader = shader;
        return m;
    }

    static Material StoneCopy(string src, string name)
    {
        var s = FindMat(src);
        var m = GetOrCreateMat(name, Shader.Find("Reliquary/Hub/StoneMoving"));
        if (s) { var sh = m.shader; m.CopyPropertiesFromMaterial(s); m.shader = sh; }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Mat(string name, string shader) { var m = GetOrCreateMat(name, Shader.Find(shader)); EditorUtility.SetDirty(m); return m; }

    static Material RuneMat(string name, bool solid, Texture tex, Color glow, Color dormant, float alphaByReveal)
    {
        var m = Mat(name, "Reliquary/Portal/Rune");
        m.SetFloat("_Solid", solid ? 1f : 0f); if (tex) m.SetTexture("_BaseMap", tex);
        m.SetColor("_Color", glow); m.SetColor("_DormantColor", dormant); m.SetFloat("_AlphaByReveal", alphaByReveal);
        return m;
    }

    static UnityEngine.Mesh SaveMesh(UnityEngine.Mesh m, string name)
    {
        string p = ArtDir + "/Meshes/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(p);
        m.name = name;
        if (existing == null) { AssetDatabase.CreateAsset(m, p); return m; }
        EditorUtility.CopySerialized(m, existing); existing.name = name; EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(m);
        return existing;
    }

    static GameObject MeshGo(string name, Transform parent, UnityEngine.Mesh mesh, Material[] mats)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        return go;
    }

    /// <summary>Seeded Fisher-Yates permutation of 0..n-1: no glyph twice inside one portal part.</summary>
    static int[] Perm(int n, int seed)
    {
        var a = new int[n]; for (int i = 0; i < n; i++) a[i] = i;
        var rng = new System.Random(seed);
        for (int i = n - 1; i > 0; i--) { int j = rng.Next(i + 1); int t = a[i]; a[i] = a[j]; a[j] = t; }
        return a;
    }
    static int[] Sub(int[] a, int s, int n) { var r = new int[n]; System.Array.Copy(a, s, r, 0, n); return r; }

    static UnityEngine.Mesh CombineWithOrder(List<CombineInstance> parts, List<float[]> orders, string name)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var uv1 = new List<Vector2>(); var n = new List<Vector3>(); var t = new List<int>();
        for (int p = 0; p < parts.Count; p++)
        {
            var m = parts[p].mesh; var mx = parts[p].transform; int b = v.Count;
            var mv = m.vertices; var muv = m.uv; var tris = m.triangles;
            for (int i = 0; i < mv.Length; i++) { v.Add(mx.MultiplyPoint3x4(mv[i])); uv.Add(muv[i]); uv1.Add(new Vector2(orders[p][i / 4], 0f)); n.Add(Vector3.back); }
            foreach (var x in tris) t.Add(b + x);
            Object.DestroyImmediate(m);
        }
        var mesh = new UnityEngine.Mesh { name = name };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetUVs(1, uv1); mesh.SetNormals(n); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        return mesh;
    }

    static UnityEngine.Mesh Ring(RuneLibrary lib, int[] ids, float radius, float glyphH, float depth, bool reverseOrder, string name)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); var uv1 = new List<Vector2>();
        for (int i = 0; i < ids.Length; i++)
        {
            float a = 90f - 360f * i / ids.Length;
            var rot = Quaternion.Euler(0f, 0f, a - 90f);
            var m = Matrix4x4.TRS(rot * new Vector3(0f, radius, 0f), rot, Vector3.one);
            int b = v.Count;
            RuneMeshBuilder.AppendExtruded(lib, ids[i], m, glyphH, depth, false, v, n, t);
            float ord = (reverseOrder ? ids.Length - 1 - i : i) / (float)ids.Length;
            for (int j = b; j < v.Count; j++) uv1.Add(new Vector2(ord, 0f));
        }
        var mesh = new UnityEngine.Mesh { name = name };
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(1, uv1);
        var uv0 = new Vector2[v.Count]; mesh.uv = uv0;
        mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        return mesh;
    }

    static UnityEngine.Mesh Gems(List<Vector3> centres, float r, float frontH, float backH)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); var uv1 = new List<Vector2>();
        foreach (var c in centres)
        {
            var ring = new Vector3[8];
            for (int i = 0; i < 8; i++) { float a = Mathf.PI * 2f * i / 8f + Mathf.PI / 8f; ring[i] = c + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f); }
            var front = c + new Vector3(0f, 0f, -frontH - 0.12f); var back = c + new Vector3(0f, 0f, backH);
            for (int i = 0; i < 8; i++)
            {
                var a = ring[i]; var b = ring[(i + 1) % 8];
                AddTri(v, n, t, front, b, a); AddTri(v, n, t, back, a, b);
            }
        }
        for (int i = 0; i < v.Count; i++) uv1.Add(Vector2.zero);
        var mesh = new UnityEngine.Mesh { name = "P4_Gems" };
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(1, uv1); mesh.uv = new Vector2[v.Count]; mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        return mesh;
    }

    static void AddTri(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 a, Vector3 b, Vector3 c)
    {
        var nn = Vector3.Cross(b - a, c - a).normalized; int i = v.Count;
        v.Add(a); v.Add(b); v.Add(c); n.Add(nn); n.Add(nn); n.Add(nn); t.Add(i); t.Add(i + 1); t.Add(i + 2);
    }

    static UnityEngine.Mesh Quad(float hw, float y0, float y1, float z)
    {
        var mesh = new UnityEngine.Mesh { name = "P4_Core" };
        mesh.vertices = new[] { new Vector3(-hw, y0, z), new Vector3(-hw, y1, z), new Vector3(hw, y1, z), new Vector3(hw, y0, z) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();
        return mesh;
    }

    static UnityEngine.Mesh Shafts()
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var seed = new List<Vector4>(); var t = new List<int>();
        // bottom point (portal-local), width, lean in x
        var defs = new[] { new Vector4(-2.8f, 0.2f, -2.6f, 2.4f), new Vector4(0.4f, 0.2f, -3.6f, 3.2f), new Vector4(3.0f, 0.2f, -2.4f, 2.0f) };
        float[] lean = { -0.62f, -0.55f, -0.68f }; // sunlight falling from the upper left front, not a beam into the sky
        for (int s = 0; s < defs.Length; s++)
        {
            var b = new Vector3(defs[s].x, defs[s].y, defs[s].z); float w = defs[s].w;
            var dir = new Vector3(lean[s], 1f, -0.75f).normalized; var top = b + dir * 20f;
            var side1 = Vector3.Cross(dir, Vector3.forward).normalized; var side2 = Vector3.Cross(dir, side1).normalized;
            foreach (var side in new[] { side1, side2 })
            {
                int i = v.Count;
                v.Add(b - side * w * 0.5f); v.Add(top - side * w * 0.9f); v.Add(top + side * w * 0.9f); v.Add(b + side * w * 0.5f);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0));
                for (int k = 0; k < 4; k++) seed.Add(new Vector4(s * 0.37f, 0, 0, 0));
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }
        }
        var mesh = new UnityEngine.Mesh { name = "P4_Shafts" };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetUVs(1, seed); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        return mesh;
    }

    static UnityEngine.Mesh Motes(int count)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var seed = new List<Vector4>(); var t = new List<int>();
        var rng = new System.Random(RuneSequence.SeedFrom("Temple/Portal/Motes"));
        var corners = new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) };
        for (int i = 0; i < count; i++)
        {
            var s = new Vector4((float)rng.NextDouble() * 6.283f, 1.2f + (float)rng.NextDouble() * 4.6f, (float)rng.NextDouble(), (float)rng.NextDouble());
            int b = v.Count;
            for (int k = 0; k < 4; k++) { v.Add(Vector3.zero); uv.Add(corners[k]); seed.Add(s); }
            t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
        }
        var mesh = new UnityEngine.Mesh { name = "P4_Motes" };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetUVs(1, seed); mesh.SetTriangles(t, 0);
        mesh.bounds = new Bounds(new Vector3(0f, CoreCentreY, -2.5f), new Vector3(14f, 16f, 8f));
        return mesh;
    }

    /// <summary>Axis-aligned boxes, 24 verts each with flat normals, into submeshes.</summary>
    class BoxMesh
    {
        readonly List<Vector3> v = new List<Vector3>(); readonly List<Vector3> n = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int>[] subs; public int boxes;
        public BoxMesh(int subCount) { subs = new List<int>[subCount]; for (int i = 0; i < subCount; i++) subs[i] = new List<int>(); }
        /// <summary>Mirrored in x: s = -1 left, +1 right; x0..x1 are positive distances from the centre.</summary>
        public void BoxX(int s, float x0, float x1, float y0, float y1, float z0, float z1, int sub)
        { if (s > 0) Box(sub, x0, y0, z0, x1, y1, z1); else Box(sub, -x1, y0, z0, -x0, y1, z1); }
        public void Box(int sub, float x0, float y0, float z0, float x1, float y1, float z1, int dummy) { Box(dummy, x0, y0, z0, x1, y1, z1); }
        public void Box(int sub, float x0, float y0, float z0, float x1, float y1, float z1)
        {
            boxes++;
            var mn = new Vector3(x0, y0, z0); var mx = new Vector3(x1, y1, z1);
            Face(sub, new Vector3(mn.x, mn.y, mn.z), new Vector3(mn.x, mx.y, mn.z), new Vector3(mx.x, mx.y, mn.z), new Vector3(mx.x, mn.y, mn.z), Vector3.back);
            Face(sub, new Vector3(mx.x, mn.y, mx.z), new Vector3(mx.x, mx.y, mx.z), new Vector3(mn.x, mx.y, mx.z), new Vector3(mn.x, mn.y, mx.z), Vector3.forward);
            Face(sub, new Vector3(mn.x, mn.y, mx.z), new Vector3(mn.x, mx.y, mx.z), new Vector3(mn.x, mx.y, mn.z), new Vector3(mn.x, mn.y, mn.z), Vector3.left);
            Face(sub, new Vector3(mx.x, mn.y, mn.z), new Vector3(mx.x, mx.y, mn.z), new Vector3(mx.x, mx.y, mx.z), new Vector3(mx.x, mn.y, mx.z), Vector3.right);
            Face(sub, new Vector3(mn.x, mx.y, mn.z), new Vector3(mn.x, mx.y, mx.z), new Vector3(mx.x, mx.y, mx.z), new Vector3(mx.x, mx.y, mn.z), Vector3.up);
            Face(sub, new Vector3(mn.x, mn.y, mx.z), new Vector3(mn.x, mn.y, mn.z), new Vector3(mx.x, mn.y, mn.z), new Vector3(mx.x, mn.y, mx.z), Vector3.down);
        }
        void Face(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) n.Add(nn);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0));
            subs[sub].Add(i); subs[sub].Add(i + 1); subs[sub].Add(i + 2); subs[sub].Add(i); subs[sub].Add(i + 2); subs[sub].Add(i + 3);
        }
        public UnityEngine.Mesh ToMesh(string name)
        {
            var m = new UnityEngine.Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i);
            m.RecalculateBounds();
            return m;
        }
    }
}
#endif
