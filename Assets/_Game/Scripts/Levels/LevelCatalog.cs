using UnityEngine;

/// <summary>
/// The six levels of the Reliquary: one FloorConfig per level (one floor configuration = one level = one temple head).
/// Every config shares the fixed green start room and red end room; they differ in pool, path length and branching.
/// Add a level: make a FloorConfig (Create > Reliquary > Floor Config, set Start/End room), put it in this list.
/// </summary>
[CreateAssetMenu(fileName = "LevelCatalog", menuName = "Reliquary/Level Catalog")]
public class LevelCatalog : ScriptableObject
{
    [Tooltip("Index 0 = level 1 = temple head 0.")]
    [SerializeField] private FloorConfig[] levels = new FloorConfig[LevelFlow.LevelCount];

    [Tooltip("Run-level pool of the big Echo Realm rooms (min/max per run, per-room weight + enabled). " +
             "Empty = no Echo rooms, old layouts. (B10: the settings have no master switch; planning is always on.)")]
    [SerializeField] private EchoRealmPoolSettings echoRealms;
    public EchoRealmPoolSettings EchoRealms => echoRealms;

    public int Count => levels != null ? levels.Length : 0;

    public FloorConfig Get(int levelIndex)
    {
        if (levels == null || levels.Length == 0) return null;
        return levels[Mathf.Clamp(levelIndex, 0, levels.Length - 1)];
    }
}
