#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// P7 builder: Crystal_Pickup mesh + prefab, and CrystalSocket on OrbSocket_1..3 of P1_Platform.
/// Menu Tools/Reliquary/Hub/P7 Build Crystal Prefab. README: Assets/_Game/Art/Hub/Crystals/README.md
/// </summary>
public static class CrystalP7
{
    public const string Dir = "Assets/_Game/Art/Hub/Crystals";
    public const string PrefabPath = "Assets/_Game/Prefabs/Hub/Crystal_Pickup.prefab";
    const string MatPath = "Assets/_Game/Art/Hub/Platform/P1_Crystal.mat";

    [MenuItem("Tools/Reliquary/Hub/P7 Build Crystal Prefab")]
    public static void BuildPrefab()
    {
        Directory.CreateDirectory(Dir);
        var mesh = BuildMesh();
        var meshPath = Dir + "/Crystal_Pickup.asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (old != null) { EditorUtility.CopySerialized(mesh, old); mesh = old; EditorUtility.SetDirty(old); }
        else AssetDatabase.CreateAsset(mesh, meshPath);

        var root = new GameObject("Crystal_Pickup");
        var vis = new GameObject("Visual"); vis.transform.SetParent(root.transform, false);
        vis.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = vis.AddComponent<MeshRenderer>();
        mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var lightGo = new GameObject("GlowLight"); lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0, 0.9f, 0);
        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(0.25f, 0.95f, 1f); l.range = 3.5f; l.intensity = 0.6f; l.shadows = LightShadows.None;
        var sc = root.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 2.2f; sc.center = new Vector3(0, 0.9f, 0);
        var cp = root.AddComponent<CrystalPickup>();
        var so = new SerializedObject(cp);
        so.FindProperty("visual").objectReferenceValue = vis.transform;
        so.FindProperty("glowLight").objectReferenceValue = l;
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("P7 prefab saved " + PrefabPath + " verts=" + mesh.vertexCount);
    }

    /// <summary>Hexagonal crystal: 6 top facets, 6 side quads, 6 bottom facets = 24 tris, 72 verts (flat shaded). 1.1 m tall.</summary>
    static Mesh BuildMesh()
    {
        const int n = 6; const float r = 0.26f, yb = 0.2f, tip = 0.55f;
        var v = new System.Collections.Generic.List<Vector3>();
        System.Func<int, float, Vector3> ring = (i, y) => { float a = (i % n) * Mathf.PI * 2f / n; return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); };
        var top = new Vector3(0, tip, 0); var bot = new Vector3(0, -tip, 0);
        for (int i = 0; i < n; i++) { v.Add(top); v.Add(ring(i + 1, yb)); v.Add(ring(i, yb)); }
        for (int i = 0; i < n; i++)
        {
            Vector3 a0 = ring(i, yb), a1 = ring(i + 1, yb), b0 = ring(i, -yb), b1 = ring(i + 1, -yb);
            v.Add(a0); v.Add(a1); v.Add(b0);
            v.Add(a1); v.Add(b1); v.Add(b0);
        }
        for (int i = 0; i < n; i++) { v.Add(bot); v.Add(ring(i, -yb)); v.Add(ring(i + 1, -yb)); }
        var idx = new int[v.Count]; for (int i = 0; i < idx.Length; i++) idx[i] = i;
        var m = new Mesh { name = "Crystal_Pickup" };
        m.SetVertices(v); m.SetIndices(idx, MeshTopology.Triangles, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        var uv = new Vector2[v.Count]; m.uv = uv;
        return m;
    }

    /// <summary>Adds CrystalSocket to OrbSocket_1..3 under P1_Platform and wires the OrbAltar. Returns the count wired.</summary>
    public static int WireSockets()
    {
        var plat = GameObject.Find("P1_Platform");
        if (plat == null) return 0;
        var altar = plat.GetComponent<OrbAltar>();
        int n = 0;
        for (int i = 0; i < 3; i++)
        {
            var t = plat.transform.Find("OrbSocket_" + (i + 1));
            if (t == null) { foreach (var c in plat.GetComponentsInChildren<Transform>(true)) if (c.name == "OrbSocket_" + (i + 1)) { t = c; break; } }
            if (t == null) continue;
            var s = t.GetComponent<CrystalSocket>() ?? Undo.AddComponent<CrystalSocket>(t.gameObject);
            s.altar = altar; s.index = i; EditorUtility.SetDirty(s); n++;
        }
        return n;
    }
}
#endif
