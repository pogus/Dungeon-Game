#if UNITY_EDITOR
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>V8-03/04 Play check with the actual owner: swim onto the refitted bank, then swim into the cave mouth
/// against V8_CaveBlocker and turn the camera into the invisible wall. Measures, never edits the scene.
/// WaterPlayChecksV8.Begin() enters Play; the report lands in reports/V8/swim_play.txt and Play stops by itself.</summary>
[InitializeOnLoad]
public static class WaterPlayChecksV8
{
    const string Key = "Reliquary.V8WaterPlay";
    const string Dir = "Docs/Hub/Overnight/reports/V8/play/";
    const string Report = "Docs/Hub/Overnight/reports/V8/swim_play.txt";
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    static PlayerController player; static PlayerSwimMotor swim; static CameraFollow follow;
    static int phase, toggles; static bool lastSwim, fail;
    static double deadline; static float started, minY, maxAlong, minCamDist, maxCamDist, maxCamStep, lastCamDist;
    static string log;

    static WaterPlayChecksV8()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            { phase = 0; player = null; log = ""; fail = false; deadline = EditorApplication.timeSinceStartup + 90; EditorApplication.update += Tick; }
            if (state == PlayModeStateChange.ExitingPlayMode) { EditorApplication.update -= Tick; PlayerController.TestMoveOverride = null; CameraFollow.TestLockLook = false; }
        };
    }
    public static void Begin() { Directory.CreateDirectory(Dir); File.WriteAllText(Report, "RUNNING"); SessionState.SetBool(Key, true); EditorApplication.isPlaying = true; }
    static void Finish()
    {
        log += (fail ? "FAIL" : "PASS") + " overall. Actual owner in the editor, scripted input; physical keyboard, remote player and standalone not covered.\n";
        File.WriteAllText(Report, log); PlayerController.TestMoveOverride = null; CameraFollow.TestLockLook = false;
        EditorApplication.update -= Tick; SessionState.SetBool(Key, false); EditorApplication.isPlaying = false;
    }
    static string F(float v) => v.ToString("F2", CI);
    static string V(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";
    static void Line(bool ok, string text) { if (!ok) fail = true; log += (ok ? "PASS " : "FAIL ") + text + "\n"; }
    static void Shot(string name)
    {
        var cam = Camera.main;
        using (var shot = new TempleV6Video.Shooter(960, 540)) File.WriteAllBytes(Dir + name + ".jpg", shot.Shot(cam.transform.position, cam.transform.position + cam.transform.forward * 10, cam.fieldOfView));
    }
    static bool Place(float x, float z, float yaw)
    {
        if (!SurfaceWaterVolume.Find(new Vector3(x, 0, z), out float h)) return false;
        player.TestTeleport(new Vector3(x, h - .9f, z), yaw); follow.TestSetLook(yaw, 15);
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        typeof(CameraFollow).GetField("targetDistance", flags).SetValue(follow, 4f); typeof(CameraFollow).GetField("currentDistance", flags).SetValue(follow, 4f);
        toggles = 0; lastSwim = true; minY = float.MaxValue; maxAlong = float.NegativeInfinity; minCamDist = float.MaxValue; maxCamDist = 0; maxCamStep = 0; lastCamDist = -1;
        started = Time.time; return true;
    }
    static float GroundY(Vector3 p) => Physics.Raycast(new Vector3(p.x, p.y + 1.5f, p.z), Vector3.down, out var hit, 40, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : float.NaN;
    static void Track(BoxCollider wall)
    {
        bool s = swim.IsActive; if (s != lastSwim) { toggles++; lastSwim = s; }
        var p = player.transform.position; minY = Mathf.Min(minY, p.y);
        if (wall) { var n = wall.transform.right; if (n.x < 0) n = -n; maxAlong = Mathf.Max(maxAlong, Vector3.Dot(p - wall.transform.position, n)); }
        float d = Vector3.Distance(Camera.main.transform.position, p + Vector3.up * 1.2f);
        if (lastCamDist >= 0 && Time.time - started > 2.5f) maxCamStep = Mathf.Max(maxCamStep, Mathf.Abs(d - lastCamDist));
        lastCamDist = d; if (Time.time - started > 2.5f) { minCamDist = Mathf.Min(minCamDist, d); maxCamDist = Mathf.Max(maxCamDist, d); }
    }
    static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        if (phase == 0)
        {
            if (EditorApplication.timeSinceStartup > deadline) { Line(false, "startup timed out without rendered owner"); Finish(); return; }
            foreach (var p in Object.FindObjectsByType<PlayerController>()) if (p.isOwner && p.GetComponentsInChildren<SkinnedMeshRenderer>().Length > 0) { player = p; break; }
            if (!player) return;
            swim = player.GetComponent<PlayerSwimMotor>(); follow = Camera.main ? Camera.main.GetComponent<CameraFollow>() : null;
            if (!follow) { Line(false, "no owner follow camera"); Finish(); return; }
            CameraFollow.TestLockLook = true; PlayerController.TestMoveOverride = Vector2.zero;
            // bank: known river point 9 m downstream of the refitted edge (sections 1584-1602), heading at it
            if (!Place(-30f, 375f, 5)) { Line(false, "no water at the bank start point"); Finish(); return; }
            phase = 1; return;
        }
        if (!player) { Line(false, "owner disappeared in phase " + phase); Finish(); return; }
        float t = Time.time - started;
        var wall = GameObject.Find("V8_CaveBlocker") ? GameObject.Find("V8_CaveBlocker").GetComponent<BoxCollider>() : null;
        if (phase == 1)
        {
            if (t > .8f && PlayerController.TestMoveOverride == Vector2.zero) { Line(swim.IsActive, "bank: owner swimming in the river at " + V(player.transform.position)); PlayerController.TestMoveOverride = Vector2.up; }
            Track(null);
            if (t > 12f)
            {
                var p = player.transform.position; float g = GroundY(p); Shot("bank_owner");
                bool has = SurfaceWaterVolume.Find(p, out float h);
                Line(!float.IsNaN(g) && p.y > g - .3f && minY > 40, "bank: after 11 s toward the refitted bank owner at " + V(p) + ", ground " + F(g) + ", water " + (has ? F(h) : "none") + ", swimming " + swim.IsActive + ", lowest y " + F(minY));
                Line(toggles <= 2, "bank: swim state changed " + toggles + " times on the way out (more than 2 = flicker at the waterline)");
                Line(maxCamStep < .6f, "bank: largest camera-distance jump between frames " + F(maxCamStep) + " m");
                PlayerController.TestMoveOverride = Vector2.zero;
                if (!wall) { Line(false, "V8_CaveBlocker missing"); Finish(); return; }
                if (!Place(250f, 235.8f, 90)) { Line(false, "no water at the cave start point"); Finish(); return; }
                phase = 2;
            }
        }
        else if (phase == 2)
        {
            if (t > .8f && PlayerController.TestMoveOverride == Vector2.zero) { Line(swim.IsActive, "cave: owner swimming at the cave mouth " + V(player.transform.position)); PlayerController.TestMoveOverride = Vector2.up; }
            Track(wall);
            if (t > 8f)
            {
                var p = player.transform.position; Shot("cave_owner_forward");
                Line(maxAlong < -.3f, "cave: 7 s swimming into the cave, owner stopped at " + V(p) + "; closest centre-to-wall-plane " + F(maxAlong) + " m (wall half thickness .4, capsule radius .3)");
                Line(toggles <= 2, "cave: swim state changed " + toggles + " times, swimming at the wall " + swim.IsActive);
                Line(maxCamStep < .6f, "cave forward: camera distance " + F(minCamDist) + "-" + F(maxCamDist) + " m, largest jump between frames " + F(maxCamStep) + " m");
                PlayerController.TestMoveOverride = Vector2.zero; follow.TestSetLook(270, 15);
                minCamDist = float.MaxValue; maxCamDist = 0; maxCamStep = 0; lastCamDist = -1; started = Time.time; phase = 3;
            }
        }
        else if (phase == 3)
        {
            Track(wall);
            if (t > 3f)
            {
                var cam = Camera.main.transform.position; var n = wall.transform.right; if (n.x < 0) n = -n;
                float camAlong = Vector3.Dot(cam - wall.transform.position, n); Shot("cave_owner_lookback");
                log += "INFO cave look-back (camera on the wall side): camera distance " + F(minCamDist) + "-" + F(maxCamDist) + " m of 4 m wanted, camera " + F(camAlong) + " m from the wall plane, largest jump " + F(maxCamStep) + " m\n";
                Line(maxCamStep < .6f, "cave look-back: camera does not jump or shake at the invisible wall (it may pass through it: the follow camera sphere-cast starts too close to the wall to see it, which only shows the player from inside the cave)");
                Finish();
            }
        }
    }
}
#endif
