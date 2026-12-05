using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Shirel.EchoRealms.Grotto
{
    /// B7a evidence. Edit mode: SeamSweep (is the masonry seam hidden from the main route and both doors, visible from the
    /// reveal spur). Play (StudioPlayTest of a candidate, room at the origin, grotto coords = world):
    ///   Begin(scene, out, "walk-sn")  south spawn -> main route -> reveal spur into the seam bay (shot) -> back -> north door
    ///   Begin(scene, out, "walk-ns")  teleport to the north landing -> main route south, wading into the pool and out over
    ///                                 the east-shore exit -> south door
    ///   Begin(scene, out, "shots")    fixed-pose 960x540 renders of the Play camera (EchoCameraLook active) for the five views
    /// Walks are recorded by StudioWalkthroughRecorder at 30 fps with the camera yaw turned <= 75 deg/s (no cuts), so the mp4
    /// luma can be checked; timing.csv logs the per-frame frame number at which the walk proper starts (trim before it).
    [InitializeOnLoad]
    public static class CrystalGrottoEvidence
    {
        const string Key = "B7a.Grotto";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static string Status => SessionState.GetString(Key + ".status", "idle");

        // ------------------------------------------------------------ seam sweep (edit mode)
        public static string SeamSweep(string version, string outCsv)
        {
            var root = PrefabUtility.LoadPrefabContents(Folder(version) + "/Studio_Room.prefab");
            try
            {
                var physics = root.scene.GetPhysicsScene();
                Physics.SyncTransforms();
                var targets = new List<Vector3>();
                // Points just in front of the ashlar face; a target counts as seen when the FIRST hit along the ray is a seam block.
                for (float z = 15.35f; z <= 17.7f; z += .3f)
                    for (float y = -.1f; y <= 2.6f; y += .38f) targets.Add(new Vector3(-24.3f, y, z));
                var hits = new RaycastHit[64];
                float Ground(float x, float z)   // terrain tiles only (the vault and ribs are above every station)
                {
                    var o = root.transform.TransformPoint(new Vector3(x, 25, z));
                    int n = physics.Raycast(o, Vector3.down, hits, 40);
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
                Along("main", MainRoute, 1f);
                Along("spurA", SpurARoute, 1f);
                Along("spurC", SpurCRoute, 1f);
                Along("reveal", RevealRoute, 1f);
                eyes.Add(("door S", new Vector3(0, 1.65f, -30)));
                eyes.Add(("door N", new Vector3(0, 1.65f, 30)));
                // the elevated camera too: 3.2 m over the route (orbit camera height)
                foreach (var e in eyes.Where(e => e.set == "main").ToArray()) eyes.Add(("main cam", e.eye + Vector3.up * 1.6f));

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
                        if (physics.Raycast(we, d / dist, out var hit, dist + .4f) && hit.collider.name.StartsWith("Seam ashlar")) seen++;
                    }
                    csv.AppendLine($"{set},{eye.x.ToString("0.00", Inv)},{eye.y.ToString("0.00", Inv)},{eye.z.ToString("0.00", Inv)},{seen},{targets.Count}");
                    stations[set] = stations.GetValueOrDefault(set) + 1;
                    if (seen > 0) visible[set] = visible.GetValueOrDefault(set) + 1;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(outCsv));
                File.WriteAllText(outCsv, csv.ToString());
                var sb = new StringBuilder($"seam_hidden v{version.TrimStart('v')}: {targets.Count} targets on the ashlar face; ");
                foreach (var k in stations.Keys) sb.Append($"{k}: {visible.GetValueOrDefault(k)}/{stations[k]} stations see it; ");
                bool pass = visible.GetValueOrDefault("main") == 0 && visible.GetValueOrDefault("main cam") == 0 &&
                            visible.GetValueOrDefault("door S") == 0 && visible.GetValueOrDefault("door N") == 0 &&
                            visible.GetValueOrDefault("spurA") == 0 && visible.GetValueOrDefault("spurC") == 0 &&
                            visible.GetValueOrDefault("reveal") > 0;
                return (pass ? "PASS " : "FAIL ") + sb;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static string Folder(string version) => CrystalGrottoBuilder.Folder(version);
        static readonly Vector2[] MainRoute =
        {
            new(0,-30.5f), new(0,-28), new(1.5f,-23), new(4,-17), new(6,-10), new(3.5f,-3), new(3.5f,5),
            new(4.5f,11), new(2.5f,17), new(1,23), new(0,28), new(0,30.5f)
        };
        static readonly Vector2[] RevealRoute = { new(4.5f,11), new(0,13.8f), new(-8,15.7f), new(-14,18.6f), new(-17.5f,22.8f), new(-21.3f,22.6f), new(-22.4f,19.3f) };
        static readonly Vector2[] SpurARoute = { new(6,-10), new(9,-11.3f), new(11.5f,-12.5f) };
        static readonly Vector2[] SpurCRoute = { new(2.5f,17), new(4.6f,19.3f), new(6.5f,21.2f) };

        // ------------------------------------------------------------ fixed views (shared with the Studio plan)
        public static readonly (string name, Vector3 eye, Vector3 target)[] Views =
        {
            ("entry_S", new Vector3(0, 1.65f, -30), new Vector3(-3, .6f, 0)),
            ("entry_N", new Vector3(0, 1.65f, 30), new Vector3(-4, .6f, 2)),
            ("pool", new Vector3(4, 2.2f, -7), new Vector3(-6, -.7f, 4)),
            ("crystal_light", new Vector3(7, 1.8f, -8), new Vector3(15, 2.6f, -15)),
            ("reveal_seam", new Vector3(-22.2f, 1.7f, 20.8f), new Vector3(-24.6f, 1.2f, 16.4f)),
            // B7a2: the first frame a player sees through the south door (eye in the doorway, looking up the room).
            ("hero_door", new Vector3(0, 1.75f, -31.2f), new Vector3(-4.5f, 3.4f, 4f)),
            // B7b: the resonance controls and the tuning stele.
            ("res_A", new Vector3(9.6f, 3.0f, -10.6f), new Vector3(13.5f, 2.1f, -13.45f)),
            ("res_B", new Vector3(-5.4f, 1.9f, 15.2f), new Vector3(-8f, .9f, 18f)),
            ("res_C", new Vector3(5.2f, 1.9f, 19.6f), new Vector3(8.06f, .9f, 22.76f)),
            ("commit", new Vector3(3.6f, 1.9f, -1.4f), new Vector3(6.2f, .4f, 1f)),
            ("stele", new Vector3(3.9f, 1.6f, 7.6f), new Vector3(.8f, 1.1f, 8.5f)),
            // B7c: each resonator from ~6 m along its approach at the follow-camera height, and a hero view (rest state;
            // the same poses are shot again as solved_* after the puzzle is solved in the shots run).
            ("res_A_6m", new Vector3(8.08f, 4.0f, -10.87f), new Vector3(13.5f, 3.2f, -13.45f)),
            ("res_B_6m", new Vector3(-10.58f, 3.3f, 12.6f), new Vector3(-8f, 2.2f, 18f)),
            ("res_C_6m", new Vector3(3.82f, 3.3f, 18.52f), new Vector3(8.06f, 2.2f, 22.76f)),
            ("hero", new Vector3(-3f, 2.4f, -7f), new Vector3(-15f, 6.5f, 7f)),
        };

        // B7a2 sun-leak fixture: a Lobby-like sun (mask Default, soft shadows) added at runtime in the play-test scene only.
        // Each pose renders sun OFF, sun ON, and sun ON with the hull's shadow-only twins hidden (positive control).
        public static readonly (string name, Vector3 player, Vector3 eye)[] SunPoses =
        {
            ("pool_shore", new Vector3(3.5f, 0, 2f), new Vector3(7.5f, 2.6f, -2.5f)),
            ("south_slope", new Vector3(4f, 0, -17f), new Vector3(8f, 2.6f, -22f)),
            ("north_landing", new Vector3(1f, 0, 23f), new Vector3(4.5f, 2.6f, 18f)),
        };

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
                var frames = Path.Combine(outFolder, "frames");
                if (Directory.Exists(frames)) foreach (var f in Directory.GetFiles(frames)) File.Delete(f);
                SessionState.SetInt(StudioWalkthroughRecorder.FixedFpsKey, 30);
                StudioWalkthroughRecorder.Arm(frames);
            }
            SessionState.SetString(Key, outFolder + "|" + mode);
            SessionState.SetString(Key + ".status", "entering " + mode);
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        static CrystalGrottoEvidence()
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
            public static Step Move(float x, float z) => new() { kind = Kind.Move, p = new Vector3(x, 0, z) };
            public static Step Face(float x, float y, float z) => new() { kind = Kind.Face, p = new Vector3(x, y, z) };
            public static Step Wait(float s) => new() { kind = Kind.Wait, seconds = s };
            public static Step Shot(string n) => new() { kind = Kind.Capture, what = n };
        }

        static List<Step> Route(string mode)
        {
            var s = new List<Step>();
            if (mode == "walk-sn")
            {
                foreach (var p in MainRoute.Skip(2).Take(6)) s.Add(Step.Move(p.x, p.y));          // ... (3.5,5), (4.5,11)
                foreach (var p in RevealRoute.Skip(1)) s.Add(Step.Move(p.x, p.y));                // into the seam bay
                s.Add(Step.Face(-24.5f, 1.3f, 16.4f)); s.Add(Step.Wait(1f)); s.Add(Step.Shot("walk_seam_found"));
                foreach (var p in RevealRoute.Reverse().Skip(1)) s.Add(Step.Move(p.x, p.y));      // back to (4.5,11)
                foreach (var p in MainRoute.Skip(8).Take(3)) s.Add(Step.Move(p.x, p.y));          // (2.5,17) (1,23) (0,28)
                s.Add(Step.Move(0, 30.3f));
                s.Add(Step.Face(0, 1.6f, 40)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_north_door"));
            }
            else
            {
                foreach (var p in MainRoute.Reverse().Skip(2).Take(4)) s.Add(Step.Move(p.x, p.y)); // (1,23) .. (4.5,11)
                s.Add(Step.Move(3.5f, 5));
                s.Add(Step.Move(-0.5f, 4.15f));    // north shore exit, then wade in
                s.Add(Step.Move(-3.5f, 2.8f));
                s.Add(Step.Shot("walk_in_pool"));
                s.Add(Step.Move(-3f, .8f));
                s.Add(Step.Move(-0.5f, -0.15f));   // walk out over the south shore exit
                s.Add(Step.Move(3.5f, -3));
                foreach (var p in MainRoute.Reverse().Skip(6).Take(4)) s.Add(Step.Move(p.x, p.y)); // (3.5,-3) (6,-10) (4,-17) (1.5,-23)
                s.Add(Step.Move(0, -28)); s.Add(Step.Move(0, -30.3f));
                s.Add(Step.Face(0, 1.6f, -40)); s.Add(Step.Wait(.8f)); s.Add(Step.Shot("walk_south_door"));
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
            var timing = new StringBuilder("frame,t,step,x,y,z,camYaw,walking\n");
            const int Fps = 30;
            int startFrame = Time.frameCount, index = 0, walkFrame = -1, settle = 0;
            float stepStart = 0, stuckSince = 0, yaw = 0, toneStart = -1;
            int toneRound = 0, toneShot = -1, solveShot = -1;
            float solveAt = -1;
            Vector3 lastPos = default;
            var route = mode.StartsWith("walk") ? Route(mode) : null;
            Color32[] lastPixels = null;
            Light sun = null; Renderer[] twins = null;
            var sunPx = new Color32[3][];
            var sunCsv = new StringBuilder("pose,variant,mean_luma,mean_abs_diff_vs_off,pixels_diff_gt8\n");
            if (!walker || !cam || !follow) { Finish($"FAIL setup walker {walker} cam {cam} follow {follow}"); return; }
            if (mode == "walk-ns") { walker.TestTeleport(new Vector3(0, .1f, 28.5f), 180); log.AppendLine("teleported to the north landing"); }
            yaw = walker.transform.eulerAngles.y;
            PlayerController.TestMoveOverride = Vector2.zero;
            CameraFollow.TestLockLook = true;
            follow.TestSetLook(yaw, 12);
            SessionState.SetString(Key + ".status", "running " + mode);
            EditorApplication.update += Tick;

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
                lastPixels = px;
                File.WriteAllBytes(Path.Combine(outFolder, name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
                log.AppendLine($"{T():0.00}s capture {name} mean luma {(sum / px.Length).ToString("0.0", Inv)} cam {cam.transform.position.ToString("F2")}");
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
                if (timing.Length > 40) File.WriteAllText(Path.Combine(outFolder, mode + "_timing.csv"), timing.ToString());
                SessionState.SetString(Key + ".status", outcome.Split('\n')[0]);
                Debug.Log("[B7a " + mode + "] " + outcome);
                EditorApplication.ExitPlaymode();
            }

            void Tick()
            {
                try
                {
                    if (!EditorApplication.isPlaying || !walker) { Finish("FAIL play ended"); return; }
                    float t = T(), dt = 1f / Fps;
                    var pos = walker.transform.position;
                    if (mode == "shots")
                    {
                        if (t < 2f) return;
                        follow.enabled = false;
                        // Each view: pose the camera, let EchoCameraLook and the frame settle for 3 frames, render.
                        int v = settle / 4;
                        if (v >= Views.Length)
                        {
                            // B7b: two tone rounds after the fixed views. Press A/B/C once (offline path), wait 2.5 s for the
                            // grow and glow fades, then shoot the three resonator views as shot_res_X_t1 / _t2 (0.5 s each).
                            var res = Object.FindAnyObjectByType<GrottoResonance>();
                            if (!res) { Finish("PASS shots " + Views.Length + " (no resonance)"); return; }
                            if (toneRound >= 2)
                            {
                                // B7c: solve (tones are 2/2/2 after two rounds; target 1/2/0: A twice, C once), commit, wait
                                // for the 3 s brighten, then shoot the solved hero from the door, the pool and the hero pose.
                                if (solveAt < 0)
                                {
                                    res.Press(0); res.Press(0); res.Press(2); res.Press(GrottoResonance.CommitControl);
                                    solveAt = t; log.AppendLine($"{t:0.00}s solve: solved={res.IsSolved} tones {res.Tone(0)}{res.Tone(1)}{res.Tone(2)}");
                                }
                                string[] sv = { "hero_door", "pool", "hero" };
                                float se = t - solveAt - 4f;
                                int si = se < 0 ? -1 : (int)(se / .5f);
                                if (si >= sv.Length) { Finish("PASS shots " + Views.Length + " + tone rounds " + toneRound + " + solved " + sv.Length + " solved=" + res.IsSolved); return; }
                                if (si >= 0)
                                {
                                    var sview = Views.First(x => x.name == sv[si]);
                                    cam.transform.SetPositionAndRotation(sview.eye, Quaternion.LookRotation(sview.target - sview.eye));
                                    cam.fieldOfView = 66;
                                    if (se - si * .5f > .3f && solveShot < si) { solveShot = si; Capture("shot_solved_" + sv[si]); }
                                }
                                return;
                            }
                            if (toneStart < 0) { for (int i = 0; i < 3; i++) res.Press(i); toneStart = t; toneShot = -1; }
                            float e = t - toneStart - 2.5f;
                            int shot = e < 0 ? 0 : (int)(e / .5f);
                            if (shot >= 3) { toneRound++; toneStart = -1; return; }
                            var rv = Views[6 + shot];
                            cam.transform.SetPositionAndRotation(rv.eye, Quaternion.LookRotation(rv.target - rv.eye));
                            cam.fieldOfView = 66;
                            if (e >= 0 && e - shot * .5f > .3f && toneShot < shot) { toneShot = shot; Capture($"shot_{rv.name}_t{toneRound + 1}"); }
                            return;
                        }
                        var view = Views[v];
                        cam.transform.SetPositionAndRotation(view.eye, Quaternion.LookRotation(view.target - view.eye));
                        cam.fieldOfView = 66;
                        if (settle % 4 == 3) Capture("shot_" + view.name);
                        settle++;
                        return;
                    }
                    if (mode == "sunleak")
                    {
                        if (t < 2f) return;
                        if (!sun)
                        {
                            var go = new GameObject("B7a2 fixture sun (runtime only)") { hideFlags = HideFlags.DontSave };
                            sun = go.AddComponent<Light>();
                            sun.type = LightType.Directional; sun.intensity = 1.6f; sun.color = new Color(1f, .93f, .78f);
                            sun.shadows = LightShadows.Soft; sun.renderingLayerMask = 1;
                            go.transform.rotation = Quaternion.Euler(50, 330, 0);
                            twins = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r => r.name.StartsWith("Hull shadow")).ToArray();
                            log.AppendLine($"fixture sun added (Lobby values: 1.6, rot 50/330, mask Default, soft shadows); {twins.Length} hull shadow twins");
                        }
                        follow.enabled = false;
                        // per pose: 30 frames settle after the teleport, then 3 variants x 6 frames
                        const int per = 30 + 18;
                        int pose = settle / per, k = settle % per;
                        if (pose >= SunPoses.Length)
                        {
                            sun.enabled = false;
                            foreach (var r in twins) r.forceRenderingOff = false;
                            File.WriteAllText(Path.Combine(outFolder, "sunleak.csv"), sunCsv.ToString());
                            Finish("DONE sunleak " + SunPoses.Length + " poses");
                            return;
                        }
                        var sp = SunPoses[pose];
                        if (k == 0)
                        {
                            var o = new Vector3(sp.player.x, 40, sp.player.z);
                            float gy = Physics.Raycast(o, Vector3.down, out var gh, 80, ~0, QueryTriggerInteraction.Ignore) ? gh.point.y : 0;
                            walker.TestTeleport(new Vector3(sp.player.x, gy + .1f, sp.player.z), 0);
                        }
                        var look = walker.transform.position + Vector3.up * 1.1f;
                        cam.transform.SetPositionAndRotation(sp.eye, Quaternion.LookRotation(look - sp.eye));
                        cam.fieldOfView = 50;
                        if (k >= 30)
                        {
                            int variant = (k - 30) / 6, sub = (k - 30) % 6;
                            sun.enabled = variant > 0;
                            foreach (var r in twins) r.forceRenderingOff = variant == 2;
                            if (sub == 5)
                            {
                                string vn = variant == 0 ? "sun_off" : variant == 1 ? "sun_on" : "sun_on_no_twins_control";
                                Capture($"sunleak_{sp.name}_{vn}");
                                sunPx[variant] = lastPixels;
                                double mean = 0, diff = 0; int big = 0;
                                for (int i = 0; i < lastPixels.Length; i++)
                                {
                                    var c = lastPixels[i]; double l = .2126 * c.r + .7152 * c.g + .0722 * c.b; mean += l;
                                    if (variant > 0) { var b = sunPx[0][i]; double d = System.Math.Abs(l - (.2126 * b.r + .7152 * b.g + .0722 * b.b)); diff += d; if (d > 8) big++; }
                                }
                                sunCsv.AppendLine($"{sp.name},{vn},{(mean / lastPixels.Length).ToString("0.00", Inv)},{(diff / lastPixels.Length).ToString("0.000", Inv)},{big}");
                            }
                        }
                        settle++;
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
                catch (System.Exception e) { Finish("FAIL exception " + e); }
            }
        }
    }
}
