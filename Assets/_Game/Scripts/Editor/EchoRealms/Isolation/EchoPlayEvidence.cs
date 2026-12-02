using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Shirel.EchoRealms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

internal sealed class EchoPlayEvidence
{
    const string Evidence = EchoPlacementSweep.Evidence;
    const string FrameFolder = "Library/EchoB1Walk";
    const int FrameWidth = 640, FrameHeight = 360;
    const int WalkFPS = 24;
    readonly List<Task> writes = new();
    readonly StringBuilder motion = new("frame,time_s,stage,player_x,player_y,player_z,camera_x,camera_y,camera_z,camera_room,grounded,unity_frame\n");
    readonly StringBuilder panels = new("panel,unity_frame,render_order,selected_room,camera_sky_material,eye_x,eye_y,eye_z,door_open\n");
    readonly StringBuilder performance = new("case,order,iteration,sync_render_ms\n");
    readonly StringBuilder environment = new("field,value\n");
    FloorConfig config;
    FloorManager floor;
    GeneratedRoomDoor door;
    Transform echo, stock;
    GameObject witness;
    PlayerController player;
    CharacterController controller;
    CameraFollow follow;
    Camera walkCamera, echoCamera, stockCamera;
    RenderTexture frameTarget;
    Texture2D frameImage;
    bool started, motionComplete;
    bool asyncShaders;
    int previousCaptureFramerate;
    int frame, stage;
    int stillStage, nextStillFrame;
    float stageStart, nextFrame, apex, orbitPitch;
    string apexPose;
    string generatedName;
    Animator[] frozenAnimators;
    readonly List<Vector3> waypoints = new();

    internal static void Begin()
    {
        if (SceneManager.GetActiveScene().path != EchoFixture.ScenePath)
            throw new InvalidOperationException("[EchoB1] Play started in the wrong scene.");
        var run = new EchoPlayEvidence();
        try { run.Start(); }
        catch (Exception ex)
        {
            File.WriteAllText($"{Evidence}/play_failure.md", ex.ToString());
            run.Finish();
            Debug.LogError("[EchoB1] Setup failure: " + ex.Message);
        }
    }

    void Start()
    {
        Directory.CreateDirectory(Evidence);
        Directory.CreateDirectory(FrameFolder);
        previousCaptureFramerate = Time.captureFramerate;
        asyncShaders = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        Time.captureFramerate = WalkFPS;
        EditorApplication.playModeStateChanged += Exiting;

        var source = AssetDatabase.LoadAssetAtPath<FloorConfig>("Assets/_Game/Levels/Level01_FloorConfig.asset");
        config = Object.Instantiate(source);
        var definition = Asset<RoomDefinition>("Echo80.asset");
        EchoFixture.Set(config, edit =>
        {
            edit.FindProperty("mainPathLength").intValue = 1;
            edit.FindProperty("branchChance").floatValue = 0;
            edit.FindProperty("endRoom").objectReferenceValue = null;
            var pool = edit.FindProperty("roomPool");
            pool.arraySize = 1;
            pool.GetArrayElementAtIndex(0).objectReferenceValue = definition;
        });

        var entrance = new GameObject("B1 temporary entrance").AddComponent<ReliquaryEntrance>();
        floor = new GameObject("B1 temporary floor").AddComponent<FloorManager>();
        EchoFixture.Set(floor, edit => edit.FindProperty("entrance").objectReferenceValue = entrance);
        floor.GenerateFloor(config, 1000);
        if (floor.CurrentGraph.Nodes.Count != 2 || floor.CurrentGraph.Edges.Count != 1)
            throw new InvalidOperationException("The generated two-room floor did not fit.");

        stock = floor.StartRoomInstance.transform;
        echo = floor.GetComponentInChildren<EchoRealmRoom>().transform;
        door = floor.GetGeneratedDoor(0);
        var entrySocket = echo.GetComponentsInChildren<ConnectionSocket>()
            .OrderBy(x => (x.transform.position - door.transform.position).sqrMagnitude).First().transform;
        Physics.SyncTransforms();

        var level = new GameObject("B1 temporary LevelDirector").AddComponent<LevelDirector>();
        level.enabled = false;
        EchoFixture.Set(level, edit => edit.FindProperty("floorManager").objectReferenceValue = floor);
        var lights = new GameObject("B1 level extra lights").transform;
        typeof(LevelDirector).GetField("extras", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(level, lights);
        typeof(LevelDirector).GetMethod("AddRoomLights", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(level, null);
        var roomLights = lights.GetComponentsInChildren<Light>();
        bool expectedLights = roomLights.Length == 1 &&
                              Vector3.Distance(roomLights[0].transform.position, stock.position + Vector3.up*4.2f) < .02f;
        environment.AppendLine($"director_stock_light_only,{expectedLights}");
        EchoFixture.Block(null, "Stock water swatch", new Vector3(-1.6f,.13f,-3.3f),
            new Vector3(1.7f,.20f,1.35f), Asset<Material>("StockWaterControl.mat"), false);
        witness = EchoFixture.Block(null, "Magenta control ABOVE roof", echo.TransformPoint(new Vector3(0,29,0)),
            new Vector3(42,1,42), Asset<Material>("RoofWitness.mat"), false);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Player/PLAYER_master.prefab");
        player = Object.Instantiate(prefab, FloorPoint(new Vector3(0,0,-4.7f)), Quaternion.identity).GetComponent<PlayerController>();
        player.EnableStudioLocalPlay();
        controller = player.GetComponent<CharacterController>();
        if (!controller) throw new InvalidOperationException("PLAYER_master has no CharacterController.");
        var target = player.transform.Find("CameraTarget");
        if (!target) throw new InvalidOperationException("PLAYER_master has no CameraTarget.");

        walkCamera = NewCamera("Local walking camera", true);
        walkCamera.tag = "MainCamera";
        follow = walkCamera.gameObject.AddComponent<CameraFollow>();
        follow.ConfigureStudioDistance(2.4f);
        follow.SetTarget(target);
        follow.SnapBehind(0, 9);
        CameraFollow.TestLockLook = true;
        PlayerController.TestMoveOverride = Vector2.zero;
        PlayerController.TestRunOverride = false;
        echoCamera = NewCamera("Local A - Echo", false);
        stockCamera = NewCamera("Local B - stock", false);
        frameTarget = new RenderTexture(FrameWidth, FrameHeight, 24) { hideFlags = HideFlags.DontSave };
        frameImage = new Texture2D(FrameWidth, FrameHeight, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };

        Vector3 inward = -entrySocket.forward;
        Vector3 offset = echo.right * 3.6f;
        var route = new[]
        {
            Vector3.forward*3.1f, Vector3.forward*6.43f,
            Vector3.forward*6.43f + offset, Vector3.forward*10.4f + offset,
            Vector3.forward*6.43f + offset, Vector3.forward*6.43f,
            Vector3.forward*2.7f, Vector3.back*4.2f
        };
        waypoints.AddRange(route);
        if (Vector3.Dot(inward, Vector3.forward) < .99f)
            throw new InvalidOperationException("Fixture connector is not aligned with the walk.");

        environment.AppendLine("active_scene," + SceneManager.GetActiveScene().path);
        environment.AppendLine("graphics_device," + SystemInfo.graphicsDeviceName);
        environment.AppendLine("stock_prefab," + AssetDatabase.GetAssetPath(source.StartRoom.RoomPrefab));
        environment.AppendLine("seed," + floor.LastUsedSeed);
        environment.AppendLine("player_prefab," + AssetDatabase.GetAssetPath(prefab));
        environment.AppendLine(FormattableString.Invariant($"capsule_height_m,{controller.height:R}\ncapsule_radius_m,{controller.radius:R}"));
        AppendAmbient("before_renders");

        stageStart = Time.time;
        started = true;
        EditorApplication.update += Tick;
    }

    void Tick()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isPaused) return;
        try
        {
            if (Time.time <= stageStart + .72f && frame == 0) return;
            if (frame == 0)
            {
                if (!AdvanceStillProof()) return;
                stageStart = Time.time;
                nextFrame = Time.time;
            }

            if (motionComplete)
            {
                JumpProbe();
                return;
            }

            if (Time.time - stageStart > 9)
                throw new InvalidOperationException($"Walk stage {stage} stalled at {player.transform.position} (target {waypoints[stage]}).");

            if (Time.time >= nextFrame - .002f)
            {
                nextFrame += 1f/WalkFPS;
                SaveFrame();
            }

            Vector3 delta = waypoints[stage] - player.transform.position;
            delta.y = 0;
            if (delta.magnitude < .20f)
            {
                stageStart = Time.time;
                if (++stage == waypoints.Count)
                {
                    PlayerController.TestMoveOverride = Vector2.zero;
                    motionComplete = true;
                    return;
                }
                delta = waypoints[stage] - player.transform.position;
                delta.y = 0;
            }
            Vector3 front = Vector3.ProjectOnPlane(walkCamera.transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, front);
            Vector3 desired = delta.normalized * Mathf.Clamp(delta.magnitude * 2f, .52f, 1f);
            PlayerController.TestMoveOverride = new Vector2(Vector3.Dot(desired, right), Vector3.Dot(desired, front));
        }
        catch (Exception ex)
        {
            if (motion.Length > 0) File.WriteAllText($"{Evidence}/walk_pose.csv", motion.ToString());
            File.WriteAllText($"{Evidence}/play_failure.md", ex.ToString());
            Debug.LogError("[EchoB1] " + ex.GetType().Name + ": " + ex.Message);
            Finish();
        }
    }

    bool AdvanceStillProof()
    {
        if (Time.frameCount < nextStillFrame) return false;
        // Give the renderer time to refresh its resident geometry after removing or restoring
        // the neighbour. Freeze animation across these separate-frame stock comparisons.
        switch (stillStage++)
        {
            case 0:
                frozenAnimators = player.GetComponentsInChildren<Animator>().Where(a => a.enabled).ToArray();
                foreach (var animator in frozenAnimators) animator.enabled = false;
                Aim(stockCamera, new Vector3(1.3f,2.4f,-7.2f), new Vector3(0,1.15f,-2.15f));
                AimEcho(new Vector3(0,2.0f,-9), new Vector3(14,3,14));
                Panel(stockCamera, "stock_closed_loaded");
                Panel(echoCamera, "echo_closed");
                generatedName = echo.name;
                Object.DestroyImmediate(echo.gameObject);
                witness.SetActive(false);
                break;
            case 1:
                Panel(stockCamera, "stock_closed_unloaded");
                typeof(GeneratedRoomDoor).GetMethod("SetState", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(door, new object[] { true, true });
                door.SetAuditOpen();
                break;
            case 2:
                Panel(stockCamera, "stock_open_unloaded");
                var roomNode = floor.CurrentGraph.Nodes[1];
                var rooms = floor.transform.Find("_GeneratedRooms");
                var restored = Object.Instantiate(roomNode.Room.RoomPrefab, roomNode.WorldPosition, roomNode.WorldRotation, rooms);
                restored.name = generatedName;
                config.SurfaceTheme.Apply(restored);
                echo = restored.transform;
                witness.SetActive(true);
                Physics.SyncTransforms();
                break;
            default:
                CapturePairedProof();
                RestoreAnimators();
                return true;
        }
        nextStillFrame = Time.frameCount + 3;
        return false;
    }

    void CapturePairedProof()
    {
        Panel(echoCamera, "echo_AB", "AB");
        Panel(stockCamera, "stock_AB", "AB");
        Panel(stockCamera, "stock_BA", "BA");
        Panel(echoCamera, "echo_BA", "BA");
        Panel(stockCamera, "stock_open_loaded");

        var binding = echo.GetComponent<EchoRealmRoom>();
        var renderers = echo.GetComponentsInChildren<Renderer>();
        var cool = Asset<Material>("CoolProjection.mat");
        var warm = Asset<Material>("WarmProjection.mat");
        var coolWater = Asset<Material>("CoolWaterSwatch.mat");
        var warmWater = Asset<Material>("WarmWaterSwatch.mat");
        var localLight = echo.GetComponentInChildren<Light>();
        Color lightCool = localLight.color;
        var profile = binding.Profile;
        EchoFixture.Set(binding, edit => edit.FindProperty("profile").objectReferenceValue = Asset<EchoRealmProfile>("WarmLook.asset"));
        foreach (var renderer in renderers)
        {
            if (renderer.sharedMaterial == cool) renderer.sharedMaterial = warm;
            else if (renderer.sharedMaterial == coolWater) renderer.sharedMaterial = warmWater;
        }
        localLight.color = new Color(1,.68f,.41f);
        Panel(echoCamera, "echo_warm_AB", "AB");
        Panel(stockCamera, "stock_warm_AB", "AB");
        Panel(stockCamera, "stock_warm_BA", "BA");
        Panel(echoCamera, "echo_warm_BA", "BA");
        EchoFixture.Set(binding, edit => edit.FindProperty("profile").objectReferenceValue = profile);
        foreach (var renderer in renderers)
        {
            if (renderer.sharedMaterial == warm) renderer.sharedMaterial = cool;
            else if (renderer.sharedMaterial == warmWater) renderer.sharedMaterial = coolWater;
        }
        localLight.color = lightCool;

        AimEcho(new Vector3(-17,7.2f,2), new Vector3(10,4,12));
        Panel(echoCamera, "echo_elevated_5m5");
        AimEcho(new Vector3(-17,7.2f,2), new Vector3(-12,23,4));
        Panel(echoCamera, "echo_roof_inside_control_on");
        witness.SetActive(false);
        Panel(echoCamera, "echo_roof_inside_control_off");
        witness.SetActive(true);
        AimEcho(new Vector3(33,34,-42), new Vector3(0,21,0));
        Panel(echoCamera, "echo_roof_outside_control_visible");

        Physics.SyncTransforms();
        Vector3 capOrigin = echo.TransformPoint(new Vector3(0,10,0));
        bool roofHit = Physics.Raycast(capOrigin, Vector3.up, out RaycastHit roof, 30, ~0, QueryTriggerInteraction.Ignore);
        environment.AppendLine(FormattableString.Invariant($"roof_collision,{(roofHit ? roof.collider.name : "miss")}"));
        if (roofHit) environment.AppendLine(FormattableString.Invariant($"roof_hit_height_m,{roof.point.y:R}"));
        environment.AppendLine($"solid_echo_colliders,{echo.GetComponentsInChildren<Collider>().Count(c => c.enabled && !c.isTrigger)}");
        environment.AppendLine($"echo_renderers,{renderers.Length}");
        AppendAmbient("after_renders");
        AimEcho(new Vector3(0,2.0f,-9), new Vector3(14,3,14));
        Profile();
        File.WriteAllText($"{Evidence}/panel_poses.csv", panels.ToString());
        File.WriteAllText($"{Evidence}/render_timing_1080p.csv", performance.ToString());
        File.WriteAllText($"{Evidence}/play_environment.csv", environment.ToString());
    }

    void JumpProbe()
    {
        float elapsed = Time.time - stageStart;
        if (elapsed < .55f) return;
        if (elapsed < 1f && orbitPitch == 0)
        {
            player.TestTeleport(echo.TransformPoint(new Vector3(-17,5.55f,2)), 90);
            follow.SnapBehind(90, 8);
            orbitPitch = 8;
            return;
        }
        if (elapsed >= 1.15f && orbitPitch == 8)
        {
            PlayerController.TestJumpPressed = true;
            PlayerController.TestJumpHeld = true;
            orbitPitch = 9;
        }
        if (elapsed > 1.17f)
            follow.TestSetLook(90 + Mathf.Clamp01((elapsed - 1.17f) / .95f)*110, 9 - Mathf.Clamp01((elapsed - 1.17f) / .95f)*24);
        if (elapsed > 1.20f && player.transform.position.y > apex)
        {
            apex = player.transform.position.y;
            Panel(walkCamera, "echo_max_jump_orbit");
        }
        if (elapsed < 2.6f) return;
        environment.AppendLine(FormattableString.Invariant($"player_apex_y,{apex:R}"));
        panels.AppendLine(apexPose);
        File.WriteAllText($"{Evidence}/panel_poses.csv", panels.ToString());
        File.WriteAllText($"{Evidence}/walk_pose.csv", motion.ToString());
        File.WriteAllText($"{Evidence}/play_environment.csv", environment.ToString());
        File.WriteAllText($"{Evidence}/walk_complete.md", $"The controller reached {stage} of {waypoints.Count} waypoints; {frame} frames at {WalkFPS} fps.\n");
        Finish();
    }

    void SaveFrame()
    {
        Read(walkCamera, frameTarget, frameImage);
        byte[] rgb = frameImage.GetRawTextureData<byte>().ToArray();
        string path = $"{FrameFolder}/f{frame:D5}.png";
        writes.Add(Task.Run(() => File.WriteAllBytes(path,
            ImageConversion.EncodeArrayToPNG(rgb, GraphicsFormat.R8G8B8_SRGB, FrameWidth, FrameHeight))));
        Vector3 p = player.transform.position, c = walkCamera.transform.position;
        string room = Room(walkCamera);
        motion.AppendLine(FormattableString.Invariant($"{frame},{Time.time:F4},{stage},{p.x:F4},{p.y:F4},{p.z:F4},{c.x:F4},{c.y:F4},{c.z:F4},{room},{controller.isGrounded},{Time.frameCount}"));
        frame++;
    }

    void Panel(Camera eye, string name, string order = "single")
    {
        var rt = RenderTexture.GetTemporary(960, 540, 24);
        var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
        try
        {
            Read(eye, rt, tex);
            File.WriteAllBytes($"{Evidence}/{name}.png", tex.EncodeToPNG());
            Vector3 p = eye.transform.position;
            var sky = eye.GetComponent<Skybox>();
            string skyName = sky.enabled && sky.material ? sky.material.name : "scene_default";
            string pose = FormattableString.Invariant($"{name},{Time.frameCount},{order},{Room(eye)},{skyName},{p.x:F4},{p.y:F4},{p.z:F4},{door.IsOpen}");
            if (name == "echo_max_jump_orbit") apexPose = pose;
            else panels.AppendLine(pose);
        }
        finally
        {
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(tex);
        }
    }

    void Profile()
    {
        var rt = RenderTexture.GetTemporary(1920,1080,24);
        var tiny = new Texture2D(1,1,TextureFormat.RGB24,false);
        try
        {
            for (int pass = 0; pass < 4; pass++)
            {
                bool ab = pass%2 == 0;
                foreach (Camera eye in ab ? new[]{echoCamera,stockCamera} : new[]{stockCamera,echoCamera})
                {
                    for (int sample = -4; sample < 16; sample++)
                    {
                        var timer = Stopwatch.StartNew();
                        Read(eye,rt,tiny);
                        timer.Stop();
                        if (sample >= 0)
                            performance.AppendLine(FormattableString.Invariant($"{(eye == echoCamera ? "echo" : "stock")},{(ab ? "AB" : "BA")},{pass*16+sample},{timer.Elapsed.TotalMilliseconds:F3}"));
                    }
                }
            }
        }
        finally
        {
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(tiny);
        }
    }

    static void Read(Camera eye, RenderTexture rt, Texture2D tex)
    {
        var oldTarget = eye.targetTexture;
        var oldActive = RenderTexture.active;
        try
        {
            eye.targetTexture = rt;
            eye.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0,false);
        }
        finally
        {
            eye.targetTexture = oldTarget;
            RenderTexture.active = oldActive;
        }
    }

    static Camera NewCamera(string label, bool active)
    {
        var camera = new GameObject(label).AddComponent<Camera>();
        camera.enabled = active;
        camera.clearFlags = CameraClearFlags.Skybox;
        camera.fieldOfView = 65;
        camera.nearClipPlane = .08f;
        camera.farClipPlane = 220;
        camera.gameObject.AddComponent<EchoCameraLook>();
        return camera;
    }

    void AimEcho(Vector3 position, Vector3 target) => Aim(echoCamera,echo.TransformPoint(position),echo.TransformPoint(target));
    static void Aim(Camera eye,Vector3 position,Vector3 target) =>
        eye.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));

    static string Room(Camera eye) => eye.GetComponent<EchoCameraLook>().CurrentRoom ? "echo" : "stock_or_outside";
    static T Asset<T>(string file) where T : Object => AssetDatabase.LoadAssetAtPath<T>($"{EchoFixture.Draft}/{file}");

    static Vector3 FloorPoint(Vector3 p)
    {
        if (!Physics.Raycast(p + Vector3.up*.85f, Vector3.down, out RaycastHit hit, 2, ~0, QueryTriggerInteraction.Ignore))
            throw new InvalidOperationException("Stock approach has no floor.");
        return hit.point + Vector3.up*.055f;
    }

    void AppendAmbient(string label)
    {
        var ambient = RenderSettings.ambientLight;
        environment.AppendLine($"ambient_mode_{label},{RenderSettings.ambientMode}");
        environment.AppendLine($"ambient_rgb_{label}," + FormattableString.Invariant($"{ambient.r:R}/{ambient.g:R}/{ambient.b:R}"));
        environment.AppendLine($"sky_{label},{RenderSettings.skybox?.name}");
        environment.AppendLine($"fog_{label},{RenderSettings.fog}");
    }

    void Exiting(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode) Finish();
    }

    void Finish()
    {
        EditorApplication.update -= Tick;
        EditorApplication.playModeStateChanged -= Exiting;
        PlayerController.TestMoveOverride = null;
        PlayerController.TestJumpPressed = false;
        PlayerController.TestJumpHeld = false;
        CameraFollow.TestLockLook = false;
        RestoreAnimators();
        Time.captureFramerate = previousCaptureFramerate;
        ShaderUtil.allowAsyncCompilation = asyncShaders;
        if (writes.Count != 0) Task.WaitAll(writes.ToArray());
        if (frameTarget) { frameTarget.Release(); Object.DestroyImmediate(frameTarget); }
        if (frameImage) Object.DestroyImmediate(frameImage);
        if (config) Object.Destroy(config);
        if (started) Debug.Log($"[EchoB1] Captured {frame} walking frames; reached {stage} waypoints.");
    }

    void RestoreAnimators()
    {
        if (frozenAnimators == null) return;
        foreach (var animator in frozenAnimators)
            if (animator) animator.enabled = true;
        frozenAnimators = null;
    }
}
