using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Linq;
using Shirel.EchoRealms.Validation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// V9 audit of the generated dungeon floors (see Docs/Hub/LEVEL_FLOW.md, "Room snapping").
/// Builds floors for many (level, seed) pairs through the real FloorManager pipeline inside a temporary additive
/// scene (never saved, the open scenes are not touched) and checks:
///  - overlap: renderer AABBs of two different rooms (seals belong to their room) that share volume (> 1 mm on all axes),
///    split into connected pairs and other pairs, with the deepest interpenetration;
///  - openings: every socket is either connected (partner socket at the same point, facing back, doorway clear, floor
///    beyond) or sealed (a ray through it hits something within the wall thickness); the walls of every room are probed
///    every 0.5 m for holes that lead outside;
///  - reachability: the green start room reaches the red end room through the graph edges.
/// Menu: Tools/Reliquary/Levels/Audit Floors (200 seeds). Report: Docs/Hub/Overnight/reports/V9_rooms/.
/// </summary>
public static class WorldGenAuditV9
{
    const string ReportDir = "Docs/Hub/Overnight/reports/V9_rooms";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string F(float v) => v.ToString("0.###", Inv);

    [MenuItem("Tools/Reliquary/Levels/Audit Floors (200 seeds)")]
    static void MenuRun() { Debug.Log(Run("menu", 34)); }

    /// <summary>Runs seedsPerLevel seeds for each Level0N_FloorConfig (6 levels). Returns a one-line summary.</summary>
    public static string Run(string tag, int seedsPerLevel)
    {
        if (EditorApplication.isPlaying) return "stop Play first";
        var configs = new List<FloorConfig>();
        for (int i = 1; i <= 6; i++)
        {
            var c = AssetDatabase.LoadAssetAtPath<FloorConfig>($"Assets/_Game/Levels/Level0{i}_FloorConfig.asset");
            if (c != null) configs.Add(c);
        }
        return RunConfigs(configs, tag, seedsPerLevel, ReportDir);
    }

    /// <summary>Optional (level index, k) -> floor seed + run-level rooms (Echo Realm plan tests, EchoRunPlanTest). Null = plain floors.</summary>
    internal static System.Func<int, int, (int seed, IReadOnlyList<RoomDefinition> forced, ICollection<RoomDefinition> excluded)> FloorOverride;

    internal static string RunConfigs(IReadOnlyList<FloorConfig> configs, string tag, int seedsPerLevel, string reportDir)
    {
        if (EditorApplication.isPlaying) return "stop Play first";
        Scene active = SceneManager.GetActiveScene();
        Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temp); // generated objects are created in the active scene first
        var root = new GameObject("_WorldGenAuditV9");
        var entranceGo = new GameObject("Entrance");
        entranceGo.transform.SetParent(root.transform, false);
        entranceGo.transform.position = new Vector3(0f, -5000f, 0f);
        var entrance = entranceGo.AddComponent<ReliquaryEntrance>();
        var fmGo = new GameObject("FloorManager");
        fmGo.transform.SetParent(root.transform, false);
        var fm = fmGo.AddComponent<FloorManager>();
        var so = new SerializedObject(fm);
        so.FindProperty("entrance").objectReferenceValue = entrance;
        so.ApplyModifiedPropertiesWithoutUndo();

        var rows = new StringBuilder();
        rows.AppendLine("level,seed,rooms,edges,hasEnd,reachable,overlapsConnected,overlapsOther,maxDepth,socketsUsed,socketsSealed,badSockets,wallHoles,upperUsed,upperSealed,upperRequired,detail");
        var kinds = new Dictionary<string, int>();
        var echoRows = new List<string>();
        int floors = 0, overlapC = 0, overlapO = 0, floorsWithOverlap = 0, bad = 0, holes = 0, noEnd = 0, unreachable = 0;
        int upperUsed = 0, upperSealed = 0, upperRequired = 0, floorsUpperUsed = 0;
        float maxDepth = 0f;
        bool logWas = Debug.unityLogger.logEnabled;
        try
        {
            Debug.unityLogger.logEnabled = false;
            for (int li = 0; li < configs.Count; li++)
            {
                for (int k = 0; k < seedsPerLevel; k++)
                {
                    int seed = 1000 + li * 7919 + k * 104729;
                    if (FloorOverride != null)
                    {
                        var o = FloorOverride(li, k);
                        seed = o.seed;
                        fm.GenerateFloor(configs[li], seed, o.forced, o.excluded);
                    }
                    else fm.GenerateFloor(configs[li], seed);
                    Physics.SyncTransforms();
                    var r = AuditFloor(fm, kinds);
                    foreach (var (node, check) in r.echoChecks)
                        echoRows.Add($"{li + 1},{seed},{node},{EchoValidation.Csv(check)}");
                    floors++;
                    overlapC += r.overlapC; overlapO += r.overlapO;
                    if (r.overlapC + r.overlapO > 0) floorsWithOverlap++;
                    maxDepth = Mathf.Max(maxDepth, r.maxDepth);
                    bad += r.badSockets; holes += r.wallHoles;
                    if (!r.hasEnd) noEnd++;
                    if (!r.reachable) unreachable++;
                    upperUsed += r.upperUsed; upperSealed += r.upperSealed; if (r.upperUsed > 0) floorsUpperUsed++;
                    if (r.reachable && !r.reachableWithoutUpper) upperRequired++;
                    rows.Append(li + 1).Append(',').Append(seed).Append(',').Append(r.rooms).Append(',').Append(r.edges).Append(',')
                        .Append(r.hasEnd).Append(',').Append(r.reachable).Append(',').Append(r.overlapC).Append(',').Append(r.overlapO).Append(',')
                        .Append(F(r.maxDepth)).Append(',').Append(r.used).Append(',').Append(r.sealedN).Append(',').Append(r.badSockets).Append(',')
                        .Append(r.wallHoles).Append(',').Append(r.upperUsed).Append(',').Append(r.upperSealed).Append(',')
                        .Append(r.reachable && !r.reachableWithoutUpper).Append(',').Append(r.detail.Replace(',', ';')).AppendLine();
                }
            }
        }
        finally
        {
            Debug.unityLogger.logEnabled = logWas;
            fm.ClearFloor();
            EditorSceneManager.CloseScene(temp, true);
            if (active.IsValid()) SceneManager.SetActiveScene(active);
        }

        var sum = new StringBuilder();
        sum.AppendLine("floors," + floors);
        sum.AppendLine("floorsWithOverlap," + floorsWithOverlap);
        sum.AppendLine("overlapPairsConnectedRooms," + overlapC);
        sum.AppendLine("overlapPairsOtherRooms," + overlapO);
        sum.AppendLine("maxInterpenetration_m," + F(maxDepth));
        sum.AppendLine("badSockets," + bad);
        sum.AppendLine("wallHolesToVoid," + holes);
        sum.AppendLine("floorsWithoutEndRoom," + noEnd);
        sum.AppendLine("floorsStartNotReachingEnd," + unreachable);
        sum.AppendLine("upperSocketsUsed," + upperUsed);
        sum.AppendLine("upperSocketsSealed," + upperSealed);
        sum.AppendLine("floorsUsingAnUpperSocket," + floorsUpperUsed);
        sum.AppendLine("floorsWhoseMainPathNeedsAnUpperSocket," + upperRequired);
        foreach (var kv in kinds) sum.AppendLine("pair:" + kv.Key + "," + kv.Value);
        Directory.CreateDirectory(reportDir);
        File.WriteAllText(reportDir + "/floors_" + tag + ".csv", rows.ToString());
        File.WriteAllText(reportDir + "/summary_" + tag + ".csv", sum.ToString());
        if (echoRows.Count > 0)
            File.WriteAllLines(reportDir + "/echo_" + tag + ".csv",
                new[] { "level,seed,node," + EchoValidation.CsvHeader }.Concat(echoRows));
        return $"floors {floors}, with overlap {floorsWithOverlap}, overlap pairs connected {overlapC} other {overlapO}, max depth {F(maxDepth)} m, " +
               $"bad sockets {bad}, wall holes {holes}, no end {noEnd}, unreachable {unreachable}, " +
               $"upper used {upperUsed} sealed {upperSealed} (floors using one {floorsUpperUsed}), main path needs upper {upperRequired} -> {reportDir}/summary_{tag}.csv";
    }

    class FloorResult
    {
        public int rooms, edges, overlapC, overlapO, used, sealedN, badSockets, wallHoles, upperUsed, upperSealed;
        public bool hasEnd, reachable, reachableWithoutUpper;
        public float maxDepth;
        public string detail = "";
        public readonly List<(int node, EchoCheck check)> echoChecks = new();
    }

    static string Kind(string n)
    {
        if (n.StartsWith("SealedDoor")) return "Seal";
        int u = n.IndexOf('_');
        return u > 0 ? n.Substring(0, u) : n;
    }

    static FloorResult AuditFloor(FloorManager fm, Dictionary<string, int> kinds)
    {
        var res = new FloorResult();
        var g = fm.CurrentGraph;
        var container = fm.transform.Find("_GeneratedRooms");
        if (g == null || container == null) { res.detail = "no graph"; return res; }
        res.rooms = g.Nodes.Count; res.edges = g.Edges.Count;
        var doors = container.GetComponentsInChildren<GeneratedRoomDoor>();
        int activeEdges = 0;
        for (int i = 0; i < g.Edges.Count; i++)
        {
            var edge = g.Edges[i];
            if (!edge.IsActive) continue;
            activeEdges++;
            var door = fm.GetGeneratedDoor(i);
            Vector3 socket = g.Nodes[edge.SourceNodeId].GetSocketWorldPosition(edge.SourceSocketIndex);
            var collider = door ? door.GetComponent<BoxCollider>() : null;
            if (!collider || !collider.enabled || collider.isTrigger ||
                (door.transform.position - socket).sqrMagnitude > .0001f ||
                !collider.Raycast(new Ray(socket + Vector3.up - door.transform.forward, door.transform.forward), out _, 2f))
            {
                res.badSockets++;
                res.detail += $"edge {i} has no fitted closed door; ";
            }
        }
        // Multi-level rule: an edge leaves through a floor-level or an opt-in upper-level socket and always ENTERS
        // its target through a floor-level socket; an unflagged high socket is never connected.
        foreach (var e in g.Edges)
        {
            var ss = g.Nodes[e.SourceNodeId].Sockets[e.SourceSocketIndex];
            var ts = g.Nodes[e.TargetNodeId].Sockets[e.TargetSocketIndex];
            if (!GraphGenerator.IsWalkable(ss) && !GraphGenerator.IsElevated(ss)) { res.badSockets++; res.detail += "edge from unflagged high socket; "; }
            if (!GraphGenerator.IsWalkable(ts)) { res.badSockets++; res.detail += "edge enters through a high socket; "; }
        }
        if (doors.Length != activeEdges)
        {
            res.badSockets++;
            res.detail += $"expected {activeEdges} doors, found {doors.Length}; ";
        }
        foreach (var door in doors) door.SetAuditOpen();
        Physics.SyncTransforms();

        // Room instances by node id, seals by node id (SealedDoor_{node}_{socket}).
        var roomGo = new Dictionary<int, Transform>();
        var rendsByNode = new Dictionary<int, List<Renderer>>();
        foreach (Transform ch in container)
        {
            int node = -1;
            if (ch.name.StartsWith("Room_")) int.TryParse(ch.name.Split('_')[1], out node);
            else if (ch.name.StartsWith("SealedDoor_")) int.TryParse(ch.name.Split('_')[1], out node);
            if (node < 0) continue;
            if (ch.name.StartsWith("Room_")) roomGo[node] = ch;
            if (!rendsByNode.TryGetValue(node, out var list)) rendsByNode[node] = list = new List<Renderer>();
            list.AddRange(ch.GetComponentsInChildren<Renderer>());
        }

        var connected = new Dictionary<long, bool>();
        var echoNodes = new HashSet<int>(g.Nodes.Where(n => EchoValidation.IsEcho(n.Room)).Select(n => n.Id));
        foreach (var e in g.Edges) { connected[Key(e.SourceNodeId, e.TargetNodeId)] = true; connected[Key(e.TargetNodeId, e.SourceNodeId)] = true; }

        // Overlap between rooms.
        var ids = new List<int>(rendsByNode.Keys);
        for (int a = 0; a < ids.Count; a++)
            for (int b = a + 1; b < ids.Count; b++)
            {
                bool conn = connected.ContainsKey(Key(ids[a], ids[b]));
                if (echoNodes.Contains(ids[a]) || echoNodes.Contains(ids[b]))
                {
                    var first = g.Nodes[ids[a]];
                    var second = g.Nodes[ids[b]];
                    Bounds ea = EchoValidation.PlacementWorldBounds(first.Room, first.WorldPosition, first.WorldRotation);
                    Bounds eb = EchoValidation.PlacementWorldBounds(second.Room, second.WorldPosition, second.WorldRotation);
                    Vector3 penetration = Vector3.Min(ea.max, eb.max) - Vector3.Max(ea.min, eb.min);
                    float depth = Mathf.Min(penetration.x, penetration.y, penetration.z);
                    if (depth > .001f)
                    {
                        if (conn) res.overlapC++; else res.overlapO++;
                        res.maxDepth = Mathf.Max(res.maxDepth, depth);
                        res.detail += $"placement envelopes {first.Room.name}/{second.Room.name} overlap by {F(depth)} m; ";
                    }
                    continue;
                }
                foreach (var ra in rendsByNode[ids[a]])
                    foreach (var rb in rendsByNode[ids[b]])
                    {
                        Bounds A = ra.bounds, B = rb.bounds;
                        float ox = Mathf.Min(A.max.x, B.max.x) - Mathf.Max(A.min.x, B.min.x);
                        float oy = Mathf.Min(A.max.y, B.max.y) - Mathf.Max(A.min.y, B.min.y);
                        float oz = Mathf.Min(A.max.z, B.max.z) - Mathf.Max(A.min.z, B.min.z);
                        if (ox <= 0.001f || oy <= 0.001f || oz <= 0.001f) continue;
                        float depth = Mathf.Min(ox, Mathf.Min(oy, oz));
                        if (conn) res.overlapC++; else res.overlapO++;
                        res.maxDepth = Mathf.Max(res.maxDepth, depth);
                        string ka = Kind(ra.name), kb = Kind(rb.name);
                        string key = (string.CompareOrdinal(ka, kb) <= 0 ? ka + "/" + kb : kb + "/" + ka) + (conn ? " (connected)" : " (other)");
                        kinds.TryGetValue(key, out int n); kinds[key] = n + 1;
                        if (res.detail.Length < 300) res.detail += ra.transform.parent.name + "/" + ra.name + " x " + rb.transform.parent.name + "/" + rb.name + " d" + F(depth) + "; ";
                    }
            }

        // Sockets: connected (partner coincides, faces back, clear doorway, floor beyond) or sealed.
        var partner = new Dictionary<long, long>();
        foreach (var e in g.Edges)
        {
            partner[Key(e.SourceNodeId, e.SourceSocketIndex)] = Key(e.TargetNodeId, e.TargetSocketIndex);
            partner[Key(e.TargetNodeId, e.TargetSocketIndex)] = Key(e.SourceNodeId, e.SourceSocketIndex);
        }
        foreach (var node in g.Nodes)
        {
            for (int s = 0; s < node.Sockets.Length; s++)
            {
                Vector3 p = node.GetSocketWorldPosition(s);
                Vector3 f = node.GetSocketWorldForward(s); f.y = 0f; f.Normalize();
                Vector3 inside = p - f * 1.0f + Vector3.up * 1.0f;
                bool upper = GraphGenerator.IsElevated(node.Sockets[s]);
                if (partner.TryGetValue(Key(node.Id, s), out long other))
                {
                    res.used++;
                    if (upper) res.upperUsed++;
                    var on = g.Nodes[(int)(other >> 20)];
                    int os = (int)(other & 0xFFFFF);
                    Vector3 op = on.GetSocketWorldPosition(os);
                    Vector3 of = on.GetSocketWorldForward(os);
                    string why = "";
                    if ((op - p).magnitude > 0.01f) why += "partner off " + F((op - p).magnitude) + " m ";
                    if (Vector3.Dot(of, f) > -0.99f) why += "partner not facing back ";
                    if (Physics.Raycast(inside, f, out RaycastHit h, 2.0f, ~0, QueryTriggerInteraction.Ignore))
                        why += "doorway blocked by " + h.collider.name + " at " + F(h.distance) + " ";
                    if (!Physics.Raycast(p + f * 1.0f + Vector3.up * 0.5f, Vector3.down, out RaycastHit fh, 0.8f, ~0, QueryTriggerInteraction.Ignore))
                        why += "no floor beyond ";
                    if (why.Length > 0) { res.badSockets++; if (res.detail.Length < 600) res.detail += "socket " + node.Room.name + "#" + node.Id + "." + s + "@y" + F(p.y - node.WorldPosition.y) + " " + why + "; "; }
                }
                else
                {
                    res.sealedN++;
                    if (upper) res.upperSealed++;
                    bool hit = Physics.Raycast(inside, f, out RaycastHit h, 1.1f, ~0, QueryTriggerInteraction.Ignore);
                    if (!hit) { res.badSockets++; if (res.detail.Length < 600) res.detail += "socket " + node.Room.name + "#" + node.Id + "." + s + " unused and OPEN; "; }
                }
            }
        }

        // Wall holes: probe each room's perimeter at 1 m above its floor, every 0.5 m, from 0.8 m inside outward.
        foreach (var node in g.Nodes)
        {
            if (!roomGo.TryGetValue(node.Id, out var room)) continue;
            if (echoNodes.Contains(node.Id))
            {
                var seals = Enumerable.Range(0, node.Sockets.Length)
                    .Select(i => container.Find($"SealedDoor_{node.Id}_{i}"))
                    .Where(seal => seal).SelectMany(seal => seal.GetComponentsInChildren<Collider>());
                var plan = EchoValidationPlan.Read(AssetDatabase.GetAssetPath(node.Room.RoomPrefab));
                var context = EchoValidation.Context(room.gameObject, node.Room, plan);
                var socket = EchoValidation.SocketsCheck(context);
                var bounds = EchoValidation.BoundsCheck(context);
                var sealedContext = EchoValidation.Context(room.gameObject, node.Room, plan, seals);
                var containment = EchoValidation.Containment(sealedContext, sk => Enumerable.Range(0, node.Sockets.Length)
                    .Any(i => partner.ContainsKey(Key(node.Id, i)) &&
                        (sk.WorldPosition - node.GetSocketWorldPosition(i)).sqrMagnitude <= .0001f));
                foreach (var check in new[] { socket, bounds, containment })
                {
                    res.echoChecks.Add((node.Id, check));
                    if (check.status == "FAIL" && res.detail.Length < 600)
                        res.detail += $"Echo node {node.Id} {check.check}: {check.detail}; ";
                }
                if (socket.status == "FAIL") res.badSockets++;
                if (bounds.status == "FAIL" || containment.status == "FAIL") res.wallHoles++;
                continue;
            }
            var floor = room.Find("Floor");
            if (floor == null) continue;
            Vector3 half = new Vector3(Mathf.Abs(floor.localScale.x), 0f, Mathf.Abs(floor.localScale.z)) * 0.5f;
            Vector3 fc = floor.localPosition; // local to the room
            var heights = new List<float> { 1.0f };
            foreach (var sk in node.Sockets)
                if (GraphGenerator.IsElevated(sk) && !heights.Contains(sk.LocalPosition.y + 1.0f)) heights.Add(sk.LocalPosition.y + 1.0f);
            foreach (float probeY in heights)
            for (int side = 0; side < 4; side++)
            {
                Vector3 n = side == 0 ? Vector3.forward : side == 1 ? Vector3.back : side == 2 ? Vector3.right : Vector3.left;
                Vector3 t = new Vector3(n.z, 0f, -n.x);
                float len = Mathf.Abs(Vector3.Dot(t, half)) * 2f;
                float edge = Mathf.Abs(Vector3.Dot(n, half));
                for (float u = -len * 0.5f + 0.6f; u <= len * 0.5f - 0.6f; u += 0.5f)
                {
                    Vector3 lp = new Vector3(fc.x, 0f, fc.z) + n * (edge - 0.8f) + t * u + Vector3.up * probeY;
                    Vector3 wp = room.TransformPoint(lp);
                    Vector3 wd = room.TransformDirection(n);
                    if (Physics.Raycast(wp, wd, out RaycastHit h, 2.0f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    // Open: fine only when it is a connected doorway (floor beyond).
                    if (Physics.Raycast(wp + wd * 1.8f + Vector3.up * 0.2f, Vector3.down, 2.0f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    res.wallHoles++;
                    if (res.detail.Length < 600) res.detail += "hole " + room.name + " y" + F(probeY) + " side " + side + " u" + F(u) + "/" + F(len) + "; ";
                }
            }
        }

        // Reachability start -> end through edges.
        int start = -1, end = -1;
        var cfg = fm.ActiveConfig;
        for (int i = 0; i < g.Nodes.Count; i++)
        {
            if (cfg.StartRoom != null && g.Nodes[i].Room == cfg.StartRoom && start < 0) start = i;
            if (cfg.EndRoom != null && g.Nodes[i].Room == cfg.EndRoom) end = i;
        }
        res.hasEnd = end >= 0;
        if (start >= 0 && end >= 0)
        {
            var seen = new bool[g.Nodes.Count];
            var q = new Queue<int>(); q.Enqueue(start); seen[start] = true;
            while (q.Count > 0)
            {
                int c = q.Dequeue();
                foreach (var e in g.Edges)
                {
                    int o = e.SourceNodeId == c ? e.TargetNodeId : e.TargetNodeId == c ? e.SourceNodeId : -1;
                    if (o >= 0 && !seen[o]) { seen[o] = true; q.Enqueue(o); }
                }
            }
            res.reachable = seen[end];
            // Same search with every edge through an upper-level socket removed: the main path must never need one.
            var seen2 = new bool[g.Nodes.Count];
            var q2 = new Queue<int>(); q2.Enqueue(start); seen2[start] = true;
            while (q2.Count > 0)
            {
                int c = q2.Dequeue();
                foreach (var e in g.Edges)
                {
                    if (GraphGenerator.IsElevated(g.Nodes[e.SourceNodeId].Sockets[e.SourceSocketIndex]) ||
                        GraphGenerator.IsElevated(g.Nodes[e.TargetNodeId].Sockets[e.TargetSocketIndex])) continue;
                    int o = e.SourceNodeId == c ? e.TargetNodeId : e.TargetNodeId == c ? e.SourceNodeId : -1;
                    if (o >= 0 && !seen2[o]) { seen2[o] = true; q2.Enqueue(o); }
                }
            }
            res.reachableWithoutUpper = seen2[end];
        }
        return res;
    }

    static long Key(int a, int b) => ((long)a << 20) | (long)(uint)b;
}
