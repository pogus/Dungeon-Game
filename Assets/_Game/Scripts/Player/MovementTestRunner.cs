#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Plays a scripted movement test in Play mode and records it, so a change to movement or animation
/// can be measured and watched instead of guessed at.
///
/// Scenarios are text files in Tools/MovementTests/*.txt, one command per line:
///   spawn x y z yaw      teleport, face yaw, camera behind the player, settle
///   look yaw pitch       set the game camera
///   wait seconds
///   move x y [run]       hold a move input (camera relative) until the next move/stop
///   stop
///   jump seconds         press jump and hold it this long (the script carries on meanwhile)
///   drop                 press drop (left ctrl)
///   until COND [timeout] grounded | air | wall | state:Name | notstate:Name  (fails the run on timeout)
///   walljumps N [alt]    from a wall slide: jump, wait for the next wall, up to N times. Stops on a
///                        grab or on landing. alt = flip the forward input each jump (W, S, W...)
///   grab topY            from where the player stands, hang on the ledge with this top height
///   mark text            writes a line to the log
///   cams close           close side view plus front/ and back/ views, for judging a body's motion
///   supersprint          press the super sprint toggle (key 1)
///   sprintcap N          override the sprint clip's playback cap
///
/// Output in Recordings/MovementTests/NAME/ (gitignored): data.csv with one row per frame and, unless
/// frames are off, game/ and side/ JPEG sequences. Time.captureFramerate fixes game time at 60 fps, so
/// the result does not depend on how long rendering takes.
///
/// Start from Unity MCP RunCommand while playing: MovementTestRunner.Run("jump_full");
/// </summary>
[DefaultExecutionOrder(10000)]
public class MovementTestRunner : MonoBehaviour
{
    public static bool IsRunning { get; private set; }
    public static string LastResult { get; private set; } = "";

    private const int Width = 960, Height = 540, Fps = 60;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private string testName, outDir;
    private bool frames;
    private PlayerController player;
    private TraversalMotor traversal;
    private Animator animator;
    private CameraFollow follow;
    private Camera gameCam, sideCam, frontCam, backCam;
    private float restoreSprintCap = -1f;
    private float sideDistance = 7f;
    private RenderTexture rt;
    private Texture2D readback;
    private StringBuilder csv;
    private readonly List<string> log = new List<string>();
    private int frame;
    private float startTime, jumpReleaseAt = -1f;
    private FieldInfo fVelocity, fMoveVelocity, fGrounded, fFootLift, fLedgeOffset, fWall;
    private Transform model;

    public static string Run(string name, bool frames = true)
    {
        if (!EditorApplication.isPlaying) return "not playing";
        if (IsRunning) return "already running";
        string path = Path.Combine(ProjectRoot, "Tools/MovementTests", name + ".txt");
        if (!File.Exists(path)) return "no scenario " + path;

        PlayerController owner = null;
        foreach (var p in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
            if (p.isOwner) owner = p;
        if (owner == null) return "no local player yet";

        var go = new GameObject("MovementTestRunner");
        var r = go.AddComponent<MovementTestRunner>();
        r.Begin(name, File.ReadAllLines(path), owner, frames);
        return "started " + name;
    }

    /// <summary>Runs several scenarios one after the other. Names separated by ';'.</summary>
    public static string RunMany(string names, bool frames = true)
    {
        var queue = new Queue<string>(names.Split(';'));
        void Next()
        {
            if (IsRunning) return;
            if (queue.Count == 0 || !EditorApplication.isPlaying) { EditorApplication.update -= Next; return; }
            Run(queue.Dequeue(), frames);
        }
        EditorApplication.update += Next;
        return "queued " + queue.Count;
    }

    private static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;

    private void Begin(string name, string[] script, PlayerController owner, bool withFrames)
    {
        IsRunning = true;
        testName = name;
        frames = withFrames;
        player = owner;
        traversal = owner.GetComponent<TraversalMotor>();
        animator = owner.GetComponentInChildren<Animator>();
        follow = FindFirstObjectByType<CameraFollow>();
        gameCam = Camera.main;

        var t = typeof(PlayerController);
        fVelocity = t.GetField("velocity", Priv);
        fMoveVelocity = t.GetField("moveVelocity", Priv);
        fGrounded = t.GetField("isGrounded", Priv);
        fFootLift = t.GetField("footLift", Priv);
        fLedgeOffset = t.GetField("ledgeOffset", Priv);
        fWall = t.GetField("isWallSliding", Priv);
        model = animator.transform.Find("Model");

        outDir = Path.Combine(ProjectRoot, "Recordings/MovementTests", name);
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        Directory.CreateDirectory(outDir);

        if (frames)
        {
            Directory.CreateDirectory(Path.Combine(outDir, "game"));
            Directory.CreateDirectory(Path.Combine(outDir, "side"));
            rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            readback = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var sideGo = new GameObject("MovementTestSideCamera");
            sideGo.transform.SetParent(transform);
            sideCam = sideGo.AddComponent<Camera>();
            sideCam.enabled = false;
            sideCam.fieldOfView = 35f;
            sideCam.nearClipPlane = 0.1f;
            sideCam.farClipPlane = 500f;
        }

        csv = new StringBuilder("frame,t,x,y,z,yaw,velY,hSpeed,grounded,state,footLift,ledgeOffset,modelY,hipsY,headY,hipsX,hipsZ,headX,headZ," +
                                "drawX,drawZ,hipYaw,hipRoll,hipPitch,lkneeX,lkneeZ,rkneeX,rkneeZ," +
                                "lhx,lhy,lhz,rhx,rhy,rhz,lfx,lfy,lfz,rfx,rfy,rfz,camx,camy,camz,wall,refused,clips\n");
        Application.runInBackground = true;
        Time.captureFramerate = Fps;
        CameraFollow.TestLockLook = true;
        PlayerController.TestMoveOverride = Vector2.zero;
        PlayerController.TestRunOverride = false;
        PlayerController.TestJumpHeld = false;
        startTime = Time.time;
        StartCoroutine(Play(script));
    }

    private IEnumerator Play(string[] script)
    {
        string failure = null;
        foreach (var raw in script)
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            string[] a = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            log.Add($"{frame} t={Time.time - startTime:F2} {line}");

            switch (a[0])
            {
                case "spawn":
                    player.TestTeleport(new Vector3(F(a[1]), F(a[2]), F(a[3])), F(a[4]));
                    if (follow) follow.TestSetLook(F(a[4]), 15f);
                    PlayerController.TestMoveOverride = Vector2.zero;
                    yield return Seconds(0.75f);
                    break;
                case "look":
                    if (follow) follow.TestSetLook(F(a[1]), F(a[2]));
                    break;
                case "wait":
                    yield return Seconds(F(a[1]));
                    break;
                case "move":
                    PlayerController.TestMoveOverride = new Vector2(F(a[1]), F(a[2]));
                    PlayerController.TestRunOverride = a.Length > 3 && a[3] == "run";
                    break;
                case "stop":
                    PlayerController.TestMoveOverride = Vector2.zero;
                    PlayerController.TestRunOverride = false;
                    break;
                case "jump":
                    PlayerController.TestJumpPressed = true;
                    PlayerController.TestJumpHeld = true;
                    jumpReleaseAt = Time.time + F(a[1]);
                    break;
                case "drop":
                    PlayerController.TestDropPressed = true;
                    break;
                case "mark":
                    break;
                case "supersprint":
                    PlayerController.TestSuperSprintPressed = true;
                    break;
                case "sprintcap":
                    restoreSprintCap = (float)typeof(PlayerController).GetField("maxSprintClipSpeedup", Priv).GetValue(player);
                    typeof(PlayerController).GetField("maxSprintClipSpeedup", Priv).SetValue(player, F(a[1]));
                    break;
                case "cams":
                    sideDistance = 4.2f;
                    if (frames)
                    {
                        Directory.CreateDirectory(Path.Combine(outDir, "front"));
                        var frontGo = new GameObject("MovementTestFrontCamera");
                        frontGo.transform.SetParent(transform);
                        frontCam = frontGo.AddComponent<Camera>();
                        frontCam.enabled = false;
                        frontCam.fieldOfView = 35f;
                        frontCam.nearClipPlane = 0.1f;
                        frontCam.farClipPlane = 500f;

                        Directory.CreateDirectory(Path.Combine(outDir, "back"));
                        var backGo = new GameObject("MovementTestBackCamera");
                        backGo.transform.SetParent(transform);
                        backCam = backGo.AddComponent<Camera>();
                        backCam.enabled = false;
                        backCam.fieldOfView = 35f;
                        backCam.nearClipPlane = 0.1f;
                        backCam.farClipPlane = 500f;
                    }
                    break;
                case "grab":
                    if (!GrabAt(F(a[1]))) failure = "no ledge to grab: " + line + " (" + traversal.LastLedgeRejection + ")";
                    break;
                case "walljumps":
                    int count = int.Parse(a[1], Inv);
                    bool alt = a.Length > 2 && a[2] == "alt";
                    for (int i = 0; i < count; i++)
                    {
                        float from = player.transform.position.y;
                        if (alt && PlayerController.TestMoveOverride.HasValue) PlayerController.TestMoveOverride = -PlayerController.TestMoveOverride.Value;
                        PlayerController.TestJumpPressed = true;
                        PlayerController.TestJumpHeld = true;
                        jumpReleaseAt = Time.time + 0.1f;
                        yield return Seconds(0.1f);
                        float wallLimit = Time.time + 3f;
                        while (!IsWallSliding && !traversal.IsActive && !player.IsGrounded && Time.time < wallLimit) yield return null;
                        log.Add($"{frame} wall jump {i + 1}: y {from:F2} -> {player.transform.position.y:F2} wall={IsWallSliding} grounded={player.IsGrounded} state={traversal.State}");
                        if (!IsWallSliding) break;
                    }
                    break;
                case "until":
                    float limit = Time.time + (a.Length > 2 ? F(a[2]) : 5f);
                    while (!Check(a[1]))
                    {
                        if (Time.time > limit) { failure = $"timed out: {line} (state {traversal.State}, last refused: {traversal.LastLedgeRejection})"; break; }
                        yield return null;
                    }
                    break;
                default:
                    failure = "unknown command: " + line;
                    break;
            }
            if (failure != null) break;
        }

        Finish(failure);
    }

    private IEnumerator Seconds(float s)
    {
        float end = Time.time + s;
        while (Time.time < end) yield return null;
    }

    private bool Check(string cond)
    {
        if (cond == "grounded") return player.IsGrounded;
        if (cond == "air") return !player.IsGrounded;
        if (cond == "wall") return IsWallSliding;
        if (cond.StartsWith("state:")) return traversal.State.ToString() == cond.Substring(6);
        if (cond.StartsWith("notstate:")) return traversal.State.ToString() != cond.Substring(9);
        return true;
    }

    private bool GrabAt(float topY)
    {
        Vector3 fwd = player.transform.forward;
        Vector3 origin = new Vector3(player.transform.position.x, topY - 0.06f, player.transform.position.z);
        if (!Physics.Raycast(origin, fwd, out RaycastHit wall, 3f, ~0, QueryTriggerInteraction.Ignore)) return false;
        player.TestTeleport(new Vector3(origin.x, topY - 1.5f, origin.z), player.transform.eulerAngles.y);
        RaycastHit surface = wall;
        surface.point = new Vector3(wall.point.x, topY, wall.point.z);
        traversal.GrabLedge(wall, surface);
        return traversal.IsActive;
    }

    private bool IsWallSliding => (bool)fWall.GetValue(player);

    private void LateUpdate()
    {
        if (jumpReleaseAt >= 0f && Time.time >= jumpReleaseAt)
        {
            PlayerController.TestJumpHeld = false;
            jumpReleaseAt = -1f;
        }
        Record();
        if (frames) Capture();
        frame++;
    }

    private void Record()
    {
        Vector3 p = player.transform.position;
        Vector3 cam = gameCam ? gameCam.transform.position : Vector3.zero;
        var sb = csv;
        sb.Append(frame).Append(',');
        N(sb, Time.time - startTime); V(sb, p);
        N(sb, player.transform.eulerAngles.y);
        N(sb, ((Vector3)fVelocity.GetValue(player)).y);
        N(sb, ((Vector3)fMoveVelocity.GetValue(player)).magnitude);
        sb.Append((bool)fGrounded.GetValue(player) ? 1 : 0).Append(',');
        sb.Append(traversal.State).Append(',');
        N(sb, (float)fFootLift.GetValue(player));
        N(sb, (float)fLedgeOffset.GetValue(player));
        N(sb, model ? model.position.y - p.y : 0f);
        N(sb, Bone(HumanBodyBones.Hips).y);
        N(sb, Bone(HumanBodyBones.Head).y);
        N(sb, Bone(HumanBodyBones.Hips).x);
        N(sb, Bone(HumanBodyBones.Hips).z);
        N(sb, Bone(HumanBodyBones.Head).x);
        N(sb, Bone(HumanBodyBones.Head).z);
        Vector3 drawnPos = model ? model.position : p;
        N(sb, drawnPos.x);
        N(sb, drawnPos.z);
        // The hips' turn, tilt and pitch against the body's facing, from the line between the upper legs.
        Vector3 hipLine = Bone(HumanBodyBones.RightUpperLeg) - Bone(HumanBodyBones.LeftUpperLeg);
        Vector3 hipUp = Bone(HumanBodyBones.Spine) - Bone(HumanBodyBones.Hips);
        Vector3 localLine = Quaternion.Inverse(player.transform.rotation) * hipLine;
        Vector3 localUp = Quaternion.Inverse(player.transform.rotation) * hipUp;
        N(sb, Mathf.Atan2(localLine.z, localLine.x) * Mathf.Rad2Deg);
        N(sb, Mathf.Atan2(localLine.y, localLine.x) * Mathf.Rad2Deg);
        N(sb, Mathf.Atan2(localUp.z, localUp.y) * Mathf.Rad2Deg);
        N(sb, Bone(HumanBodyBones.LeftLowerLeg).x);
        N(sb, Bone(HumanBodyBones.LeftLowerLeg).z);
        N(sb, Bone(HumanBodyBones.RightLowerLeg).x);
        N(sb, Bone(HumanBodyBones.RightLowerLeg).z);
        V(sb, Bone(HumanBodyBones.LeftHand));
        V(sb, Bone(HumanBodyBones.RightHand));
        V(sb, Bone(HumanBodyBones.LeftFoot));
        V(sb, Bone(HumanBodyBones.RightFoot));
        V(sb, cam);
        sb.Append(IsWallSliding ? 1 : 0).Append(',');
        sb.Append(traversal.LastLedgeRejection.Replace(',', ';')).Append(',');
        foreach (var c in animator.GetCurrentAnimatorClipInfo(0))
            if (c.weight > 0.05f) sb.Append(c.clip.name).Append(':').Append(c.weight.ToString("F2", Inv)).Append(' ');
        if (animator.IsInTransition(0))
        {
            sb.Append("| ");
            foreach (var c in animator.GetNextAnimatorClipInfo(0))
                if (c.weight > 0.05f) sb.Append(c.clip.name).Append(':').Append(c.weight.ToString("F2", Inv)).Append(' ');
        }
        sb.Append('\n');
    }

    private void Capture()
    {
        if (gameCam == null) return;
        RenderTo(gameCam, "game");

        // Side view of the whole body: to the right of where the game camera looks, following the player.
        Vector3 right = gameCam.transform.right; right.y = 0f; right.Normalize();
        // Follow the drawn body, not the capsule: the capsule moves in 50 Hz physics steps, so at 60 fps
        // a camera on it stands still every 6th frame and makes a smooth run look like it stutters.
        Vector3 drawn = model ? model.position : player.transform.position;
        Vector3 target = new Vector3(drawn.x, player.transform.position.y + 1.0f, drawn.z);
        if (backCam != null)
        {
            Vector3 behind = player.transform.forward; behind.y = 0f; behind.Normalize();
            backCam.transform.position = target - behind * 3.2f + Vector3.up * 0.25f;
            backCam.transform.rotation = Quaternion.LookRotation(target + Vector3.down * 0.25f - backCam.transform.position);
            RenderTo(backCam, "back");
        }
        sideCam.transform.position = target + right * sideDistance + Vector3.up * 0.4f;
        sideCam.transform.rotation = Quaternion.LookRotation(target - sideCam.transform.position);
        RenderTo(sideCam, "side");
        if (frontCam != null)
        {
            Vector3 ahead = player.transform.forward; ahead.y = 0f; ahead.Normalize();
            frontCam.transform.position = target + ahead * 4.2f - right * 1.2f + Vector3.up * 0.2f;
            frontCam.transform.rotation = Quaternion.LookRotation(target - frontCam.transform.position);
            RenderTo(frontCam, "front");
        }
    }

    private void RenderTo(Camera cam, string folder)
    {
        var old = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = old;
        var active = RenderTexture.active;
        RenderTexture.active = rt;
        readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
        RenderTexture.active = active;
        File.WriteAllBytes(Path.Combine(outDir, folder, frame.ToString("D5") + ".jpg"), readback.EncodeToJPG(88));
    }

    private void Finish(string failure)
    {
        PlayerController.TestMoveOverride = null;
        PlayerController.TestRunOverride = false;
        PlayerController.TestJumpHeld = false;
        CameraFollow.TestLockLook = false;
        Time.captureFramerate = 0;
        if (restoreSprintCap >= 0f)
        {
            typeof(PlayerController).GetField("maxSprintClipSpeedup", Priv).SetValue(player, restoreSprintCap);
            restoreSprintCap = -1f;
        }
        // Don't leave super sprint on for the next test or for playing.
        PlayerController.TestSuperSprintPressed = false;
        PlayerController.TestJumpPressed = false; // a last press in a script would jump at the next test's start
        if ((bool)typeof(PlayerController).GetField("superSprintOn", Priv).GetValue(player))
            typeof(PlayerController).GetField("superSprintOn", Priv).SetValue(player, false);

        File.WriteAllText(Path.Combine(outDir, "data.csv"), csv.ToString());
        log.Add(failure != null ? "FAILED: " + failure : "OK");
        File.WriteAllLines(Path.Combine(outDir, "log.txt"), log);

        LastResult = $"{testName}: {(failure ?? "OK")}, {frame} frames, in {outDir}";
        Debug.Log("[MovementTest] " + LastResult);
        IsRunning = false;
        if (rt) { rt.Release(); Destroy(rt); }
        if (readback) Destroy(readback);
        Destroy(gameObject);
    }

    private Vector3 Bone(HumanBodyBones b)
    {
        var t = animator.GetBoneTransform(b);
        return t ? t.position : Vector3.zero;
    }

    private static float F(string s) => float.Parse(s, Inv);
    private static void N(StringBuilder sb, float v) => sb.Append(v.ToString("F4", Inv)).Append(',');
    private static void V(StringBuilder sb, Vector3 v) { N(sb, v.x); N(sb, v.y); N(sb, v.z); }
}
#endif
