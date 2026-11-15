using UnityEngine;

/// <summary>
/// Hub hook between the level flow and the temple: a completed level lights its head
/// (LevelFlow.LevelCompleted(i) -> TempleHeadStates.Activate(i, true), head i = level i+1).
///
/// Camera shot (planned, not built): LevelFlow.HeadShotRequested(i) fires once the players are back in the hub
/// after completing level i. The shot is meant to cut (slow fade, no flash) to <see cref="headShotAnchors"/>[i],
/// hold ~3 s on the head while it brightens, and fade back to the player camera. Anchors can be filled in later;
/// until then the request is only logged.
/// Note: heads render only after the P6 awakening timeline has reached their appearsAt time, so a head lit while
/// the temple is dormant is stored (levelProgress) and shows once the temple awakens.
/// </summary>
public class TempleHeadLevelHook : MonoBehaviour
{
    [SerializeField] private TempleHeadStates heads;
    [Tooltip("Optional camera poses for the future head-lighting shot, one per head (index = level).")]
    [SerializeField] private Transform[] headShotAnchors = new Transform[LevelFlow.LevelCount];

    void OnEnable()
    {
        LevelFlow.LevelCompleted += OnLevelCompleted;
        LevelFlow.HeadShotRequested += OnHeadShot;
    }

    void OnDisable()
    {
        LevelFlow.LevelCompleted -= OnLevelCompleted;
        LevelFlow.HeadShotRequested -= OnHeadShot;
    }

    void OnLevelCompleted(int levelIndex)
    {
        if (heads == null) heads = FindAnyObjectByType<TempleHeadStates>();
        if (heads == null) { Debug.LogWarning("[TempleHeadLevelHook] No TempleHeadStates in the hub."); return; }
        heads.Activate(levelIndex, true);
        Debug.Log($"[TempleHeadLevelHook] Level {levelIndex + 1} done: temple head {levelIndex} lit.");
    }

    void OnHeadShot(int levelIndex)
    {
        Transform a = headShotAnchors != null && levelIndex < headShotAnchors.Length ? headShotAnchors[levelIndex] : null;
        Debug.Log($"[TempleHeadLevelHook] Head shot requested for head {levelIndex} (anchor {(a != null ? a.name : "none")}); camera shot not built yet.");
    }
}
