using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Shirel.EchoRealms.Grove
{
    /// B5b-3 fixed-pose Play captures (same poses before and after the art pass): the player is placed at a pose, the follow
    /// camera turned to a fixed yaw, and after a settle the real Play camera renders to a 960x540 PNG. Eye-height shots move
    /// the main camera itself for one render (player height 1.6 m over the ground). Also presses the survey stone (reveal
    /// at +3.0 / +5.5 s from the follow camera) and draws the shrine latch (closed, then open after 4.6 s, near and far).
    /// Begin(scene, outFolder, prefix). State crosses the Play domain reload through SessionState.
    [InitializeOnLoad]
    public static class ForgottenGroveB5b3Shots
    {
        const string Key = "B5b3.Shots";
        public static string Status => SessionState.GetString(Key + ".status", "idle");

        public static void Begin(string scenePath, string outFolder, string prefix)
        {
            if (EditorApplication.isPlaying) return;
            outFolder = Path.GetFullPath(outFolder);
            Directory.CreateDirectory(outFolder);
            SessionState.SetString(Key, outFolder + "|" + prefix);
            SessionState.SetString(Key + ".status", "entering");
            SessionState.SetInt(StudioWalkthroughRecorder.FixedFpsKey, 0);
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        static ForgottenGroveB5b3Shots()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode) return;
                var v = SessionState.GetString(Key, "");
                if (v == "") return;
                SessionState.EraseString(Key);
                var parts = v.Split('|');
                Run(parts[0], parts[1]);
            };
        }

        public static float GroundAt(float x, float z)
        {
            var hits = Physics.RaycastAll(new Vector3(x, 60, z), Vector3.down, 120, ~0, QueryTriggerInteraction.Ignore);
            var tile = hits.Where(h => h.collider.name.StartsWith("Tile_")).OrderBy(h => h.distance).ToArray();
            if (tile.Length > 0) return tile[0].point.y;
            var low = hits.Where(h => h.point.y < 20).OrderBy(h => h.distance).ToArray();
            return low.Length > 0 ? low[0].point.y : 0;
        }

        struct Shot
        {
            public string name; public Vector3 player; public Vector3 face; public float settle;
            public Vector3 eye; public bool eyeShot; public string action; public float after;
        }

        static List<Shot> Shots()
        {
            var s = new List<Shot>();
            Shot Follow(string n, float px, float pz, Vector3 face, float settle = 1.6f) => new Shot { name = n, player = new Vector3(px, 0, pz), face = face, settle = settle };
            Shot Eye(string n, float ex, float ez, Vector3 at) => new Shot { name = n, eyeShot = true, eye = new Vector3(ex, 0, ez), face = at, settle = .3f };
            // Inlet at player height (eye 1.6 m over the ground), before any interaction.
            s.Add(Eye("inlet_eye_wide", -22f, 11.2f, new Vector3(-31.5f, 2.2f, 11f)));
            s.Add(Eye("inlet_eye_pillar_south", -24.5f, 10.4f, new Vector3(-29.5f, 2.2f, 7.3f)));
            s.Add(Eye("inlet_eye_pillar_north", -25.5f, 11.8f, new Vector3(-29.5f, 2.2f, 14.7f)));
            s.Add(Follow("inlet_follow", -19f, 11.8f, new Vector3(-31f, 2f, 11f)));
            // Survey stone (follow camera), then the reveal from the same pose facing the rock face.
            s.Add(Follow("stone", -27.4f, 11.2f, new Vector3(-29f, 2f, 12.5f)));
            s.Add(new Shot { name = "reveal_t3.0", player = new Vector3(-27.4f, 0, 11.2f), face = new Vector3(-33.8f, 3.4f, 11.4f), settle = 1.6f, action = "stone", after = 3.0f });
            s.Add(new Shot { name = "reveal_t5.5", player = new Vector3(-27.4f, 0, 11.2f), face = new Vector3(-33.8f, 3.4f, 11.4f), settle = 0, after = 2.5f });
            s.Add(Eye("stone_eye", -27.1f, 10.4f, new Vector3(-29f, 2.2f, 12.5f)));
            // Shrine closed (far, at the latch), draw the latch, then open (at the latch, far).
            s.Add(Follow("shrine_closed_far", -24.2f, 11.8f, new Vector3(-24f, 2.6f, 16.3f)));
            s.Add(Follow("shrine_closed_side", -23.4f, 14.1f, new Vector3(-24.1f, 2.6f, 16.3f)));
            s.Add(Follow("shrine_closed", -24.15f, 14.25f, new Vector3(-24f, 2.6f, 16.3f)));
            s.Add(new Shot { name = "shrine_open", player = new Vector3(-24.15f, 0, 14.25f), face = new Vector3(-24f, 2.6f, 16.3f), settle = 0, action = "latch", after = 4.6f });
            s.Add(Follow("shrine_open_side", -23.4f, 14.1f, new Vector3(-24.1f, 2.6f, 16.3f)));
            s.Add(Follow("shrine_open_far", -24.2f, 11.8f, new Vector3(-24f, 2.6f, 16.3f)));
            s.Add(Eye("shrine_eye_open", -24f, 12.2f, new Vector3(-24f, 2.6f, 16.3f)));
            return s;
        }

        static void Run(string outFolder, string prefix)
        {
            var inv = CultureInfo.InvariantCulture;
            Application.runInBackground = true;
            var walker = Object.FindAnyObjectByType<PlayerController>();
            var cam = Camera.main;
            var follow = cam ? cam.GetComponent<CameraFollow>() : null;
            var stone = Object.FindAnyObjectByType<GroveSurveyStone>();
            var shrine = Object.FindAnyObjectByType<GroveShrine>();
            var latch = shrine ? shrine.GetComponentInChildren<TempleRoomAction>() : null;
            var echo = Object.FindAnyObjectByType<EchoRealmRoom>();
            if (echo && cam && !cam.TryGetComponent<EchoCameraLook>(out _)) cam.gameObject.AddComponent<EchoCameraLook>();
            var log = new StringBuilder();
            void Finish(string outcome)
            {
                EditorApplication.update -= Tick;
                PlayerController.TestMoveOverride = null;
                CameraFollow.TestLockLook = false;
                log.AppendLine(outcome);
                File.WriteAllText(Path.Combine(outFolder, prefix + "shots_log.txt"), log.ToString());
                SessionState.SetString(Key + ".status", outcome);
                Debug.Log("[B5b3 shots] " + outcome);
                EditorApplication.ExitPlaymode();
            }
            var cc = walker ? walker.GetComponent<CharacterController>() : null;
            var shots = Shots();
            int index = 0; float t0 = Time.realtimeSinceStartup, stepAt = -1, actionAt = -1; int phase = 0;
            if (!walker || !cam || !follow || !stone || !shrine || !latch) { Finish($"FAIL setup walker {walker} cam {cam} follow {follow} stone {stone} shrine {shrine} latch {latch}"); return; }
            PlayerController.TestMoveOverride = Vector2.zero;
            CameraFollow.TestLockLook = true;
            EditorApplication.update += Tick;

            void Place(Vector3 p)
            {
                float g = GroundAt(p.x, p.z);
                if (cc) cc.enabled = false;
                walker.transform.position = new Vector3(p.x, g + .05f, p.z);
                if (cc) cc.enabled = true;
            }

            void Capture(string name)
            {
                var rt = new RenderTexture(960, 540, 24) { hideFlags = HideFlags.DontSave };
                var prev = cam.targetTexture;
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
                var act = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(960, 540, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };
                tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = act;
                File.WriteAllBytes(Path.Combine(outFolder, prefix + name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
                log.AppendLine($"{Time.time:0.00} capture {prefix}{name} cam {cam.transform.position.ToString("F2")} player {walker.transform.position.ToString("F2")}");
            }

            void Tick()
            {
                try
                {
                    if (!EditorApplication.isPlaying || !walker) { Finish("FAIL play ended"); return; }
                    if (Time.realtimeSinceStartup - t0 > 900) { Finish("FAIL timeout"); return; }
                    if (Time.time < 1.5f) return;
                    if (index >= shots.Count) { Finish("PASS " + shots.Count + " shots"); return; }
                    var s = shots[index];
                    if (phase == 0)
                    {
                        if (!s.eyeShot && s.settle > 0) Place(s.player);
                        var d = s.face - (s.eyeShot ? s.eye : s.player);
                        if (!s.eyeShot) follow.TestSetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 12);
                        if (s.action == "stone") { stone.Interact(); actionAt = Time.time; log.AppendLine($"{Time.time:0.00} stone pressed"); }
                        if (s.action == "latch") { latch.Interact(); actionAt = Time.time; log.AppendLine($"{Time.time:0.00} latch drawn"); }
                        stepAt = Time.time; phase = 1; return;
                    }
                    float wait = s.action != null || (s.after > 0) ? s.after : s.settle;
                    if (Time.time - stepAt < wait) return;
                    if (s.eyeShot)
                    {
                        var keepP = cam.transform.position; var keepR = cam.transform.rotation;
                        float g = GroundAt(s.eye.x, s.eye.z);
                        var eye = new Vector3(s.eye.x, g + 1.6f, s.eye.z);
                        cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(s.face - eye));
                        var hidden = walker.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
                        foreach (var r in hidden) r.enabled = false;
                        Capture(s.name);
                        foreach (var r in hidden) r.enabled = true;
                        cam.transform.SetPositionAndRotation(keepP, keepR);
                    }
                    else Capture(s.name);
                    if (s.name.StartsWith("reveal")) log.AppendLine($"   reveal age {Time.time - stone.PressedAt:0.00} s");
                    if (s.name.StartsWith("shrine")) log.AppendLine($"   shrine open {shrine.Open:0.000} resolved {latch.Resolved}");
                    index++; phase = 0;
                }
                catch (System.Exception e) { Finish("FAIL exception " + e); }
            }
        }
    }
}
