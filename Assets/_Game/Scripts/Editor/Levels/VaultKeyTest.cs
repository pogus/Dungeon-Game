using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Vault key verification (Docs/Hub/RoomStories/VAULT_KEY.md).
/// WireCacheV04(): adds VaultKeyReward to the Keeper's Cache v04 chest and hooks GrantKey into its onAuthoritativeResolve.
/// Structural(seeds): pure-data lock statistics over Levels 1-3 (real pools) and in-memory pool COPIES with Cache v04 added.
/// AuditCopies(seeds): WorldGenAuditV9 over the pool copies.
/// FindLockedFloors(level, seeds): pool-copy floors with a locked vault (walk candidates).
/// BeginWalk(level, seed, record): Play walk with PLAYER_master on that generated floor: locked door stays shut, solve the Cache,
///   key rises + HUD, back to the vault, open it, walk through. Captures + walkthrough frames.
/// </summary>
public static class VaultKeyTest
{
    const string CacheDir = "Assets/_Game/Rooms/StudioDrafts/20261128000000000000000000000002/v04/";
    const string CachePrefab = CacheDir + "Studio_Room.prefab";
    const string CacheDef = CacheDir + "Definitions/Studio_Room_Def.asset";
    const string RoutePath = "Library/RoomStudio/20261128000000000000000000000002/route-v04.json";
    const string TestScene = "Assets/_Game/Rooms/_Tests/VaultKey/VaultKeyPlayTest.unity";
    public const string Out = "Docs/Hub/RoomStories/captures/vaultkey";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string F(float v) => v.ToString("0.##", Inv);
    static string V(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";
    static readonly Vector3 EntryPos = new Vector3(0f, -5000f, 0f);
    static int Seed(int li, int k) => 1000 + li * 7919 + k * 104729; // = MaxInstancesTest / WorldGenAuditV9

    // ───────────────────────────── wiring ─────────────────────────────

    public static string WireCacheV04()
    {
        var root = PrefabUtility.LoadPrefabContents(CachePrefab);
        try
        {
            var chest = root.transform.Find("Studio Design/Open chest");
            if (!chest) return "chest action not found";
            var action = chest.GetComponent<TempleRoomAction>();
            var reward = chest.GetComponent<VaultKeyReward>();
            string note = "existing";
            if (!reward)
            {
                reward = chest.gameObject.AddComponent<VaultKeyReward>();
                note = "added";
            }
            var so = new SerializedObject(reward);
            so.FindProperty("source").objectReferenceValue = action;
            so.FindProperty("riseFrom").objectReferenceValue = chest;
            so.FindProperty("keyId").stringValue = TeamKeyring.VaultKey;
            so.ApplyModifiedPropertiesWithoutUndo();
            var field = typeof(TempleRoomAction).GetField("onAuthoritativeResolve", BindingFlags.Instance | BindingFlags.NonPublic);
            var ev = (UnityEngine.Events.UnityEvent)field.GetValue(action);
            if (ev == null) { ev = new UnityEngine.Events.UnityEvent(); field.SetValue(action, ev); }
            bool hooked = false;
            for (int i = 0; i < ev.GetPersistentEventCount(); i++)
                if (ev.GetPersistentTarget(i) == reward && ev.GetPersistentMethodName(i) == nameof(VaultKeyReward.GrantKey)) hooked = true;
            if (!hooked) UnityEventTools.AddVoidPersistentListener(ev, reward.GrantKey);
            EditorUtility.SetDirty(action);
            PrefabUtility.SaveAsPrefabAsset(root, CachePrefab);
            return "reward " + note + ", listener " + (hooked ? "existing" : "added") + ", calls " + ev.GetPersistentEventCount();
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ───────────────────────────── structure ─────────────────────────────

    static FloorConfig Load(int i) => AssetDatabase.LoadAssetAtPath<FloorConfig>($"Assets/_Game/Levels/Level0{i}_FloorConfig.asset");

    /// <summary>In-memory copy of a level's pool with Cache v04 appended (never saved).</summary>
    public static FloorConfig PoolCopy(int level)
    {
        var cfg = Object.Instantiate(Load(level));
        cfg.name = $"Level0{level}_VaultKeyCopy (memory)";
        cfg.hideFlags = HideFlags.DontSave;
        var so = new SerializedObject(cfg);
        var pool = so.FindProperty("roomPool");
        pool.arraySize++;
        pool.GetArrayElementAtIndex(pool.arraySize - 1).objectReferenceValue = AssetDatabase.LoadAssetAtPath<RoomDefinition>(CacheDef);
        so.ApplyModifiedPropertiesWithoutUndo();
        return cfg;
    }

    static int[] Degrees(ReliquaryGraph g)
    {
        var d = new int[g.Nodes.Count];
        foreach (var e in g.Edges) if (e.IsActive) { d[e.SourceNodeId]++; d[e.TargetNodeId]++; }
        return d;
    }

    /// <summary>Independent check of FloorManager.ComputeVaultLocks per floor (own BFS).</summary>
    public static string Structural(int seeds)
    {
        var sb = new StringBuilder();
        sb.AppendLine("config | floors | old-rule floors with locked vaults (doors) | new floors with locked vaults (doors) | floors with a key room | locked but no reachable key | key behind a lock | key rooms not on floor-with-lock");
        bool log = Debug.unityLogger.logEnabled;
        try
        {
            Debug.unityLogger.logEnabled = false;
            for (int li = 1; li <= 3; li++)
                foreach (bool copy in new[] { false, true })
                {
                    var cfg = copy ? PoolCopy(li) : Load(li);
                    int floors = 0, oldFloors = 0, oldDoors = 0, newFloors = 0, newDoors = 0, keyFloors = 0, lockedNoKey = 0, keyBehind = 0, keyNoLock = 0;
                    for (int k = 0; k < seeds; k++)
                    {
                        var g = GraphGenerator.Generate(cfg, EntryPos, Vector3.forward, null, Seed(li - 1, k));
                        if (g.Nodes.Count == 0) continue;
                        floors++;
                        var deg = Degrees(g);
                        int od = 0;
                        foreach (var e in g.Edges)
                        {
                            if (!e.IsActive) continue;
                            if (OldVault(g.Nodes[e.SourceNodeId], deg, cfg) || OldVault(g.Nodes[e.TargetNodeId], deg, cfg)) od++;
                        }
                        if (cfg.LockDeadEndVaults && cfg.StartRoom && cfg.EndRoom && od > 0) { oldFloors++; oldDoors += od; }
                        var locked = FloorManager.ComputeVaultLocks(g, cfg, TeamKeyring.VaultKey, out int sources, out _);
                        int nd = 0; foreach (bool l in locked) if (l) nd++;
                        if (sources > 0) keyFloors++;
                        if (nd > 0) { newFloors++; newDoors += nd; } else if (sources > 0) keyNoLock++;
                        if (nd == 0) continue;
                        // own BFS from the start room through unlocked doors
                        int start = 0;
                        foreach (var n in g.Nodes) if (n.Room == cfg.StartRoom) { start = n.Id; break; }
                        var seen = new bool[g.Nodes.Count]; var q = new Queue<int>(); seen[start] = true; q.Enqueue(start);
                        while (q.Count > 0)
                        {
                            int n = q.Dequeue();
                            for (int i = 0; i < g.Edges.Count; i++)
                            {
                                var e = g.Edges[i];
                                if (!e.IsActive || locked[i]) continue;
                                int o = e.SourceNodeId == n ? e.TargetNodeId : e.TargetNodeId == n ? e.SourceNodeId : -1;
                                if (o < 0 || seen[o]) continue;
                                seen[o] = true; q.Enqueue(o);
                            }
                        }
                        bool reach = false;
                        foreach (var n in g.Nodes)
                        {
                            if (!n.Room || !VaultKeyReward.PrefabGrants(n.Room.RoomPrefab, TeamKeyring.VaultKey)) continue;
                            if (seen[n.Id]) reach = true; else keyBehind++;
                        }
                        if (!reach) lockedNoKey++;
                    }
                    sb.AppendLine($"{cfg.name} | {floors} | {oldFloors} ({oldDoors}) | {newFloors} ({newDoors}) | {keyFloors} | {lockedNoKey} | {keyBehind} | {keyNoLock}");
                    if (copy) Object.DestroyImmediate(cfg);
                }
        }
        finally { Debug.unityLogger.logEnabled = log; }
        Directory.CreateDirectory(Out);
        File.WriteAllText(Out + "/structural.txt", sb.ToString());
        return sb.ToString();
    }

    static bool OldVault(GraphNode node, int[] deg, FloorConfig c) => deg[node.Id] == 1 && node.Room &&
        node.Room != c.StartRoom && node.Room != c.EndRoom && node.Room.RoomTags != null &&
        System.Array.IndexOf(node.Room.RoomTags, RoomTag.Vault) >= 0;

    public static string AuditCopies(int seedsPerLevel)
    {
        var cfgs = new List<FloorConfig> { PoolCopy(1), PoolCopy(2), PoolCopy(3) };
        try { return WorldGenAuditV9.RunConfigs(cfgs, "vaultkey_copy", seedsPerLevel, Out); }
        finally { foreach (var c in cfgs) Object.DestroyImmediate(c); }
    }

    // ───────────────────────────── walk ─────────────────────────────

    /// <summary>Floors of a pool copy with any locked vault: seed, locked edges, hops from the Cache to each locked door.</summary>
    public static string FindLockedFloors(int level, int maxSeeds)
    {
        var cfg = PoolCopy(level);
        var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(CacheDef);
        var sb = new StringBuilder();
        bool log = Debug.unityLogger.logEnabled;
        try
        {
            Debug.unityLogger.logEnabled = false;
            for (int k = 0; k < maxSeeds; k++)
            {
                int seed = Seed(level - 1, k);
                var g = GraphGenerator.Generate(cfg, EntryPos, Vector3.forward, null, seed);
                var locked = FloorManager.ComputeVaultLocks(g, cfg, TeamKeyring.VaultKey, out int src, out int reach);
                int cache = -1; foreach (var n in g.Nodes) if (n.Room == def) cache = n.Id;
                var dist = new int[g.Nodes.Count]; for (int i = 0; i < dist.Length; i++) dist[i] = -1;
                if (cache >= 0) { var q = new Queue<int>(); dist[cache] = 0; q.Enqueue(cache);
                    while (q.Count > 0) { int n = q.Dequeue(); foreach (var e in g.Edges) { if (!e.IsActive) continue;
                        int o = e.SourceNodeId == n ? e.TargetNodeId : e.TargetNodeId == n ? e.SourceNodeId : -1;
                        if (o >= 0 && dist[o] < 0) { dist[o] = dist[n] + 1; q.Enqueue(o); } } } }
                for (int i = 0; i < locked.Length; i++)
                {
                    if (!locked[i]) continue;
                    var e = g.Edges[i];
                    int near = dist[e.SourceNodeId] >= 0 && (dist[e.TargetNodeId] < 0 || dist[e.SourceNodeId] < dist[e.TargetNodeId]) ? e.SourceNodeId : e.TargetNodeId;
                    sb.AppendLine($"L{level} seed {seed} k {k}: locked edge {i} ({g.Nodes[e.SourceNodeId].Room.name} <-> {g.Nodes[e.TargetNodeId].Room.name}), cache node {cache}, hops cache->door-side room {dist[near]}, rooms {g.Nodes.Count}, keys {src}/{reach}");
                }
            }
        }
        finally { Debug.unityLogger.logEnabled = log; Object.DestroyImmediate(cfg); }
        return sb.Length > 0 ? sb.ToString() : "none";
    }

    [System.Serializable] class Route { public Stop[] stops; }
    [System.Serializable] class Stop { public Vector3 point; public string invoke, capture; public bool jump; public float settleBeforeJump; }

    const string Pending = "Reliquary.VaultKeyWalk.Seed";
    const string RestoreKey = "Reliquary.VaultKeyWalk.Restore";

    [InitializeOnLoadMethod]
    static void Hook()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetInt(Pending, 0) != 0)
            {
                int seed = SessionState.GetInt(Pending, 0), level = SessionState.GetInt(Pending + ".Level", 1);
                SessionState.EraseInt(Pending);
                EditorApplication.delayCall += () => Walk(level, seed);
            }
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(RestoreKey, false))
            {
                SessionState.EraseBool(RestoreKey);
                EditorSceneManager.playModeStartScene = null;
            }
        };
    }

    public static string BeginWalk(int level, int seed, bool record)
    {
        if (EditorApplication.isPlaying) return "stop Play first";
        var entryPos = new Vector3(0f, -1200f, 0f);
        if (!AssetDatabase.IsValidFolder("Assets/_Game/Rooms/_Tests/VaultKey")) AssetDatabase.CreateFolder("Assets/_Game/Rooms/_Tests", "VaultKey");
        var active = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var entranceGo = new GameObject("Entrance");
            entranceGo.transform.position = entryPos;
            var entrance = entranceGo.AddComponent<ReliquaryEntrance>();
            var fm = new GameObject("FloorManager").AddComponent<FloorManager>();
            var so = new SerializedObject(fm);
            so.FindProperty("entrance").objectReferenceValue = entrance;
            so.ApplyModifiedPropertiesWithoutUndo();
            var template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Player/PLAYER_master.prefab");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(template, scene);
            player.transform.position = entryPos + Vector3.up * 0.1f;
            player.GetComponent<PlayerController>().EnableStudioLocalPlay();
            var cam = new GameObject("Studio Camera");
            cam.tag = "MainCamera";
            var eye = cam.AddComponent<Camera>();
            eye.fieldOfView = 67;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = RoomStudioTools.RoomViewBackground;
            cam.AddComponent<AudioListener>();
            cam.AddComponent<CameraFollow>().ConfigureStudioDistance(3.6f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = RoomStudioTools.RoomViewAmbient;
            RenderSettings.fog = false;
            foreach (var (n, rot, i) in new[] { ("Key", RoomStudioTools.RoomViewKey, .55f), ("Fill", RoomStudioTools.RoomViewFill, .32f) })
            {
                var l = new GameObject("Studio " + n).AddComponent<Light>();
                l.type = LightType.Directional; l.intensity = i; l.transform.rotation = Quaternion.Euler(rot);
            }
            if (!EditorSceneManager.SaveScene(scene, TestScene)) return "could not save the test scene";
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
        }
        Directory.CreateDirectory(Out);
        if (record) StudioWalkthroughRecorder.Arm(Out + "/frames");
        SessionState.SetInt(Pending, seed);
        SessionState.SetInt(Pending + ".Level", level);
        SessionState.SetBool(RestoreKey, true);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScene);
        EditorApplication.isPlaying = true;
        return "walk started for seed " + seed;
    }

    class W { public Vector3 p; public bool local; public string invoke, capture, door; public bool jump, run; public float settle; public GeneratedRoomDoor target; }

    static void Walk(int level, int seed)
    {
        var log = new StringBuilder();
        string report = Out + "/walk_L" + level + "_" + seed + ".txt";
        var fm = Object.FindAnyObjectByType<FloorManager>();
        var cfg = PoolCopy(level);
        var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(CacheDef);
        fm.GenerateFloor(cfg, seed);
        Physics.SyncTransforms();
        var g = fm.CurrentGraph;
        var locked = FloorManager.ComputeVaultLocks(g, cfg, TeamKeyring.VaultKey, out _, out _);
        int cache = -1; foreach (var n in g.Nodes) if (n.Room == def) cache = n.Id;
        int lockedEdge = System.Array.IndexOf(locked, true);
        if (cache < 0 || lockedEdge < 0) { File.WriteAllText(report, "FAIL floor has no Cache or no locked vault"); Object.DestroyImmediate(cfg); EditorApplication.ExitPlaymode(); return; }
        // R = the non-vault room on the locked edge; it must touch the Cache through edge E1.
        var le = g.Edges[lockedEdge];
        bool srcIsVault = g.Nodes[le.SourceNodeId].Room.RoomTags != null && System.Array.IndexOf(g.Nodes[le.SourceNodeId].Room.RoomTags, RoomTag.Vault) >= 0;
        int r = srcIsVault ? le.TargetNodeId : le.SourceNodeId;
        int rSockL = srcIsVault ? le.TargetSocketIndex : le.SourceSocketIndex;
        int e1 = -1, rSockE1 = -1, cSockE1 = -1;
        for (int i = 0; i < g.Edges.Count; i++)
        {
            var e = g.Edges[i];
            if (!e.IsActive) continue;
            if (e.SourceNodeId == r && e.TargetNodeId == cache) { e1 = i; rSockE1 = e.SourceSocketIndex; cSockE1 = e.TargetSocketIndex; }
            if (e.TargetNodeId == r && e.SourceNodeId == cache) { e1 = i; rSockE1 = e.TargetSocketIndex; cSockE1 = e.SourceSocketIndex; }
        }
        if (e1 < 0) { File.WriteAllText(report, "FAIL the Cache does not touch the room in front of the vault"); Object.DestroyImmediate(cfg); EditorApplication.ExitPlaymode(); return; }
        var rn = g.Nodes[r]; var cn = g.Nodes[cache];
        Vector3 sockL = rn.GetSocketWorldPosition(rSockL), outL = rn.GetSocketWorldForward(rSockL);
        Vector3 sockE1 = rn.GetSocketWorldPosition(rSockE1), outE1 = rn.GetSocketWorldForward(rSockE1);
        Vector3 cLocalE1 = Quaternion.Inverse(cn.WorldRotation) * (cn.GetSocketWorldPosition(cSockE1) - cn.WorldPosition);
        var room = ((GameObject)typeof(FloorManager).GetMethod("GetPlacedRoom", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(fm, new object[] { cache })).transform;
        var vaultDoor = fm.GetGeneratedDoor(lockedEdge);
        var e1Door = fm.GetGeneratedDoor(e1);
        var walker = Object.FindAnyObjectByType<PlayerController>();
        var capsule = walker.GetComponent<CharacterController>();
        var motor = walker.GetComponentInChildren<TraversalMotor>();
        var interactor = Object.FindAnyObjectByType<DoorInteractor>();
        var camera = Camera.main;
        var follow = camera.GetComponent<CameraFollow>();
        var camTarget = walker.transform.Find("CameraTarget");
        follow.SetTarget(camTarget ? camTarget : walker.transform);
        VaultKeyHud.UseCamera(camera);
        var promptText = PromptMirror(camera);
        var actions = new Dictionary<string, TempleRoomAction>();
        foreach (var a in room.GetComponentsInChildren<TempleRoomAction>(true)) actions[a.name] = a;
        var reward = room.GetComponentInChildren<VaultKeyReward>(true);
        log.AppendLine($"L{level} seed {seed}: front room {rn.Room.name} (node {r}), locked edge {lockedEdge} to {g.Nodes[srcIsVault ? le.SourceNodeId : le.TargetNodeId].Room.name} at {V(sockL)}, Cache node {cache} via edge {e1}; floor locked {fm.LockedVaultDoors} key rooms {fm.KeySourceRooms}");
        log.AppendLine($"chest check: action at {V(actions["Open chest"].transform.position)} vs TransformPoint(7,1,3.5) {V(room.TransformPoint(new Vector3(7, 1, 3.5f)))}");

        // Route: in front of the vault (try, push) -> E1 door (open) -> Cache route v04 -> back through E1 -> vault (open with key) -> through.
        float inC = Mathf.Sign(cLocalE1.z); // which Cache socket we enter by (+1 north, -1 south)
        var route = JsonUtility.FromJson<Route>(File.ReadAllText(RoutePath));
        var ws = new List<W>();
        Vector3 frontOfVault = sockL - outL * 1.8f;
        ws.Add(new W { p = frontOfVault, door = "try", target = vaultDoor, capture = "1_locked_prompt" });
        ws.Add(new W { p = sockL + outL * 2.2f, door = "push", target = vaultDoor });
        ws.Add(new W { p = frontOfVault, run = true });
        ws.Add(new W { p = sockE1 - outE1 * 1.8f, door = "toggle", target = e1Door, run = true });
        ws.Add(new W { p = new Vector3(0, 0, 6.2f * inC), local = true, run = true });
        for (int i = 0; i < route.stops.Length; i++)
        {
            var s = route.stops[i];
            if (Mathf.Abs(s.point.z) > 6f && s.invoke == null) continue; // the route's own socket visits
            bool nearJump = s.jump || (i + 1 < route.stops.Length && route.stops[i + 1].jump) || s.point.y > 1f;
            ws.Add(new W { p = s.point, local = true, invoke = s.invoke, jump = s.jump, settle = s.settleBeforeJump, run = !nearJump });
        }
        ws.Add(new W { p = new Vector3(0, 0, 3.2f * inC), local = true, run = true });
        ws.Add(new W { p = new Vector3(0, 0, 6.2f * inC), local = true, run = true });
        ws.Add(new W { p = sockE1 - outE1 * 1.8f, run = true });
        ws.Add(new W { p = frontOfVault, door = "open", target = vaultDoor, run = true });
        ws.Add(new W { p = sockL + outL * 2.6f, door = "through", capture = "5_through_the_vault_door" });

        Vector3 World(W w) => w.local ? room.TransformPoint(w.p) : w.p;
        float YawOf(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        capsule.enabled = false;
        walker.transform.position = sockL - outL * 4.5f + Vector3.up * .1f;
        capsule.enabled = true;
        follow.SnapBehind(YawOf(outL), 12f);

        bool background = Application.runInBackground;
        Application.runInBackground = true;
        double t0 = EditorApplication.timeSinceStartup, waitUntil = t0 + 1.2, lastAdvance = t0, releaseJumpAt = 0;
        int index = 0, phase = 0; bool jumped = false; string states = "";
        PlayerController.TestMoveOverride = Vector2.zero;
        EditorApplication.update += Tick;

        void Finish(string outcome)
        {
            EditorApplication.update -= Tick;
            PlayerController.TestMoveOverride = null;
            PlayerController.TestRunOverride = false;
            PlayerController.TestJumpPressed = false;
            PlayerController.TestJumpHeld = false;
            Application.runInBackground = background;
            log.AppendLine(outcome);
            File.WriteAllText(report, log.ToString());
            Object.DestroyImmediate(cfg);
            EditorApplication.ExitPlaymode();
        }

        float PastVault(Vector3 p) => Vector3.Dot(p - sockL, outL); // > 0 = vault side

        void Tick()
        {
            try
            {
                if (!EditorApplication.isPlaying || !walker) { Finish("FAIL player missing"); return; }
                double now = EditorApplication.timeSinceStartup;
                promptText.text = interactor.Current != null ? interactor.Current.Prompt : "";
                if (now > lastAdvance + 25) { Finish("FAIL stop " + index + " timed out at " + V(walker.transform.position) + " " + states); return; }
                PlayerController.TestJumpHeld = now < releaseJumpAt;
                if (now < waitUntil) return;
                var w = ws[index];
                Vector3 target = World(w);
                var pos = walker.transform.position;
                if (motor && motor.IsActive && !states.Contains(motor.State.ToString())) states += motor.State + ">";
                PlayerController.TestRunOverride = w.run;
                if (phase == 0 && w.jump && !jumped)
                {
                    if (now - lastAdvance < w.settle) return;
                    jumped = true;
                    PlayerController.TestJumpPressed = true; PlayerController.TestJumpHeld = true; releaseJumpAt = now + .24;
                }
                Vector3 delta = target - pos, flat = Vector3.ProjectOnPlane(delta, Vector3.up);
                if (w.door == "push" && phase == 0)
                {
                    // Walk INTO the closed locked door for 1.5 s: the player must stay on this side.
                    if (now - lastAdvance < 1.5) { Steer(flat); return; }
                    PlayerController.TestMoveOverride = Vector2.zero;
                    float s = PastVault(pos);
                    log.AppendLine($"push into the locked door: {F(s)} m past the socket plane (must be < 0), door open {vaultDoor.IsOpen}");
                    if (s > 0f || vaultDoor.IsOpen) { Finish("FAIL locked door let the player through"); return; }
                    Next(now); return;
                }
                if (phase == 0 && flat.magnitude > .16f) { Steer(flat); return; }
                PlayerController.TestMoveOverride = Vector2.zero;
                if (phase == 0 && (Mathf.Abs(delta.y) > .37f || w.jump && !capsule.isGrounded)) return;

                if (w.door == "try" || w.door == "open" || w.door == "toggle")
                {
                    var d = w.target;
                    if (phase == 0) { follow.SnapBehind(YawOf(Vector3.ProjectOnPlane(d.transform.position - pos, Vector3.up)), 10f); phase = 1; waitUntil = now + .6; return; }
                    if (phase == 1)
                    {
                        if (!ReferenceEquals(interactor.Current, d)) { Finish("FAIL no prompt for door " + w.door + " (current " + (interactor.Current != null ? interactor.Current.Prompt : "none") + ")"); return; }
                        log.AppendLine($"{w.door}: prompt '{d.Prompt}' locked {d.IsLocked} team key {TeamKeyring.Has(TeamKeyring.VaultKey)}");
                        if (w.capture != null) Capture(camera, w.capture);
                        if (w.door == "open") Capture(camera, "4_unlock_prompt_with_key");
                        d.Interact(); // what E does through DoorInteractor
                        phase = 2; waitUntil = now + 1.0; return;
                    }
                    log.AppendLine($"after E: open {d.IsOpen} locked {d.IsLocked}");
                    if (w.door == "try" && (d.IsOpen || !d.IsLocked)) { Finish("FAIL locked door opened without the key"); return; }
                    if (w.door != "try" && (!d.IsOpen || d.IsLocked)) { Finish("FAIL door did not open"); return; }
                    if (w.door == "open") Capture(camera, "4_vault_open");
                    Next(now); return;
                }
                if (!string.IsNullOrEmpty(w.invoke))
                {
                    var action = actions[w.invoke];
                    if (phase == 0)
                    {
                        // At the chest look past the player's shoulder so the rising key is not hidden behind them.
                        follow.SnapBehind(YawOf(action.InteractPoint - pos) + (reward && action == reward.Source ? 38f : 0f), reward && action == reward.Source ? 6f : 12f);
                        phase = 1; waitUntil = now + .5; return;
                    }
                    if (phase == 1)
                    {
                        if (!ReferenceEquals(interactor.Current, action)) { Finish("FAIL no prompt for " + w.invoke); return; }
                        log.AppendLine("Prompt " + action.Prompt);
                        interactor.Current.Interact();
                        if (!action.Resolved) { Finish("FAIL " + w.invoke + " did not resolve"); return; }
                        if (reward && action == reward.Source)
                        {
                            log.AppendLine($"chest resolved; team key now {TeamKeyring.Has(TeamKeyring.VaultKey)}");
                            if (!TeamKeyring.Has(TeamKeyring.VaultKey)) { Finish("FAIL chest gave no key"); return; }
                            phase = 3; waitUntil = now + .1; return;
                        }
                        phase = 2; waitUntil = now + .9; return;
                    }
                    if (phase == 3)
                    {
                        if (reward.VisualStage == 0) return;
                        var key = reward.transform.Find("Vault key (reward)");
                        if (key && key.position.y > room.TransformPoint(new Vector3(7, 1, 3.5f)).y + .95f && !File.Exists(Path.Combine(Out, "2_key_rising.png")))
                        {
                            log.AppendLine("key rising at " + V(key.position));
                            Capture(camera, "2_key_rising");
                        }
                        if (reward.VisualStage != 2) return;
                        phase = 4; waitUntil = now + .7; return;
                    }
                    if (phase == 4)
                    {
                        log.AppendLine($"key reached the player; HUD visibility {F(VaultKeyHud.Visibility)}");
                        if (VaultKeyHud.Visibility < .99f) { Finish("FAIL HUD not shown"); return; }
                        Capture(camera, "3_hud_team_key");
                    }
                }
                if (w.door == "through")
                {
                    float s = PastVault(pos);
                    if (phase == 0)
                    {
                        log.AppendLine($"walked through: {F(s)} m past the socket plane into the vault");
                        if (s < 1.5f) { Finish("FAIL did not get into the vault"); return; }
                        follow.SnapBehind(YawOf(outL), 8f); phase = 2; waitUntil = now + .8; return;
                    }
                    Capture(camera, w.capture);
                    Finish("PASS locked prompt -> stays shut -> Cache solved -> key + HUD -> vault opened -> walked through");
                    return;
                }
                if (w.capture != null) Capture(camera, w.capture);
                Next(now);
            }
            catch (System.Exception e) { Finish("FAIL " + e); }
        }

        void Steer(Vector3 flat)
        {
            Vector3 fwd = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            Vector3 dir = flat.normalized;
            PlayerController.TestMoveOverride = new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, fwd)), Vector3.Dot(dir, fwd));
        }

        void Next(double now)
        {
            log.AppendLine($"stop {index} reached {V(walker.transform.position)}" + (states != "" ? " traversal " + states : ""));
            states = ""; jumped = false; phase = 0; lastAdvance = now; waitUntil = now;
            index++;
        }
    }

    static Text PromptMirror(Camera camera)
    {
        // The real prompt is DoorInteractor.OnGUI (not drawn by camera.Render): mirror its text/position for captures.
        var go = new GameObject("Test prompt mirror (OnGUI copy)", typeof(Canvas), typeof(CanvasScaler));
        go.hideFlags = HideFlags.DontSave;
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = .45f;
        var t = new GameObject("Prompt", typeof(RectTransform), typeof(Text), typeof(Shadow)).GetComponent<Text>();
        t.transform.SetParent(go.transform, false);
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = 26; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.color = Color.white;
        t.GetComponent<Shadow>().effectColor = Color.black; t.GetComponent<Shadow>().effectDistance = new Vector2(2, -2);
        var rt = t.rectTransform; rt.anchorMin = new Vector2(0, .27f); rt.anchorMax = new Vector2(1, .32f); rt.offsetMin = rt.offsetMax = Vector2.zero;
        return t;
    }

    static void Capture(Camera camera, string label)
    {
        const int w = 1280, h = 720;
        var prev = RenderTexture.active;
        var target = camera.targetTexture;
        var rt = RenderTexture.GetTemporary(w, h, 24);
        var img = new Texture2D(w, h, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            img.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            img.Apply();
            File.WriteAllBytes(Path.Combine(Out, label + ".png"), img.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = target;
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(img);
        }
    }
}
