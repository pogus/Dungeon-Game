using UnityEngine;

/// <summary>
/// Marks a doorway connection point on a room prefab.
/// The transform's position defines where the socket is,
/// and the transform's forward direction faces outward from the room.
/// </summary>
public class ConnectionSocket : MonoBehaviour
{
    /// <summary>Broad category that must match between connected sockets.</summary>
    public enum SocketType
    {
        Standard,
        Large,
        Sealed
    }

    /// <summary>Which wall this socket sits on relative to the room's local space.</summary>
    public enum WallSide
    {
        North,
        South,
        East,
        West
    }

    private const float GizmoRadius = 0.5f;
    private const float GizmoArrowLength = 2f;

    [Tooltip("Socket type must match when connecting two rooms.")]
    [SerializeField] private SocketType socketType = SocketType.Standard;

    [Tooltip("Which wall side this socket belongs to.")]
    [SerializeField] private WallSide wallSide = WallSide.North;

    [Tooltip("Whether this socket is currently connected to another room.")]
    [SerializeField] private bool isConnected;

    [Tooltip("Opt-in upper-level door (e.g. at the top of a stair landing). A socket more than 0.5 m above the room's " +
             "floor is normally never connected; with this ticked the generator may hang an optional BRANCH room off it, " +
             "placed with a vertical offset so its floor meets this socket. Never used for the main path or as an entry; " +
             "sealed like any other socket when unused, so the room must work without it.")]
    [SerializeField] private bool upperLevel;

    // Stored here so it survives prefab saves, but managed via RoomShell inspector - not shown directly.
    [HideInInspector][SerializeField] private GameObject doorPrefab;

    /// <summary>The type tag of this socket.</summary>
    public SocketType Type => socketType;

    /// <summary>Which wall side this socket belongs to.</summary>
    public WallSide Side => wallSide;

    /// <summary>Opt-in upper-level socket (see the field tooltip and GraphGenerator.IsElevated).</summary>
    public bool UpperLevel => upperLevel;

    /// <summary>Updates the wall side. Called by RoomShell when a socket crosses a corner.</summary>
    public void SetWallSide(WallSide side) => wallSide = side;

    /// <summary>Whether this socket is currently connected to another room.</summary>
    public bool IsConnected
    {
        get => isConnected;
        set => isConnected = value;
    }

    /// <summary>The door prefab assigned to this socket. Managed via the RoomShell inspector.</summary>
    public GameObject DoorPrefab => doorPrefab;
    internal Transform PreviewDoor => transform.Find("Door");

    /// <summary>
    /// Removes any existing door child and re-spawns the doorPrefab as a child of this socket.
    /// Because it is a child it moves automatically when the socket is dragged. Editor-only.
    /// </summary>
    public void SpawnOrReplaceDoor()
    {
#if UNITY_EDITOR
        Transform existing = PreviewDoor;
        if (existing != null)
            UnityEngine.Object.DestroyImmediate(existing.gameObject);

        if (doorPrefab == null) return;

        GameObject instance = UnityEditor.PrefabUtility.InstantiatePrefab(doorPrefab, transform) as GameObject;
        if (instance == null)
            instance = UnityEngine.Object.Instantiate(doorPrefab, transform);

        instance.name = "Door";
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;
#endif
    }

    /// <summary>World-space position of this connection point.</summary>
    public Vector3 WorldPosition => transform.position;

    /// <summary>World-space outward-facing direction of this socket.</summary>
    public Vector3 WorldDirection => transform.forward;

    private void OnDrawGizmos()
    {
        Color color = isConnected ? Color.green : Color.yellow;
        Gizmos.color = color;
        Gizmos.DrawWireSphere(transform.position, GizmoRadius);
        Gizmos.DrawRay(transform.position, transform.forward * GizmoArrowLength);

        // Draw a small arrowhead
        Vector3 tip = transform.position + transform.forward * GizmoArrowLength;
        Vector3 right = transform.right * 0.3f;
        Vector3 back = -transform.forward * 0.5f;
        Gizmos.DrawLine(tip, tip + back + right);
        Gizmos.DrawLine(tip, tip + back - right);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, GizmoRadius * 1.5f);
        Gizmos.DrawRay(transform.position, transform.forward * GizmoArrowLength * 1.5f);
    }
}