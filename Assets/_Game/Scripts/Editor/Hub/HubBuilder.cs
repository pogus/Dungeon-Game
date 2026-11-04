#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = System.Random;

/// <summary>
/// Builds "The Keeper's Court" start hub in the open scene (Lobby_scene) from the Synty kit in Art/Hub/Kit,
/// the shared Hub materials, and a few assemblies saved as prefabs in Art/Hub/Prefabs.
/// Everything lives under ONE root object, HUB_KeepersCourt, so a rebuild or a revert is one click:
///   Tools/Reliquary/Hub/Build Keepers Court   (stages 1-4: foundations, layout, jungle, details)
///   Tools/Reliquary/Hub/Remove Keepers Court
/// Layout numbers (world metres) come from the measured scene: the north-west pyramid's south foot is at
/// z~359.5, the river bank runs diagonally to the south-west, the ground is flat at y~59.9.
/// </summary>
public static class HubBuilder
{
    // ---- layout (world metres) ------------------------------------------------------------
    public const string RootName = "HUB_KeepersCourt";
    const string Art = "Assets/_Game/Art/Hub";
    const float AxisX = 54f;          // centre line of the court, runs south -> north to the portal
    const float SpawnZ = 331f;        // spawn plaza centre
    const float WellZ = 343.5f;       // relic fountain in the middle of the court
    const float StairZ0 = 350f;       // bottom step
    const float StairZ1 = 356.5f;     // top of stairs / front of the portal terrace
    const float PortalZ = 358.3f;     // portal frame centre
    const int Seed = 20261101;

    static Transform root;
    static Random rng;
    static readonly Dictionary<string, string> prefabPaths = new Dictionary<string, string>();
    static readonly List<Rect> keepClear = new List<Rect>();       // rectangles (x,z,w,h) that vegetation must avoid
    static readonly List<Vector3> keepClearCircles = new List<Vector3>(); // x, z, radius

    // ---- menu -----------------------------------------------------------------------------
    [MenuItem("Tools/Reliquary/Hub/Build Keepers Court")]
    public static void Build() { BuildStages(1, 5); }

    [MenuItem("Tools/Reliquary/Hub/Remove Keepers Court")]
    public static void Remove()
    {
        var go = GameObject.Find(RootName);
        if (go != null) Undo.DestroyObjectImmediate(go);
    }

    /// <summary>Builds stages first..last. 1 foundations(materials, prefabs) 2 layout 3 jungle 4 details.</summary>
    public static string BuildStages(int first, int last)
    {
        rng = new Random(Seed);
        keepClear.Clear(); keepClearCircles.Clear();
        IndexPrefabs();
        Remove();
        var rootGo = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(rootGo, "Build hub");
        root = rootGo.transform;
        var log = new System.Text.StringBuilder();
        EnsureFolders();
        var mats = Materials.Ensure();
        if (first <= 1 && last >= 1) log.AppendLine(Foundations.Run(mats));
        if (first <= 2 && last >= 2) log.AppendLine(Layout.Run(mats));
        if (first <= 3 && last >= 3) log.AppendLine(Jungle.Run(mats));
        if (first <= 4 && last >= 4) log.AppendLine(Details.Run(mats));
        if (first <= 5 && last >= 5) log.AppendLine(Atmosphere.Run(mats));
        EditorSceneManager_MarkDirty();
        return log.ToString();
    }

    static void EditorSceneManager_MarkDirty()
    {
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    // ---- helpers --------------------------------------------------------------------------
    static void EnsureFolders()
    {
        foreach (var f in new[] { "Materials", "Textures", "Prefabs", "Prefabs/Structures", "Prefabs/Props", "Prefabs/Meshes", "Shaders" })
        {
            string p = Art + "/" + f;
            if (!AssetDatabase.IsValidFolder(p))
            {
                string parent = Path.GetDirectoryName(p).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(p));
            }
        }
    }

    static void IndexPrefabs()
    {
        prefabPaths.Clear();
        Physics.SyncTransforms();   // objects created earlier in this build must be visible to ray queries
        foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { Art }))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            prefabPaths[Path.GetFileNameWithoutExtension(p)] = p;
        }
    }

    static GameObject Prefab(string name)
    {
        if (!prefabPaths.TryGetValue(name, out var p)) { Debug.LogWarning("[Hub] prefab not found: " + name); return null; }
        return AssetDatabase.LoadAssetAtPath<GameObject>(p);
    }

    static Transform Group(string name, Transform parent = null)
    {
        var t = (parent ?? root).Find(name);
        if (t != null) return t;
        var go = new GameObject(name);
        go.transform.SetParent(parent ?? root, false);
        return go.transform;
    }

    /// <summary>Ground height at (x,z): only the island mesh named "ground" counts (not temples, ring, our props).</summary>
    public static float GroundY(float x, float z, float fallback = 59.9f)
    {
        var hits = Physics.RaycastAll(new Vector3(x, 250f, z), Vector3.down, 400f);
        float best = float.NegativeInfinity;
        foreach (var h in hits)
            if (h.collider.name.StartsWith("ground") || (h.collider.transform.root != null && h.collider.transform.root.name == "ground"))
                best = Mathf.Max(best, h.point.y);
        return float.IsNegativeInfinity(best) ? fallback : best;
    }

    /// <summary>What does a downward ray hit first at (x,z)? Used to keep vegetation off temples and the ring.</summary>
    static bool IsPlainGround(float x, float z, out float y)
    {
        y = 0;
        if (!Physics.Raycast(new Vector3(x, 250f, z), Vector3.down, out var h, 400f)) return false;
        y = h.point.y;
        return h.collider.name.StartsWith("ground") || (h.collider.transform.root != null && h.collider.transform.root.name == "ground");
    }

    /// <summary>Instantiate a kit prefab so its renderer-bounds centre sits at (x,z) and its lowest point on y.</summary>
    static GameObject Put(string prefab, Transform parent, float x, float z, float yaw = 0f, float scale = 1f, float? y = null,
                          Material mat = null, float lift = 0f, Vector3? scale3 = null, bool collider = false)
    {
        var src = Prefab(prefab);
        if (src == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent ?? root);
        Undo.RegisterCreatedObjectUndo(go, "hub place");
        go.transform.rotation = Quaternion.Euler(0, yaw, 0);
        go.transform.localScale = scale3 ?? Vector3.one * scale;
        go.transform.position = new Vector3(x, 0, z);
        var rs = go.GetComponentsInChildren<Renderer>();
        if (mat != null) foreach (var r in rs) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = mat; r.sharedMaterials = ms; }
        if (rs.Length > 0)
        {
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float gy = y ?? GroundY(x, z);
            go.transform.position += new Vector3(x - b.center.x, gy - b.min.y + lift, z - b.center.z);
        }
        else go.transform.position = new Vector3(x, y ?? GroundY(x, z), z);
        if (collider && go.GetComponentInChildren<Collider>() == null)
            foreach (var r in rs) { var mf = r.GetComponent<MeshFilter>(); if (mf != null) { var mc = r.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; } }
        return go;
    }

    static GameObject Prim(PrimitiveType t, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider = true, Vector3? euler = null)
    {
        var go = GameObject.CreatePrimitive(t);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        else if (t == PrimitiveType.Cylinder)
        {
            // a flattened cylinder's capsule collider becomes a huge invisible blob: use the real shape instead
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
        }
        return go;
    }

    static void Clear(float x, float z, float w, float h) { keepClear.Add(new Rect(x - w / 2, z - h / 2, w, h)); }
    static void ClearCircle(float x, float z, float r) { keepClearCircles.Add(new Vector3(x, z, r)); }

    static bool Blocked(float x, float z, float margin = 0f)
    {
        foreach (var r in keepClear) if (x > r.xMin - margin && x < r.xMax + margin && z > r.yMin - margin && z < r.yMax + margin) return true;
        foreach (var c in keepClearCircles) if ((x - c.x) * (x - c.x) + (z - c.y) * (z - c.y) < (c.z + margin) * (c.z + margin)) return true;
        return false;
    }

    static Quaternion Yaw(float deg) { return Quaternion.Euler(0, deg, 0); }

    // =====================================================================================
    //  MATERIALS
    // =====================================================================================
    public class MatSet
    {
        public Material Limestone, Moss, Damp, Carved, Rune, Ruin, Path;
        public Material Glow, Gold, Thatch, Timber, Cloth, Water, Portal;
    }

    static class Materials
    {
        public static MatSet Ensure()
        {
            var m = new MatSet();
            string d = Art + "/Materials/";
            m.Limestone = AssetDatabase.LoadAssetAtPath<Material>(d + "Hub_StoneLimestone.mat");
            m.Moss = AssetDatabase.LoadAssetAtPath<Material>(d + "Hub_StoneMoss.mat");
            m.Damp = AssetDatabase.LoadAssetAtPath<Material>(d + "Hub_StoneDamp.mat");
            m.Carved = AssetDatabase.LoadAssetAtPath<Material>(d + "Hub_StoneCarved.mat");
            m.Rune = AssetDatabase.LoadAssetAtPath<Material>(d + "Hub_StoneRune.mat");
            m.Ruin = AssetDatabase.LoadAssetAtPath<Material>(d + "Hub_StoneRuin.mat");
            // paving: small cobbles = same shader, finer tiling, a little more damp
            m.Path = CloneStone(d + "Hub_StonePath.mat", m.Carved, 0.5f, new Color(0.78f, 0.74f, 0.64f), 0.1f, 0.18f);
            m.Glow = Lit(d + "Hub_TealGlow.mat", new Color(0.12f, 0.55f, 0.52f), new Color(0.2f, 1.1f, 1.0f) * 1.6f, 0.35f);
            m.Gold = Lit(d + "Hub_Gold.mat", new Color(0.72f, 0.56f, 0.2f), Color.black, 0.55f, 0.6f);
            m.Thatch = Lit(d + "Hub_Thatch.mat", new Color(0.78f, 0.64f, 0.33f), Color.black, 0.05f);
            m.Timber = Lit(d + "Hub_Timber.mat", new Color(0.33f, 0.22f, 0.13f), Color.black, 0.1f);
            m.Cloth = Lit(d + "Hub_Cloth.mat", new Color(0.78f, 0.7f, 0.52f), Color.black, 0.05f);
            m.Water = Water(d + "Hub_PondWater.mat");
            m.Portal = Portal(d + "Hub_PortalGlow.mat");
            foreach (var sm in new[] { m.Limestone, m.Moss, m.Damp, m.Carved, m.Rune, m.Ruin, m.Path })
                if (sm != null) { sm.SetColor("_MossColor", new Color(0.34f, 0.5f, 0.18f)); EditorUtility.SetDirty(sm); }
            AssetDatabase.SaveAssets();
            return m;
        }

        static Material CloneStone(string path, Material src, float scale, Color tint, float moss, float damp)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Scale", scale); m.SetColor("_BaseColor", tint); m.SetFloat("_MossAmount", moss); m.SetFloat("_DampAmount", damp);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Lit(string path, Color col, Color emission, float smooth, float metal = 0f)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", col); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            if (emission.maxColorComponent > 0.001f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Water(string path)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(0.12f, 0.45f, 0.45f, 0.62f));
            m.SetFloat("_Smoothness", 0.92f); m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Portal(string path)
        {
            var sh = Shader.Find("Reliquary/Hub/Glow");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/Textures/Hub_Portal_Pattern.png");
            if (tex != null) m.SetTexture("_MainTex", tex);
            m.SetColor("_Color", new Color(0.12f, 0.95f, 0.85f)); m.SetFloat("_Intensity", 1.3f); m.SetFloat("_Spin", 1.2f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }

    // =====================================================================================
    //  STAGE 1 - foundations: meshes + textures + portal / pavilion prefabs
    // =====================================================================================
    static class Foundations
    {
        public static string Run(MatSet mats)
        {
            MakePortalPattern();
            AssetDatabase.Refresh();
            mats = Materials.Ensure(); // picks up the pattern texture
            var ring = SaveMesh("Hub_Ring_Large", MeshRing(4.5f, 0.32f, 56, 10));
            var ringThin = SaveMesh("Hub_Ring_Thin", MeshRing(3.85f, 0.12f, 56, 8));
            var disc = SaveMesh("Hub_Disc", MeshDisc(4.15f, 48));
            var roof = SaveMesh("Hub_HipRoof", MeshHipRoof(7.6f, 7.6f, 2.0f));
            BuildPortalPrefab(mats, ring, ringThin, disc);
            BuildPavilionPrefabs(mats, roof);
            BuildLanternPrefab(mats);
            AssetDatabase.SaveAssets();
            return "stage1: meshes, portal pattern, prefabs Hub_Portal, Hub_Pavilion_*, Hub_LanternPost saved";
        }

        static void MakePortalPattern()
        {
            string path = Art + "/Textures/Hub_Portal_Pattern.png";
            int N = 512; var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N - 0.5f, v = (y + 0.5f) / N - 0.5f; float r = Mathf.Sqrt(u * u + v * v) * 2f;
                    float ang = Mathf.Atan2(v, u);
                    float g = Mathf.Clamp01(1.1f - r) * (0.55f + 0.45f * Mathf.Cos(r * 22f));        // soft core with concentric swell
                    float ringMask = 0f;
                    foreach (float rr in new[] { 0.28f, 0.52f, 0.76f, 0.93f }) ringMask = Mathf.Max(ringMask, Mathf.Clamp01(1f - Mathf.Abs(r - rr) * 46f));
                    float spokes = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Sin(ang * 4f)) * 9f) * Mathf.Clamp01((r - 0.12f) * 4f) * Mathf.Clamp01((0.95f - r) * 8f);
                    float glyph = (Mathf.Sin(ang * 24f) > 0.55f && r > 0.62f && r < 0.74f) ? 1f : 0f;
                    px[y * N + x] = new Color(Mathf.Clamp01(ringMask + spokes * 0.7f + glyph * 0.9f), Mathf.Clamp01(g), 0, 1);
                }
            var t = new Texture2D(N, N, TextureFormat.RGB24, false); t.SetPixels(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
        }

        static Mesh SaveMesh(string name, Mesh m)
        {
            string path = Art + "/Prefabs/Meshes/" + name + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); EditorUtility.SetDirty(old); return old; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // --- mesh generators ---
        static Mesh MeshRing(float R, float r, int seg, int tube)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var ts = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f; var c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);   // ring lies in XY plane (faces -Z / +Z)
                for (int j = 0; j <= tube; j++)
                {
                    float b = j / (float)tube * Mathf.PI * 2f; var n = c * Mathf.Cos(b) + new Vector3(0, 0, Mathf.Sin(b));
                    vs.Add(c * R + n * r); ns.Add(n); uv.Add(new Vector2(i / (float)seg * 6f, j / (float)tube));
                }
            }
            for (int i = 0; i < seg; i++) for (int j = 0; j < tube; j++)
                {
                    int a = i * (tube + 1) + j, b = a + tube + 1;
                    ts.Add(a); ts.Add(b); ts.Add(a + 1); ts.Add(b); ts.Add(b + 1); ts.Add(a + 1);
                }
            return Build("ring", vs, ns, uv, ts);
        }

        static Mesh MeshDisc(float r, int seg)
        {
            var vs = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) }; var ns = new List<Vector3> { Vector3.back }; var ts = new List<int>();
            for (int i = 0; i <= seg; i++) { float a = i / (float)seg * Mathf.PI * 2f; vs.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0)); ns.Add(Vector3.back); uv.Add(new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f)); }
            for (int i = 1; i <= seg; i++) { ts.Add(0); ts.Add(i + 1); ts.Add(i); }
            return Build("disc", vs, ns, uv, ts);
        }

        static Mesh MeshHipRoof(float w, float d, float h)
        {
            float hw = w / 2, hd = d / 2, ew = hw * 0.18f, ed = hd * 0.18f;
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var ts = new List<int>();
            Vector3[] b = { new Vector3(-hw, 0, -hd), new Vector3(hw, 0, -hd), new Vector3(hw, 0, hd), new Vector3(-hw, 0, hd) };
            Vector3[] t = { new Vector3(-ew, h, -ed), new Vector3(ew, h, -ed), new Vector3(ew, h, ed), new Vector3(-ew, h, ed) };
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4; var p0 = b[i]; var p1 = b[j]; var p2 = t[j]; var p3 = t[i];
                var n = Vector3.Cross(p1 - p0, p3 - p0).normalized;
                int s = vs.Count; vs.AddRange(new[] { p0, p1, p2, p3 }); for (int k = 0; k < 4; k++) ns.Add(n);
                uv.AddRange(new[] { new Vector2(0, 0), new Vector2(2, 0), new Vector2(2, 1), new Vector2(0, 1) });
                ts.AddRange(new[] { s, s + 3, s + 1, s + 1, s + 3, s + 2 });
                // underside so the roof is visible from below
                int u = vs.Count; vs.AddRange(new[] { p0, p1, p2, p3 }); for (int k = 0; k < 4; k++) ns.Add(-n);
                uv.AddRange(new[] { new Vector2(0, 0), new Vector2(2, 0), new Vector2(2, 1), new Vector2(0, 1) });
                ts.AddRange(new[] { u, u + 1, u + 3, u + 1, u + 2, u + 3 });
            }
            return Build("roof", vs, ns, uv, ts);
        }

        static Mesh Build(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
        {
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        // --- prefab assemblies ---
        static GameObject SavePrefab(GameObject go, string folder, string name)
        {
            string path = Art + "/Prefabs/" + folder + "/" + name + ".prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return saved;
        }

        static void BuildPortalPrefab(MatSet m, Mesh ring, Mesh ringThin, Mesh disc)
        {
            var g = new GameObject("Hub_Portal");
            var t = g.transform;
            // front faces -Z (south, toward the spawn). Origin = ground centre of the frame.
            Prim(PrimitiveType.Cube, t, "PlinthL", new Vector3(-5.9f, 0.65f, 0), new Vector3(3.7f, 1.3f, 4.0f), m.Ruin);
            Prim(PrimitiveType.Cube, t, "PlinthR", new Vector3(5.9f, 0.65f, 0), new Vector3(3.7f, 1.3f, 4.0f), m.Ruin);
            Prim(PrimitiveType.Cube, t, "PillarL", new Vector3(-5.9f, 7.15f, 0), new Vector3(2.7f, 11.7f, 3.0f), m.Carved);
            Prim(PrimitiveType.Cube, t, "PillarR", new Vector3(5.9f, 7.15f, 0), new Vector3(2.7f, 11.7f, 3.0f), m.Carved);
            Prim(PrimitiveType.Cube, t, "CapL", new Vector3(-5.9f, 13.2f, 0), new Vector3(3.3f, 0.6f, 3.6f), m.Limestone);
            Prim(PrimitiveType.Cube, t, "CapR", new Vector3(5.9f, 13.2f, 0), new Vector3(3.3f, 0.6f, 3.6f), m.Limestone);
            Prim(PrimitiveType.Cube, t, "Lintel", new Vector3(0, 14.7f, 0), new Vector3(16.6f, 2.4f, 3.4f), m.Carved);
            Prim(PrimitiveType.Cube, t, "LintelTop", new Vector3(0, 16.2f, 0), new Vector3(14.4f, 0.8f, 3.0f), m.Ruin);
            // carved rune bands on the front face (steady teal glow)
            Prim(PrimitiveType.Cube, t, "RuneBandLintel", new Vector3(0, 14.7f, -1.72f), new Vector3(14.2f, 1.1f, 0.08f), m.Rune, false);
            Prim(PrimitiveType.Cube, t, "RuneBandL", new Vector3(-5.9f, 7.4f, -1.55f), new Vector3(1.5f, 8.6f, 0.08f), m.Rune, false);
            Prim(PrimitiveType.Cube, t, "RuneBandR", new Vector3(5.9f, 7.4f, -1.55f), new Vector3(1.5f, 8.6f, 0.08f), m.Rune, false);
            // stepped buttress shoulders so the portal feels embedded in the pyramid, not stuck on it
            foreach (var sx in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, t, "Shoulder1", new Vector3(sx * 9.0f, 2.3f, 0.5f), new Vector3(3.6f, 4.6f, 3.8f), m.Ruin);
                Prim(PrimitiveType.Cube, t, "Shoulder2", new Vector3(sx * 9.6f, 5.8f, 0.6f), new Vector3(2.5f, 2.6f, 3.4f), m.Limestone);
                Prim(PrimitiveType.Cube, t, "Shoulder3", new Vector3(sx * 10.0f, 8.1f, 0.7f), new Vector3(1.7f, 2.2f, 3.0f), m.Moss);
            }
            // back wall inside the opening (the door sits in front of it)
            Prim(PrimitiveType.Cube, t, "DoorWall", new Vector3(0, 7.15f, 0.9f), new Vector3(8.7f, 11.7f, 0.9f), m.Damp);
            // doorway the players can approach: a threshold slab
            Prim(PrimitiveType.Cube, t, "Threshold", new Vector3(0, 0.12f, -1.2f), new Vector3(8.8f, 0.24f, 3.0f), m.Carved);
            // the glowing door + mechanical rings (rings turn very slowly via a small script-free approach: static)
            var discGo = new GameObject("PortalDisc"); discGo.transform.SetParent(t, false); discGo.transform.localPosition = new Vector3(0, 7.7f, 0.35f);
            discGo.AddComponent<MeshFilter>().sharedMesh = disc; discGo.AddComponent<MeshRenderer>().sharedMaterial = m.Portal;
            var r1 = new GameObject("RingOuter"); r1.transform.SetParent(t, false); r1.transform.localPosition = new Vector3(0, 7.7f, 0.05f);
            r1.AddComponent<MeshFilter>().sharedMesh = ring; r1.AddComponent<MeshRenderer>().sharedMaterial = m.Carved;
            var r2 = new GameObject("RingInner"); r2.transform.SetParent(t, false); r2.transform.localPosition = new Vector3(0, 7.7f, 0.2f);
            r2.AddComponent<MeshFilter>().sharedMesh = ringThin; r2.AddComponent<MeshRenderer>().sharedMaterial = m.Gold;
            // gems around the outer ring
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f + Mathf.PI / 8f;
                var gem = Prim(PrimitiveType.Sphere, t, "Gem" + i, new Vector3(Mathf.Cos(a) * 4.9f, 7.7f + Mathf.Sin(a) * 4.9f, -0.1f), new Vector3(0.42f, 0.42f, 0.42f), m.Glow, false);
            }
            // crown: face totem (kit statue) on the lintel
            var totem = Prefab("ST_Prop_Statue_Large_01");
            if (totem != null)
            {
                var c = (GameObject)PrefabUtility.InstantiatePrefab(totem, t); c.name = "CrownTotem";
                c.transform.localRotation = Quaternion.identity; c.transform.localScale = Vector3.one * 1.35f;
                c.transform.localPosition = new Vector3(0, 16.6f, 0.2f);
                foreach (var r in c.GetComponentsInChildren<Renderer>()) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = m.Carved; r.sharedMaterials = ms; }
            }
            // light
            var lg = new GameObject("PortalLight"); lg.transform.SetParent(t, false); lg.transform.localPosition = new Vector3(0, 7.7f, -3.5f);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.25f, 1f, 0.9f); l.range = 26f; l.intensity = 3.2f; l.shadows = LightShadows.None;
            SavePrefab(g, "Structures", "Hub_Portal");
        }

        static void BuildPavilionPrefabs(MatSet m, Mesh roof)
        {
            foreach (var kind in new[] { "Archive", "Equipment", "Quest", "Social" })
            {
                var g = new GameObject("Hub_Pavilion_" + kind); var t = g.transform;
                Prim(PrimitiveType.Cube, t, "Floor", new Vector3(0, 0.16f, 0), new Vector3(6.6f, 0.32f, 6.6f), m.Path);
                foreach (var sx in new[] { -2.9f, 2.9f }) foreach (var sz in new[] { -2.9f, 2.9f })
                        Prim(PrimitiveType.Cube, t, "Post", new Vector3(sx, 1.95f, sz), new Vector3(0.42f, 3.3f, 0.42f), m.Timber);
                Prim(PrimitiveType.Cube, t, "BeamN", new Vector3(0, 3.55f, 2.9f), new Vector3(6.4f, 0.3f, 0.34f), m.Timber, false);
                Prim(PrimitiveType.Cube, t, "BeamS", new Vector3(0, 3.55f, -2.9f), new Vector3(6.4f, 0.3f, 0.34f), m.Timber, false);
                Prim(PrimitiveType.Cube, t, "BeamE", new Vector3(2.9f, 3.55f, 0), new Vector3(0.34f, 0.3f, 6.4f), m.Timber, false);
                Prim(PrimitiveType.Cube, t, "BeamW", new Vector3(-2.9f, 3.55f, 0), new Vector3(0.34f, 0.3f, 6.4f), m.Timber, false);
                var roofGo = new GameObject("Roof"); roofGo.transform.SetParent(t, false); roofGo.transform.localPosition = new Vector3(0, 3.65f, 0);
                roofGo.AddComponent<MeshFilter>().sharedMesh = roof; roofGo.AddComponent<MeshRenderer>().sharedMaterial = m.Thatch;
                var rc = roofGo.AddComponent<MeshCollider>(); rc.sharedMesh = roof;
                switch (kind)
                {
                    case "Archive":   // relic plinths with floating teal gems + a stone slab shelf
                        for (int i = 0; i < 3; i++)
                        {
                            float x = -1.8f + i * 1.8f;
                            Prim(PrimitiveType.Cylinder, t, "Plinth" + i, new Vector3(x, 0.78f, 1.5f), new Vector3(0.9f, 0.46f, 0.9f), m.Carved);
                            Prim(PrimitiveType.Sphere, t, "RelicGem" + i, new Vector3(x, 1.75f, 1.5f), new Vector3(0.38f, 0.5f, 0.38f), m.Glow, false);
                        }
                        Prim(PrimitiveType.Cube, t, "Shelf", new Vector3(0, 1.0f, 2.55f), new Vector3(5.2f, 0.18f, 0.5f), m.Timber);
                        Prim(PrimitiveType.Cube, t, "Slab", new Vector3(0, 0.75f, -1.2f), new Vector3(3.2f, 0.9f, 0.9f), m.Ruin);
                        break;
                    case "Equipment": // work bench, weapon rack, crates, anvil block
                        Prim(PrimitiveType.Cube, t, "Bench", new Vector3(0, 0.95f, 2.2f), new Vector3(4.6f, 0.2f, 1.0f), m.Timber);
                        Prim(PrimitiveType.Cube, t, "BenchLegL", new Vector3(-2.1f, 0.5f, 2.2f), new Vector3(0.2f, 0.9f, 0.8f), m.Timber, false);
                        Prim(PrimitiveType.Cube, t, "BenchLegR", new Vector3(2.1f, 0.5f, 2.2f), new Vector3(0.2f, 0.9f, 0.8f), m.Timber, false);
                        Prim(PrimitiveType.Cube, t, "RackBack", new Vector3(-2.7f, 1.4f, -0.2f), new Vector3(0.12f, 1.8f, 2.8f), m.Timber);
                        for (int i = 0; i < 4; i++) Prim(PrimitiveType.Cylinder, t, "Staff" + i, new Vector3(-2.5f, 1.25f, -1.3f + i * 0.75f), new Vector3(0.09f, 1.15f, 0.09f), m.Gold, false, new Vector3(0, 0, 12));
                        Prim(PrimitiveType.Cube, t, "Crate1", new Vector3(2.0f, 0.62f, -2.0f), new Vector3(0.9f, 0.9f, 0.9f), m.Timber);
                        Prim(PrimitiveType.Cube, t, "Crate2", new Vector3(1.1f, 0.5f, -2.2f), new Vector3(0.65f, 0.65f, 0.65f), m.Timber);
                        Prim(PrimitiveType.Cube, t, "Anvil", new Vector3(0.2f, 0.62f, -0.8f), new Vector3(0.9f, 0.7f, 0.55f), m.Damp);
                        break;
                    case "Quest":     // notice board, bench, hanging cloth
                        Prim(PrimitiveType.Cube, t, "BoardPostL", new Vector3(-1.5f, 1.4f, 2.5f), new Vector3(0.18f, 2.2f, 0.18f), m.Timber);
                        Prim(PrimitiveType.Cube, t, "BoardPostR", new Vector3(1.5f, 1.4f, 2.5f), new Vector3(0.18f, 2.2f, 0.18f), m.Timber);
                        Prim(PrimitiveType.Cube, t, "Board", new Vector3(0, 1.75f, 2.5f), new Vector3(3.3f, 1.35f, 0.12f), m.Timber);
                        for (int i = 0; i < 4; i++) Prim(PrimitiveType.Cube, t, "Note" + i, new Vector3(-1.2f + i * 0.8f, 1.8f + (i % 2) * 0.2f, 2.42f), new Vector3(0.45f, 0.55f, 0.02f), m.Cloth, false);
                        Prim(PrimitiveType.Cube, t, "BenchSeat", new Vector3(0, 0.55f, -1.2f), new Vector3(3.0f, 0.16f, 0.7f), m.Timber);
                        Prim(PrimitiveType.Cube, t, "BenchLegL", new Vector3(-1.2f, 0.3f, -1.2f), new Vector3(0.14f, 0.5f, 0.6f), m.Ruin, false);
                        Prim(PrimitiveType.Cube, t, "BenchLegR", new Vector3(1.2f, 0.3f, -1.2f), new Vector3(0.14f, 0.5f, 0.6f), m.Ruin, false);
                        break;
                    case "Social":    // fire bowl + seating logs
                        Prim(PrimitiveType.Cylinder, t, "FireBowl", new Vector3(0, 0.62f, 0), new Vector3(1.1f, 0.3f, 1.1f), m.Ruin);
                        Prim(PrimitiveType.Sphere, t, "Ember", new Vector3(0, 0.98f, 0), new Vector3(0.55f, 0.28f, 0.55f), m.Glow, false);
                        for (int i = 0; i < 4; i++)
                        {
                            float a = i * 90f * Mathf.Deg2Rad + 0.4f;
                            Prim(PrimitiveType.Cylinder, t, "Seat" + i, new Vector3(Mathf.Cos(a) * 1.9f, 0.62f, Mathf.Sin(a) * 1.9f), new Vector3(0.7f, 0.3f, 0.7f), m.Timber);
                        }
                        var lg = new GameObject("FireLight"); lg.transform.SetParent(t, false); lg.transform.localPosition = new Vector3(0, 1.4f, 0);
                        var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.62f, 0.3f); l.range = 9f; l.intensity = 1.6f; l.shadows = LightShadows.None;
                        break;
                }
                SavePrefab(g, "Structures", "Hub_Pavilion_" + kind);
            }
        }

        static void BuildLanternPrefab(MatSet m)
        {
            var g = new GameObject("Hub_LanternPost"); var t = g.transform;
            Prim(PrimitiveType.Cylinder, t, "Pole", new Vector3(0, 1.3f, 0), new Vector3(0.22f, 1.3f, 0.22f), m.Timber);
            Prim(PrimitiveType.Cube, t, "Arm", new Vector3(0.35f, 2.5f, 0), new Vector3(0.8f, 0.1f, 0.1f), m.Timber, false);
            Prim(PrimitiveType.Cube, t, "Cage", new Vector3(0.7f, 2.25f, 0), new Vector3(0.32f, 0.42f, 0.32f), m.Gold, false);
            Prim(PrimitiveType.Sphere, t, "Flame", new Vector3(0.7f, 2.25f, 0), new Vector3(0.24f, 0.3f, 0.24f), m.Glow, false);
            var lg = new GameObject("Light"); lg.transform.SetParent(t, false); lg.transform.localPosition = new Vector3(0.7f, 2.2f, 0);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.45f, 1f, 0.9f); l.range = 7f; l.intensity = 1.1f; l.shadows = LightShadows.None;
            SavePrefab(g, "Props", "Hub_LanternPost");
        }
    }

    // =====================================================================================
    //  STAGE 2 - layout: plaza, path, stair, portal, pavilions, walls, pillars, spawn points
    // =====================================================================================
    static class Layout
    {
        public static string Run(MatSet m)
        {
            IndexPrefabs();
            var zones = Group("Layout");
            var plaza = Group("Plaza", zones); var path = Group("Path", zones); var portalG = Group("Portal", zones);
            var wings = Group("Wings", zones); var walls = Group("Walls", zones);
            float gy = GroundY(AxisX, 340f);

            // spawn plaza: big round carved paving + inner ring
            var p1 = Prim(PrimitiveType.Cylinder, plaza, "SpawnPlaza", new Vector3(AxisX, gy - 0.05f, SpawnZ), new Vector3(16f, 0.14f, 16f), m.Path);
            Prim(PrimitiveType.Cylinder, plaza, "SpawnInlay", new Vector3(AxisX, gy + 0.03f, SpawnZ), new Vector3(7.2f, 0.12f, 7.2f), m.Carved);
            Prim(PrimitiveType.Cylinder, plaza, "SpawnInlayCore", new Vector3(AxisX, gy + 0.07f, SpawnZ), new Vector3(2.2f, 0.12f, 2.2f), m.Rune);
            ClearCircle(AxisX, SpawnZ, 9.5f);

            // main promenade from plaza to stair
            Prim(PrimitiveType.Cube, path, "Promenade", new Vector3(AxisX, gy - 0.02f, (SpawnZ + 8f + StairZ0) / 2f), new Vector3(7f, 0.12f, StairZ0 - SpawnZ - 8f + 1f), m.Path);
            Clear(AxisX, (SpawnZ + StairZ0) / 2f, 8.5f, StairZ0 - SpawnZ);

            // relic fountain at mid court: basin, water, centre statue
            Prim(PrimitiveType.Cylinder, plaza, "FountainRim", new Vector3(AxisX, gy + 0.3f, WellZ), new Vector3(5.2f, 0.32f, 5.2f), m.Ruin);
            Prim(PrimitiveType.Cylinder, plaza, "FountainWater", new Vector3(AxisX, gy + 0.55f, WellZ), new Vector3(4.5f, 0.02f, 4.5f), m.Water, false);
            Put("ST_Prop_Statue_02", plaza, AxisX, WellZ, 180f, 1.05f, gy + 0.6f, m.Carved, 0f, null, true);
            ClearCircle(AxisX, WellZ, 4.2f);
            // side corridors from the promenade to the pavilion steps stay open
            Clear(AxisX, 339.6f, 30f, 5.2f);
            Clear(AxisX - 8.2f, 343f, 4.2f, 14f);
            Clear(AxisX + 8.2f, 343f, 4.2f, 14f);

            // stair + terrace + side cheeks
            int steps = 9; float run = (StairZ1 - StairZ0) / steps; float top = gy + 2.7f; float rise = (top - gy) / steps;
            for (int i = 0; i < steps; i++)
                Prim(PrimitiveType.Cube, portalG, "Step" + i, new Vector3(AxisX, gy + rise * (i + 0.5f) - 0.02f, StairZ0 + run * (i + 0.5f)), new Vector3(11.5f - i * 0.1f, rise + 0.04f, run + 0.04f), i % 2 == 0 ? m.Carved : m.Limestone);
            Prim(PrimitiveType.Cube, portalG, "Terrace", new Vector3(AxisX, top - 0.4f, StairZ1 + 2.1f), new Vector3(19f, 0.8f, 5.4f), m.Ruin);
            Prim(PrimitiveType.Cube, portalG, "CheekL", new Vector3(AxisX - 6.2f, gy + 1.0f, (StairZ0 + StairZ1) / 2f), new Vector3(1.2f, 2.1f, StairZ1 - StairZ0 + 1.2f), m.Moss, true, new Vector3(0, 0, 0));
            Prim(PrimitiveType.Cube, portalG, "CheekR", new Vector3(AxisX + 6.2f, gy + 1.0f, (StairZ0 + StairZ1) / 2f), new Vector3(1.2f, 2.1f, StairZ1 - StairZ0 + 1.2f), m.Moss);
            Clear(AxisX, (StairZ0 + 360f) / 2f, 21f, 360f - StairZ0);

            // the Expedition Portal
            var portal = Prefab2("Hub_Portal");
            if (portal != null)
            {
                var pg = (GameObject)PrefabUtility.InstantiatePrefab(portal, portalG);
                pg.transform.position = new Vector3(AxisX, top - 0.05f, PortalZ);
                pg.name = "ExpeditionPortal";
            }
            // vines framing the portal: hanging from the lintel and down the pillar edges (opening stays clear)
            foreach (var vx in new[] { -7.6f, -6.4f, 6.4f, 7.6f })
                Put("ST_Prop_Vine_0" + (3 + rng.Next(2)), portalG, AxisX + vx, PortalZ - 1.9f, 0f, 1.0f, top + 7.9f + (float)rng.NextDouble() * 0.6f);
            foreach (var vx in new[] { -9.6f, 9.6f })
                Put("ST_Prop_Vine_Wall_01", portalG, AxisX + vx, PortalZ - 1.3f, 180f, 1.9f, top + 0.2f);
            // flanking face totems (kit) + lanterns
            Put("ST_Prop_Statue_Large_01", portalG, AxisX - 11.5f, StairZ1 + 0.5f, 0f, 1.1f, top - 0.8f, m.Moss, 0f, null, true);
            Put("ST_Prop_Statue_Large_01", portalG, AxisX + 11.5f, StairZ1 + 0.5f, 0f, 1.1f, top - 0.8f, m.Moss, 0f, null, true);

            // pavilions: archive NW, equipment SW, quest NE, social SE
            var pav = new[] { ("Archive", -14.5f, 347f, 90f), ("Equipment", -14.5f, 335f, 90f), ("Quest", 14.5f, 347f, -90f), ("Social", 14.5f, 335f, -90f) };
            foreach (var (kind, dx, z, yaw) in pav)
            {
                var pf = Prefab2("Hub_Pavilion_" + kind); if (pf == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, wings);
                float x = AxisX + dx; float y = GroundY(x, z);
                go.transform.position = new Vector3(x, y - 0.1f, z); go.transform.rotation = Yaw(yaw); go.name = "Zone_" + kind;
                Clear(x, z, 8.6f, 8.6f);
                // low plinth and an approach step toward the promenade, so each zone has its own edge
                float side = dx < 0 ? 1f : -1f;
                Prim(PrimitiveType.Cube, wings, "Plinth_" + kind, new Vector3(x, y + 0.04f, z), new Vector3(7.6f, 0.2f, 7.6f), m.Ruin);
                Prim(PrimitiveType.Cube, wings, "Step_" + kind, new Vector3(x + side * 4.1f, y + 0.07f, z), new Vector3(1.0f, 0.26f, 3.4f), m.Limestone);
                if (kind == "Archive" || kind == "Quest")
                    foreach (var cz in new[] { -3.2f, 3.2f })
                        Put("ST_Prop_Vine_0" + (1 + rng.Next(2) * 2), wings, x - side * 3.3f, z + cz, 0f, 0.9f, y + 0.55f);
                if (kind == "Social")
                    for (int s = 0; s < 3; s++) Prim(PrimitiveType.Cube, wings, "SeatBlock", new Vector3(x + 1.2f * (s - 1), y + 0.35f, z - 4.9f), new Vector3(1.4f, 0.55f, 0.7f), m.Limestone);
            }
            // planters along the promenade: low stone beds with bushes and flowers (keeps a clear 3-4 m centre)
            foreach (var sx in new[] { -1f, 1f })
                foreach (var pz in new[] { 353.2f, 326.5f })
                {
                    float x = AxisX + sx * (pz > 340f ? 10.8f : 9.2f); float z = pz; float yy = GroundY(x, z);
                    Prim(PrimitiveType.Cube, path, "Planter", new Vector3(x, yy + 0.3f, z), new Vector3(2.6f, 0.6f, 4.8f), m.Ruin);
                    Put("SM_Env_Bush_0" + (1 + rng.Next(2)), path, x, z + (float)(rng.NextDouble() - 0.5), rng.Next(360), 0.8f, yy + 0.55f);
                    Put("SM_Env_Flowers_Flat_0" + (1 + rng.Next(3)), path, x, z - 1.8f, rng.Next(360), 1.0f, yy + 0.6f);
                }

            // low parapet walls along the river edge (south) and ruined side walls
            for (float x = AxisX - 22f; x <= AxisX + 24f; x += 4.6f)
            {
                if (Mathf.Abs(x - AxisX) < 7.5f) continue;      // open gap at the plaza
                float zz = 325.2f;
                if (!IsPlainGround(x, zz, out var wy) || wy < 59.4f) continue;
                float h = 0.7f + (float)rng.NextDouble() * 0.7f;   // ruined: uneven heights
                Prim(PrimitiveType.Cube, walls, "Parapet", new Vector3(x, wy + h / 2f - 0.1f, zz), new Vector3(4.1f, h, 0.9f), rng.Next(3) == 0 ? m.Moss : m.Ruin, true, new Vector3(0, (float)(rng.NextDouble() - 0.5) * 6f, 0));
                if (rng.Next(3) == 0) Prim(PrimitiveType.Cube, walls, "ParapetCap", new Vector3(x + 0.6f, wy + h + 0.15f, zz), new Vector3(1.6f, 0.3f, 1.05f), m.Limestone);
            }
            // broken pillars + columns lining the promenade (Pillar_01 intact, 04 broken)
            foreach (var sx in new[] { -1f, 1f })
                for (int i = 0; i < 3; i++)
                {
                    float z = 337f + i * 5.2f; float x = AxisX + sx * 6.2f;
                    string pn = (i == 1 && sx < 0) ? "ST_Env_Pillar_04" : "ST_Env_Pillar_01";
                    Put(pn, path, x, z, rng.Next(4) * 90f, 1.0f, GroundY(x, z), i % 2 == 0 ? m.Carved : m.Moss, 0f, new Vector3(1.4f, pn.EndsWith("04") ? 1.4f : 0.95f, 1.4f), true);
                }
            // lantern posts along the promenade
            var lant = Prefab2("Hub_LanternPost");
            if (lant != null)
                foreach (var sx in new[] { -1f, 1f })
                    for (int i = 0; i < 2; i++)
                    {
                        float z = 339f + i * 10f; float x = AxisX + sx * 4.4f;
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(lant, path); go.transform.position = new Vector3(x, GroundY(x, z), z);
                        go.transform.rotation = Yaw(sx < 0 ? 0f : 180f);
                    }
            // the pyramid bodies have no collider: add one so the portal terrace has a solid wall behind it
            string colLog = SolidifyTemples();
            // spawn points (re-uses the scene's existing spawnpoints object and its children)
            string spawnLog = MoveSpawns(gy);
            return "stage2: plaza, promenade, fountain, stair, portal, 4 pavilions, parapet, pillars, lanterns; " + spawnLog + "; " + colLog;
        }

        static string SolidifyTemples()
        {
            int added = 0;
            foreach (var n in new[] { "temple_scene", "temple_scene (1)", "temple_scene (2)" })
            {
                var t = GameObject.Find(n); if (t == null) continue;
                Renderer big = null; float bs = 0;
                foreach (var r in t.GetComponentsInChildren<Renderer>())
                {
                    if (r.name == "palm" || r.name.StartsWith("leaf") || r.name.StartsWith("Vert") || r.name.StartsWith("Plane.0") && r.bounds.size.y < 10f) continue;
                    float s = r.bounds.size.x * r.bounds.size.z; if (s > bs) { bs = s; big = r; }
                }
                if (big == null) continue;
                var mf = big.GetComponent<MeshFilter>();
                if (mf != null && big.GetComponent<Collider>() == null)
                { Undo.AddComponent<MeshCollider>(big.gameObject).sharedMesh = mf.sharedMesh; added++; }
            }
            var t1 = GameObject.Find("temple1");
            if (t1 != null && t1.GetComponent<Collider>() == null && t1.GetComponent<MeshFilter>() != null) { Undo.AddComponent<MeshCollider>(t1).sharedMesh = t1.GetComponent<MeshFilter>().sharedMesh; added++; }
            Physics.SyncTransforms();
            return added + " temple MeshColliders added";
        }

        static GameObject Prefab2(string n)
        {
            var g = AssetDatabase.FindAssets(n + " t:Prefab", new[] { Art + "/Prefabs" });
            foreach (var id in g) { var p = AssetDatabase.GUIDToAssetPath(id); if (Path.GetFileNameWithoutExtension(p) == n) return AssetDatabase.LoadAssetAtPath<GameObject>(p); }
            Debug.LogWarning("[Hub] assembly prefab missing: " + n); return null;
        }

        static string MoveSpawns(float gy)
        {
            var sp = GameObject.Find("spawnpoints");
            if (sp == null) return "no spawnpoints object found";
            int n = 0; float[] xs = { -5f, -2.5f, 0f, 2.5f, 5f };
            foreach (Transform c in sp.transform)
            {
                if (n >= xs.Length) break;
                float x = AxisX + xs[n]; float z = SpawnZ + 1.0f - Mathf.Abs(xs[n]) * 0.16f;
                Undo.RecordObject(c, "move spawn");
                c.position = new Vector3(x, gy + 0.15f, z); c.rotation = Quaternion.identity;
                var bc = c.GetComponent<Collider>(); if (bc != null) bc.enabled = false;
                var mr = c.GetComponent<MeshRenderer>(); if (mr != null) mr.enabled = false;
                n++;
            }
            return n + " spawn points moved to the plaza (facing +Z, the portal)";
        }
    }

    // =====================================================================================
    //  STAGE 3 - jungle: landmark trees, tree ring, bushes, grass, flowers, rocks, vines
    // =====================================================================================
    static class Jungle
    {
        static bool Ok(float x, float z, float margin, out float y)
        {
            y = 0;
            if (Blocked(x, z, margin)) return false;
            if (!IsPlainGround(x, z, out y)) return false;
            if (y < 59.3f || y > 61.5f) return false;   // river bank / slope
            return true;
        }

        public static string Run(MatSet m)
        {
            IndexPrefabs();
            var g = Group("Jungle"); var trees = Group("Trees", g); var shrubs = Group("Shrubs", g); var ground = Group("GroundCover", g); var rocks = Group("Rocks", g); var vines = Group("Vines", g);
            int n = 0;
            // landmark trees: two huge banyans and two root trees framing the court
            n += Landmark(trees, "ST_Env_Tree_Huge_01", 28f, 346f, 0f) ? 1 : 0;
            n += Landmark(trees, "ST_Env_Tree_Huge_01", 82f, 333f, 140f) ? 1 : 0;
            n += Landmark(trees, "ST_Env_Tree_Green_05", 77f, 356f, 60f) ? 1 : 0;
            n += Landmark(trees, "ST_Env_Tree_Green_02", 31f, 327f, 200f) ? 1 : 0;
            // medium tree ring
            string[] tn = { "ST_Env_Tree_Green_01", "ST_Env_Tree_Green_02", "ST_Env_Tree_Green_03", "ST_Env_Tree_Green_04", "ST_Env_Tree_Green_05" };
            n += Scatter(trees, tn, 14, 18f, 92f, 322f, 358f, 7.5f, 0.9f, 1.5f, 2.5f, null, 17f);
            // bushes (Meadow), tall grass, flowers
            n += Scatter(shrubs, new[] { "SM_Env_Bush_01", "SM_Env_Bush_02" }, 22, 20f, 90f, 323f, 358f, 3.4f, 0.9f, 1.4f, 1.0f);
            n += Scatter(ground, new[] { "SM_Env_Grass_Bush_01", "SM_Env_Grass_Tall_Clump_04", "SM_Env_Grass_Tall_Clump_05" }, 34, 20f, 90f, 323f, 358f, 2.6f, 0.9f, 1.6f, 0.5f);
            n += Scatter(ground, new[] { "SM_Env_Flowers_Flat_01", "SM_Env_Flowers_Flat_02", "SM_Env_Flowers_Flat_03" }, 36, 24f, 86f, 324f, 357f, 2.3f, 1.1f, 1.9f, 0.3f);
            n += Scatter(ground, new[] { "SM_Env_Wildflowers_01" }, 6, 24f, 86f, 324f, 357f, 3.5f, 1.2f, 1.8f, 0.4f);
            n += Scatter(ground, new[] { "SM_Env_Ground_Cover_01", "SM_Env_Ground_Cover_02", "SM_Env_Ground_Cover_03" }, 16, 20f, 90f, 323f, 358f, 2.4f, 1.0f, 1.6f, 0.4f);
            // rocks (bank + edges)
            n += Scatter(rocks, new[] { "SM_Env_Rock_01", "SM_Env_Rock_02", "SM_Env_Rock_03", "SM_Env_Rock_05" }, 12, 24f, 88f, 322f, 340f, 5f, 0.8f, 1.4f, 0.6f, m.Moss);
            n += Scatter(rocks, new[] { "SM_Env_Rock_Pile_03", "SM_Env_Rock_Pile_04" }, 3, 30f, 84f, 324f, 336f, 9f, 0.9f, 1.2f, 0.8f, m.Moss);
            // vines on the pyramid face behind the portal and on pavilion corners
            for (int i = 0; i < 9; i++)
            {
                float x = 34f + i * 4.9f; if (Mathf.Abs(x - AxisX) < 11f) continue;
                var v = Put("ST_Prop_Vine_Wall_01", vines, x, 359.2f, 180f, 1.6f, 59.9f + rng.Next(0, 3) * 0.6f);
                n += v != null ? 1 : 0;
            }
            return "stage3: " + n + " vegetation / rock / vine objects";
        }

        static bool Landmark(Transform parent, string prefab, float x, float z, float yaw)
        {
            if (!IsPlainGround(x, z, out var y) || y < 59.3f) { Debug.LogWarning("[Hub] landmark skipped (off ground / wet) " + x + "," + z); return false; }
            var go = Put(prefab, parent, x, z, yaw, 1f, y - 0.2f, null, 0f, null, true);
            if (go != null) ClearCircle(x, z, 6f);
            return go != null;
        }

        static int Scatter(Transform parent, string[] names, int count, float x0, float x1, float z0, float z1, float spacing, float sMin, float sMax, float margin, Material mat = null, float corridor = 0f)
        {
            int placed = 0, tries = 0; var pts = new List<Vector2>();
            while (placed < count && tries++ < count * 40)
            {
                float x = Mathf.Lerp(x0, x1, (float)rng.NextDouble()), z = Mathf.Lerp(z0, z1, (float)rng.NextDouble());
                if (!Ok(x, z, margin, out var y)) continue;
                if (corridor > 0f && Mathf.Abs(x - AxisX) < corridor && z < 357f) continue;   // keep the view to the portal open
                bool tooClose = false; foreach (var p in pts) if ((p.x - x) * (p.x - x) + (p.y - z) * (p.y - z) < spacing * spacing) { tooClose = true; break; }
                if (tooClose) continue;
                pts.Add(new Vector2(x, z));
                string n = names[rng.Next(names.Length)];
                float s = Mathf.Lerp(sMin, sMax, (float)rng.NextDouble());
                var go = Put(n, parent, x, z, (float)rng.NextDouble() * 360f, s, y - 0.08f, mat);
                if (go != null) placed++;
            }
            return placed;
        }
    }

    // =====================================================================================
    //  STAGE 4 - details: banners, torches, crystals, offerings, secrets
    // =====================================================================================
    static class Details
    {
        public static string Run(MatSet m)
        {
            IndexPrefabs();
            var g = Group("Details"); int n = 0;
            float top = GroundY(AxisX, 340f) + 2.7f;
            // banners on the stair cheeks (hang from timber posts)
            foreach (var sx in new[] { -1f, 1f })
                for (int i = 0; i < 2; i++)
                {
                    float x = AxisX + sx * 7.4f; float z = 352f + i * 4.0f;
                    Prim(PrimitiveType.Cube, g, "BannerPost", new Vector3(x, GroundY(x, z) + 2.4f, z), new Vector3(0.2f, 4.8f, 0.2f), m.Timber);
                    var b = Put("ST_Prop_Banner_0" + (1 + (i + (sx > 0 ? 1 : 0)) % 3), g, x, z - 0.2f, sx < 0 ? 90f : -90f, 0.7f, GroundY(x, z) + 1.2f + i * 0.8f);
                    n += b != null ? 2 : 1;
                }
            // torches with warm light at the stair foot and plaza edge
            foreach (var p in new[] { new Vector2(-4.5f, 349f), new Vector2(4.5f, 349f), new Vector2(-7.2f, 331f), new Vector2(7.2f, 331f) })
            {
                float x = AxisX + p.x, z = p.y; float y = GroundY(x, z);
                var t = Put("ST_Prop_Torch_01", g, x, z, 0f, 1.2f, y);
                if (t != null)
                {
                    var lg = new GameObject("TorchLight"); lg.transform.SetParent(t.transform, true); lg.transform.position = new Vector3(x, y + 2.3f, z);
                    var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.28f); l.range = 8f; l.intensity = 1.5f; l.shadows = LightShadows.None; n++;
                }
            }
            // teal crystals clustered at the base of the portal stairs and by the fountain (steady glow)
            foreach (var p in new[] { new Vector3(-9f, 0, 349.5f), new Vector3(9f, 0, 349.5f), new Vector3(-2.8f, 0, 343.5f), new Vector3(2.8f, 0, 343.5f) })
                for (int k = 0; k < 3; k++)
                {
                    float x = AxisX + p.x + (float)(rng.NextDouble() - 0.5) * 1.4f, z = p.z + (float)(rng.NextDouble() - 0.5) * 1.4f;
                    var c = Put("ST_Prop_Gem_03", g, x, z, (float)rng.NextDouble() * 360f, 2.2f + (float)rng.NextDouble() * 1.8f, GroundY(x, z) - 0.05f, m.Glow);
                    n += c != null ? 1 : 0;
                }
            // offerings + vases around the totems and pavilions
            for (int i = 0; i < 8; i++)
            {
                float x = AxisX + (i % 2 == 0 ? -1 : 1) * (9.5f + (float)rng.NextDouble() * 6f), z = 338f + (float)rng.NextDouble() * 13f;
                if (!IsPlainGround(x, z, out var y)) continue;
                if (Blocked(x, z, 0f) && Mathf.Abs(x - AxisX) > 8f) { /* inside pavilion rect: skip */ continue; }
                var v = Put("ST_Prop_Vase_0" + (1 + rng.Next(6)), g, x, z, (float)rng.NextDouble() * 360f, 1.1f, y);
                n += v != null ? 1 : 0;
            }
            // secrets: a rune stone hidden behind the archive, a collectible gem cache on the river bank, an overlook rock
            Put("SM_Prop_StoneRunes_02", g, 30f, 353.5f, 20f, 1.5f, GroundY(30f, 353.5f), m.Rune, 0f, null, true); n++;
            Put("SM_Prop_StoneArch_01", g, 66f, 325.6f, 0f, 1.3f, GroundY(66f, 325.6f), m.Moss, 0f, null, true); n++;
            Put("SM_Prop_StoneRunes_01", g, 74.5f, 326.5f, 200f, 1.4f, GroundY(74.5f, 326.5f), m.Rune, 0f, null, true); n++;
            for (int k = 0; k < 3; k++) { float x = 33f + k * 0.9f, z = 322.5f + k * 0.6f; var c = Put("ST_Prop_Gem_01", g, x, z, k * 40f, 2.4f, GroundY(x, z), m.Glow); n += c != null ? 1 : 0; }
            return "stage4: " + n + " detail objects (banners, torches, crystals, vases, secrets)";
        }
    }

    // =====================================================================================
    //  STAGE 6 - functional validation (read-only): spawn, routes, materials, collisions, budget
    // =====================================================================================
    [MenuItem("Tools/Reliquary/Hub/Validate Keepers Court")]
    public static void ValidateMenu() { Debug.Log(Validate()); }

    public static string Validate()
    {
        Physics.SyncTransforms();
        var sb = new System.Text.StringBuilder();
        var rt = GameObject.Find(RootName);
        if (rt == null) return "no hub root";
        // 1 spawn points: ground below, nothing overhead, not inside a collider
        var sp = GameObject.Find("spawnpoints"); int okSpawn = 0, nSpawn = 0;
        if (sp != null)
            foreach (Transform c in sp.transform)
            {
                nSpawn++;
                var p = c.position;
                bool grounded = Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out var gh, 2.0f);
                bool inside = Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.5f, 0.35f);
                bool roof = Physics.Raycast(p + Vector3.up * 1.6f, Vector3.up, 6f);
                if (grounded && !inside && !roof) okSpawn++;
                else sb.AppendLine("  spawn " + c.name + " problem: grounded=" + grounded + " inside=" + inside + " roofAbove=" + roof);
            }
        sb.AppendLine("spawn points OK: " + okSpawn + "/" + nSpawn);
        // 2 routes: walk waypoints and test a player capsule (0.35 radius) for blocking colliders
        Vector3[][] routes =
        {
            new[] { new Vector3(AxisX, 0, SpawnZ), new Vector3(AxisX - 3.7f, 0, 339f), new Vector3(AxisX - 3.7f, 0, 348f), new Vector3(AxisX, 0, StairZ0), new Vector3(AxisX, 0, StairZ1 + 1.5f), new Vector3(AxisX, 0, PortalZ - 2.5f) },
            new[] { new Vector3(AxisX, 0, SpawnZ + 4f), new Vector3(AxisX - 8f, 0, 335f), new Vector3(AxisX - 10.5f, 0, 335f) },    // equipment
            new[] { new Vector3(AxisX, 0, SpawnZ + 4f), new Vector3(AxisX + 8f, 0, 335f), new Vector3(AxisX + 10.5f, 0, 335f) },    // social
            new[] { new Vector3(AxisX, 0, 339.6f), new Vector3(AxisX - 8f, 0, 339.6f), new Vector3(AxisX - 8f, 0, 347f), new Vector3(AxisX - 10.5f, 0, 347f) },           // archive
            new[] { new Vector3(AxisX, 0, 339.6f), new Vector3(AxisX + 8f, 0, 339.6f), new Vector3(AxisX + 8f, 0, 347f), new Vector3(AxisX + 10.5f, 0, 347f) },           // quest
        };
        string[] names = { "spawn -> portal", "-> equipment", "-> social", "-> archive", "-> quest" };
        for (int r = 0; r < routes.Length; r++)
        {
            int blocked = 0; float len = 0; var w = routes[r];
            for (int i = 0; i + 1 < w.Length; i++)
            {
                float seg = Vector2.Distance(new Vector2(w[i].x, w[i].z), new Vector2(w[i + 1].x, w[i + 1].z)); len += seg;
                for (float t = 0; t <= seg; t += 0.5f)
                {
                    var q = Vector3.Lerp(w[i], w[i + 1], t / Mathf.Max(seg, 0.01f));
                    // surface height: highest collider top that is not tall scenery
                    float y = float.NegativeInfinity;
                    foreach (var h in Physics.RaycastAll(new Vector3(q.x, 63.0f, q.z), Vector3.down, 12f)) y = Mathf.Max(y, h.point.y);
                    if (float.IsNegativeInfinity(y)) { blocked++; continue; }
                    var cols = Physics.OverlapCapsule(new Vector3(q.x, y + 0.9f, q.z), new Vector3(q.x, y + 1.7f, q.z), 0.35f);   // bottom at +0.55 m: below that the controller steps
                    foreach (var c in cols) { if (c.name.StartsWith("ground")) continue; blocked++; sb.AppendLine("    blocked by " + c.name + " near " + q.ToString("F1")); break; }
                }
            }
            sb.AppendLine("route " + names[r] + ": " + (blocked == 0 ? "clear" : blocked + " blocked samples") + " (" + len.ToString("F0") + " m)");
        }
        // 3 materials: nothing missing or unsupported
        int rend = 0, missing = 0, unsupported = 0; long tris = 0; var meshes = new HashSet<Mesh>(); long uniqueTris = 0;
        foreach (var r in rt.GetComponentsInChildren<Renderer>(true))
        {
            rend++;
            foreach (var m in r.sharedMaterials) { if (m == null) missing++; else if (!m.shader.isSupported || m.shader.name.Contains("Hidden/InternalErrorShader")) unsupported++; }
            var mf = r.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh != null) { long t = mf.sharedMesh.triangles.Length / 3; tris += t; if (meshes.Add(mf.sharedMesh)) uniqueTris += t; }
        }
        sb.AppendLine("renderers: " + rend + ", missing materials: " + missing + ", unsupported shaders: " + unsupported);
        sb.AppendLine("triangles in hub (drawn): " + tris + ", unique meshes: " + meshes.Count + " (" + uniqueTris + " tris)");
        int lights = 0, shadowLights = 0; foreach (var l in rt.GetComponentsInChildren<Light>(true)) { lights++; if (l.shadows != LightShadows.None) shadowLights++; }
        sb.AppendLine("point lights: " + lights + " (with shadows: " + shadowLights + ")");
        int noCol = 0, withCol = 0;
        foreach (var r in rt.GetComponentsInChildren<MeshRenderer>(true)) { if (r.GetComponentInParent<Collider>() == null) noCol++; else withCol++; }
        sb.AppendLine("mesh renderers with collider: " + withCol + ", without: " + noCol + " (decor, vines, glow discs, foliage)");
        // 4 portal accessible: a point in front of the disc has line of sight from the plaza
        bool los = !Physics.Linecast(new Vector3(AxisX, GroundY(AxisX, SpawnZ) + 1.6f, SpawnZ + 3f), new Vector3(AxisX, GroundY(AxisX, SpawnZ) + 2.7f + 7.7f, PortalZ - 1f), out var hit) || hit.collider.transform.IsChildOf(rt.transform) && hit.collider.name.Contains("Portal");
        sb.AppendLine("portal visible from spawn plaza: " + los + (los ? "" : " (blocked by " + hit.collider.name + ")"));
        return sb.ToString();
    }

    // =====================================================================================
    //  STAGE 5 - water, atmosphere (ground tint, foliage tint, sky, light, fog) and fireflies
    // =====================================================================================
    static class Atmosphere
    {
        const string SkyMatPath = Art + "/Materials/Hub_DaySky.mat";

        public static string Run(MatSet m)
        {
            IndexPrefabs();
            var g = Group("Atmosphere"); var water = Group("Water");
            var log = new System.Text.StringBuilder("stage5:");
            log.Append(" river surface " + RiverSurface(water, m) + ";");
            log.Append(" pond " + Pond(water, m) + ";");
            log.Append(" ground tint " + TintGround() + ";");
            log.Append(" foliage tint " + TintFoliage() + ";");
            log.Append(" ring " + SoftenRing() + ";");
            Lighting();
            log.Append(" sky/light/fog set;");
            log.Append(" fireflies " + Fireflies(g) + ";");
            return log.ToString();
        }

        // A visible teal surface in the river corridor, built from the existing spline mesh's river sub-mesh.
        static string RiverSurface(Transform parent, MatSet m)
        {
            var src = GameObject.Find("WaterSpline");
            if (src == null) return "WaterSpline not found";
            var mesh = src.GetComponent<MeshFilter>().sharedMesh;
            if (mesh == null || mesh.subMeshCount < 2) return "unexpected water mesh";
            var nm = new Mesh { name = "Hub_RiverSurface", indexFormat = mesh.indexFormat };
            nm.vertices = mesh.vertices; nm.normals = mesh.normals; nm.uv = mesh.uv;
            nm.SetTriangles(mesh.GetTriangles(1), 0); nm.RecalculateBounds();
            string path = Art + "/Prefabs/Meshes/Hub_RiverSurface.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) { EditorUtility.CopySerialized(nm, old); nm = old; } else AssetDatabase.CreateAsset(nm, path);
            var go = new GameObject("RiverSurface");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(src.transform.position + new Vector3(0, 0.12f, 0), src.transform.rotation);
            go.transform.localScale = src.transform.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = nm;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m.Water; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return "from existing spline mesh (" + nm.triangles.Length / 3 + " tris)";
        }

        static string Pond(Transform parent, MatSet m)
        {
            // small lily pond on the east side of the court, between the social pavilion and the ring
            float cx = 79f, cz = 326f; float y = GroundY(cx, cz); if (y < 59.4f || y > 60.8f) return "skipped (ground y " + y + ")";
            Prim(PrimitiveType.Cylinder, parent, "PondWater", new Vector3(cx, y - 0.05f, cz), new Vector3(7.5f, 0.05f, 6.0f), m.Water, false);
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f; float x = cx + Mathf.Cos(a) * 3.9f, z = cz + Mathf.Sin(a) * 3.2f;
                Put("SM_Env_Rock_0" + (1 + rng.Next(3)), parent, x, z, rng.Next(360), 0.7f + (float)rng.NextDouble() * 0.5f, GroundY(x, z) - 0.15f, m.Moss);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = (float)rng.NextDouble() * 6.28f, r = (float)rng.NextDouble() * 2.2f;
                Put("SM_Env_Lillies_0" + (1 + rng.Next(3)), parent, cx + Mathf.Cos(a) * r, cz + Mathf.Sin(a) * r * 0.8f, rng.Next(360), 0.9f, y);
            }
            ClearCircle(cx, cz, 5f);
            return "lily pond at " + cx + "," + cz;
        }

        static string TintGround()
        {
            var gr = GameObject.Find("ground");
            if (gr == null) return "ground missing";
            var r = gr.GetComponentInChildren<Renderer>();
            string path = Art + "/Materials/Hub_Ground.mat";
            var cur = r.sharedMaterials[0];
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null && cur != null && cur.name == "ground") { mat = new Material(cur); AssetDatabase.CreateAsset(mat, path); }
            if (mat == null) return "kept " + (cur != null ? cur.name : "null");
            mat.SetColor("_BaseColor", new Color(0.52f, 0.68f, 0.40f));
            EditorUtility.SetDirty(mat);
            if (cur != mat)
            {
                Undo.RecordObject(r, "tint ground");
                var ms = r.sharedMaterials; ms[0] = mat; r.sharedMaterials = ms;
            }
            return "Hub_Ground applied (original 'ground' material untouched)";
        }

        static string SoftenRing()
        {
            var ring = GameObject.Find("circle_brick");
            if (ring == null) return "not found";
            var r = ring.GetComponent<Renderer>(); var src = r.sharedMaterial;
            string path = Art + "/Materials/Hub_RingSoft.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null && src != null && src.name == "magicground") { mat = new Material(src); AssetDatabase.CreateAsset(mat, path); }
            if (mat == null) return "kept";
            mat.SetFloat("_EmissionStrength", 0.3f); mat.SetColor("_Color", new Color(0.62f, 0.72f, 0.66f, 0f));
            EditorUtility.SetDirty(mat);
            if (r.sharedMaterial != mat) { Undo.RecordObject(r, "soften ring"); r.sharedMaterial = mat; }
            return "Hub_RingSoft applied (original magicground untouched)";
        }

        static string TintFoliage()
        {
            string path = Art + "/Materials/Hub_Foliage.mat";
            var atlas = AssetDatabase.FindAssets("SimpleTempleMaterial t:Material", new[] { Art + "/Kit" });
            if (atlas.Length == 0) return "atlas material missing";
            var srcMat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(atlas[0]));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(srcMat); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", new Color(0.55f, 0.78f, 0.45f)); mat.SetFloat("_Smoothness", 0.0f);
            EditorUtility.SetDirty(mat);
            int n = 0; var tr = root.Find("Jungle/Trees");
            if (tr != null)
                foreach (var r in tr.GetComponentsInChildren<Renderer>())
                {
                    var ms = r.sharedMaterials; bool ch = false;
                    for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name == srcMat.name) { ms[i] = mat; ch = true; }
                    if (ch) { r.sharedMaterials = ms; n++; }
                }
            // vines share the atlas but read orange: give them a green variant
            string vpath = Art + "/Materials/Hub_Vine.mat";
            var vm = AssetDatabase.LoadAssetAtPath<Material>(vpath);
            if (vm == null) { vm = new Material(srcMat); AssetDatabase.CreateAsset(vm, vpath); }
            vm.SetColor("_BaseColor", new Color(0.42f, 0.62f, 0.28f)); vm.SetFloat("_Smoothness", 0f); EditorUtility.SetDirty(vm);
            int nv = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.name.Contains("Vine")) continue;
                var ms = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name == srcMat.name) { ms[i] = vm; ch = true; }
                if (ch) { r.sharedMaterials = ms; nv++; }
            }
            return n + " tree renderers, " + nv + " vine renderers";
        }

        static void Lighting()
        {
            var sh = Shader.Find("Skybox/Procedural");
            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            if (sky == null && sh != null) { sky = new Material(sh); AssetDatabase.CreateAsset(sky, SkyMatPath); }
            if (sky != null)
            {
                sky.SetFloat("_SunSize", 0.045f); sky.SetFloat("_SunSizeConvergence", 5f); sky.SetFloat("_AtmosphereThickness", 0.95f);
                sky.SetColor("_SkyTint", new Color(0.42f, 0.62f, 0.78f)); sky.SetColor("_GroundColor", new Color(0.35f, 0.45f, 0.32f)); sky.SetFloat("_Exposure", 1.15f);
                EditorUtility.SetDirty(sky);
                RenderSettings.skybox = sky;
            }
            RenderSettings.ambientMode = (UnityEngine.Rendering.AmbientMode)1;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.64f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.48f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.24f, 0.15f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.60f, 0.76f, 0.70f); RenderSettings.fogDensity = 0.0042f;
            var sun = GameObject.Find("Directional Light");
            if (sun != null)
            {
                var l = sun.GetComponent<Light>(); Undo.RecordObject(l, "hub sun");
                l.color = new Color(1f, 0.93f, 0.78f); l.intensity = 1.6f; l.shadows = LightShadows.Soft;
            }
            DynamicGI.UpdateEnvironment();
        }

        static string Fireflies(Transform parent)
        {
            string tp = Art + "/Textures/Hub_Soft_Dot.png";
            if (!File.Exists(tp))
            {
                int N = 64; var px = new Color[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float d = Vector2.Distance(new Vector2(x, y) / N, new Vector2(.5f, .5f)) * 2f; float a = Mathf.Clamp01(1f - d); a *= a; px[y * N + x] = new Color(a, a, a, a); }
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false); t.SetPixels(px); t.Apply(); File.WriteAllBytes(tp, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.Refresh();
            }
            var dot = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            string mp = Art + "/Materials/Hub_Firefly.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(mat, mp); }
            mat.SetTexture("_BaseMap", dot); mat.SetColor("_BaseColor", new Color(0.7f, 1f, 0.75f, 1f));
            mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 2); mat.SetFloat("_ZWrite", 0);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.renderQueue = 3000; EditorUtility.SetDirty(mat);
            var go = new GameObject("Fireflies"); go.transform.SetParent(parent, false); go.transform.position = new Vector3(AxisX, 61.5f, 340f);
            var ps = go.AddComponent<ParticleSystem>(); var main = ps.main;
            main.loop = true; main.startLifetime = 9f; main.startSpeed = 0.15f; main.startSize = 0.16f; main.maxParticles = 90;
            main.startColor = new Color(0.75f, 1f, 0.6f, 1f); main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 10f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(44f, 5f, 34f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f); vel.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.2f); vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
            col.color = grad;
            var rend = go.GetComponent<ParticleSystemRenderer>(); rend.sharedMaterial = mat;
            return "ok";
        }

        /// <summary>Puts ground material, sky, ambient, fog and sun back to the pre-hub look.</summary>
        [MenuItem("Tools/Reliquary/Hub/Restore Original Sky and Ground")]
        public static void RestoreOriginal()
        {
            var gr = GameObject.Find("ground");
            Material orig = null;
            foreach (var id in AssetDatabase.FindAssets("ground t:Material", new[] { "Assets/_Game/Art" }))
            { var mm = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id)); if (mm != null && mm.name == "ground") orig = mm; }
            if (gr != null && orig != null) { var r = gr.GetComponentInChildren<Renderer>(); var ms = r.sharedMaterials; ms[0] = orig; r.sharedMaterials = ms; }
            var space = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Skybox/Space/spacecustom.mat");
            if (space != null) RenderSettings.skybox = space;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox; RenderSettings.fog = false;
            var sun = GameObject.Find("Directional Light"); if (sun != null) { var l = sun.GetComponent<Light>(); l.color = Color.white; l.intensity = 1.5f; l.shadows = LightShadows.Hard; }
            DynamicGI.UpdateEnvironment();
        }
    }
}
#endif
