using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Shirel.EchoRealms.Validation
{
    public static partial class EchoValidatorFixtures
    {
        const string StudioScene = Draft + "/StudioRoute.unity";
        const string StudioJob = "b3_echo_fixture";
        const string StudioVersion = "v01";
        const string StudioPending = "Echo.B3.StudioPending";
        const string StudioControl = "Library/RoomStudio/route-check.json";

        [Serializable] sealed class FixtureRoute
        {
            public string job = StudioJob, version = StudioVersion;
            public FixtureStop[] stops;
        }

        [Serializable] sealed class FixtureStop
        {
            public Vector3 point;
            public string invoke, capture;
            public bool shouldResolve = true;
        }

        static void BuildStudio(RoomDefinition def)
        {
            var prior = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var room = (GameObject)PrefabUtility.InstantiatePrefab(def.RoomPrefab, scene);
                AddWalkableApproaches(room.transform);
                var template = AssetDatabase.LoadAssetAtPath<GameObject>(EchoPlayerShape.Asset);
                var player = (GameObject)PrefabUtility.InstantiatePrefab(template, scene);
                player.transform.position = new Vector3(0, .05f, -4f);
                player.GetComponent<PlayerController>().EnableStudioLocalPlay();
                player.AddComponent<RoomStudioWalker>().SetReportPath("Library/RoomStudio/" + StudioJob + "/distance.txt");
                var eye = new GameObject("Studio Camera").AddComponent<Camera>();
                eye.tag = "MainCamera";
                eye.fieldOfView = 67f;
                eye.clearFlags = CameraClearFlags.SolidColor;
                eye.backgroundColor = new Color(.30f, .34f, .38f);
                eye.gameObject.AddComponent<AudioListener>();
                eye.gameObject.AddComponent<CameraFollow>().ConfigureStudioDistance(3.6f);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.40f, .40f, .40f);
                var key = new GameObject("Fixture key").AddComponent<Light>();
                key.type = LightType.Directional;
                key.transform.rotation = Quaternion.Euler(43f, 27f, 0f);
                key.intensity = .55f;
                if (!EditorSceneManager.SaveScene(scene, StudioScene)) throw new IOException("Unable to save Studio fixture.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (prior.IsValid() && prior.isLoaded) SceneManager.SetActiveScene(prior);
            }
        }

        static void AddWalkableApproaches(Transform room)
        {
            var support = AssetDatabase.LoadAssetAtPath<Material>(Draft + "/Ground.mat");
            var wall = AssetDatabase.LoadAssetAtPath<Material>(Draft + "/Limestone.mat");
            var approaches = Child(room, "Connected Studio approaches");
            foreach (int side in new[] { -1, 1 })
            {
                string face = side < 0 ? "South" : "North";
                room.Find("Shell/" + face + " exterior background").gameObject.SetActive(false);
                room.Find("Shell/" + face + " exterior sill").gameObject.SetActive(false);
                var root = Child(approaches, face + " approach");
                float z = side * 8.3f;
                Block(root, "Landing floor", new Vector3(0, -.14f, z), new Vector3(3.4f, .28f, 4.6f), support);
                Block(root, "Left side", new Vector3(-1.6f, 2f, z), new Vector3(.20f, 4f, 4.6f), wall);
                Block(root, "Right side", new Vector3(1.6f, 2f, z), new Vector3(.20f, 4f, 4.6f), wall);
                Block(root, "Ceiling", new Vector3(0, 4.1f, z), new Vector3(3.4f, .20f, 4.6f), wall);
                Block(root, "End wall", new Vector3(0, 2f, side * 10.5f), new Vector3(3, 4f, .20f), wall);
            }
        }

        [MenuItem("Tools/Reliquary/Echo B3/Arm Studio route")]
        public static void ArmStudio()
        {
            RequireEditMode();
            string scratch = RoomStudioTools.Jobs + "/" + StudioJob;
            Directory.CreateDirectory(scratch);
            var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(Draft + "/Reference.asset");
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(StudioScene);
            if (!def || !scene) throw new FileNotFoundException("Build the B3 fixtures first.");
            StudioRouteCheck.PrepareEcho(def, scratch + "/" + StudioVersion + "-echo");
            FixtureStop Stop(float x, float z, string capture = null, string invoke = null) =>
                new() { point = new Vector3(x, 0, z), capture = capture, invoke = invoke };
            var route = new FixtureRoute
            {
                stops = new[]
                {
                    Stop(0, -7.4f, "south-approach"), Stop(0, .45f), Stop(-3.75f, .45f), Stop(-3.75f, 1.65f, "gate", "Raise the alcove gate"),
                    Stop(-3.75f, 4.65f), Stop(-3.75f, .40f), Stop(0, .40f), Stop(0, 7.4f, "north-approach")
                }
            };
            string control = JsonUtility.ToJson(route, true);
            File.WriteAllText(Evidence + "/dispatch/studio_input.json", control);
            SessionState.SetBool(StudioPending, true);
            SessionState.SetString(StudioPending + ".scene", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(StudioPending + ".control_exists", File.Exists(StudioControl));
            if (File.Exists(StudioControl)) SessionState.SetString(StudioPending + ".control", File.ReadAllText(StudioControl));
            foreach (var old in Directory.GetFiles(scratch, StudioVersion + "-*"))
                if (!Path.GetFileName(old).StartsWith(StudioVersion + "-echo-edit") &&
                    !Path.GetFileName(old).StartsWith(StudioVersion + "-echo-mask")) File.Delete(old);
            StudioRouteCheck.ArmExistingScene(control);
            EditorSceneManager.playModeStartScene = scene;
        }

        [InitializeOnLoadMethod]
        static void FinishStudio()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (!SessionState.GetBool(StudioPending, false)) return;
                if (state == PlayModeStateChange.EnteredPlayMode)
                {
                    CameraFollow.TestLockLook = true;
                    return;
                }
                if (state != PlayModeStateChange.EnteredEditMode) return;
                CameraFollow.TestLockLook = false;
                string scratch = RoomStudioTools.Jobs + "/" + StudioJob;
                foreach (var path in Directory.GetFiles(scratch, StudioVersion + "-*"))
                {
                    string name = Path.GetFileName(path);
                    if (name.EndsWith(".txt")) name = Path.ChangeExtension(name, ".md");
                    File.Copy(path, Evidence + "/dispatch/studio_" + name, true);
                }
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(StudioPending + ".scene", ""));
                if (SessionState.GetBool(StudioPending + ".control_exists", false))
                    File.WriteAllText(StudioControl, SessionState.GetString(StudioPending + ".control", ""));
                else if (File.Exists(StudioControl)) File.Delete(StudioControl);
                SessionState.EraseBool(StudioPending);
                SessionState.EraseString(StudioPending + ".scene");
                SessionState.EraseBool(StudioPending + ".control_exists");
                SessionState.EraseString(StudioPending + ".control");
            };
        }
    }
}
