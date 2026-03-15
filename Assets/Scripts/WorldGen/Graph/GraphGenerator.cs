using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates a ReliquaryGraph by building a main path of connected rooms,
/// then optionally adding branches at rooms with unused sockets.
/// Handles spatial placement, overlap avoidance, and weighted room selection.
/// </summary>
public static class GraphGenerator
{
    private const int MaxRoomPickAttempts = 30;

    // Touching walls need a tiny tolerance so Bounds.Intersects doesn't flag them.
    // Added on top of the overlap margin to form the total bounds inset.
    // Max undetected overlap at non-connection walls = 2 * epsilon (0.1 units = invisible).
    private const float TouchEpsilon = 0.05f;

    /// <summary>
    /// Generates a complete floor graph starting from an entry point.
    /// </summary>
    /// <param name="config">Floor configuration with room pool and generation parameters.</param>
    /// <param name="entryPosition">World-space position where the first room connects.</param>
    /// <param name="entryForward">World-space direction pointing into the dungeon from the entry.</param>
    /// <param name="exclusionZones">Pre-existing bounds that rooms cannot overlap (e.g. lobby area).</param>
    /// <returns>A fully placed ReliquaryGraph ready for instantiation.</returns>
    public static ReliquaryGraph Generate(FloorConfig config, Vector3 entryPosition, Vector3 entryForward,
        List<Bounds> exclusionZones = null)
    {
        if (config.RoomPool == null || config.RoomPool.Length == 0)
        {
            Debug.LogError("[GraphGenerator] FloorConfig has no rooms in the pool.");
            return new ReliquaryGraph();
        }

        int seed = config.Seed != 0 ? config.Seed : Random.Range(1, int.MaxValue);
        System.Random rng = new System.Random(seed);
        ReliquaryGraph graph = new ReliquaryGraph();
        List<Bounds> placedBounds = new List<Bounds>();

        // Pre-seed with exclusion zones (lobby, existing structures, etc.)
        if (exclusionZones != null)
        {
            placedBounds.AddRange(exclusionZones);
            Debug.Log($"[GraphGenerator] Added {exclusionZones.Count} exclusion zone(s).");
        }

        BuildMainPath(graph, config, entryPosition, entryForward, rng, placedBounds);
        BuildBranches(graph, config, rng, placedBounds);

        Debug.Log($"[GraphGenerator] Floor generated: {graph.Nodes.Count} rooms, " +
                  $"{graph.Edges.Count} connections (seed: {seed})");

        return graph;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // MAIN PATH
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildMainPath(ReliquaryGraph graph, FloorConfig config,
        Vector3 entryPos, Vector3 entryFwd, System.Random rng, List<Bounds> placedBounds)
    {
        Vector3 connectionPos = entryPos;
        Vector3 connectionFwd = entryFwd;
        int prevNodeId = -1;
        int prevExitSocketIdx = -1;

        for (int i = 0; i < config.MainPathLength; i++)
        {
            bool isLastRoom = (i == config.MainPathLength - 1);

            PlacementResult result = TryPlaceAnyRoom(
                config.RoomPool, connectionPos, connectionFwd,
                placedBounds, config.OverlapMargin, rng, isLastRoom);

            if (!result.Success)
            {
                Debug.LogWarning($"[GraphGenerator] Main path stopped at room {i}/{config.MainPathLength}. " +
                                 "Could not place any room without overlap.");
                break;
            }

            SocketData[] sockets = SocketData.ExtractFromPrefab(result.Room.RoomPrefab);
            GraphNode node = graph.AddNode(result.Room, result.WorldPosition, result.WorldRotation, sockets);

            placedBounds.Add(result.Bounds);

            Debug.Log($"[GraphGenerator] Placed room {i}: '{result.Room.RoomName}' at {result.WorldPosition} " +
                      $"(entry socket: {result.EntrySocketIndex}, exit socket: {result.ExitSocketIndex})");

            // Connect to previous room
            if (prevNodeId >= 0)
            {
                graph.AddEdge(prevNodeId, prevExitSocketIdx, node.Id, result.EntrySocketIndex);
            }

            // Prepare connection point for next room
            if (!isLastRoom && result.ExitSocketIndex >= 0)
            {
                connectionPos = result.WorldPosition + result.WorldRotation * sockets[result.ExitSocketIndex].LocalPosition;
                connectionFwd = result.WorldRotation * sockets[result.ExitSocketIndex].LocalForward;
                prevNodeId = node.Id;
                prevExitSocketIdx = result.ExitSocketIndex;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // BRANCHES
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildBranches(ReliquaryGraph graph, FloorConfig config,
        System.Random rng, List<Bounds> placedBounds)
    {
        int mainPathCount = graph.Nodes.Count;

        for (int i = 0; i < mainPathCount; i++)
        {
            GraphNode node = graph.Nodes[i];

            // Check if this node has unused sockets and passes the branch chance
            List<int> unusedSockets = GetUnusedSocketIndices(node);
            if (unusedSockets.Count == 0) continue;
            if (rng.NextDouble() > config.BranchChance) continue;

            // Pick a random unused socket to branch from
            int branchSocketIdx = unusedSockets[rng.Next(unusedSockets.Count)];
            SocketData branchSocket = node.Sockets[branchSocketIdx];

            Vector3 connectionPos = node.WorldPosition + node.WorldRotation * branchSocket.LocalPosition;
            Vector3 connectionFwd = node.WorldRotation * branchSocket.LocalForward;

            int prevBranchNodeId = node.Id;
            int prevBranchExitIdx = branchSocketIdx;

            int branchLength = rng.Next(1, config.MaxBranchLength + 1);

            for (int b = 0; b < branchLength; b++)
            {
                bool isLastInBranch = (b == branchLength - 1);

                PlacementResult result = TryPlaceAnyRoom(
                    config.RoomPool, connectionPos, connectionFwd,
                    placedBounds, config.OverlapMargin, rng, isLastInBranch);

                if (!result.Success) break;

                SocketData[] sockets = SocketData.ExtractFromPrefab(result.Room.RoomPrefab);
                GraphNode branchNode = graph.AddNode(result.Room, result.WorldPosition, result.WorldRotation, sockets);
                placedBounds.Add(result.Bounds);

                graph.AddEdge(prevBranchNodeId, prevBranchExitIdx, branchNode.Id, result.EntrySocketIndex);

                if (isLastInBranch || result.ExitSocketIndex < 0) break;

                connectionPos = result.WorldPosition + result.WorldRotation * sockets[result.ExitSocketIndex].LocalPosition;
                connectionFwd = result.WorldRotation * sockets[result.ExitSocketIndex].LocalForward;
                prevBranchNodeId = branchNode.Id;
                prevBranchExitIdx = result.ExitSocketIndex;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PLACEMENT
    // ─────────────────────────────────────────────────────────────────────────

    private struct PlacementResult
    {
        public bool Success;
        public RoomDefinition Room;
        public Vector3 WorldPosition;
        public Quaternion WorldRotation;
        public Bounds Bounds;
        public int EntrySocketIndex;
        public int ExitSocketIndex;
    }

    /// <summary>
    /// Tries rooms from the pool using weighted random selection until one can be placed.
    /// </summary>
    private static PlacementResult TryPlaceAnyRoom(RoomDefinition[] pool,
        Vector3 connectionPos, Vector3 connectionFwd,
        List<Bounds> placedBounds, float overlapMargin,
        System.Random rng, bool isTerminal)
    {
        // Build weighted selection order
        int[] roomOrder = WeightedShuffledIndices(pool, rng);
        int attempts = Mathf.Min(roomOrder.Length, MaxRoomPickAttempts);

        for (int r = 0; r < attempts; r++)
        {
            RoomDefinition room = pool[roomOrder[r]];
            if (room == null || room.RoomPrefab == null) continue;

            SocketData[] sockets = SocketData.ExtractFromPrefab(room.RoomPrefab);
            if (sockets.Length == 0) continue;

            // Non-terminal rooms need at least 2 sockets (entry + exit)
            if (!isTerminal && sockets.Length < 2) continue;

            PlacementResult result = TryPlaceRoom(
                room, sockets, connectionPos, connectionFwd,
                placedBounds, overlapMargin, rng, isTerminal);

            if (result.Success) return result;
        }

        return new PlacementResult { Success = false };
    }

    /// <summary>
    /// Tries to place a specific room by testing each socket as a potential entry point.
    /// </summary>
    private static PlacementResult TryPlaceRoom(RoomDefinition room, SocketData[] sockets,
        Vector3 connectionPos, Vector3 connectionFwd,
        List<Bounds> placedBounds, float overlapMargin,
        System.Random rng, bool isTerminal)
    {
        int[] socketOrder = ShuffledIndices(sockets.Length, rng);

        foreach (int entryIdx in socketOrder)
        {
            SocketData entrySocket = sockets[entryIdx];

            // Compute Y-axis-only rotation so the entry socket faces opposite to the connection direction.
            // Rooms always stay upright — no flipping on X or Z axes.
            Quaternion roomRot = ComputeYAxisRotation(entrySocket.LocalForward, -connectionFwd);

            // Compute room position so the entry socket's world position matches the connection point.
            Vector3 rotatedSocketPos = roomRot * entrySocket.LocalPosition;
            Vector3 roomPos = connectionPos - rotatedSocketPos;

            // Check bounding box overlap against all placed rooms.
            // Bounds are inset so rooms sharing a wall don't trigger false positives.
            Bounds bounds = ComputeWorldBounds(room, roomPos, roomRot, overlapMargin);
            if (HasOverlap(bounds, placedBounds)) continue;

            // Find an exit socket (different from entry) for chaining to the next room
            int exitIdx = -1;
            if (!isTerminal)
            {
                exitIdx = PickExitSocket(sockets, entryIdx, rng);
                if (exitIdx < 0) continue; // Room has no other socket, can't chain
            }

            return new PlacementResult
            {
                Success = true,
                Room = room,
                WorldPosition = roomPos,
                WorldRotation = roomRot,
                Bounds = bounds,
                EntrySocketIndex = entryIdx,
                ExitSocketIndex = exitIdx
            };
        }

        return new PlacementResult { Success = false };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // HELPERS
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Picks a random unused socket that differs from the entry socket.</summary>
    private static int PickExitSocket(SocketData[] sockets, int entryIndex, System.Random rng)
    {
        List<int> candidates = new List<int>();
        for (int i = 0; i < sockets.Length; i++)
        {
            if (i != entryIndex) candidates.Add(i);
        }

        if (candidates.Count == 0) return -1;
        return candidates[rng.Next(candidates.Count)];
    }

    /// <summary>Returns indices of sockets not yet used by any edge.</summary>
    private static List<int> GetUnusedSocketIndices(GraphNode node)
    {
        List<int> unused = new List<int>();
        for (int i = 0; i < node.Sockets.Length; i++)
        {
            if (!node.IsSocketUsed(i)) unused.Add(i);
        }
        return unused;
    }

    /// <summary>
    /// Computes axis-aligned world-space bounding box for a room.
    /// Bounds are inset by (margin + epsilon) so that rooms sharing a wall at their
    /// connection point don't trigger false overlap. The epsilon is tiny (0.05) so
    /// the maximum undetected overlap at non-connection walls is only 0.1 units.
    /// </summary>
    private static Bounds ComputeWorldBounds(RoomDefinition room, Vector3 worldPos,
        Quaternion worldRot, float margin)
    {
        // Room origin is at floor center. Bounding box center is offset upward by half height.
        Vector3 localCenter = new Vector3(0f, room.RoomHeight / 2f, 0f);
        Vector3 worldCenter = worldPos + worldRot * localCenter;

        // Inset = margin + epsilon ensures:
        // - Connected rooms touching at walls: bounds gap = 2*epsilon > 0 (no false positive)
        // - Non-connected rooms: max undetected overlap = 2*epsilon = 0.1 units (invisible)
        float inset = margin + TouchEpsilon;
        float halfX = Mathf.Max(0.5f, room.RoomWidth / 2f - inset);
        float halfY = room.RoomHeight / 2f;
        float halfZ = Mathf.Max(0.5f, room.RoomDepth / 2f - inset);

        Vector3 halfExtents = new Vector3(halfX, halfY, halfZ);

        // For axis-aligned bounds with Y-axis-only rotation, transform X and Z axes.
        Vector3 axisX = worldRot * new Vector3(halfExtents.x, 0f, 0f);
        Vector3 axisZ = worldRot * new Vector3(0f, 0f, halfExtents.z);

        Vector3 aabbHalfExtents = new Vector3(
            Mathf.Abs(axisX.x) + Mathf.Abs(axisZ.x),
            halfExtents.y,
            Mathf.Abs(axisX.z) + Mathf.Abs(axisZ.z)
        );

        return new Bounds(worldCenter, aabbHalfExtents * 2f);
    }

    /// <summary>Returns true if the given bounds overlaps any existing bounds.</summary>
    private static bool HasOverlap(Bounds newBounds, List<Bounds> existing)
    {
        for (int i = 0; i < existing.Count; i++)
        {
            if (newBounds.Intersects(existing[i])) return true;
        }
        return false;
    }

    /// <summary>
    /// Computes a Y-axis-only rotation that aligns the 'from' direction to the 'to' direction
    /// when projected onto the XZ plane. Rooms always stay upright.
    /// </summary>
    private static Quaternion ComputeYAxisRotation(Vector3 from, Vector3 to)
    {
        float fromAngle = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
        float toAngle = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float deltaAngle = Mathf.DeltaAngle(fromAngle, toAngle);

        return Quaternion.Euler(0f, deltaAngle, 0f);
    }

    /// <summary>
    /// Creates an index array ordered by weighted random selection.
    /// Rooms with higher SpawnWeight appear earlier in the result.
    /// </summary>
    private static int[] WeightedShuffledIndices(RoomDefinition[] pool, System.Random rng)
    {
        int count = pool.Length;
        int[] result = new int[count];

        // Build a list of (index, weight) pairs
        float[] weights = new float[count];
        float totalWeight = 0f;

        for (int i = 0; i < count; i++)
        {
            float w = (pool[i] != null) ? Mathf.Max(0.01f, pool[i].SpawnWeight) : 0.01f;
            weights[i] = w;
            totalWeight += w;
        }

        // Weighted shuffle: repeatedly pick from remaining items proportional to weight
        bool[] picked = new bool[count];
        for (int slot = 0; slot < count; slot++)
        {
            float roll = (float)(rng.NextDouble() * totalWeight);
            float cumulative = 0f;
            int chosen = 0;

            for (int i = 0; i < count; i++)
            {
                if (picked[i]) continue;
                cumulative += weights[i];
                if (roll <= cumulative)
                {
                    chosen = i;
                    break;
                }
                chosen = i; // fallback to last unpicked
            }

            result[slot] = chosen;
            picked[chosen] = true;
            totalWeight -= weights[chosen];

            // Prevent floating point drift causing totalWeight to go negative
            if (totalWeight < 0f) totalWeight = 0f;
        }

        return result;
    }

    /// <summary>Creates a shuffled array of indices [0..count-1] using Fisher-Yates.</summary>
    private static int[] ShuffledIndices(int count, System.Random rng)
    {
        int[] indices = new int[count];
        for (int i = 0; i < count; i++) indices[i] = i;

        for (int i = count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (indices[i], indices[j]) = (indices[j], indices[i]);
        }

        return indices;
    }
}
