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

    // Room footprints come from the prefab geometry (every wall, post and lintel sits INSIDE the room boundary; the
    // boundary = the plane of the sockets). Two connected rooms touch exactly on that plane, so the footprints are
    // inset by this tiny tolerance only, which keeps Bounds.Intersects from flagging a shared door plane.
    private const float TouchEpsilon = 0.01f;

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
        // Seed 0 in the config used to roll UnityEngine.Random here, which gave every client of a networked game a
        // different dungeon. A random roll is still the editor default, but networked callers pass a shared seed
        // through the overload below.
        int seed = config.Seed != 0 ? config.Seed : Random.Range(1, int.MaxValue);
        return Generate(config, entryPosition, entryForward, exclusionZones, seed);
    }

    /// <summary>Max derived seeds tried when the fixed end room does not fit at the end of the main path.</summary>
    public const int MaxEndRoomAttempts = 8;

    /// <summary>
    /// Deterministic generation: the same config + seed + entry pose gives the same graph on every machine.
    /// With a fixed start room it is placed first (its socket at the entry point, body behind it); with a fixed end
    /// room it closes the main path. If the end room cannot be placed, the floor is regenerated from derived seeds
    /// (seed, seed+1 ... capped at <see cref="MaxEndRoomAttempts"/>); the last attempt is returned with a warning.
    /// </summary>
    public static ReliquaryGraph Generate(FloorConfig config, Vector3 entryPosition, Vector3 entryForward,
        List<Bounds> exclusionZones, int seed)
        => Generate(config, entryPosition, entryForward, exclusionZones, seed, null, null, out _);

    /// <summary>
    /// Same as the overload above, plus run-level extras (Echo Realms, see EchoRealmRunPlanner):
    /// <paramref name="forcedRooms"/> must each be placed once on this floor: tried first on the main path from a
    /// seed-derived index, then on the unused sockets of main-path rooms; derived seeds are retried (capped) until every
    /// forced room and the end room are placed. <paramref name="excludedRooms"/> are never picked from the pool.
    /// With both null (or empty) this is exactly the old generation: no extra rng is consumed.
    /// </summary>
    public static ReliquaryGraph Generate(FloorConfig config, Vector3 entryPosition, Vector3 entryForward,
        List<Bounds> exclusionZones, int seed, IReadOnlyList<RoomDefinition> forcedRooms,
        ICollection<RoomDefinition> excludedRooms, out bool allForcedPlaced)
    {
        allForcedPlaced = forcedRooms == null || forcedRooms.Count == 0;
        if (config.RoomPool == null || config.RoomPool.Length == 0)
        {
            Debug.LogError("[GraphGenerator] FloorConfig has no rooms in the pool.");
            return new ReliquaryGraph();
        }

        bool hasForced = forcedRooms != null && forcedRooms.Count > 0;
        excludedPool = excludedRooms != null && excludedRooms.Count > 0 ? excludedRooms : null;
        try
        {
            int attempts = config.EndRoom != null || hasForced ? MaxEndRoomAttempts : 1;
            ReliquaryGraph graph = null;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                int s = unchecked(seed + attempt);
                forcedPending.Clear();
                if (hasForced)
                    foreach (var f in forcedRooms) if (f != null && f.RoomPrefab != null && !forcedPending.Contains(f)) forcedPending.Add(f);
                graph = GenerateOnce(config, entryPosition, entryForward, exclusionZones, s, out bool endPlaced);
                bool forcedOk = forcedPending.Count == 0;
                if ((config.EndRoom == null || endPlaced) && forcedOk)
                {
                    allForcedPlaced = true;
                    Debug.Log($"[GraphGenerator] Floor generated: {graph.Nodes.Count} rooms, " +
                              $"{graph.Edges.Count} connections (seed: {seed}, attempt {attempt})");
                    return graph;
                }
            }

            allForcedPlaced = forcedPending.Count == 0;
            if (!allForcedPlaced)
                Debug.LogWarning($"[GraphGenerator] {forcedPending.Count} forced room(s) could not be placed after " +
                                 $"{attempts} attempts (seed {seed}).");
            else
                Debug.LogWarning($"[GraphGenerator] End room '{config.EndRoom.RoomName}' could not be placed after " +
                                 $"{attempts} attempts (seed {seed}). The floor has no end room.");
            return graph;
        }
        finally
        {
            forcedPending.Clear();
            excludedPool = null;
        }
    }

    // Run-level extras for the generation in progress (main thread only; reset by Generate).
    private static readonly List<RoomDefinition> forcedPending = new List<RoomDefinition>();
    private static ICollection<RoomDefinition> excludedPool;
    private static int forcedStartIndex;

    /// <summary>
    /// Places the first pending forced room that fits at this connection (pending order), or fails. Uses the same
    /// placement test as pool rooms. Removes the placed room from the pending list.
    /// </summary>
    private static PlacementResult TryPlaceForced(Vector3 connectionPos, Vector3 connectionFwd,
        List<Bounds> placedBounds, int parentIndex, float overlapMargin, System.Random rng, bool isTerminal)
    {
        for (int k = 0; k < forcedPending.Count; k++)
        {
            PlacementResult r = TryPlaceCandidate(forcedPending[k], connectionPos, connectionFwd,
                placedBounds, parentIndex, overlapMargin, rng, isTerminal);
            if (r.Success) { forcedPending.RemoveAt(k); return r; }
        }
        return new PlacementResult { Success = false };
    }

    /// <summary>Fallback for forced rooms the main path could not take: hang each off an unused main-path socket.</summary>
    private static void PlaceForcedOnMainSockets(ReliquaryGraph graph, FloorConfig config, System.Random rng,
        List<Bounds> placedBounds, int mainPathCount)
    {
        for (int i = 0; i < mainPathCount && forcedPending.Count > 0; i++)
        {
            GraphNode node = graph.Nodes[i];
            if (node.Room == config.StartRoom || node.Room == config.EndRoom) continue;
            foreach (int s in GetUnusedSocketIndices(node))
            {
                if (forcedPending.Count == 0) break;
                if (!IsWalkable(node.Sockets[s])) continue;
                Vector3 pos = node.WorldPosition + node.WorldRotation * node.Sockets[s].LocalPosition;
                Vector3 fwd = node.WorldRotation * node.Sockets[s].LocalForward;
                PlacementResult r = TryPlaceForced(pos, fwd, placedBounds, BoundsIndex(graph, placedBounds, node.Id),
                    config.OverlapMargin, rng, true);
                if (!r.Success) continue;
                SocketData[] sockets = SocketData.ExtractFromPrefab(r.Room.RoomPrefab);
                GraphNode added = graph.AddNode(r.Room, r.WorldPosition, r.WorldRotation, sockets);
                placedBounds.Add(r.Bounds);
                graph.AddEdge(node.Id, s, added.Id, r.EntrySocketIndex);
            }
        }
    }

    private static ReliquaryGraph GenerateOnce(FloorConfig config, Vector3 entryPosition, Vector3 entryForward,
        List<Bounds> exclusionZones, int seed, out bool endPlaced)
    {
        System.Random rng = new System.Random(seed);
        if (forcedPending.Count > 0)
        {
            // Separate rng: where on the main path the forced room is tried first. The main rng is not touched.
            var side = new System.Random(unchecked(seed * 31 + 0x5EC0));
            forcedStartIndex = side.Next(0, Mathf.Max(1, config.MainPathLength - 1));
        }
        footprintCache.Clear(); // prefabs may have been edited since the last floor (editor)
        placementCounts.Clear(); // RoomDefinition.MaxInstancesPerFloor counts per floor attempt
        ReliquaryGraph graph = new ReliquaryGraph();
        List<Bounds> placedBounds = new List<Bounds>();
        endPlaced = false;

        // Pre-seed with exclusion zones (lobby, existing structures, etc.)
        if (exclusionZones != null) placedBounds.AddRange(exclusionZones);

        Vector3 pathPos = entryPosition;
        Vector3 pathFwd = entryForward;
        int prevNode = -1, prevSocket = -1;

        if (config.StartRoom != null && config.StartRoom.RoomPrefab != null)
        {
            SocketData[] ss = SocketData.ExtractFromPrefab(config.StartRoom.RoomPrefab);
            if (ss.Length > 0)
            {
                // The start room's (first) socket faces INTO the dungeon at the entry point; the room sits behind it.
                Quaternion rot = ComputeYAxisRotation(ss[0].LocalForward, entryForward);
                Vector3 pos = entryPosition - rot * ss[0].LocalPosition;
                GraphNode start = graph.AddNode(config.StartRoom, pos, rot, ss);
                CountPlacement(config.StartRoom);
                placedBounds.Add(ComputeWorldBounds(config.StartRoom, pos, rot, config.OverlapMargin));
                prevNode = start.Id; prevSocket = 0;
            }
            else Debug.LogWarning("[GraphGenerator] Start room has no sockets, ignored.");
        }

        bool hasEnd = config.EndRoom != null && config.EndRoom.RoomPrefab != null;
        BuildMainPath(graph, config, pathPos, pathFwd, rng, placedBounds, prevNode, prevSocket, !hasEnd,
            out Vector3 endPos, out Vector3 endFwd, out int lastNode, out int lastSocket);

        int mainCount = graph.Nodes.Count;
        if (hasEnd && lastNode >= 0)
        {
            SocketData[] es = SocketData.ExtractFromPrefab(config.EndRoom.RoomPrefab);
            if (es.Length > 0)
            {
                PlacementResult r = TryPlaceRoom(config.EndRoom, es, endPos, endFwd, placedBounds,
                    BoundsIndex(graph, placedBounds, lastNode), config.OverlapMargin, rng, true);
                if (r.Success)
                {
                    GraphNode end = graph.AddNode(config.EndRoom, r.WorldPosition, r.WorldRotation, es);
                    CountPlacement(config.EndRoom);
                    placedBounds.Add(r.Bounds);
                    graph.AddEdge(lastNode, lastSocket, end.Id, r.EntrySocketIndex);
                    endPlaced = true;
                    mainCount = graph.Nodes.Count;
                }
            }
        }

        if (forcedPending.Count > 0) PlaceForcedOnMainSockets(graph, config, rng, placedBounds, mainCount);
        BuildBranches(graph, config, rng, placedBounds, mainCount);
        return graph;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // MAIN PATH
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildMainPath(ReliquaryGraph graph, FloorConfig config,
        Vector3 entryPos, Vector3 entryFwd, System.Random rng, List<Bounds> placedBounds,
        int startNodeId, int startSocketIdx, bool lastIsTerminal,
        out Vector3 tailPos, out Vector3 tailFwd, out int tailNodeId, out int tailSocketIdx)
    {
        Vector3 connectionPos = entryPos;
        Vector3 connectionFwd = entryFwd;
        int prevNodeId = startNodeId;
        int prevExitSocketIdx = startSocketIdx;
        tailPos = connectionPos; tailFwd = connectionFwd; tailNodeId = prevNodeId; tailSocketIdx = prevExitSocketIdx;

        for (int i = 0; i < config.MainPathLength; i++)
        {
            // With a fixed end room after it, the last pool room still needs an exit socket.
            bool isLastRoom = lastIsTerminal && (i == config.MainPathLength - 1);

            PlacementResult result = default;
            if (forcedPending.Count > 0 && i >= forcedStartIndex)
                result = TryPlaceForced(connectionPos, connectionFwd, placedBounds,
                    BoundsIndex(graph, placedBounds, prevNodeId), config.OverlapMargin, rng, isLastRoom);
            if (!result.Success)
                result = TryPlaceAnyRoom(
                    config.RoomPool, connectionPos, connectionFwd,
                    placedBounds, BoundsIndex(graph, placedBounds, prevNodeId), config.OverlapMargin, rng, isLastRoom);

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
                tailPos = connectionPos; tailFwd = connectionFwd; tailNodeId = prevNodeId; tailSocketIdx = prevExitSocketIdx;
            }
            else
            {
                tailNodeId = -1; // terminal room: nothing can follow it
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // BRANCHES
    // ─────────────────────────────────────────────────────────────────────────

    private static void BuildBranches(ReliquaryGraph graph, FloorConfig config,
        System.Random rng, List<Bounds> placedBounds, int mainPathCount)
    {

        for (int i = 0; i < mainPathCount; i++)
        {
            GraphNode node = graph.Nodes[i];

            // Opt-in upper-level sockets (ConnectionSocket.UpperLevel, e.g. a stair landing door) are PREFERRED: each
            // unused one gets a branch attempt with no BranchChance roll, before the normal branch. They are never on
            // the main path, so the room stays solvable when nothing fits there (the socket is then sealed). A node
            // without such sockets consumes no rng here, so floors without upper-level sockets are byte-identical.
            for (int s = 0; s < node.Sockets.Length; s++)
            {
                if (node.IsSocketUsed(s) || !IsElevated(node.Sockets[s])) continue;
                BuildBranch(graph, config, rng, placedBounds, node, s);
            }

            // Check if this node has unused sockets and passes the branch chance
            List<int> unusedSockets = GetUnusedSocketIndices(node);
            if (unusedSockets.Count == 0) continue;
            if (rng.NextDouble() > config.BranchChance) continue;

            // Pick a random unused socket to branch from
            int branchSocketIdx = unusedSockets[rng.Next(unusedSockets.Count)];
            BuildBranch(graph, config, rng, placedBounds, node, branchSocketIdx);
        }
    }

    /// <summary>
    /// One branch of 1..MaxBranchLength rooms off <paramref name="node"/>'s socket. The first room's (floor-level)
    /// entry socket is put exactly on that socket, so a socket h metres up places the branch h metres higher; the
    /// overlap test is 3D (footprint bounds include height), so a raised room cannot sink into one below it.
    /// </summary>
    private static void BuildBranch(ReliquaryGraph graph, FloorConfig config, System.Random rng,
        List<Bounds> placedBounds, GraphNode node, int branchSocketIdx)
    {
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
                placedBounds, BoundsIndex(graph, placedBounds, prevBranchNodeId), config.OverlapMargin, rng, isLastInBranch);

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
        List<Bounds> placedBounds, int parentIndex, float overlapMargin,
        System.Random rng, bool isTerminal)
    {
        // Build weighted selection order
        int[] roomOrder = WeightedShuffledIndices(pool, rng);
        int attempts = Mathf.Min(roomOrder.Length, MaxRoomPickAttempts);

        // Rooms whose MaxInstancesPerFloor is reached are deferred (no rng consumed), then tried in the same order
        // only if nothing else fits. With every cap at 0 nothing is deferred, so the rng sequence is unchanged.
        List<int> deferred = null;
        for (int r = 0; r < attempts; r++)
        {
            RoomDefinition room = pool[roomOrder[r]];
            if (room == null || room.RoomPrefab == null) continue;
            if (excludedPool != null && excludedPool.Contains(room)) continue; // run-level rooms (Echo Realms) only come forced

            if (CapReached(room))
            {
                (deferred ??= new List<int>()).Add(r);
                continue;
            }

            PlacementResult result = TryPlaceCandidate(room, connectionPos, connectionFwd,
                placedBounds, parentIndex, overlapMargin, rng, isTerminal);
            if (result.Success) return result;
        }

        if (deferred != null)
        {
            foreach (int r in deferred)
            {
                PlacementResult result = TryPlaceCandidate(pool[roomOrder[r]], connectionPos, connectionFwd,
                    placedBounds, parentIndex, overlapMargin, rng, isTerminal);
                if (result.Success) return result;
            }
        }

        return new PlacementResult { Success = false };
    }

    /// <summary>One pool candidate: socket checks, then TryPlaceRoom; counts the placement on success.</summary>
    private static PlacementResult TryPlaceCandidate(RoomDefinition room,
        Vector3 connectionPos, Vector3 connectionFwd,
        List<Bounds> placedBounds, int parentIndex, float overlapMargin,
        System.Random rng, bool isTerminal)
    {
        SocketData[] sockets = SocketData.ExtractFromPrefab(room.RoomPrefab);
        if (sockets.Length == 0) return new PlacementResult { Success = false };

        // Non-terminal rooms need at least 2 sockets (entry + exit)
        if (!isTerminal && sockets.Length < 2) return new PlacementResult { Success = false };

        PlacementResult result = TryPlaceRoom(
            room, sockets, connectionPos, connectionFwd,
            placedBounds, parentIndex, overlapMargin, rng, isTerminal);
        if (result.Success) CountPlacement(room);
        return result;
    }

    /// <summary>Copies of each definition placed in the floor being generated (reset per GenerateOnce).</summary>
    private static readonly Dictionary<RoomDefinition, int> placementCounts = new Dictionary<RoomDefinition, int>();

    private static void CountPlacement(RoomDefinition room)
    {
        placementCounts.TryGetValue(room, out int n);
        placementCounts[room] = n + 1;
    }

    private static bool CapReached(RoomDefinition room)
    {
        int cap = room.MaxInstancesPerFloor;
        return cap > 0 && placementCounts.TryGetValue(room, out int n) && n >= cap;
    }

    /// <summary>
    /// Tries to place a specific room by testing each socket as a potential entry point.
    /// </summary>
    private static PlacementResult TryPlaceRoom(RoomDefinition room, SocketData[] sockets,
        Vector3 connectionPos, Vector3 connectionFwd,
        List<Bounds> placedBounds, int parentIndex, float overlapMargin,
        System.Random rng, bool isTerminal)
    {
        int[] socketOrder = ShuffledIndices(sockets.Length, rng);

        foreach (int entryIdx in socketOrder)
        {
            SocketData entrySocket = sockets[entryIdx];
            if (!IsWalkable(entrySocket)) continue; // a door high up a wall: nobody can walk through it

            // Compute Y-axis-only rotation so the entry socket faces opposite to the connection direction.
            // Rooms always stay upright — no flipping on X or Z axes.
            Quaternion roomRot = ComputeYAxisRotation(entrySocket.LocalForward, -connectionFwd);

            // Compute room position so the entry socket's world position matches the connection point.
            Vector3 rotatedSocketPos = roomRot * entrySocket.LocalPosition;
            Vector3 roomPos = connectionPos - rotatedSocketPos;

            // Check bounding box overlap against all placed rooms.
            // Bounds are inset so rooms sharing a wall don't trigger false positives.
            Bounds bounds = ComputeWorldBounds(room, roomPos, roomRot, overlapMargin);
            if (HasOverlap(bounds, placedBounds, parentIndex, overlapMargin)) continue;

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

    /// <summary>Highest socket above its room's floor that still counts as a walkable doorway (CC stepOffset 0.35).</summary>
    public const float MaxSocketRise = 0.5f;

    /// <summary>
    /// A socket the player can walk through: at floor level. edit_samuel_Room has a door 13.19 m up its wall with
    /// nothing to climb; chaining through it put the path behind a 13 m drop. Such sockets are never used (sealed).
    /// </summary>
    public static bool IsWalkable(SocketData socket) => Mathf.Abs(socket.LocalPosition.y) <= MaxSocketRise;

    /// <summary>
    /// An opt-in upper-level socket (ConnectionSocket.UpperLevel) above <see cref="MaxSocketRise"/>: only ever a branch
    /// START from a placed room (the branch room enters through a floor-level socket), never an entry or a main-path
    /// exit. Unflagged high sockets (edit_samuel_Room's door 13 m up a bare wall) stay unusable.
    /// </summary>
    public static bool IsElevated(SocketData socket) => socket.UpperLevel && socket.LocalPosition.y > MaxSocketRise;

    /// <summary>Index of a node's bounds in placedBounds (exclusion zones first, then one entry per node in id order).</summary>
    private static int BoundsIndex(ReliquaryGraph graph, List<Bounds> placedBounds, int nodeId)
    {
        return nodeId < 0 ? -1 : placedBounds.Count - graph.Nodes.Count + nodeId;
    }

    /// <summary>Picks a random unused socket that differs from the entry socket.</summary>
    private static int PickExitSocket(SocketData[] sockets, int entryIndex, System.Random rng)
    {
        List<int> candidates = new List<int>();
        for (int i = 0; i < sockets.Length; i++)
        {
            if (i != entryIndex && IsWalkable(sockets[i])) candidates.Add(i);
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
            if (!node.IsSocketUsed(i) && IsWalkable(node.Sockets[i])) unused.Add(i);
        }
        return unused;
    }

    // Geometry footprint per room prefab (prefab-root space), cached for one Generate call.
    private static readonly Dictionary<GameObject, Bounds> footprintCache = new Dictionary<GameObject, Bounds>();
    public static void ClearFootprintCache() => footprintCache.Clear();

    /// <summary>
    /// Local footprint of a room: the bounds of every mesh in its prefab (walls, posts, floor, ceiling), in the
    /// prefab root's space. The RoomDefinition sizes are hand-typed and do not match several prefabs (First_Room says
    /// 38.6 x 16 but its floor is 16 x 16), so they are only the fallback when the prefab has no meshes.
    /// </summary>
    public static Bounds LocalFootprint(RoomDefinition room)
    {
        // Authored bounds are definition data. Two definitions may share one prefab with different footprints.
        if (room.TryGetPlacementFootprint(out Bounds authored)) return authored;
        GameObject prefab = room.RoomPrefab;
        if (prefab != null && footprintCache.TryGetValue(prefab, out Bounds cached)) return cached;
        Bounds b = new Bounds(new Vector3(0f, room.RoomHeight / 2f, 0f), new Vector3(room.RoomWidth, room.RoomHeight, room.RoomDepth));
        if (prefab != null)
        {
            bool any = false;
            Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix;
            var previewDoors = new List<Transform>();
            foreach (var socket in prefab.GetComponentsInChildren<ConnectionSocket>(true))
            {
                var preview = socket.PreviewDoor;
                if (preview) previewDoors.Add(preview);
            }
            foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || previewDoors.Exists(mf.transform.IsChildOf)) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            footprintCache[prefab] = b;
        }
        return b;
    }

    /// <summary>
    /// Axis-aligned world bounds of a room's geometry footprint, inset by <see cref="TouchEpsilon"/> so a room
    /// touching its neighbour on the shared door plane is not an overlap. (The old version inset by the overlap
    /// margin too, which let unconnected rooms sink up to 2.1 m into each other.)
    /// </summary>
    private static Bounds ComputeWorldBounds(RoomDefinition room, Vector3 worldPos,
        Quaternion worldRot, float margin)
    {
        Bounds local = LocalFootprint(room);
        Vector3 e = local.extents - new Vector3(TouchEpsilon, TouchEpsilon, TouchEpsilon);
        e = Vector3.Max(e, Vector3.one * 0.05f);
        Vector3 worldCenter = worldPos + worldRot * local.center;

        // For axis-aligned bounds with Y-axis-only rotation, transform X and Z axes.
        Vector3 axisX = worldRot * new Vector3(e.x, 0f, 0f);
        Vector3 axisZ = worldRot * new Vector3(0f, 0f, e.z);
        Vector3 aabbHalfExtents = new Vector3(
            Mathf.Abs(axisX.x) + Mathf.Abs(axisZ.x),
            e.y,
            Mathf.Abs(axisX.z) + Mathf.Abs(axisZ.z)
        );
        return new Bounds(worldCenter, aabbHalfExtents * 2f);
    }

    /// <summary>
    /// True if the new room's bounds overlap a placed room. The room it connects to (parentIndex) may touch it on the
    /// shared door plane; every other room must stay at least <paramref name="gap"/> metres away (the FloorConfig
    /// overlap margin), so unconnected rooms never share walls or volume.
    /// </summary>
    private static bool HasOverlap(Bounds newBounds, List<Bounds> existing, int parentIndex, float gap)
    {
        for (int i = 0; i < existing.Count; i++)
        {
            Bounds other = existing[i];
            if (i != parentIndex && gap > 0f) other.Expand(gap * 2f);
            if (newBounds.Intersects(other)) return true;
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
