using System;
using System.Collections;
using System.Collections.Generic;
using PurrLobby;
using UnityEngine;

/// <summary>
/// Runs a level inside the Level_Dungeon scene (one scene reused for levels 1-6; level index + seed + config come
/// from <see cref="LevelFlow.Current"/>). Plain MonoBehaviour, no network objects: every machine builds the same floor
/// from the shared seed and only ever moves its own player.
///
/// Per generated floor it adds: the arrival portal pose in the green start room, a light per room, and in the red end
/// room two choice pedestals (continue to the next level / return to the village) under hanging swirls.
/// Reaching the end room completes the level (hook: <see cref="CanComplete"/> lets future objectives veto that).
/// </summary>
public class LevelDirector : MonoBehaviour
{
    public static LevelDirector Instance { get; private set; }

    /// <summary>
    /// Objectives hook. Null = reaching the red room completes the level. Set it to a function that returns false
    /// while a level's objectives are unfinished; the end-room check asks again every frame.
    /// </summary>
    public static Func<int, bool> CanComplete;

    [SerializeField] private FloorManager floorManager;
    [SerializeField] private ReliquaryEntrance entrance;
    [SerializeField] private LevelCatalog catalog;
    [Header("Portal looks (Reliquary/Portal/Swirl)")]
    [SerializeField] private Material arrivalPortalMaterial;
    [SerializeField] private Material continuePortalMaterial;
    [SerializeField] private Material returnPortalMaterial;
    [SerializeField] private Material moteMaterial;
    [SerializeField] private Material pedestalMaterial;
    [Header("Arrival")]
    [SerializeField] private float portalBackOffset = 5f;
    [SerializeField] private float portalHeight = 2.1f;
    [SerializeField] private float portalSize = 3.4f;
    [Tooltip("Seconds the player is held inside the arrival swirl before being thrown out (screen uncovers meanwhile).")]
    [SerializeField] private float holdInPortal = 1.1f;
    [SerializeField] private Vector3 launchVelocity = new Vector3(0f, 4.5f, 6.5f); // local: y up, z out of the portal
    [Header("Safety")]
    [SerializeField] private float killDepth = 40f;
    [Header("Editor test (scene played on its own)")]
    [SerializeField] private bool generateWhenAlone = true;
    [SerializeField] private int aloneLevel = 0;
    [SerializeField] private int aloneSeed = 12345;

    public int GeneratedSerial { get; private set; } = -1;
    public int LevelIndex { get; private set; } = -1;
    public FloorManager Floor => floorManager;
    public Vector3 ArrivalPosition => arrivalPos;
    public float ArrivalYaw => arrivalYaw;
    public Bounds EndZone => endZone;
    public bool HasEndRoom => hasEnd;

    Vector3 arrivalPos, portalPos, arrivalFwd;
    float arrivalYaw;
    Bounds endZone;
    bool hasEnd;
    int completedSerial = -1;
    Transform extras;
    PlayerController me;
    float nextFind;
    Coroutine arrivalRoutine;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        if (generateWhenAlone && LevelSession.Instance == null && !LevelFlow.IsTravelling)
            Generate(aloneLevel, aloneSeed, 0);
    }

    void Update()
    {
        var cur = LevelFlow.Current;
        if (LevelFlow.IsTravelling && LevelFlow.ScreenCovered && cur.kind != LevelFlow.TravelKind.ReturnToHub
            && cur.serial != GeneratedSerial)
            Generate(cur.levelIndex, cur.seed, cur.serial, cur.runSeed);

        if (Time.unscaledTime >= nextFind) { nextFind = Time.unscaledTime + 0.5f; me = LevelSession.LocalPlayer(); }
        if (me == null || GeneratedSerial < 0) return;
        Vector3 p = me.transform.position;

        // Fell out of the floor (an unsealed gap, a bug): back to the start room.
        if (p.y < entrance.EntryPosition.y - killDepth && !LevelFlow.IsTravelling)
        {
            me.TestTeleport(arrivalPos + arrivalFwd * 2f, arrivalYaw);
            LevelSession.SnapCamera(arrivalYaw);
        }

        if (hasEnd && completedSerial != GeneratedSerial && !LevelFlow.IsTravelling && endZone.Contains(p)
            && (CanComplete == null || CanComplete(LevelIndex)))
        {
            completedSerial = GeneratedSerial;
            if (LevelSession.Instance != null) LevelSession.Instance.RequestComplete(LevelIndex);
            else LevelFlow.MarkCompleted(LevelIndex);
        }
    }

    /// <summary>Builds the floor for a level. Same (level, seed) gives the same floor on every machine.</summary>
    public void Generate(int levelIndex, int seed, int serial) => Generate(levelIndex, seed, serial, 0);

    /// <summary>
    /// Builds the floor for a level of a run. <paramref name="runSeed"/> != 0 adds the run's Echo Realm rooms for this
    /// level (<see cref="EchoRealmRunPlanner"/>, same plan on every machine); 0 = the plain floor.
    /// </summary>
    public void Generate(int levelIndex, int seed, int serial, int runSeed)
    {
        FloorConfig cfg = catalog != null ? catalog.Get(levelIndex) : null;
        if (cfg == null) { Debug.LogError($"[LevelDirector] No FloorConfig for level {levelIndex}."); GeneratedSerial = serial; return; }

        if (arrivalRoutine != null) { StopCoroutine(arrivalRoutine); arrivalRoutine = null; }
        if (extras != null) { if (Application.isPlaying) Destroy(extras.gameObject); else DestroyImmediate(extras.gameObject); } // edit-mode preview
        extras = new GameObject("_LevelExtras").transform;
        extras.SetParent(transform, false);

        IReadOnlyList<RoomDefinition> echoRooms = null;
        ICollection<RoomDefinition> echoExcluded = null;
        EchoRealmRunPlanner.Plan plan = PlanFor(runSeed);
        if (plan != null)
        {
            if (RoomCode.FloorSeed(runSeed, levelIndex) == seed)
            {
                echoRooms = plan.ForLevel(levelIndex);
                echoExcluded = catalog.EchoRealms.AllRooms();
            }
            else Debug.LogWarning($"[LevelDirector] Floor seed {seed} is not run {runSeed}'s level {levelIndex + 1}; no Echo rooms.");
        }
        floorManager.GenerateFloor(cfg, seed, echoRooms, echoExcluded);
        CurrentEchoRooms = echoRooms != null ? echoRooms : System.Array.Empty<RoomDefinition>();
        LevelIndex = levelIndex;
        completedSerial = -1;

        BuildStart();
        BuildEnd(levelIndex);
        AddRoomLights();
        GeneratedSerial = serial;
        Debug.Log($"[LevelDirector] Level {levelIndex + 1} ready (seed {seed}, travel {serial}, end room {hasEnd}).");
    }

    /// <summary>Echo Realm rooms forced onto the current floor (empty when none).</summary>
    public IReadOnlyList<RoomDefinition> CurrentEchoRooms { get; private set; } = System.Array.Empty<RoomDefinition>();

    static EchoRealmRunPlanner.Plan cachedPlan;
    static EchoRealmPoolSettings cachedSettings;
    static LevelCatalog cachedCatalog;

    /// <summary>The run's Echo Realm plan (cached per run seed). Null only without settings or for run seed 0, which is the
    /// internal "no plan" path the two-peer room fixtures use (not a user setting).</summary>
    public EchoRealmRunPlanner.Plan PlanFor(int runSeed)
    {
        EchoRealmPoolSettings settings = catalog != null ? catalog.EchoRealms : null;
        if (runSeed == 0 || settings == null) return null;
        if (cachedPlan != null && cachedPlan.RunSeed == runSeed && cachedSettings == settings && cachedCatalog == catalog)
            return cachedPlan;

        HashSet<RoomDefinition> excluded = settings.AllRooms();
        ReliquaryEntrance e = floorManager.Entrance;
        Vector3 pos = e != null ? e.EntryPosition : Vector3.zero, fwd = e != null ? e.EntryForward : Vector3.forward;
        cachedPlan = EchoRealmRunPlanner.Build(settings, catalog.Count, runSeed, (lv, rooms) =>
        {
            FloorConfig c = catalog.Get(lv);
            return EchoRealmRunPlanner.GraphFits(c, RoomCode.FloorSeed(runSeed, lv), pos, fwd,
                floorManager.ExclusionZonesFor(c), rooms, excluded);
        });
        cachedSettings = settings; cachedCatalog = catalog;
        foreach (string w in cachedPlan.Warnings) Debug.LogWarning("[LevelDirector] " + w);
        Debug.Log("[LevelDirector] Echo Realms plan, " + cachedPlan.Describe());
        return cachedPlan;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetPlanCache() { cachedPlan = null; cachedSettings = null; cachedCatalog = null; }

    void BuildStart()
    {
        Vector3 fwd = Flat(entrance.EntryForward);
        Vector3 center = floorManager.StartRoomInstance != null
            ? floorManager.StartRoomInstance.transform.position
            : entrance.EntryPosition - fwd * 8f;
        arrivalFwd = fwd;
        arrivalYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        portalPos = center - fwd * portalBackOffset + Vector3.up * portalHeight;
        arrivalPos = portalPos - Vector3.up * 1.0f;   // feet a metre under the swirl's centre: the body sits in it
    }

    void BuildEnd(int levelIndex)
    {
        GameObject end = floorManager.EndRoomInstance;
        hasEnd = end != null;
        if (!hasEnd) { Debug.LogWarning("[LevelDirector] This floor has no end room."); return; }

        Vector3 c = end.transform.position;
        var socket = end.GetComponentInChildren<ConnectionSocket>();
        Vector3 toDoor = socket != null ? Flat(socket.transform.position - c) : -Flat(end.transform.forward);
        Vector3 back = -toDoor;
        Vector3 right = Vector3.Cross(Vector3.up, back);

        RoomDefinition def = floorManager.ActiveConfig != null ? floorManager.ActiveConfig.EndRoom : null;
        float w = def != null ? def.RoomWidth : 16f, d = def != null ? def.RoomDepth : 16f, h = def != null ? def.RoomHeight : 6f;
        float half = Mathf.Min(w, d) * 0.5f - 0.75f;
        endZone = new Bounds(c + Vector3.up * (h * 0.5f), new Vector3(half * 2f, h, half * 2f));

        bool last = levelIndex >= LevelFlow.LevelCount - 1;
        Vector3 basePos = c + back * 4.5f;
        if (!last)
            MakeChoice(LevelChoice.Kind.Continue, basePos - right * 3.2f, back, continuePortalMaterial,
                "Continue to level " + (levelIndex + 2));
        MakeChoice(LevelChoice.Kind.Return, last ? basePos : basePos + right * 3.2f, back, returnPortalMaterial,
            last ? "All six levels done: return to the village" : "End the adventure: return to the village");
    }

    void MakeChoice(LevelChoice.Kind kind, Vector3 pos, Vector3 back, Material swirl, string label)
    {
        var root = new GameObject("Choice_" + kind);
        root.transform.SetParent(extras, false);
        root.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-back)); // faces the room

        var ped = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ped.name = "Pedestal";
        ped.transform.SetParent(root.transform, false);
        ped.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        ped.transform.localScale = new Vector3(1.1f, 1.1f, 1.1f);
        if (pedestalMaterial != null) ped.GetComponent<Renderer>().sharedMaterial = pedestalMaterial;

        if (swirl != null)
        {
            var disk = ArrivalPortal.MakeDisk("Swirl", root.transform, swirl, 2.2f);
            disk.transform.localPosition = new Vector3(0f, 2.9f, 0f);
            disk.AddComponent<SwirlSpinner>();
        }

        var text = new GameObject("Label").AddComponent<TextMesh>();
        text.transform.SetParent(root.transform, false);
        text.transform.localPosition = new Vector3(0f, 1.35f, -0.62f);
        text.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        text.text = label;
        text.anchor = TextAnchor.LowerCenter;
        text.alignment = TextAlignment.Center;
        text.characterSize = 0.06f;
        text.fontSize = 48;
        text.color = new Color(0.95f, 0.92f, 0.85f);

        var choice = root.AddComponent<LevelChoice>();
        choice.Configure(kind, kind == LevelChoice.Kind.Continue ? "E - " + label : "E - Return to the village",
            new Vector3(0f, 0f, 0f));
    }

    void AddRoomLights()
    {
        Transform rooms = floorManager.transform.Find("_GeneratedRooms");
        if (rooms == null) return;
        foreach (Transform room in rooms)
        {
            if (!room.name.StartsWith("Room_")) continue;
            if (room.TryGetComponent<Shirel.EchoRealms.EchoRealmRoom>(out var echo) && echo.OwnsRoomLights) continue;
            var l = new GameObject("RoomLight").AddComponent<Light>();
            l.transform.SetParent(extras, false);
            l.transform.position = room.position + Vector3.up * 4.2f;
            l.type = LightType.Point;
            l.range = 16f;
            l.intensity = 2.2f;
            l.color = new Color(1f, 0.94f, 0.84f);
            l.shadows = LightShadows.None;
        }
    }

    /// <summary>
    /// Called by LevelSession on every machine for its own player while the screen is covered: the arrival swirl opens
    /// in the green room, holds the player in it while the screen clears, then throws the player out and dissolves.
    /// </summary>
    public void ArriveLocal(PlayerController player)
    {
        Quaternion rot = Quaternion.LookRotation(arrivalFwd);
        ArrivalPortal.Spawn(extras, portalPos, rot, portalSize, arrivalPortalMaterial, moteMaterial);
        if (player == null) return;
        if (arrivalRoutine != null) StopCoroutine(arrivalRoutine);
        arrivalRoutine = StartCoroutine(HoldThenThrow(player));
    }

    IEnumerator HoldThenThrow(PlayerController player)
    {
        player.TestTeleport(arrivalPos, arrivalYaw);
        LevelSession.SnapCamera(arrivalYaw);
        float t = 0f;
        while (t < holdInPortal && player != null)
        {
            player.TestTeleport(arrivalPos, arrivalYaw); // hover inside the swirl, no gravity build-up
            yield return new WaitForFixedUpdate();
            t += Time.fixedDeltaTime;
        }
        if (player != null)
        {
            Vector3 v = arrivalFwd * launchVelocity.z + Vector3.up * launchVelocity.y;
            player.TeleportAndLaunch(arrivalPos, arrivalYaw, v);
        }
        arrivalRoutine = null;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }
}
