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

    [Header("Door")]
    [Tooltip("Optional door prefab to spawn at this opening. Design with its pivot at the base so it sits flush at the socket position.")]
    [SerializeField] private GameObject doorPrefab;

    /// <summary>The type tag of this socket.</summary>
    public SocketType Type => socketType;

    /// <summary>Which wall side this socket belongs to.</summary>
    public WallSide Side => wallSide;

    /// <summary>Whether this socket is currently connected to another room.</summary>
    public bool IsConnected
    {
        get => isConnected;
        set => isConnected = value;
    }

    /// <summary>The door prefab assigned to this socket.</summary>
    public GameObject DoorPrefab => doorPrefab;

    /// <summary>
    /// Removes any existing door child and re-spawns the assigned doorPrefab as a child of
    /// this socket. Because the door is a child it automatically follows when the socket
    /// is constrained or dragged. Editor-only.
    /// </summary>
    public void SpawnOrReplaceDoor()
    {
#if UNITY_EDITOR
        Transform existing = transform.Find("Door");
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