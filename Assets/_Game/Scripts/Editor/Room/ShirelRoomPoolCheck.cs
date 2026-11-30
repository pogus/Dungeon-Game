using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class ShirelRoomPoolCheck
{
    private const string PoolPath = "Assets/_Game/Levels/Level01_FloorConfig.asset";
    private const string ReportPath = "Library/RoomStudio/ShirelPool";
    private const int Seeds = 48;

    [MenuItem("Tools/Reliquary/Rooms/Install Validated Shirel Rooms")]
    private static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Finish Play Mode before installing rooms.");
        var pool = AssetDatabase.LoadAssetAtPath<FloorConfig>(PoolPath);
        var cache = Promote("20261121000000000000000000000001", "v03", "KeepersCache", RoomTag.Vault);
        var sunwalk = Promote("20261121000000000000000000000002", "v04", "SunwalkObservatory", RoomTag.Traversal);
        var floodgate = Promote("20261121000000000000000000000003", "v02", "FloodgateCourt", RoomTag.Bridge);
        var validated = new List<RoomDefinition> { cache, sunwalk, floodgate };
        AddPassed(4, "SealwrightsWorkshop", RoomTag.Puzzle);
        AddPassed(5, "WatchersPassage", RoomTag.Hazard);
        AddPassed(6, "KeepersAscent", RoomTag.Traversal);
        AddPassed(7, "OfferingBalance", RoomTag.Puzzle);
        AddPassed(8, "RootboundGate", RoomTag.Corridor);
        AddPassed(9, "EchoAlcove", RoomTag.Puzzle);
        AddPassed(10, "SplitArchive", RoomTag.Puzzle);
        var candidate = UnityEngine.Object.Instantiate(pool);
        try
        {
            var existingEntries = pool.RoomPool;
            var proposed = existingEntries.Concat(validated.Where(room => !existingEntries.Contains(room))).ToArray();
            var serialized = new SerializedObject(candidate);
            var rooms = serialized.FindProperty("roomPool");
            rooms.arraySize = proposed.Length;
            for (int i = 0; i < proposed.Length; i++) rooms.GetArrayElementAtIndex(i).objectReferenceValue = proposed[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var baseline = Check(pool, "baseline");
            var proposedIssues = Check(candidate, "proposed");
            if (proposedIssues > baseline)
                throw new InvalidOperationException($"Proposed pool has {proposedIssues} failing floors, baseline has {baseline}.");
            CheckUsage(candidate, validated);
            foreach (var room in validated) RoomStudioTools.AddToPool(room, pool);
            if (!pool.RoomPool.SequenceEqual(proposed))
                throw new InvalidOperationException("The active pool differs from the audited proposed pool.");
            File.WriteAllText(Path.Combine(ReportPath, "installed.txt"),
                $"Verified one entry each for {string.Join(", ", validated.Select(room => room.RoomName))} in {PoolPath}.\n" +
                $"Pool count {pool.RoomPool.Length}. Baseline failures {baseline}/{Seeds}. Proposed failures {proposedIssues}/{Seeds}.\n");
        }
        finally { UnityEngine.Object.DestroyImmediate(candidate); }
        void AddPassed(int roomNumber, string slug, RoomTag tag)
        {
            string jobId = "20261121" + roomNumber.ToString("D24");
            string folder = Path.Combine(RoomStudioTools.Jobs, jobId);
            string jobPath = Path.Combine(folder, "job.json");
            if (!File.Exists(jobPath)) return;
            var job = JsonUtility.FromJson<RoomStudioWindow.Job>(File.ReadAllText(jobPath));
            foreach (var tested in job.candidates.Reverse())
            {
                string report = Path.Combine(folder, tested.version + "-route-check.txt");
                if (!tested.passed || !File.Exists(report) ||
                    !File.ReadLines(report).Any(line => line.StartsWith("PASS ", StringComparison.Ordinal))) continue;
                validated.Add(Promote(jobId, tested.version, slug, tag));
                break;
            }
        }
    }

    private static int Check(FloorConfig config, string tag)
    {
        WorldGenAuditV9.RunConfigs(new[] { config }, tag, Seeds, ReportPath);
        return File.ReadLines(Path.Combine(ReportPath, "floors_" + tag + ".csv")).Skip(1)
            .Select(line => line.Split(',')).Count(row => row[4] != "True" || row[5] != "True" ||
                row[6] != "0" || row[7] != "0" || row[11] != "0" || row[12] != "0");
    }

    private static void CheckUsage(FloorConfig proposed, IReadOnlyList<RoomDefinition> validated)
    {
        var seedsByRoom = validated.ToDictionary(room => room, _ => new List<int>());
        bool logging = Debug.unityLogger.logEnabled;
        try
        {
            Debug.unityLogger.logEnabled = false;
            for (int i = 0; i < Seeds; i++)
            {
                int seed = 1000 + i * 104729;
                var graph = GraphGenerator.Generate(proposed, new Vector3(0, -5000, 0), Vector3.forward, null, seed);
                foreach (var room in validated)
                    if (graph.Nodes.Any(node => node.Room == room)) seedsByRoom[room].Add(seed);
            }
        }
        finally { Debug.unityLogger.logEnabled = logging; }
        File.WriteAllLines(Path.Combine(ReportPath, "coverage.txt"),
            seedsByRoom.Select(entry => entry.Key.RoomName + " seeds: " + string.Join(", ", entry.Value)));
        var missing = seedsByRoom.Where(pair => pair.Value.Count == 0).Select(pair => pair.Key.RoomName).ToArray();
        if (missing.Length > 0) throw new InvalidOperationException("The tested seeds never selected " + string.Join(", ", missing));
    }

    private static RoomDefinition Promote(string job, string version, string slug, RoomTag tag)
    {
        string draft = RoomStudioTools.CandidateFolder(job, version);
        string prefab = "Assets/_Game/Rooms/" + slug + "_Room.prefab";
        string definition = "Assets/_Game/Rooms/Definitions/" + slug + "_Room_Def.asset";
        var source = AssetDatabase.LoadAssetAtPath<RoomDefinition>(draft + "/Definitions/Studio_Room_Def.asset");
        if (!source || !source.RoomPrefab) throw new InvalidOperationException("Missing verified draft " + draft);
        var existing = AssetDatabase.LoadAssetAtPath<RoomDefinition>(definition);
        if (existing)
        {
            if (existing.RoomName != source.RoomName || AssetDatabase.GetAssetPath(existing.RoomPrefab) != prefab)
                throw new InvalidOperationException("Existing definition does not match " + definition);
            return existing;
        }
        if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source.RoomPrefab), prefab))
            throw new IOException("Could not copy room prefab to " + prefab);
        var final = UnityEngine.Object.Instantiate(source);
        final.name = Path.GetFileNameWithoutExtension(definition);
        var fields = new SerializedObject(final);
        fields.FindProperty("roomPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
        var tags = fields.FindProperty("roomTags");
        tags.arraySize = 1;
        tags.GetArrayElementAtIndex(0).enumValueIndex = (int)tag;
        fields.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(final, definition);
        AssetDatabase.SaveAssetIfDirty(final);
        return final;
    }
}
