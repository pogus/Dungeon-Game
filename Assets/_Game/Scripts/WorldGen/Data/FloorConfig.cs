using UnityEngine;

/// <summary>
/// Configuration for a single floor of the Reliquary.
/// Defines the room pool, generation parameters, and placement constraints.
/// </summary>
[CreateAssetMenu(fileName = "NewFloorConfig", menuName = "Reliquary/Floor Config")]
public class FloorConfig : ScriptableObject
{
    [Header("Room Pool")]
    [Tooltip("Available room definitions for this floor. The generator picks from this pool.")]
    [SerializeField] private RoomDefinition[] roomPool;
    [SerializeField] private RoomSurfaceTheme surfaceTheme;
    public RoomSurfaceTheme SurfaceTheme => surfaceTheme;

    [Header("Generated Doors")]
    [Tooltip("Lock doors leading into optional dead-end vaults. Main routes stay accessible.")]
    [SerializeField] private bool lockDeadEndVaults = true;
    [Tooltip("Editor Play Mode only. Allow E to unlock generated doors without a key.")]
    [SerializeField] private bool testUnlockDoors;
    public bool LockDeadEndVaults => lockDeadEndVaults;
    internal bool TestUnlockDoors => Application.isEditor && testUnlockDoors;

    [Header("Fixed Start / End (level flow)")]
    [Tooltip("Optional fixed first room (the green arrival room). Its single socket becomes the exit into the floor. " +
             "Placed with the socket at the ReliquaryEntrance, room body behind it. Leave empty for the old behaviour.")]
    [SerializeField] private RoomDefinition startRoom;
    [Tooltip("Optional fixed last room (the red choice room). Placed terminal at the end of the main path. " +
             "If it cannot fit, the generator retries with derived seeds (capped).")]
    [SerializeField] private RoomDefinition endRoom;

    [Header("Main Path")]
    [Tooltip("Number of rooms in the main path from entrance to exit (between start and end room when those are set).")]
    [Range(1, 15)]
    [SerializeField] private int mainPathLength = 5;

    [Header("Branching")]
    [Tooltip("Chance of spawning a branch at rooms with unused sockets (0-1).")]
    [Range(0f, 1f)]
    [SerializeField] private float branchChance = 0.3f;

    [Tooltip("Maximum number of rooms in a single branch.")]
    [Range(1, 5)]
    [SerializeField] private int maxBranchLength = 2;

    [Header("Seed")]
    [Tooltip("Seed for deterministic generation. 0 = random each time.")]
    [SerializeField] private int seed;

    [Header("Placement")]
    [Tooltip("Minimum gap between room bounding boxes to prevent clipping.")]
    [SerializeField] private float overlapMargin = 1f;

    /// <summary>Available room definitions for this floor.</summary>
    public RoomDefinition[] RoomPool => roomPool;

    /// <summary>Fixed first room, or null.</summary>
    public RoomDefinition StartRoom => startRoom;

    /// <summary>Fixed last room, or null.</summary>
    public RoomDefinition EndRoom => endRoom;

    /// <summary>Number of rooms in the main path.</summary>
    public int MainPathLength => mainPathLength;

    /// <summary>Chance of spawning a branch (0-1).</summary>
    public float BranchChance => branchChance;

    /// <summary>Maximum rooms per branch.</summary>
    public int MaxBranchLength => maxBranchLength;

    /// <summary>Generation seed. 0 = random.</summary>
    public int Seed => seed;

    /// <summary>Gap between room bounding boxes.</summary>
    public float OverlapMargin => overlapMargin;
}
