using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Orchestrates floor generation for the Reliquary.
/// Connects GraphGenerator and RoomPlacer to produce a playable floor.
/// Place in the scene alongside a ReliquaryEntrance to define the starting point.
///
/// Scene strategy:
/// - Each "floor" (10-15 rooms) lives in its own scene.
/// - The lobby scene is separate and persists across runs.
/// - When a floor is completed, transition to the next floor scene.
/// - For testing, you can generate directly in the lobby scene.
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

    /// <summary>The current generated graph, if any.</summary>
    public ReliquaryGraph CurrentGraph => currentGraph;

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

    /// <summary>Generates and places a new floor of rooms.</summary>
    public void GenerateFloor()
    {
        if (floorConfig == null)
        {
            Debug.LogError("[FloorManager] No FloorConfig assigned.");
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

        // Build exclusion zones to protect the lobby area behind the entrance
        List<Bounds> exclusionZones = new List<Bounds>();
        exclusionZones.Add(entrance.GetLobbyExclusionBounds());

        // Generate the abstract graph with spatial layout
        currentGraph = GraphGenerator.Generate(
            floorConfig,
            entrance.EntryPosition,
            entrance.EntryForward,
            exclusionZones
        );

        if (currentGraph.Nodes.Count == 0)
        {
            Debug.LogWarning("[FloorManager] Graph generation produced no rooms.");
            return;
        }

        // Instantiate room prefabs at computed positions
        placedRooms = RoomPlacer.PlaceRooms(currentGraph, roomsContainer);

        Debug.Log($"[FloorManager] Floor ready: {placedRooms.Count} rooms placed.");
    }

    /// <summary>Destroys all generated rooms and clears the graph.</summary>
    public void ClearFloor()
    {
        if (roomsContainer != null)
        {
            RoomPlacer.ClearRooms(roomsContainer);
        }

        currentGraph = null;
        placedRooms.Clear();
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
