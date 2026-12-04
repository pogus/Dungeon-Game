using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Shirel.EchoRealms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Shirel.EchoRealms.Grove
{
    /// B5b-2 evidence walk: one continuous Play walk south collar -> overlook -> west detour (survey stone, E, watch the
    /// reveal) -> shrine recess (draw the latch, watch the slab and niche) -> back east -> north collar, recorded by
    /// StudioWalkthroughRecorder at a fixed 30 fps. The camera yaw is turned smoothly (<= 75 deg/s, no SnapBehind cuts), so
    /// the mp4 can be checked for frame-to-frame luma. Writes &lt;out&gt;/timing.csv (per frame), &lt;out&gt;/walk_log.txt and
    /// capture PNGs (960x540). After the walk a late-join check re-enables GroveShrine with the latch already resolved and
    /// records how long the slab takes to be fully open.
    /// Begin(scene, outFolder). State crosses the Play domain reload through SessionState.
    [InitializeOnLoad]
    public static class ForgottenGroveB5b2Walk
    {
        const string Key = "B5b2.Walk";
        public static string Status => SessionState.GetString(Key + ".status", "idle");

        public static void Begin(string scenePath, string outFolder)
        {
            if (EditorApplication.isPlaying) return;
            outFolder = Path.GetFullPath(outFolder);
            Directory.CreateDirectory(outFolder);
            var frames = Path.Combine(outFolder, "frames");
            if (Directory.Exists(frames)) foreach (var f in Directory.GetFiles(frames)) File.Delete(f);
            SessionState.SetString(Key, outFolder);
            SessionState.SetString(Key + ".status", "entering");
            SessionState.SetInt(StudioWalkthroughRecorder.FixedFpsKey, 30);
            StudioWalkthroughRecorder.Arm(frames);
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        static ForgottenGroveB5b2Walk()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode) return;
                var outFolder = SessionState.GetString(Key, "");
                if (outFolder == "") return;
                SessionState.EraseString(Key);
                Run(outFolder);
            };
        }

        enum Kind { Move, Face, Interact, Wait, Capture, LateJoin }

        struct Step
        {
            public Kind kind; public Vector3 p; public string what; public float seconds; public bool run;
            public static Step Move(float x, float z, bool run = false) => new Step { kind = Kind.Move, p = new Vector3(x, 0, z), run = run };
            public static Step Face(Vector3 at) => new Step { kind = Kind.Face, p = at };
            public static Step Use(string what) => new Step { kind = Kind.Interact, what = what };
            public static Step Wait(float s) => new Step { kind = Kind.Wait, seconds = s };
            public static Step Shot(string name) => new Step { kind = Kind.Capture, what = name };
        }

        static List<Step> Route()
        {
            var s = new List<Step>();
            // route-v02-sn stops 0..28 (south collar, meadow, spillway, overlook gallery, down to the north meadow).
            float[] sn =
            {
                0, -36.5f, -1.56f, -33.1f, -3.571f, -29.929f, -5.514f, -26.786f, -6.75f, -23.375f, -7.75f, -19.875f, -7.25f, -16.25f,
                -5.878f, -12.733f, -3.392f, -9.667f, -1, -7, 1.517f, -4.586f, 4.506f, -2.529f, 7.556f, -.278f, 10.667f, 2.167f,
                13.05f, 4.81f, 13.6f, 5.2f, 16.56f, 7.84f, 19.52f, 10.48f, 21.9f, 12.6f, 22.5f, 16.2f, 21f, 15.6f, 22.5f, 16.2f,
                23.3f, 19.3f, 23.4f, 23.1f, 21.933f, 26.3f, 19.4f, 28.4f, 16.275f, 28.95f, 12.76f, 28.36f, 9.8f, 26.6f,
            };
            for (int i = 0; i < sn.Length; i += 2) s.Add(Step.Move(sn[i], sn[i + 1]));
            // West detour along ShrineTrack2 to the survey stone.
            foreach (var p in new[] { (10.4f, 24.2f), (8f, 20.2f), (3f, 18.2f), (-3f, 16.6f), (-10f, 14.2f), (-17f, 12.4f), (-23f, 11.4f), (-27.4f, 11.2f) })
                s.Add(Step.Move(p.Item1, p.Item2));
            s.Add(Step.Face(new Vector3(-29f, 2f, 12.5f)));
            s.Add(Step.Use("stone"));
            s.Add(Step.Face(new Vector3(-33.8f, 3.4f, 11.4f)));   // turn to the face while the plate drops and the ripple starts
            s.Add(Step.Wait(9.6f));
            s.Add(Step.Face(new Vector3(-29f, 2f, 12.5f)));
            s.Add(Step.Use("stone again"));                        // repeatable: a second press after the cycle
            s.Add(Step.Wait(1.2f));
            // Shrine recess.
            s.Add(Step.Move(-24.2f, 11.8f));
            s.Add(Step.Move(-24.15f, 14.25f));
            s.Add(Step.Face(new Vector3(-24f, 2.6f, 16.3f)));
            s.Add(Step.Shot("shrine_before"));
            s.Add(Step.Use("latch"));
            s.Add(Step.Wait(4.6f));
            s.Add(Step.Shot("shrine_open"));
            s.Add(Step.Face(new Vector3(-24f, 2.4f, 4f)));          // reverse angle: from the recess back out over the inlet
            s.Add(Step.Wait(1.2f));
            s.Add(Step.Shot("shrine_reverse"));
            // Back east and on to the north collar (route-v02-sn stops 29..33).
            foreach (var p in new[] { (-24.2f, 11.8f), (-17f, 12.4f), (-10f, 14.2f), (-3f, 16.6f), (3f, 18.2f), (8f, 20.2f), (10.4f, 24.2f), (9.8f, 26.6f),
                         (8.417f, 26.75f), (6.083f, 29.75f), (3.16f, 32.12f), (.533f, 34.733f), (0f, 37.5f) })
                s.Add(Step.Move(p.Item1, p.Item2));
            s.Add(new Step { kind = Kind.LateJoin });
            return s;
        }

        static void Run(string outFolder)
        {
            var inv = CultureInfo.InvariantCulture;
            const int Fps = 30;
            Application.runInBackground = true;
            var walker = Object.FindAnyObjectByType<PlayerController>();
            var cam = Camera.main;
            var follow = cam ? cam.GetComponent<CameraFollow>() : null;
            var interactor = Object.FindAnyObjectByType<DoorInteractor>();
            var stone = Object.FindAnyObjectByType<GroveSurveyStone>();
            var shrine = Object.FindAnyObjectByType<GroveShrine>();
            var latch = shrine ? shrine.GetComponentInChildren<TempleRoomAction>() : null;
            var echo = Object.FindAnyObjectByType<EchoRealmRoom>();
            if (echo && cam && !cam.TryGetComponent<EchoCameraLook>(out _)) cam.gameObject.AddComponent<EchoCameraLook>();
            var log = new StringBuilder();
            var timing = new StringBuilder("frame,t,step,x,y,z,camYaw,plateDisp,revealT,gripDisp,boltDisp,slabOpen,latchResolved\n");
            var faces = latch ? new SerializedObject(latch).FindProperty("pressFaces") : null;
            var grip = faces != null && faces.arraySize > 0 ? faces.GetArrayElementAtIndex(0).objectReferenceValue as Transform : null;
            var bolt = latch ? new SerializedObject(latch).FindProperty("movingPart").objectReferenceValue as Transform : null;
            Vector3 gripRest = grip ? grip.position : default, boltRest = bolt ? bolt.position : default;
            var route = Route();
            int index = 0, startFrame = Time.frameCount;
            float stepStart = 0, yaw = walker ? walker.transform.eulerAngles.y : 0, stuckSince = 0;
            Vector3 lastPos = walker ? walker.transform.position : Vector3.zero;
            float stonePressT = -1, latchPressT = -1;
            int lateJoinPhase = 0; float lateJoinT = 0;
            if (!walker || !cam || !follow || !interactor || !stone || !shrine || !latch)
            {
                Finish($"FAIL setup walker {walker} cam {cam} follow {follow} interactor {interactor} stone {stone} shrine {shrine} latch {latch}");
                return;
            }
            PlayerController.TestMoveOverride = Vector2.zero;
            CameraFollow.TestLockLook = true;
            follow.TestSetLook(yaw, 12);
            SessionState.SetString(Key + ".status", "walking");
            EditorApplication.update += Tick;

            float T() => (Time.frameCount - startFrame) / (float)Fps;

            void TurnToward(float target, float dt)
            {
                yaw = Mathf.MoveTowardsAngle(yaw, target, 75f * dt);
                follow.TestSetLook(yaw, 12);
            }

            void Capture(string name)
            {
                var rt = new RenderTexture(960, 540, 24) { hideFlags = HideFlags.DontSave };
                var prev = cam.targetTexture;
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
                var act = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(960, 540, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };
                tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = act;
                File.WriteAllBytes(Path.Combine(outFolder, name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
                log.AppendLine($"{T():0.00}s capture {name}");
            }

            void Finish(string outcome)
            {
                EditorApplication.update -= Tick;
                PlayerController.TestMoveOverride = null;
                PlayerController.TestRunOverride = false;
                CameraFollow.TestLockLook = false;
                log.AppendLine(outcome);
                Directory.CreateDirectory(outFolder);
                File.WriteAllText(Path.Combine(outFolder, "walk_log.txt"), log.ToString());
                File.WriteAllText(Path.Combine(outFolder, "timing.csv"), timing.ToString());
                SessionState.SetString(Key + ".status", outcome.Split('\n')[0]);
                Debug.Log("[B5b2 walk] " + outcome);
                EditorApplication.ExitPlaymode();
            }

            void Tick()
            {
                try
                {
                    if (!EditorApplication.isPlaying || !walker) { Finish("FAIL play ended"); return; }
                    float t = T(), dt = 1f / Fps;
                    var pos = walker.transform.position;
                    // Reveal sequence captures relative to the first press (0.2/1/2/4/7/9.5 s).
                    if (stonePressT >= 0)
                        foreach (var at in new[] { .2f, 1f, 2f, 4f, 7f, 9.5f })
                        {
                            float k = stonePressT + at;
                            if (t >= k && t - dt < k) Capture("reveal_t" + at.ToString("0.0", inv));
                        }
                    float reveal = stone.PressedAt > -1000 && Time.time - stone.PressedAt < 30 ? Time.time - stone.PressedAt : -1;
                    timing.Append(Time.frameCount - startFrame).Append(',').Append(t.ToString("0.000", inv)).Append(',').Append(index).Append(',')
                        .Append(pos.x.ToString("0.00", inv)).Append(',').Append(pos.y.ToString("0.00", inv)).Append(',').Append(pos.z.ToString("0.00", inv)).Append(',')
                        .Append(yaw.ToString("0.0", inv)).Append(',').Append(stone.PlateDisplacement.ToString("0.000", inv)).Append(',')
                        .Append(reveal.ToString("0.000", inv)).Append(',')
                        .Append(grip ? Vector3.Distance(grip.position, gripRest).ToString("0.000", inv) : "").Append(',')
                        .Append(bolt ? Vector3.Distance(bolt.position, boltRest).ToString("0.000", inv) : "").Append(',')
                        .Append(shrine.Open.ToString("0.000", inv)).Append(',').Append(latch.Resolved ? 1 : 0).Append('\n');

                    if (t < 1.5f) return;   // let the player settle on the ground
                    if (index >= route.Count) { Finish("PASS walk complete at " + pos.ToString("F2")); return; }
                    var step = route[index];
                    if (stepStart <= 0) { stepStart = t; stuckSince = t; lastPos = pos; }
                    void Next() { index++; stepStart = 0; PlayerController.TestMoveOverride = Vector2.zero; }

                    switch (step.kind)
                    {
                        case Kind.Move:
                        {
                            var flat = Vector3.ProjectOnPlane(step.p - pos, Vector3.up);
                            if (flat.magnitude < .45f) { log.AppendLine($"{t:0.00}s reached ({step.p.x:0.0},{step.p.z:0.0})"); Next(); return; }
                            if ((pos - lastPos).sqrMagnitude > .01f) { lastPos = pos; stuckSince = t; }
                            if (t - stuckSince > 6f) { Finish($"FAIL stuck before ({step.p.x:0.0},{step.p.z:0.0}) at {pos:F2}"); return; }
                            var dir = flat.normalized;
                            TurnToward(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, dt);
                            var fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                            PlayerController.TestRunOverride = step.run;
                            PlayerController.TestMoveOverride = new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, fwd)), Vector3.Dot(dir, fwd));
                            return;
                        }
                        case Kind.Face:
                        {
                            PlayerController.TestMoveOverride = Vector2.zero;
                            var d = step.p - pos;
                            float target = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                            TurnToward(target, dt);
                            if (Mathf.Abs(Mathf.DeltaAngle(yaw, target)) < 1f && t - stepStart > .5f) Next();
                            else if (t - stepStart > 6f) Next();
                            return;
                        }
                        case Kind.Interact:
                        {
                            IInteractable want = step.what.StartsWith("stone") ? stone : latch;
                            if (!ReferenceEquals(interactor.Current, want))
                            {
                                if (t - stepStart > 2f) { Finish($"FAIL no prompt for {step.what} at {pos:F2}, current {(interactor.Current != null ? interactor.Current.Prompt : "none")}"); return; }
                                return;
                            }
                            log.AppendLine($"{t:0.00}s prompt '{interactor.Current.Prompt}' -> E ({step.what}) at {pos:F2}");
                            interactor.Current.Interact();
                            if (step.what == "stone") stonePressT = t;
                            if (step.what == "latch") latchPressT = t;
                            Next();
                            return;
                        }
                        case Kind.Wait:
                            if (t - stepStart >= step.seconds) Next();
                            return;
                        case Kind.Capture:
                            Capture(step.what); Next();
                            return;
                        case Kind.LateJoin:
                        {
                            // Simulates a peer whose GroveShrine starts after the latch resolved: slab back to rest, disable,
                            // enable; OnEnable must snap it open (lateJoinWindow 0.5 s). Out of view (we are at the north collar).
                            if (lateJoinPhase == 0)
                            {
                                var slab = new SerializedObject(shrine).FindProperty("slab").objectReferenceValue as Transform;
                                shrine.enabled = false;
                                if (slab) slab.localPosition += Vector3.up * 1.62f * shrine.Open;
                                shrine.enabled = true;
                                lateJoinPhase = 1; lateJoinT = t;
                                return;
                            }
                            if (shrine.Open >= .999f)
                            {
                                log.AppendLine($"{t:0.00}s late join: GroveShrine re-enabled with the latch resolved -> fully open after {t - lateJoinT:0.000} s");
                                Next();
                            }
                            else if (t - lateJoinT > 2f) { Finish($"FAIL late join: slab open {shrine.Open:0.00} after 2 s"); return; }
                            return;
                        }
                    }
                }
                catch (System.Exception e) { Finish("FAIL exception " + e); }
            }
        }
    }
}
