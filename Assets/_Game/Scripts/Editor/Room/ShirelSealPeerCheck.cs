using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class ShirelSealPeerCheck
{
    private const string Pending = "Shirel.SealPeerPending";
    private const string SceneKey = Pending + ".Scene";
    private const string Root = "Library/RoomStudio/ShirelPool";
    private static readonly string[] Rooms = { "SealwrightsWorkshop", "SplitArchive" };
    private static readonly string[] Correct = { "Try rising stave stamp", "North archive seal" };
    private static readonly string[] Incorrect = { "Try comb stamp", "West archive seal" };
    private static bool client, background, requested;
    private static int stage;
    private static float started, resolvedAt;
    private static double deadline;
    private static string output;
    private static TempleRoomAction right, wrong;
    private static Transform moving;
    private static Vector3 initialPose;

    static ShirelSealPeerCheck()
    {
        EditorApplication.playModeStateChanged += OnState;
    }

    [MenuItem("Tools/Reliquary/Rooms/Check Shirel Seal Rooms Co-op")]
    private static void Host()
    {
        SessionState.SetBool(Pending, true);
        SessionState.SetString(SceneKey, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Game/Scenes/Lobby_scene.unity");
        EditorApplication.EnterPlaymode();
    }

    private static string Shared(string path) => Path.GetFullPath(Path.Combine(
        Application.dataPath.Replace("Dungeon-Game_clone_0", "Dungeon-Game"), "..", path));

    private static void OnState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            client = Application.dataPath.Contains("Dungeon-Game_clone_0") &&
                Environment.GetCommandLineArgs().Contains("-shirelsealcheck");
            if (!client && !SessionState.GetBool(Pending, false)) return;
            if (!client)
            {
                string run = "SealPeers-" + Guid.NewGuid().ToString("N");
                Directory.CreateDirectory(Shared(Root + "/" + run));
                File.WriteAllText(Shared(Root + "/peer-run.txt"), run);
            }
            output = Shared(Root + "/" + File.ReadAllText(Shared(Root + "/peer-run.txt")));
            background = Application.runInBackground;
            Application.runInBackground = true;
            deadline = EditorApplication.timeSinceStartup + 230;
            stage = 0;
            right = null;
            Log("Waiting for two UDP players");
            EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Pending, false))
        {
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(SceneKey, ""));
            SessionState.EraseString(SceneKey);
            SessionState.EraseBool(Pending);
        }
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) { Finish("FAIL timeout at stage " + stage); return; }
            if (stage == Rooms.Length) { Finish("PASS both seals stayed open on this peer"); return; }
            var actor = LevelSession.LocalPlayer();
            if (!actor || !LevelSession.Instance || !LevelSession.Instance.isSpawned ||
                UnityEngine.Object.FindObjectsByType<PlayerController>().Count(p => p.isSpawned) < 2)
                return;
            if (!LevelDirector.Instance)
            {
                if (!SceneManager.GetSceneByName("Level_Dungeon").isLoaded)
                    SceneManager.LoadScene("Level_Dungeon", LoadSceneMode.Additive);
                return;
            }
            if (!right)
            {
                Prepare(actor);
                return;
            }
            if (!File.Exists(Marker("ready", !client))) return;
            if (client && !requested && Time.time - started > 2.4f)
            {
                wrong.Interact();
                if (wrong.Resolved || !wrong.Prompt.Contains("Seal rejected"))
                { Finish("FAIL wrong seal feedback " + Rooms[stage]); return; }
                requested = true;
                right.Interact();
                right.Interact();
                Log("Clone tried the wrong seal then requested the right seal twice in " + Rooms[stage]);
            }
            if (!right.Resolved) return;
            if (resolvedAt < 0) resolvedAt = Time.time;
            if (Time.time - resolvedAt < 1.3f) return;
            if (moving.localPosition.y - initialPose.y < 2.5f || right.InteractRange >= 0)
            { Finish("FAIL open gate pose " + Rooms[stage]); return; }
            if (!File.Exists(Marker("done", client)))
            {
                Log("PASS serial " + (190 + stage) + " " + Rooms[stage] + " gate lifted and stayed open");
                File.WriteAllText(Marker("done", client), "");
            }
            if (!File.Exists(Marker("done", !client))) return;
            stage++;
            right = null;
        }
        catch (Exception error) { Finish(error.ToString()); }
    }

    private static void Prepare(PlayerController actor)
    {
        var config = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<FloorConfig>(
            "Assets/_Game/Levels/Level01_FloorConfig.asset"));
        var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>("Assets/_Game/Rooms/Definitions/" +
            Rooms[stage] + "_Room_Def.asset");
        var settings = new SerializedObject(config);
        var pool = settings.FindProperty("roomPool");
        pool.arraySize = 1;
        pool.GetArrayElementAtIndex(0).objectReferenceValue = definition;
        settings.FindProperty("mainPathLength").intValue = 1;
        settings.FindProperty("branchChance").floatValue = 0f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        var catalog = ScriptableObject.CreateInstance<LevelCatalog>();
        var catalogue = new SerializedObject(catalog);
        var levels = catalogue.FindProperty("levels");
        levels.arraySize = 1;
        levels.GetArrayElementAtIndex(0).objectReferenceValue = config;
        catalogue.ApplyModifiedPropertiesWithoutUndo();
        var director = LevelDirector.Instance;
        var fields = new SerializedObject(director);
        fields.FindProperty("catalog").objectReferenceValue = catalog;
        fields.ApplyModifiedPropertiesWithoutUndo();
        director.Generate(0, 1000, 190 + stage);
        var actions = UnityEngine.Object.FindObjectsByType<TempleRoomAction>();
        right = actions.Single(action => action.name == Correct[stage]);
        wrong = actions.Single(action => action.name == Incorrect[stage]);
        moving = (Transform)new SerializedObject(right).FindProperty("movingPart").objectReferenceValue;
        initialPose = moving.localPosition;
        var parent = right.transform.parent;
        var position = right.InteractPoint - parent.forward * 1.45f + parent.right * (client ? .25f : -.45f);
        position.y = parent.position.y + .08f;
        actor.TestTeleport(position, parent.eulerAngles.y);
        started = Time.time;
        resolvedAt = -1;
        requested = false;
        File.WriteAllText(Marker("ready", client), "");
    }

    private static string Marker(string type, bool peer) =>
        Path.Combine(output, $"{stage}-{type}-{(peer ? "client" : "host")}.txt");

    private static void Log(string line)
    {
        Debug.Log("[ShirelSealPeer] " + line);
        File.AppendAllText(Path.Combine(output, client ? "client.txt" : "host.txt"), line + Environment.NewLine);
    }

    private static void Finish(string line)
    {
        Log(line);
        Application.runInBackground = background;
        EditorApplication.update -= Tick;
        if (client) EditorApplication.Exit(0);
        else EditorApplication.ExitPlaymode();
    }
}
