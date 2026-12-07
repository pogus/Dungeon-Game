using System;
using UnityEngine;

/// <summary>
/// Shared, local state and events of the level flow (hub portal -> dungeon floor -> hub).
/// Pure C#: no networking here. <see cref="LevelSession"/> (hub, PurrNet) is the only writer in a networked
/// game and calls these methods on every machine through observers RPCs, so every machine sees the same values.
///
/// Hooks for other systems:
///  - <see cref="LevelCompleted"/>(levelIndex 0..5): a floor was finished (start room -> end room, objectives done).
///    The temple uses it through <see cref="TempleHeadLevelHook"/> (TempleHeadStates.Activate(index, true)).
///  - <see cref="HeadShotRequested"/>(levelIndex): raised when the players are back in the hub after completing a
///    level, for a future camera shot of that head lighting up (no camera is moved yet).
///  - <see cref="TravelStarted"/> / <see cref="TravelFinished"/>: transition begins / the players can move again.
/// Progress is session-only (not saved). A save system can read <see cref="IsCompleted"/> and call
/// <see cref="MarkCompleted"/> on load.
/// </summary>
public static class LevelFlow
{
    public const int LevelCount = 6;
    public const string LevelSceneName = "Level_Dungeon";

    public enum TravelKind : byte { EnterFromHub = 0, ContinueToNext = 1, ReturnToHub = 2 }

    [Serializable]
    public struct Travel
    {
        public int serial;        // increases with every travel; 0 = none yet
        public TravelKind kind;
        public int levelIndex;    // 0..5, the level being entered (unused for ReturnToHub)
        public int seed;          // floor seed, identical on every machine
        public int runSeed;       // run seed (Echo Realm plan); 0 = no run-level planning (tests, old callers)
    }

    static readonly bool[] completed = new bool[LevelCount];
    static int pendingHeadShot = -1;

    /// <summary>The latest travel order (set on every machine by LevelSession before the transition starts).</summary>
    public static Travel Current { get; private set; }

    /// <summary>True from the moment a travel starts until the arrival transition has finished on this machine.</summary>
    public static bool IsTravelling { get; private set; }

    /// <summary>True while this machine's screen is fully covered by the travel swirl (safe to change the world).</summary>
    public static bool ScreenCovered { get; set; }

    /// <summary>The level the players are in now, or -1 in the hub.</summary>
    public static int ActiveLevel { get; private set; } = -1;

    public static event Action<int> LevelCompleted;
    public static event Action<int> HeadShotRequested;
    public static event Action<Travel> TravelStarted;
    public static event Action<Travel> TravelFinished;

    public static bool IsCompleted(int levelIndex) => levelIndex >= 0 && levelIndex < LevelCount && completed[levelIndex];

    /// <summary>The first level that is not completed yet (what the hub portal opens), or LevelCount-1 if all are done.</summary>
    public static int NextLevelToPlay()
    {
        for (int i = 0; i < LevelCount; i++) if (!completed[i]) return i;
        return LevelCount - 1;
    }

    public static void BeginTravel(Travel travel)
    {
        Current = travel;
        IsTravelling = true;
        TravelStarted?.Invoke(travel);
    }

    /// <summary>Called on each machine when its own player has arrived and the screen is uncovered.</summary>
    public static void FinishTravel()
    {
        if (!IsTravelling) return;
        IsTravelling = false;
        ActiveLevel = Current.kind == TravelKind.ReturnToHub ? -1 : Current.levelIndex;
        TravelFinished?.Invoke(Current);
        if (ActiveLevel < 0 && pendingHeadShot >= 0)
        {
            int index = pendingHeadShot;
            pendingHeadShot = -1;
            HeadShotRequested?.Invoke(index);
        }
    }

    /// <summary>Marks a level completed (idempotent) and raises <see cref="LevelCompleted"/> the first time.</summary>
    public static void MarkCompleted(int levelIndex)
    {
        if (levelIndex < 0 || levelIndex >= LevelCount || completed[levelIndex]) return;
        completed[levelIndex] = true;
        pendingHeadShot = levelIndex;
        Debug.Log("[LevelFlow] Level " + (levelIndex + 1) + " completed.");
        LevelCompleted?.Invoke(levelIndex);
    }

    /// <summary>Test/editor reset. Clears progress and travel state (not the temple's own serialized flags).</summary>
    public static void ResetSession()
    {
        Array.Clear(completed, 0, completed.Length);
        pendingHeadShot = -1;
        IsTravelling = false;
        ScreenCovered = false;
        ActiveLevel = -1;
        Current = default;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        ResetSession();
        LevelCompleted = null; HeadShotRequested = null; TravelStarted = null; TravelFinished = null;
    }
}
