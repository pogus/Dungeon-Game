using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using PurrLobby;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Hall of Missing Faces v04 in the real Level01 pool (playtest build prep, 2026-11-29).
/// FindCodes(tries, want): pure-data GraphGenerator over the REAL Level01 config with Level_Dungeon's entrance pose;
///   lists room codes whose Level-1 floor contains the v04 Hall with both sockets connected.
/// BeginPlay(code): Play Lobby_scene (UDP dev host) with an editor-only run code kept across the Play reload.
/// Then LevelFlowPlayTest.WalkIntoPortal(), and once the level is ready Walk(): PLAYER_master enters the Hall through
///   its entry door from the neighbouring room, runs the Studio v04 route (grille blocks, gold cuff, grille raised,
///   urn lid), and leaves through the other door into the next room. Report + captures in Out.
/// </summary>
public static class HallV04FloorTest
{
    const string Job = "bc218f2025874358868c648f4d51414c";
    const string HallDef = "Assets/_Game/Rooms/StudioDrafts/" + Job + "/v04/Definitions/Studio_Room_Def.asset";
    const string HallPrefab = "Assets/_Game/Rooms/StudioDrafts/" + Job + "/v04/Studio_Room.prefab";
    const string RoutePath = "Library/RoomStudio/" + Job + "/route-v04.json";
    const string LevelScene = "Assets/_Game/Scenes/Level_Dungeon.unity";
    const string LobbyScene = "Assets/_Game/Scenes/Lobby_scene.unity";
    public const string Out = "Docs/Hub/RoomStories/captures/hall_v04_floor";
    const string CodeKey = "Reliquary.HallV04.RoomCode";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string F(float v) => v.ToString("0.##", Inv);
    static string V(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";

    static FloorConfig Level01()
    {
        var cat = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/_Game/Levels/LevelCatalog.asset");
        return cat != null ? cat.Get(0) : null;
    }

    public static string PoolCheck()
    {
        var cfg = Level01(); var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(HallDef);
        var sb = new StringBuilder();
        sb.AppendLine("catalog level 0 = " + AssetDatabase.GetAssetPath(cfg));
        int n = 0;
        foreach (var r in cfg.RoomPool) { if (r == def) n++; }
        sb.AppendLine($"v04 entries in pool: {n}; pool size {cfg.RoomPool.Length}; def '{def.RoomName}' weight {def.SpawnWeight} prefab {AssetDatabase.GetAssetPath(def.RoomPrefab)}");
        return sb.ToString();
    }

    public static string FindCodes(int tries, int want)
    {
        var cfg = Level01(); var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(HallDef);
        if (cfg == null || def == null) return "missing config or v04 definition";
        // Entrance pose exactly as Level_Dungeon's FloorManager has it.
        Scene opened = default; bool weOpened = false;
        var scene = SceneManager.GetSceneByPath(LevelScene);
        if (!scene.isLoaded) { opened = EditorSceneManager.OpenScene(LevelScene, OpenSceneMode.Additive); weOpened = true; scene = opened; }
        Vector3 pos; Vector3 fwd;
        try
        {
            FloorManager fm = null;
            foreach (var root in scene.GetRootGameObjects()) { fm = root.GetComponentInChildren<FloorManager>(true); if (fm) break; }
            var ent = new SerializedObject(fm).FindProperty("entrance").objectReferenceValue as ReliquaryEntrance;
            pos = ent.EntryPosition; fwd = ent.EntryForward;
        }
        finally { if (weOpened) EditorSceneManager.CloseScene(opened, true); }

        var sb = new StringBuilder();
        sb.AppendLine(System.FormattableString.Invariant($"entrance {V(pos)} fwd {V(fwd)}; Level01 pool {cfg.RoomPool.Length}"));
        int found = 0, withHall = 0;
        bool log = Debug.unityLogger.logEnabled;
        try
        {
            Debug.unityLogger.logEnabled = false;
            for (int k = 0; k < tries && found < want; k++)
            {
                string code = k.ToString("X8", Inv);
                int seed = RoomCode.FloorSeed(RoomCode.RunSeed(code), 0);
                var g = GraphGenerator.Generate(cfg, pos, fwd, new List<Bounds>(), seed);
                int hall = -1, count = 0;
                foreach (var n in g.Nodes) if (n.Room == def) { hall = n.Id; count++; }
                if (hall < 0) continue;
                withHall++;
                var h = g.Nodes[hall];
                int edges = 0; foreach (var e in g.Edges) if (e.IsActive && (e.SourceNodeId == hall || e.TargetNodeId == hall)) edges++;
                bool hasEnd = false; foreach (var n in g.Nodes) if (n.Room == cfg.EndRoom) hasEnd = true;
                var names = new List<string>(); foreach (var n in g.Nodes) names.Add(n.Room == def ? "HALL_V04" : n.Room.name.Replace("_Room_Def", ""));
                bool good = count == 1 && edges == 2 && h.UsedSocketIndices.Count == 2 && hasEnd;
                if (good) found++;
                sb.AppendLine(System.FormattableString.Invariant($"{(good ? "OK  " : "    ")}code {code}, floor seed {seed}: node {hall}, sockets used {h.UsedSocketIndices.Count}/{h.Sockets.Length}, edges {edges}, copies {count}, end {hasEnd}: {string.Join(" > ", names)}"));
            }
        }
        finally { Debug.unityLogger.logEnabled = log; }
        sb.AppendLine(System.FormattableString.Invariant($"floors with the Hall: {withHall}; good: {found}"));
        return sb.ToString();
    }

    // ───────────────────────────── Play ─────────────────────────────

    [InitializeOnLoadMethod]
    static void Hook()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.EnteredPlayMode)
                LevelSession.EditorRunCode = SessionState.GetString(CodeKey, string.Empty);
            if (s == PlayModeStateChange.EnteredEditMode) SessionState.EraseString(CodeKey);
        };
    }

    public static string BeginPlay(string code)
    {
        if (EditorApplication.isPlaying) return "stop Play first";
        if (!RoomCode.TryNormalize(code, out code)) return RoomCode.Rules;
        SessionState.SetString(CodeKey, code);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(LobbyScene);
        EditorApplication.isPlaying = true;
        return "Play Lobby_scene with room code " + code;
    }

    [System.Serializable] class Route { public Stop[] stops; }
    [System.Serializable] class Stop { public Vector3 point; public string invoke, capture; public bool jump, run, expectNoPrompt; public float settleBeforeJump, blockedAfterSeconds; }
    class W { public Vector3 p; public bool local; public string invoke, capture, door; public bool jump, run, noPrompt; public float settle, blockedAfter; public GeneratedRoomDoor target; public Vector3 doorOut; }

    public static string LastResult = "";

    public static string Walk()
    {
        if (!EditorApplication.isPlaying) return "not playing";
        var d = LevelDirector.Instance;
        if (d == null || d.Floor == null || d.Floor.CurrentGraph == null) return "no generated floor";
        var fm = d.Floor; var g = fm.CurrentGraph;
        var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(HallDef);
        var log = new StringBuilder();
        Directory.CreateDirectory(Out);
        string report = Out + "/walk_L" + (d.LevelIndex + 1) + "_" + fm.LastUsedSeed + ".txt";
        log.AppendLine($"Level {d.LevelIndex + 1} seed {fm.LastUsedSeed} config {AssetDatabase.GetAssetPath(fm.ActiveConfig)} theme {(fm.ActiveConfig.SurfaceTheme ? fm.ActiveConfig.SurfaceTheme.name : "none")}");
        int hall = -1; foreach (var n in g.Nodes) if (n.Room == def) hall = n.Id;
        var names = new List<string>(); foreach (var n in g.Nodes) names.Add(n.Id + ":" + n.Room.name);
        log.AppendLine("rooms " + string.Join(", ", names));
        if (hall < 0) { File.WriteAllText(report, log + "FAIL no v04 Hall on this floor"); return LastResult = "FAIL no Hall"; }
        var hn = g.Nodes[hall];
        var room = ((GameObject)typeof(FloorManager).GetMethod("GetPlacedRoom", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(fm, new object[] { hall })).transform;
        string prefabPath = AssetDatabase.GetAssetPath(hn.Room.RoomPrefab);
        log.AppendLine($"Hall node {hall}: definition {AssetDatabase.GetAssetPath(hn.Room)} ('{hn.Room.RoomName}'), prefab {prefabPath}, instance '{room.name}' at {V(room.position)} yaw {F(room.eulerAngles.y)}");
        if (AssetDatabase.GetAssetPath(hn.Room) != HallDef || prefabPath != HallPrefab) { File.WriteAllText(report, log + "FAIL not the v04 definition/prefab"); return LastResult = "FAIL wrong def"; }

        // Hall edges: entry = the one nearer the start room (BFS hops from node 0).
        var dist = new int[g.Nodes.Count]; for (int i = 0; i < dist.Length; i++) dist[i] = -1;
        var q = new Queue<int>(); dist[0] = 0; q.Enqueue(0);
        while (q.Count > 0) { int n = q.Dequeue(); foreach (var e in g.Edges) { if (!e.IsActive) continue; int o = e.SourceNodeId == n ? e.TargetNodeId : e.TargetNodeId == n ? e.SourceNodeId : -1; if (o >= 0 && dist[o] < 0) { dist[o] = dist[n] + 1; q.Enqueue(o); } } }
        var hallEdges = new List<(int edge, int sock, int other)>();
        for (int i = 0; i < g.Edges.Count; i++)
        {
            var e = g.Edges[i]; if (!e.IsActive) continue;
            if (e.SourceNodeId == hall) hallEdges.Add((i, e.SourceSocketIndex, e.TargetNodeId));
            else if (e.TargetNodeId == hall) hallEdges.Add((i, e.TargetSocketIndex, e.SourceNodeId));
        }
        foreach (var he in hallEdges)
        {
            var door = fm.GetGeneratedDoor(he.edge);
            log.AppendLine($"edge {he.edge}: Hall socket {he.sock} local {V(hn.Sockets[he.sock].LocalPosition)} <-> {g.Nodes[he.other].Room.name} (hops from start {dist[he.other]}), door {(door ? door.name + " open " + door.IsOpen + " locked " + door.IsLocked : "MISSING")}");
            if (!door) { File.WriteAllText(report, log + "FAIL a Hall edge has no generated door"); return LastResult = "FAIL door missing"; }
        }
        if (hallEdges.Count != 2) { File.WriteAllText(report, log + "FAIL Hall has " + hallEdges.Count + " connections"); return LastResult = "FAIL edges"; }
        hallEdges.Sort((a, b) => dist[a.other].CompareTo(dist[b.other]));
        var inE = hallEdges[0]; var outE = hallEdges[1];
        float inSign = Mathf.Sign(hn.Sockets[inE.sock].LocalPosition.z), outSign = Mathf.Sign(hn.Sockets[outE.sock].LocalPosition.z);
        Vector3 inSock = hn.GetSocketWorldPosition(inE.sock), inOut = hn.GetSocketWorldForward(inE.sock); inOut.y = 0; inOut.Normalize();
        Vector3 outSock = hn.GetSocketWorldPosition(outE.sock), outOut = hn.GetSocketWorldForward(outE.sock); outOut.y = 0; outOut.Normalize();
        var inDoor = fm.GetGeneratedDoor(inE.edge); var outDoor = fm.GetGeneratedDoor(outE.edge);

        var route = JsonUtility.FromJson<Route>(File.ReadAllText(RoutePath));
        var ws = new List<W>();
        ws.Add(new W { p = inSock + inOut * 1.8f, door = "toggle", target = inDoor, capture = "0_entry_door" });
        ws.Add(new W { p = inSock - inOut * 2.6f, door = "through", target = inDoor, doorOut = -inOut });
        if (inSign > 0) ws.Add(new W { p = new Vector3(0.15f, 0, 0), local = true, run = true });
        // Studio route stops 0..18 (entrance -> barred -> blocked -> cuff -> grille up -> urn -> back to the stair foot).
        for (int i = 0; i < route.stops.Length && i <= 18; i++)
        {
            var s = route.stops[i];
            ws.Add(new W { p = s.point, local = true, invoke = s.invoke, jump = s.jump, settle = s.settleBeforeJump, run = s.run, noPrompt = s.expectNoPrompt, blockedAfter = s.blockedAfterSeconds,
                capture = s.capture != null ? (i + 1).ToString("00") + "_" + s.capture : null });
        }
        ws.Add(new W { p = new Vector3(0.15f, 0, 0.3f), local = true });
        ws.Add(new W { p = new Vector3(0.1f, 0, outSign * 10.5f), local = true, run = true });
        ws.Add(new W { p = outSock - outOut * 1.8f, door = "toggle", target = outDoor, capture = "30_exit_door" });
        ws.Add(new W { p = outSock + outOut * 2.6f, door = "through", target = outDoor, doorOut = outOut, capture = "31_next_room" });

        var me = LevelSession.LocalPlayer();
        var capsule = me.GetComponent<CharacterController>();
        var motor = me.GetComponentInChildren<TraversalMotor>();
        var interactor = Object.FindAnyObjectByType<DoorInteractor>();
        var camera = Camera.main;
        var follow = camera.GetComponent<CameraFollow>();
        var actions = new Dictionary<string, TempleRoomAction>();
        foreach (var a in room.GetComponentsInChildren<TempleRoomAction>(true)) actions[a.name] = a;
        log.AppendLine("actions: " + string.Join(", ", actions.Keys));
        Vector3 World(W w) => w.local ? room.TransformPoint(w.p) : w.p;
        float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        Vector3 start = inSock + inOut * 4.5f;
        if (Physics.Raycast(start + Vector3.up * 3f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) start.y = hit.point.y + 0.1f;
        me.TestTeleport(start, YawOf(-inOut));
        LevelSession.SnapCamera(YawOf(-inOut));
        log.AppendLine($"start in {g.Nodes[inE.other].Room.name} at {V(start)}");

        bool background = Application.runInBackground; Application.runInBackground = true;
        double t0 = EditorApplication.timeSinceStartup, waitUntil = t0 + 1.2, lastAdvance = t0, releaseJumpAt = 0;
        int index = 0, phase = 0; bool jumped = false; string states = "";
        LastResult = "running";
        PlayerController.TestMoveOverride = Vector2.zero;
        EditorApplication.update += Tick;

        void Finish(string outcome)
        {
            EditorApplication.update -= Tick;
            PlayerController.TestMoveOverride = null; PlayerController.TestRunOverride = false;
            PlayerController.TestJumpPressed = false; PlayerController.TestJumpHeld = false;
            Application.runInBackground = background;
            log.AppendLine(outcome);
            File.WriteAllText(report, log.ToString());
            LastResult = outcome;
        }
        void Shot(string name) { if (name != null) LevelFlowPlayTest.Shoot(Out + "/" + name + ".png", 1280, 720); }
        void Steer(Vector3 flat)
        {
            Vector3 f = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            Vector3 dir = flat.normalized;
            PlayerController.TestMoveOverride = new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, f)), Vector3.Dot(dir, f));
        }
        void Next(double now)
        {
            log.AppendLine($"stop {index} ok at {V(me.transform.position)}" + (states != "" ? " traversal " + states : ""));
            states = ""; jumped = false; phase = 0; lastAdvance = now; waitUntil = now; index++;
        }
        void Tick()
        {
            try
            {
                if (!EditorApplication.isPlaying || !me) { Finish("FAIL player missing"); return; }
                if (index >= ws.Count) { Finish("PASS entry door -> Hall v04 route (grille blocks, gold cuff, grille raised, urn lid) -> exit door -> next room"); return; }
                double now = EditorApplication.timeSinceStartup;
                var w = ws[index];
                if (now > lastAdvance + 30) { Finish("FAIL stop " + index + " timed out at " + V(me.transform.position) + " target " + V(World(w)) + " " + states); return; }
                PlayerController.TestJumpHeld = now < releaseJumpAt;
                if (now < waitUntil) return;
                Vector3 target = World(w), pos = me.transform.position;
                if (motor && motor.IsActive && !states.Contains(motor.State.ToString())) states += motor.State + ">";
                PlayerController.TestRunOverride = w.run;
                if (phase == 0 && w.jump && !jumped)
                {
                    if (now - lastAdvance < w.settle) return;
                    jumped = true; PlayerController.TestJumpPressed = true; PlayerController.TestJumpHeld = true; releaseJumpAt = now + .24;
                }
                Vector3 delta = target - pos, flat = Vector3.ProjectOnPlane(delta, Vector3.up);
                if (w.blockedAfter > 0f)
                {
                    if (now - lastAdvance < w.blockedAfter) { Steer(flat); return; }
                    PlayerController.TestMoveOverride = Vector2.zero;
                    log.AppendLine($"blocked check {index}: {F(flat.magnitude)} m short of {V(w.p)} (must be > 0.2)");
                    if (flat.magnitude < 0.2f) { Finish("FAIL grille did not block before the cuff"); return; }
                    Shot(w.capture); Next(now); return;
                }
                if (phase == 0 && flat.magnitude > .16f) { Steer(flat); return; }
                PlayerController.TestMoveOverride = Vector2.zero;
                if (phase == 0 && (Mathf.Abs(delta.y) > .37f || w.jump && !capsule.isGrounded)) return;

                if (w.door == "toggle")
                {
                    var dr = w.target;
                    if (phase == 0) { LevelSession.SnapCamera(YawOf(Vector3.ProjectOnPlane(dr.transform.position - pos, Vector3.up))); phase = 1; waitUntil = now + .6; return; }
                    if (phase == 1)
                    {
                        if (!ReferenceEquals(interactor.Current, dr)) { Finish("FAIL no prompt for " + dr.name + " (current " + (interactor.Current != null ? interactor.Current.Prompt : "none") + ")"); return; }
                        log.AppendLine($"door {dr.name}: prompt '{dr.Prompt}'");
                        Shot(w.capture);
                        interactor.Current.Interact(); phase = 2; waitUntil = now + 1.2; return;
                    }
                    log.AppendLine($"after E: open {dr.IsOpen}");
                    if (!dr.IsOpen) { Finish("FAIL door " + dr.name + " did not open"); return; }
                    Next(now); return;
                }
                if (w.door == "through")
                {
                    float past = Vector3.Dot(pos - w.target.transform.position, w.doorOut);
                    log.AppendLine($"through {w.target.name}: {F(past)} m past the doorway");
                    if (past < 1.5f) { Finish("FAIL did not pass door " + w.target.name); return; }
                    Shot(w.capture); Next(now); return;
                }
                if (w.noPrompt)
                {
                    if (phase == 0) { phase = 1; waitUntil = now + .75; return; }
                    if (interactor.Current is TempleRoomAction) { Finish("FAIL a prompt showed at the barred grille: " + interactor.Current.Prompt); return; }
                    log.AppendLine("no prompt at the barred grille (ok)");
                }
                if (!string.IsNullOrEmpty(w.invoke))
                {
                    if (!actions.TryGetValue(w.invoke, out var action)) { Finish("FAIL no action " + w.invoke); return; }
                    if (phase == 0) { LevelSession.SnapCamera(YawOf(action.InteractPoint - pos)); phase = 1; waitUntil = now + .5; return; }
                    if (phase == 1)
                    {
                        if (!ReferenceEquals(interactor.Current, action)) { Finish("FAIL no prompt for " + w.invoke + " (current " + (interactor.Current != null ? interactor.Current.Prompt : "none") + ")"); return; }
                        log.AppendLine("Prompt " + action.Prompt);
                        interactor.Current.Interact(); phase = 2; waitUntil = now + 1.0; return;
                    }
                    if (!action.Resolved) { Finish("FAIL " + w.invoke + " did not resolve (networked RPC)"); return; }
                    log.AppendLine(w.invoke + " resolved");
                }
                Shot(w.capture);
                Next(now);
            }
            catch (System.Exception e) { Finish("FAIL " + e); }
        }
        return "walk started: " + ws.Count + " stops";
    }
}
