using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Orchestrates floor generation for the Reliquary.
/// Connects GraphGenerator and RoomPlacer to produce a playable floor.
/// Place in the scene alongside a ReliquaryEntrance to define the starting point.
///
/// Scene strategy (2026-11-15, see Docs/Hub/LEVEL_FLOW.md):
/// - The hub (Lobby_scene) holds no FloorManager any more.
/// - One parameterised scene, Level_Dungeon, is loaded additively for every level; its LevelDirector calls
///   GenerateFloor(levelConfig, sharedSeed) so every machine builds the same floor.
/// - "Generate" in the inspector still works for editor previews (random seed unless the config sets one).
/// </summary>
public class FloorManager : MonoBehaviour
{
    private const string RoomsContainerName = "_GeneratedRooms";

    [Header("Configuration")]
    [Tooltip("Floor config defining room pool and generation parameters.")]
    [SerializeField] private FloorConfig floorConfig;

    [Tooltip("Entry point marking where the first room connects.")]
    [SerializeField] private ReliquaryEntrance entrance;

    [Header("Runtime")]
    [Tooltip("If true, generates the floor automatically when the scene starts.")]
    [SerializeField] private bool generateOnStart;

    [Header("Debug Visualization")]
    [Tooltip("Draw room bounds as wireframe boxes in scene view.")]
    [SerializeField] private bool showRoomBounds = true;

    [Tooltip("Draw connections between sockets as colored lines.")]
    [SerializeField] private bool showConnections = true;

    [Tooltip("Draw socket positions and directions.")]
    [SerializeField] private bool showSockets = true;

    [Tooltip("Show room labels in scene view.")]
    [SerializeField] private bool showLabels = true;

    private ReliquaryGraph currentGraph;
    private List<GameObject> placedRooms = new List<GameObject>();
    private Transform roomsContainer;
    private GeneratedRoomDoor[] doors = System.Array.Empty<GeneratedRoomDoor>();
    public GeneratedRoomDoor GetGeneratedDoor(int edgeIndex) =>
        edgeIndex >= 0 && edgeIndex < doors.Length ? doors[edgeIndex] : null;

    /// <summary>The current generated graph, if any.</summary>
    public ReliquaryGraph CurrentGraph => currentGraph;
    /// <summary>Instance of graph node <paramref name="nodeIndex"/> (rooms are placed in node order), or null.</summary>
    public GameObject GetGeneratedRoomRoot(int nodeIndex) => GetPlacedRoom(nodeIndex);
    internal GameObject GetPlacedRoom(int index) =>
        index >= 0 && index < placedRooms.Count ? placedRooms[index] : null;

    /// <summary>Whether a floor is currently generated.</summary>
    public bool HasGeneratedFloor => currentGraph != null && placedRooms.Count > 0;

    /// <summary>The seed used for the last generation.</summary>
    public int LastUsedSeed { get; private set; }

    private void Start()
    {
        if (generateOnStart)
        {
            GenerateFloor();
        }
    }

    /// <summary>The config used by the last generation (the assigned one unless a level overrode it).</summary>
    public FloorConfig ActiveConfig { get; private set; }

    /// <summary>Instance of the config's fixed start room after generation, or null.</summary>
    public GameObject StartRoomInstance { get; private set; }

    /// <summary>Instance of the config's fixed end room after generation, or null (end room did not fit).</summary>
    public GameObject EndRoomInstance { get; private set; }

    /// <summary>Generates and places a new floor of rooms (assigned config; config seed, or a random one).</summary>
    public void GenerateFloor()
    {
        if (floorConfig == null)
        {
            Debug.LogError("[FloorManager] No FloorConfig assigned.");
            return;
        }
        int seed = floorConfig.Seed != 0 ? floorConfig.Seed : Random.Range(1, int.MaxValue);
        GenerateFloor(floorConfig, seed);
    }

    /// <summary>
    /// Deterministic generation for the level flow: the same config + seed gives the same rooms on every machine
    /// (no Random, no physics queries). Unused sockets are sealed so nobody walks out into the void.
    /// </summary>
    public void GenerateFloor(FloorConfig config, int seed) => GenerateFloor(config, seed, null, null);

    /// <summary>Exclusion zones the generator gets for this config (the lobby zone unless a fixed start room exists).</summary>
    public List<Bounds> ExclusionZonesFor(FloorConfig config)
    {
        var zones = new List<Bounds>();
        if (config != null && config.StartRoom == null && entrance != null) zones.Add(entrance.GetLobbyExclusionBounds());
        return zones;
    }

    /// <summary>Entry pose the floors are generated from (for run-level fit tests).</summary>
    public ReliquaryEntrance Entrance => entrance;

    /// <summary>
    /// Like <see cref="GenerateFloor(FloorConfig,int)"/> plus run-level rooms: <paramref name="forcedRooms"/> are placed
    /// once each, <paramref name="excludedRooms"/> never come from the pool (Echo Realms; null = old behaviour).
    /// </summary>
    public void GenerateFloor(FloorConfig config, int seed, IReadOnlyList<RoomDefinition> forcedRooms,
        ICollection<RoomDefinition> excludedRooms)
    {
        if (config == null)
        {
            Debug.LogError("[FloorManager] No FloorConfig given.");
            return;
        }

        if (entrance == null)
        {
            Debug.LogError("[FloorManager] No ReliquaryEntrance assigned.");
            return;
        }

        // Clear any existing floor
        ClearFloor();

        // Create container for generated rooms
        EnsureRoomsContainer();

        // Exclusion zone protecting the lobby area behind the entrance. A fixed start room occupies that space
        // itself (its body sits behind the entry point), so the zone is skipped then.
        List<Bounds> exclusionZones = ExclusionZonesFor(config);

        ActiveConfig = config;
        LastUsedSeed = seed;
        currentGraph = GraphGenerator.Generate(config, entrance.EntryPosition, entrance.EntryForward,
            exclusionZones, seed, forcedRooms, excludedRooms, out _);

        if (currentGraph.Nodes.Count == 0)
        {
            Debug.LogWarning("[FloorManager] Graph generation produced no rooms.");
            return;
        }

        // Instantiate room prefabs at computed positions
        placedRooms = RoomPlacer.PlaceRooms(currentGraph, roomsContainer, config.SurfaceTheme);
        foreach (var room in placedRooms)
        {
            if (!room) continue;
            foreach (var socket in room.GetComponentsInChildren<ConnectionSocket>(true))
            {
                // The room editor used this child for legacy socket-door previews.
                var legacyDoor = socket.PreviewDoor;
                if (legacyDoor) legacyDoor.gameObject.SetActive(false);
            }
            foreach (var renderer in room.GetComponentsInChildren<Renderer>(true))
                if (renderer.name.StartsWith("DoorFrame_", System.StringComparison.Ordinal))
                    renderer.enabled = false;
        }
        PlaceConnectedDoors(config);

        for (int i = 0; i < currentGraph.Nodes.Count && i < placedRooms.Count; i++)
        {
            RoomDefinition room = currentGraph.Nodes[i].Room;
            if (room != null && room == config.StartRoom && StartRoomInstance == null) StartRoomInstance = placedRooms[i];
            else if (room != null && room == config.EndRoom) EndRoomInstance = placedRooms[i];
        }

        SealUnusedSockets();

        Debug.Log($"[FloorManager] Floor ready: {placedRooms.Count} rooms placed (seed {seed}, " +
                  $"start {(StartRoomInstance != null)}, end {(EndRoomInstance != null)}).");
    }

    // Door openings that no room connects to used to be open holes into the void. A plain wall slab closes each one.
    // V9: the slab fills exactly the 3 x 4 m opening INSIDE its own room (outer face on the socket plane), so it shares
    // no volume or face area with the walls around it (the old 3.2 x 4.2 slab centred on the plane z-fought with them
    // and stuck 0.25 m out of the room).
    private const float SealWidth = 3.0f;   // RoomCreatorWindow / RoomShell DoorWidth
    private const float SealHeight = 4.0f;  // DoorHeight
    private const float SealDepth = 0.5f;   // WallThickness
    private static Material sealMaterial;

    private void PlaceConnectedDoors(FloorConfig config)
    {
        doors = new GeneratedRoomDoor[currentGraph.Edges.Count];
        bool[] lockedEdges = ComputeVaultLocks(currentGraph, config, TeamKeyring.VaultKey, out int keySources, out int reachableKeys);
        LockedVaultDoors = 0;
        foreach (bool l in lockedEdges) if (l) LockedVaultDoors++;
        KeySourceRooms = keySources;
        if (LockedVaultDoors > 0 || keySources > 0)
            Debug.Log($"[FloorManager] Vault doors locked: {LockedVaultDoors} (vault-key rooms {keySources}, reachable {reachableKeys}).");
        for (int i = 0; i < doors.Length; i++)
        {
            var edge = currentGraph.Edges[i];
            if (!edge.IsActive) continue;
            var source = currentGraph.Nodes[edge.SourceNodeId];
            var target = currentGraph.Nodes[edge.TargetNodeId];
            Vector3 outward = source.GetSocketWorldForward(edge.SourceSocketIndex);
            outward.y = 0f;
            var root = new GameObject($"ConnectedDoor_{i}");
            root.transform.SetParent(roomsContainer, false);
            root.transform.SetPositionAndRotation(source.GetSocketWorldPosition(edge.SourceSocketIndex),
                Quaternion.LookRotation(outward));
            doors[i] = root.AddComponent<GeneratedRoomDoor>();
            doors[i].Build(this, i, config.SurfaceTheme, lockedEdges[i] ? TeamKeyring.VaultKey : null);
        }
    }

    /// <summary>Locked vault doors on the last generated floor (0 when the floor has no reachable key source).</summary>
    public int LockedVaultDoors { get; private set; }
    /// <summary>Rooms on the last generated floor whose prefab holds a <see cref="VaultKeyReward"/> for the vault key.</summary>
    public int KeySourceRooms { get; private set; }

    /// <summary>
    /// Which edges get a locked vault door. Pure function of graph + config + room prefabs (same on every machine;
    /// never touches the generator RNG, so layouts are unchanged). Rule: a dead-end Vault room's door is locked with
    /// <paramref name="key"/> ONLY when the floor has a room granting that key (VaultKeyReward) reachable from the start
    /// room without passing a locked door. A vault that itself holds the key is never locked. Otherwise nothing is locked,
    /// so there is never a door that cannot be opened.
    /// </summary>
    public static bool[] ComputeVaultLocks(ReliquaryGraph graph, FloorConfig config, string key,
        out int keySources, out int reachableKeys)
    {
        keySources = reachableKeys = 0;
        var locked = new bool[graph != null ? graph.Edges.Count : 0];
        if (graph == null || config == null || !config.LockDeadEndVaults || !config.StartRoom || !config.EndRoom) return locked;
        int nodeCount = graph.Nodes.Count;
        var degrees = new int[nodeCount];
        foreach (var edge in graph.Edges)
        {
            if (!edge.IsActive) continue;
            degrees[edge.SourceNodeId]++;
            degrees[edge.TargetNodeId]++;
        }
        bool IsVaultEnd(GraphNode node) => degrees[node.Id] == 1 && node.Room &&
            node.Room != config.StartRoom && node.Room != config.EndRoom &&
            node.Room.RoomTags != null && System.Array.IndexOf(node.Room.RoomTags, RoomTag.Vault) >= 0;

        var holdsKey = new bool[nodeCount];
        foreach (var node in graph.Nodes)
            if (node.Room && VaultKeyReward.PrefabGrants(node.Room.RoomPrefab, key)) { holdsKey[node.Id] = true; keySources++; }

        bool any = false;
        for (int i = 0; i < locked.Length; i++)
        {
            var edge = graph.Edges[i];
            if (!edge.IsActive) continue;
            var source = graph.Nodes[edge.SourceNodeId];
            var target = graph.Nodes[edge.TargetNodeId];
            bool sourceVault = IsVaultEnd(source), targetVault = IsVaultEnd(target);
            if (!sourceVault && !targetVault) continue;
            if ((sourceVault && holdsKey[source.Id]) || (targetVault && holdsKey[target.Id])) continue; // key inside: keep open
            locked[i] = any = true;
        }
        if (!any) return locked;

        // Reachability from the start room through unlocked doors only.
        int start = -1;
        foreach (var node in graph.Nodes) if (node.Room == config.StartRoom) { start = node.Id; break; }
        if (start < 0 && nodeCount > 0) start = 0;
        var seen = new bool[nodeCount];
        var queue = new Queue<int>();
        if (start >= 0) { seen[start] = true; queue.Enqueue(start); }
        while (queue.Count > 0)
        {
            int n = queue.Dequeue();
            if (holdsKey[n]) reachableKeys++;
            for (int i = 0; i < locked.Length; i++)
            {
                var edge = graph.Edges[i];
                if (!edge.IsActive || locked[i]) continue;
                int other = edge.SourceNodeId == n ? edge.TargetNodeId : edge.TargetNodeId == n ? edge.SourceNodeId : -1;
                if (other < 0 || seen[other]) continue;
                seen[other] = true;
                queue.Enqueue(other);
            }
        }
        if (reachableKeys == 0) System.Array.Clear(locked, 0, locked.Length);
        return locked;
    }

    private void SealUnusedSockets()
    {
        if (currentGraph == null || roomsContainer == null) return;
        if (sealMaterial == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh != null) sealMaterial = new Material(sh) { name = "SealedDoor (runtime)", color = new Color(0.32f, 0.3f, 0.28f) };
        }

        int sealedCount = 0;
        foreach (GraphNode node in currentGraph.Nodes)
        {
            for (int s = 0; s < node.Sockets.Length; s++)
            {
                if (node.IsSocketUsed(s)) continue;
                Vector3 pos = node.WorldPosition + node.WorldRotation * node.Sockets[s].LocalPosition;
                Vector3 fwd = node.WorldRotation * node.Sockets[s].LocalForward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 1e-4f) continue;
                GameObject seal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seal.name = $"SealedDoor_{node.Id}_{s}";
                seal.transform.SetParent(roomsContainer, true);
                seal.transform.SetPositionAndRotation(pos - fwd.normalized * (SealDepth * 0.5f) + Vector3.up * (SealHeight * 0.5f),
                    Quaternion.LookRotation(fwd.normalized));
                seal.transform.localScale = new Vector3(SealWidth, SealHeight, SealDepth);
                var theme = ActiveConfig.SurfaceTheme;
                var wall = theme && theme.wall ? theme.wall : sealMaterial;
                if (wall) seal.GetComponent<Renderer>().sharedMaterial = wall;
                sealedCount++;
            }
        }
        if (sealedCount > 0) Debug.Log($"[FloorManager] Sealed {sealedCount} unused door opening(s).");
    }

    /// <summary>Destroys all generated rooms and clears the graph.</summary>
    public void ClearFloor()
    {
        // After a domain reload roomsContainer is null although the rooms are still in the scene: find it first,
        // or Clear silently left the old floor standing.
        if (roomsContainer == null) roomsContainer = transform.Find(RoomsContainerName);
        if (roomsContainer != null)
        {
            RoomPlacer.ClearRooms(roomsContainer);
        }

        currentGraph = null;
        doors = System.Array.Empty<GeneratedRoomDoor>();
        LockedVaultDoors = KeySourceRooms = 0;
        TeamKeyring.ResetLocal(); // offline keys belong to the floor (networked ones are keyed by the floor serial)
        placedRooms.Clear();
        StartRoomInstance = null;
        EndRoomInstance = null;
    }

    private void EnsureRoomsContainer()
    {
        if (roomsContainer != null) return;

        // Look for existing container
        Transform existing = transform.Find(RoomsContainerName);
        if (existing != null)
        {
            roomsContainer = existing;
            return;
        }

        // Create new container as child of FloorManager
        GameObject container = new GameObject(RoomsContainerName);
        container.transform.SetParent(transform, false);
        roomsContainer = container.transform;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // DEBUG VISUALIZATION
    // ─────────────────────────────────────────────────────────────────────────

    private void OnDrawGizmos()
    {
        if (currentGraph == null) return;

        if (showRoomBounds) DrawRoomBounds();
        if (showConnections) DrawConnections();
        if (showSockets) DrawAllSockets();
        if (showLabels) DrawLabels();
    }

    private void DrawRoomBounds()
    {
        for (int i = 0; i < currentGraph.Nodes.Count; i++)
        {
            GraphNode node = currentGraph.Nodes[i];
            if (node.Room == null) continue;

            Gizmos.color = GetNodeColor(i);
            Gizmos.matrix = Matrix4x4.TRS(node.WorldPosition, node.WorldRotation, Vector3.one);

            Vector3 center = new Vector3(0f, node.Room.RoomHeight / 2f, 0f);
            Vector3 size = new Vector3(node.Room.RoomWidth, node.Room.RoomHeight, node.Room.RoomDepth);
            Gizmos.DrawWireCube(center, size);

            Gizmos.matrix = Matrix4x4.identity;
        }
    }

    private void DrawConnections()
    {
        foreach (GraphEdge edge in currentGraph.Edges)
        {
            GraphNode sourceNode = currentGraph.Nodes[edge.SourceNodeId];
            GraphNode targetNode = currentGraph.Nodes[edge.TargetNodeId];

            Vector3 sourceSocketPos = sourceNode.GetSocketWorldPosition(edge.SourceSocketIndex);
            Vector3 targetSocketPos = targetNode.GetSocketWorldPosition(edge.TargetSocketIndex);

            Gizmos.color = edge.IsActive ? Color.green : Color.red;
            Gizmos.DrawLine(sourceSocketPos, targetSocketPos);

            // Draw small spheres at connection points
            Gizmos.DrawSphere(sourceSocketPos, 0.3f);
            Gizmos.DrawSphere(targetSocketPos, 0.3f);
        }
    }

    private void DrawAllSockets()
    {
        foreach (GraphNode node in currentGraph.Nodes)
        {
            for (int s = 0; s < node.Sockets.Length; s++)
            {
                Vector3 worldPos = node.GetSocketWorldPosition(s);
                Vector3 worldFwd = node.GetSocketWorldForward(s);

                bool isUsed = node.IsSocketUsed(s);
                Gizmos.color = isUsed ? Color.green : new Color(1f, 0.5f, 0f, 0.8f);
                Gizmos.DrawWireSphere(worldPos, 0.4f);
                Gizmos.DrawRay(worldPos, worldFwd * 2f);
            }
        }
    }

    private void DrawLabels()
    {
#if UNITY_EDITOR
        foreach (GraphNode node in currentGraph.Nodes)
        {
            if (node.Room == null) continue;

            Vector3 labelPos = node.WorldPosition + node.WorldRotation * new Vector3(0f, node.Room.RoomHeight + 1f, 0f);
            string text = $"[{node.Id}] {node.Room.RoomName}";

            UnityEditor.Handles.color = Color.white;
            UnityEditor.Handles.Label(labelPos, text);
        }
#endif
    }

    private static Color GetNodeColor(int index)
    {
        // Cycle through distinct colors for easy identification
        Color[] palette =
        {
            new Color(0.3f, 0.7f, 1f, 0.6f),   // Blue
            new Color(1f, 0.5f, 0.3f, 0.6f),    // Orange
            new Color(0.4f, 1f, 0.4f, 0.6f),    // Green
            new Color(1f, 0.4f, 0.8f, 0.6f),    // Pink
            new Color(1f, 1f, 0.3f, 0.6f),      // Yellow
            new Color(0.6f, 0.4f, 1f, 0.6f),    // Purple
        };

        return palette[index % palette.Length];
    }
}
