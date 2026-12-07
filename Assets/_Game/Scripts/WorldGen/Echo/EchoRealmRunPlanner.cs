using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Which Echo Realm rooms a run gets and on which level. Pure and deterministic: (settings, catalog, run seed, fit test)
/// -> the same plan on every machine. No UnityEngine.Random, no network.
///
/// Steps (all from one System.Random seeded by the run seed):
///  1. Eligible = enabled entries with weight > 0 and a prefab (distinct rooms).
///  2. K = min + Binomial(max - min, p) with p chosen so the mean is averagePerRun; min/max clamped to eligible rooms
///     and to the floors (one Echo per floor; more per floor only if there are fewer floors than min).
///  3. All eligible rooms are ordered by weighted draw without replacement; the first K are picked, the rest are
///     reserves. Levels are shuffled; pick j goes to level order[j % floors].
///  4. Each pick is checked with the fit test (that floor generated with the room forced). If it does not fit it moves
///     to the next level with room left; if it fits nowhere, the next reserve room takes its place, so the run does
///     not drop below min unless no remaining room fits anywhere (then a warning).
/// </summary>
public static class EchoRealmRunPlanner
{
    public sealed class Plan
    {
        public int RunSeed;
        public int Requested;              // K rolled for this run
        public int FallbackMoves;          // picks that moved to another level than first assigned
        public int Replacements;           // picks replaced by a reserve room (fits nowhere)
        public readonly List<string> Warnings = new List<string>();
        public RoomDefinition[][] PerLevel = Array.Empty<RoomDefinition[]>();

        public int Count { get { int n = 0; foreach (var l in PerLevel) n += l.Length; return n; } }
        public IReadOnlyList<RoomDefinition> ForLevel(int level) =>
            level >= 0 && level < PerLevel.Length ? PerLevel[level] : Array.Empty<RoomDefinition>();

        public string Describe()
        {
            var sb = new StringBuilder();
            sb.Append("run seed ").Append(RunSeed).Append(": ").Append(Count).Append(" Echo room(s)");
            for (int l = 0; l < PerLevel.Length; l++)
                foreach (var r in PerLevel[l]) sb.Append(", L").Append(l + 1).Append(' ').Append(r.RoomName);
            if (FallbackMoves > 0) sb.Append(" (moved ").Append(FallbackMoves).Append(')');
            if (Replacements > 0) sb.Append(" (replaced ").Append(Replacements).Append(')');
            return sb.ToString();
        }
    }

    /// <summary>Fit test: does level <c>level</c> generate with all of <c>rooms</c> placed?</summary>
    public delegate bool FitTest(int level, IReadOnlyList<RoomDefinition> rooms);

    public static Plan Build(EchoRealmPoolSettings settings, int levelCount, int runSeed, FitTest fits)
    {
        var plan = new Plan { RunSeed = runSeed };
        if (settings == null || !settings.Enabled || levelCount <= 0) { plan.PerLevel = Empty(levelCount); return plan; }
        plan.PerLevel = Empty(levelCount);

        // 1. eligible rooms (distinct, list order)
        var rooms = new List<RoomDefinition>();
        var weights = new List<double>();
        foreach (var e in settings.Rooms)
        {
            if (e == null || !e.enabled || e.room == null || e.room.RoomPrefab == null) continue;
            if (!(e.weight > 0f) || float.IsInfinity(e.weight)) continue;
            if (rooms.Contains(e.room)) continue;
            rooms.Add(e.room); weights.Add(e.weight);
        }
        if (rooms.Count == 0)
        {
            if (settings.MinPerRun > 0) plan.Warnings.Add("Echo planning: no enabled room with weight > 0; this run has none.");
            return plan;
        }

        var rng = new System.Random(unchecked(runSeed * 1103515245 + 0x0EC40));

        // 2. count
        int minK = Mathf.Max(0, settings.MinPerRun);
        if (minK > rooms.Count)
        {
            plan.Warnings.Add($"Echo planning: minPerRun {minK} > {rooms.Count} enabled rooms; clamped to {rooms.Count}.");
            minK = rooms.Count;
        }
        int perFloorCap = Mathf.Max(1, (minK + levelCount - 1) / levelCount);
        int maxK = Mathf.Clamp(settings.MaxPerRun, minK, rooms.Count);
        maxK = Mathf.Min(maxK, levelCount * perFloorCap);
        minK = Mathf.Min(minK, maxK);
        int k = minK;
        if (maxK > minK)
        {
            double p = (settings.AveragePerRun - minK) / (maxK - minK);
            p = p < 0 ? 0 : p > 1 ? 1 : p;
            for (int t = 0; t < maxK - minK; t++) if (rng.NextDouble() < p) k++;
        }
        plan.Requested = k;

        // 3. weighted order without replacement; level order
        var order = new List<RoomDefinition>();
        var w = new List<double>(weights);
        var pool = new List<RoomDefinition>(rooms);
        while (pool.Count > 0)
        {
            double total = 0; foreach (var x in w) total += x;
            double roll = rng.NextDouble() * total, acc = 0; int pick = pool.Count - 1;
            for (int i = 0; i < pool.Count; i++) { acc += w[i]; if (roll < acc) { pick = i; break; } }
            order.Add(pool[pick]); pool.RemoveAt(pick); w.RemoveAt(pick);
        }
        var levels = new int[levelCount];
        for (int i = 0; i < levelCount; i++) levels[i] = i;
        for (int i = levelCount - 1; i > 0; i--) { int j = rng.Next(i + 1); (levels[i], levels[j]) = (levels[j], levels[i]); }

        // 4. assign with fit test
        var perLevel = new List<RoomDefinition>[levelCount];
        for (int i = 0; i < levelCount; i++) perLevel[i] = new List<RoomDefinition>();
        int next = 0, placed = 0, slot = 0;
        while (placed < k && next < order.Count)
        {
            RoomDefinition room = order[next++];
            int first = levels[slot % levelCount];
            int chosen = -1;
            for (int step = 0; step < levelCount && chosen < 0; step++)
            {
                int lv = levels[(slot + step) % levelCount];
                if (perLevel[lv].Count >= perFloorCap) continue;
                var trial = new List<RoomDefinition>(perLevel[lv]) { room };
                if (fits == null || fits(lv, trial)) chosen = lv;
            }
            if (chosen < 0)
            {
                plan.Replacements++;
                plan.Warnings.Add($"Echo planning: '{room.RoomName}' fits on no level of run {runSeed}; trying a reserve room.");
                continue; // same slot, next room
            }
            if (chosen != first) plan.FallbackMoves++;
            perLevel[chosen].Add(room);
            placed++; slot++;
        }
        if (placed < minK)
            plan.Warnings.Add($"Echo planning: only {placed} of min {minK} Echo rooms fit in run {runSeed}.");

        for (int i = 0; i < levelCount; i++) plan.PerLevel[i] = perLevel[i].ToArray();
        return plan;
    }

    static RoomDefinition[][] Empty(int n)
    {
        var a = new RoomDefinition[Mathf.Max(0, n)][];
        for (int i = 0; i < a.Length; i++) a[i] = Array.Empty<RoomDefinition>();
        return a;
    }

    /// <summary>
    /// Standard fit test: generate the level's floor (pure data) with the rooms forced and the settings' rooms excluded
    /// from the pool. Same call the real floor uses, so a plan that fits here builds identically at travel time.
    /// </summary>
    public static bool GraphFits(FloorConfig config, int floorSeed, Vector3 entryPos, Vector3 entryFwd,
        List<Bounds> exclusionZones, IReadOnlyList<RoomDefinition> rooms, ICollection<RoomDefinition> excluded)
    {
        if (config == null) return false;
        bool log = Debug.unityLogger.logEnabled;
        try
        {
            Debug.unityLogger.logEnabled = false; // the generator logs every room; a plan runs up to ~50 floors
            GraphGenerator.Generate(config, entryPos, entryFwd, exclusionZones, floorSeed, rooms, excluded, out bool ok);
            return ok;
        }
        finally { Debug.unityLogger.logEnabled = log; }
    }
}
