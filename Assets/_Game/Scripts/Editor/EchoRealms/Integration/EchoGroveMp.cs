using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Shirel.EchoRealms.Grove;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Shirel.EchoRealms.Integration
{
    /// B6 two-peer fixture for the Forgotten Grove on an isolated test floor. Opt-in through the main project's
    /// Library/EchoGroveMp/enabled file. At Level_Dungeon load (both editors) LevelDirector's catalog is swapped for an
    /// unsaved copy whose Level01 entry is the B6 test config (StudioDrafts/EchoIntegration); nothing saved changes.
    /// Host: StartFloor() sends the normal travel RPC (bufferLast, so a late joiner gets it). Both peers: the public
    /// static parameterless methods below are callable through DevCloneRemote "call" on the clone and RunCommand on the
    /// host. Each step's label is read from Library/VaultKeyMp/remote/label.txt; reports go to <peer>_<label>.txt there.
    [InitializeOnLoad]
    public static class EchoGroveMp
    {
        const int Level = 0;
        public const int Seed = 105729;
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string Project = Path.GetDirectoryName(Application.dataPath);
        static readonly bool Clone = Path.GetFileName(Project).EndsWith("_clone_0", StringComparison.Ordinal);
        static readonly string MainProject = Clone ? Path.GetFullPath(Path.Combine(Project, "../Dungeon-Game")) : Project;
        static string Remote => Path.Combine(MainProject, "Library/VaultKeyMp/remote");
        static bool Enabled => File.Exists(Path.Combine(MainProject, "Library/EchoGroveMp/enabled"));
        static string Peer => Clone ? "clone" : "host";

        static EchoGroveMp() => SceneManager.sceneLoaded += SetTestCatalog;

        static void SetTestCatalog(Scene scene, LoadSceneMode mode)
        {
            if (!Enabled || scene.name != LevelFlow.LevelSceneName || !LevelDirector.Instance) return;
            var field = typeof(LevelDirector).GetField("catalog", Members);
            var copy = Object.Instantiate((LevelCatalog)field.GetValue(LevelDirector.Instance));
            copy.hideFlags = HideFlags.DontSave;
            var cfg = AssetDatabase.LoadAssetAtPath<FloorConfig>(EchoGrovePlacement.TestConfig);
            using (var so = new SerializedObject(copy))
            {
                so.FindProperty("levels").GetArrayElementAtIndex(Level).objectReferenceValue = cfg;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            field.SetValue(LevelDirector.Instance, copy);
            Debug.Log("[EchoGroveMp] " + Peer + " using " + (cfg ? cfg.name : "MISSING test config"));
        }

        /// Host (Play): publish the UDP port the dev host picked. Clone (Edit Mode): adopt it (an open clone can keep a
        /// stale EditorPrefs copy).
        public static string PublishHostPort()
        {
            int port = EditorPrefs.GetInt("Reliquary.DevHostPort", 7777);
            File.WriteAllText(Path.Combine(MainProject, "Library/EchoGroveMp/host_port.txt"), port.ToString(Inv));
            return "host port " + port;
        }

        public static string AdoptHostPort()
        {
            if (!Clone || EditorApplication.isPlaying) throw new InvalidOperationException("Clone, Edit Mode only.");
            int port = int.Parse(File.ReadAllText(Path.Combine(MainProject, "Library/EchoGroveMp/host_port.txt")).Trim(), Inv);
            EditorPrefs.SetInt("Reliquary.DevHostPort", port);
            return "clone uses port " + port;
        }

        /// Host, fresh Lobby_scene dev host with its own player: travel to the test floor.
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

        // ---------- scene lookups ----------
        static EchoRealmRoom Grove()
        {
            var shrine = Object.FindAnyObjectByType<GroveShrine>();
            var room = shrine ? shrine.GetComponentInParent<EchoRealmRoom>() : null;
            if (!room) throw new InvalidOperationException("No Grove on this floor.");
            return room;
        }

        static List<GeneratedRoomDoor> GroveDoors(EchoRealmRoom grove)
        {
            var list = new List<GeneratedRoomDoor>();
            foreach (var z in new[] { 40f, -40f })
            {
                var p = grove.transform.TransformPoint(new Vector3(0, 0, z));
                var d = Object.FindObjectsByType<GeneratedRoomDoor>(FindObjectsSortMode.None)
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
                .Where(h => !h.collider.GetComponentInParent<PlayerController>()).OrderBy(h => h.distance).ToArray();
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

        // ---------- positioning ----------
        /// Grove centre on the dry track, looking north.
        public static string GoGrove()
        {
            var g = Grove().transform;
            return Place(Ground(g.TransformPoint(new Vector3(0, 0, -6))), g.TransformPoint(new Vector3(0, 2, 10)));
        }

        /// 9 m beyond the first Grove door, in the neighbouring room, looking away from the Grove.
        public static string GoOther()
        {
            var grove = Grove();
            var door = GroveDoors(grove).First();
            var outward = Flat(door.transform.position - grove.transform.position).normalized;
            var feet = Ground(door.transform.position + outward * 9f);
            return Place(feet, feet + outward * 5f + Vector3.up * 1.5f);
        }

        public static string GoStone()
        {
            var stone = Object.FindAnyObjectByType<GroveSurveyStone>();
            var toward = Flat(Grove().transform.position - stone.transform.position).normalized;
            return Place(Ground(stone.transform.position + toward * 1.6f), stone.transform.position + Vector3.up * .5f);
        }

        public static string GoShrine()
        {
            var latch = Grove().GetComponentsInChildren<TempleRoomAction>(true).First();
            var toward = Flat(Grove().transform.position - latch.transform.position).normalized;
            return Place(Ground(latch.InteractPoint + toward * 1.7f), latch.InteractPoint);
        }

        /// Press whatever the interactor targets now (the same Interact() that E calls).
        public static string Press()
        {
            Me();
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            var t = Object.FindAnyObjectByType<DoorInteractor>()?.Current;
            if (t == null) throw new InvalidOperationException("No current prompt.");
            string s = $"{Peer} pressed {(t is Component c ? c.name : t.GetType().Name)} ({t.Prompt}) at t={Time.time:0.00}";
            t.Interact();
            Debug.Log("[EchoGroveMp] " + s);
            return s;
        }

        public static string WalkDoorA() => WalkDoor(0);
        public static string WalkDoorB() => WalkDoor(1);

        /// Stand 2.2 m outside a Grove door, open it if it is shut (networked toggle), then walk forward with the
        /// movement override until 5 m past the door plane (or 9 s). Result -> <peer>_<label>.txt.
        static string WalkDoor(int i)
        {
            var grove = Grove();
            var doors = GroveDoors(grove);
            if (i >= doors.Count) throw new InvalidOperationException($"Grove has {doors.Count} doors.");
            var door = doors[i];
            string label = Label();
            var inward = Flat(grove.transform.position - door.transform.position).normalized;
            var start = Ground(door.transform.position - inward * 2.2f);
            Place(start, door.transform.position + inward * 6f + Vector3.up * 1.5f);
            bool wasOpen = door.IsOpen;
            if (!door.IsOpen) door.Interact();
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            var log = new StringBuilder($"{Peer} walk door {i} {door.name} at {V(door.transform.position)} openBefore={wasOpen}\n");
            double t0 = EditorApplication.timeSinceStartup;
            float minDepth = float.MaxValue;
            EditorApplication.update += Step;
            return $"walk {i} started from {V(start)}";

            void Step()
            {
                double t = EditorApplication.timeSinceStartup - t0;
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Step; PlayerController.TestMoveOverride = null; return; }
                var me = LevelSession.LocalPlayer();
                float depth = Vector3.Dot(Flat(me.transform.position - door.transform.position), inward);
                minDepth = Mathf.Min(minDepth, me.transform.position.y);
                if (t < 1.4) { PlayerController.TestMoveOverride = null; return; } // let the leaves swing open
                if (depth >= 5f || t > 10.4)
                {
                    EditorApplication.update -= Step;
                    PlayerController.TestMoveOverride = null;
                    log.AppendLine($"doorOpen={door.IsOpen} end={V(me.transform.position)} depthPastDoor={depth:0.00} lowestY={minDepth:0.00} seconds={t:0.0}");
                    log.AppendLine(depth >= 5f ? "RESULT crossed" : "RESULT blocked");
                    File.WriteAllText(Path.Combine(Remote, $"{Peer}_{label}.txt"), log.ToString());
                    Debug.Log("[EchoGroveMp] " + Peer + " walk " + i + (depth >= 5f ? " crossed" : " blocked"));
                    return;
                }
                if ((int)(t * 4) != (int)((t - Time.unscaledDeltaTime) * 4))
                    log.AppendLine($"t={t:0.00} pos={V(me.transform.position)} depth={depth:0.00} doorOpen={door.IsOpen}");
                PlayerController.TestMoveOverride = Vector2.up;
            }
        }

        /// Opt the local camera into the per-room sky (the shipped player camera does not carry EchoCameraLook yet).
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
        static string C(Color c) => $"({c.r:0.###},{c.g:0.###},{c.b:0.###})";

        public static string Report()
        {
            // Evidence files use '.' decimals on every peer (the editors run with a comma-decimal culture).
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            string label = Label();
            var s = new StringBuilder();
            var net = PurrNet.NetworkManager.main;
            s.AppendLine($"peer={Peer} label={label} isPlaying={EditorApplication.isPlaying} time={Time.time:0.00} utc={DateTime.UtcNow:HH:mm:ss}");
            if (net) s.AppendLine($"network client={net.clientState} server={net.serverState} players={net.playerCount}");
            var travel = LevelFlow.Current;
            var director = LevelDirector.Instance;
            s.AppendLine($"travelSerial={travel.serial} generatedSerial={(director ? director.GeneratedSerial : -1)} level={travel.levelIndex} seed={travel.seed} travelling={LevelFlow.IsTravelling}");
            var me = EditorApplication.isPlaying ? LevelSession.LocalPlayer() : null;
            EchoRealmRoom grove = null;
            try { grove = Grove(); } catch (InvalidOperationException) { }
            if (me)
            {
                bool inGrove = grove && Mathf.Abs(grove.transform.InverseTransformPoint(me.transform.position).x) < 40 &&
                               Mathf.Abs(grove.transform.InverseTransformPoint(me.transform.position).z) < 40;
                s.AppendLine($"localPlayer owner={me.owner} pos={V(me.transform.position)} inGroveFootprint={inGrove}");
            }
            foreach (var p in Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
                s.AppendLine($"player owner={p.owner} pos={V(p.transform.position)} isOwner={p.isOwner}");
            var cam = Camera.main;
            if (cam)
            {
                var look = cam.GetComponent<EchoCameraLook>();
                var sky = cam.GetComponent<Skybox>();
                s.AppendLine($"camera pos={V(cam.transform.position)} echoLook={(look ? "on" : "off")} currentRoom={(look && look.CurrentRoom ? look.CurrentRoom.name : "none")} " +
                             $"cameraSky={(sky && sky.enabled && sky.material ? sky.material.name : "none")} clear={cam.clearFlags}");
            }
            // Global look state: must be identical on both peers wherever they stand.
            s.AppendLine($"global skybox={(RenderSettings.skybox ? RenderSettings.skybox.name : "none")} ambientMode={RenderSettings.ambientMode} ambientSky={C(RenderSettings.ambientSkyColor)} " +
                         $"ambientEquator={C(RenderSettings.ambientEquatorColor)} ambientGround={C(RenderSettings.ambientGroundColor)} ambientIntensity={RenderSettings.ambientIntensity:0.###} " +
                         $"fog={RenderSettings.fog} fogColor={C(RenderSettings.fogColor)} fogDensity={RenderSettings.fogDensity:0.####} sun={(RenderSettings.sun ? RenderSettings.sun.name : "none")}");
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.isActiveAndEnabled).ToArray();
            s.AppendLine($"lights active={lights.Length} directional={string.Join(";", lights.Where(l => l.type == LightType.Directional).Select(l => $"{l.name}:{l.intensity:0.##}:{C(l.color)}"))} " +
                         $"inGrove={(grove ? lights.Count(l => l.transform.IsChildOf(grove.transform)) : 0)}");
            if (grove)
            {
                s.AppendLine($"grove {grove.name} pos={V(grove.transform.position)} yaw={grove.transform.eulerAngles.y:0} ownsRoomLights={grove.OwnsRoomLights}");
                foreach (var d in GroveDoors(grove)) s.AppendLine($"groveDoor {d.name} pos={V(d.transform.position)} open={d.IsOpen} locked={d.IsLocked}");
                var stone = grove.GetComponentInChildren<GroveSurveyStone>(true);
                if (stone)
                {
                    var panel = stone.GetType().GetField("revealPanel", Members)?.GetValue(stone) as Renderer;
                    s.AppendLine($"surveyStone pressedAt={(float.IsNegativeInfinity(stone.PressedAt) ? "never" : stone.PressedAt.ToString("0.00", Inv))} busy={stone.Busy} " +
                                 $"plateDisp={stone.PlateDisplacement:0.###} revealPanelEnabled={(panel ? panel.enabled.ToString() : "?")}");
                }
                var shrine = grove.GetComponentInChildren<GroveShrine>(true);
                if (shrine)
                {
                    string started = float.IsNegativeInfinity(shrine.OpenStartedAt) ? "snapped(late-join)" : float.IsPositiveInfinity(shrine.OpenStartedAt) ? "not yet" : shrine.OpenStartedAt.ToString("0.00", Inv);
                    var slab = shrine.GetType().GetField("slab", Members)?.GetValue(shrine) as Transform;
                    s.AppendLine($"shrine resolved={shrine.Resolved} open={shrine.Open:0.###} openStartedAt={started} slabLocalY={(slab ? slab.localPosition.y.ToString("0.###", Inv) : "?")}");
                }
                foreach (var a in grove.GetComponentsInChildren<TempleRoomAction>(true))
                    s.AppendLine($"action {a.name} resolved={a.Resolved}");
            }
            var session = LevelSession.Instance;
            if (session && typeof(LevelSession).GetField("resolvedRoomActions", Members)?.GetValue(session) is IEnumerable list)
                s.AppendLine("resolvedRoomActions=[" + string.Join(",", list.Cast<object>()) + "]");
            var target = Object.FindAnyObjectByType<DoorInteractor>()?.Current;
            s.AppendLine(target == null ? "interactor none" : $"interactor {(target is Component c ? c.name : "?")} prompt=\"{target.Prompt}\"");
            Directory.CreateDirectory(Remote);
            string path = Path.Combine(Remote, $"{Peer}_{label}.txt");
            File.WriteAllText(path, s.ToString());
            return Path.GetFileName(path);
        }

        /// 1280x720 render of the local camera (as the player sees it, minus OnGUI) -> <peer>_<label>.png.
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

        /// Records 12 fps 640x360 frames of the local camera for `seconds` (from label.txt "name:seconds") into
        /// remote/film_<peer>_<name>/ for an mp4.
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
            var keep = new System.Text.RegularExpressions.Regex(@"^\[(EchoGroveMp|DevNetwork|LevelSession|LevelDirector|PlayerCharacter|FloorManager)\]");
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
