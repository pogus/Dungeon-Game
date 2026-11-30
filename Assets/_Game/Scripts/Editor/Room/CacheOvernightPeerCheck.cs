using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class CacheOvernightPeerCheck
{
    private const string Pending = "Reliquary.OvernightCachePeer";
    private const string PreviousScene = Pending + ".PreviousScene";
    private static bool client;
    private static bool previousBackground;
    private static double deadline;
    private static float readyTime;
    private static bool releaseRequested, chestRequested, approachedChest;
    private static int rewards;
    private static TempleRoomAction release, chest;
    private static Transform hinge;

    static CacheOvernightPeerCheck()
    {
        EditorApplication.playModeStateChanged += OnState;
    }

    [MenuItem("Tools/Reliquary/Rooms/Check Overnight Cache Co-op Host")]
    private static void Begin()
    {
        SessionState.SetBool(Pending, true);
        SessionState.SetString(PreviousScene, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Game/Scenes/Lobby_scene.unity");
        EditorApplication.EnterPlaymode();
    }

    private static void OnState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            client = Application.dataPath.Contains("Dungeon-Game_clone_0") &&
                Environment.GetCommandLineArgs().Contains("-cacheovernightpeer");
            if (!client && !SessionState.GetBool(Pending, false)) return;
            previousBackground = Application.runInBackground;
            Application.runInBackground = true;
            deadline = EditorApplication.timeSinceStartup + 210;
            readyTime = 0;
            releaseRequested = chestRequested = approachedChest = false;
            rewards = 0;
            release = chest = null;
            Log("Waiting for both local UDP players.");
            EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Pending, false))
        {
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(PreviousScene, ""));
            SessionState.EraseString(PreviousScene);
            SessionState.EraseBool(Pending);
        }
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) { Finish("FAIL timeout. Release requested " + releaseRequested + ", chest requested " + chestRequested); return; }
            var actor = LevelSession.LocalPlayer();
            if (!actor || !LevelSession.Instance || !LevelSession.Instance.isSpawned) return;
            if (UnityEngine.Object.FindObjectsByType<PlayerController>().Count(p => p.isSpawned) < 2) return;
            if (!LevelDirector.Instance)
            {
                if (!SceneManager.GetSceneByName("Level_Dungeon").isLoaded)
                    SceneManager.LoadScene("Level_Dungeon", LoadSceneMode.Additive);
                return;
            }
            if (!release)
            {
                var config = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<FloorConfig>("Assets/_Game/Levels/Level01_FloorConfig.asset"));
                var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>("Assets/_Game/Rooms/StudioDrafts/20261121000000000000000000000001/v03/Definitions/Studio_Room_Def.asset");
                var settings = new SerializedObject(config);
                var pool = settings.FindProperty("roomPool");
                pool.arraySize = 1;
                pool.GetArrayElementAtIndex(0).objectReferenceValue = definition;
                settings.FindProperty("mainPathLength").intValue = 1;
                settings.FindProperty("branchChance").floatValue = 0;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var catalog = ScriptableObject.CreateInstance<LevelCatalog>();
                var catalogFields = new SerializedObject(catalog);
                var levels = catalogFields.FindProperty("levels");
                levels.arraySize = 1;
                levels.GetArrayElementAtIndex(0).objectReferenceValue = config;
                catalogFields.ApplyModifiedPropertiesWithoutUndo();
                var directorFields = new SerializedObject(LevelDirector.Instance);
                directorFields.FindProperty("catalog").objectReferenceValue = catalog;
                directorFields.ApplyModifiedPropertiesWithoutUndo();
                LevelDirector.Instance.Generate(0, 1000, 77);
                var actions = UnityEngine.Object.FindObjectsByType<TempleRoomAction>();
                release = actions.Single(a => a.name == "Cache Latch");
                chest = actions.Single(a => a.name == "Open chest");
                hinge = chest.transform.parent.Find("Chest lid hinge");
                var rewardHook = new UnityEngine.Events.UnityEvent();
                rewardHook.AddListener(() => rewards++);
                typeof(TempleRoomAction).GetField("onAuthoritativeResolve",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(chest, rewardHook);
                MoveNear(actor, release);
                return;
            }
            if (!release.Resolved)
            {
                if (client && Time.time >= readyTime && !releaseRequested)
                {
                    releaseRequested = true;
                    release.Interact();
                    Log("Clone requested grille release.");
                }
                return;
            }
            if (!chestRequested)
            {
                if (!approachedChest)
                {
                    approachedChest = true;
                    MoveNear(actor, chest);
                    return;
                }
                if (Time.time < readyTime) return;
                chestRequested = true;
                chest.Interact();
                chest.Interact();
                readyTime = Time.time + 3;
                Log("Requested chest twice.");
            }
            if (Time.time < readyTime || !chest.Resolved) return;
            bool pose = Quaternion.Angle(Quaternion.identity, hinge.localRotation) > 100;
            bool pass = pose && rewards == (client ? 0 : 1) && chest.InteractRange < 0;
            Finish((pass ? "PASS" : "FAIL") + " generated serial 77, seed 1000, two UDP players, grille resolved, chest stays open: " + pose + ", authority callbacks: " + rewards);
        }
        catch (Exception error) { Finish(error.ToString()); }
    }

    private static void MoveNear(PlayerController player, TempleRoomAction action)
    {
        var position = action.InteractPoint - action.transform.parent.right * 1.1f;
        position.y = action.transform.parent.position.y + .1f;
        player.TestTeleport(position, action.transform.parent.eulerAngles.y + 90f);
        readyTime = Time.time + 1.7f;
    }

    private static void Log(string line)
    {
        Debug.Log("[CachePeer] " + line);
        var project = Application.dataPath.Replace("Dungeon-Game_clone_0", "Dungeon-Game");
        var name = client ? "cache-peer-client.txt" : "cache-peer-host.txt";
        File.AppendAllText(Path.Combine(project, "../Library/RoomStudio/20261121000000000000000000000001", name), line + Environment.NewLine);
    }

    private static void Finish(string line)
    {
        Log(line);
        Application.runInBackground = previousBackground;
        EditorApplication.update -= Tick;
        if (client) EditorApplication.Exit(0);
        else EditorApplication.ExitPlaymode();
    }
}
