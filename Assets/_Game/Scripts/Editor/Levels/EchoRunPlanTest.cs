using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PurrLobby;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// B9 tests of the run-level Echo Realm planner (EchoRealmRunPlanner + EchoRealmPoolSettings). Edit Mode, pure data.
///  CreateSettings()        : the settings asset with the six final rooms, wired into LevelCatalog (idempotent).
///  Stats(tag, runs)        : plans `runs` real room codes (B9R0000..), regenerates every level the way LevelDirector does,
///                            checks each planned room is on its floor exactly once and no Echo room appears elsewhere.
///  Edge()                  : 1 floor, one room enabled, min > rooms, master off, floors < min, weight 0 / disabled, all off.
///  Legacy()                : 600 B1 legacy seeds through the new overload (off, and "planning on, no Echo here") vs B1 SHA.
///  Baselines(tag, runs)    : every level of `runs` runs, hash with planning on vs off; writes the new baseline.
///  Audit(tag, perLevel)    : WorldGenAuditV9 over floors that carry an Echo room.
///  FindCode(minEcho)       : a room code whose plan has Echo rooms on level 1 AND level 2 (for the two-peer run).
/// Evidence: Docs/Hub/EchoRealms/evidence/B9.
/// </summary>
public static class EchoRunPlanTest
{
    public const string Ev = "Docs/Hub/EchoRealms/evidence/B9";
    public const string SettingsPath = "Assets/_Game/Levels/EchoRealmPoolSettings.asset";
    const string CatalogPath = "Assets/_Game/Levels/LevelCatalog.asset";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly Vector3 Entry = new Vector3(0f, -1200f, 0f); // Level_Dungeon ReliquaryEntrance world pose
    static readonly Vector3 LegacyEntry = new Vector3(0f, -5000f, 0f); // B1/B6-B8 legacy sweep pose

    public static readonly string[] Finals =
    {
        "ForgottenGrove/v02", "CrystalGrotto/v14", "EternalAutumn/v14",
        "SanctuaryStag/v12", "SleepingGuardian/v14", "PaintedSky/v04",
    };

    static string DefPath(string final) => $"Assets/_Game/Rooms/StudioDrafts/{final}/Definitions/Studio_Room_Def.asset";
    static LevelCatalog Catalog => AssetDatabase.LoadAssetAtPath<LevelCatalog>(CatalogPath);
    static EchoRealmPoolSettings Settings => AssetDatabase.LoadAssetAtPath<EchoRealmPoolSettings>(SettingsPath);
    public static string CodeAt(int k) => "B9R" + k.ToString("0000", Inv);

    public static string CreateSettings()
    {
        var s = Settings;
        bool created = false;
        if (!s)
        {
            s = ScriptableObject.CreateInstance<EchoRealmPoolSettings>();
            AssetDatabase.CreateAsset(s, SettingsPath);
            created = true;
        }
        var list = s.EditorRooms;
        var sb = new StringBuilder();
        foreach (var f in Finals)
        {
            var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(DefPath(f));
            if (!def || !def.RoomPrefab) { sb.Append(" MISSING ").Append(f); continue; }
            if (list.Any(e => e.room == def)) continue;
            list.Add(new EchoRealmPoolSettings.Entry { room = def, enabled = true, weight = 1f });
        }
        if (created) s.EditorSet(true, 1, 6, 2.5f);
        EditorUtility.SetDirty(s);
        var cat = Catalog;
        using (var so = new SerializedObject(cat))
        {
            so.FindProperty("echoRealms").objectReferenceValue = s;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorUtility.SetDirty(cat);
        AssetDatabase.SaveAssets();
        return $"settings {(created ? "created" : "updated")}: {list.Count} entries, enabled {s.Enabled}, min {s.MinPerRun} max {s.MaxPerRun} avg {s.AveragePerRun}; catalog wired{sb}";
    }

    // ---------- the runtime path, reproduced (same calls as LevelDirector.PlanFor / Generate) ----------
    static EchoRealmRunPlanner.Plan PlanRun(EchoRealmPoolSettings s, LevelCatalog cat, int runSeed, int levelCount = -1)
    {
        var excluded = s.AllRooms();
        int n = levelCount < 0 ? cat.Count : levelCount;
        return EchoRealmRunPlanner.Build(s, n, runSeed, (lv, rooms) =>
        {
            var c = cat.Get(lv);
            return EchoRealmRunPlanner.GraphFits(c, RoomCode.FloorSeed(runSeed, lv), Entry, Vector3.forward, null, rooms, excluded);
        });
    }

    static ReliquaryGraph Floor(FloorConfig c, int seed, IReadOnlyList<RoomDefinition> forced, ICollection<RoomDefinition> excl, Vector3 entry, out bool ok)
        => GraphGenerator.Generate(c, entry, Vector3.forward, null, seed, forced, excl, out ok);

    static T Quiet<T>(Func<T> f)
    {
        bool log = Debug.unityLogger.logEnabled;
        try { Debug.unityLogger.logEnabled = false; return f(); }
        finally { Debug.unityLogger.logEnabled = log; }
    }

    public static string Stats(string tag, int runs) => Quiet(() => StatsCore(tag, runs, Settings, null));

    static string StatsCore(string tag, int runs, EchoRealmPoolSettings s, StringBuilder extraOut)
    {
        var cat = Catalog;
        foreach (var lv in Enumerable.Range(0, cat.Count))
            if (cat.Get(lv).StartRoom == null) return "level " + (lv + 1) + " has no start room: the test assumes no lobby exclusion";
        var all = s.AllRooms();
        var rows = new StringBuilder("code,run_seed,requested,count,moves,replacements,levels,verify,plan_ms\n");
        var hist = new int[8];
        var perRoom = all.ToDictionary(r => r, r => 0);
        var perLevel = new int[cat.Count];
        int repeats = 0, belowMin = 0, verifyFail = 0, movedRuns = 0, moves = 0, repl = 0, mainPath = 0, branch = 0, placedTotal = 0;
        var ms = new List<double>();
        var warnings = new Dictionary<string, int>();
        for (int k = 0; k < runs; k++)
        {
            string code = CodeAt(k);
            int run = RoomCode.RunSeed(code);
            double t0 = EditorApplication.timeSinceStartup;
            var plan = PlanRun(s, cat, run);
            double dt = (EditorApplication.timeSinceStartup - t0) * 1000.0;
            ms.Add(dt);
            foreach (var w in plan.Warnings) { string key = w.Split(';')[0]; warnings.TryGetValue(key, out int c); warnings[key] = c + 1; }
            int count = plan.Count;
            hist[Mathf.Min(count, hist.Length - 1)]++;
            var seen = new HashSet<RoomDefinition>();
            var lvText = new StringBuilder();
            bool ok = true;
            for (int lv = 0; lv < plan.PerLevel.Length; lv++)
            {
                var forced = plan.ForLevel(lv);
                foreach (var r in forced) { if (!seen.Add(r)) repeats++; perRoom[r]++; perLevel[lv]++; lvText.Append('L').Append(lv + 1).Append(':').Append(Short(r)).Append(' '); }
                // regenerate the level exactly as LevelDirector does and check the result
                var c = cat.Get(lv);
                var g = Floor(c, RoomCode.FloorSeed(run, lv), forced, all, Entry, out bool placed);
                if (!placed) ok = false;
                foreach (var r in all)
                {
                    int n = g.Nodes.Count(x => x.Room == r);
                    if (n != (forced.Contains(r) ? 1 : 0)) ok = false;
                }
                if (forced.Count > 0)
                {
                    var main = MainPath(g, c);
                    foreach (var node in g.Nodes.Where(x => forced.Contains(x.Room)))
                    { placedTotal++; if (main.Contains(node.Id)) mainPath++; else branch++; }
                }
            }
            if (count < Mathf.Min(s.MinPerRun, Eligible(s))) belowMin++;
            if (!ok) verifyFail++;
            if (plan.FallbackMoves > 0) movedRuns++;
            moves += plan.FallbackMoves; repl += plan.Replacements;
            rows.Append(code).Append(',').Append(run).Append(',').Append(plan.Requested).Append(',').Append(count).Append(',')
                .Append(plan.FallbackMoves).Append(',').Append(plan.Replacements).Append(',').Append(lvText.ToString().Trim()).Append(',')
                .Append(ok ? "ok" : "FAIL").Append(',').Append(dt.ToString("0.0", Inv)).Append('\n');
        }
        Directory.CreateDirectory(Ev);
        File.WriteAllText($"{Ev}/planner_{tag}_runs.csv", rows.ToString());

        ms.Sort();
        double mean = 0; for (int i = 0; i < hist.Length; i++) mean += i * hist[i]; mean /= runs;
        var sum = new StringBuilder();
        sum.AppendLine($"runs,{runs}");
        sum.AppendLine($"settings,enabled {s.Enabled} min {s.MinPerRun} max {s.MaxPerRun} avg {s.AveragePerRun.ToString(Inv)}");
        sum.AppendLine($"mean_per_run,{mean.ToString("0.000", Inv)}");
        for (int i = 0; i < hist.Length; i++) if (hist[i] > 0) sum.AppendLine($"count_{i},{hist[i]},{(100.0 * hist[i] / runs).ToString("0.0", Inv)}%");
        sum.AppendLine($"repeats_in_a_run,{repeats}");
        sum.AppendLine($"runs_below_min,{belowMin}");
        sum.AppendLine($"runs_failing_regeneration_check,{verifyFail}");
        sum.AppendLine($"runs_with_a_moved_room,{movedRuns}");
        sum.AppendLine($"moved_rooms_total,{moves}");
        sum.AppendLine($"replaced_rooms_total,{repl}");
        sum.AppendLine($"echo_on_main_path,{mainPath}");
        sum.AppendLine($"echo_on_branch,{branch}");
        double wsum = s.Rooms.Where(e => e != null && e.room && e.enabled && e.weight > 0).Sum(e => (double)e.weight);
        foreach (var e in s.Rooms)
        {
            if (e == null || !e.room) continue;
            double share = e.enabled && e.weight > 0 ? e.weight / wsum : 0;
            sum.AppendLine($"room,{Short(e.room)},enabled {e.enabled},weight {e.weight.ToString(Inv)},runs {perRoom[e.room]},{(100.0 * perRoom[e.room] / runs).ToString("0.0", Inv)}% of runs,share {(100.0 * perRoom[e.room] / Math.Max(1, placedTotal)).ToString("0.0", Inv)}% vs weight share {(100 * share).ToString("0.0", Inv)}%");
        }
        for (int lv = 0; lv < perLevel.Length; lv++) sum.AppendLine($"level_{lv + 1},{perLevel[lv]}");
        sum.AppendLine($"plan_ms,p50 {ms[ms.Count / 2].ToString("0.0", Inv)} p95 {ms[(int)(ms.Count * .95)].ToString("0.0", Inv)} max {ms[ms.Count - 1].ToString("0.0", Inv)}");
        foreach (var kv in warnings) sum.AppendLine($"warning,{kv.Value},{kv.Key.Replace(',', ';')}");
        File.WriteAllText($"{Ev}/planner_{tag}_summary.csv", sum.ToString());
        extraOut?.Append(sum);
        return sum.ToString();
    }

    static int Eligible(EchoRealmPoolSettings s) =>
        s.Rooms.Where(e => e != null && e.room && e.room.RoomPrefab && e.enabled && e.weight > 0).Select(e => e.room).Distinct().Count();

    static string Short(RoomDefinition r) => r ? r.RoomName.Replace("The ", "").Replace(" ", "") : "null";

    static HashSet<int> MainPath(ReliquaryGraph g, FloorConfig c)
    {
        var main = new HashSet<int>();
        int end = g.Nodes.FirstOrDefault(x => x.Room == c.EndRoom)?.Id ?? -1;
        for (int node = end; node > 0;)
        {
            main.Add(node);
            var e = g.Edges.FirstOrDefault(x => x.TargetNodeId == node);
            if (e == null) break;
            node = e.SourceNodeId;
        }
        return main;
    }

    // ---------- edge cases ----------
    public static string Edge() => Quiet(() =>
    {
        var sb = new StringBuilder();
        var cat = Catalog;
        var baseS = Settings;
        EchoRealmPoolSettings Copy(bool en, int min, int max, float avg, Action<List<EchoRealmPoolSettings.Entry>> edit = null)
        {
            var c = Object.Instantiate(baseS);
            c.hideFlags = HideFlags.DontSave;
            c.EditorSet(en, min, max, avg);
            for (int i = 0; i < c.EditorRooms.Count; i++)
            {
                var e = c.EditorRooms[i];
                c.EditorRooms[i] = new EchoRealmPoolSettings.Entry { room = e.room, enabled = e.enabled, weight = e.weight };
            }
            edit?.Invoke(c.EditorRooms);
            return c;
        }
        string Case(string name, EchoRealmPoolSettings s, int levels, int runs, Func<EchoRealmRunPlanner.Plan, bool> expect)
        {
            int pass = 0; var counts = new Dictionary<int, int>(); var warns = new HashSet<string>(); string err = null;
            for (int k = 0; k < runs; k++)
            {
                try
                {
                    var p = PlanRun(s, cat, RoomCode.RunSeed(CodeAt(k)), levels);
                    counts.TryGetValue(p.Count, out int n); counts[p.Count] = n + 1;
                    foreach (var w in p.Warnings) warns.Add(w.Split(';')[0].Split('\'')[0]);
                    if (expect(p)) pass++;
                }
                catch (Exception ex) { err = ex.GetType().Name + ": " + ex.Message; }
            }
            Object.DestroyImmediate(s);
            string line = $"{name}: {(pass == runs && err == null ? "PASS" : "FAIL")} {pass}/{runs}; counts {string.Join(" ", counts.OrderBy(x => x.Key).Select(x => x.Key + ":" + x.Value))}" +
                          (warns.Count > 0 ? "; warnings: " + string.Join(" | ", warns.Select(w => w.Replace("Echo planning: ", ""))) : "") + (err != null ? "; EXCEPTION " + err : "");
            sb.AppendLine(line);
            return line;
        }
        bool Distinct(EchoRealmRunPlanner.Plan p) { var all = p.PerLevel.SelectMany(x => x).ToList(); return all.Count == all.Distinct().Count(); }

        Case("one floor (levels=1)", Copy(true, 1, 6, 2.5f), 1, 200, p => p.Count == 1 && p.PerLevel[0].Length == 1);
        var only = baseS.Rooms[2].room;
        Case("only Autumn enabled", Copy(true, 1, 6, 2.5f, l => { for (int i = 0; i < l.Count; i++) l[i].enabled = i == 2; }), 6, 200,
            p => p.Count == 1 && p.PerLevel.SelectMany(x => x).All(r => r == only));
        Case("min 9 > 6 rooms (clamp)", Copy(true, 9, 12, 2.5f), 6, 200, p => p.Count == 6 && Distinct(p) && p.PerLevel.All(x => x.Length == 1));
        Case("master off", Copy(false, 1, 6, 2.5f), 6, 200, p => p.Count == 0);
        Case("two floors, min 4 (2 per floor)", Copy(true, 4, 6, 4f), 2, 100, p => p.Count == 4 && Distinct(p) && p.PerLevel.All(x => x.Length == 2));
        Case("all rooms disabled", Copy(true, 1, 6, 2.5f, l => { foreach (var e in l) e.enabled = false; }), 6, 50, p => p.Count == 0);
        Case("min 0 max 0", Copy(true, 0, 0, 2.5f), 6, 50, p => p.Count == 0);
        // weights: Grove 3, Grotto 0, Autumn disabled, others 1 -> Grotto/Autumn never appear
        var grotto = baseS.Rooms[1].room; var autumn = baseS.Rooms[2].room;
        var wcopy = Copy(true, 1, 6, 2.5f, l => { l[0].weight = 3f; l[1].weight = 0f; l[2].enabled = false; });
        var wsum = new StringBuilder();
        StatsCore("weights_3_0_off_1_1_1", 1000, wcopy, wsum);
        bool never = !File.ReadAllLines($"{Ev}/planner_weights_3_0_off_1_1_1_runs.csv").Skip(1).Any(l => l.Contains(Short(grotto)) || l.Contains(Short(autumn)));
        sb.AppendLine($"weight 0 (Grotto) and disabled (Autumn) never picked over 1000 runs: {(never ? "PASS" : "FAIL")} (planner_weights_3_0_off_1_1_1_summary.csv)");
        Object.DestroyImmediate(wcopy);
        // fallback paths with a doctored fit test (the real rooms almost always fit, so force the failures)
        var allR = baseS.AllRooms(); var grove = baseS.Rooms[0].room;
        bool Real(int run, int lv, IReadOnlyList<RoomDefinition> rooms) =>
            EchoRealmRunPlanner.GraphFits(cat.Get(lv), RoomCode.FloorSeed(run, lv), Entry, Vector3.forward, null, rooms, allR);
        int okA = 0, movesA = 0, okB = 0, replB = 0, okC = 0;
        for (int k = 0; k < 200; k++)
        {
            int run = RoomCode.RunSeed(CodeAt(k));
            var a = EchoRealmRunPlanner.Build(baseS, cat.Count, run, (lv, r) => lv != 0 && Real(run, lv, r));
            if (a.PerLevel[0].Length == 0 && a.Count == a.Requested) okA++; movesA += a.FallbackMoves;
            var b = EchoRealmRunPlanner.Build(baseS, cat.Count, run, (lv, r) => !r.Contains(grove) && Real(run, lv, r));
            if (!b.PerLevel.SelectMany(x => x).Contains(grove) && b.Count == b.Requested) okB++; replB += b.Replacements;
            var c = EchoRealmRunPlanner.Build(baseS, cat.Count, run, (lv, r) => false);
            if (c.Count == 0 && c.Warnings.Count > 0) okC++;
        }
        sb.AppendLine($"level 1 never fits -> room moves to another level, count kept: {(okA == 200 ? "PASS" : "FAIL")} {okA}/200, moves {movesA}");
        sb.AppendLine($"Grove fits nowhere -> reserve room replaces it, count kept: {(okB == 200 ? "PASS" : "FAIL")} {okB}/200, replacements {replB}");
        sb.AppendLine($"nothing fits anywhere -> 0 rooms + warning, no exception: {(okC == 200 ? "PASS" : "FAIL")} {okC}/200");
        File.WriteAllText($"{Ev}/planner_edge_cases.txt", sb.ToString());
        return sb.ToString();
    });

    // ---------- legacy ----------
    static string Sha(ReliquaryGraph graph)
    {
        var layout = new StringBuilder();
        foreach (var n in graph.Nodes)
        {
            layout.Append(n.Room.name).Append('|');
            foreach (float f in new[] { n.WorldPosition.x, n.WorldPosition.y, n.WorldPosition.z, n.WorldRotation.x, n.WorldRotation.y, n.WorldRotation.z, n.WorldRotation.w })
                layout.Append(BitConverter.SingleToInt32Bits(f + 0f).ToString("X8", Inv));
            layout.AppendLine();
        }
        foreach (var e in graph.Edges)
            layout.AppendLine(FormattableString.Invariant($"{e.SourceNodeId}:{e.SourceSocketIndex}>{e.TargetNodeId}:{e.TargetSocketIndex}"));
        using var sha = System.Security.Cryptography.SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(layout.ToString())));
    }

    public static string Legacy() => Quiet(() =>
    {
        var b1 = File.ReadAllLines("Docs/Hub/EchoRealms/evidence/B1/placement_legacy_after.csv").Skip(1)
            .Select(l => l.Split(',')).ToDictionary(p => p[0] + "," + p[1], p => p[2]);
        var all = Settings.AllRooms();
        int offSame = 0, onSame = 0, n = 0;
        var rows = new StringBuilder("level,seed,b1,off,on_no_echo\n");
        for (int level = 1; level <= 3; level++)
        {
            var c = AssetDatabase.LoadAssetAtPath<FloorConfig>($"Assets/_Game/Levels/Level0{level}_FloorConfig.asset");
            for (int k = 0; k < 200; k++)
            {
                int seed = 1000 + (level - 1) * 7919 + k * 104729;
                string off = Sha(Floor(c, seed, null, null, LegacyEntry, out _));
                string on = Sha(Floor(c, seed, Array.Empty<RoomDefinition>(), all, LegacyEntry, out _));
                string want = b1[level + "," + seed];
                if (off == want) offSame++;
                if (on == want) onSame++;
                n++;
                rows.Append(level).Append(',').Append(seed).Append(',').Append(want).Append(',').Append(off).Append(',').Append(on).Append('\n');
            }
        }
        File.WriteAllText($"{Ev}/legacy_hashes.csv", rows.ToString());
        string r = $"legacy vs B1 placement_legacy_after.csv: master off {offSame}/{n} identical; planning on but no Echo on the floor {onSame}/{n} identical";
        File.WriteAllText($"{Ev}/legacy_hash_comparison.txt", r + "\n");
        return r;
    });

    public static string Baselines(string tag, int runs) => Quiet(() =>
    {
        var cat = Catalog; var s = Settings; var all = s.AllRooms();
        var rows = new StringBuilder("code,level,floor_seed,echo,hash_off,hash_on,same\n");
        int floors = 0, same = 0, echoFloors = 0, echoSame = 0, plainDiff = 0;
        for (int k = 0; k < runs; k++)
        {
            string code = CodeAt(k); int run = RoomCode.RunSeed(code);
            var plan = PlanRun(s, cat, run);
            for (int lv = 0; lv < cat.Count; lv++)
            {
                int fs = RoomCode.FloorSeed(run, lv); var c = cat.Get(lv); var forced = plan.ForLevel(lv);
                string off = Sha(Floor(c, fs, null, null, Entry, out _));
                string on = Sha(Floor(c, fs, forced, all, Entry, out _));
                bool eq = off == on; floors++; if (eq) same++;
                if (forced.Count > 0) { echoFloors++; if (eq) echoSame++; } else if (!eq) plainDiff++;
                rows.Append(code).Append(',').Append(lv + 1).Append(',').Append(fs).Append(',').Append(string.Join("+", forced.Select(Short)))
                    .Append(',').Append(off).Append(',').Append(on).Append(',').Append(eq).Append('\n');
            }
        }
        File.WriteAllText($"{Ev}/baseline_{tag}.csv", rows.ToString());
        return $"{floors} floors ({runs} runs x {cat.Count} levels): identical to planning-off {same}; floors with an Echo room {echoFloors} (identical {echoSame}); floors without Echo that changed {plainDiff} -> {Ev}/baseline_{tag}.csv";
    });

    public static string Audit(string tag, int perLevel)
    {
        var cat = Catalog; var s = Settings; var all = s.AllRooms();
        var jobs = new List<(int seed, IReadOnlyList<RoomDefinition> forced, ICollection<RoomDefinition> excluded)>[cat.Count];
        for (int i = 0; i < jobs.Length; i++) jobs[i] = new();
        Quiet(() =>
        {
            for (int k = 0; k < 5000 && jobs.Any(j => j.Count < perLevel); k++)
            {
                int run = RoomCode.RunSeed(CodeAt(k));
                var plan = PlanRun(s, cat, run);
                for (int lv = 0; lv < cat.Count; lv++)
                    if (plan.ForLevel(lv).Count > 0 && jobs[lv].Count < perLevel)
                        jobs[lv].Add((RoomCode.FloorSeed(run, lv), plan.ForLevel(lv), all));
            }
            return 0;
        });
        var configs = Enumerable.Range(0, cat.Count).Select(cat.Get).ToList();
        WorldGenAuditV9.FloorOverride = (li, k) => jobs[li][k];
        try { return WorldGenAuditV9.RunConfigs(configs, tag, jobs.Min(j => j.Count), Ev); }
        finally { WorldGenAuditV9.FloorOverride = null; }
    }

    public static string FindCode(int startK, int tries)
    {
        var cat = Catalog; var s = Settings;
        return Quiet(() =>
        {
            for (int k = startK; k < startK + tries; k++)
            {
                string code = "ECHO" + k.ToString("000", Inv);
                var plan = PlanRun(s, cat, RoomCode.RunSeed(code));
                if (plan.ForLevel(0).Count > 0 && plan.ForLevel(1).Count > 0)
                    return code + " -> " + plan.Describe();
            }
            return "none";
        });
    }

    public static string Describe(string code)
    {
        var plan = Quiet(() => PlanRun(Settings, Catalog, RoomCode.RunSeed(code)));
        return code + " -> " + plan.Describe();
    }
}
