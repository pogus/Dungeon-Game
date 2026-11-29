using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class StudioJumpMeasurement
{
    public const string Output = "Library/RoomStudio/player-run-jump.json";
    const string Pending = "StudioJumpMeasurement.Pending";
    const string Restore = "StudioJumpMeasurement.Restore";
    [Serializable] public class Sample { public float time, distance, height; }
    [Serializable] public class Measurement
    {
        public string playerHash, measuredUtc;
        public float reach, apex, duration, runSpeed, gravity, fallMultiplier, capsuleHeight, radius, step;
        public List<Sample> samples = new();
    }
    static StudioJumpMeasurement()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
                EditorApplication.delayCall += Measure;
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Pending, false))
            {
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Restore, ""));
                SessionState.EraseBool(Pending);
            }
        };
    }
    [MenuItem("Tools/Reliquary/Rooms/Measure PLAYER Run Jump")]
    public static void Begin()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Stop Play and wait for compilation.");
        const string folder = "Assets/_Game/Rooms/StudioDrafts/20261128000000000000000000000002";
        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
        var active = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Measurement runway";
            floor.transform.position = new Vector3(0, -.5f, 0);
            floor.transform.localScale = new Vector3(12, 1, 60);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Player/PLAYER_master.prefab"), scene);
            player.transform.position = new Vector3(0, .05f, -20);
            player.GetComponent<PlayerController>().EnableStudioLocalPlay();
            var camera = new GameObject("Measurement Camera"); camera.tag = "MainCamera";
            camera.AddComponent<Camera>();
            camera.AddComponent<CameraFollow>().SetTarget(player.transform.Find("CameraTarget"));
            EditorSceneManager.SaveScene(scene, folder + "/JumpMeasurement.unity");
        }
        finally { EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(active); }
        SessionState.SetString(Restore, EditorSceneManager.playModeStartScene ? AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) : "");
        SessionState.SetBool(Pending, true);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(folder + "/JumpMeasurement.unity");
        EditorApplication.EnterPlaymode();
    }
    static void Measure()
    {
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        var capsule = player.GetComponent<CharacterController>();
        var settings = new SerializedObject(player);
        var data = new Measurement { playerHash = AssetDatabase.GetAssetDependencyHash("Assets/_Game/Player/PLAYER_master.prefab").ToString(), measuredUtc = DateTime.UtcNow.ToString("o"),
            capsuleHeight = capsule.height, radius = capsule.radius, step = capsule.stepOffset,
            runSpeed = settings.FindProperty("runSpeed").floatValue, gravity = settings.FindProperty("gravity").floatValue,
            fallMultiplier = settings.FindProperty("fallGravityMultiplier").floatValue };
        bool background = Application.runInBackground; Application.runInBackground = true;
        float start = Time.time, takeoff = 0;
        Vector3 origin = default;
        bool pressed = false, airborne = false;
        PlayerController.TestRunOverride = true;
        EditorApplication.update += Tick;
        void Finish()
        {
            EditorApplication.update -= Tick;
            PlayerController.TestMoveOverride = null; PlayerController.TestRunOverride = false;
            PlayerController.TestJumpPressed = PlayerController.TestJumpHeld = false;
            Application.runInBackground = background;
            EditorApplication.ExitPlaymode();
        }
        void Tick()
        {
            if (!EditorApplication.isPlaying || !player) { Finish(); return; }
            if (Time.time - start > 12) { File.WriteAllText(Output + ".failure.txt", "Jump did not finish"); Finish(); return; }
            var camera = Camera.main;
            var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            PlayerController.TestMoveOverride = new Vector2(Vector3.Dot(Vector3.forward, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(Vector3.forward, forward));
            if (!pressed && Time.time - start > 2)
            {
                origin = player.transform.position; takeoff = Time.time;
                PlayerController.TestJumpPressed = PlayerController.TestJumpHeld = true; pressed = true;
            }
            if (!pressed) return;
            float height = player.transform.position.y - origin.y;
            float distance = Vector3.ProjectOnPlane(player.transform.position - origin, Vector3.up).magnitude;
            data.samples.Add(new Sample { time = Time.time-takeoff, distance = distance, height = height });
            data.apex = Mathf.Max(data.apex, height);
            airborne |= height > .2f;
            if (!airborne || !capsule.isGrounded) return;
            data.reach = distance; data.duration = Time.time-takeoff;
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            File.WriteAllText(Output, JsonUtility.ToJson(data, true));
            Finish();
        }
    }
}
