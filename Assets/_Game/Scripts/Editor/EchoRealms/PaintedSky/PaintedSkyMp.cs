using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Shirel.EchoRealms.Integration;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Shirel.EchoRealms.PaintedSky
{
    /// B8d two-peer fixture for the Painted Sky aperture puzzle + fall catch (copy of PaintedSkyMp).
    /// Opt-in through the main project's Library/PaintedSkyMp/enabled file; seed in Library/PaintedSkyMp/seed.txt.
    /// At Level_Dungeon load (both editors) LevelDirector's catalog is swapped for an unsaved copy whose Level01 entry
    /// is the B8d test config (assets under StudioDrafts/PaintedSky/Integration). Nothing live changes.
    /// Host: RunCommand statics. Clone: DevCloneRemote `call Shirel.EchoRealms.PaintedSky.PaintedSkyMp.<M>`.
    /// Step label = Library/VaultKeyMp/remote/label.txt; reports go to <peer>_<label>.txt there.
    [InitializeOnLoad]
    public static class PaintedSkyMp
    {
        const int Level = 0;
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        public const string Folder = PaintedSkyBuilder.Drafts + "/Integration";
        public const string TestDef = Folder + "/B8d_PaintedSky_Def.asset";
        public const string TestConfig = Folder + "/B8d_Level01_PaintedSky_FloorConfig.asset";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string Project = Path.GetDirectoryName(Application.dataPath);
        static readonly bool Clone = Path.GetFileName(Project).EndsWith("_clone_0", StringComparison.Ordinal);
        static readonly string MainProject = Clone ? Path.GetFullPath(Path.Combine(Project, "../Dungeon-Game")) : Project;
        static string Remote => Path.Combine(MainProject, "Library/VaultKeyMp/remote");
        static string Dir => Path.Combine(MainProject, "Library/PaintedSkyMp");
        static bool Enabled => File.Exists(Path.Combine(Dir, "enabled"));
        static string Peer => Clone ? "clone" : "host";
        static int Seed => int.Parse(File.ReadAllText(Path.Combine(Dir, "seed.txt")).Trim(), Inv);

        static PaintedSkyMp() => SceneManager.sceneLoaded += SetTestCatalog;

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
            Debug.Log("[PaintedSkyMp] " + Peer + " using " + (cfg ? cfg.name : "MISSING test config"));
        }

        // ---------- test assets (Edit Mode, main editor) ----------
        public static string MakeTestAssets(string version, float weight)
        {
            var baseDef = AssetDatabase.LoadAssetAtPath<RoomDefinition>($"{PaintedSkyBuilder.Drafts}/{version}/Definitions/Studio_Room_Def.asset");
            if (!baseDef || !baseDef.RoomPrefab) return "painted sky definition or prefab missing for " + version;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(PaintedSkyBuilder.Drafts, "Integration");
            var def = EchoGrovePlacement.WeightedCopy(baseDef, weight);
            def.name = "B8d_PaintedSky_Def";
            AssetDatabase.DeleteAsset(TestDef);
            AssetDatabase.CreateAsset(def, TestDef);
            var cfg = EchoGrovePlacement.MixedConfig(def, "B8d_Level01_PaintedSky_FloorConfig");
            AssetDatabase.DeleteAsset(TestConfig);
            AssetDatabase.CreateAsset(cfg, TestConfig);
            AssetDatabase.SaveAssets();
            return $"saved {TestDef} (weight {weight}, prefab {AssetDatabase.GetAssetPath(def.RoomPrefab)}) and {TestConfig} ({cfg.RoomPool.Length} rooms)";
        }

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
            return $"painted sky on {placed}/{seeds}; {string.Join(" ", hits)}";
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

        // ---------- lookups / moves ----------
        static PaintedSkyAnchors Host()
        {
            var h = Object.FindAnyObjectByType<PaintedSkyAnchors>();
            if (!h) throw new InvalidOperationException("No Painted Sky on this floor.");
            return h;
        }
        static Transform RoomRoot() { var e = Host().GetComponentInParent<EchoRealmRoom>(); return e ? e.transform : Host().transform.parent; }
        static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);
        static Vector3 Ground(Vector3 p)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 6f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !h.collider.GetComponentInParent<PlayerController>() && !h.collider.GetComponentInParent<PaintedSkyAnchorControl>())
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

        /// Stand 0.6 m beyond anchor i's interact point (path side), facing the anchor.
        static string NearAnchor(int i)
        {
            var c = Host().Anchor(i);
            var at = c.InteractPoint;
            var dir = Flat(at - c.transform.position).normalized;
            return Place(Ground(at + dir * .6f), c.transform.position + Vector3.up * 1.2f);
        }
        public static string GoAnchorA() => NearAnchor(0);
        public static string GoAnchorB() => NearAnchor(1);
        public static string GoAnchorC() => NearAnchor(2);
        static readonly string[] StopNames = { "dia", "tri", "ring" };

        static List<GeneratedRoomDoor> PaintedDoors()
        {
            var root = RoomRoot();
            var list = new List<GeneratedRoomDoor>();
            foreach (var z in new[] { -PaintedSkyBuilder.Half, PaintedSkyBuilder.Half })
            {
                var p = root.TransformPoint(new Vector3(0, 0, z));
                var d = Object.FindObjectsByType<GeneratedRoomDoor>()
                    .Where(x => Vector3.Distance(Flat(x.transform.position), Flat(p)) < 4f)
                    .OrderBy(x => Vector3.Distance(x.transform.position, p)).FirstOrDefault();
                if (d) list.Add(d);
            }
            return list;
        }

        /// Heart dais, looking up at the constellation clue (the three marks over the south horizon).
        public static string GoClue()
        {
            var r = RoomRoot();
            return Place(Ground(r.TransformPoint(new Vector3(0, 0, 4f))), r.TransformPoint(new Vector3(0, 9f, -40f)));
        }

        /// Reveal spur end on the cache island, looking at the temple seal.
        public static string GoSeal()
        {
            var r = RoomRoot();
            var e = PaintedSkyBuilder.Reveal[^1];
            var c = PaintedSkyBuilder.L.cache;
            return Place(Ground(r.TransformPoint(new Vector3(e.x, 0, e.y))), r.TransformPoint(new Vector3(c.x + 2.5f, 1.2f, c.z)));
        }

        /// Fall test: stand on the Heart island's west edge facing west and walk off for 4 s (owner input override).
        /// The local PaintedSkyFallCatch must fade, return the player to a route knot and fade back; walkMinY in Report.
        public static float FallMinY = 99;
        public static string GoFall()
        {
            var r = RoomRoot();
            var me = Me();
            var start = r.TransformPoint(new Vector3(-8.6f, .1f, 6f));
            string s = Place(start, start + r.TransformDirection(Vector3.left) * 5f);
            FallMinY = 99; double t0 = EditorApplication.timeSinceStartup;
            EditorApplication.update += Walk;
            return s + " walking west off the Heart island";

            void Walk()
            {
                if (!EditorApplication.isPlaying || !me) { PlayerController.TestMoveOverride = null; EditorApplication.update -= Walk; return; }
                double t = EditorApplication.timeSinceStartup - t0;
                FallMinY = Mathf.Min(FallMinY, r.InverseTransformPoint(me.transform.position).y);
                bool walk = t < 4 && PaintedSkyFallCatch.CoverAlpha < .01f && FallMinY > -3f;
                PlayerController.TestMoveOverride = walk ? new Vector2(0, 1) : Vector2.zero;
                if (t > 12) { PlayerController.TestMoveOverride = null; EditorApplication.update -= Walk; }
            }
        }

        /// 9 m beyond the first Painted Sky door that has a neighbour, in the neighbouring room, looking away from the room.
        public static string GoOther()
        {
            var root = RoomRoot();
            var doors = PaintedDoors();
            if (doors.Count == 0) throw new InvalidOperationException("No Painted Sky door found.");
            var door = doors[0];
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
            Debug.Log("[PaintedSkyMp] " + s);
            return s;
        }

        /// Two Interact() calls in the same frame (two RPCs in one tick from this peer).
        public static string DoublePress()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            var t = Target();
            int f = Time.frameCount;
            t.Interact(); t.Interact();
            string s = $"{Peer} double-pressed {(t is Component c ? c.name : "?")} in frame {f}=={Time.frameCount}";
            Debug.Log("[PaintedSkyMp] " + s);
            return s;
        }

        /// Arms a press of the current target at the UTC unix-ms time in Library/PaintedSkyMp/press_at.txt, so both peers press
        /// inside the same network tick. Fires twice in that frame when the label contains "twice".
        public static string PressAtArmed()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            long at = long.Parse(File.ReadAllText(Path.Combine(Dir, "press_at.txt")).Trim(), Inv);
            string label = Label();
            bool twice = label.Contains("twice");
            var t = Target();
            EditorApplication.update += Fire;
            return $"{Peer} armed for {at} on {(t is Component c ? c.name : "?")}";

            void Fire()
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Fire; return; }
                if (now < at) return;
                EditorApplication.update -= Fire;
                t.Interact(); if (twice) t.Interact();
                string s = $"{Peer} fired at unixms={now} (late {now - at} ms) frame={Time.frameCount} time={Time.time:0.000} presses={(twice ? 2 : 1)}";
                File.WriteAllText(Path.Combine(Remote, $"{Peer}_{label}_fire.txt"), s + "\n");
                Debug.Log("[PaintedSkyMp] " + s);
            }
        }

        public static string ServerCounters() => $"rewardHookCount={PaintedSkyAnchors.RewardHookCount} lastServerEvent={PaintedSkyAnchors.LastServerEvent}";
        public static string ResetCounters() { PaintedSkyAnchors.RewardHookCount = 0; PaintedSkyAnchors.LastServerEvent = ""; return "counters reset"; }

        public static string LookOn()
        {
            var cam = Camera.main;
            if (!cam) throw new InvalidOperationException("No main camera.");
            if (!cam.TryGetComponent<EchoCameraLook>(out _)) cam.gameObject.AddComponent<EchoCameraLook>();
            return Peer + " EchoCameraLook on " + cam.name;
        }

        // ---------- evidence ----------
        static string Label()
        {
            string s = File.Exists(Path.Combine(Remote, "label.txt")) ? File.ReadAllText(Path.Combine(Remote, "label.txt")).Trim() : "x";
            return string.IsNullOrEmpty(s) ? "x" : s;
        }
        static string V(Vector3 v) => $"({v.x.ToString("0.##", Inv)},{v.y.ToString("0.##", Inv)},{v.z.ToString("0.##", Inv)})";
        static string C(Color c) => $"({c.r.ToString("0.###", Inv)},{c.g.ToString("0.###", Inv)},{c.b.ToString("0.###", Inv)})";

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
            PaintedSkyAnchors host = null;
            try { host = Host(); } catch (InvalidOperationException) { }
            Transform root = host ? RoomRoot() : null;
            var me = EditorApplication.isPlaying ? LevelSession.LocalPlayer() : null;
            if (me)
            {
                var lp = root ? root.InverseTransformPoint(me.transform.position) : Vector3.zero;
                bool inside = root && Mathf.Abs(lp.x) < PaintedSkyBuilder.Half && Mathf.Abs(lp.z) < PaintedSkyBuilder.Half;
                s.AppendLine($"localPlayer owner={me.owner} pos={V(me.transform.position)} inPaintedSkyFootprint={inside}");
            }
            foreach (var p in Object.FindObjectsByType<PlayerController>()) s.AppendLine($"player owner={p.owner} pos={V(p.transform.position)} isOwner={p.isOwner}");
            var cam = Camera.main;
            if (cam)
            {
                var look = cam.GetComponent<EchoCameraLook>();
                var sky = cam.GetComponent<Skybox>();
                s.AppendLine($"camera pos={V(cam.transform.position)} echoLook={(look ? "on" : "off")} currentRoom={(look && look.CurrentRoom ? look.CurrentRoom.name : "none")} " +
                             $"cameraSky={(sky && sky.enabled && sky.material ? sky.material.name : "none")} clear={cam.clearFlags}");
            }
            s.AppendLine($"global skybox={(RenderSettings.skybox ? RenderSettings.skybox.name : "none")} ambientMode={RenderSettings.ambientMode} ambientSky={C(RenderSettings.ambientSkyColor)} " +
                         $"ambientIntensity={RenderSettings.ambientIntensity.ToString("0.###", Inv)} fog={RenderSettings.fog} fogColor={C(RenderSettings.fogColor)} sun={(RenderSettings.sun ? RenderSettings.sun.name : "none")}");
            var lights = Object.FindObjectsByType<Light>().Where(l => l.isActiveAndEnabled).ToArray();
            s.AppendLine($"lights active={lights.Length} directional={string.Join(";", lights.Where(l => l.type == LightType.Directional).Select(l => $"{l.name}:{l.intensity.ToString("0.##", Inv)}:mask{l.renderingLayerMask}:inRoom={(root && l.transform.IsChildOf(root))}"))} " +
                         $"inRoom={(root ? lights.Count(l => l.transform.IsChildOf(root)) : 0)}");
            if (host)
            {
                var rs = root.GetComponentsInChildren<Renderer>(true);
                s.AppendLine($"paintedSky {root.name} pos={V(root.position)} yaw={root.eulerAngles.y:0} roomIndex={host.RoomIndex} renderers={rs.Length} onLayer4Only={rs.Count(x => x.renderingLayerMask == PaintedSkyBuilder.RoomLayer)}");
                foreach (var d in PaintedDoors()) s.AppendLine($"paintedDoor {d.name} pos={V(d.transform.position)} open={d.IsOpen} locked={d.IsLocked}");
                var g = new StringBuilder();
                for (int i = 0; i < PaintedSkyAnchors.Count; i++)
                {
                    var b = host.Anchor(i);
                    g.Append($" {"ABC"[i]}:synced={host.Position(i)}({StopNames[host.Position(i)]}) shown={(b ? b.ShownPosition : -1)} arm={(b ? b.Yaw : 0).ToString("0", Inv)} target={host.Target(i)}");
                }
                s.AppendLine($"anchors solved={host.IsSolved} outline={host.OutlineProgress.ToString("0.00", Inv)} bridge={host.BridgeProgress.ToString("0.00", Inv)} reveal={host.RevealProgress.ToString("0.00", Inv)}" + g);
                s.AppendLine($"server rewardHookCount={PaintedSkyAnchors.RewardHookCount} lastServerEvent={PaintedSkyAnchors.LastServerEvent}");
                s.AppendLine($"fallCatch catches={PaintedSkyFallCatch.Catches} cover={PaintedSkyFallCatch.CoverAlpha.ToString("0.00", Inv)} last=\"{PaintedSkyFallCatch.LastCatch}\" walkMinY={FallMinY.ToString("0.00", Inv)}");
                var rig = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Hidden bridge rig");
                if (rig) s.AppendLine($"hiddenBridge active={rig.gameObject.activeInHierarchy} localY={rig.localPosition.y.ToString("0.00", Inv)}");
                foreach (var a in root.GetComponentsInChildren<TempleRoomAction>(true)) s.AppendLine($"action {a.name} resolved={a.Resolved}");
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
            Directory.CreateDirectory(Remote);
            string path = Path.Combine(Remote, $"{Peer}_{Label()}.png");
            var rt = RenderTexture.GetTemporary(960, 540, 24);
            var old = cam.targetTexture; var oldActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var img = new Texture2D(960, 540, TextureFormat.RGB24, false);
                img.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); img.Apply();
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
            if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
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
    }
}
