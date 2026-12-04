using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Shirel.EchoRealms.Integration
{
    /// B6 placement study for the Forgotten Grove. Everything is memory-only or lives under the Echo test area
    /// (Rooms/StudioDrafts/EchoIntegration): the live pools, LevelCatalog and Level0N configs are only read.
    ///
    /// Why it rarely places: GraphGenerator walks the pool in a weighted shuffle and takes the FIRST room that fits.
    /// So at every connection the grove needs (a) to fit there (80 x 80 m footprint against everything placed before)
    /// and (b) to come before every other fitting room in the shuffle. Study() measures both per connection slot.
    public static class EchoGrovePlacement
    {
        public const string Draft = "Assets/_Game/Rooms/StudioDrafts/EchoIntegration";
        public const string Evidence = "Docs/Hub/EchoRealms/evidence/B6/placement";
        public const string TestDef = Draft + "/B6_Grove_Def.asset";
        public const string TestConfig = Draft + "/B6_Level01_Grove_FloorConfig.asset";
        static readonly Vector3 Entry = new Vector3(0, -5000, 0);
        const float TouchEpsilon = 0.01f; // GraphGenerator.TouchEpsilon

        static string GroveDefPath(string version) =>
            $"Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/{version}/Definitions/Studio_Room_Def.asset";

        public static int SeedAt(int k) => 1000 + k * 104729; // SeedAudit / EchoPlacementSweep level-1 series

        /// Level01 copy (memory) with `grove` appended to the stock pool.
        public static FloorConfig MixedConfig(RoomDefinition grove, string name)
        {
            var level1 = AssetDatabase.LoadAssetAtPath<FloorConfig>("Assets/_Game/Levels/Level01_FloorConfig.asset");
            var mixed = Object.Instantiate(level1);
            mixed.name = name;
            var so = new SerializedObject(mixed);
            var pool = so.FindProperty("roomPool");
            pool.arraySize++;
            pool.GetArrayElementAtIndex(pool.arraySize - 1).objectReferenceValue = grove;
            so.ApplyModifiedPropertiesWithoutUndo();
            return mixed;
        }

        /// Copy of the grove definition with another spawn weight (memory only unless saved by MakeTestAssets).
        public static RoomDefinition WeightedCopy(RoomDefinition grove, float weight)
        {
            var copy = Object.Instantiate(grove);
            copy.name = grove.name; // same room name in logs
            var so = new SerializedObject(copy);
            so.FindProperty("spawnWeight").floatValue = weight;
            so.ApplyModifiedPropertiesWithoutUndo();
            return copy;
        }

        static Bounds WorldBounds(RoomDefinition room, Vector3 pos, Quaternion rot)
        {
            Bounds local = GraphGenerator.LocalFootprint(room);
            Vector3 e = Vector3.Max(local.extents - Vector3.one * TouchEpsilon, Vector3.one * .05f);
            Vector3 c = pos + rot * local.center;
            Vector3 ax = rot * new Vector3(e.x, 0, 0), az = rot * new Vector3(0, 0, e.z);
            return new Bounds(c, 2 * new Vector3(Mathf.Abs(ax.x) + Mathf.Abs(az.x), e.y, Mathf.Abs(ax.z) + Mathf.Abs(az.z)));
        }

        /// Could `room` be placed at this connection (any walkable entry socket), against `placed` (parent may touch)?
        static bool Fits(RoomDefinition room, SocketData[] sockets, Vector3 pos, Vector3 fwd, List<(int id, Bounds b)> placed, int parent, float gap)
        {
            foreach (var s in sockets)
            {
                if (!GraphGenerator.IsWalkable(s)) continue;
                float from = Mathf.Atan2(s.LocalForward.x, s.LocalForward.z) * Mathf.Rad2Deg;
                float to = Mathf.Atan2(-fwd.x, -fwd.z) * Mathf.Rad2Deg;
                var rot = Quaternion.Euler(0, Mathf.DeltaAngle(from, to), 0);
                var b = WorldBounds(room, pos - rot * s.LocalPosition, rot);
                bool hit = false;
                foreach (var (id, other0) in placed)
                {
                    var other = other0;
                    if (id != parent && gap > 0) other.Expand(gap * 2);
                    if (b.Intersects(other)) { hit = true; break; }
                }
                if (!hit) return true;
            }
            return false;
        }

        /// Per seed: grove placed?, connection slots tried (one per edge), slots where the grove would have fitted.
        public static string Study(string version, int seeds, string tag, float weight)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "stop Play first";
            var baseDef = AssetDatabase.LoadAssetAtPath<RoomDefinition>(GroveDefPath(version));
            var grove = weight > 0 ? WeightedCopy(baseDef, weight) : baseDef;
            var cfg = MixedConfig(grove, $"B6_{tag} (memory only)");
            var groveSockets = SocketData.ExtractFromPrefab(grove.RoomPrefab);
            float poolWeight = cfg.RoomPool.Where(r => r).Sum(r => Mathf.Max(.01f, r.SpawnWeight));
            var rows = new StringBuilder("seed,rooms,grove,slots,fit_slots,main_slots,main_fit\n");
            int placedFloors = 0, slots = 0, fit = 0, mainSlots = 0, mainFit = 0, floorsWithFit = 0;
            bool log = Debug.unityLogger.logEnabled;
            try
            {
                Debug.unityLogger.logEnabled = false;
                Directory.CreateDirectory(Evidence);
                for (int k = 0; k < seeds; k++)
                {
                    int seed = SeedAt(k);
                    var g = GraphGenerator.Generate(cfg, Entry, Vector3.forward, null, seed);
                    int n = g.Nodes.Count(x => x.Room == grove);
                    if (n > 0) placedFloors++;
                    var boundsById = g.Nodes.ToDictionary(x => x.Id, x => WorldBounds(x.Room, x.WorldPosition, x.WorldRotation));
                    var mainIds = new HashSet<int>();
                    int end = g.Nodes.FirstOrDefault(x => x.Room == cfg.EndRoom)?.Id ?? -1;
                    for (int node = end; node > 0; node = g.Edges.First(e => e.TargetNodeId == node).SourceNodeId) mainIds.Add(node);
                    int s = 0, f = 0, ms = 0, mf = 0;
                    foreach (var e in g.Edges)
                    {
                        var src = g.Nodes.First(x => x.Id == e.SourceNodeId);
                        var tgt = g.Nodes.First(x => x.Id == e.TargetNodeId);
                        if (tgt.Room == cfg.EndRoom || tgt.Room == grove) continue; // fixed end room / grove itself
                        var sock = src.Sockets[e.SourceSocketIndex];
                        var pos = src.WorldPosition + src.WorldRotation * sock.LocalPosition;
                        var fwd = src.WorldRotation * sock.LocalForward;
                        var before = g.Nodes.Where(x => x.Id < tgt.Id).Select(x => (x.Id, boundsById[x.Id])).ToList();
                        bool ok = Fits(grove, groveSockets, pos, fwd, before, src.Id, cfg.OverlapMargin);
                        s++; if (ok) f++;
                        if (mainIds.Contains(tgt.Id)) { ms++; if (ok) mf++; }
                    }
                    slots += s; fit += f; mainSlots += ms; mainFit += mf; if (f > 0) floorsWithFit++;
                    rows.AppendLine($"{seed},{g.Nodes.Count},{n},{s},{f},{ms},{mf}");
                }
                File.WriteAllText($"{Evidence}/study_{tag}.csv", rows.ToString());
            }
            finally
            {
                Debug.unityLogger.logEnabled = log;
                Object.DestroyImmediate(cfg);
                if (grove != baseDef) Object.DestroyImmediate(grove);
            }
            var fp = GraphGenerator.LocalFootprint(baseDef);
            return $"{tag}: grove weight {grove.SpawnWeight:0.##} of pool {poolWeight:0.##} ({cfg.RoomPool.Length} rooms); placed on {placedFloors}/{seeds}; " +
                   $"slots {slots} ({slots / (float)seeds:0.0}/floor), grove fits {fit} ({100f * fit / Mathf.Max(1, slots):0}%), main-path slots {mainSlots} fit {mainFit}; " +
                   $"floors with >=1 fitting slot {floorsWithFit}/{seeds}; footprint {fp.size} centre {fp.center}; sockets {groveSockets.Length} " +
                   string.Join(" ", groveSockets.Select(x => $"[{x.LocalPosition} fwd {x.LocalForward}]"));
        }

        /// Saves the Echo test pool: a grove definition copy with `weight` and a Level01 copy whose pool holds it.
        /// Both live only under Rooms/StudioDrafts/EchoIntegration; nothing references them from a live pool or the catalog.
        public static string MakeTestAssets(string version, float weight)
        {
            if (!AssetDatabase.IsValidFolder(Draft)) AssetDatabase.CreateFolder("Assets/_Game/Rooms/StudioDrafts", "EchoIntegration");
            var baseDef = AssetDatabase.LoadAssetAtPath<RoomDefinition>(GroveDefPath(version));
            var def = WeightedCopy(baseDef, weight);
            def.name = "B6_Grove_Def";
            AssetDatabase.DeleteAsset(TestDef);
            AssetDatabase.CreateAsset(def, TestDef);
            var cfg = MixedConfig(def, "B6_Level01_Grove_FloorConfig");
            AssetDatabase.DeleteAsset(TestConfig);
            AssetDatabase.CreateAsset(cfg, TestConfig);
            AssetDatabase.SaveAssets();
            return $"saved {TestDef} (weight {weight}) and {TestConfig} ({cfg.RoomPool.Length} rooms)";
        }

        /// V9 floor audit (overlap, sockets, wall holes, reachability) over the saved test config.
        public static string AuditTestConfig(int seeds) =>
            WorldGenAuditV9.RunConfigs(new[] { AssetDatabase.LoadAssetAtPath<FloorConfig>(TestConfig) }, "b6_test_pool", seeds, Evidence);

        /// Legacy SHA-256 layout hashes (B1 EchoPlacementSweep, stock Level01-03, 600 floors) compared with the B1 baseline.
        public static string LegacyHashes()
        {
            EchoPlacementSweep.Run("b6_legacy", 0, false); // writes evidence/B1/placement_b6_legacy.csv
            string b1 = EchoPlacementSweep.Evidence;
            Directory.CreateDirectory(Evidence);
            string now = $"{Evidence}/placement_b6_legacy.csv";
            File.Copy($"{b1}/placement_b6_legacy.csv", now, true);
            File.Delete($"{b1}/placement_b6_legacy.csv");
            static Dictionary<string, string> Read(string p) => File.ReadAllLines(p).Skip(1).Where(l => l.Length > 0)
                .Select(l => l.Split(',')).ToDictionary(c => c[0] + "," + c[1], c => c[2]);
            var a = Read($"{b1}/placement_legacy_after.csv");
            var b = Read(now);
            int same = a.Count(kv => b.TryGetValue(kv.Key, out var h) && h == kv.Value);
            var diff = a.Where(kv => !b.TryGetValue(kv.Key, out var h) || h != kv.Value).Select(kv => kv.Key).Take(10);
            string s = $"legacy SHA-256: {same}/{a.Count} identical to B1 placement_legacy_after.csv; first diffs: {string.Join(" ", diff)}";
            File.WriteAllText($"{Evidence}/legacy_hash_comparison.txt", s + "\n");
            return s;
        }

        /// Placement of the SAVED test config over `seeds` seeds (the B6 after-rate) plus first seeds with the grove.
        public static string TestConfigRate(int seeds)
        {
            var cfg = AssetDatabase.LoadAssetAtPath<FloorConfig>(TestConfig);
            var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(TestDef);
            var rows = new StringBuilder("seed,rooms,grove,grove_on_main\n");
            int placed = 0; var first = new List<int>();
            bool log = Debug.unityLogger.logEnabled;
            try
            {
                Debug.unityLogger.logEnabled = false;
                for (int k = 0; k < seeds; k++)
                {
                    int seed = SeedAt(k);
                    var g = GraphGenerator.Generate(cfg, Entry, Vector3.forward, null, seed);
                    int end = g.Nodes.FirstOrDefault(x => x.Room == cfg.EndRoom)?.Id ?? -1;
                    var main = new HashSet<int>();
                    for (int node = end; node > 0; node = g.Edges.First(e => e.TargetNodeId == node).SourceNodeId) main.Add(node);
                    var gn = g.Nodes.Where(x => x.Room == def).ToList();
                    if (gn.Count > 0) { placed++; if (first.Count < 8) first.Add(seed); }
                    rows.AppendLine($"{seed},{g.Nodes.Count},{gn.Count},{gn.Count(x => main.Contains(x.Id))}");
                }
            }
            finally { Debug.unityLogger.logEnabled = log; }
            Directory.CreateDirectory(Evidence);
            File.WriteAllText($"{Evidence}/test_config_rate.csv", rows.ToString());
            return $"test config: grove on {placed}/{seeds}; first seeds {string.Join(",", first)}";
        }
    }
}
