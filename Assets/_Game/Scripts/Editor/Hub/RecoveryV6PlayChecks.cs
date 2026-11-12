#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Runs on the actual spawned owner through the normal player fixed-step simulation.</summary>
[InitializeOnLoad]
public static class RecoveryV6PlayChecks
{
    const string Key = "Reliquary.RecoveryV6.Play";
    const string Report = "Docs/Hub/Overnight/reports/V6/swim_play.txt";
    static PlayerController player;
    static int phase;
    static double deadline;
    static float startTime, height;
    static Vector3 start;
    static Vector3 jettyTarget;
    static GameObject shallow;
    static string log;
    static RecoveryV6PlayChecks()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key + ".Jetty", false))
            { deadline = EditorApplication.timeSinceStartup + 90; EditorApplication.update += JettyTick; }
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            { phase = 0; log = ""; player = null; deadline = EditorApplication.timeSinceStartup + 60; EditorApplication.update += Tick; }
            if (state == PlayModeStateChange.ExitingPlayMode) { PlayerController.TestMoveOverride = null; EditorApplication.update -= Tick; }
        };
    }
    public static void BeginJettyCheck()
    {
        File.WriteAllText("Docs/Hub/Overnight/reports/V6/jetty_simulation.txt", "RUNNING");
        SessionState.SetBool(Key + ".Jetty", true); EditorApplication.isPlaying = true;
    }
    static void JettyTick()
    {
        bool ready = false;
        foreach (var p in Object.FindObjectsByType<PlayerController>()) if (p.isOwner && p.GetComponentsInChildren<SkinnedMeshRenderer>().Length > 0) ready = true;
        if (!ready && EditorApplication.timeSinceStartup < deadline) return;
        var report = ready ? CheckJettySimulation() : "FAIL local host never produced a rendered owner";
        File.WriteAllText("Docs/Hub/Overnight/reports/V6/jetty_simulation.txt", report);
        SessionState.SetBool(Key + ".Jetty", false); EditorApplication.update -= JettyTick; EditorApplication.isPlaying = false;
    }
    public static void Begin()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Report)); File.WriteAllText(Report, "RUNNING");
        SessionState.SetBool(Key, true); EditorApplication.isPlaying = true;
    }
    public static string CheckJettySimulation()
    {
        if (!EditorApplication.isPlaying) return "FAIL jetty simulation requires Play";
        PlayerController p = null;
        foreach (var candidate in Object.FindObjectsByType<PlayerController>()) if (candidate.isOwner) { p = candidate; break; }
        if (!p) return "FAIL no owner for jetty simulation";
        Collider deck = null; foreach (var col in Object.FindObjectsByType<Collider>()) if (col.name == "Main_Deck") deck = col;
        var position = deck.bounds.center; position.x = deck.bounds.min.x - .7f; position.z += 2f;
        if (!SurfaceWaterVolume.Find(position, out float h)) return "FAIL jetty is not above water";
        position.y = h - .9f; p.TestTeleport(position, 90);
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var input = typeof(PlayerController).GetField("ledgeMoveInput", flags);
        var jump = typeof(PlayerController).GetField("jumpFlag", flags);
        var simulate = typeof(PlayerController).GetMethod("Simulate", flags);
        var traversal = (TraversalMotor)typeof(PlayerController).GetField("traversalMotor", flags).GetValue(p);
        bool grabbed = false;
        for (int i = 0; i < 140; i++)
        {
            if (Camera.main) Camera.main.transform.rotation = Quaternion.Euler(0, 90, 0);
            input.SetValue(p, Vector2.up); simulate.Invoke(p, null); p.GetComponent<Animator>().Update(Time.fixedDeltaTime);
            if (traversal.IsActive) { grabbed = true; break; }
        }
        if (!grabbed)
        {
            string message = "FAIL fixed-step actual-owner jetty grab at " + p.transform.position;
            var capsule = p.GetComponent<CharacterController>();
            foreach (float elevation in new[] { .5f, .85f, 1.2f })
                foreach (var hit in Physics.SphereCastAll(p.transform.position + Vector3.up * capsule.height * elevation, capsule.radius * .7f, Vector3.right, 2f, ~0, QueryTriggerInteraction.Ignore))
                    message += "\nheight " + elevation + " collider " + hit.collider.name + " tag " + hit.collider.tag + " at " + hit.point + " normal " + hit.normal;
            return message;
        }
        jump.SetValue(p, true);
        for (int i = 0; i < 400 && traversal.IsActive; i++) { input.SetValue(p, Vector2.up); simulate.Invoke(p, null); p.GetComponent<Animator>().Update(Time.fixedDeltaTime); }
        // The climb ends on the parapet. Keep holding forward to step down onto the deck.
        var update = typeof(PlayerController).GetMethod("Update", flags);
        PlayerController.TestMoveOverride = Vector2.up;
        try
        {
            for (int i = 0; i < 45 && !traversal.IsActive; i++)
            {
                if (Camera.main) Camera.main.transform.rotation = Quaternion.Euler(0, 90, 0);
                update.Invoke(p, null); simulate.Invoke(p, null); p.GetComponent<Animator>().Update(Time.fixedDeltaTime);
            }
        }
        finally { PlayerController.TestMoveOverride = null; }
        var landing = p.transform.position; landing.y = deck.bounds.center.y;
        return !traversal.IsActive && p.transform.position.y > deck.bounds.max.y - .15f && deck.bounds.Contains(landing)
            ? "PASS actual owner fixed-step swim -> fishing jetty grab -> climb onto deck at " + p.transform.position
            : "FAIL grabbed jetty but climb did not finish at " + p.transform.position;
    }
    static void Finish(string message)
    {
        log += message + "\n"; File.WriteAllText(Report, log); PlayerController.TestMoveOverride = null;
        if (shallow) Object.Destroy(shallow);
        SessionState.SetBool(Key, false); EditorApplication.update -= Tick; EditorApplication.isPlaying = false;
    }
    static void Tick()
    {
        if (EditorApplication.timeSinceStartup > deadline) { Finish("FAIL timeout phase " + phase); return; }
        if (phase == 0)
        {
            // EnteredPlayMode can still expose the editor's previous scene objects during startup.
            // Wait for the local host and its spawned player to survive the first simulation frames.
            if (Time.time < 2f) return;
            foreach (var p in Object.FindObjectsByType<PlayerController>()) if (p.isOwner && p.GetComponentsInChildren<SkinnedMeshRenderer>().Length > 0) { player = p; break; }
            if (!player) return;
            log += "PASS direct Play spawned rendered owner player\n";
            var volume = GameObject.Find("RiverSurface").GetComponent<SurfaceWaterVolume>(); volume.Rebuild();
            var mf = volume.surface; var v = mf.sharedMesh.vertices; var t = mf.sharedMesh.triangles;
            bool found = false;
            for (int i = 0; i < t.Length; i += 3)
            {
                var p = mf.transform.TransformPoint((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3);
                if (Physics.Raycast(p + Vector3.up * .1f, Vector3.down, 1.8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                bool roomy = true;
                foreach (var d in new[] { Vector3.forward * 4, Vector3.back * 4, Vector3.left * 4, Vector3.right * 4 }) if (!volume.Sample(p + d, out _)) roomy = false;
                if (!roomy) continue;
                start = p - Vector3.up * .9f; height = p.y; found = true; break;
            }
            if (!found) { Finish("FAIL no deep river fixture found"); return; }
            player.TestTeleport(start, 0); PlayerController.TestMoveOverride = Vector2.zero;
            startTime = Time.time; phase = 1; deadline = EditorApplication.timeSinceStartup + 120; return;
        }
        if (!player) { Finish("FAIL owner player was destroyed during phase " + phase); return; }
        var motor = player.GetComponent<PlayerSwimMotor>();
        if (phase == 1 && Time.time - startTime > 2)
        {
            if (!motor.IsActive || Mathf.Abs(player.transform.position.y - (height - .9f)) > .18f) { Finish("FAIL surface hold " + player.transform.position); return; }
            var a = player.GetComponent<Animator>();
            if (!a.GetBool("IsSwimming") || !a.GetCurrentAnimatorStateInfo(0).IsName("Surface Swim")) { Finish("FAIL swim animation state not active"); return; }
            log += "PASS deep river surface hold and Humanoid Surface Swim animator state\n";
            using (var camera = new TempleV6Video.Shooter(960, 540))
            {
                var p = player.transform.position;
                File.WriteAllBytes("Docs/Hub/Overnight/reports/V6/swimming.jpg", camera.Shot(p + new Vector3(-4, 2, -4), p + Vector3.up, 55));
                File.WriteAllBytes("Docs/Hub/Overnight/reports/V6/underwater.jpg", camera.Shot(p + new Vector3(2, .15f, -2), p + Vector3.up * .6f, 65));
            }
            start = player.transform.position; PlayerController.TestMoveOverride = Vector2.up; startTime = Time.time; phase = 2;
        }
        else if (phase == 2 && Time.time - startTime > 1)
        {
            if (!motor.IsActive || Vector3.Distance(start, player.transform.position) < 1f) { Finish("FAIL swimming movement"); return; }
            log += "PASS camera-relative swimming moved " + Vector3.Distance(start, player.transform.position).ToString("F2") + " m\n";
            PlayerController.TestMoveOverride = Vector2.zero;
            var p = player.transform.position; SurfaceWaterVolume.Find(p, out float h);
            shallow = GameObject.CreatePrimitive(PrimitiveType.Cube); shallow.name = "Test_ShallowShore";
            shallow.transform.position = new Vector3(p.x, h - .9f, p.z); shallow.transform.localScale = new Vector3(4, .5f, 4);
            shallow.GetComponent<Renderer>().enabled = false; Physics.SyncTransforms();
            startTime = Time.time; phase = 3;
        }
        else if (phase == 3 && Time.time - startTime > 1)
        {
            if (motor.IsActive || player.GetComponent<Animator>().GetBool("IsSwimming")) { Finish("FAIL shallow shore did not release swimming"); return; }
            log += "PASS shallow shore hands control back to walking\n";
            Object.Destroy(shallow); shallow = null;
            player.TestTeleport(TempleAwakeningP6Build.Controller.transform.TransformPoint(new Vector3(0, 65.3f, -10)), 0); startTime = Time.time; phase = 4;
        }
        else if (phase == 4 && Time.time - startTime > .25f)
        {
            if (motor.IsActive) { Finish("FAIL swimming outside water"); return; }
            log += "PASS outside-water release\n";
            Collider deck = null; foreach (var col in Object.FindObjectsByType<Collider>()) if (col.name == "Main_Deck") deck = col;
            if (!deck) { Finish("FAIL jetty deck missing"); return; }
            var p = deck.bounds.center; p.x = deck.bounds.min.x - .7f;
            jettyTarget = deck.bounds.center;
            if (!SurfaceWaterVolume.Find(p, out float h)) { Finish("FAIL no water at jetty edge"); return; }
            p.y = h - .9f; player.TestTeleport(p, 90);
            if (Camera.main) Camera.main.transform.rotation = Quaternion.Euler(0, 90, 0);
            PlayerController.TestMoveOverride = Vector2.up; startTime = Time.time; phase = 5;
        }
        else if (phase == 5)
        {
            if (Camera.main)
            {
                var forward = Camera.main.transform.forward; forward.y = 0; forward.Normalize();
                var toward = jettyTarget - player.transform.position; toward.y = 0; toward.Normalize();
                PlayerController.TestMoveOverride = new Vector2(Vector3.Dot(toward, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(toward, forward));
            }
            var traversal = (TraversalMotor)typeof(PlayerController).GetField("traversalMotor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(player);
            if (traversal.IsActive)
            {
                log += "PASS actual fishing jetty edge grabbed from swimming\n";
                PlayerController.TestJumpPressed = true; PlayerController.TestJumpHeld = true; startTime = Time.time; phase = 6;
            }
            else if (Time.time - startTime > 5) Finish("FAIL actual jetty grab, position " + player.transform.position);
        }
        else if (phase == 6)
        {
            var traversal = (TraversalMotor)typeof(PlayerController).GetField("traversalMotor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(player);
            if (!traversal.IsActive && player.transform.position.y > 55.1f)
            {
                PlayerController.TestJumpHeld = false;
                Finish("PASS climbed out of water onto actual fishing jetty; remote peer not tested");
            }
            else if (Time.time - startTime > 6) { PlayerController.TestJumpHeld = false; Finish("FAIL jetty climb-up " + player.transform.position); }
        }
    }
}
#endif
