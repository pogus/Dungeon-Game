using UnityEngine;

/// <summary>
/// ScriptableObject defining a room's metadata for the world generation system.
/// Each room prefab should have a corresponding RoomDefinition asset.
/// </summary>
[CreateAssetMenu(fileName = "NewRoomDefinition", menuName = "Reliquary/Room Definition")]
public class RoomDefinition : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Display name for this room.")]
    [SerializeField] private string roomName;

    [Tooltip("The room prefab to instantiate.")]
    [SerializeField] private GameObject roomPrefab;

    [Header("Classification")]
    [Tooltip("Tags describing this room's purpose in the graph.")]
    [SerializeField] private RoomTag[] roomTags;

    [Tooltip("Difficulty tier affecting when this room appears.")]
    [Range(1, 5)]
    [SerializeField] private int difficultyTier = 1;

    [Header("Shift Compatibility")]
    [Tooltip("Whether this room supports rotation shifting.")]
    [SerializeField] private bool canRotate;

    [Tooltip("Whether this room supports phase shifting (past/present).")]
    [SerializeField] private bool canPhase;

    [Tooltip("Whether this room supports gravity inversion.")]
    [SerializeField] private bool canInvertGravity;

    [Header("Dimensions")]
    [Tooltip("Room width in meters (X axis).")]
    [SerializeField] private float roomWidth = 16f;

    [Tooltip("Room depth in meters (Z axis).")]
    [SerializeField] private float roomDepth = 16f;

    [Tooltip("Room height in meters (Y axis).")]
    [SerializeField] private float roomHeight = 6f;

    [Tooltip("Use an authored physical envelope in prefab-root space instead of the legacy mesh union.")]
    [SerializeField] private bool usePlacementFootprint;
    [SerializeField] private Bounds placementFootprint;

    public bool TryGetPlacementFootprint(out Bounds footprint)
    {
        footprint = placementFootprint;
        Vector3 size = footprint.size;
        Vector3 center = footprint.center;
        return usePlacementFootprint &&
               size.x > 0f && size.y > 0f && size.z > 0f &&
               float.IsFinite(size.x) && float.IsFinite(size.y) && float.IsFinite(size.z) &&
               float.IsFinite(center.x) && float.IsFinite(center.y) && float.IsFinite(center.z);
    }

    [Header("Spawn Weight")]
    [Tooltip("Relative spawn weight. Higher values make this room appear more often. 1 = normal, 0.5 = half as common, 2 = twice as common.")]
    [Range(0.01f, 5f)]
    [SerializeField] private float spawnWeight = 1f;

    [Tooltip("Most copies of this room the generator places in one floor (main path + branches). 0 = unlimited. " +
             "When the cap is reached the generator tries other rooms first; if none of them fits, it still places this one, " +
             "so a cap never makes generation fail.")]
    [Min(0)]
    [SerializeField] private int maxInstancesPerFloor = 0;

    /// <summary>Display name for this room.</summary>
    public string RoomName => roomName;

    /// <summary>The room prefab to instantiate.</summary>
    public GameObject RoomPrefab => roomPrefab;

    /// <summary>Tags describing this room's purpose.</summary>
    public RoomTag[] RoomTags => roomTags;

    /// <summary>Difficulty tier (1-5).</summary>
    public int DifficultyTier => difficultyTier;

    /// <summary>Whether this room supports rotation shifting.</summary>
    public bool CanRotate => canRotate;

    /// <summary>Whether this room supports phase shifting.</summary>
    public bool CanPhase => canPhase;

    /// <summary>Whether this room supports gravity inversion.</summary>
    public bool CanInvertGravity => canInvertGravity;

    /// <summary>Room width in meters.</summary>
    public float RoomWidth => roomWidth;

    /// <summary>Room depth in meters.</summary>
    public float RoomDepth => roomDepth;

    /// <summary>Room height in meters.</summary>
    public float RoomHeight => roomHeight;

    /// <summary>Relative spawn weight for the generator. Higher = more common.</summary>
    public float SpawnWeight => spawnWeight;

    /// <summary>Soft cap on copies per generated floor; 0 = unlimited. See the field tooltip.</summary>
    public int MaxInstancesPerFloor => maxInstancesPerFloor;
}

/// <summary>
/// Tags describing a room's role in the reliquary graph.
/// </summary>
public enum RoomTag
{
    Entrance,
    Core,
    Puzzle,
    Hazard,
    Traversal,
    Altar,
    Vault,
    Corridor,
    Hub,
    Bridge
}
