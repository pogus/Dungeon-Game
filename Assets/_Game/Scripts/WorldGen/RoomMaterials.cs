using UnityEngine;

/// <summary>
/// Shared materials for generated room geometry.
///
/// Bug fixed 2026-11-15: RoomCreatorWindow and RoomShell gave every door-frame post its own `new Material(...)`.
/// Those materials were never saved as assets, so the prefab on disk kept an empty (null) material slot for every
/// post (2 per door, all 9 room prefabs) and the posts rendered magenta/invisible after a reload. In the editor the
/// marker material is now a real asset, created once at <see cref="DoorFrameMarkerPath"/>.
/// </summary>
public static class RoomMaterials
{
    public const string MaterialsFolder = "Assets/_Game/Rooms/Materials";
    public const string DoorFrameMarkerPath = MaterialsFolder + "/DoorFrameMarker.mat";

#if !UNITY_EDITOR
    static Material runtimeMarker;
#endif

    /// <summary>The orange door-frame marker material (a saved asset in the editor, a cached instance in a build).</summary>
    public static Material DoorFrameMarker
    {
        get
        {
#if UNITY_EDITOR
            return GetOrCreateAsset(DoorFrameMarkerPath, new Color(1f, 0.6f, 0.1f, 1f));
#else
            if (runtimeMarker == null) runtimeMarker = NewLit("DoorFrameMarker", new Color(1f, 0.6f, 0.1f, 1f));
            return runtimeMarker;
#endif
        }
    }

    public static Material NewLit(string name, Color color)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) return null;
        var m = new Material(sh) { name = name };
        m.SetColor("_BaseColor", color);
        return m;
    }

#if UNITY_EDITOR
    /// <summary>Loads a URP/Lit material asset, creating it (and its folder) with the given colour if missing.</summary>
    public static Material GetOrCreateAsset(string path, Color color, float smoothness = 0.2f)
    {
        var m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        string folder = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(folder);
        m = NewLit(System.IO.Path.GetFileNameWithoutExtension(path), color);
        if (m == null) return null;
        m.SetFloat("_Smoothness", smoothness);
        UnityEditor.AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void EnsureFolder(string path)
    {
        if (UnityEditor.AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        UnityEditor.AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
#endif
}
