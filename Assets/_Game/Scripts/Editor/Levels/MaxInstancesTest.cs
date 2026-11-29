using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Verification for RoomDefinition.maxInstancesPerFloor (Docs/Hub/RoomStories/MAX_INSTANCES.md).
/// Hashes(tag): per-seed layout hash of GraphGenerator.Generate for Level01..03 (pure data, nothing instantiated).
/// CapTest(tag, roomName, cap): sets the cap IN MEMORY on one definition, reports max copies per floor and runs the
/// V9 structural audit for Level01, then restores the original value (asset never saved).
/// </summary>
public static class MaxInstancesTest
{
    const string Dir = "Docs/Hub/RoomStories/max_instances";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly Vector3 EntryPos = new Vector3(0f, -5000f, 0f);

    static FloorConfig Load(int i) => AssetDatabase.LoadAssetAtPath<FloorConfig>($"Assets/_Game/Levels/Level0{i}_FloorConfig.asset");
    static int Seed(int li, int k) => 1000 + li * 7919 + k * 104729;

    static uint Fnv(uint h, string s) { foreach (char c in s) { h ^= c; h *= 16777619u; } return h; }
    static uint Fnv(uint h, float f) { f += 0f; return Fnv(h, System.BitConverter.SingleToInt32Bits(f).ToString(Inv)); }

    static uint HashGraph(ReliquaryGraph g)
    {
        uint h = 2166136261u;
        foreach (var n in g.Nodes)
        {
            h = Fnv(h, n.Room != null ? n.Room.name : "null");
            h = Fnv(h, n.WorldPosition.x); h = Fnv(h, n.WorldPosition.y); h = Fnv(h, n.WorldPosition.z);
            h = Fnv(h, n.WorldRotation.x); h = Fnv(h, n.WorldRotation.y); h = Fnv(h, n.WorldRotation.z); h = Fnv(h, n.WorldRotation.w);
        }
        foreach (var e in g.Edges)
            h = Fnv(h, e.SourceNodeId + ":" + e.SourceSocketIndex + ">" + e.TargetNodeId + ":" + e.TargetSocketIndex);
        return h;
    }

    static ReliquaryGraph Gen(FloorConfig c, int seed) => GraphGenerator.Generate(c, EntryPos, Vector3.forward, null, seed);

    /// <summary>Writes hashes_{tag}.csv (level,seed,hash,rooms). Returns a summary line.</summary>
    public static string Hashes(string tag, int seeds)
    {
        var sb = new StringBuilder("level,seed,hash,rooms\n");
        bool log = Debug.unityLogger.logEnabled;
        int n = 0;
        try
        {
            Debug.unityLogger.logEnabled = false;
            for (int li = 0; li < 3; li++)
            {
                var c = Load(li + 1);
                for (int k = 0; k < seeds; k++)
                {
                    int s = Seed(li, k);
                    var g = Gen(c, s);
                    sb.Append(li + 1).Append(',').Append(s).Append(',').Append(HashGraph(g).ToString("X8")).Append(',').Append(g.Nodes.Count).Append('\n');
                    n++;
                }
            }
        }
        finally { Debug.unityLogger.logEnabled = log; }
        Directory.CreateDirectory(Dir);
        File.WriteAllText(Dir + "/hashes_" + tag + ".csv", sb.ToString());
        return "hashed " + n + " floors -> " + Dir + "/hashes_" + tag + ".csv";
    }

    /// <summary>Compares two hash files. Returns "identical N/N" or the mismatch count.</summary>
    public static string Compare(string a, string b)
    {
        var la = File.ReadAllLines(Dir + "/hashes_" + a + ".csv");
        var lb = File.ReadAllLines(Dir + "/hashes_" + b + ".csv");
        if (la.Length != lb.Length) return "line count differs " + la.Length + " vs " + lb.Length;
        int diff = 0;
        for (int i = 1; i < la.Length; i++) if (la[i] != lb[i]) diff++;
        return diff == 0 ? $"identical {la.Length - 1}/{la.Length - 1}" : $"{diff} of {la.Length - 1} differ";
    }

    /// <summary>Most frequent pool room (total placements) in Level01 over the seeds.</summary>
    public static string MostFrequent(int seeds)
    {
        var c = Load(1);
        var totals = Count(c, seeds, out _, null);
        string best = null; int bn = -1;
        var sb = new StringBuilder();
        foreach (var kv in totals) { sb.Append(kv.Key).Append('=').Append(kv.Value).Append(' '); if (kv.Value > bn) { bn = kv.Value; best = kv.Key; } }
        return best + " | " + sb;
    }

    static Dictionary<string, int> Count(FloorConfig c, int seeds, out int[] maxPerFloor, string watch)
    {
        var totals = new Dictionary<string, int>();
        int maxW = 0, floorsOverCap = 0;
        bool log = Debug.unityLogger.logEnabled;
        try
        {
            Debug.unityLogger.logEnabled = false;
            for (int k = 0; k < seeds; k++)
            {
                var g = Gen(c, Seed(0, k));
                var per = new Dictionary<string, int>();
                foreach (var n in g.Nodes)
                {
                    if (n.Room == null || n.Room == c.StartRoom || n.Room == c.EndRoom) continue;
                    per.TryGetValue(n.Room.name, out int v); per[n.Room.name] = v + 1;
                    totals.TryGetValue(n.Room.name, out int t); totals[n.Room.name] = t + 1;
                }
                if (watch != null && per.TryGetValue(watch, out int w)) { maxW = Mathf.Max(maxW, w); if (w > 1) floorsOverCap++; }
            }
        }
        finally { Debug.unityLogger.logEnabled = log; }
        maxPerFloor = new[] { maxW, floorsOverCap };
        return totals;
    }

    /// <summary>Temp cap on one Level01 pool room: copies before/after + V9 audit with the cap. Restores the value.</summary>
    public static string CapTest(string roomName, int cap, int seeds, bool audit)
    {
        var c = Load(1);
        RoomDefinition def = null;
        foreach (var r in c.RoomPool) if (r != null && r.name == roomName) def = r;
        if (def == null) return "room not in pool: " + roomName;
        var field = typeof(RoomDefinition).GetField("maxInstancesPerFloor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (field == null) return "field missing (old code?)";
        int orig = (int)field.GetValue(def);
        bool dirtyBefore = EditorUtility.IsDirty(def);
        Count(c, seeds, out int[] before, roomName);
        string auditLine = "";
        try
        {
            field.SetValue(def, cap);
            var totals = Count(c, seeds, out int[] after, roomName);
            if (audit) auditLine = WorldGenAuditV9.RunConfigs(new List<FloorConfig> { c }, "maxinst_cap" + cap, seeds, Dir);
            return $"{roomName} cap {cap}: max copies/floor before {before[0]} (floors >1: {before[1]}), after {after[0]} (floors >1: {after[1]}); " +
                   $"audit: {auditLine}; dirty before {dirtyBefore} after {EditorUtility.IsDirty(def)}";
        }
        finally { field.SetValue(def, orig); }
    }
}
