using System.Collections;
using PurrLobby;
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
public partial class LevelSession : NetworkBehaviour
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
    private readonly SyncList<long> resolvedRoomActions = new SyncList<long>();
    private int roomActionSerial = -1;
    private readonly SyncList<long> openDoors = new SyncList<long>();
    private readonly SyncList<long> unlockedDoors = new SyncList<long>();
    private int doorSerial = -1;
    // Team keys for the current floor (TeamKeyring): (GeneratedSerial << 32) | key hash. Server writes, everyone reads.
    private readonly SyncList<long> teamKeys = new SyncList<long>();
    private int teamKeySerial = -1;
    // Room control values (IRoomControlHost, e.g. Crystal Grotto resonators): (GeneratedSerial << 32) | (room << 16) |
    // (control << 8) | value. Server writes, everyone reads; stays empty on floors without such a room.
    private readonly SyncList<long> roomControls = new SyncList<long>();
    private int roomControlSerial = -1;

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

    internal void RequestRoomAction(int room, int action)
    {
        var director = LevelDirector.Instance;
        if (!director) return;
        if (Networked) ResolveRoomActionServerRpc(director.GeneratedSerial, room, action);
        else
        {
            var mechanism = FindRoomAction(director, room, action);
            if (mechanism && mechanism.CanResolve) mechanism.Resolve(authoritative: true);
        }
    }

    private static long DoorKey(int serial, int edge) => ((long)serial << 32) | (uint)edge;

    internal bool UsesDoorNetwork(GeneratedRoomDoor door, int edge)
    {
        var director = LevelDirector.Instance;
        return Networked && director && director.Floor && director.Floor.GetGeneratedDoor(edge) == door;
    }

    internal void ReadGeneratedDoor(int edge, out bool open, out bool unlocked)
    {
        long key = DoorKey(LevelDirector.Instance.GeneratedSerial, edge);
        open = openDoors.Contains(key);
        unlocked = unlockedDoors.Contains(key);
    }

    internal void RequestDoorToggle(int edge, bool expectedOpen) =>
        ToggleGeneratedDoorServerRpc(LevelDirector.Instance.GeneratedSerial, edge, expectedOpen);

    [ServerRpc(requireOwnership: false)]
    private void ToggleGeneratedDoorServerRpc(int serial, int edge, bool expectedOpen, RPCInfo info = default)
    {
        var director = LevelDirector.Instance;
        if (!director || !director.Floor || serial != director.GeneratedSerial || LevelFlow.IsTravelling) return;
        var door = director.Floor.GetGeneratedDoor(edge);
        if (!door) return;
        foreach (var player in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
        {
            if (!player.isSpawned || player.owner != info.sender) continue;
            if (!door.CanReach(player.transform.position)) continue;
            bool wasLocked = door.IsLocked;
            if (!door.TryToggle(expectedOpen)) return;
            PrepareDoorState(serial);
            long key = DoorKey(serial, edge);
            if (expectedOpen) openDoors.Remove(key);
            else if (!openDoors.Contains(key)) openDoors.Add(key);
            if (wasLocked && !unlockedDoors.Contains(key)) unlockedDoors.Add(key);
            return;
        }
    }

    internal bool UnlockGeneratedDoor(int edge)
    {
        if (!isServer || LevelFlow.IsTravelling) return false;
        var director = LevelDirector.Instance;
        if (!director || !director.Floor) return false;
        var door = director.Floor.GetGeneratedDoor(edge);
        if (!door || !door.IsLocked) return false;
        int serial = director.GeneratedSerial;
        PrepareDoorState(serial);
        long key = DoorKey(serial, edge);
        if (!unlockedDoors.Contains(key)) unlockedDoors.Add(key);
        door.SetState(door.IsOpen, true);
        return true;
    }

    // Team keys (TeamKeyring)

    internal bool IsNetworked => Networked;

    private static long TeamKeyKey(int serial, string key) => ((long)serial << 32) | TeamKeyring.Hash(key);

    internal bool HasTeamKey(string key)
    {
        var director = LevelDirector.Instance;
        return director && director.GeneratedSerial >= 0 &&
            teamKeys.Contains(TeamKeyKey(director.GeneratedSerial, key));
    }

    /// <summary>Server only. Keys belong to the current floor serial, so they are gone on the next floor.</summary>
    internal bool ServerGrantTeamKey(string key)
    {
        if (!isServer || LevelFlow.IsTravelling) return false;
        var director = LevelDirector.Instance;
        if (!director || director.GeneratedSerial < 0) return false;
        int serial = director.GeneratedSerial;
        if (teamKeySerial != serial)
        {
            teamKeys.Clear();
            teamKeySerial = serial;
        }
        long entry = TeamKeyKey(serial, key);
        if (!teamKeys.Contains(entry)) teamKeys.Add(entry);
        return true;
    }

    internal void RequestDoorUnlock(int edge) =>
        UnlockGeneratedDoorServerRpc(LevelDirector.Instance.GeneratedSerial, edge);

    /// <summary>A player with the team key pressed E at a locked door: unlock (the key is kept) and open it.</summary>
    [ServerRpc(requireOwnership: false)]
    private void UnlockGeneratedDoorServerRpc(int serial, int edge, RPCInfo info = default)
    {
        var director = LevelDirector.Instance;
        if (!director || !director.Floor || serial != director.GeneratedSerial || LevelFlow.IsTravelling) return;
        var door = director.Floor.GetGeneratedDoor(edge);
        if (!door || !door.IsLocked || !HasTeamKey(door.RequiredKey)) return;
        foreach (var player in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
        {
            if (!player.isSpawned || player.owner != info.sender) continue;
            if (!door.CanReach(player.transform.position)) continue;
            if (!door.TryUnlockWithKey(door.RequiredKey)) return;
            long key = DoorKey(serial, edge);
            if (!openDoors.Contains(key)) openDoors.Add(key);
            door.SetState(true, true);
            return;
        }
    }

    private void PrepareDoorState(int serial)
    {
        if (doorSerial == serial) return;
        openDoors.Clear();
        unlockedDoors.Clear();
        doorSerial = serial;
    }

    internal bool IsRoomActionResolved(int room, int action)
    {
        var director = LevelDirector.Instance;
        return Networked && director &&
            resolvedRoomActions.Contains(RoomActionKey(director.GeneratedSerial, room, action));
    }

    private static long RoomActionKey(int serial, int room, int action) =>
        ((long)serial << 32) | ((long)room << 16) | (uint)action;

    private static TempleRoomAction FindRoomAction(LevelDirector director, int room, int action)
    {
        var instance = director.Floor.GetPlacedRoom(room);
        if (!instance) return null;
        var actions = instance.GetComponentsInChildren<TempleRoomAction>(true);
        return action >= 0 && action < actions.Length ? actions[action] : null;
    }

    [ServerRpc(requireOwnership: false)]
    private void ResolveRoomActionServerRpc(int serial, int room, int action, RPCInfo info = default)
    {
        var director = LevelDirector.Instance;
        if (!director || serial != director.GeneratedSerial || LevelFlow.IsTravelling) return;
        var mechanism = FindRoomAction(director, room, action);
        if (!mechanism || !mechanism.CanResolve) return;
        foreach (var player in FindObjectsByType<PlayerController>())
        {
            if (player.owner != info.sender) continue;
            Vector3 delta = player.transform.position - mechanism.InteractPoint;
            if (Mathf.Abs(delta.y) > 3f || new Vector2(delta.x, delta.z).sqrMagnitude > 9f) return;
            if (roomActionSerial != serial)
            {
                resolvedRoomActions.Clear();
                roomActionSerial = serial;
            }
            var key = RoomActionKey(serial, room, action);
            if (resolvedRoomActions.Contains(key)) return;
            resolvedRoomActions.Add(key);
            mechanism.Resolve(authoritative: true);
            return;
        }
    }

    // ── Room controls (IRoomControlHost) ───────────────────────────────────
    internal bool RoomControlsNetworked => Networked;

    private static long RoomControlPrefix(int serial, int room, int control) =>
        ((long)serial << 32) | ((long)(room & 0xFFFF) << 16) | ((long)(control & 0xFF) << 8);

    /// <summary>Synced value of a room control on the current floor, or -1 if unset / not networked.</summary>
    internal int GetRoomControl(int room, int control)
    {
        var director = LevelDirector.Instance;
        if (!Networked || !director) return -1;
        long prefix = RoomControlPrefix(director.GeneratedSerial, room, control);
        for (int i = 0; i < roomControls.Count; i++)
            if ((roomControls[i] & ~0xFFL) == prefix) return (int)(roomControls[i] & 0xFF);
        return -1;
    }

    internal void RequestRoomControl(int room, int control)
    {
        var director = LevelDirector.Instance;
        if (director && Networked) RoomControlServerRpc(director.GeneratedSerial, room, control);
    }

    [ServerRpc(requireOwnership: false)]
    private void RoomControlServerRpc(int serial, int room, int control, RPCInfo info = default)
    {
        var director = LevelDirector.Instance;
        if (!director || serial != director.GeneratedSerial || LevelFlow.IsTravelling) return;
        var instance = director.Floor.GetPlacedRoom(room);
        var host = instance ? instance.GetComponentInChildren<IRoomControlHost>(true) : null;
        if (host == null) return;
        foreach (var player in FindObjectsByType<PlayerController>())
            if (player.owner == info.sender) { host.ServerInteract(room, control, player.transform.position); return; }
    }

    /// <summary>Server only: set a room control value (0..255) for the current floor.</summary>
    internal void ServerSetRoomControl(int room, int control, int value)
    {
        var director = LevelDirector.Instance;
        if (!Networked || !isServer || !director) return;
        int serial = director.GeneratedSerial;
        if (roomControlSerial != serial) { roomControls.Clear(); roomControlSerial = serial; }
        long prefix = RoomControlPrefix(serial, room, control), key = prefix | (long)(value & 0xFF);
        for (int i = 0; i < roomControls.Count; i++)
            if ((roomControls[i] & ~0xFFL) == prefix) { roomControls[i] = key; return; }
        roomControls.Add(key);
    }

    /// <summary>Server only: resolve a room action without a player press (reward hook of a room puzzle). Once per floor.</summary>
    internal void ServerResolveRoomAction(int room, int action)
    {
        var director = LevelDirector.Instance;
        if (!Networked || !isServer || !director) return;
        var mechanism = FindRoomAction(director, room, action);
        if (!mechanism || mechanism.Resolved) return;
        int serial = director.GeneratedSerial;
        if (roomActionSerial != serial) { resolvedRoomActions.Clear(); roomActionSerial = serial; }
        var key = RoomActionKey(serial, room, action);
        if (resolvedRoomActions.Contains(key)) return;
        resolvedRoomActions.Add(key);
        mechanism.Resolve(authoritative: true);
    }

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

    private int runSeed;

#if UNITY_EDITOR
    public static string EditorRunCode { private get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEditorRunCode() => EditorRunCode = null;
#endif

    private int GetRunSeed()
    {
        if (runSeed != 0) return runSeed;

        var holder = FindAnyObjectByType<LobbyDataHolder>();
        string code = holder != null ? holder.CurrentLobby.GetProperty(RoomCode.RunKey) : null;
#if UNITY_EDITOR
        if (holder == null || !holder.CurrentLobby.IsValid)
            code = EditorRunCode;
#endif
        if (!RoomCode.TryNormalize(code, out code))
            code = RoomCode.RandomCode();

        runSeed = RoomCode.RunSeed(code);
        Debug.Log("[LevelSession] Run room code: " + code);
        return runSeed;
    }

    void ServerStart(LevelFlow.TravelKind kind, int levelIndex)
    {
        if (serverBusy) return;
        if (kind == LevelFlow.TravelKind.EnterFromHub && !HubPortalReady) return;
        serverBusy = true;
        serverSerial = Mathf.Max(serverSerial, LevelFlow.Current.serial) + 1;
        int run = kind == LevelFlow.TravelKind.ReturnToHub ? 0 : GetRunSeed();
        int seed = kind == LevelFlow.TravelKind.ReturnToHub ? 0 : RoomCode.FloorSeed(run, levelIndex);
        if (Networked) BeginTravelObserversRpc(serverSerial, (int)kind, levelIndex, seed, run);
        else LocalBegin(serverSerial, (int)kind, levelIndex, seed, run);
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
    // runSeed: every machine derives the run's Echo Realm plan from it (EchoRealmRunPlanner); 0 = none (test fixtures).
    [ObserversRpc(bufferLast: true)] private void BeginTravelObserversRpc(int serial, int kind, int levelIndex, int seed, int runSeed) => LocalBegin(serial, kind, levelIndex, seed, runSeed);

    void LocalBegin(int serial, int kind, int levelIndex, int seed, int runSeed)
    {
        var travel = new LevelFlow.Travel { serial = serial, kind = (LevelFlow.TravelKind)kind, levelIndex = levelIndex, seed = seed, runSeed = runSeed };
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
