using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Shirel.EchoRealms.Stag
{
    /// B8b evidence (pattern of EternalAutumnEvidence). Edit mode: TempleSweep (the seal surround is hidden from the main
    /// route, every spur, both doors and the 3.2 m camera eye; seen from the reveal spur). Play (StudioPlayTest, room at the
    /// origin, room coords = world):
    ///   Begin(scene, out, "walk-sn")  south spawn -> reading spur (shot) -> wade into the lake (shot) -> east shore -> drum
    ///                                 shore path (shot) -> through the ring -> north door
    ///   Begin(scene, out, "walk-ns")  north landing -> ring -> east shore -> south -> reveal spur into the seal cove (shot) -> south door
    ///   Begin(scene, out, "shots")    fixed-pose 960x540 renders of the views, then the offline puzzle: two drum rounds
    ///                                 (drum + reflection shots per state), a solve, seal reveal shots at 0.4/1/2/4.5 s, a
    ///                                 press after the solve (must be ignored). Writes puzzle_offline.txt.
    [InitializeOnLoad]
    public static class SanctuaryStagEvidence
    {
        const string Key = "B8b.Stag";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static string Status => SessionState.GetString(Key + ".status", "idle");
        static (string name, Vector3 eye, Vector3 target)[] Views => SanctuaryStagViews.Views;

        static bool IsTemple(Collider c) => c && c.transform.GetComponentsInParent<Transform>(true).Any(t => t.name.StartsWith("Temple seal"));

        /// Diagnostic before any scene switch: the editor's undo records (what dirtied the open scene).
        public static string UndoRecords()
        {
            var undo = new List<string>(); var redo = new List<string>();
            var m = typeof(Undo).GetMethod("GetRecords", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static, null, new[] { typeof(List<string>), typeof(List<string>) }, null);
            if (m == null) return "GetRecords not found";
            m.Invoke(null, new object[] { undo, redo });
            return $"undo ({undo.Count}): {string.Join(" | ", undo.Skip(System.Math.Max(0, undo.Count - 15)))}";
        }

        // ------------------------------------------------------------ temple sweep (edit mode)
        public static string TempleSweep(string version, string outCsv)
        {
            var root = PrefabUtility.LoadPrefabContents(SanctuaryStagBuilder.Folder(version) + "/Studio_Room.prefab");
            try
            {
                var physics = root.scene.GetPhysicsScene();
                Physics.SyncTransforms();
                var face = root.GetComponentsInChildren<Collider>(true).Where(IsTemple).ToArray();
                var surround = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Temple seal surround");
                float gy = surround ? root.transform.InverseTransformPoint(surround.position).y : 0;
                var targets = new List<Vector3>();
                for (float z = SanctuaryStagBuilder.SealZ - 2.8f; z <= SanctuaryStagBuilder.SealZ + 2.8f; z += .4f)
                    for (float y = gy + .2f; y <= gy + 3.7f; y += .35f) targets.Add(new Vector3(SanctuaryStagBuilder.SealX + .9f, y, z));
                var hits = new RaycastHit[64];
                float Ground(float x, float z)
                {
                    var o = root.transform.TransformPoint(new Vector3(x, 40, z));
                    int n = physics.Raycast(o, Vector3.down, hits, 80);
                    float best = float.NegativeInfinity;
                    for (int i = 0; i < n; i++)
                        if (hits[i].collider.name.StartsWith("Tile_") && hits[i].point.y > best) best = hits[i].point.y;
                    return float.IsNegativeInfinity(best) ? 0 : root.transform.InverseTransformPoint(new Vector3(0, best, 0)).y;
                }
                var eyes = new List<(string set, Vector3 eye)>();
                void Along(string set, Vector2[] pts, float step)
                {
                    for (int i = 1; i < pts.Length; i++)
                    {
                        int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(pts[i - 1], pts[i]) / step));
                        for (int k = i == 1 ? 0 : 1; k <= n; k++)
                        {
                            var q = Vector2.Lerp(pts[i - 1], pts[i], k / (float)n);
                            eyes.Add((set, new Vector3(q.x, Ground(q.x, q.y) + 1.6f, q.y)));
                        }
                    }
                }
                Along("main", SanctuaryStagBuilder.Main, 1f);
                Along("spurs", SanctuaryStagBuilder.SpurDrums, 1f); Along("spurs", SanctuaryStagBuilder.SpurRead, 1f);
                Along("reveal", SanctuaryStagBuilder.Reveal, 1f);
                eyes.Add(("door S", new Vector3(0, 1.75f, -44.2f)));
                eyes.Add(("door N", new Vector3(0, 1.75f, 44.2f)));
                foreach (var e in eyes.Where(e => e.set == "main" || e.set == "spurs").ToArray()) eyes.Add((e.set + " cam", e.eye + Vector3.up * 1.6f));

                var csv = new StringBuilder("set,x,y,z,visible_targets,of\n");
                var visible = new Dictionary<string, int>(); var stations = new Dictionary<string, int>();
                foreach (var (set, eye) in eyes)
                {
                    int seen = 0;
                    var we = root.transform.TransformPoint(eye);
                    foreach (var t in targets)
                    {
                        var wt = root.transform.TransformPoint(t);
                        var d = wt - we; float dist = d.magnitude;
                        if (physics.Raycast(we, d / dist, out var hit, dist + 1.2f) && IsTemple(hit.collider)) seen++;
                    }
                    csv.AppendLine($"{set},{eye.x.ToString("0.00", Inv)},{eye.y.ToString("0.00", Inv)},{eye.z.ToString("0.00", Inv)},{seen},{targets.Count}");
                    stations[set] = stations.GetValueOrDefault(set) + 1;
                    if (seen > 0) visible[set] = visible.GetValueOrDefault(set) + 1;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(outCsv));
                File.WriteAllText(outCsv, csv.ToString());
                var sb = new StringBuilder($"temple_hidden {version}: {targets.Count} targets on the seal surround ({face.Length} temple colliders); ");
                foreach (var k in stations.Keys) sb.Append($"{k}: {visible.GetValueOrDefault(k)}/{stations[k]} stations see it; ");
                bool pass = face.Length > 0 && stations.Keys.Where(k => k != "reveal").All(k => visible.GetValueOrDefault(k) == 0) && visible.GetValueOrDefault("reveal") > 0;
                return (pass ? "PASS " : "FAIL ") + sb;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ------------------------------------------------------------ Play runner
        public static void Begin(string scenePath, string outFolder, string mode)
        {
            if (EditorApplication.isPlaying) return;
            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>())
                if (w.GetType().Name.Contains("ConnectionApproval")) { SessionState.SetString(Key + ".status", "BLOCKED approval dialog open"); return; }
            outFolder = Path.GetFullPath(outFolder);
            Directory.CreateDirectory(outFolder);
            if (mode.StartsWith("walk"))
            {
                var frames = Path.Combine(outFolder, "frames_" + mode);
                if (Directory.Exists(frames)) foreach (var f in Directory.GetFiles(frames)) File.Delete(f);
                SessionState.SetInt(StudioWalkthroughRecorder.FixedFpsKey, 30);
                StudioWalkthroughRecorder.Arm(frames);
            }
            SessionState.SetString(Key, outFolder + "|" + mode);
            SessionState.SetString(Key + ".status", "entering " + mode);
            PlayFrom(scenePath);
        }

        /// Enter Play in `scenePath` WITHOUT replacing the open editor scene (it may hold unsaved changes): the Studio's own
        /// playModeStartScene route; RoomStudioPlayTest restores the previous start scene on EnteredEditMode.
        static void PlayFrom(string scenePath)
        {
            SessionState.SetString("Reliquary.RoomStudio.RestorePlayScene", EditorSceneManager.playModeStartScene ? AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) : "");
            SessionState.SetBool("Reliquary.RoomStudio.PlayScenePending", true);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
            EditorApplication.isPlaying = true;
        }

        /// Play cost through the Grove sampler (B5b1f) without its OpenScene(Single): same SessionState contract.
        public static void BeginCost(string scenePath, string pose, string prefix)
        {
            if (EditorApplication.isPlaying) return;
            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>())
                if (w.GetType().Name.Contains("ConnectionApproval")) { SessionState.SetString(Key + ".status", "BLOCKED approval dialog open"); return; }
            SessionState.SetString("B5b1f.PlayCost", Path.GetFullPath(prefix) + "|" + pose);
            SessionState.SetString("B5b1f.PlayCost.status", "entering " + System.DateTime.UtcNow.ToString("s"));
            PlayFrom(scenePath);
        }

        static SanctuaryStagEvidence()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode) return;
                var arg = SessionState.GetString(Key, "");
                if (arg == "") return;
                SessionState.EraseString(Key);
                var parts = arg.Split('|');
                Run(parts[0], parts[1]);
            };
        }

        enum Kind { Move, Face, Wait, Capture }
        struct Step
        {
            public Kind kind; public Vector3 p; public string what; public float seconds;
            public static Step Move(Vector2 q) => new() { kind = Kind.Move, p = new Vector3(q.x, 0, q.y) };
            public static Step Move(float x, float z) => new() { kind = Kind.Move, p = new Vector3(x, 0, z) };
            public static Step Face(float x, float y, float z) => new() { kind = Kind.Face, p = new Vector3(x, y, z) };
            public static Step Wait(float s) => new() { kind = Kind.Wait, seconds = s };
            public static Step Shot(string n) => new() { kind = Kind.Capture, what = n };
        }

        static List<Step> Route(string mode)
        {
            var M = SanctuaryStagBuilder.Main;
            var RD = SanctuaryStagBuilder.SpurRead; var DR = SanctuaryStagBuilder.SpurDrums; var RV = SanctuaryStagBuilder.Reveal;
            var s = new List<Step>();
            if (mode == "walk-sn")
            {
                s.Add(Step.Move(M[1])); s.Add(Step.Move(M[2]));                                  // (0,-36) (5,-28)
                foreach (var p in RD.Skip(1)) s.Add(Step.Move(p));                               // to the reading spot
                s.Add(Step.Face(0, 1.5f, 6)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_read"));
                s.Add(Step.Move(SanctuaryStagBuilder.LakeExits[0])); s.Add(Step.Move(0, -10f)); s.Add(Step.Shot("walk_in_lake"));
                s.Add(Step.Move(SanctuaryStagBuilder.LakeExits[0]));
                foreach (var p in RD.Reverse().Skip(1)) s.Add(Step.Move(p));
                foreach (var p in M.Skip(3).Take(5)) s.Add(Step.Move(p));                        // (13,-21) .. (10,7.6)
                foreach (var p in DR.Skip(1).Take(2)) s.Add(Step.Move(p));                       // to (0,6.6)
                s.Add(Step.Face(0, 2.2f, 9)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_drums"));
                foreach (var p in DR.Take(2).Reverse()) s.Add(Step.Move(p));
                foreach (var p in M.Skip(8).Take(5)) s.Add(Step.Move(p));                        // (6.6,12.6) .. (0,36)
                s.Add(Step.Move(0, 43.2f));
                s.Add(Step.Face(0, 1.6f, 55)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_north_door"));
            }
            else
            {
                foreach (var p in M.Reverse().Skip(1).Take(12)) s.Add(Step.Move(p));             // (0,36) .. (0,-36)
                foreach (var p in RV.Skip(1)) s.Add(Step.Move(p));                               // into the cove
                s.Add(Step.Face(SanctuaryStagBuilder.SealX, 1.5f, SanctuaryStagBuilder.SealZ)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_seal_found"));
                foreach (var p in RV.Reverse().Skip(1)) s.Add(Step.Move(p));
                s.Add(Step.Move(0, -43.2f));
                s.Add(Step.Face(0, 1.6f, -55)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_south_door"));
            }
            return s;
        }

        static void Run(string outFolder, string mode)
        {
            Application.runInBackground = true;
            var walker = Object.FindAnyObjectByType<PlayerController>();
            var cam = Camera.main;
            var follow = cam ? cam.GetComponent<CameraFollow>() : null;
            if (cam && Object.FindAnyObjectByType<EchoRealmRoom>() && !cam.TryGetComponent<EchoCameraLook>(out _)) cam.gameObject.AddComponent<EchoCameraLook>();
            var log = new StringBuilder($"mode {mode} utc {System.DateTime.UtcNow:s}\n");
            var puzzle = new StringBuilder();
            var timing = new StringBuilder("frame,t,step,x,y,z,camYaw,walking\n");
            const int Fps = 30;
            int startFrame = Time.frameCount, index = 0, walkFrame = -1, settle = 0;
            float stepStart = 0, stuckSince = 0, yaw = 0;
            int phase = 0; float phaseAt = -1; int shotIdx = -1;
            Vector3 lastPos = default;
            var route = mode.StartsWith("walk") ? Route(mode) : null;
            if (!walker || !cam || !follow) { SessionState.SetString(Key + ".status", "FAIL setup"); Debug.LogWarning("[B8b] FAIL setup"); EditorApplication.ExitPlaymode(); return; }
            if (mode == "walk-ns") { walker.TestTeleport(new Vector3(0, .1f, 42.6f), 180); log.AppendLine("teleported to the north landing"); }
            yaw = walker.transform.eulerAngles.y;
            PlayerController.TestMoveOverride = Vector2.zero;
            CameraFollow.TestLockLook = true;
            follow.TestSetLook(yaw, 12);
            SessionState.SetString(Key + ".status", "running " + mode);
            float T() => (Time.frameCount - startFrame) / (float)Fps;
            void Turn(float target, float dt) { yaw = Mathf.MoveTowardsAngle(yaw, target, 75f * dt); follow.TestSetLook(yaw, 12); }

            void Capture(string name)
            {
                var rt = new RenderTexture(960, 540, 24) { hideFlags = HideFlags.DontSave };
                var prev = cam.targetTexture;
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
                var act = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(960, 540, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };
                tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = act;
                var px = tex.GetPixels32(); double sum = 0;
                foreach (var c in px) sum += .2126 * c.r + .7152 * c.g + .0722 * c.b;
                File.WriteAllBytes(Path.Combine(outFolder, name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
                log.AppendLine($"{T():0.00}s capture {name} mean luma {(sum / px.Length).ToString("0.0", Inv)} cam {cam.transform.position.ToString("F2")}");
            }

            void Pose(string view)
            {
                var v = Views.First(x => x.name == view);
                cam.transform.SetPositionAndRotation(v.eye, Quaternion.LookRotation(v.target - v.eye));
                cam.fieldOfView = 66;
            }

            void Finish(string outcome)
            {
                EditorApplication.update -= Tick;
                PlayerController.TestMoveOverride = null;
                PlayerController.TestRunOverride = false;
                CameraFollow.TestLockLook = false;
                if (follow) follow.enabled = true;
                log.AppendLine(outcome);
                if (walkFrame >= 0) log.AppendLine($"walk frames start at recorder frame {walkFrame}");
                File.WriteAllText(Path.Combine(outFolder, mode + "_log.txt"), log.ToString());
                if (puzzle.Length > 0) File.WriteAllText(Path.Combine(outFolder, "puzzle_offline.txt"), puzzle.ToString());
                if (timing.Length > 40) File.WriteAllText(Path.Combine(outFolder, mode + "_timing.csv"), timing.ToString());
                SessionState.SetString(Key + ".status", outcome.Split('\n')[0]);
                Debug.Log("[B8b " + mode + "] " + outcome);
                EditorApplication.ExitPlaymode();
            }

            // Offline puzzle (shots mode). Faces start 0/0/0 (sun); targets 1/2/1 (A moon, B star, C moon).
            StagDrums host = null;
            var plan = new List<(string label, System.Action act, (float at, string view, string shot)[] shots)>();
            float[] yawBefore = new float[3];
            void PressAll() { for (int i = 0; i < 3; i++) { yawBefore[i] = host.Drum(i).DrumYaw; host.Press(i); } }
            plan.Add(("round 1: all drums -> face 1 (moon)", PressAll, new[] { (.4f, "drum_B", "shot_drum_B_f1_t0.4"), (2.0f, "drum_A", "shot_drum_A_f1"), (2.4f, "drum_B", "shot_drum_B_f1"), (2.8f, "drum_C", "shot_drum_C_f1"), (3.2f, "lake_reflection", "shot_lake_f1") }));
            plan.Add(("round 2: all drums -> face 2 (star)", PressAll, new[] { (2.0f, "drum_A", "shot_drum_A_f2"), (2.4f, "drum_B", "shot_drum_B_f2"), (2.8f, "drum_C", "shot_drum_C_f2") }));
            plan.Add(("solve: A x2 (2->0->1), C x2 (2->0->1); B stays star", () => { host.Press(0); host.Press(0); host.Press(2); host.Press(2); },
                new[] { (.4f, "seal", "shot_reveal_t0.4"), (1.0f, "seal", "shot_reveal_t1.0"), (2.0f, "seal", "shot_reveal_t2.0"), (4.5f, "seal", "shot_reveal_t4.5"), (5.0f, "drum_B", "shot_solved_drum_B"), (5.4f, "hero", "shot_solved_hero"), (5.8f, "door_S", "shot_solved_door_S") }));
            plan.Add(("press after solve (must be ignored)", () => { host.Press(1); }, new[] { (1.0f, "drum_B", "shot_after_solve_B") }));

            EditorApplication.update += Tick;

            void Tick()
            {
                try
                {
                    if (!EditorApplication.isPlaying || !walker) { Finish("FAIL play ended"); return; }
                    float t = T(), dt = 1f / Fps;
                    var pos = walker.transform.position;
                    if (mode == "shots")
                    {
                        if (t < 4f) return;
                        follow.enabled = false;
                        int v = settle / 4;
                        if (v < Views.Length)
                        {
                            var view = Views[v];
                            cam.transform.SetPositionAndRotation(view.eye, Quaternion.LookRotation(view.target - view.eye));
                            cam.fieldOfView = 66;
                            if (settle % 4 == 3) Capture("shot_" + view.name);
                            settle++;
                            return;
                        }
                        if (!host)
                        {
                            host = Object.FindAnyObjectByType<StagDrums>();
                            if (!host) { Finish("PASS shots " + Views.Length + " (no puzzle)"); return; }
                            StagDrums.RewardHookCount = 0;
                            puzzle.AppendLine($"start faces {host.Face(0)}{host.Face(1)}{host.Face(2)} targets {host.Target(0)}{host.Target(1)}{host.Target(2)} solved={host.IsSolved}");
                        }
                        if (phase >= plan.Count)
                        {
                            bool ok = host.IsSolved && StagDrums.RewardHookCount == 1 && host.Face(1) == 2 && host.RevealProgress > .99f;
                            puzzle.AppendLine($"END solved={host.IsSolved} hook={StagDrums.RewardHookCount} faces {host.Face(0)}{host.Face(1)}{host.Face(2)} reveal={host.RevealProgress:0.00} => {(ok ? "PASS" : "FAIL")}");
                            Finish((ok ? "PASS" : "FAIL") + " shots " + Views.Length + " + puzzle " + plan.Count + " phases");
                            return;
                        }
                        var ph = plan[phase];
                        if (phaseAt < 0)
                        {
                            ph.act(); phaseAt = t; shotIdx = -1;
                            puzzle.AppendLine($"{t:0.00}s {ph.label}: faces {host.Face(0)}{host.Face(1)}{host.Face(2)} solved={host.IsSolved} hook={StagDrums.RewardHookCount} last='{StagDrums.LastServerEvent}'");
                        }
                        float e = t - phaseAt;
                        if (phase < 2 && e >= .4f && e < .4f + dt * 1.5f)
                            for (int i = 0; i < 3; i++)
                                puzzle.AppendLine($"  drum {"ABC"[i]} yaw {yawBefore[i]:0.0} -> {host.Drum(i).DrumYaw:0.0} at +0.4 s (shown face {host.Drum(i).ShownFace})");
                        if (phase == 2 && e >= .4f && e < .4f + dt * 1.5f) puzzle.AppendLine($"  reveal at +0.4 s: glow {host.GlowProgress:0.00} roll+glow {host.RevealProgress:0.00}");
                        int next = shotIdx + 1;
                        if (next < ph.shots.Length)
                        {
                            Pose(ph.shots[next].view);
                            if (e >= ph.shots[next].at) { Capture(ph.shots[next].shot); shotIdx = next; }
                            return;
                        }
                        if (e > ph.shots[^1].at + .5f) { phase++; phaseAt = -1; }
                        return;
                    }
                    timing.Append(Time.frameCount - startFrame).Append(',').Append(t.ToString("0.000", Inv)).Append(',').Append(index).Append(',')
                        .Append(pos.x.ToString("0.00", Inv)).Append(',').Append(pos.y.ToString("0.00", Inv)).Append(',').Append(pos.z.ToString("0.00", Inv)).Append(',')
                        .Append(yaw.ToString("0.0", Inv)).Append(',').Append(t >= 1.5f ? 1 : 0).Append('\n');
                    if (t < 1.5f) return;
                    if (walkFrame < 0) walkFrame = Time.frameCount - startFrame;
                    if (index >= route.Count) { Finish("PASS walk complete at " + pos.ToString("F2")); return; }
                    var step = route[index];
                    if (stepStart <= 0) { stepStart = t; stuckSince = t; lastPos = pos; }
                    void Next() { index++; stepStart = 0; PlayerController.TestMoveOverride = Vector2.zero; }
                    switch (step.kind)
                    {
                        case Kind.Move:
                        {
                            var flat = Vector3.ProjectOnPlane(step.p - pos, Vector3.up);
                            if (flat.magnitude < .45f) { log.AppendLine($"{t:0.00}s reached ({step.p.x:0.0},{step.p.z:0.0}) y {pos.y:0.00}"); Next(); return; }
                            if ((pos - lastPos).sqrMagnitude > .01f) { lastPos = pos; stuckSince = t; }
                            if (t - stuckSince > 6f) { Finish($"FAIL stuck before ({step.p.x:0.0},{step.p.z:0.0}) at {pos:F2}"); return; }
                            var dir = flat.normalized;
                            Turn(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, dt);
                            var fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                            PlayerController.TestMoveOverride = new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, fwd)), Vector3.Dot(dir, fwd));
                            return;
                        }
                        case Kind.Face:
                        {
                            PlayerController.TestMoveOverride = Vector2.zero;
                            var d = step.p - pos;
                            float target = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                            Turn(target, dt);
                            if ((Mathf.Abs(Mathf.DeltaAngle(yaw, target)) < 1f && t - stepStart > .5f) || t - stepStart > 6f) Next();
                            return;
                        }
                        case Kind.Wait: if (t - stepStart >= step.seconds) Next(); return;
                        case Kind.Capture: Capture(step.what); Next(); return;
                    }
                }
                catch (System.Exception ex) { Finish("FAIL exception " + ex); }
            }
        }
    }
}
