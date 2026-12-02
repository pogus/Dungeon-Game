using System.IO;
using System.Linq;
using System.Text;
using Shirel.EchoRealms.Validation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shirel.EchoRealms.Grove
{
    /// B5b-1 tool fixtures (LEDGER ER-30, ER-32). Each runs the old behaviour (expected FAIL) and the fixed one (expected PASS)
    /// on the same room and writes the result to evidence/B5b1/fixtures.
    public static class ForgottenGroveFixtures
    {
        const string Out = ForgottenGroveGreybox.LookEvidence + "/fixtures";
        const string V01 = "Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/v01/Definitions/Studio_Room_Def.asset";
        const string V02 = "Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/v02/Definitions/Studio_Room_Def.asset";

        /// ER-30: the route harness probed the skyline with both sockets open (B5a: FAIL on every Echo route); the sealed
        /// probe (as Studio validate and the generator) must PASS on the same v01 room.
        [MenuItem("Tools/Reliquary/Echo B5b/Fixture ER-30 route skyline seal")]
        public static string SkylineSeal()
        {
            Directory.CreateDirectory(Out);
            var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(V01);
            var checks = EchoValidation.WithRoom(def, room => new[]
            {
                EchoValidation.Skyline(room, Out + "/er30_unsealed"),
                RoomStudioCapabilities.SealedSkyline(room, Out + "/er30_sealed"),
            });
            string unsealed = checks[0].status, sealedS = checks[1].status;
            bool ok = unsealed.StartsWith("FAIL") && sealedS.StartsWith("PASS");
            string line = $"ER-30 {(ok ? "PASS" : "FAIL")}: unsealed probe {unsealed} ({checks[0].detail}); sealed probe {sealedS} ({checks[1].detail})";
            File.WriteAllText(Out + "/er30.txt", line + "\n");
            return line;
        }

        /// ER-32: before = the B5a harness pose (spawn 2 m inside), after = the fixed pose (spawn 4 m inside, neighbour stubs).
        /// Render the follow camera's start pose from the B5a walk (player 2 m inside the socket, camera 3.52 m behind and
        /// 2.25 m above the feet, outside the doorway) and count pixels where the room shell (Wall_*, Ceiling) is visible,
        /// by rendering with and without the shell renderers. Without stubs the camera sees the shell brick (B5a known
        /// issue 2); with the neighbour stubs the corridor must hide it.
        [MenuItem("Tools/Reliquary/Echo B5b/Fixture ER-32 spawn camera stubs")]
        public static string SpawnStubs()
        {
            Directory.CreateDirectory(Out);
            var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(V02);
            var active = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var sb = new StringBuilder();
            try
            {
                var room = (GameObject)PrefabUtility.InstantiatePrefab(def.RoomPrefab, scene);
                var cam = new GameObject("ER-32 camera").AddComponent<Camera>();
                SceneManager.MoveGameObjectToScene(cam.gameObject, scene);
                cam.scene = scene;
                cam.fieldOfView = 67; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.magenta;
                var rt = new RenderTexture(960, 540, 24);
                cam.targetTexture = rt;
                var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
                var shell = room.GetComponentsInChildren<Renderer>(true)
                    .Where(r => r.enabled && (r.name.StartsWith("Wall_") || r.name == "Ceiling")).ToArray();
                Color32[] Grab()
                {
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = null;
                    return tex.GetPixels32();
                }
                float Void(string file)
                {
                    foreach (var r in shell) r.enabled = false;
                    var without = Grab();
                    foreach (var r in shell) r.enabled = true;
                    var with = Grab();
                    File.WriteAllBytes(Out + "/" + file, tex.EncodeToPNG());
                    int n = 0;
                    for (int k = 0; k < with.Length; k++)
                        if (Mathf.Abs(with[k].r - without[k].r) + Mathf.Abs(with[k].g - without[k].g) + Mathf.Abs(with[k].b - without[k].b) > 24) n++;
                    return n / (960f * 540f);
                }
                float worstBefore = 0, worstAfter = 0;
                var sockets = room.GetComponentsInChildren<ConnectionSocket>();
                foreach (var s in sockets)
                {
                    var inward = Vector3.ProjectOnPlane(-s.WorldDirection, Vector3.up).normalized;
                    var spawn = s.WorldPosition + inward * 2f; // B5a harness spawn
                    cam.transform.SetPositionAndRotation(spawn - inward * 3.52f + Vector3.up * 2.25f, Quaternion.LookRotation(inward + Vector3.down * .18f));
                    float v = Void($"er32_before_{s.Side}.png");
                    worstBefore = Mathf.Max(worstBefore, v);
                    sb.Append($"{s.Side} before {v:P1}; ");
                }
                var stubs = RoomStudioPlayTest.AddNeighbourStubs(room);
                foreach (var s in sockets)
                {
                    var inward = Vector3.ProjectOnPlane(-s.WorldDirection, Vector3.up).normalized;
                    var spawn = s.WorldPosition + inward * 4f; // fixed harness spawn (>= 4 m)
                    cam.transform.SetPositionAndRotation(spawn - inward * 3.52f + Vector3.up * 2.25f, Quaternion.LookRotation(inward + Vector3.down * .18f));
                    float v = Void($"er32_after_{s.Side}.png");
                    worstAfter = Mathf.Max(worstAfter, v);
                    sb.Append($"{s.Side} after {v:P1}; ");
                }
                cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
                bool ok = worstBefore > .02f && worstAfter < .002f;
                string line = $"ER-32 {(ok ? "PASS" : "FAIL")}: shell pixels at the follow-camera start pose: {sb}";
                File.WriteAllText(Out + "/er32.txt", line + "\n");
                return line;
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
            }
        }
    }
}
