using System.Collections;
using PurrNet;
using PurrNet.Modules;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Hub-side driver of the level flow (lives in Lobby_scene, which stays loaded the whole session).
///
/// Network model (PurrNet), host-authoritative:
///  - Any player asks with a ServerRpc (requireOwnership: false; nobody owns this scene object).
///  - The server picks level + seed and sends one ObserversRpc (BeginTravel) to everyone, the host included.
///  - Every machine then runs the same local sequence: swirl covers the screen, wait for the floor, move ITS OWN
///    player (PLAYER_master's NetworkTransform is owner-authoritative, so each owner teleports itself), uncover.
///  - The server loads Level_Dungeon additively through PurrNet's scene module (clients follow public scenes) after
///    the cover time, and unloads it again on return. The level scene has no network objects: every machine builds
///    the floor itself from the shared seed (GraphGenerator is deterministic for config + seed).
/// Offline (no network running, e.g. a plain editor test) the same sequence runs locally with SceneManager.
/// </summary>
public class LevelSession : NetworkBehaviour
{
    public static LevelSession Instance { get; private set; }

    [Tooltip("Where players stand after returning from a level (in front of the big portal, facing the village).")]
    [SerializeField] private Transform hubReturnPoint;
    [Tooltip("Reliquary/Portal/Swirl material used by the screen transition.")]
    [SerializeField] private Material overlayMaterial;
    [SerializeField, Min(1f)] private float coverSeconds = 1.8f;
    [SerializeField, Min(1f)] private float uncoverSeconds = 2.2f;
    [Tooltip("Max seconds a machine waits for the level floor before giving up and uncovering.")]
    [SerializeField] private float arrivalTimeout = 25f;

    int serverSerial;
    bool serverBusy;
    Coroutine localRoutine;

    public Transform HubReturnPoint => hubReturnPoint;

    void Awake() { Instance = this; }

    protected override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        base.OnDestroy();
    }

    bool Networked => isSpawned;
    bool HubPortalReady => GetComponentInChildren<HubPortalEntrance>() is { } entrance && entrance.IsReady;

    // ── Requests (any machine) ─────────────────────────────────────────────

    /// <summary>Walked into the big hub portal.</summary>
    public void RequestEnter() { if (LevelFlow.IsTravelling) return; if (Networked) EnterServerRpc(); else ServerStart(LevelFlow.TravelKind.EnterFromHub, LevelFlow.NextLevelToPlay()); }

    /// <summary>Red room: go on to the next level.</summary>
    public void RequestContinue() { if (LevelFlow.IsTravelling) return; if (Networked) ContinueServerRpc(); else ServerContinue(); }

    /// <summary>Red room: end the adventure, back to the village.</summary>
    public void RequestReturn() { if (LevelFlow.IsTravelling) return; if (Networked) ReturnServerRpc(); else ServerStart(LevelFlow.TravelKind.ReturnToHub, LevelFlow.ActiveLevel); }

    /// <summary>A player reached the red end room of the active level (objectives hook: LevelDirector.CanComplete).</summary>
    public void RequestComplete(int levelIndex) { if (Networked) CompleteServerRpc(levelIndex); else LevelFlow.MarkCompleted(levelIndex); }

    [ServerRpc(requireOwnership: false)] private void EnterServerRpc() => ServerStart(LevelFlow.TravelKind.EnterFromHub, LevelFlow.NextLevelToPlay());
    [ServerRpc(requireOwnership: false)] private void ContinueServerRpc() => ServerContinue();
    [ServerRpc(requireOwnership: false)] private void ReturnServerRpc() => ServerStart(LevelFlow.TravelKind.ReturnToHub, LevelFlow.ActiveLevel);
    [ServerRpc(requireOwnership: false)] private void CompleteServerRpc(int levelIndex)
    {
        if (levelIndex < 0 || levelIndex >= LevelFlow.LevelCount || LevelFlow.IsCompleted(levelIndex)) return;
        CompletedObserversRpc(levelIndex);
    }

    [ObserversRpc] private void CompletedObserversRpc(int levelIndex) => LevelFlow.MarkCompleted(levelIndex);

    // ── Server side ────────────────────────────────────────────────────────

    void ServerContinue()
    {
        int next = LevelFlow.ActiveLevel + 1;
        if (LevelFlow.ActiveLevel < 0 || next >= LevelFlow.LevelCount) { ServerStart(LevelFlow.TravelKind.ReturnToHub, LevelFlow.ActiveLevel); return; }
        ServerStart(LevelFlow.TravelKind.ContinueToNext, next);
    }

    void ServerStart(LevelFlow.TravelKind kind, int levelIndex)
    {
        if (serverBusy) return;
        if (kind == LevelFlow.TravelKind.EnterFromHub && !HubPortalReady) return;
        serverBusy = true;
        serverSerial = Mathf.Max(serverSerial, LevelFlow.Current.serial) + 1;
        int seed = new System.Random(unchecked(System.Environment.TickCount * 31 + serverSerial)).Next(1, int.MaxValue);
        if (Networked) BeginTravelObserversRpc(serverSerial, (int)kind, levelIndex, seed);
        else LocalBegin(serverSerial, (int)kind, levelIndex, seed);
        StartCoroutine(ServerSceneWork(kind));
    }

    IEnumerator ServerSceneWork(LevelFlow.TravelKind kind)
    {
        // Load/unload only once the screens are covered, so nobody sees the world change.
        yield return new WaitForSecondsRealtime(coverSeconds + 0.1f);
        Scene level = SceneManager.GetSceneByName(LevelFlow.LevelSceneName);
        if (kind == LevelFlow.TravelKind.EnterFromHub && !level.isLoaded)
        {
            if (Networked && NetworkManager.main != null)
                NetworkManager.main.sceneModule.LoadSceneAsync(LevelFlow.LevelSceneName,
                    new PurrSceneSettings { mode = LoadSceneMode.Additive, isPublic = true });
            else
                SceneManager.LoadSceneAsync(LevelFlow.LevelSceneName, LoadSceneMode.Additive);
        }
        else if (kind == LevelFlow.TravelKind.ReturnToHub && level.isLoaded)
        {
            // Every machine has moved its player out by now (it teleports right after its own cover).
            yield return new WaitForSecondsRealtime(0.5f);
            if (Networked && NetworkManager.main != null) NetworkManager.main.sceneModule.UnloadSceneAsync(level);
            else SceneManager.UnloadSceneAsync(level);
        }
        yield return new WaitForSecondsRealtime(uncoverSeconds + 0.5f);
        serverBusy = false;
    }

    // ── Every machine ──────────────────────────────────────────────────────

    // New observers also need the latest seed and serial to reconstruct the public dungeon scene.
    [ObserversRpc(bufferLast: true)] private void BeginTravelObserversRpc(int serial, int kind, int levelIndex, int seed) => LocalBegin(serial, kind, levelIndex, seed);

    void LocalBegin(int serial, int kind, int levelIndex, int seed)
    {
        var travel = new LevelFlow.Travel { serial = serial, kind = (LevelFlow.TravelKind)kind, levelIndex = levelIndex, seed = seed };
        LevelFlow.BeginTravel(travel);
        if (localRoutine != null) StopCoroutine(localRoutine);
        localRoutine = StartCoroutine(LocalTravel(travel));
    }

    IEnumerator LocalTravel(LevelFlow.Travel travel)
    {
        var overlay = TravelOverlay.Get(overlayMaterial);
        yield return overlay.Cover(coverSeconds);
        LevelFlow.ScreenCovered = true;

        PlayerController me = LocalPlayer();
        if (travel.kind == LevelFlow.TravelKind.ReturnToHub)
        {
            if (me != null && hubReturnPoint != null)
            {
                me.TestTeleport(hubReturnPoint.position, hubReturnPoint.eulerAngles.y);
                SnapCamera(hubReturnPoint.eulerAngles.y);
            }
            yield return new WaitForSecondsRealtime(0.4f);
        }
        else
        {
            float waited = 0f;
            while ((LevelDirector.Instance == null || LevelDirector.Instance.GeneratedSerial != travel.serial) && waited < arrivalTimeout)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            if (LevelDirector.Instance != null && LevelDirector.Instance.GeneratedSerial == travel.serial)
                LevelDirector.Instance.ArriveLocal(me);
            else
                Debug.LogError($"[LevelSession] Level floor not ready after {arrivalTimeout} s (travel {travel.serial}).");
            yield return new WaitForSecondsRealtime(0.3f);
        }

        LevelFlow.ScreenCovered = false;
        yield return overlay.Uncover(uncoverSeconds);
        LevelFlow.FinishTravel();
        localRoutine = null;
    }

    /// <summary>The player this machine owns (the camera's player), or null.</summary>
    public static PlayerController LocalPlayer()
    {
        foreach (var pc in FindObjectsByType<PlayerController>())
            if (pc.isOwner) return pc;
        return null;
    }

    public static void SnapCamera(float yaw)
    {
        var cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (cam != null) cam.SnapBehind(yaw);
    }
}
