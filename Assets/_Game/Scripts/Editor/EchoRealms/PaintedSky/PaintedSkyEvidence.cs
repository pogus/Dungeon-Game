using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Shirel.EchoRealms.PaintedSky
{
    /// B8d evidence (pattern of GuardianEvidence). Edit mode: TempleSweep (the alcove seal on the cache island is hidden from
    /// the main route, the spurs, both doors and the 3.2 m camera eye; seen from the reveal path on the cache island).
    /// Play (StudioPlayTest, room at the origin):
    ///   Begin(scene, out, "walk-sn")  south door -> Heart -> anchor A (shot) -> anchor B (shot) -> mid island -> anchor C (shot) -> north door
    ///   Begin(scene, out, "walk-ns")  north landing -> sky clue (shot) -> south door
    ///   Begin(scene, out, "shots")    fixed-pose 960x540 renders of the views, the offline puzzle (wrong states, the solve with
    ///                                 outline/bridge/cache shots over 12 s, a press after the solve), then the fall test.
    [InitializeOnLoad]
    public static class PaintedSkyEvidence
    {
        const string Key = "B8d.PaintedSky";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static string Status => SessionState.GetString(Key + ".status", "idle");
        static (string name, Vector3 eye, Vector3 target)[] Views => PaintedSkyViews.Views;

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
            PaintedSkyBuilder.Routes();
            var root = PrefabUtility.LoadPrefabContents(PaintedSkyBuilder.Folder(version) + "/Studio_Room.prefab");
            try
            {
                var physics = root.scene.GetPhysicsScene();
                Physics.SyncTransforms();
                var face = root.GetComponentsInChildren<Collider>(true).Where(IsTemple).ToArray();
                var cache = PaintedSkyBuilder.L.cache;
                var targets = new List<Vector3>();
                for (float z = cache.z - 1.0f; z <= cache.z + 1.01f; z += .25f)
                    for (float y = .2f; y <= 3.0f; y += .35f) targets.Add(new Vector3(cache.x + 3.05f, y, z));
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
                foreach (var (name, _, pts) in PaintedSkyBuilder.Bands)
                    Along(name.StartsWith("main") ? "main" : name == "reveal" ? "reveal" : "spurs", pts, 1f);
                eyes.Add(("door S", new Vector3(0, 1.75f, -PaintedSkyBuilder.Half + .8f)));
                eyes.Add(("door N", new Vector3(0, 1.75f, PaintedSkyBuilder.Half - .8f)));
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
                var sb = new StringBuilder($"temple_hidden {version}: {targets.Count} targets in front of the alcove seal ({face.Length} temple colliders); ");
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

        static PaintedSkyEvidence()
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
            PaintedSkyBuilder.Routes();
            var s = new List<Step>();
            void Path(IEnumerable<Vector2> pts) { foreach (var p in pts) s.Add(Step.Move(p)); }
            Vector3 Anchor(int i) { var a = PaintedSkyBuilder.L.anchors[i]; return new Vector3(a.x, 4.6f, a.z); }
            void Look(Vector3 at, string shot) { s.Add(Step.Face(at.x, at.y, at.z)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot(shot)); }
            if (mode == "walk-sn")
            {
                Path(PaintedSkyBuilder.MainS.Skip(1));
                Path(PaintedSkyBuilder.MainH.Take(2));                                                // over bridge SH to (0,-9.6)
                Path(PaintedSkyBuilder.SpurAH.Skip(1)); Path(PaintedSkyBuilder.SpurAA);               // over bridge HA
                Look(Anchor(0), "walk_anchor_A");
                Path(PaintedSkyBuilder.SpurAA.Reverse().Skip(1)); Path(PaintedSkyBuilder.SpurAH.Reverse());
                Path(PaintedSkyBuilder.MainH.Skip(2).Take(1)); s.Add(Step.Move(PaintedSkyBuilder.SpurBH[0]));
                Path(PaintedSkyBuilder.SpurBH.Skip(1)); Path(PaintedSkyBuilder.SpurBB);                // over bridge HB (slabs)
                Look(Anchor(1), "walk_anchor_B");
                Path(PaintedSkyBuilder.SpurBB.Reverse().Skip(1)); Path(PaintedSkyBuilder.SpurBH.Reverse());
                Path(PaintedSkyBuilder.MainH.Skip(3));
                Path(PaintedSkyBuilder.MainM.Take(2)); s.Add(Step.Move(PaintedSkyBuilder.SpurCM[0]));
                Path(PaintedSkyBuilder.SpurCM.Skip(1)); Path(PaintedSkyBuilder.SpurCC);
                Look(Anchor(2), "walk_anchor_C");
                Path(PaintedSkyBuilder.SpurCC.Reverse().Skip(1)); Path(PaintedSkyBuilder.SpurCM.Reverse());
                Path(PaintedSkyBuilder.MainM.Skip(2)); Path(PaintedSkyBuilder.MainN.Take(2));
                s.Add(Step.Move(0, PaintedSkyBuilder.Half - .8f));
                Look(new Vector3(0, 1.6f, 60), "walk_north_door");
            }
            else
            {
                Path(PaintedSkyBuilder.MainN.Reverse().Skip(1)); Path(PaintedSkyBuilder.MainM.Reverse());
                Look(new Vector3(0, 22f, 43f), "walk_sky_clue");
                Path(PaintedSkyBuilder.MainH.Reverse()); Path(PaintedSkyBuilder.MainS.Reverse().Take(2));
                s.Add(Step.Move(0, -PaintedSkyBuilder.Half + .8f));
                Look(new Vector3(0, 1.6f, -60), "walk_south_door");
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
            if (!walker || !cam || !follow) { SessionState.SetString(Key + ".status", "FAIL setup"); Debug.LogWarning("[B8d] FAIL setup"); EditorApplication.ExitPlaymode(); return; }
            if (mode == "walk-ns") { walker.TestTeleport(new Vector3(0, .1f, PaintedSkyBuilder.Half - 2.4f), 180); log.AppendLine("teleported to the north landing"); }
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
                Debug.Log("[B8d " + mode + "] " + outcome);
                EditorApplication.ExitPlaymode();
            }

            // Offline puzzle (shots mode). Apertures start 0/0/0 (A tri, B ring, C dia: C is already aimed right); target 2/1/0.
            PaintedSkyAnchors host = null;
            var plan = new List<(string label, System.Action act, (float at, string view, string shot)[] shots)>();
            string Pos() => $"{host.Position(0)}{host.Position(1)}{host.Position(2)}";
            plan.Add(("rest (000): only C aimed at its mark", () => { }, new[] { (.6f, "sky_clue", "shot_rest_sky"), (.9f, "anchor_C", "shot_anchor_C_s0") }));
            plan.Add(("wrong 1: A -> dia (100)", () => { host.Press(0); }, new[] { (1.4f, "anchor_A", "shot_anchor_A_s1") }));
            plan.Add(("wrong 2: B -> tri (aligned), C -> ring (111)", () => { host.Press(1); host.Press(2); }, new[] { (1.6f, "anchor_B", "shot_anchor_B_s1"), (1.9f, "anchor_C", "shot_anchor_C_s1"), (2.2f, "hero", "shot_wrong_111_hero") }));
            plan.Add(("wrong 3: C -> tri (112)", () => { host.Press(2); }, new[] { (1.6f, "anchor_C", "shot_anchor_C_s2"), (1.9f, "sky_clue", "shot_wrong_112_sky") }));
            plan.Add(("solve: A (1->2), C (2->0) = 210; intermediate 212 stays wrong", () => { host.Press(0); host.Press(2); },
                new[] { (.5f, "outline", "shot_outline_t0.5"), (2.0f, "outline", "shot_outline_t2.0"), (3.5f, "outline", "shot_outline_t3.5"), (5.0f, "outline", "shot_outline_t5.0"),
                        (5.6f, "bridge_rise", "shot_bridge_t5.6"), (7.0f, "bridge_rise", "shot_bridge_t7.0"), (9.2f, "bridge_rise", "shot_bridge_t9.2"), (9.8f, "cache", "shot_cache"),
                        (10.3f, "hero", "shot_solved_hero"), (10.8f, "door_S", "shot_solved_door_S"), (11.3f, "sky_clue", "shot_solved_sky"), (11.8f, "anchor_A", "shot_anchor_A_s2") }));
            plan.Add(("press after solve (must be ignored)", () => { host.Press(1); }, new[] { (1.0f, "anchor_B", "shot_after_solve_B") }));
            int fallStage = 0; float fallAt = 0, fallMinY = 99; int catches0 = 0; Vector3 fallStart = new(-8.6f, .1f, 6f);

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
                            host = Object.FindAnyObjectByType<PaintedSkyAnchors>();
                            if (!host) { Finish("PASS shots " + Views.Length + " (no puzzle)"); return; }
                            PaintedSkyAnchors.RewardHookCount = 0;
                            puzzle.AppendLine($"start positions {Pos()} targets {host.Target(0)}{host.Target(1)}{host.Target(2)} solved={host.IsSolved}");
                        }
                        if (phase >= plan.Count)
                        {
                            // fall test: walk west off the Heart island (not near a bridge) -> the catch fades out, puts the player
                            // back on the nearest route knot, fades in. Pass: exactly one catch, the player back on a route above y -1.
                            if (fallStage == 0)
                            {
                                catches0 = PaintedSkyFallCatch.Catches;
                                walker.TestTeleport(fallStart, -90); fallAt = t; fallStage = 1;
                                cam.transform.SetPositionAndRotation(fallStart + new Vector3(4.5f, 2.6f, 0), Quaternion.LookRotation(Vector3.left + Vector3.down * .3f));
                                puzzle.AppendLine($"{t:0.00}s fall test: teleported to ({fallStart.x},{fallStart.z}) on island H, walking west off the edge");
                                return;
                            }
                            var fc = Object.FindAnyObjectByType<PaintedSkyFallCatch>();
                            if (fallStage == 1)
                            {
                                PlayerController.TestMoveOverride = t - fallAt < 4f && PaintedSkyFallCatch.Catches == catches0 ? new Vector2(0, 1) : Vector2.zero;
                                fallMinY = Mathf.Min(fallMinY, pos.y);
                                if (t - fallAt > 1.2f && Mathf.Abs(t - fallAt - Mathf.Round(t - fallAt)) < dt * .5f)
                                    puzzle.AppendLine($"  fall +{t - fallAt:0.0} s: pos {pos.ToString("F2")} cover {PaintedSkyFallCatch.CoverAlpha:0.00} catches {PaintedSkyFallCatch.Catches - catches0}");
                                if (PaintedSkyFallCatch.Catches > catches0 && PaintedSkyFallCatch.CoverAlpha <= .001f && t - fallAt > 2f) { fallStage = 2; fallAt = t; }
                                else if (t - fallAt > 12f) { fallStage = 2; fallAt = t; }
                                return;
                            }
                            if (fallStage == 2 && t - fallAt < 1f) return;
                            bool fallOk = PaintedSkyFallCatch.Catches - catches0 == 1 && pos.y > -1f && fallMinY < -3.4f;
                            puzzle.AppendLine($"FALL catches={PaintedSkyFallCatch.Catches - catches0} minY={fallMinY:0.00} back at {pos.ToString("F2")} ({PaintedSkyFallCatch.LastCatch}) => {(fallOk ? "PASS" : "FAIL")}");
                            PlayerController.TestMoveOverride = Vector2.zero;
                            bool ok = host.IsSolved && PaintedSkyAnchors.RewardHookCount == 1 && Pos() == "210" && host.OutlineProgress > .99f && host.BridgeProgress > .99f && host.RevealProgress > .99f;
                            puzzle.AppendLine($"END solved={host.IsSolved} hook={PaintedSkyAnchors.RewardHookCount} positions {Pos()} outline={host.OutlineProgress:0.00} bridge={host.BridgeProgress:0.00} reveal={host.RevealProgress:0.00} => {(ok ? "PASS" : "FAIL")}");
                            Finish((ok && fallOk ? "PASS" : "FAIL") + " shots " + Views.Length + " + puzzle " + plan.Count + " phases + fall");
                            return;
                        }
                        var ph = plan[phase];
                        if (phaseAt < 0)
                        {
                            ph.act(); phaseAt = t; shotIdx = -1;
                            puzzle.AppendLine($"{t:0.00}s {ph.label}: positions {Pos()} solved={host.IsSolved} hook={PaintedSkyAnchors.RewardHookCount} last='{PaintedSkyAnchors.LastServerEvent}'");
                        }
                        float e = t - phaseAt;
                        if (e >= 1f && e < 1f + dt * .99f)
                            puzzle.AppendLine($"  +1.0 s: yaw {host.Anchor(0).Yaw:0.0}/{host.Anchor(1).Yaw:0.0}/{host.Anchor(2).Yaw:0.0} shown {host.Anchor(0).ShownPosition}{host.Anchor(1).ShownPosition}{host.Anchor(2).ShownPosition} beams {host.Beam(0):0.00}/{host.Beam(1):0.00}/{host.Beam(2):0.00} solved={host.IsSolved}");
                        if (phase == 4 && Mathf.Repeat(e, 1f) < dt * .99f && e > .5f && e < 10.5f)
                            puzzle.AppendLine($"  solve +{e:0.0} s: outline {host.OutlineProgress:0.00} bridge {host.BridgeProgress:0.00} reveal {host.RevealProgress:0.00}");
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
