using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using PurrLobby;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// B9 two-peer check of a NORMAL run (no test pool, no catalog swap): the run code (Library/EchoRunMp/code.txt,
/// default ECHO000) gives the run seed exactly like a lobby code; the Echo Realm plan comes from the real
/// LevelCatalog + EchoRealmPoolSettings on each peer.
///  Host (RunCommand reflection): HostEnter() = the EnterFromHub travel with GetRunSeed()/FloorSeed (the hub portal readiness
///  gate is the only thing skipped), HostContinue() = LevelSession.RequestContinue() (the normal Continue path).
///  Both peers (clone: DevCloneRemote `call EchoRunMp.<M>`): Report(), GoEchoEntry0/1(), WalkEcho0/1() (door walk + luma).
/// Step label: Library/VaultKeyMp/remote/label.txt; outputs <peer>_<label>.txt there.
/// </summary>
public static class EchoRunMp
{
    const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly string Project = Path.GetDirectoryName(Application.dataPath);
    static readonly bool Clone = Path.GetFileName(Project).EndsWith("_clone_0", StringComparison.Ordinal);
    static readonly string MainProject = Clone ? Path.GetFullPath(Path.Combine(Project, "../Dungeon-Game")) : Project;
    static string Remote => Path.Combine(MainProject, "Library/VaultKeyMp/remote");
    static string Dir => Path.Combine(MainProject, "Library/EchoRunMp");
    static string Peer => Clone ? "clone" : "host";
    static string Code => File.Exists(Path.Combine(Dir, "code.txt")) ? File.ReadAllText(Path.Combine(Dir, "code.txt")).Trim() : "ECHO000";

    static string Label()
    {
        string p = Path.Combine(Remote, "label.txt");
        string s = File.Exists(p) ? File.ReadAllText(p).Trim() : "x";
        return string.IsNullOrEmpty(s) ? "x" : s;
    }
    static string V(Vector3 v) => $"({v.x.ToString("0.##", Inv)},{v.y.ToString("0.##", Inv)},{v.z.ToString("0.##", Inv)})";

    // ---------- host ----------
    public static string HostEnter()
    {
        var session = LevelSession.Instance;
        if (Clone || !EditorApplication.isPlaying || !session || !session.isServer || !LevelSession.LocalPlayer())
            throw new InvalidOperationException("Host only, in Play, after the host's own player exists.");
        LevelSession.EditorRunCode = Code;
        int run = (int)typeof(LevelSession).GetMethod("GetRunSeed", Members).Invoke(session, null);
        int seed = RoomCode.FloorSeed(run, 0);
        var rpc = typeof(LevelSession).GetMethod("BeginTravelObserversRpc", Members);
        var load = typeof(LevelSession).GetMethod("ServerSceneWork", Members);
        const LevelFlow.TravelKind kind = LevelFlow.TravelKind.EnterFromHub;
        rpc.Invoke(session, new object[] { LevelFlow.Current.serial + 1, (int)kind, 0, seed, run });
        session.StartCoroutine((IEnumerator)load.Invoke(session, new object[] { kind }));
        return $"enter sent: code {Code} run {run} level 1 seed {seed}";
    }

    public static string HostContinue()
    {
        if (Clone || !LevelSession.Instance) throw new InvalidOperationException("Host only.");
        LevelSession.Instance.RequestContinue();
        return "continue requested (normal path) from level " + (LevelFlow.ActiveLevel + 1);
    }

    // ---------- both ----------
    static uint Fnv(uint h, string s) { foreach (char c in s) { h ^= c; h *= 16777619u; } return h; }

    public static string Report()
    {
        var d = LevelDirector.Instance;
        var sb = new StringBuilder();
        var t = LevelFlow.Current;
        sb.AppendLine($"peer={Peer} label={Label()} time={Time.time.ToString("0.00", Inv)} travelSerial={t.serial} kind={t.kind} level={t.levelIndex + 1} seed={t.seed} runSeed={t.runSeed} travelling={LevelFlow.IsTravelling} activeLevel={LevelFlow.ActiveLevel + 1}");
        if (!d || d.Floor == null || d.Floor.CurrentGraph == null) { sb.AppendLine("no floor"); return Write(sb); }
        sb.AppendLine($"generatedSerial={d.GeneratedSerial} levelIndex={d.LevelIndex + 1}");
        if (t.runSeed != 0)
        {
            var plan = d.PlanFor(t.runSeed);
            sb.AppendLine("plan " + (plan != null ? plan.Describe() : "none"));
        }
        sb.AppendLine("echoOnThisFloor=" + string.Join("+", d.CurrentEchoRooms.Select(r => r.RoomName)));
        var g = d.Floor.CurrentGraph;
        uint h = 2166136261u;
        foreach (var n in g.Nodes)
        {
            var p = n.WorldPosition;
            string line = $"{n.Id}|{(n.Room ? n.Room.name + "/" + n.Room.RoomName : "null")}|{p.x.ToString("R", Inv)}|{p.y.ToString("R", Inv)}|{p.z.ToString("R", Inv)}|{n.WorldRotation.eulerAngles.y.ToString("0.#", Inv)}";
            h = Fnv(h, line);
            sb.AppendLine("node " + line);
        }
        foreach (var e in g.Edges) h = Fnv(h, $"{e.SourceNodeId}:{e.SourceSocketIndex}>{e.TargetNodeId}:{e.TargetSocketIndex}");
        sb.AppendLine($"floorHash={h:X8} rooms={g.Nodes.Count} edges={g.Edges.Count}");
        var me = LevelSession.LocalPlayer();
        if (me)
        {
            string inside = "none";
            foreach (var room in Object.FindObjectsByType<Shirel.EchoRealms.EchoRealmRoom>(FindObjectsSortMode.None))
            {
                var def = g.Nodes.FirstOrDefault(n => d.Floor.GetGeneratedRoomRoot(n.Id) == room.gameObject)?.Room;
                if (def != null && def.TryGetPlacementFootprint(out var fp))
                {
                    var local = room.transform.InverseTransformPoint(me.transform.position);
                    if (fp.Contains(local)) inside = def.RoomName;
                }
            }
            sb.AppendLine($"localPlayer={V(me.transform.position)} insideEcho={inside}");
        }
        return Write(sb);
    }

    static string Write(StringBuilder sb)
    {
        Directory.CreateDirectory(Remote);
        string path = Path.Combine(Remote, $"{Peer}_{Label()}.txt");
        File.WriteAllText(path, sb.ToString());
        return Path.GetFileName(path) + " " + sb.ToString().Split('\n').FirstOrDefault(l => l.StartsWith("floorHash")) + " " +
               sb.ToString().Split('\n').FirstOrDefault(l => l.StartsWith("echoOnThisFloor"));
    }

    // entry door of the i-th Echo room on this floor (the edge from its parent)
    static (GameObject root, GeneratedRoomDoor door) EchoEntry(int i)
    {
        var d = LevelDirector.Instance;
        if (!d || d.Floor == null || d.Floor.CurrentGraph == null) throw new InvalidOperationException("No floor.");
        var g = d.Floor.CurrentGraph;
        var echoes = g.Nodes.Where(n => d.CurrentEchoRooms.Contains(n.Room)).ToList();
        if (i >= echoes.Count) throw new InvalidOperationException($"Only {echoes.Count} Echo room(s) on this floor.");
        var node = echoes[i];
        int edge = -1;
        for (int k = 0; k < g.Edges.Count; k++) if (g.Edges[k].TargetNodeId == node.Id) { edge = k; break; }
        if (edge < 0) throw new InvalidOperationException("No entry edge for the Echo room.");
        var door = d.Floor.GetGeneratedDoor(edge);
        if (!door) throw new InvalidOperationException("No generated door on the entry edge.");
        return (d.Floor.GetGeneratedRoomRoot(node.Id), door);
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
    static Vector3 Ground(Vector3 p)
    {
        var hits = Physics.RaycastAll(p + Vector3.up * 4f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore)
            .Where(x => !x.collider.GetComponentInParent<PlayerController>()).OrderBy(x => x.distance).ToArray();
        return hits.Length > 0 ? hits[0].point + Vector3.up * .05f : p;
    }

    /// Inward direction through the door: from the door towards the Echo room's side of the door plane.
    static Vector3 Inward(GameObject root, GeneratedRoomDoor door)
    {
        Vector3 f = Flat(door.transform.forward).normalized;
        return Vector3.Dot(f, Flat(root.transform.position - door.transform.position)) >= 0 ? f : -f;
    }

    public static string GoEchoEntry0() => GoEntry(0);
    public static string GoEchoEntry1() => GoEntry(1);
    static string GoEntry(int i)
    {
        var (root, door) = EchoEntry(i);
        var me = LevelSession.LocalPlayer();
        if (!me) throw new InvalidOperationException("No local player.");
        var inward = Inward(root, door);
        var feet = Ground(door.transform.position - inward * 2.2f);
        float yaw = Quaternion.LookRotation(inward).eulerAngles.y;
        me.TestTeleport(feet, yaw);
        LevelSession.SnapCamera(yaw);
        Physics.SyncTransforms();
        return $"{Peer} outside echo {i} door {door.name} at {V(feet)} open={door.IsOpen}";
    }

    public static string WalkEcho0() => Walk(0);
    public static string WalkEcho1() => Walk(1);

    /// From GoEchoEntry: wait 1.5 s (server sees the teleport), open the door if shut, wait 1.4 s, walk in until 6 m past
    /// the door plane. Every rendered frame's mean luma (160x90 of the player camera) -> max frame-to-frame jump.
    static string Walk(int i)
    {
        var (root, door) = EchoEntry(i);
        var inward = Inward(root, door);
        string label = Label();
        var log = new StringBuilder($"{Peer} walk echo {i} door {door.name} openBefore={door.IsOpen}\n");
        var rt = new RenderTexture(160, 90, 24) { hideFlags = HideFlags.DontSave };
        var img = new Texture2D(160, 90, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };
        double t0 = EditorApplication.timeSinceStartup;
        bool opened = false; double prev = -1, maxJump = 0; int frames = 0, lastFrame = -1;
        EditorApplication.update += Step;
        return $"walk echo {i} armed";

        void Step()
        {
            double t = EditorApplication.timeSinceStartup - t0;
            var me = LevelSession.LocalPlayer();
            float depth = 0f;
            if (!EditorApplication.isPlaying || !me || !door) { Done("aborted"); return; }
            if (!opened && t >= 1.5) { opened = true; if (!door.IsOpen) door.Interact(); log.AppendLine($"interact at {t.ToString("0.0", Inv)} s"); }
            depth = Vector3.Dot(Flat(me.transform.position - door.transform.position), inward);
            if (t >= 2.9) PlayerController.TestMoveOverride = Vector2.up;
            var cam = Camera.main;
            if (cam && Time.frameCount != lastFrame)
            {
                lastFrame = Time.frameCount;
                var old = cam.targetTexture; var oldActive = RenderTexture.active;
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                img.ReadPixels(new Rect(0, 0, 160, 90), 0, 0); img.Apply();
                cam.targetTexture = old; RenderTexture.active = oldActive;
                double sum = 0; foreach (var c in img.GetPixels32()) sum += .2126 * c.r + .7152 * c.g + .0722 * c.b;
                double luma = sum / (160 * 90);
                if (prev >= 0) maxJump = Math.Max(maxJump, Math.Abs(luma - prev));
                prev = luma; frames++;
            }
            if (depth >= 6f) Done("crossed");
            else if (t > 16) Done("blocked");

            void Done(string result)
            {
                EditorApplication.update -= Step;
                PlayerController.TestMoveOverride = null;
                if (rt) { rt.Release(); Object.DestroyImmediate(rt); }
                if (img) Object.DestroyImmediate(img);
                var p = me ? me.transform.position : Vector3.zero;
                log.AppendLine($"doorOpen={(door && door.IsOpen)} end={V(p)} depthPastDoor={depth.ToString("0.00", Inv)} seconds={t.ToString("0.0", Inv)} frames={frames} maxLumaJump={maxJump.ToString("0.00", Inv)}/255");
                log.AppendLine("RESULT " + result);
                File.WriteAllText(Path.Combine(Remote, $"{Peer}_{label}.txt"), log.ToString());
            }
        }
    }
}
