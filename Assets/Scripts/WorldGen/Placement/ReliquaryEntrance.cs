using UnityEngine;

/// <summary>
/// Marks the entry point where the Reliquary's first room connects.
/// Place this in the lobby scene at the position where the dungeon begins.
/// The transform's forward direction (blue arrow) points into the dungeon.
/// Also defines an exclusion zone behind the entrance to protect the lobby area.
/// </summary>
public class ReliquaryEntrance : MonoBehaviour
{
    private const float GizmoSize = 1f;
    private const float GizmoArrowLength = 4f;

    [Header("Lobby Exclusion Zone")]
    [Tooltip("Size of the protected lobby area behind the entrance. Rooms cannot spawn here.")]
    [SerializeField] private Vector3 lobbySize = new Vector3(50f, 50f, 50f);

    /// <summary>World-space position where the first room's entry socket should align.</summary>
    public Vector3 EntryPosition => transform.position;

    /// <summary>World-space direction pointing into the dungeon.</summary>
    public Vector3 EntryForward => transform.forward;

    /// <summary>
    /// Returns the world-space bounding box of the lobby exclusion zone.
    /// The zone extends behind the entrance (opposite of forward direction).
    /// </summary>
    public Bounds GetLobbyExclusionBounds()
    {
        // Center is offset behind the entrance by half the lobby depth
        Vector3 center = transform.position - transform.forward * (lobbySize.z / 2f);
        center += Vector3.up * (lobbySize.y / 2f);

        // Build axis-aligned bounds from the oriented lobby box
        Vector3 halfExtents = lobbySize / 2f;
        Vector3 axisX = transform.right * halfExtents.x;
        Vector3 axisY = Vector3.up * halfExtents.y;
        Vector3 axisZ = transform.forward * halfExtents.z;

        Vector3 aabbHalf = new Vector3(
            Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x),
            Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y),
            Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z)
        );

        return new Bounds(center, aabbHalf * 2f);
    }

    private void OnDrawGizmos()
    {
        // Entry point marker
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 1f);
        Gizmos.DrawWireCube(transform.position, Vector3.one * GizmoSize);

        // Direction arrow pointing into the dungeon
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 1f);
        Vector3 tip = transform.position + transform.forward * GizmoArrowLength;
        Gizmos.DrawLine(transform.position, tip);

        // Arrowhead
        Vector3 right = transform.right * 0.5f;
        Vector3 back = -transform.forward * 0.8f;
        Gizmos.DrawLine(tip, tip + back + right);
        Gizmos.DrawLine(tip, tip + back - right);

        // Vertical post so it's visible from above
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.5f);
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 3f);

        // Lobby exclusion zone (semi-transparent red)
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.15f);
        Vector3 lobbyCenter = transform.position - transform.forward * (lobbySize.z / 2f);
        lobbyCenter += Vector3.up * (lobbySize.y / 2f);
        Gizmos.matrix = Matrix4x4.TRS(lobbyCenter, transform.rotation, Vector3.one);
        Gizmos.DrawCube(Vector3.zero, lobbySize);
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.5f);
        Gizmos.DrawWireCube(Vector3.zero, lobbySize);
        Gizmos.matrix = Matrix4x4.identity;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(transform.position, Vector3.one * GizmoSize * 1.5f);
        Gizmos.DrawRay(transform.position, transform.forward * GizmoArrowLength * 1.5f);
    }
}
