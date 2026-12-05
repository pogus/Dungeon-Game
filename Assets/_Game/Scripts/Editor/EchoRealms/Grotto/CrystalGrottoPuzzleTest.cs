using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Shirel.EchoRealms.Grotto
{
    /// B7b offline puzzle test in a candidate's StudioPlayTest (no LevelSession: the resonance runs its local path).
    /// Begin(scene, out): Play, stand east of the commit stone looking west past it at the hero, film 12 fps frames, then
    /// press A (tone change latency), a wrong commit (reset), tune A/B to the target, the right commit (solve, reward hook),
    /// and a second commit (ignored). Log -> out/offline_test.txt, frames -> out/film_offline/.
    [InitializeOnLoad]
    public static class CrystalGrottoPuzzleTest
    {
        const string Key = "B7b.GrottoPuzzle";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static string Status => SessionState.GetString(Key + ".status", "idle");

        public static void Begin(string scenePath, string outFolder)
        {
            if (EditorApplication.isPlaying) return;
            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>())
                if (w.GetType().Name.Contains("ConnectionApproval")) { SessionState.SetString(Key + ".status", "BLOCKED approval dialog open"); return; }
            SessionState.SetString(Key, Path.GetFullPath(outFolder));
            SessionState.SetString(Key + ".status", "entering");
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        static CrystalGrottoPuzzleTest()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode) return;
                var arg = SessionState.GetString(Key, "");
                if (arg == "") return;
                SessionState.EraseString(Key);
                Run(arg);
            };
        }

        static void Run(string outFolder)
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = Inv;
            Application.runInBackground = true;
            var host = Object.FindAnyObjectByType<GrottoResonance>();
            var walker = Object.FindAnyObjectByType<PlayerController>();
            var cam = Camera.main;
            var follow = cam ? cam.GetComponent<CameraFollow>() : null;
            var log = new StringBuilder($"B7b offline puzzle test utc {System.DateTime.UtcNow:s}\n");
            if (!host || !walker || !cam || !follow) { Finish($"FAIL setup host {host} walker {walker} cam {cam} follow {follow}"); return; }
            if (!cam.TryGetComponent<EchoCameraLook>(out _)) cam.gameObject.AddComponent<EchoCameraLook>();
            var feet = new Vector3(9.2f, 0, -.4f);
            if (Physics.Raycast(feet + Vector3.up * 8, Vector3.down, out var hit, 20, ~0, QueryTriggerInteraction.Ignore)) feet = hit.point + Vector3.up * .05f;
            float yaw = Mathf.Atan2(-15 - feet.x, 7 - feet.z) * Mathf.Rad2Deg;
            walker.TestTeleport(feet, yaw);
            PlayerController.TestMoveOverride = Vector2.zero;
            CameraFollow.TestLockLook = true;
            follow.TestSetLook(yaw, 10);
            string film = Path.Combine(outFolder, "film_offline");
            Directory.CreateDirectory(film);
            foreach (var f in Directory.GetFiles(film)) File.Delete(f);
            var rt = new RenderTexture(640, 360, 24) { hideFlags = HideFlags.DontSave };
            var img = new Texture2D(640, 360, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };
            var frameCsv = new StringBuilder("frame,t,mean_luma\n");
            int frames = 0; float nextFrame = 0;
            float t0 = Time.realtimeSinceStartup;
            int step = 0;
            GrottoResonanceControl watch = null; int watchFrom = -1; float watchAt = 0;
            GrottoResonance.RewardHookCount = 0;
            log.AppendLine($"start tones {Tones()} target {host.Target(0)}{host.Target(1)}{host.Target(2)} solved={host.IsSolved}");
            EditorApplication.update += Tick;

            string Tones() => $"{host.Tone(0)}{host.Tone(1)}{host.Tone(2)} shown {host.Resonator(0).ShownTone}{host.Resonator(1).ShownTone}{host.Resonator(2).ShownTone}";

            void Press(GrottoResonanceControl c, string what)
            {
                var src = c.GetComponent<AudioSource>();
                c.Interact();
                log.AppendLine($"t={T():0.00} press {what} -> tones {Tones()} solved={host.IsSolved} hook={GrottoResonance.RewardHookCount} event='{GrottoResonance.LastServerEvent}' " +
                               $"audioPlaying={(src && src.isPlaying)}");
            }

            float T() => Time.realtimeSinceStartup - t0;

            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                float t = T();
                if (watch && watch.ShownTone != watchFrom)
                {
                    log.AppendLine($"latency: {watch.name} shown tone {watchFrom}->{watch.ShownTone} after {(t - watchAt) * 1000:0} ms (same-frame apply offline)");
                    watch = null;
                }
                if (t >= nextFrame && frames < 400)
                {
                    nextFrame += 1f / 12;
                    var old = cam.targetTexture; var oldActive = RenderTexture.active;
                    cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                    img.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); img.Apply();
                    cam.targetTexture = old; RenderTexture.active = oldActive;
                    var px = img.GetPixels32(); double sum = 0;
                    for (int i = 0; i < px.Length; i += 7) sum += .2126 * px[i].r + .7152 * px[i].g + .0722 * px[i].b;
                    frameCsv.AppendLine($"{frames},{t:0.000},{sum / (px.Length / 7.0):0.00}");
                    File.WriteAllBytes(Path.Combine(film, $"f{frames++:0000}.png"), img.EncodeToPNG());
                }
                switch (step)
                {
                    case 0 when t > 1.5f:
                        watch = host.Resonator(0); watchFrom = watch.ShownTone; watchAt = t;
                        Press(host.Resonator(0), "A"); step++; break;
                    case 1 when t > 3.5f: Press(host.Commit, "commit (wrong: A diamond, B spire, C spire)"); step++; break;
                    case 2 when t > 6f: Press(host.Resonator(0), "A"); step++; break;
                    case 3 when t > 6.6f: Press(host.Resonator(1), "B"); step++; break;
                    case 4 when t > 7.2f: Press(host.Resonator(1), "B"); step++; break;
                    case 5 when t > 8.6f: Press(host.Commit, "commit (right)"); step++; break;
                    case 6 when t > 12.5f:
                        Press(host.Commit, "commit again (InteractRange<0 once solved)");
                        host.Press(GrottoResonance.CommitControl);
                        log.AppendLine($"t={T():0.00} direct host.Press(commit) -> hook={GrottoResonance.RewardHookCount} event='{GrottoResonance.LastServerEvent}'");
                        step++; break;
                    case 7 when t > 13.5f:
                        EditorApplication.update -= Tick;
                        TempleRoomAction reward = null;
                        foreach (var a in host.transform.root.GetComponentsInChildren<TempleRoomAction>(true)) if (a.name.StartsWith("Reward hook")) reward = a;
                        log.AppendLine($"end tones {Tones()} solved={host.IsSolved} rewardResolved={(reward ? reward.Resolved.ToString() : "?")} rewardHookCount={GrottoResonance.RewardHookCount} " +
                                       $"commitRange={host.Commit.InteractRange} frames={frames}");
                        bool pass = host.IsSolved && GrottoResonance.RewardHookCount == 1;
                        log.AppendLine(pass ? "RESULT PASS" : "RESULT FAIL");
                        File.WriteAllText(Path.Combine(outFolder, "offline_frames.csv"), frameCsv.ToString());
                        rt.Release();
                        PlayerController.TestMoveOverride = null;
                        CameraFollow.TestLockLook = false;
                        Finish(log.ToString());
                        return;
                }
            }

            void Finish(string text)
            {
                Directory.CreateDirectory(outFolder);
                File.WriteAllText(Path.Combine(outFolder, "offline_test.txt"), text);
                SessionState.SetString(Key + ".status", text.Contains("RESULT PASS") ? "PASS" : "FAIL");
                EditorApplication.isPlaying = false;
            }
        }
    }
}
