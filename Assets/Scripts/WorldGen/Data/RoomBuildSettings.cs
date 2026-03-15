using UnityEngine;

/// <summary>
/// Shared construction settings for all rooms. Controls door dimensions,
/// wall thickness, and floor slab thickness. One asset referenced by every RoomShell.
/// </summary>
[CreateAssetMenu(fileName = "RoomBuildSettings", menuName = "Reliquary/Room Build Settings")]
public class RoomBuildSettings : ScriptableObject
{
    [Header("Door Dimensions")]
    [Tooltip("Width of every door opening in meters.")]
    [SerializeField] private float doorWidth = 3f;

    [Tooltip("Height of every door opening in meters.")]
    [SerializeField] private float doorHeight = 4f;

    [Header("Wall Construction")]
    [Tooltip("Thickness of walls in meters.")]
    [SerializeField] private float wallThickness = 0.5f;

    [Tooltip("Thickness of floor and ceiling slabs in meters.")]
    [SerializeField] private float floorThickness = 0.3f;

    /// <summary>Width of every door opening.</summary>
    public float DoorWidth => doorWidth;

    /// <summary>Height of every door opening.</summary>
    public float DoorHeight => doorHeight;

    /// <summary>Thickness of walls.</summary>
    public float WallThickness => wallThickness;

    /// <summary>Thickness of floor and ceiling slabs.</summary>
    public float FloorThickness => floorThickness;
}
