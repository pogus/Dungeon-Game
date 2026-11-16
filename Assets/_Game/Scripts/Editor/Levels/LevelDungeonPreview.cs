using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Edit-mode preview of a generated level floor (Level_Dungeon builds its floor only at runtime, at y = -1200).
/// Tools/Reliquary/Levels/Preview Floor In Editor: pick level + seed, Generate, Frame, Clear.
///
/// The preview is built in a separate, never-saved scene ("Level_Dungeon_Preview") from copies of the Level_Dungeon
/// FloorManager + LevelDirector, so Level_Dungeon and Lobby_scene are not modified or dirtied. The preview scene is
/// closed automatically before Play, before a script reload and when the editor quits, so it can never leak into Play.
/// When the tool had to open Level_Dungeon itself, it makes that scene active while the preview is up (so the Scene view
/// shows the level's own skybox + ambient) and closes it again on Clear / before Play; a Level_Dungeon you opened
/// yourself is left alone.
/// </summary>
[InitializeOnLoad]
public class LevelDungeonPreview : EditorWindow
{
    const string ScenePath = "Assets/_Game/Scenes/Level_Dungeon.unity";
    const string PreviewName = "Level_Dungeon_Preview";
    const string KeyOpened = "FloorPreview.openedDungeon", KeyPrevActive = "FloorPreview.prevActive";

    int level = 1;
    int seed = 12345;

    static LevelDungeonPreview()
    {
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.ExitingEditMode) Clear(); };
        AssemblyReloadEvents.beforeAssemblyReload += Clear;
        EditorApplication.quitting += Clear;
    }

    [MenuItem("Tools/Reliquary/Levels/Preview Floor In Editor...")]
    static void Open() { GetWindow<LevelDungeonPreview>("Floor Preview"); }

    [MenuItem("Tools/Reliquary/Levels/Clear Floor Preview")]
    static void MenuClear() { Clear(); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Builds level N with a seed in a temporary scene (never saved, removed before Play). " +
                                "Same level + seed = the same floor as in the game.", MessageType.None);
        level = EditorGUILayout.IntSlider("Level", level, 1, Mathf.Max(1, LevelFlow.LevelCount));
        seed = EditorGUILayout.IntField("Seed", seed);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Random seed")) seed = Random.Range(1, int.MaxValue);
            GUI.enabled = !EditorApplication.isPlayingOrWillChangePlaymode;
            if (GUILayout.Button("Generate")) Debug.Log(Generate(level - 1, seed));
            GUI.enabled = true;
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Frame")) Frame();
            if (GUILayout.Button("Clear")) Clear();
        }
    }

    /// <summary>Builds the preview floor for a 0-based level index and seed, then frames the Scene view on it.</summary>
    public static string Generate(int levelIndex, int seed)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "[FloorPreview] Not in Play mode.";
        LevelDirector source = FindSourceDirector();
        if (source == null)
        {
            Scene opened = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            if (!opened.IsValid()) return "[FloorPreview] Could not open " + ScenePath;
            SessionState.SetBool(KeyOpened, true);
            source = FindSourceDirector();
            if (source == null) return "[FloorPreview] Level_Dungeon has no LevelDirector.";
        }
        var srcSo = new SerializedObject(source);
        var srcFloor = srcSo.FindProperty("floorManager").objectReferenceValue as FloorManager;
        if (srcFloor == null) return "[FloorPreview] LevelDirector has no FloorManager.";

        ClearPreviewScene();
        Scene active = SceneManager.GetActiveScene();
        Scene preview = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        preview.name = PreviewName;
        SceneManager.SetActiveScene(preview);
        var root = new GameObject(PreviewName);
        var fmGo = new GameObject("FloorManager (preview)");
        fmGo.transform.SetParent(root.transform, false);
        fmGo.transform.SetPositionAndRotation(srcFloor.transform.position, srcFloor.transform.rotation);
        var fm = fmGo.AddComponent<FloorManager>();
        EditorUtility.CopySerialized(srcFloor, fm);
        var ldGo = new GameObject("LevelDirector (preview)");
        ldGo.transform.SetParent(root.transform, false);
        var ld = ldGo.AddComponent<LevelDirector>();
        EditorUtility.CopySerialized(source, ld);
        var so = new SerializedObject(ld);
        so.FindProperty("floorManager").objectReferenceValue = fm;
        so.ApplyModifiedPropertiesWithoutUndo();

        // New objects go to the active scene first: keep the preview scene active while building so no other
        // scene gets dirtied.
        SceneManager.SetActiveScene(preview);
        try { ld.Generate(levelIndex, seed, 0); }
        finally { if (active.IsValid()) SceneManager.SetActiveScene(active); }
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags |= HideFlags.DontSave;
        if (active.IsValid()) SceneManager.SetActiveScene(active);
        // Show the level's own sky + ambient: the Scene view uses the ACTIVE scene's lighting settings. Only when this
        // tool opened Level_Dungeon (activating a scene does not dirty it; Clear restores the previous one).
        Scene dungeon = SceneManager.GetSceneByPath(ScenePath);
        if (SessionState.GetBool(KeyOpened, false) && dungeon.IsValid() && dungeon.isLoaded)
        {
            if (string.IsNullOrEmpty(SessionState.GetString(KeyPrevActive, ""))) SessionState.SetString(KeyPrevActive, active.path);
            SceneManager.SetActiveScene(dungeon);
        }
        Frame();
        int rooms = fm.CurrentGraph != null ? fm.CurrentGraph.Nodes.Count : 0;
        return $"[FloorPreview] Level {levelIndex + 1}, seed {seed}: {rooms} rooms, end room {ld.HasEndRoom}. Clear it with Tools/Reliquary/Levels/Clear Floor Preview.";
    }

    static LevelDirector FindSourceDirector()
    {
        foreach (var ld in Object.FindObjectsByType<LevelDirector>(FindObjectsInactive.Include))
            if (ld.gameObject.scene.name != PreviewName && ld.gameObject.scene.IsValid()) return ld;
        return null;
    }

    /// <summary>Removes the preview scene (and everything in it).</summary>
    public static void Clear()
    {
        ClearPreviewScene();
        RestoreScenes();
    }

    static void ClearPreviewScene()
    {
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.name == PreviewName && string.IsNullOrEmpty(s.path))
            {
                if (SceneManager.sceneCount == 1) { foreach (var go in s.GetRootGameObjects()) Object.DestroyImmediate(go); continue; }
                EditorSceneManager.CloseScene(s, true);
            }
        }
    }

    static void RestoreScenes()
    {
        string prev = SessionState.GetString(KeyPrevActive, "");
        if (!string.IsNullOrEmpty(prev))
        {
            Scene p = SceneManager.GetSceneByPath(prev);
            if (p.IsValid() && p.isLoaded) SceneManager.SetActiveScene(p);
            SessionState.EraseString(KeyPrevActive);
        }
        if (SessionState.GetBool(KeyOpened, false))
        {
            SessionState.EraseBool(KeyOpened);
            Scene d = SceneManager.GetSceneByPath(ScenePath);
            if (d.IsValid() && SceneManager.sceneCount > 1)
            {
                if (d.isDirty) Debug.LogWarning("[FloorPreview] Level_Dungeon has unsaved changes; left open.");
                else EditorSceneManager.CloseScene(d, true);
            }
        }
    }

    /// <summary>Frames the Scene view on the preview floor.</summary>
    public static void Frame()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.name != PreviewName) continue;
            bool any = false; Bounds b = default;
            foreach (var go in s.GetRootGameObjects())
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
            var view = SceneView.lastActiveSceneView;
            if (any && view != null) { view.Frame(b, false); view.Repaint(); }
        }
    }
}
