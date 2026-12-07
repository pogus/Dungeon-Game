using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Shirel.EchoRealms.Integration
{
    /// B6b evidence fixture (editor only, nothing saved). Plain-floor same-pose captures for the "no-op outside Echo
    /// rooms" proof, per-peer effective look reports and doorway-crossing recordings. Host: call through RunCommand
    /// reflection; clone: DevCloneRemote `call Shirel.EchoRealms.Integration.EchoB6bProbe.<Method>` (parameterless).
    /// Outputs go to Library/VaultKeyMp/remote (label from label.txt), copied to evidence/B6b by the coordinator.
    public static class EchoB6bProbe
    {
        public const int PlainSeed = 105729;
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string Project = Path.GetDirectoryName(Application.dataPath);
        static readonly bool Clone = Path.GetFileName(Project).EndsWith("_clone_0", StringComparison.Ordinal);
        static readonly string MainProject = Clone ? Path.GetFullPath(Path.Combine(Project, "../Dungeon-Game")) : Project;
        static string Remote => Path.Combine(MainProject, "Library/VaultKeyMp/remote");
        static string Peer => Clone ? "clone" : "host";

        static string Label()
        {
            string p = Path.Combine(Remote, "label.txt");
            string s = File.Exists(p) ? File.ReadAllText(p).Trim() : "x";
            return string.IsNullOrEmpty(s) ? "x" : s;
        }

        static string V(Vector3 v) => $"({v.x.ToString("0.###", Inv)},{v.y.ToString("0.###", Inv)},{v.z.ToString("0.###", Inv)})";
        static string C(Color c) => $"({c.r.ToString("0.####", Inv)},{c.g.ToString("0.####", Inv)},{c.b.ToString("0.####", Inv)})";

        /// Host: travel to the live Level 1 config with a fixed seed (the Grove is in no live pool, so the floor is plain).
        /// Refuses while the B6 Grove catalog swap is enabled.
        public static string StartPlainFloor()
        {
            if (File.Exists(Path.Combine(MainProject, "Library/EchoGroveMp/enabled")))
                throw new InvalidOperationException("Disable Library/EchoGroveMp/enabled for a plain floor.");
            var session = LevelSession.Instance;
            if (Clone || !EditorApplication.isPlaying || !session || !session.isServer || !LevelSession.LocalPlayer())
                throw new InvalidOperationException("Host only, after the host's own player spawned.");
            var rpc = typeof(LevelSession).GetMethod("BeginTravelObserversRpc", Members);
            var load = typeof(LevelSession).GetMethod("ServerSceneWork", Members);
            const LevelFlow.TravelKind kind = LevelFlow.TravelKind.EnterFromHub;
            rpc.Invoke(session, new object[] { LevelFlow.Current.serial + 1, (int)kind, 0, PlainSeed, 0 });
            session.StartCoroutine((IEnumerator)load.Invoke(session, new object[] { kind }));
            return "plain travel sent, seed " + PlainSeed;
        }

        static Transform[] Rooms()
        {
            var director = LevelDirector.Instance;
            var root = director && director.Floor ? director.Floor.transform.Find("_GeneratedRooms") : null;
            if (!root) throw new InvalidOperationException("No generated floor.");
            return root.Cast<Transform>().Where(t => t.name.StartsWith("Room_", StringComparison.Ordinal))
                .OrderBy(t => t.name, StringComparer.Ordinal).ToArray();
        }

        /// Fixed camera pose inside the first generated room, the local player parked in the last room (out of view).
        public static string PlainPose(out Vector3 eye, out Quaternion rot)
        {
            var rooms = Rooms();
            var r = rooms[0];
            eye = r.TransformPoint(new Vector3(0, 2.6f, 0));
            rot = Quaternion.LookRotation(r.TransformPoint(new Vector3(0, 1.2f, 7)) - eye);
            return $"{r.name} eye={V(eye)}";
        }

        public static string ParkPlayer()
        {
            var me = LevelSession.LocalPlayer();
            var rooms = Rooms();
            var r = rooms[rooms.Length - 1];
            me.TestTeleport(r.position + Vector3.up * .3f, r.eulerAngles.y);
            Physics.SyncTransforms();
            return "parked in " + r.name;
        }

        static byte[] Render(Camera cam, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var old = cam.targetTexture; var oldActive = RenderTexture.active;
            var img = new Texture2D(w, h, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                img.ReadPixels(new Rect(0, 0, w, h), 0, 0); img.Apply();
                return img.GetRawTextureData();
            }
            finally
            {
                cam.targetTexture = old; RenderTexture.active = oldActive;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(img);
            }
        }

        static void SavePng(byte[] rgb, int w, int h, string path)
        {
            var img = new Texture2D(w, h, TextureFormat.RGB24, false);
            img.LoadRawTextureData(rgb); img.Apply();
            File.WriteAllBytes(path, img.EncodeToPNG());
            Object.DestroyImmediate(img);
        }

        static string Sha(byte[] b) { using var s = SHA256.Create(); return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }

        static double MeanLuma(byte[] rgb)
        {
            double sum = 0; int n = rgb.Length / 3;
            for (int i = 0; i < n; i++) sum += .2126 * rgb[3 * i] + .7152 * rgb[3 * i + 1] + .0722 * rgb[3 * i + 2];
            return sum / n;
        }

        static (double mean, int max, int differing) Diff(byte[] a, byte[] b)
        {
            long sum = 0; int max = 0, diff = 0;
            for (int i = 0; i < a.Length; i++) { int d = Math.Abs(a[i] - b[i]); sum += d; if (d > max) max = d; if (d > 0) diff++; }
            return (sum / (double)a.Length, max, diff);
        }

        public static string RenderSettingsDump()
        {
            var s = new StringBuilder();
            s.AppendLine($"skybox={(RenderSettings.skybox ? RenderSettings.skybox.name : "none")} ambientMode={RenderSettings.ambientMode} ambientSky={C(RenderSettings.ambientSkyColor)} ambientEquator={C(RenderSettings.ambientEquatorColor)} ambientGround={C(RenderSettings.ambientGroundColor)} ambientLight={C(RenderSettings.ambientLight)} ambientIntensity={RenderSettings.ambientIntensity.ToString("0.####", Inv)}");
            var sh = RenderSettings.ambientProbe;
            var shs = new StringBuilder();
            for (int c = 0; c < 3; c++) for (int k = 0; k < 9; k++) shs.Append(sh[c, k].ToString("0.#####", Inv)).Append(k == 8 && c == 2 ? "" : ",");
            s.AppendLine("ambientProbe=" + shs);
            s.AppendLine($"fog={RenderSettings.fog} fogMode={RenderSettings.fogMode} fogColor={C(RenderSettings.fogColor)} fogDensity={RenderSettings.fogDensity.ToString("0.#####", Inv)} fogStart={RenderSettings.fogStartDistance.ToString("0.##", Inv)} fogEnd={RenderSettings.fogEndDistance.ToString("0.##", Inv)}");
            s.AppendLine($"reflectionIntensity={RenderSettings.reflectionIntensity.ToString("0.###", Inv)} defaultReflectionMode={RenderSettings.defaultReflectionMode} sun={(RenderSettings.sun ? RenderSettings.sun.name : "none")} subtractiveShadow={C(RenderSettings.subtractiveShadowColor)}");
            return s.ToString();
        }

        static string CameraDump(Camera cam)
        {
            var comps = cam.GetComponents<Component>().Select(c => c.GetType().Name + (c is Behaviour b ? (b.enabled ? "" : "(off)") : ""));
            var sky = cam.GetComponent<Skybox>();
            return $"camera {cam.name} clear={cam.clearFlags} components=[{string.Join(",", comps)}] skyComponent={(sky ? (sky.enabled ? "on:" : "off:") + (sky.material ? sky.material.name : "null") : "none")}";
        }

        static string LookState(Camera cam)
        {
            var look = cam.GetComponent<EchoCameraLook>();
            if (!look) return "echoLook=absent";
            var t = look.GetType();
            object Get(string n) => t.GetProperty(n)?.GetValue(look);
            var room = Get("CurrentRoom") as Object;
            var w = Get("Weight");
            var last = Get("LastLook");
            return $"echoLook=present enabled={look.enabled} currentRoom={(room ? room.name : "none")} weight={(w is float f ? f.ToString("0.###", Inv) : "n/a")} lastLook={last ?? "n/a"}";
        }

        /// Same-pose capture of the plain floor. Shot A = the camera as shipped now. Shot B (same frame) = the camera with
        /// EchoCameraLook removed if it carries one, else with one added. Writes PNG, raw-pixel SHA-256, dumps, diff.
        public static string CaptureAB(string name)
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = Inv;
            var cam = Camera.main;
            if (!cam) throw new InvalidOperationException("No main camera.");
            Directory.CreateDirectory(Remote);
            string where = PlainPose(out var eye, out var rot);
            var oldPos = cam.transform.position; var oldRot = cam.transform.rotation;
            const int w = 1280, h = 720;
            var s = new StringBuilder();
            try
            {
                cam.transform.SetPositionAndRotation(eye, rot);
                string before = RenderSettingsDump();
                s.AppendLine($"name={name} frame={Time.frameCount} time={Time.time.ToString("0.000", Inv)} pose {where} rot={V(rot.eulerAngles)}");
                s.AppendLine("A " + CameraDump(cam));
                s.AppendLine("A " + LookState(cam));
                var a = Render(cam, w, h);
                string afterA = RenderSettingsDump();
                var look = cam.GetComponent<EchoCameraLook>();
                bool had = look;
                if (had) Object.DestroyImmediate(look); else cam.gameObject.AddComponent<EchoCameraLook>();
                s.AppendLine("B " + CameraDump(cam));
                var b = Render(cam, w, h);
                string afterB = RenderSettingsDump();
                // Put the camera back as it was.
                var extra = cam.GetComponent<EchoCameraLook>();
                if (had && !extra) cam.gameObject.AddComponent<EchoCameraLook>();
                if (!had && extra) Object.DestroyImmediate(extra);
                SavePng(a, w, h, Path.Combine(Remote, $"{Peer}_{name}_A.png"));
                var d = Diff(a, b);
                s.AppendLine($"shaA={Sha(a)}");
                s.AppendLine($"shaB={Sha(b)}");
                s.AppendLine($"AvsB identical={a.SequenceEqual(b)} meanAbs={d.mean.ToString("0.####", Inv)} max={d.max} differingBytes={d.differing} lumaA={MeanLuma(a).ToString("0.###", Inv)}");
                s.AppendLine("renderSettings before:\n" + before);
                s.AppendLine("renderSettings afterA identical=" + (before == afterA) + " afterB identical=" + (before == afterB));
                File.WriteAllBytes(Path.Combine(Remote, $"{Peer}_{name}_A.rgb"), a);
            }
            finally { cam.transform.SetPositionAndRotation(oldPos, oldRot); }
            File.WriteAllText(Path.Combine(Remote, $"{Peer}_{name}.txt"), s.ToString());
            return s.ToString();
        }

        /// Compares two saved raw captures (RGB24 1280x720) -> summary line.
        public static string CompareRaw(string a, string b)
        {
            var x = File.ReadAllBytes(Path.Combine(Remote, a));
            var y = File.ReadAllBytes(Path.Combine(Remote, b));
            if (x.Length != y.Length) return "size differs";
            var d = Diff(x, y);
            return $"{a} vs {b}: identical={x.SequenceEqual(y)} shaA={Sha(x)} shaB={Sha(y)} meanAbs={d.mean.ToString("0.####", Inv)} max={d.max} differingBytes={d.differing}";
        }

        // ---------------------------------------------------------------- two-peer look evidence
        static EchoRealmRoom Grove()
        {
            var shrine = Object.FindAnyObjectByType<Shirel.EchoRealms.Grove.GroveShrine>();
            var room = shrine ? shrine.GetComponentInParent<EchoRealmRoom>() : null;
            if (!room) throw new InvalidOperationException("No Grove on this floor.");
            return room;
        }

        /// Renders the local camera once (so the look resolves), then reports what that render used versus the global
        /// RenderSettings afterwards, the Grove binding and the lights near it. -> <peer>_look_<label>.txt
        public static string LookReport()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = Inv;
            var cam = Camera.main;
            if (!cam) throw new InvalidOperationException("No main camera.");
            string label = Label();
            Render(cam, 320, 180);
            var s = new StringBuilder();
            s.AppendLine($"peer={Peer} label={label} frame={Time.frameCount} time={Time.time.ToString("0.00", Inv)}");
            var me = LevelSession.LocalPlayer();
            EchoRealmRoom grove = null;
            try { grove = Grove(); } catch (InvalidOperationException) { }
            if (me) s.AppendLine($"localPlayer pos={V(me.transform.position)} grovelocal={(grove ? V(grove.transform.InverseTransformPoint(me.transform.position)) : "-")}");
            s.AppendLine($"camera pos={V(cam.transform.position)} grovelocal={(grove ? V(grove.transform.InverseTransformPoint(cam.transform.position)) : "-")}");
            s.AppendLine(CameraDump(cam));
            s.AppendLine(LookState(cam));
            s.AppendLine("global after render:\n" + RenderSettingsDump());
            if (grove)
            {
                var so = new SerializedObject(grove);
                var vol = so.FindProperty("cameraVolume").boundsValue;
                s.AppendLine($"grove {grove.name} ownsRoomLights={grove.OwnsRoomLights} cameraVolume center={V(vol.center)} size={V(vol.size)} profile={(grove.Profile ? grove.Profile.name : "none")}");
                var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.isActiveAndEnabled).ToArray();
                s.AppendLine($"lights active={lights.Length} underGrove={lights.Count(l => l.transform.IsChildOf(grove.transform))}");
                foreach (var l in lights.Where(l => l.type != LightType.Directional))
                {
                    var p = grove.transform.InverseTransformPoint(l.transform.position);
                    bool inside = Mathf.Abs(p.x) <= 40 && Mathf.Abs(p.z) <= 40;
                    // Distance from the light to the Grove footprint (0 when inside), to see if any range sphere reaches in or out.
                    float dx = Mathf.Max(0, Mathf.Abs(p.x) - 40), dz = Mathf.Max(0, Mathf.Abs(p.z) - 40);
                    s.AppendLine($"light {l.name} type={l.type} range={l.range.ToString("0.#", Inv)} grovelocal={V(p)} insideFootprint={inside} distToFootprint={Mathf.Sqrt(dx * dx + dz * dz).ToString("0.##", Inv)} parent={(l.transform.parent ? l.transform.parent.name : "-")}");
                }
            }
            Directory.CreateDirectory(Remote);
            File.WriteAllText(Path.Combine(Remote, $"{Peer}_look_{label}.txt"), s.ToString());
            return s.ToString();
        }

        /// Same-pose 1280x720 shot at a Grove-relative pose read from label "name|x,y,z|tx,ty,tz" (Grove local) ->
        /// <peer>_<name>.png + .rgb. The local player is not moved; the camera returns to its pose after the render.
        public static string PoseShot()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = Inv;
            var parts = Label().Split('|');
            Vector3 P(string t) { var f = t.Split(',').Select(x => float.Parse(x, Inv)).ToArray(); return new Vector3(f[0], f[1], f[2]); }
            var g = Grove().transform;
            var eye = g.TransformPoint(P(parts[1]));
            var rot = Quaternion.LookRotation(g.TransformPoint(P(parts[2])) - eye);
            var cam = Camera.main;
            var oldPos = cam.transform.position; var oldRot = cam.transform.rotation;
            try
            {
                cam.transform.SetPositionAndRotation(eye, rot);
                var a = Render(cam, 1280, 720);
                SavePng(a, 1280, 720, Path.Combine(Remote, $"{Peer}_{parts[0]}.png"));
                File.WriteAllBytes(Path.Combine(Remote, $"{Peer}_{parts[0]}.rgb"), a);
                var line = $"{Peer} {parts[0]} eye={V(eye)} {LookState(cam)} luma={MeanLuma(a).ToString("0.###", Inv)} sha={Sha(a)}";
                File.WriteAllText(Path.Combine(Remote, $"{Peer}_{parts[0]}.txt"), line + "\n" + RenderSettingsDump());
                return line;
            }
            finally { cam.transform.SetPositionAndRotation(oldPos, oldRot); }
        }

        /// The live camera as it is now (no move), 1280x720 -> <peer>_live_<label>.png/.rgb/.txt.
        public static string LiveShot()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = Inv;
            string name = "live_" + Label();
            var cam = Camera.main;
            var a = Render(cam, 1280, 720);
            SavePng(a, 1280, 720, Path.Combine(Remote, $"{Peer}_{name}.png"));
            File.WriteAllBytes(Path.Combine(Remote, $"{Peer}_{name}.rgb"), a);
            EchoRealmRoom grove = null;
            try { grove = Grove(); } catch (InvalidOperationException) { }
            var line = $"{Peer} {name} cam={V(cam.transform.position)} grovelocal={(grove ? V(grove.transform.InverseTransformPoint(cam.transform.position)) : "-")} {LookState(cam)} luma={MeanLuma(a).ToString("0.###", Inv)} sha={Sha(a)}";
            File.WriteAllText(Path.Combine(Remote, $"{Peer}_{name}.txt"), line + "\n" + RenderSettingsDump());
            return line;
        }

        /// Walks the local player through a Grove door while recording every frame: label "name:door:dir:seconds",
        /// dir "in" (start 7 m outside, walk in) or "out" (start 12 m inside, walk out). Per-frame CSV (time, camera
        /// grove-local z, currentRoom, weight, mean luma at 320x180) + every 2nd frame a PNG. -> remote/cross_<peer>_<name>/
        public static string Cross()
        {
            var parts = Label().Split(':');
            string name = parts[0];
            int doorIndex = int.Parse(parts[1], Inv);
            bool inward = parts[2] == "in";
            float seconds = float.Parse(parts[3], Inv);
            var grove = Grove();
            var door = DoorsOf(grove)[doorIndex];
            var toCentre = Vector3.ProjectOnPlane(grove.transform.position - door.transform.position, Vector3.up).normalized;
            var start = Ground(door.transform.position + toCentre * (inward ? -7f : 12f));
            var dir = inward ? toCentre : -toCentre;
            var me = LevelSession.LocalPlayer();
            float yaw = Quaternion.LookRotation(dir).eulerAngles.y;
            me.TestTeleport(start, yaw);
            LevelSession.SnapCamera(yaw);
            Physics.SyncTransforms();
            double lastAsk = -10;
            string folder = Path.Combine(Remote, $"cross_{Peer}_{name}");
            Directory.CreateDirectory(folder);
            var csv = new StringBuilder("frame,t,cam_local_z,player_local_z,current_room,weight,luma\n");
            double t0 = EditorApplication.timeSinceStartup;
            int frame = 0;
            const int w = 320, h = 180;
            EditorApplication.update += Step;
            return $"{Peer} cross {name} door {doorIndex} {(inward ? "in" : "out")} from {V(start)}";

            void Step()
            {
                double t = EditorApplication.timeSinceStartup - t0;
                var cam = Camera.main;
                if (!EditorApplication.isPlaying || !cam || t > seconds + 1.6)
                {
                    EditorApplication.update -= Step;
                    PlayerController.TestMoveOverride = null;
                    File.WriteAllText(Path.Combine(folder, "frames.csv"), csv.ToString());
                    File.WriteAllText(Path.Combine(folder, "done.txt"), frame + " frames");
                    return;
                }
                // Settle 1.6 s after the teleport (a client's server needs the new position), then walk. A closed door is
                // only reachable within 2.5 m: stop in front of it and ask to open it until it is open.
                var me2 = LevelSession.LocalPlayer();
                bool atDoor = me2 && !door.IsOpen && Vector3.Distance(Flat(me2.transform.position), Flat(door.transform.position)) < 2.2f;
                if (atDoor && t - lastAsk > .7) { door.Interact(); lastAsk = t; }
                PlayerController.TestMoveOverride = t < 1.6 ? (Vector2?)null : atDoor ? Vector2.zero : Vector2.up;
                var rgb = Render(cam, w, h);
                var look = cam.GetComponent<EchoCameraLook>();
                var room = look ? look.CurrentRoom : null;
                var wgt = look ? look.GetType().GetProperty("Weight")?.GetValue(look) : null;
                var lp = LevelSession.LocalPlayer();
                csv.AppendLine(FormattableString.Invariant(
                    $"{frame},{t:0.0000},{grove.transform.InverseTransformPoint(cam.transform.position).z:0.###},{(lp ? grove.transform.InverseTransformPoint(lp.transform.position).z : 0):0.###},{(room ? room.name : "none")},{(wgt is float f ? f : -1):0.####},{MeanLuma(rgb):0.###}"));
                if (frame % 2 == 0) SavePng(rgb, w, h, Path.Combine(folder, $"f{frame:00000}.png"));
                frame++;
            }
        }

        static GeneratedRoomDoor[] DoorsOf(EchoRealmRoom grove) =>
            new[] { 40f, -40f }.Select(z => grove.transform.TransformPoint(new Vector3(0, 0, z)))
                .Select(p => Object.FindObjectsByType<GeneratedRoomDoor>(FindObjectsSortMode.None)
                    .Where(x => Vector3.Distance(Flat(x.transform.position), Flat(p)) < 3f)
                    .OrderBy(x => Vector3.Distance(x.transform.position, p)).FirstOrDefault())
                .Where(d => d).ToArray();

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        static Vector3 Ground(Vector3 p)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 6f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore)
                .Where(x => !x.collider.GetComponentInParent<PlayerController>()).OrderBy(x => x.distance).ToArray();
            return hits.Length > 0 ? hits[0].point + Vector3.up * .05f : p;
        }
    }
}
