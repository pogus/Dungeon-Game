using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Multiplayer testing with ParrelSync. Launch a clone editor with
///   -executeMethod DevCloneAutoPlay.PlayGameScene [-character &lt;id&gt;]
/// and it opens the game scene and presses Play once scripts have compiled; DevNetworkStarter makes
/// the clone a local client of the main editor's host (press Play in Lobby_scene there first).
/// </summary>
public static class DevCloneAutoPlay
{
    private const string GameScene = "Assets/_Game/Scenes/Lobby_scene.unity";
    private const double SettleSeconds = 5.0;

    private static double readySince = -1;

    public static void PlayGameScene()
    {
        EditorApplication.update += WaitThenPlay;
    }

    // -executeMethod runs before the first compile/import has settled; entering Play then leaves
    // every game script "missing". Wait until the editor has been idle for a few seconds.
    private static void WaitThenPlay()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            readySince = -1;
            return;
        }
        if (readySince < 0) readySince = EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup - readySince < SettleSeconds) return;

        // A clone's Library is a copy; scripts moved in the original after the copy can still be
        // registered at their old paths here and load as "missing". Reimport those, then settle again.
        if (ReimportUnresolvedScripts() > 0)
        {
            readySince = -1;
            return;
        }

        EditorApplication.update -= WaitThenPlay;
        EditorSceneManager.OpenScene(GameScene);
        EditorApplication.isPlaying = true;
    }

    private static bool reimported;

    private static int ReimportUnresolvedScripts()
    {
        if (reimported) return 0;
        reimported = true;
        int count = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets/_Game", "Assets/PurrLobby" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            if (script != null && script.GetClass() != null) continue;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            count++;
        }
        if (count > 0) UnityEngine.Debug.Log($"[DevCloneAutoPlay] Reimported {count} unresolved scripts.");
        return count;
    }
}
