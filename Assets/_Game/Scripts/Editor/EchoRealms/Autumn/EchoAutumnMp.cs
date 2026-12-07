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

namespace Shirel.EchoRealms.Autumn
{
    /// B8a two-peer fixture for the Eternal Autumn brazier puzzle (pattern of EchoGrottoMp, trimmed). It is opt-in through
    /// the main project's Library/EchoAutumnMp/enabled file, and the seed comes from Library/EchoAutumnMp/seed.txt.
    /// At Level_Dungeon load (in both editors) LevelDirector's catalog is swapped for an unsaved copy whose Level01 entry is
    /// the B8a test config. The test assets live under StudioDrafts/EternalAutumn/Integration. Nothing live changes.
    /// The host is driven by RunCommand statics and the clone by DevCloneRemote
    /// `call Shirel.EchoRealms.Autumn.EchoAutumnMp.<M>`. The step label is Library/VaultKeyMp/remote/label.txt, and reports
    /// go to <peer>_<label>.txt there.
    [InitializeOnLoad]
    public static class EchoAutumnMp
    {
        const int Level = 0;
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        public const string Folder = "Assets/_Game/Rooms/StudioDrafts/EternalAutumn/Integration";
        public const string TestDef = Folder + "/B8a_Autumn_Def.asset";
        public const string TestConfig = Folder + "/B8a_Level01_Autumn_FloorConfig.asset";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string Project = Path.GetDirectoryName(Application.dataPath);
        static readonly bool Clone = Path.GetFileName(Project).EndsWith("_clone_0", StringComparison.Ordinal);
        static readonly string MainProject = Clone ? Path.GetFullPath(Path.Combine(Project, "../Dungeon-Game")) : Project;
        static string Remote => Path.Combine(MainProject, "Library/VaultKeyMp/remote");
        static string Dir => Path.Combine(MainProject, "Library/EchoAutumnMp");
        static bool Enabled => File.Exists(Path.Combine(Dir, "enabled"));
        static string Peer => Clone ? "clone" : "host";
        static int Seed => int.Parse(File.ReadAllText(Path.Combine(Dir, "seed.txt")).Trim(), Inv);

        static EchoAutumnMp() => SceneManager.sceneLoaded += SetTestCatalog;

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
            Debug.Log("[EchoAutumnMp] " + Peer + " using " + (cfg ? cfg.name : "MISSING test config"));
        }

        // ---------- test assets (Edit Mode, main editor) ----------
        public static string MakeTestAssets(string version, float weight)
        {
            var baseDef = AssetDatabase.LoadAssetAtPath<RoomDefinition>($"Assets/_Game/Rooms/StudioDrafts/EternalAutumn/{version}/Definitions/Studio_Room_Def.asset");
            if (!baseDef || !baseDef.RoomPrefab) return "autumn definition or prefab missing for " + version;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/Rooms/StudioDrafts/EternalAutumn", "Integration");
            var def = EchoGrovePlacement.WeightedCopy(baseDef, weight);
            def.name = "B8a_Autumn_Def";
            AssetDatabase.DeleteAsset(TestDef);
            AssetDatabase.CreateAsset(def, TestDef);
            var cfg = EchoGrovePlacement.MixedConfig(def, "B8a_Level01_Autumn_FloorConfig");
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
            return $"autumn on {placed}/{seeds}; {string.Join(" ", hits)}";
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
        static AutumnBraziers Host()
        {
            var h = Object.FindAnyObjectByType<AutumnBraziers>();
            if (!h) throw new InvalidOperationException("No Autumn on this floor.");
            return h;
        }
        static Transform RoomRoot() { var e = Host().GetComponentInParent<EchoRealmRoom>(); return e ? e.transform : Host().transform.parent; }
        static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);
        static Vector3 Ground(Vector3 p)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 6f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !h.collider.GetComponentInParent<PlayerController>() && !h.collider.GetComponentInParent<AutumnBrazierControl>())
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
        static string NearBrazier(int i, Vector2 approach)
        {
            var c = Host().Brazier(i);
            var at = c.InteractPoint;
            var a = RoomRoot().TransformPoint(new Vector3(approach.x, 0, approach.y));
            var dir = Flat(a - at).normalized;
            return Place(Ground(at + dir * 1.8f), at + Vector3.up * 1.2f);
        }
        public static string GoBrazierA() => NearBrazier(0, EternalAutumnBuilder.SpurA[^1]);
        public static string GoBrazierB() => NearBrazier(1, EternalAutumnBuilder.SpurB[^1]);
        public static string GoBrazierC() => NearBrazier(2, EternalAutumnBuilder.SpurC[^1]);
        /// Reveal-spur end, looking at the temple niche.
        public static string GoRuin()
        {
            var root = RoomRoot();
            var e = EternalAutumnBuilder.Reveal[^1];
            return Place(Ground(root.TransformPoint(new Vector3(e.x, 0, e.y))), root.TransformPoint(new Vector3(EternalAutumnBuilder.NicheX, 1f, EternalAutumnBuilder.RuinZ)));
        }

        /// Press whatever the interactor targets now (the same Interact() that E calls).
        public static string Press()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Me();
            var t = Object.FindAnyObjectByType<DoorInteractor>()?.Current;
            if (t == null) throw new InvalidOperationException("No current prompt.");
            string s = $"{Peer} pressed {(t is Component c ? c.name : t.GetType().Name)} ({t.Prompt}) at t={Time.time:0.00} frame={Time.frameCount}";
            t.Interact();
            Debug.Log("[EchoAutumnMp] " + s);
            return s;
        }

        public static string ServerCounters() => $"rewardHookCount={AutumnBraziers.RewardHookCount} lastServerEvent={AutumnBraziers.LastServerEvent}";
        public static string ResetCounters() { AutumnBraziers.RewardHookCount = 0; AutumnBraziers.LastServerEvent = ""; return "counters reset"; }

        static string Label()
        {
            string s = File.Exists(Path.Combine(Remote, "label.txt")) ? File.ReadAllText(Path.Combine(Remote, "label.txt")).Trim() : "x";
            return string.IsNullOrEmpty(s) ? "x" : s;
        }
        static string V(Vector3 v) => $"({v.x.ToString("0.##", Inv)},{v.y.ToString("0.##", Inv)},{v.z.ToString("0.##", Inv)})";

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
            AutumnBraziers host = null;
            try { host = Host(); } catch (InvalidOperationException) { }
            var me = EditorApplication.isPlaying ? LevelSession.LocalPlayer() : null;
            if (me) s.AppendLine($"localPlayer owner={me.owner} pos={V(me.transform.position)}");
            foreach (var p in Object.FindObjectsByType<PlayerController>()) s.AppendLine($"player owner={p.owner} pos={V(p.transform.position)} isOwner={p.isOwner}");
            if (host)
            {
                var root = RoomRoot();
                s.AppendLine($"autumn {root.name} pos={V(root.position)} yaw={root.eulerAngles.y:0} roomIndex={host.RoomIndex}");
                var g = new StringBuilder();
                for (int i = 0; i < AutumnBraziers.Count; i++)
                {
                    var b = host.Brazier(i);
                    g.Append($" {"ABC"[i]}:synced={host.Glyph(i)}({AutumnBraziers.GlyphNames[host.Glyph(i)]}) shown={(b ? b.ShownGlyph : -1)} target={host.Target(i)}");
                }
                s.AppendLine($"braziers solved={host.IsSolved} reveal={host.RevealProgress:0.00}" + g);
                s.AppendLine($"server rewardHookCount={AutumnBraziers.RewardHookCount} lastServerEvent={AutumnBraziers.LastServerEvent}");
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

        /// 12 fps 640x360 frames of the local camera for `seconds` (label "name:seconds") -> remote/film_<peer>_<name>/ (old frames deleted first).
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
