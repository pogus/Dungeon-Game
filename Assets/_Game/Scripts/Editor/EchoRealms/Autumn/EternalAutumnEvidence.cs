using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Shirel.EchoRealms.Autumn
{
    /// B8a evidence (pattern of CrystalGrottoEvidence). Edit mode: TempleSweep (the ashlar face is hidden from the main
    /// route, every spur, both doors and the 3.2 m camera eye; seen from the reveal spur). Play (StudioPlayTest, room at the
    /// origin, autumn coords = world):
    ///   Begin(scene, out, "walk-sn")  south spawn -> main route -> stele spur (shot) -> reveal spur into the cleft (shot) -> north door
    ///   Begin(scene, out, "walk-ns")  north landing -> main route south with a wade through the pond -> south door
    ///   Begin(scene, out, "shots")    fixed-pose 960x540 renders of the views, then the offline puzzle: two shutter rounds
    ///                                 (brazier shots per state), a solve, reveal shots at 0.4 s / 1 s / 3.5 s, a press after
    ///                                 the solve (must be ignored). Writes puzzle_offline.txt.
    /// Walks are recorded at 30 fps by StudioWalkthroughRecorder with the camera turned at <= 75 deg/s (no cuts).
    [InitializeOnLoad]
    public static class EternalAutumnEvidence
    {
        const string Key = "B8a.Autumn";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static string Status => SessionState.GetString(Key + ".status", "idle");
        static (string name, Vector3 eye, Vector3 target)[] Views => EternalAutumnViews.Views;

        // ------------------------------------------------------------ temple sweep (edit mode)
        public static string TempleSweep(string version, string outCsv)
        {
            var root = PrefabUtility.LoadPrefabContents(EternalAutumnBuilder.Folder(version) + "/Studio_Room.prefab");
            try
            {
                var physics = root.scene.GetPhysicsScene();
                Physics.SyncTransforms();
                var face = root.GetComponentsInChildren<Collider>(true).Where(c => c.name.StartsWith("Temple ashlar")).ToArray();
                float gy = face.Length > 0 ? face.Min(c => c.bounds.min.y) + .3f : 0, top = face.Length > 0 ? face.Max(c => c.bounds.max.y) : 3;
                var targets = new List<Vector3>();
                for (float x = EternalAutumnBuilder.RuinX0 + .25f; x <= EternalAutumnBuilder.RuinX1 - .25f; x += .5f)
                    for (float y = gy + .1f; y <= top - .1f; y += .4f) targets.Add(new Vector3(x, y, EternalAutumnBuilder.RuinZ + .7f));
                var hits = new RaycastHit[64];
                float Ground(float x, float z)
                {
                    var o = root.transform.TransformPoint(new Vector3(x, 30, z));
                    int n = physics.Raycast(o, Vector3.down, hits, 60);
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
                Along("main", EternalAutumnBuilder.Main, 1f);
                Along("spurs", EternalAutumnBuilder.SpurA, 1f); Along("spurs", EternalAutumnBuilder.SpurB, 1f);
                Along("spurs", EternalAutumnBuilder.SpurC, 1f); Along("spurs", EternalAutumnBuilder.SpurStele, 1f);
                Along("reveal", EternalAutumnBuilder.Reveal, 1f);
                eyes.Add(("door S", new Vector3(0, 1.75f, -34.2f)));
                eyes.Add(("door N", new Vector3(0, 1.75f, 34.2f)));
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
                        if (physics.Raycast(we, d / dist, out var hit, dist + .6f) && hit.collider.name.StartsWith("Temple ashlar")) seen++;
                    }
                    csv.AppendLine($"{set},{eye.x.ToString("0.00", Inv)},{eye.y.ToString("0.00", Inv)},{eye.z.ToString("0.00", Inv)},{seen},{targets.Count}");
                    stations[set] = stations.GetValueOrDefault(set) + 1;
                    if (seen > 0) visible[set] = visible.GetValueOrDefault(set) + 1;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(outCsv));
                File.WriteAllText(outCsv, csv.ToString());
                var sb = new StringBuilder($"temple_hidden {version}: {targets.Count} targets on the ashlar face ({face.Length} colliders); ");
                foreach (var k in stations.Keys) sb.Append($"{k}: {visible.GetValueOrDefault(k)}/{stations[k]} stations see it; ");
                bool pass = face.Length > 0 && stations.Keys.Where(k => k != "reveal").All(k => visible.GetValueOrDefault(k) == 0) && visible.GetValueOrDefault("reveal") > 0;
                return (pass ? "PASS " : "FAIL ") + sb;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// Diagnose Studio roof_backdrop_id_sweep leaks: re-render the failing rows of echo-mask.csv (local eye, yaw, pitch) with a
        /// unique colour per shell renderer (Walls/Ceiling) and white for everything else, and name the shell renderers seen.
        public static string MaskLeaks(string version, string maskCsv, int maxRows)
        {
            var root = PrefabUtility.LoadPrefabContents(EternalAutumnBuilder.Folder(version) + "/Studio_Room.prefab");
            var cam = new GameObject("leak cam").AddComponent<Camera>();
            try
            {
                var scene = root.scene;
                cam.gameObject.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cam.gameObject, scene);
                cam.scene = scene; cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.blue;
                cam.fieldOfView = 67f; cam.nearClipPlane = .08f; cam.farClipPlane = 230f; cam.allowMSAA = false; cam.allowHDR = false;
                var unlit = Shader.Find("Universal Render Pipeline/Unlit");
                var white = new Material(unlit) { color = Color.white };
                var shell = new List<Renderer>();
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    bool isShell = r.GetComponentsInParent<Transform>(true).Any(t => t.name == "Walls") || r.name == "Ceiling";
                    if (r is ParticleSystemRenderer) { r.enabled = false; continue; }
                    if (isShell) { shell.Add(r); r.sharedMaterials = Enumerable.Repeat(new Material(unlit) { color = new Color(1, 0, (shell.Count * 8) / 255f) }, r.sharedMaterials.Length).ToArray(); }
                    else r.sharedMaterials = Enumerable.Repeat(white, r.sharedMaterials.Length).ToArray();
                }
                var rt = new RenderTexture(256, 144, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                var img = new Texture2D(256, 144, TextureFormat.RGBA32, false, true);
                cam.targetTexture = rt;
                var seen = new Dictionary<string, int>(); var sb = new StringBuilder();
                int rows = 0;
                foreach (var line in File.ReadAllLines(maskCsv).Skip(1))
                {
                    var c = line.Split(',');
                    if (int.Parse(c[8], Inv) == 0 || rows >= maxRows) continue;
                    rows++;
                    var eye = new Vector3(float.Parse(c[1], Inv), float.Parse(c[2], Inv), float.Parse(c[3], Inv));
                    cam.transform.SetPositionAndRotation(root.transform.TransformPoint(eye), root.transform.rotation * Quaternion.Euler(float.Parse(c[5], Inv), float.Parse(c[4], Inv), 0));
                    cam.Render();
                    var prev = RenderTexture.active; RenderTexture.active = rt; img.ReadPixels(new Rect(0, 0, 256, 144), 0, 0); RenderTexture.active = prev;
                    var hits = new Dictionary<string, int>();
                    foreach (var p in img.GetPixels32())
                        if (p.r > 240 && p.g < 15) { int id = Mathf.RoundToInt(p.b / 8f) - 1; string n = id >= 0 && id < shell.Count ? shell[id].name : "id" + id; hits[n] = hits.GetValueOrDefault(n) + 1; }
                    sb.AppendLine($"row {c[0]} eye {c[1]},{c[2]},{c[3]} yaw {c[4]} pitch {c[5]} check {c[8]} px -> mine {string.Join(" ", hits.Select(h => h.Key + ":" + h.Value))}");
                    foreach (var h in hits) seen[h.Key] = seen.GetValueOrDefault(h.Key) + h.Value;
                }
                return $"mask leaks {version}: {rows} rows; shell renderers seen: {string.Join(" ", seen.Select(h => h.Key + ":" + h.Value))}\n" + sb;
            }
            finally { Object.DestroyImmediate(cam.gameObject); PrefabUtility.UnloadPrefabContents(root); }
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
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        static EternalAutumnEvidence()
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
            var M = EternalAutumnBuilder.Main;
            var s = new List<Step>();
            if (mode == "walk-sn")
            {
                foreach (var p in M.Skip(2).Take(5)) s.Add(Step.Move(p));                       // (-2,-24) .. (0,4)
                foreach (var p in EternalAutumnBuilder.SpurStele.Skip(1)) s.Add(Step.Move(p));  // to the stele
                s.Add(Step.Face(-5.5f, 1.3f, 4.4f)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_stele"));
                foreach (var p in EternalAutumnBuilder.SpurStele.Reverse().Skip(1)) s.Add(Step.Move(p));
                s.Add(Step.Move(M[7]));                                                         // (3,10)
                foreach (var p in EternalAutumnBuilder.Reveal.Skip(1)) s.Add(Step.Move(p));     // into the cleft
                s.Add(Step.Face(-31f, 1.2f, 13.5f)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_ruin_found"));
                foreach (var p in EternalAutumnBuilder.Reveal.Reverse().Skip(1)) s.Add(Step.Move(p));
                foreach (var p in M.Skip(8).Take(3)) s.Add(Step.Move(p));                       // (4,17) (2,24) (0,30)
                s.Add(Step.Move(0, 33.2f));
                s.Add(Step.Face(0, 1.6f, 45)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_north_door"));
            }
            else
            {
                foreach (var p in M.Reverse().Skip(2).Take(6)) s.Add(Step.Move(p));             // (0,30) .. (-4,-2)
                s.Add(Step.Move(2f, -2.5f));
                s.Add(Step.Move(EternalAutumnBuilder.PondExits[0]));                            // west shore exit, then wade in
                s.Add(Step.Move(10.5f, -2.2f));
                s.Add(Step.Shot("walk_in_pond"));
                s.Add(Step.Move(EternalAutumnBuilder.PondExits[0]));                            // and out again
                s.Add(Step.Move(1f, -5f));
                s.Add(Step.Move(M[4]));                                                         // (-6,-9)
                foreach (var p in M.Reverse().Skip(8).Take(3)) s.Add(Step.Move(p));             // (-5,-17) (-2,-24) (0,-30)
                s.Add(Step.Move(0, -33.2f));
                s.Add(Step.Face(0, 1.6f, -45)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_south_door"));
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
            if (!walker || !cam || !follow) { SessionState.SetString(Key + ".status", "FAIL setup"); Debug.LogWarning("[B8a] FAIL setup"); EditorApplication.ExitPlaymode(); return; }
            if (mode == "walk-ns") { walker.TestTeleport(new Vector3(0, .1f, 32.6f), 180); log.AppendLine("teleported to the north landing"); }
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
                Debug.Log("[B8a " + mode + "] " + outcome);
                EditorApplication.ExitPlaymode();
            }

            // Offline puzzle script (shots mode). Each entry: at phase start do the action, then capture the listed views
            // at the listed delays. Glyphs start 0/0/0; target 1/2/0 (A sun, B wave, C leaf).
            AutumnBraziers host = null;
            var plan = new List<(string label, System.Action act, (float at, string view, string shot)[] shots)>();
            float[] yawBefore = new float[3];
            void PressAll() { for (int i = 0; i < 3; i++) { yawBefore[i] = host.Brazier(i).DrumYaw; host.Press(i); } }
            plan.Add(("round 1: all braziers -> glyph 1", PressAll, new[] { (.4f, "brazier_A", "shot_brazier_A_g1_t0.4"), (2.2f, "brazier_A", "shot_brazier_A_g1"), (2.7f, "brazier_B", "shot_brazier_B_g1"), (3.2f, "brazier_C", "shot_brazier_C_g1") }));
            plan.Add(("round 2: all braziers -> glyph 2", PressAll, new[] { (2.2f, "brazier_A", "shot_brazier_A_g2"), (2.7f, "brazier_B", "shot_brazier_B_g2"), (3.2f, "brazier_C", "shot_brazier_C_g2") }));
            plan.Add(("solve: A x2 (2->0->1), C x1 (2->0)", () => { host.Press(0); host.Press(0); host.Press(2); },
                new[] { (.4f, "ruin", "shot_reveal_t0.4"), (1.0f, "ruin", "shot_reveal_t1.0"), (3.5f, "ruin", "shot_reveal_t3.5"), (4.0f, "brazier_A", "shot_solved_brazier_A"), (4.5f, "door_S", "shot_solved_door_S") }));
            plan.Add(("press after solve (must be ignored)", () => { host.Press(1); }, new[] { (1.0f, "brazier_B", "shot_after_solve_B") }));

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
                        if (t < 4f) return;   // after the room light fade (door_S at 2 s caught the lobby look)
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
                            host = Object.FindAnyObjectByType<AutumnBraziers>();
                            if (!host) { Finish("PASS shots " + Views.Length + " (no puzzle)"); return; }
                            AutumnBraziers.RewardHookCount = 0;
                            puzzle.AppendLine($"start glyphs {host.Glyph(0)}{host.Glyph(1)}{host.Glyph(2)} targets {host.Target(0)}{host.Target(1)}{host.Target(2)} solved={host.IsSolved}");
                        }
                        if (phase >= plan.Count)
                        {
                            bool ok = host.IsSolved && AutumnBraziers.RewardHookCount == 1 && host.Glyph(1) == 2;
                            puzzle.AppendLine($"END solved={host.IsSolved} hook={AutumnBraziers.RewardHookCount} glyphs {host.Glyph(0)}{host.Glyph(1)}{host.Glyph(2)} reveal={host.RevealProgress:0.00} => {(ok ? "PASS" : "FAIL")}");
                            Finish((ok ? "PASS" : "FAIL") + " shots " + Views.Length + " + puzzle " + plan.Count + " phases");
                            return;
                        }
                        var ph = plan[phase];
                        if (phaseAt < 0)
                        {
                            ph.act(); phaseAt = t; shotIdx = -1;
                            puzzle.AppendLine($"{t:0.00}s {ph.label}: glyphs {host.Glyph(0)}{host.Glyph(1)}{host.Glyph(2)} solved={host.IsSolved} hook={AutumnBraziers.RewardHookCount} last='{AutumnBraziers.LastServerEvent}'");
                        }
                        float e = t - phaseAt;
                        if (phase < 2 && e >= .4f && e < .4f + dt * 1.5f)
                            for (int i = 0; i < 3; i++)
                                puzzle.AppendLine($"  brazier {"ABC"[i]} drum yaw {yawBefore[i]:0.0} -> {host.Brazier(i).DrumYaw:0.0} at +0.4 s (shown glyph {host.Brazier(i).ShownGlyph})");
                        if (phase == 2 && e >= .4f && e < .4f + dt * 1.5f) puzzle.AppendLine($"  reveal progress at +0.4 s: {host.RevealProgress:0.00}");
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
