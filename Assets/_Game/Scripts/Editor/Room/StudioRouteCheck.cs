using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using Shirel.EchoRealms;
using Shirel.EchoRealms.Validation;

[InitializeOnLoad]
internal static class StudioRouteCheck
{
    [Serializable] private class Route
    {
        public string job, version, definition;
        public bool startFromNorth;
        public Stop[] stops;
    }

    [Serializable] private class Stop
    {
        public Vector3 point;
        public string invoke, expect, capture;
        public bool shouldResolve = true;
        public bool jump, run;
        public bool jumpWhenHanging; // press Space once while the TraversalMotor hangs on a ledge (ledge-grab climb)
        public float jumpHold, blockedAfterSeconds, settleBeforeJump;
        // Arrive, face lookAt (if set), wait 0.75 s and FAIL if any interaction prompt is offered here (wrong-choice checks).
        public bool expectNoPrompt;
        public Vector3 lookAt;
    }

    private const string ControlPath = "Library/RoomStudio/route-check.json";
    private const string Pending = "Reliquary.StudioRouteCheck";

    static StudioRouteCheck()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.EraseBool(Pending);
            EditorApplication.delayCall += Play;
        };
    }

    [MenuItem("Tools/Reliquary/Rooms/Check Studio Route From JSON")]
    private static void Begin()
    {
        var route = Read();
        var path = string.IsNullOrEmpty(route.definition)
            ? RoomStudioTools.CandidateFolder(route.job, route.version) + "/Definitions/Studio_Room_Def.asset"
            : route.definition;
        var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>(path);
        if (!definition) throw new IOException("Room for the route check is missing: " + path);
        if (EchoValidation.IsEcho(definition))
            PrepareEcho(definition, Path.Combine(RoomStudioTools.Jobs, route.job, route.version + "-echo"));
        SessionState.SetBool(Pending, true);
        RoomStudioPlayTest.Start(definition, route.job, route.version, route.startFromNorth);
    }

    internal static void PrepareEcho(RoomDefinition definition, string output)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var checks = EchoValidation.WithRoom(definition, room =>
            // The generator seals unused sockets and the neighbour fills used ones; probe that state, as Studio validate does
            // (B5a: the unsealed probe saw through both open sockets and failed every Echo route).
            new[] { RoomStudioCapabilities.SealedSkyline(room, output + "-mask"), EchoValidation.CameraPath(room) });
        EchoValidation.WriteChecks(output + "-edit.csv", checks);
    }

    internal static void ArmExistingScene(string routeJson)
    {
        File.WriteAllText(ControlPath, routeJson);
        SessionState.SetBool(Pending, true);
    }

    internal static void BeginFromJob(string job, string version)
    {
        var routePath = Path.Combine(RoomStudioTools.Jobs, job, "route-" + version + ".json");
        var route = JsonUtility.FromJson<Route>(File.ReadAllText(routePath));
        if (route == null || route.job != job || route.version != version)
            throw new IOException("Route job or version does not match " + routePath);
        File.WriteAllText(ControlPath, JsonUtility.ToJson(route));
        Begin();
    }

    private static Route Read()
    {
        var route = JsonUtility.FromJson<Route>(File.ReadAllText(ControlPath));
        if (route == null || route.stops == null || route.stops.Length == 0)
            throw new IOException("A Studio test route needs at least one stop.");
        return route;
    }

    // Wall clock normally; game time while the walkthrough recorder runs at a fixed capture rate (slow frames then
    // stretch game time evenly, so the waits and the 22 s stop timeout must count game seconds too).
    // B5b-1d (ER-37): counted in frames, not Time.unscaledTime. The first Play frames of a heavy room took 48-97 s of wall
    // clock and unscaledTime carried that jump, so stop 0 "timed out" after 2 frames although the player never got a frame.
    static double Clock() => SessionState.GetInt(StudioWalkthroughRecorder.FixedFpsKey, 0) > 0 && Time.captureFramerate > 0
        ? Time.frameCount / (double)Time.captureFramerate : EditorApplication.timeSinceStartup;

    private static void Play()
    {
        int fixedFps = SessionState.GetInt(StudioWalkthroughRecorder.FixedFpsKey, 0);
        if (fixedFps > 0) Time.captureFramerate = fixedFps;
        var route = Read();
        var output = Path.Combine(RoomStudioTools.Jobs, route.job);
        var walker = UnityEngine.Object.FindAnyObjectByType<RoomStudioWalker>();
        var camera = Camera.main;
        var follow = camera.GetComponent<CameraFollow>();
        var capsule = walker.GetComponent<CharacterController>();
        var interactor = UnityEngine.Object.FindAnyObjectByType<DoorInteractor>();
        var actions = UnityEngine.Object.FindObjectsByType<TempleRoomAction>().ToDictionary(action => action.name);
        var results = new StringBuilder();
        bool background = Application.runInBackground;
        Application.runInBackground = true;
        double began = Clock();
        double waitUntil = began + 0.8;
        double lastAdvance = began;
        int index = 0;
        int phase = 0;
        bool jumped = false;
        double releaseJumpAt = 0;
        Transform pressFace = null;
        Vector3 restPosition = default;
        var motor = walker.GetComponentInChildren<TraversalMotor>();
        var echo = UnityEngine.Object.FindAnyObjectByType<EchoRealmRoom>();
        if (echo && !echo.Profile) echo = null;
        if (echo && !camera.TryGetComponent<EchoCameraLook>(out _)) camera.gameObject.AddComponent<EchoCameraLook>();
        var presentation = new List<EchoCheck>();
        EchoValidation.InteractionWatch interaction = null;
        var cameraTimer = new System.Diagnostics.Stopwatch();
        int cameraSamples = 0, lastCameraFrame = -1;
        Component cameraBlock = null;
        var echoVisuals = echo ? EchoValidation.CameraVisuals(echo.transform) : null;
        Vector3 blockedEye = default;
        string prefix = Path.Combine(output, route.version + "-echo");
        string traversalSeen = "";
        bool hangJumped = false;
        double hangSince = -1;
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
            if (echo)
            {
                if (interaction != null) presentation.Add(interaction.Write());
                presentation.Add(new EchoCheck { check = "play_route_camera_clipping",
                    status = !cameraBlock && cameraSamples > 0 ? "PASS" : "FAIL",
                    detail = cameraBlock ? "First camera obstruction: " + cameraBlock.name : "No camera obstructions.",
                    point = blockedEye, samples = cameraSamples, milliseconds = cameraTimer.Elapsed.TotalMilliseconds });
                EchoValidation.WriteChecks(prefix + "-play.csv", presentation);
                if (outcome.StartsWith("PASS") && (presentation.Any(check => check.status != "PASS") ||
                    File.Exists(prefix + "-edit.csv") && File.ReadLines(prefix + "-edit.csv").Skip(1).Any(row => row.Contains(",FAIL,"))))
                    outcome = "FAIL Echo presentation. See the Edit and Play check tables.";
            }
            results.AppendLine(outcome);
            File.WriteAllText(Path.Combine(output, route.version + "-route-check.txt"), results.ToString());
            EditorApplication.ExitPlaymode();
        }

        void Tick()
        {
            try
            {
                if (!EditorApplication.isPlaying || !walker) { Finish("FAIL missing Studio player."); return; }
                if (echo && Time.frameCount != lastCameraFrame)
                {
                    lastCameraFrame = Time.frameCount;
                    cameraTimer.Start();
                    var hit = EchoValidation.CameraObstruction(camera, echo.transform, echoVisuals);
                    cameraTimer.Stop();
                    cameraSamples++;
                    if (hit && !cameraBlock) { cameraBlock = hit; blockedEye = camera.transform.position; }
                }
                interaction?.Poll();
                double now = Clock();
                if (now > lastAdvance + 22)
                {
                    Finish("FAIL stop " + index + " timed out at " + walker.transform.position + (traversalSeen != "" ? " traversal " + traversalSeen : ""));
                    return;
                }
                if (now < waitUntil) return;
                PlayerController.TestJumpHeld = now < releaseJumpAt;
                var stop = route.stops[index];
                if (motor && motor.IsActive)
                {
                    var name = motor.State.ToString();
                    if (!traversalSeen.Contains(name)) traversalSeen += (traversalSeen == "" ? "" : ">") + name;
                    if (stop.jumpWhenHanging && !hangJumped &&
                        (motor.State == TraversalMotor.TraversalState.LedgeHang || motor.State == TraversalMotor.TraversalState.Shimmy))
                    {
                        // Let go of the stick (a sideways component would shimmy or hop), hang for 0.4 s, then Space alone = climb this ledge.
                        PlayerController.TestMoveOverride = Vector2.zero;
                        if (hangSince < 0) hangSince = now;
                        if (now - hangSince > .4 && motor.State == TraversalMotor.TraversalState.LedgeHang)
                        {
                            hangJumped = true;
                            PlayerController.TestJumpPressed = true;
                            PlayerController.TestJumpHeld = true;
                            releaseJumpAt = now + .2;
                        }
                        return;
                    }
                }
                PlayerController.TestRunOverride = stop.run;
                Vector3 delta = stop.point - walker.transform.position;
                if (phase == 0 && stop.jump && !jumped)
                {
                    if (now - lastAdvance < stop.settleBeforeJump) return;
                    jumped = true;
                    PlayerController.TestJumpPressed = true;
                    PlayerController.TestJumpHeld = true;
                    releaseJumpAt = now + (stop.jumpHold > 0 ? stop.jumpHold : .24);
                }
                Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
                if (stop.blockedAfterSeconds > 0 && phase == 0)
                {
                    if (flat.magnitude <= .35f && Mathf.Abs(delta.y) <= .37f)
                    {
                        Finish("FAIL unresolved route reached stop " + index + " at " + walker.transform.position);
                        return;
                    }
                    if (now - lastAdvance >= stop.blockedAfterSeconds)
                    {
                        PlayerController.TestMoveOverride = Vector2.zero;
                        results.AppendLine($"Blocked stop {index} at {walker.transform.position:F2}");
                        phase = 2;
                    }
                }
                if (phase == 0 && flat.magnitude > .16f)
                {
                    Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    Vector3 direction = flat.normalized;
                    PlayerController.TestMoveOverride = new Vector2(Vector3.Dot(direction, Vector3.Cross(Vector3.up, forward)),
                        Vector3.Dot(direction, forward));
                    return;
                }
                PlayerController.TestMoveOverride = Vector2.zero;
                if (phase == 0 && (Mathf.Abs(delta.y) > .37f || stop.jump && !capsule.isGrounded)) return;
                if (stop.expectNoPrompt)
                {
                    if (phase == 0)
                    {
                        if (stop.lookAt != Vector3.zero)
                        {
                            Vector3 look = stop.lookAt - walker.transform.position;
                            follow.SnapBehind(Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg);
                        }
                        phase = 4;
                        waitUntil = now + .75;
                        return;
                    }
                    if (phase == 4)
                    {
                        if (interactor.Current != null) { Finish("FAIL stop " + index + " offered a prompt: " + interactor.Current.Prompt); return; }
                        results.AppendLine($"No prompt at stop {index}");
                    }
                }
                if (!string.IsNullOrEmpty(stop.invoke))
                {
                    var action = actions[stop.invoke];
                    if (phase == 0)
                    {
                        Vector3 look = action.InteractPoint - walker.transform.position;
                        follow.SnapBehind(Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg);
                        phase = 1;
                        waitUntil = now + .75;
                        return;
                    }
                    if (phase == 1)
                    {
                        if (!ReferenceEquals(interactor.Current, action)) { Finish("FAIL no prompt for " + stop.invoke); return; }
                        results.AppendLine("Prompt " + interactor.Current.Prompt);
                        Capture(camera, output, route.version, index, "before-" + stop.capture);
                        var faces = new SerializedObject(action).FindProperty("pressFaces");
                        if (faces.arraySize > 0)
                        {
                            pressFace = faces.GetArrayElementAtIndex(0).objectReferenceValue as Transform;
                            if (pressFace) restPosition = pressFace.localPosition;
                        }
                        if (echo) interaction = new EchoValidation.InteractionWatch(camera, walker.transform, prefix + "-stop-" + index);
                        interactor.Current.Interact();
                        if (action.Resolved != stop.shouldResolve) { Finish("FAIL unexpected state for " + stop.invoke); return; }
                        if (!string.IsNullOrEmpty(stop.expect) && !action.Prompt.Contains(stop.expect))
                        {
                            Finish("FAIL unexpected interaction feedback " + action.Prompt);
                            return;
                        }
                        phase = pressFace ? 3 : 2;
                        waitUntil = now + (pressFace ? .15 : 1.45);
                        return;
                    }
                    if (phase == 3)
                    {
                        float travel = Vector3.Distance(restPosition, pressFace.localPosition);
                        if (travel < .03f) { Finish("FAIL rune did not visibly depress: " + stop.invoke); return; }
                        results.AppendLine($"Rune pressed {travel:F2} m: {stop.invoke}");
                        Capture(camera, output, route.version, index, "pressed-" + stop.capture);
                        phase = 2;
                        waitUntil = now + 1.3;
                        return;
                    }
                    if (pressFace)
                    {
                        if (Vector3.Distance(restPosition, pressFace.localPosition) > .005f)
                        { Finish("FAIL rune did not return: " + stop.invoke); return; }
                        pressFace = null;
                    }
                }
                if (interaction != null)
                {
                    if (!interaction.Finished) return;
                    presentation.Add(interaction.Write());
                    interaction = null;
                }
                if (!string.IsNullOrEmpty(stop.capture)) Capture(camera, output, route.version, index, stop.capture);
                results.AppendLine($"Stop {index} at {walker.transform.position:F2}" + (traversalSeen != "" ? " traversal " + traversalSeen : ""));
                if (stop.jumpWhenHanging && !hangJumped) { Finish("FAIL stop " + index + " expected a ledge grab and got none"); return; }
                if (++index == route.stops.Length) { Finish("PASS all route stops and expected interaction states."); return; }
                traversalSeen = "";
                hangJumped = false;
                hangSince = -1;
                jumped = false;
                phase = 0;
                lastAdvance = now;
                waitUntil = now;
            }
            catch (Exception error) { Finish(error.ToString()); }
        }
    }

    private static void Capture(Camera camera, string folder, string version, int index, string label)
    {
        const int width = 960, height = 540;
        var previous = RenderTexture.active;
        var target = camera.targetTexture;
        var imageTarget = RenderTexture.GetTemporary(width, height, 24);
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = imageTarget;
            camera.Render();
            RenderTexture.active = imageTarget;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, $"{version}-play-{index:00}-{label}.png"), image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = target;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(imageTarget);
            UnityEngine.Object.Destroy(image);
        }
    }
}
