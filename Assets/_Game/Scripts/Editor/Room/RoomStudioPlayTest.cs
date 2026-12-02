using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

[InitializeOnLoad]
internal static class RoomStudioPlayTest
{
    private const string Restore = "Reliquary.RoomStudio.RestorePlayScene";
    private const string Pending = "Reliquary.RoomStudio.PlayScenePending";

    static RoomStudioPlayTest()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Pending, false)) return;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Restore, ""));
            SessionState.EraseBool(Pending);
            SessionState.EraseString(Restore);
        };
    }

    /// Optional one-shot hook run on the isolated test scene (room instance) before it is saved, e.g. darker lighting or socket backdrops.
    internal static Action<GameObject> SceneSetup;

    internal static void Start(RoomDefinition definition, string id, string version, bool startFromNorth = false)
    {
        var path = RoomStudioTools.CandidateFolder(id, version) + "/StudioPlayTest.unity";
        var active = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var room = (GameObject)PrefabUtility.InstantiatePrefab(definition.RoomPrefab, scene);
            var template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Player/PLAYER_master.prefab");
            if (!template) throw new InvalidOperationException("The game player prefab is missing.");
            var spawn = FindEntrance(room, template.GetComponent<CharacterController>(), startFromNorth);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(template, scene);
            player.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            player.GetComponent<PlayerController>().EnableStudioLocalPlay();
            player.AddComponent<RoomStudioWalker>().SetReportPath(
                Path.GetFullPath(Path.Combine(RoomStudioTools.Jobs, id, version + "-traversal.txt")));
            var camera = new GameObject("Studio Camera");
            camera.tag = "MainCamera";
            var eye = camera.AddComponent<Camera>();
            eye.fieldOfView = 67;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = RoomStudioTools.RoomViewBackground;
            camera.AddComponent<AudioListener>();
            camera.AddComponent<CameraFollow>().ConfigureStudioDistance(3.6f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = RoomStudioTools.RoomViewAmbient;
            RenderSettings.fog = false;
            if (room.TryGetComponent<Shirel.EchoRealms.EchoRealmRoom>(out var echo) && echo.Profile)
            {
                camera.AddComponent<Shirel.EchoRealms.EchoCameraLook>();
                if (echo.Profile.CameraSky) eye.clearFlags = CameraClearFlags.Skybox;
            }
            if (!echo || !echo.OwnsRoomLights)
            {
                AddFill("Studio key", RoomStudioTools.RoomViewKey, .55f);
                AddFill("Studio fill", RoomStudioTools.RoomViewFill, .32f);
            }
            SceneSetup?.Invoke(room);
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException("Could not save isolated play test.");
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
        }

        SessionState.SetString(Restore, EditorSceneManager.playModeStartScene ?
            AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) : "");
        SessionState.SetBool(Pending, true);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        EditorApplication.isPlaying = true;
    }

    private static Pose FindEntrance(GameObject room, CharacterController capsule, bool startFromNorth)
    {
        Physics.SyncTransforms();
        foreach (var socket in room.GetComponentsInChildren<ConnectionSocket>()
                     .OrderByDescending(s => s.Side == (startFromNorth ?
                         ConnectionSocket.WallSide.North : ConnectionSocket.WallSide.South)))
        {
            var inward = Vector3.ProjectOnPlane(-socket.WorldDirection, Vector3.up).normalized;
            if (inward == Vector3.zero) continue;
            for (float distance = 2; distance <= 5; distance += .5f)
            {
                var point = socket.WorldPosition + inward * distance;
                var hit = Physics.RaycastAll(point + Vector3.up * 1.2f, Vector3.down, 2.7f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => h.collider.transform.IsChildOf(room.transform) && h.normal.y > .65f)
                    .OrderBy(h => h.distance).FirstOrDefault();
                if (!hit.collider) continue;
                var spawn = hit.point + Vector3.up * .05f;
                float radius = capsule.radius - capsule.skinWidth * .5f;
                var center = spawn + capsule.center;
                var shaft = Vector3.up * (capsule.height * .5f - radius);
                if (Physics.OverlapCapsule(center - shaft, center + shaft, radius, ~0, QueryTriggerInteraction.Ignore)
                    .Any(c => c.transform.IsChildOf(room.transform))) continue;
                return new Pose(spawn, Quaternion.LookRotation(inward));
            }
        }
        throw new InvalidOperationException("No entrance has a clear, walkable spawn. Check floor collision and doorway clearance.");
    }

    private static void AddFill(string name, Vector3 rotation, float intensity)
    {
        var fill = new GameObject(name);
        fill.transform.rotation = Quaternion.Euler(rotation);
        var light = fill.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = intensity;
    }
}

