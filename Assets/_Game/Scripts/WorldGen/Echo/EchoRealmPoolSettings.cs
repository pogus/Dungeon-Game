using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Run-level pool of the big Echo Realm rooms (Grove, Grotto, Autumn, ...). Referenced from <see cref="LevelCatalog"/>.
/// Each run (one room code / run seed, all six levels) gets between <see cref="MinPerRun"/> and <see cref="MaxPerRun"/>
/// distinct Echo rooms, never the same one twice, chosen by weight and spread over the floors (one per floor while the
/// floors last). The choice is a pure function of the run seed, so every machine builds the same floors.
/// Add a room: add one entry with its RoomDefinition. Do NOT also put Echo rooms into a FloorConfig pool.
/// Planner: <see cref="EchoRealmRunPlanner"/>.
/// </summary>
[CreateAssetMenu(fileName = "EchoRealmPoolSettings", menuName = "Reliquary/Echo Realm Pool Settings")]
public class EchoRealmPoolSettings : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [Tooltip("The room's RoomDefinition (the final Studio version's Studio_Room_Def).")]
        public RoomDefinition room;
        [Tooltip("Untick to keep this room out of every run without removing the entry.")]
        public bool enabled = true;
        [Tooltip("Relative chance to be picked for a run. 2 = twice as likely as a room with 1. 0 = never.")]
        [Min(0f)] public float weight = 1f;
    }

    [Header("Master switch")]
    [Tooltip("Off = no Echo rooms in normal runs and the floors are exactly the old layouts.")]
    [SerializeField] private bool enabled = true;

    [Header("Echo rooms per run (a run = all six levels of one room code)")]
    [Tooltip("At least this many different Echo rooms in every run (clamped to the enabled rooms).")]
    [Min(0)] [SerializeField] private int minPerRun = 1;
    [Tooltip("At most this many different Echo rooms in a run (clamped to the enabled rooms and floors).")]
    [Min(0)] [SerializeField] private int maxPerRun = 6;
    [Tooltip("Typical count per run. The count is min + a binomial roll whose mean lands here. " +
             "2.5 with min 1 / max 6 gives mostly 2 or 3 (1: ~17%, 2: ~36%, 3: ~31%, 4: ~13%, 5+: ~3%).")]
    [Min(0f)] [SerializeField] private float averagePerRun = 2.5f;

    [Header("Rooms (one entry per Echo room)")]
    [Tooltip("Each room appears at most once per run. Order does not matter except as a tie-break.")]
    [SerializeField] private List<Entry> rooms = new List<Entry>();

    public bool Enabled => enabled;
    public int MinPerRun => minPerRun;
    public int MaxPerRun => maxPerRun;
    public float AveragePerRun => averagePerRun;
    public IReadOnlyList<Entry> Rooms => rooms;

    /// <summary>Every room listed (enabled or not). While planning is active none of them may come from a floor pool.</summary>
    public HashSet<RoomDefinition> AllRooms()
    {
        var set = new HashSet<RoomDefinition>();
        foreach (var e in rooms) if (e != null && e.room != null) set.Add(e.room);
        return set;
    }

#if UNITY_EDITOR
    /// <summary>Test hook: replaces the run-level numbers in memory (editor tests only; not saved unless the asset is).</summary>
    public void EditorSet(bool enabled, int min, int max, float average)
    {
        this.enabled = enabled; minPerRun = min; maxPerRun = max; averagePerRun = average;
    }
    public List<Entry> EditorRooms => rooms;
#endif
}
