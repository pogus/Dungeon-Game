using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Isolated verification of opt-in upper-level sockets (Docs/Hub/RoomStories/MULTILEVEL_SOCKETS.md).
/// BuildTestRoom(): COPY of The Last Way Out v01 with an upper-level socket in its west "daylight arch" at the stair
///   landing (y 6) and a 3 x 4 m hole cut in the copy's west wall. Never added to a saved pool.
/// TestConfig(): in-memory copy of Level01_FloorConfig with the test room appended (not saved).
/// Stats(seeds): pure-data counts (upper socket used / sealed) + WorldGenAuditV9 over the in-memory config.
/// BeginWalk(seed): isolated Play scene with the real FloorManager pipeline and PLAYER_master; walks landing -> upper
///   room -> landing through the generated door and captures the doorway from both sides.
/// </summary>
public static class MultiLevelSocketTest
{
    const string Folder = "Assets/_Game/Rooms/_Tests/MultiLevel";
    const string SourcePrefab = "Assets/_Game/Rooms/StudioDrafts/96c6f18e52d94b049c1a2b381bee41ce/v01/Studio_Room.prefab";
    const string SourceDef = "Assets/_Game/Rooms/StudioDrafts/96c6f18e52d94b049c1a2b381bee41ce/v01/Definitions/Studio_Room_Def.asset";
    const string TestPrefab = Folder + "/LWO_UpperDoor_Test.prefab";
    const string TestDef = Folder + "/LWO_UpperDoor_Test_Def.asset";
    const string TestScene = Folder + "/MultiLevelPlayTest.unity";
    const string Out = "Docs/Hub/RoomStories/multilevel";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string F(float v) => v.ToString("0.###", Inv);
    static string V(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";

    // Upper socket on the copy's west wall plane, centred in the daylight arch over the landing.
    static readonly Vector3 UpperSocketPos = new Vector3(-11f, 6f, 13.2f);
    const float HoleW = 3f, HoleH = 4f;

    public static string BuildTestRoom()
    {
        if (!AssetDatabase.IsValidFolder("Assets/_Game/Rooms/_Tests")) AssetDatabase.CreateFolder("Assets/_Game/Rooms", "_Tests");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/Rooms/_Tests", "MultiLevel");
        AssetDatabase.DeleteAsset(TestPrefab);
        if (!AssetDatabase.CopyAsset(SourcePrefab, TestPrefab)) return "copy failed";
        var log = new StringBuilder();
        var root = PrefabUtility.LoadPrefabContents(TestPrefab);
        try
        {
            // LWO v4 and later carry the real upper door: use the room as it is (an unmodified copy for the pool test).
            if (System.Array.Exists(root.GetComponentsInChildren<ConnectionSocket>(true), s => s.UpperLevel))
            {
                log.Append("source already has an upper socket: plain copy, no cut; ");
                PrefabUtility.SaveAsPrefabAsset(root, TestPrefab);
                goto Def;
            }
            // 1. Cut a HoleW x HoleH opening into Wall_West (a scaled unit cube) around the socket.
            var wall = root.transform.Find("Walls/Wall_West");
            var mf = wall.GetComponent<MeshFilter>();
            if (wall.parent.localPosition != Vector3.zero || wall.parent.localRotation != Quaternion.identity || mf.sharedMesh.name != "Cube")
                return "Wall_West is not a plain cube under an identity parent";
            Vector3 c = wall.localPosition, sz = wall.localScale;
            float z0 = c.z - sz.z / 2, z1 = c.z + sz.z / 2, y0 = c.y - sz.y / 2, y1 = c.y + sz.y / 2;
            float hz0 = UpperSocketPos.z - HoleW / 2, hz1 = UpperSocketPos.z + HoleW / 2, hy0 = UpperSocketPos.y, hy1 = UpperSocketPos.y + HoleH;
            Piece(wall, "Wall_West_South", z0, hz0, y0, y1);
            Piece(wall, "Wall_West_North", hz1, z1, y0, y1);
            Piece(wall, "Wall_West_UnderUpperDoor", hz0, hz1, y0, hy0);
            Piece(wall, "Wall_West_OverUpperDoor", hz0, hz1, hy1, y1);
            Object.DestroyImmediate(wall.gameObject);
            log.Append("wall cut z ").Append(F(hz0)).Append("..").Append(F(hz1)).Append(" y ").Append(F(hy0)).Append("..").Append(F(hy1)).Append("; ");

            // 2. Clear the landing approach and the opening of rubble that only made sense for a dead end.
            var hole = new Bounds(new Vector3(-10f, 8f, UpperSocketPos.z), new Vector3(2.2f, 3.6f, 2.2f)); // 0.5..2.7 m above the landing
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.gameObject.activeInHierarchy || r.transform.IsChildOf(root.transform.Find("Walls"))) continue;
                if (!r.bounds.Intersects(hole)) continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("jamb") || n.Contains("arch head")) continue; // the arch frames the new door
                // walk up to the Studio Design child so whole props go
                Transform t = r.transform;
                while (t.parent != null && t.parent.name != "Studio Design") t = t.parent;
                if (!t.gameObject.activeSelf) continue;
                t.gameObject.SetActive(false);
                log.Append("off '").Append(t.name).Append("'; ");
            }

            // 3. Upper-level socket.
            var sockets = root.transform.Find("Sockets");
            var go = new GameObject("Socket_West_Upper");
            go.transform.SetParent(sockets, false);
            go.transform.localPosition = sockets.InverseTransformPoint(root.transform.TransformPoint(UpperSocketPos));
            go.transform.rotation = root.transform.rotation * Quaternion.LookRotation(Vector3.left);
            var socket = go.AddComponent<ConnectionSocket>();
            var so = new SerializedObject(socket);
            so.FindProperty("wallSide").enumValueIndex = (int)ConnectionSocket.WallSide.West;
            so.FindProperty("upperLevel").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, TestPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        Def:
        AssetDatabase.DeleteAsset(TestDef);
        AssetDatabase.CopyAsset(SourceDef, TestDef);
        var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(TestDef);
        var dso = new SerializedObject(def);
        dso.FindProperty("roomName").stringValue = "LWO_UpperDoor_Test";
        dso.FindProperty("roomPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(TestPrefab);
        dso.FindProperty("spawnWeight").floatValue = 5f; // more samples in 200 seeds
        dso.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        var data = SocketData.ExtractFromPrefab(def.RoomPrefab);
        foreach (var s in data) log.Append("socket y ").Append(F(s.LocalPosition.y)).Append(" upper ").Append(GraphGenerator.IsElevated(s)).Append("; ");
        return log.ToString();
    }

    static void Piece(Transform wall, string name, float z0, float z1, float y0, float y1)
    {
        if (z1 - z0 < 0.01f || y1 - y0 < 0.01f) return;
        var p = Object.Instantiate(wall.gameObject, wall.parent);
        p.name = name;
        p.transform.localPosition = new Vector3(wall.localPosition.x, (y0 + y1) / 2, (z0 + z1) / 2);
        p.transform.localScale = new Vector3(wall.localScale.x, y1 - y0, z1 - z0);
    }

    /// <summary>Level01 pool copy (in memory, never saved) with the test room appended.</summary>
    public static FloorConfig TestConfig()
    {
        var src = AssetDatabase.LoadAssetAtPath<FloorConfig>("Assets/_Game/Levels/Level01_FloorConfig.asset");
        var cfg = Object.Instantiate(src);
        cfg.name = "Level01_MultiLevelTest (memory)";
        cfg.hideFlags = HideFlags.DontSave;
        var so = new SerializedObject(cfg);
        var pool = so.FindProperty("roomPool");
        pool.arraySize++;
        pool.GetArrayElementAtIndex(pool.arraySize - 1).objectReferenceValue = AssetDatabase.LoadAssetAtPath<RoomDefinition>(TestDef);
        so.ApplyModifiedPropertiesWithoutUndo();
        return cfg;
    }

    static int Seed(int k) => 1000 + k * 104729; // = WorldGenAuditV9 / MaxInstancesTest seeds for level index 0

    /// <summary>Pure-data counts + the V9 audit over the in-memory pool copy. Writes Out/stats.txt.</summary>
    public static string Stats(int seeds, bool audit)
    {
        var cfg = TestConfig();
        var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(TestDef);
        int floors = 0, onMain = 0, asBranch = 0, used = 0, sealedOnMain = 0, sealedAsBranch = 0;
        var usedSeeds = new List<int>();
        var neighbours = new Dictionary<string, int>();
        bool log = Debug.unityLogger.logEnabled;
        try
        {
            Debug.unityLogger.logEnabled = false;
            for (int k = 0; k < seeds; k++)
            {
                int seed = Seed(k);
                var g = GraphGenerator.Generate(cfg, new Vector3(0f, -5000f, 0f), Vector3.forward, null, seed);
                floors++;
                // main path = nodes reached from the start without passing a degree-1 branch tip; simpler: a node is
                // on the main path when it has two floor-level edges (entry + exit) or is the start/end room.
                foreach (var n in g.Nodes)
                {
                    if (n.Room != def) continue;
                    int floorEdges = 0, upperSock = -1;
                    for (int s = 0; s < n.Sockets.Length; s++)
                    {
                        if (GraphGenerator.IsElevated(n.Sockets[s])) upperSock = s;
                        else if (n.IsSocketUsed(s)) floorEdges++;
                    }
                    bool main = floorEdges >= 2;
                    if (main) onMain++; else asBranch++;
                    if (upperSock >= 0 && n.IsSocketUsed(upperSock))
                    {
                        used++; usedSeeds.Add(seed);
                        foreach (var e in g.Edges)
                            if (e.SourceNodeId == n.Id && e.SourceSocketIndex == upperSock)
                            {
                                string nm = g.Nodes[e.TargetNodeId].Room.name;
                                neighbours.TryGetValue(nm, out int c); neighbours[nm] = c + 1;
                            }
                    }
                    else if (main) sealedOnMain++; else sealedAsBranch++;
                }
            }
        }
        finally { Debug.unityLogger.logEnabled = log; }
        var sb = new StringBuilder();
        sb.AppendLine($"floors {floors}; test room placed {onMain + asBranch} times (main path {onMain}, as a branch tip {asBranch})");
        sb.AppendLine($"upper socket used {used}; sealed {sealedOnMain + sealedAsBranch} (on main path {sealedOnMain}, as branch tip {sealedAsBranch})");
        sb.Append("upper neighbours:"); foreach (var kv in neighbours) sb.Append(' ').Append(kv.Key).Append('=').Append(kv.Value); sb.AppendLine();
        sb.Append("seeds with upper used:"); foreach (int s in usedSeeds) sb.Append(' ').Append(s); sb.AppendLine();
        if (audit) sb.AppendLine("audit: " + WorldGenAuditV9.RunConfigs(new List<FloorConfig> { cfg }, "multilevel_test", seeds, Out));
        Directory.CreateDirectory(Out);
        File.WriteAllText(Out + "/stats.txt", sb.ToString());
        Object.DestroyImmediate(cfg);
        return sb.ToString();
    }

    /// <summary>V9 audit of the real (saved) Level01 config, for a before/after comparison.</summary>
    public static string AuditLevel01(string tag, int seeds)
    {
        var src = AssetDatabase.LoadAssetAtPath<FloorConfig>("Assets/_Game/Levels/Level01_FloorConfig.asset");
        return WorldGenAuditV9.RunConfigs(new List<FloorConfig> { src }, tag, seeds, Out);
    }

    // ───────────────────────────── Play walk ─────────────────────────────

    const string Pending = "Reliquary.MultiLevelWalk.Seed";
    const string RestoreKey = "Reliquary.MultiLevelWalk.Restore";

    [InitializeOnLoadMethod]
    static void Hook()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetInt(Pending, 0) != 0)
            {
                int seed = SessionState.GetInt(Pending, 0);
                SessionState.EraseInt(Pending);
                EditorApplication.delayCall += () => Walk(seed);
            }
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(RestoreKey, false))
            {
                SessionState.EraseBool(RestoreKey);
                EditorSceneManager.playModeStartScene = null;
            }
        };
    }

    struct Plan { public Vector3 socket, outward, landing, upper; public bool ok; public string why; }

    static Plan MakePlan(FloorConfig cfg, int seed, Vector3 entryPos)
    {
        var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(TestDef);
        var g = GraphGenerator.Generate(cfg, entryPos, Vector3.forward, null, seed);
        foreach (var n in g.Nodes)
        {
            if (n.Room != def) continue;
            for (int s = 0; s < n.Sockets.Length; s++)
            {
                if (!GraphGenerator.IsElevated(n.Sockets[s]) || !n.IsSocketUsed(s)) continue;
                var p = new Plan { ok = true };
                p.socket = n.GetSocketWorldPosition(s);
                p.outward = n.GetSocketWorldForward(s); p.outward.y = 0; p.outward.Normalize();
                p.landing = p.socket - p.outward * 3f;
                p.upper = p.socket + p.outward * 3.5f;
                return p;
            }
        }
        return new Plan { why = "upper socket not used for seed " + seed };
    }

    public static string BeginWalk(int seed)
    {
        if (EditorApplication.isPlaying) return "stop Play first";
        var entryPos = new Vector3(0f, -1200f, 0f);
        var cfg = TestConfig();
        var plan = MakePlan(cfg, seed, entryPos);
        Object.DestroyImmediate(cfg);
        if (!plan.ok) return plan.why;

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
            player.transform.SetPositionAndRotation(plan.landing + Vector3.up * 0.1f, Quaternion.LookRotation(plan.outward));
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
            var lamp = new GameObject("Doorway lamp").AddComponent<Light>();
            lamp.type = LightType.Point; lamp.range = 14f; lamp.intensity = 6f;
            lamp.transform.position = plan.socket + Vector3.up * 3.2f;
            if (!EditorSceneManager.SaveScene(scene, TestScene)) return "could not save the test scene";
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
        }
        SessionState.SetInt(Pending, seed);
        SessionState.SetBool(RestoreKey, true);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScene);
        EditorApplication.isPlaying = true;
        return "walk started for seed " + seed + ", socket " + V(plan.socket);
    }

    static void Walk(int seed)
    {
        var results = new StringBuilder();
        Directory.CreateDirectory(Out);
        string report = Out + "/walk_" + seed + ".txt";
        var fm = Object.FindAnyObjectByType<FloorManager>();
        var cfg = TestConfig();
        fm.GenerateFloor(cfg, seed);
        var plan = MakePlan(cfg, seed, Object.FindAnyObjectByType<ReliquaryEntrance>().transform.position);
        Physics.SyncTransforms();
        var walker = Object.FindAnyObjectByType<PlayerController>();
        var capsule = walker.GetComponent<CharacterController>();
        var motor = walker.GetComponentInChildren<TraversalMotor>();
        var interactor = Object.FindAnyObjectByType<DoorInteractor>();
        var camera = Camera.main;
        var follow = camera.GetComponent<CameraFollow>();
        var camTarget = walker.transform.Find("CameraTarget");
        follow.SetTarget(camTarget ? camTarget : walker.transform); // no network owner here, so CameraFollow finds no target itself
        capsule.enabled = false;
        walker.transform.position = plan.landing + Vector3.up * 0.1f;
        capsule.enabled = true;
        results.AppendLine("seed " + seed + " socket " + V(plan.socket) + " outward " + V(plan.outward) + " landing " + V(plan.landing) + " upper " + V(plan.upper));
        float yaw = Mathf.Atan2(plan.outward.x, plan.outward.z) * Mathf.Rad2Deg;
        // Stops: 0 settle on landing, 1 approach door (E reach), 2 through to the upper room, 3 back to the landing.
        Vector3[] stops = { plan.landing, plan.socket - plan.outward * 1.6f, plan.upper, plan.landing };
        bool background = Application.runInBackground;
        Application.runInBackground = true;
        double t0 = EditorApplication.timeSinceStartup, waitUntil = t0 + 1.0, lastAdvance = t0;
        int index = 0, phase = 0;
        string states = "";
        float minY = float.MaxValue, maxY = float.MinValue;
        PlayerController.TestMoveOverride = Vector2.zero;
        EditorApplication.update += Tick;

        void Finish(string outcome)
        {
            EditorApplication.update -= Tick;
            PlayerController.TestMoveOverride = null;
            Application.runInBackground = background;
            results.AppendLine(outcome);
            File.WriteAllText(report, results.ToString());
            Object.DestroyImmediate(cfg);
            EditorApplication.ExitPlaymode();
        }

        void Tick()
        {
            try
            {
                if (!EditorApplication.isPlaying || !walker) { Finish("FAIL player missing"); return; }
                double now = EditorApplication.timeSinceStartup;
                if (now > lastAdvance + 20) { Finish("FAIL stop " + index + " timed out at " + V(walker.transform.position) + " states " + states); return; }
                if (now < waitUntil) return;
                var p = walker.transform.position;
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                if (motor && motor.IsActive && !states.Contains(motor.State.ToString())) states += motor.State + ">";
                Vector3 delta = stops[index] - p;
                Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
                if (phase == 0 && flat.magnitude > .2f)
                {
                    Vector3 fwd = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    Vector3 dir = flat.normalized;
                    PlayerController.TestMoveOverride = new Vector2(Vector3.Dot(dir, Vector3.Cross(Vector3.up, fwd)), Vector3.Dot(dir, fwd));
                    return;
                }
                PlayerController.TestMoveOverride = Vector2.zero;
                if (phase == 0 && Mathf.Abs(delta.y) > .4f) { if (now - lastAdvance > 6) { Finish("FAIL stop " + index + " height off by " + F(delta.y) + " at " + V(p)); } return; }
                if (index == 0)
                {
                    if (phase == 0) { follow.SnapBehind(yaw, 8f); phase = 1; waitUntil = now + .8; return; }
                    results.AppendLine("camera " + camera.name + " at " + V(camera.transform.position) + " fwd " + V(camera.transform.forward) +
                        " far " + F(camera.farClipPlane) + " mask " + camera.cullingMask + " cams " + Camera.allCamerasCount +
                        " rooms " + (fm.CurrentGraph != null ? fm.CurrentGraph.Nodes.Count : -1) + " renderers " + Object.FindObjectsByType<Renderer>().Length);
                    Capture(camera, seed, "1_landing_side_closed");
                }
                if (index == 1)
                {
                    if (phase == 0) { follow.SnapBehind(yaw, 8f); phase = 1; waitUntil = now + .8; return; }
                    if (phase == 1)
                    {
                        var door = interactor.Current as GeneratedRoomDoor;
                        if (door == null) { Finish("FAIL no door prompt at the landing (current: " + (interactor.Current != null ? interactor.Current.Prompt : "none") + ")"); return; }
                        results.AppendLine("Prompt '" + door.Prompt + "' at " + V(p) + ", door at " + V(door.transform.position));
                        door.Interact();
                        phase = 2; waitUntil = now + 1.3; return;
                    }

                    Capture(camera, seed, "2_landing_side_open");
                }
                if (index == 2)
                {
                    if (phase == 0) { follow.SnapBehind(yaw + 180f, 8f); phase = 1; waitUntil = now + .9; return; }
                    Capture(camera, seed, "3_upper_side_looking_back");
                }
                if (index == 3)
                {
                    if (phase == 0) { follow.SnapBehind(yaw, 8f); phase = 1; waitUntil = now + .8; return; }
                    Capture(camera, seed, "4_back_on_landing");
                }
                results.AppendLine("Stop " + index + " reached " + V(p) + " grounded " + capsule.isGrounded + (states != "" ? " traversal " + states : ""));
                states = "";
                if (++index == stops.Length) { Finish("PASS landing -> upper room -> landing; y range " + F(minY) + ".." + F(maxY)); return; }
                phase = 0; lastAdvance = now; waitUntil = now;
            }
            catch (System.Exception e) { Finish("FAIL " + e); }
        }
    }

    static void Capture(Camera camera, int seed, string label)
    {
        const int w = 960, h = 540;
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
            File.WriteAllBytes(Out + "/walk_" + seed + "_" + label + ".png", img.EncodeToPNG());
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
