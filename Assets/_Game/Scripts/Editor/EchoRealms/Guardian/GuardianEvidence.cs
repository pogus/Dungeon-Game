using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Shirel.EchoRealms.Guardian
{
    /// B8c evidence (pattern of SanctuaryStagEvidence). Edit mode: TempleSweep (the niche is hidden from the main route,
    /// both spurs, both doors and the 3.2 m camera eye; seen from the reveal spur). Play (StudioPlayTest, room at the origin):
    ///   Begin(scene, out, "walk-sn")  south door -> lever spur (shot) -> basin spur, clue wall (shot) -> east path -> north door
    ///   Begin(scene, out, "walk-ns")  north landing -> main path south -> reveal spur to the niche (shot) -> south door
    ///   Begin(scene, out, "shots")    fixed-pose 960x540 renders of the views, then the offline puzzle: wrong states (lever
    ///                                 shots per position), a solve, gate/water/shutter shots over 9 s, a press after the solve.
    [InitializeOnLoad]
    public static class GuardianEvidence
    {
        const string Key = "B8c.Guardian";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static string Status => SessionState.GetString(Key + ".status", "idle");
        static (string name, Vector3 eye, Vector3 target)[] Views => SleepingGuardianViews.Views;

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
            var root = PrefabUtility.LoadPrefabContents(SleepingGuardianBuilder.Folder(version) + "/Studio_Room.prefab");
            try
            {
                var physics = root.scene.GetPhysicsScene();
                Physics.SyncTransforms();
                var face = root.GetComponentsInChildren<Collider>(true).Where(IsTemple).ToArray();
                var surround = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Temple seal surround");
                float gy = surround ? root.transform.InverseTransformPoint(surround.position).y : 0;
                var targets = new List<Vector3>();
                for (float x = SleepingGuardianBuilder.NicheX - 2.4f; x <= SleepingGuardianBuilder.NicheX + 2.4f; x += .4f)
                    for (float y = gy + .2f; y <= gy + 4.2f; y += .35f) targets.Add(new Vector3(x, y, SleepingGuardianBuilder.NicheZ - .9f));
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
                Along("main", SleepingGuardianBuilder.Main, 1f);
                Along("spurs", SleepingGuardianBuilder.SpurBasin, 1f); Along("spurs", SleepingGuardianBuilder.SpurLevers, 1f);
                Along("reveal", SleepingGuardianBuilder.Reveal, 1f);
                eyes.Add(("door S", new Vector3(0, 1.75f, -SleepingGuardianBuilder.HalfD + .8f)));
                eyes.Add(("door N", new Vector3(0, 1.75f, SleepingGuardianBuilder.HalfD - .8f)));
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
                var sb = new StringBuilder($"temple_hidden {version}: {targets.Count} targets in front of the niche ({face.Length} temple colliders); ");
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
                if (w.GetType().Name.Contains("ConnectionApproval") && !SessionState.GetBool(Key + ".ignoreDialog", false)) { SessionState.SetString(Key + ".status", "BLOCKED approval dialog open"); return; }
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
                if (w.GetType().Name.Contains("ConnectionApproval") && !SessionState.GetBool(Key + ".ignoreDialog", false)) { SessionState.SetString(Key + ".status", "BLOCKED approval dialog open"); return; }
            SessionState.SetString("B5b1f.PlayCost", Path.GetFullPath(prefix) + "|" + pose);
            SessionState.SetString("B5b1f.PlayCost.status", "entering " + System.DateTime.UtcNow.ToString("s"));
            PlayFrom(scenePath);
        }

        static GuardianEvidence()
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
            var M = SleepingGuardianBuilder.Main;
            var B = SleepingGuardianBuilder.SpurBasin; var L = SleepingGuardianBuilder.SpurLevers; var RV = SleepingGuardianBuilder.Reveal;
            var s = new List<Step>();
            if (mode == "walk-sn")
            {
                s.Add(Step.Move(M[1]));                                                          // (0,-27)
                foreach (var p in L.Skip(1)) s.Add(Step.Move(p));                                // lever walk to (-11.5,8)
                s.Add(Step.Face(SleepingGuardianBuilder.LeverX, 1.2f, 0)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_levers"));
                foreach (var p in L.Reverse().Skip(1)) s.Add(Step.Move(p));
                s.Add(Step.Move(M[2]));                                                          // (4,-19)
                foreach (var p in B.Skip(1)) s.Add(Step.Move(p));                                // down into the basin
                s.Add(Step.Face(-8.5f, -.4f, 0)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_basin_clue"));
                foreach (var p in B.Reverse().Skip(1)) s.Add(Step.Move(p));
                foreach (var p in M.Skip(3)) s.Add(Step.Move(p));                                // east path .. (0,33.5)
                s.Add(Step.Move(0, SleepingGuardianBuilder.HalfD - .8f));
                s.Add(Step.Face(0, 1.6f, 55)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_north_door"));
            }
            else
            {
                foreach (var p in M.Reverse().Skip(1).Take(M.Length - 2)) s.Add(Step.Move(p));   // (1,28) .. (0,-27)
                foreach (var p in RV.Skip(1)) s.Add(Step.Move(p));                               // to the niche
                s.Add(Step.Face(SleepingGuardianBuilder.NicheX, 1.6f, SleepingGuardianBuilder.NicheZ)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_niche_found"));
                foreach (var p in RV.Reverse().Skip(1)) s.Add(Step.Move(p));
                s.Add(Step.Move(0, -SleepingGuardianBuilder.HalfD + .8f));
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
            if (!walker || !cam || !follow) { SessionState.SetString(Key + ".status", "FAIL setup"); Debug.LogWarning("[B8c] FAIL setup"); EditorApplication.ExitPlaymode(); return; }
            if (mode == "walk-ns") { walker.TestTeleport(new Vector3(0, .1f, SleepingGuardianBuilder.HalfD - 2.4f), 180); log.AppendLine("teleported to the north landing"); }
            yaw = walker.transform.eulerAngles.y;
            if (mode == "walk-ns")
            {
                // B8c2: no teleport cut in the recording. Place the camera behind the player at the north landing NOW (before
                // the recorder's first frame) and snap the follow there, so frame 0 already shows the north view.
                var rot = Quaternion.Euler(12, yaw, 0);
                var pivot = walker.transform.position + Vector3.up * 1.6f;
                cam.transform.SetPositionAndRotation(pivot - rot * Vector3.forward * 5f, rot);
                follow.SnapBehind(yaw, 12);
                log.AppendLine("camera placed + snapped at the north landing before the first recorded frame");
            }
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
                Debug.Log("[B8c " + mode + "] " + outcome);
                EditorApplication.ExitPlaymode();
            }

            // Offline puzzle (shots mode). Levers start 0/0/0 (low); target 2/1/0 (A high, B middle, C low).
            GuardianLevers host = null;
            var plan = new List<(string label, System.Action act, (float at, string view, string shot)[] shots)>();
            string Pos() => $"{host.Position(0)}{host.Position(1)}{host.Position(2)}";
            plan.Add(("wrong 1: A, B -> middle (110)", () => { host.Press(0); host.Press(1); }, new[] { (1.2f, "lever_A", "shot_lever_A_p1"), (1.4f, "lever_B", "shot_lever_B_p1"), (1.6f, "gate_close", "shot_wrong_110_gate") }));
            plan.Add(("wrong 2: B, C +1 (121)", () => { host.Press(1); host.Press(2); }, new[] { (1.2f, "lever_B", "shot_lever_B_p2"), (1.4f, "lever_C", "shot_lever_C_p1") }));
            plan.Add(("wrong 3: C -> high (122)", () => { host.Press(2); }, new[] { (1.2f, "lever_C", "shot_lever_C_p2"), (1.4f, "levers", "shot_levers_122"), (1.6f, "gate_close", "shot_wrong_122_gate") }));
            plan.Add(("solve: A (->2), B (2->0), C (2->0), B (0->1) = 210; intermediates 222/202/200 stay wrong", () => { host.Press(0); host.Press(1); host.Press(2); host.Press(1); },
                new[] { (.4f, "gate_close", "shot_gate_t0.4"), (2.5f, "gate_close", "shot_gate_t2.5"), (3.5f, "seal", "shot_shutter_t3.5"), (5.2f, "gate_close", "shot_gate_t5.2"),
                        (6.0f, "channels", "shot_water_t6.0"), (8.6f, "channels", "shot_water_t8.6"), (9.0f, "basin_clue", "shot_solved_basin"), (9.4f, "seal", "shot_cache"),
                        (9.8f, "hero", "shot_solved_hero"), (10.2f, "door_S", "shot_solved_door_S"), (10.6f, "levers", "shot_solved_levers"), (11.0f, "lever_A", "shot_lever_A_p2") }));
            plan.Add(("press after solve (must be ignored)", () => { host.Press(1); }, new[] { (1.0f, "lever_B", "shot_after_solve_B") }));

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
                            host = Object.FindAnyObjectByType<GuardianLevers>();
                            if (!host) { Finish("PASS shots " + Views.Length + " (no puzzle)"); return; }
                            GuardianLevers.RewardHookCount = 0;
                            puzzle.AppendLine($"start positions {Pos()} targets {host.Target(0)}{host.Target(1)}{host.Target(2)} solved={host.IsSolved}");
                        }
                        if (phase >= plan.Count)
                        {
                            bool ok = host.IsSolved && GuardianLevers.RewardHookCount == 1 && Pos() == "210" && host.GateProgress > .99f && host.WaterProgress > .99f && host.RevealProgress > .99f;
                            puzzle.AppendLine($"END solved={host.IsSolved} hook={GuardianLevers.RewardHookCount} positions {Pos()} gate={host.GateProgress:0.00} water={host.WaterProgress:0.00} reveal={host.RevealProgress:0.00} => {(ok ? "PASS" : "FAIL")}");
                            Finish((ok ? "PASS" : "FAIL") + " shots " + Views.Length + " + puzzle " + plan.Count + " phases");
                            return;
                        }
                        var ph = plan[phase];
                        if (phaseAt < 0)
                        {
                            ph.act(); phaseAt = t; shotIdx = -1;
                            puzzle.AppendLine($"{t:0.00}s {ph.label}: positions {Pos()} solved={host.IsSolved} hook={GuardianLevers.RewardHookCount} last='{GuardianLevers.LastServerEvent}'");
                        }
                        float e = t - phaseAt;
                        if (e >= 1f && e < 1f + dt * .99f)
                            puzzle.AppendLine($"  +1.0 s: arms {host.Lever(0).ArmAngle:0.0}/{host.Lever(1).ArmAngle:0.0}/{host.Lever(2).ArmAngle:0.0} shown {host.Lever(0).ShownPosition}{host.Lever(1).ShownPosition}{host.Lever(2).ShownPosition} gate {host.GateProgress:0.00} water {host.WaterProgress:0.00}");
                        if (phase == 3 && Mathf.Repeat(e, 1f) < dt * .99f && e > .5f && e < 9.5f)
                            puzzle.AppendLine($"  solve +{e:0.0} s: gate {host.GateProgress:0.00} water {host.WaterProgress:0.00} reveal {host.RevealProgress:0.00}");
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
