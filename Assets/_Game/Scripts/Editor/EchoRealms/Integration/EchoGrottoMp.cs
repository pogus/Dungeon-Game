using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Shirel.EchoRealms.Grotto;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Shirel.EchoRealms.Integration
{
    /// B7b two-peer fixture for the Crystal Grotto resonance puzzle on an isolated test floor (template: EchoGroveMp).
    /// Opt-in through the main project's Library/EchoGrottoMp/enabled file; the seed comes from Library/EchoGrottoMp/seed.txt.
    /// At Level_Dungeon load (both editors) LevelDirector's catalog is swapped for an unsaved copy whose Level01 entry is the
    /// B7b test config (StudioDrafts/EchoIntegration). Nothing saved changes. Step labels: Library/VaultKeyMp/remote/label.txt;
    /// reports go to <peer>_<label>.txt there.
    [InitializeOnLoad]
    public static class EchoGrottoMp
    {
        const int Level = 0;
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        public const string TestDef = EchoGrovePlacement.Draft + "/B7b_Grotto_Def.asset";
        public const string TestConfig = EchoGrovePlacement.Draft + "/B7b_Level01_Grotto_FloorConfig.asset";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string Project = Path.GetDirectoryName(Application.dataPath);
        static readonly bool Clone = Path.GetFileName(Project).EndsWith("_clone_0", StringComparison.Ordinal);
        static readonly string MainProject = Clone ? Path.GetFullPath(Path.Combine(Project, "../Dungeon-Game")) : Project;
        static string Remote => Path.Combine(MainProject, "Library/VaultKeyMp/remote");
        static string Dir => Path.Combine(MainProject, "Library/EchoGrottoMp");
        static bool Enabled => File.Exists(Path.Combine(Dir, "enabled"));
        static string Peer => Clone ? "clone" : "host";
        static int Seed => int.Parse(File.ReadAllText(Path.Combine(Dir, "seed.txt")).Trim(), Inv);

        static EchoGrottoMp() => SceneManager.sceneLoaded += SetTestCatalog;

        static void SetTestCatalog(Scene scene, LoadSceneMode mode)
        {
            if (!Enabled || scene.name != LevelFlow.LevelSceneName || !LevelDirector.Instance) return;
            var field = typeof(LevelDirector).GetField("catalog", Members);
            var copy = Object.Instantiate((LevelCatalog)field.GetValue(LevelDirector.Instance));
            copy.hideFlags = HideFlags.DontSave;
            var cfg = AssetDatabase.LoadAssetAtPath<FloorConfig>(TestConfig);
            using (var so = new SerializedObject(copy))
            {
                so.FindProperty("levels").GetArrayElementAtIndex(Level).objectReferenceValue = cfg;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            field.SetValue(LevelDirector.Instance, copy);
            Debug.Log("[EchoGrottoMp] " + Peer + " using " + (cfg ? cfg.name : "MISSING test config"));
        }

        // ---------- test assets (Edit Mode, main editor) ----------
        /// Grotto definition copy (weight) + a Level01 copy whose pool holds it, under StudioDrafts/EchoIntegration only.
        public static string MakeTestAssets(string version, float weight)
        {
            var baseDef = AssetDatabase.LoadAssetAtPath<RoomDefinition>($"Assets/_Game/Rooms/StudioDrafts/CrystalGrotto/{version}/Definitions/Studio_Room_Def.asset");
            if (!baseDef || !baseDef.RoomPrefab) return "grotto definition or prefab missing for " + version;
            var def = EchoGrovePlacement.WeightedCopy(baseDef, weight);
            def.name = "B7b_Grotto_Def";
            AssetDatabase.DeleteAsset(TestDef);
            AssetDatabase.CreateAsset(def, TestDef);
            var cfg = EchoGrovePlacement.MixedConfig(def, "B7b_Level01_Grotto_FloorConfig");
            AssetDatabase.DeleteAsset(TestConfig);
            AssetDatabase.CreateAsset(cfg, TestConfig);
            AssetDatabase.SaveAssets();
            return $"saved {TestDef} (weight {weight}, prefab {AssetDatabase.GetAssetPath(def.RoomPrefab)}) and {TestConfig} ({cfg.RoomPool.Length} rooms)";
        }

        /// First seeds of the level-1 series whose test floor holds the Grotto (main path first).
        public static string FindSeeds(int seeds)
        {
            var cfg = AssetDatabase.LoadAssetAtPath<FloorConfig>(TestConfig);
            var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(TestDef);
            var hits = new List<string>(); int placed = 0;
            bool log = Debug.unityLogger.logEnabled;
            try
            {
                Debug.unityLogger.logEnabled = false;
                for (int k = 0; k < seeds; k++)
                {
                    int seed = EchoGrovePlacement.SeedAt(k);
                    var g = GraphGenerator.Generate(cfg, new Vector3(0, -5000, 0), Vector3.forward, null, seed);
                    int end = g.Nodes.FirstOrDefault(x => x.Room == cfg.EndRoom)?.Id ?? -1;
                    var main = new HashSet<int>();
                    for (int node = end; node > 0; node = g.Edges.First(e => e.TargetNodeId == node).SourceNodeId) main.Add(node);
                    var gn = g.Nodes.Where(x => x.Room == def).ToList();
                    if (gn.Count == 0) continue;
                    placed++;
                    if (hits.Count < 10) hits.Add($"{seed}(node {gn[0].Id}{(main.Contains(gn[0].Id) ? " main" : " branch")}, rooms {g.Nodes.Count})");
                }
            }
            finally { Debug.unityLogger.logEnabled = log; }
            return $"grotto on {placed}/{seeds}; {string.Join(" ", hits)}";
        }

        // ---------- network ----------
        public static string PublishHostPort()
        {
            int port = EditorPrefs.GetInt("Reliquary.DevHostPort", 7777);
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Path.Combine(Dir, "host_port.txt"), port.ToString(Inv));
            return "host port " + port;
        }

        public static string AdoptHostPort()
        {
            if (!Clone || EditorApplication.isPlaying) throw new InvalidOperationException("Clone, Edit Mode only.");
            int port = int.Parse(File.ReadAllText(Path.Combine(Dir, "host_port.txt")).Trim(), Inv);
            EditorPrefs.SetInt("Reliquary.DevHostPort", port);
            return "clone uses port " + port;
        }

        public static string StartFloor()
        {
            var session = LevelSession.Instance;
            if (!Enabled || Clone || !EditorApplication.isPlaying || !session || !session.isServer || !LevelSession.LocalPlayer())
                throw new InvalidOperationException("Enable the fixture and wait for the host's own player in Lobby_scene.");
            var rpc = typeof(LevelSession).GetMethod("BeginTravelObserversRpc", Members);
            var load = typeof(LevelSession).GetMethod("ServerSceneWork", Members);
            const LevelFlow.TravelKind kind = LevelFlow.TravelKind.EnterFromHub;
            rpc.Invoke(session, new object[] { LevelFlow.Current.serial + 1, (int)kind, Level, Seed, 0 }); // runSeed 0: test pool, no Echo plan
            session.StartCoroutine((IEnumerator)load.Invoke(session, new object[] { kind }));
            return "travel sent, seed " + Seed;
        }

        // ---------- lookups ----------
        static GrottoResonance Host()
        {
            var h = Object.FindAnyObjectByType<GrottoResonance>();
            if (!h) throw new InvalidOperationException("No Grotto on this floor.");
            return h;
        }

        static EchoRealmRoom Grotto() => Host().GetComponentInParent<EchoRealmRoom>();
        static Transform RoomRoot() { var e = Grotto(); return e ? e.transform : Host().transform.parent; }

        static List<GeneratedRoomDoor> GrottoDoors()
        {
            var root = RoomRoot();
            var list = new List<GeneratedRoomDoor>();
            foreach (var z in new[] { -32.5f, 32.5f })
            {
                var p = root.TransformPoint(new Vector3(0, 0, z));
                var d = Object.FindObjectsByType<GeneratedRoomDoor>()
                    .Where(x => Vector3.Distance(Flat(x.transform.position), Flat(p)) < 3f)
                    .OrderBy(x => Vector3.Distance(x.transform.position, p)).FirstOrDefault();
                if (d) list.Add(d);
            }
            return list;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        static Vector3 Ground(Vector3 p)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 6f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !h.collider.GetComponentInParent<PlayerController>() && !h.collider.GetComponentInParent<GrottoResonanceControl>())
                .OrderBy(h => h.distance).ToArray();
            return hits.Length > 0 ? hits[0].point + Vector3.up * .05f : p;
        }

        static PlayerController Me()
        {
            var p = EditorApplication.isPlaying ? LevelSession.LocalPlayer() : null;
            if (!p) throw new InvalidOperationException("No local player.");
            return p;
        }

        static string Place(Vector3 feet, Vector3 lookAt)
        {
            var me = Me();
            var dir = Flat(lookAt - feet);
            float yaw = dir.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(dir).eulerAngles.y : me.transform.eulerAngles.y;
            me.TestTeleport(feet, yaw);
            LevelSession.SnapCamera(yaw);
            Physics.SyncTransforms();
            return $"{Peer} at {V(me.transform.position)} yaw {yaw:0}";
        }

        /// Stand `dist` m from a control, on the side of a walkable approach point (grotto coords), facing it.
        static string NearControl(GrottoResonanceControl c, Vector2 approach, float dist)
        {
            var root = RoomRoot();
            var at = c.InteractPoint;
            var a = root.TransformPoint(new Vector3(approach.x, 0, approach.y));
            var dir = Flat(a - at).normalized;
            return Place(Ground(at + dir * dist), at + Vector3.up * .8f);
        }

        // ---------- positioning ----------
        public static string GoResA() => NearControl(Host().Resonator(0), new Vector2(11.5f, -12.5f), 1.8f);
        public static string GoResB() => NearControl(Host().Resonator(1), new Vector2(-9f, 15.9f), 1.8f);
        public static string GoResC() => NearControl(Host().Resonator(2), new Vector2(6.5f, 21.2f), 1.8f);
        public static string GoCommitWest() => NearControl(Host().Commit, new Vector2(3.5f, 1f), 1.8f);
        public static string GoCommitSouth() => NearControl(Host().Commit, new Vector2(4.6f, -2.2f), 1.8f);
        /// East of the commit stone, facing west past it towards the pool and the hero formation (the payoff view).
        public static string GoCommitEast() => NearControl(Host().Commit, new Vector2(9.2f, -.4f), 1.9f);
        public static string GoCommitEastNear() => NearControl(Host().Commit, new Vector2(9.2f, 1.6f), 1.6f);

        /// Look diagnostic: render the local camera as is, with the sun off, with the player fill off and with
        /// EchoCameraLook off; mean luma per variant plus the render-pipeline / quality / layer facts that can make two
        /// peers render the same room differently. -> <peer>_diag_<label>.txt (+ pngs).
        public static string Diag()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            var cam = Camera.main;
            if (!cam) throw new InvalidOperationException("No main camera.");
            string label = Label();
            var s = new StringBuilder($"peer={Peer} label={label} time={Time.time:0.00}\n");
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            s.AppendLine($"quality={QualitySettings.GetQualityLevel()}:{QualitySettings.names[QualitySettings.GetQualityLevel()]} pipeline={(rp ? rp.name : "none")} defaultPipeline={(UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline ? UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline.name : "none")}");
            var sun = RenderSettings.sun;
            s.AppendLine($"sun={(sun ? sun.name : "none")} enabled={(sun && sun.enabled)} mask={(sun ? sun.renderingLayerMask : 0)} intensity={(sun ? sun.intensity : 0):0.##}");
            var root = RoomRoot();
            var rs = root.GetComponentsInChildren<Renderer>().Take(400).ToArray();
            s.AppendLine("grotto renderer masks: " + string.Join(" ", rs.GroupBy(r => r.renderingLayerMask).Select(g => $"{g.Key}x{g.Count()}")));
            var fills = Object.FindObjectsByType<GrottoPlayerFill>();
            foreach (var f in fills) { var l = f.GetComponent<Light>(); s.AppendLine($"fill {f.name} enabled={l.enabled} range={l.range:0.##} intensity={l.intensity:0.##} mask={l.renderingLayerMask} pos={V(l.transform.position)}"); }
            var look = cam.GetComponent<EchoCameraLook>();
            var variants = new (string name, Action off, Action on)[]
            {
                ("asis", null, null),
                ("sun_off", () => { if (sun) sun.enabled = false; }, () => { if (sun) sun.enabled = true; }),
                ("fill_off", () => { foreach (var f in fills) f.GetComponent<Light>().enabled = false; }, null),
                ("look_off", () => { if (look) look.enabled = false; }, () => { if (look) look.enabled = true; }),
            };
            var rt = RenderTexture.GetTemporary(640, 360, 24);
            var img = new Texture2D(640, 360, TextureFormat.RGB24, false);
            try
            {
                foreach (var v in variants)
                {
                    v.off?.Invoke();
                    var old = cam.targetTexture; var oldActive = RenderTexture.active;
                    cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                    img.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); img.Apply();
                    cam.targetTexture = old; RenderTexture.active = oldActive;
                    v.on?.Invoke();
                    var px = img.GetPixels32(); double sum = 0;
                    foreach (var c in px) sum += .2126 * c.r + .7152 * c.g + .0722 * c.b;
                    s.AppendLine($"variant {v.name} mean_luma={sum / px.Length:0.0}");
                    File.WriteAllBytes(Path.Combine(Remote, $"{Peer}_diag_{label}_{v.name}.png"), img.EncodeToPNG());
                }
            }
            finally { RenderTexture.ReleaseTemporary(rt); Object.DestroyImmediate(img); }
            File.WriteAllText(Path.Combine(Remote, $"{Peer}_diag_{label}.txt"), s.ToString());
            return s.ToString();
        }

        /// South entry, looking north at the hero crystal (first-frame view).
        public static string GoEntryS()
        {
            var r = RoomRoot();
            return Place(Ground(r.TransformPoint(new Vector3(0, 0, -29f))), r.TransformPoint(new Vector3(-15, 4, 7)));
        }

        /// Pool edge, looking at the hero crystal (shows the brighten).
        public static string GoPool()
        {
            var r = RoomRoot();
            return Place(Ground(r.TransformPoint(new Vector3(-0.5f, 0, 2f))), r.TransformPoint(new Vector3(-15, 3, 7)));
        }

        /// 9 m beyond the south Grotto door, in the neighbouring room, looking away from the Grotto.
        public static string GoOther()
        {
            var root = RoomRoot();
            var door = GrottoDoors().First();
            var outward = Flat(door.transform.position - root.position).normalized;
            var feet = Ground(door.transform.position + outward * 9f);
            return Place(feet, feet + outward * 5f + Vector3.up * 1.5f);
        }

        // ---------- interaction ----------
        static IInteractable Target()
        {
            Me();
            var t = Object.FindAnyObjectByType<DoorInteractor>()?.Current;
            if (t == null) throw new InvalidOperationException("No current prompt.");
            return t;
        }

        /// Press whatever the interactor targets now (the same Interact() that E calls).
        public static string Press()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            var t = Target();
            string s = $"{Peer} pressed {(t is Component c ? c.name : t.GetType().Name)} ({t.Prompt}) at t={Time.time:0.00} frame={Time.frameCount}";
            t.Interact();
            Debug.Log("[EchoGrottoMp] " + s);
            return s;
        }

        /// Press the targeted resonator and time how long until the local glow shows the new tone
        /// (pressing peer: RPC round trip + presentation). Result -> <peer>_<label>.txt.
        public static string PressTimed()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            var t = Target();
            var ctrl = t as GrottoResonanceControl;
            if (!ctrl || ctrl.Index >= GrottoResonance.CommitControl) throw new InvalidOperationException("Target is not a resonator.");
            string label = Label();
            int before = ctrl.ShownTone;
            double t0 = EditorApplication.timeSinceStartup;
            t.Interact();
            EditorApplication.update += Wait;
            return $"{Peer} timed press on {ctrl.name} from tone {before}";

            void Wait()
            {
                double dt = EditorApplication.timeSinceStartup - t0;
                if (!EditorApplication.isPlaying || !ctrl) { EditorApplication.update -= Wait; return; }
                if (ctrl.ShownTone == before && dt < 3) return;
                EditorApplication.update -= Wait;
                string s = $"{Peer} {ctrl.name} tone {before}->{ctrl.ShownTone} shown after {dt * 1000:0} ms{(dt >= 3 ? " (TIMEOUT)" : "")}";
                File.WriteAllText(Path.Combine(Remote, $"{Peer}_{label}.txt"), s + "\n");
                Debug.Log("[EchoGrottoMp] " + s);
            }
        }

        /// Two Interact() calls in the same frame (two commit RPCs in one tick from this peer).
        public static string DoublePress()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            var t = Target();
            int f = Time.frameCount;
            t.Interact(); t.Interact();
            string s = $"{Peer} double-pressed {(t is Component c ? c.name : "?")} in frame {f}=={Time.frameCount}";
            Debug.Log("[EchoGrottoMp] " + s);
            return s;
        }

        /// Arms a press of the current target at the UTC unix-ms time in Library/EchoGrottoMp/press_at.txt, so both peers
        /// press inside the same network tick. Fires twice in that frame when `twice` (label text "twice").
        public static string PressAtArmed()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            long at = long.Parse(File.ReadAllText(Path.Combine(Dir, "press_at.txt")).Trim(), Inv);
            bool twice = Label().Contains("twice");
            var t = Target();
            string label = Label();
            EditorApplication.update += Fire;
            return $"{Peer} armed for {at}";

            void Fire()
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Fire; return; }
                if (now < at) return;
                EditorApplication.update -= Fire;
                t.Interact(); if (twice) t.Interact();
                string s = $"{Peer} fired at unixms={now} (late {now - at} ms) frame={Time.frameCount} time={Time.time:0.000} presses={(twice ? 2 : 1)}";
                File.WriteAllText(Path.Combine(Remote, $"{Peer}_{label}_fire.txt"), s + "\n");
                Debug.Log("[EchoGrottoMp] " + s);
            }
        }

        /// Host only: snapshot of the server-side counters (reward hook count, last server event).
        public static string ServerCounters() =>
            $"rewardHookCount={GrottoResonance.RewardHookCount} lastServerEvent={GrottoResonance.LastServerEvent}";

        public static string ResetCounters() { GrottoResonance.RewardHookCount = 0; GrottoResonance.LastServerEvent = ""; return "counters reset"; }

        public static string LookOn()
        {
            var cam = Camera.main;
            if (!cam) throw new InvalidOperationException("No main camera.");
            if (!cam.TryGetComponent<EchoCameraLook>(out _)) cam.gameObject.AddComponent<EchoCameraLook>();
            return Peer + " EchoCameraLook on " + cam.name;
        }

        public static string WalkDoorS() => WalkDoor(0);
        public static string WalkDoorN() => WalkDoor(1);

        /// Stand 2.2 m outside a Grotto door, open it, walk in until 5 m past the door plane (or 10 s).
        static string WalkDoor(int i)
        {
            var root = RoomRoot();
            var doors = GrottoDoors();
            if (i >= doors.Count) throw new InvalidOperationException($"Grotto has {doors.Count} doors.");
            var door = doors[i];
            string label = Label();
            var inward = Flat(root.position - door.transform.position).normalized;
            var start = Ground(door.transform.position - inward * 2.2f);
            Place(start, door.transform.position + inward * 6f + Vector3.up * 1.5f);
            bool wasOpen = door.IsOpen;
            if (!door.IsOpen) door.Interact();
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            var log = new StringBuilder($"{Peer} walk door {i} {door.name} at {V(door.transform.position)} openBefore={wasOpen}\n");
            double t0 = EditorApplication.timeSinceStartup;
            EditorApplication.update += Step;
            return $"walk {i} started from {V(start)}";

            void Step()
            {
                double t = EditorApplication.timeSinceStartup - t0;
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Step; PlayerController.TestMoveOverride = null; return; }
                var me = LevelSession.LocalPlayer();
                float depth = Vector3.Dot(Flat(me.transform.position - door.transform.position), inward);
                if (t < 1.4) { PlayerController.TestMoveOverride = null; return; }
                if (depth >= 5f || t > 10.4)
                {
                    EditorApplication.update -= Step;
                    PlayerController.TestMoveOverride = null;
                    log.AppendLine($"doorOpen={door.IsOpen} end={V(me.transform.position)} depthPastDoor={depth:0.00} seconds={t:0.0}");
                    log.AppendLine(depth >= 5f ? "RESULT crossed" : "RESULT blocked");
                    File.WriteAllText(Path.Combine(Remote, $"{Peer}_{label}.txt"), log.ToString());
                    return;
                }
                PlayerController.TestMoveOverride = Vector2.up;
            }
        }

        // ---------- evidence ----------
        static string Label()
        {
            string s = File.Exists(Path.Combine(Remote, "label.txt")) ? File.ReadAllText(Path.Combine(Remote, "label.txt")).Trim() : "x";
            return string.IsNullOrEmpty(s) ? "x" : s;
        }

        static string V(Vector3 v) => $"({v.x.ToString("0.##", Inv)},{v.y.ToString("0.##", Inv)},{v.z.ToString("0.##", Inv)})";
        static string C(Color c) => $"({c.r:0.###},{c.g:0.###},{c.b:0.###})";

        public static string Report()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            string label = Label();
            var s = new StringBuilder();
            var net = PurrNet.NetworkManager.main;
            s.AppendLine($"peer={Peer} label={label} isPlaying={EditorApplication.isPlaying} time={Time.time:0.00} utc={DateTime.UtcNow:HH:mm:ss}");
            if (net) s.AppendLine($"network client={net.clientState} server={net.serverState} players={net.playerCount}");
            var travel = LevelFlow.Current;
            var director = LevelDirector.Instance;
            s.AppendLine($"travelSerial={travel.serial} generatedSerial={(director ? director.GeneratedSerial : -1)} level={travel.levelIndex} seed={travel.seed} travelling={LevelFlow.IsTravelling}");
            GrottoResonance host = null;
            try { host = Host(); } catch (InvalidOperationException) { }
            Transform root = host ? RoomRoot() : null;
            var me = EditorApplication.isPlaying ? LevelSession.LocalPlayer() : null;
            if (me)
            {
                bool inside = root && Mathf.Abs(root.InverseTransformPoint(me.transform.position).x) < 27.5f &&
                              Mathf.Abs(root.InverseTransformPoint(me.transform.position).z) < 32.5f;
                s.AppendLine($"localPlayer owner={me.owner} pos={V(me.transform.position)} inGrottoFootprint={inside}");
            }
            foreach (var p in Object.FindObjectsByType<PlayerController>())
                s.AppendLine($"player owner={p.owner} pos={V(p.transform.position)} isOwner={p.isOwner}");
            var cam = Camera.main;
            if (cam)
            {
                var look = cam.GetComponent<EchoCameraLook>();
                var sky = cam.GetComponent<Skybox>();
                s.AppendLine($"camera pos={V(cam.transform.position)} echoLook={(look ? "on" : "off")} currentRoom={(look && look.CurrentRoom ? look.CurrentRoom.name : "none")} " +
                             $"cameraSky={(sky && sky.enabled && sky.material ? sky.material.name : "none")} clear={cam.clearFlags}");
            }
            s.AppendLine($"global skybox={(RenderSettings.skybox ? RenderSettings.skybox.name : "none")} ambientMode={RenderSettings.ambientMode} ambientSky={C(RenderSettings.ambientSkyColor)} " +
                         $"ambientEquator={C(RenderSettings.ambientEquatorColor)} ambientGround={C(RenderSettings.ambientGroundColor)} ambientIntensity={RenderSettings.ambientIntensity:0.###} " +
                         $"fog={RenderSettings.fog} fogColor={C(RenderSettings.fogColor)} fogDensity={RenderSettings.fogDensity:0.####} sun={(RenderSettings.sun ? RenderSettings.sun.name : "none")}");
            var lights = Object.FindObjectsByType<Light>().Where(l => l.isActiveAndEnabled).ToArray();
            s.AppendLine($"lights active={lights.Length} directional={string.Join(";", lights.Where(l => l.type == LightType.Directional).Select(l => $"{l.name}:{l.intensity:0.##}:{C(l.color)}:mask{l.renderingLayerMask}"))} " +
                         $"inGrotto={(root ? lights.Count(l => l.transform.IsChildOf(root)) : 0)}");
            if (host)
            {
                s.AppendLine($"grotto {root.name} pos={V(root.position)} yaw={root.eulerAngles.y:0} roomIndex={host.RoomIndex}");
                foreach (var d in GrottoDoors()) s.AppendLine($"grottoDoor {d.name} pos={V(d.transform.position)} open={d.IsOpen} locked={d.IsLocked}");
                var tones = new StringBuilder();
                for (int i = 0; i < GrottoResonance.ToneCount; i++)
                {
                    var r = host.Resonator(i);
                    tones.Append($" {"ABC"[i]}:synced={host.Tone(i)}({GrottoResonance.ToneNames[host.Tone(i)]}) shown={(r ? r.ShownTone : -1)} target={host.Target(i)}");
                }
                s.AppendLine("resonance solved=" + host.IsSolved + tones);
                s.AppendLine($"server rewardHookCount={GrottoResonance.RewardHookCount} lastServerEvent={GrottoResonance.LastServerEvent}");
                foreach (var a in root.GetComponentsInChildren<TempleRoomAction>(true))
                    s.AppendLine($"action {a.name} resolved={a.Resolved}");
            }
            var session = LevelSession.Instance;
            if (session && typeof(LevelSession).GetField("resolvedRoomActions", Members)?.GetValue(session) is IEnumerable list)
                s.AppendLine("resolvedRoomActions=[" + string.Join(",", list.Cast<object>()) + "]");
            if (session && typeof(LevelSession).GetField("roomControls", Members)?.GetValue(session) is IEnumerable rc)
                s.AppendLine("roomControls=[" + string.Join(",", rc.Cast<object>().Select(o =>
                {
                    long k = Convert.ToInt64(o);
                    return $"r{(k >> 16) & 0xFFFF}c{(k >> 8) & 0xFF}={k & 0xFF}";
                })) + "]");
            var target = Object.FindAnyObjectByType<DoorInteractor>()?.Current;
            s.AppendLine(target == null ? "interactor none" : $"interactor {(target is Component c ? c.name : "?")} prompt=\"{target.Prompt}\"");
            Directory.CreateDirectory(Remote);
            string path = Path.Combine(Remote, $"{Peer}_{label}.txt");
            File.WriteAllText(path, s.ToString());
            return Path.GetFileName(path);
        }

        public static string Shot()
        {
            var cam = Camera.main;
            if (!cam) throw new InvalidOperationException("No main camera.");
            string path = Path.Combine(Remote, $"{Peer}_{Label()}.png");
            var rt = RenderTexture.GetTemporary(1280, 720, 24);
            var old = cam.targetTexture; var oldActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var img = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                img.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); img.Apply();
                File.WriteAllBytes(path, img.EncodeToPNG());
                Object.DestroyImmediate(img);
            }
            finally { cam.targetTexture = old; RenderTexture.active = oldActive; RenderTexture.ReleaseTemporary(rt); }
            return Path.GetFileName(path);
        }

        /// 12 fps 640x360 frames of the local camera for `seconds` (label "name:seconds") -> remote/film_<peer>_<name>/.
        public static string Film()
        {
            var parts = Label().Split(':');
            string name = parts[0];
            float seconds = parts.Length > 1 ? float.Parse(parts[1], Inv) : 8f;
            string dir = Path.Combine(Remote, $"film_{Peer}_{name}");
            Directory.CreateDirectory(dir);
            double t0 = EditorApplication.timeSinceStartup, next = t0;
            int n = 0;
            var rt = new RenderTexture(640, 360, 24) { hideFlags = HideFlags.DontSave };
            var img = new Texture2D(640, 360, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };
            EditorApplication.update += Frame;
            return $"filming {name} {seconds}s";

            void Frame()
            {
                double now = EditorApplication.timeSinceStartup;
                var cam = Camera.main;
                if (!EditorApplication.isPlaying || !cam || now - t0 > seconds)
                {
                    EditorApplication.update -= Frame;
                    if (rt) rt.Release();
                    File.WriteAllText(Path.Combine(dir, "done.txt"), n + " frames");
                    return;
                }
                if (now < next) return;
                next += 1.0 / 12;
                var old = cam.targetTexture; var oldActive = RenderTexture.active;
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                img.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); img.Apply();
                cam.targetTexture = old; RenderTexture.active = oldActive;
                File.WriteAllBytes(Path.Combine(dir, $"f{n++:0000}.png"), img.EncodeToPNG());
            }
        }

        /// Filtered log lines of this editor (fixture/network tags only, tokens masked) -> <peer>_log_filtered.txt.
        public static string Log()
        {
            string src = Application.consoleLogPath;
            if (string.IsNullOrEmpty(src) || !File.Exists(src)) return "no log";
            var keep = new System.Text.RegularExpressions.Regex(@"^\[(EchoGrottoMp|GrottoResonance|DevNetwork|LevelSession|LevelDirector|PlayerCharacter|FloorManager)\]");
            var token = new System.Text.RegularExpressions.Regex(@"[A-Za-z0-9._~+/=%-]{24,}");
            var lines = new List<string>();
            using (var fs = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(fs))
            {
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    line = line.TrimStart();
                    if (keep.IsMatch(line)) lines.Add(token.Replace(line, "[redacted]"));
                }
            }
            string path = Path.Combine(Remote, $"{Peer}_log_filtered.txt");
            File.WriteAllLines(path, lines);
            return $"{Path.GetFileName(path)} ({lines.Count} lines)";
        }
    }
}
