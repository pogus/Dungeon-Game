using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shirel.EchoRealms.Validation
{
    public static partial class EchoValidatorFixtures
    {
        static void BuildPresentation(Scene scene, RoomDefinition definition)
        {
            foreach (var id in new[] { "A", "B" })
            {
                var room = (GameObject)PrefabUtility.InstantiatePrefab(definition.RoomPrefab, scene);
                room.name = "Room " + id;
                room.transform.position = Vector3.right * (id == "A" ? 0f : 30f);
                var eye = new GameObject("Eye " + id).AddComponent<Camera>();
                eye.transform.position = room.transform.TransformPoint(new Vector3(-3.75f, 1.65f, -.7f));
                eye.transform.LookAt(room.transform.TransformPoint(new Vector3(-4.05f, 2f, 3.05f)));
                eye.clearFlags = CameraClearFlags.Skybox;
                eye.fieldOfView = 58;
                eye.enabled = false;
                eye.gameObject.AddComponent<EchoCameraLook>();

                var fill = Child(room.transform, "Room fill").gameObject.AddComponent<Light>();
                fill.transform.localPosition = new Vector3(-4.1f, 2.5f, .55f);
                fill.type = LightType.Point;
                fill.range = 5.2f;
                fill.intensity = 4;
                fill.color = new Color(.71f, .84f, 1f);
                fill.shadows = LightShadows.None;
                if (id == "B")
                {
                    var sign = Block(room.transform, "Late gate indicator", new Vector3(-3.38f, 1.5f, 2.9f),
                        new Vector3(.3f, .24f, .05f), Material("Amber", new Color(.97f, .53f, .11f)), false);
                    var action = Child(room.transform, "Late indicator action").gameObject.AddComponent<TempleRoomAction>();
                    action.transform.localPosition = new Vector3(-3.38f, 1.1f, 2.9f);
                    Set(action, edit =>
                    {
                        var sequence = edit.FindProperty("sequenceIndicators");
                        sequence.arraySize = 3;
                        sequence.GetArrayElementAtIndex(0).objectReferenceValue = null;
                        sequence.GetArrayElementAtIndex(1).objectReferenceValue = null;
                        sequence.GetArrayElementAtIndex(2).objectReferenceValue = sign;
                    });
                    sign.SetActive(false);
                }
            }
            var shared = new GameObject("Leaking light control").AddComponent<Light>();
            shared.type = LightType.Directional;
            shared.transform.rotation = Quaternion.Euler(30, 25, 0);
            shared.intensity = .8f;
            shared.enabled = false;
            if (!EditorSceneManager.SaveScene(scene, PlayScene)) throw new IOException("Unable to save the presentation fixture.");
        }

        [MenuItem("Tools/Reliquary/Echo B3/Arm presentation fixtures")]
        public static void ArmPlay()
        {
            RequireEditMode();
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(PlayScene);
            if (!scene) throw new InvalidOperationException("Run Build fixtures first.");
            if (!SessionState.GetBool(Armed, false))
                SessionState.SetString(Restore, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(Armed, true);
            EditorSceneManager.playModeStartScene = scene;
        }

        public static void RestorePlay()
        {
            if (!SessionState.GetBool(Armed, false)) return;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Restore, ""));
            SessionState.EraseString(Restore);
            SessionState.EraseBool(Armed);
        }

        static void StartPresentation()
        {
            if (!EditorApplication.isPlaying) return;
            bool priorBackground = Application.runInBackground;
            Application.runInBackground = true;
            var rows = new List<string> { "control,expected," + EchoValidation.CsvHeader };
            double began = EditorApplication.timeSinceStartup;
            int stage = 0;
            EchoValidation.InteractionWatch watch = null;

            void Save(string fixture, bool expected, EchoCheck result)
            {
                rows.Add(fixture + "," + (expected ? "PASS" : "FAIL") + "," + EchoValidation.Csv(result));
                File.WriteAllLines(Evidence + "/play_checks.csv", rows);
            }
            void Tick()
            {
                try
                {
                    if (!EditorApplication.isPlaying)
                    {
                        EditorApplication.update -= Tick;
                        Application.runInBackground = priorBackground;
                        return;
                    }
                    double age = EditorApplication.timeSinceStartup - began;
                    if (age < 1) return;
                    if (age > 25) throw new TimeoutException("B3 presentation run did not finish in 25 seconds.");
                    if (stage == 0)
                    {
                        var a = GameObject.Find("Eye A").GetComponent<Camera>();
                        var b = GameObject.Find("Eye B").GetComponent<Camera>();
                        var roomA = GameObject.Find("Room A");
                        var echo = roomA.GetComponent<EchoRealmRoom>();
                        var cool = echo.Profile;
                        var warm = Profile("WarmLook");
                        var fill = roomA.transform.Find("Room fill").GetComponent<Light>();
                        var spill = GameObject.Find("Leaking light control").GetComponent<Light>();
                        var original = fill.color;
                        void ChangeA()
                        {
                            Set(echo, edit => edit.FindProperty("profile").objectReferenceValue = warm);
                            fill.color = new Color(1f, .55f, .31f);
                        }
                        void RestoreA()
                        {
                            Set(echo, edit => edit.FindProperty("profile").objectReferenceValue = cool);
                            fill.color = original;
                            spill.enabled = false;
                        }
                        Save("room_local_light", true, EchoValidation.LightingPair(a, b, ChangeA, RestoreA, Evidence + "/light_reference"));
                        Save("light_spills_to_second_room", false, EchoValidation.LightingPair(a, b,
                            () => { ChangeA(); spill.enabled = true; }, RestoreA, Evidence + "/light_spill"));
                        stage++;
                        return;
                    }
                    if (stage == 1)
                    {
                        var a = GameObject.Find("Eye A").GetComponent<Camera>();
                        var action = GameObject.Find("Raise the alcove gate").GetComponent<TempleRoomAction>();
                        watch = new EchoValidation.InteractionWatch(a, null, Evidence + "/response_reference");
                        action.Interact();
                        stage++;
                    }
                    watch.Poll();
                    if (!watch.Finished) return;
                    if (stage == 2)
                    {
                        Save("gate_responds", true, watch.Write());
                        var b = GameObject.Find("Eye B").GetComponent<Camera>();
                        var late = GameObject.Find("Late indicator action").GetComponent<TempleRoomAction>();
                        watch = new EchoValidation.InteractionWatch(b, null, Evidence + "/response_late");
                        late.Interact();
                        stage++;
                        return;
                    }
                    Save("indicator_after_point_four_seconds", false, watch.Write());
                    File.WriteAllText(Evidence + "/play_complete.md", "Paired render comparisons and sampled interaction frames written.\n");
                    Finish();
                }
                catch (Exception exception)
                {
                    File.WriteAllText(Evidence + "/play_failure.md", exception.ToString());
                    Finish();
                }
            }

            void Finish()
            {
                EditorApplication.update -= Tick;
                Application.runInBackground = priorBackground;
                EditorApplication.ExitPlaymode();
            }

            EditorApplication.update += Tick;
        }
    }
}
