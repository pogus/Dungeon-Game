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

    [Header("Main Path")]
    [Tooltip("Number of rooms in the main path from entrance to exit.")]
    [Range(3, 15)]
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
