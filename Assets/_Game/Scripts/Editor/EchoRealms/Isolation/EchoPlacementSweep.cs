using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

public static class EchoPlacementSweep
{
    internal const string Evidence = "Docs/Hub/EchoRealms/evidence/B1";
    internal const string Draft = "Assets/_Game/Rooms/StudioDrafts/EchoIsolation";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly Vector3 Entry = new Vector3(0, -5000, 0);

    public static string Run(string lane, int variant, bool audit)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run the sweep in Edit mode.");
        Directory.CreateDirectory(Evidence);
        var configs = new List<FloorConfig>();
        var rows = new StringBuilder("level,seed,hash,rooms,echo_count,main_edges,missing_end,truncated,generate_ms\n");
        var witness = new StringBuilder("level,seed,repeat,hash,room_count,echo_count\n");
        bool previousLogging = Debug.unityLogger.logEnabled;
        try
        {
            Debug.unityLogger.logEnabled = false;
            var extra = variant == 0 ? null : AssetDatabase.LoadAssetAtPath<RoomDefinition>($"{Draft}/Echo{variant}.asset");
            if (variant != 0 && !extra) throw new InvalidOperationException("Build the Echo fixtures first.");
            for (int level = 1; level <= 3; level++)
            {
                var source = AssetDatabase.LoadAssetAtPath<FloorConfig>($"Assets/_Game/Levels/Level0{level}_FloorConfig.asset");
                var config = Object.Instantiate(source);
                configs.Add(config);
                if (extra)
                {
                    using var edit = new SerializedObject(config);
                    var pool = edit.FindProperty("roomPool");
                    int slot = pool.arraySize++;
                    pool.GetArrayElementAtIndex(slot).objectReferenceValue = extra;
                    edit.ApplyModifiedPropertiesWithoutUndo();
                }
                bool witnessed = false;
                for (int k = 0; k < 200; k++)
                {
                    int seed = 1000 + (level - 1) * 7919 + k * 104729;
                    var watch = Stopwatch.StartNew();
                    var g = Generate(config, seed);
                    watch.Stop();
                    int end = g.Nodes.FirstOrDefault(n => n.Room == config.EndRoom)?.Id ?? -1;
                    int mainEdges = 0;
                    for (int node = end; node > 0; node = g.Edges.First(e => e.TargetNodeId == node).SourceNodeId)
                        mainEdges++;
                    int echoCount = extra ? g.Nodes.Count(n => n.Room == extra) : 0;
                    string hash = Hash(g);
                    bool truncated = end >= 0 && mainEdges < config.MainPathLength + 1;
                    rows.AppendLine(FormattableString.Invariant($"{level},{seed},{hash},{g.Nodes.Count},{echoCount},{mainEdges},{end < 0},{truncated},{watch.Elapsed.TotalMilliseconds:F3}"));
                    if (echoCount == 0 || witnessed || end < 0) continue;
                    witnessed = true;
                    for (int repeat = 1; repeat <= 3; repeat++)
                    {
                        var replay = Generate(config, seed);
                        witness.AppendLine(FormattableString.Invariant($"{level},{seed},{repeat},{Hash(replay)},{replay.Nodes.Count},{replay.Nodes.Count(n => n.Room == extra)}"));
                        if (repeat == 1) WriteGraph(lane, level, seed, replay);
                    }
                }
            }
            File.WriteAllText($"{Evidence}/placement_{lane}.csv", rows.ToString());
            if (variant != 0) File.WriteAllText($"{Evidence}/repeat_{lane}.csv", witness.ToString());
            return audit ? WorldGenAuditV9.RunConfigs(configs, lane, 200, Evidence) : "600 layouts recorded";
        }
        finally
        {
            Debug.unityLogger.logEnabled = previousLogging;
            foreach (var config in configs) Object.DestroyImmediate(config);
        }
    }

    static ReliquaryGraph Generate(FloorConfig config, int seed) =>
        GraphGenerator.Generate(config, Entry, Vector3.forward, null, seed);

    static string Hash(ReliquaryGraph graph)
    {
        var layout = new StringBuilder();
        foreach (var n in graph.Nodes)
        {
            layout.Append(n.Room.name).Append('|');
            foreach (float f in new[] {n.WorldPosition.x, n.WorldPosition.y, n.WorldPosition.z,
                         n.WorldRotation.x, n.WorldRotation.y, n.WorldRotation.z, n.WorldRotation.w})
                layout.Append(BitConverter.SingleToInt32Bits(f + 0f).ToString("X8", Inv));
            layout.AppendLine();
        }
        foreach (var e in graph.Edges)
            layout.AppendLine(FormattableString.Invariant($"{e.SourceNodeId}:{e.SourceSocketIndex}>{e.TargetNodeId}:{e.TargetSocketIndex}"));
        using var sha = System.Security.Cryptography.SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(layout.ToString())));
    }

    static void WriteGraph(string lane, int level, int seed, ReliquaryGraph graph)
    {
        var sb = new StringBuilder("seed,node,room,x,y,z,yaw,parent,entry_socket\n");
        foreach (var n in graph.Nodes)
        {
            var edge = graph.Edges.FirstOrDefault(e => e.TargetNodeId == n.Id);
            var p = n.WorldPosition;
            sb.AppendLine(FormattableString.Invariant($"{seed},{n.Id},{n.Room.name},{p.x:R},{p.y:R},{p.z:R},{n.WorldRotation.eulerAngles.y:R},{(edge == null ? -1 : edge.SourceNodeId)},{(edge == null ? -1 : edge.TargetSocketIndex)}"));
        }
        File.WriteAllText($"{Evidence}/floor_{lane}_level{level}.csv", sb.ToString());
    }
}
