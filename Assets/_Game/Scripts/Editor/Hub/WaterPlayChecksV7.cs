#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Actual owner, stationary then moving. Tests visible limb movement rather than only the swim bool.</summary>
[InitializeOnLoad]
public static class WaterPlayChecksV7
{
    const string Key = "Reliquary.V7WaterPlay";
    const string Report = "Docs/Hub/Overnight/reports/V7/swim_play.txt";
    static PlayerController player;
    static Animator animator;
    static int phase;
    static double startupDeadline;
    static float started, lastSample, lastMoving, normalStart, maxPause;
    static Vector3 left, right, movingStart;
    static GameObject shore;
    static string log;
    static CameraFollow follow;static float deepestCamera;static bool belowShot,aboveShot;
    static WaterPlayChecksV7()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            { phase = 0; player = null; log = ""; startupDeadline = EditorApplication.timeSinceStartup + 90; EditorApplication.update += Tick; }
            if (state == PlayModeStateChange.ExitingPlayMode) { EditorApplication.update -= Tick; PlayerController.TestMoveOverride = null; }
        };
    }
    public static void Begin()
    {
        File.WriteAllText(Report, "RUNNING"); SessionState.SetBool(Key, true); EditorApplication.isPlaying = true;
    }
    static void Finish(string result)
    {
        log += result + "\n"; File.WriteAllText(Report, log); PlayerController.TestMoveOverride = null;
        CameraFollow.TestLockLook=false;
        if (shore) Object.Destroy(shore);
        EditorApplication.update -= Tick; SessionState.SetBool(Key, false); EditorApplication.isPlaying = false;
    }
    static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        if (phase == 0)
        {
            if (EditorApplication.timeSinceStartup > startupDeadline) { Finish("FAIL startup timed out without rendered owner"); return; }
            foreach (var p in Object.FindObjectsByType<PlayerController>()) if (p.isOwner && p.GetComponentsInChildren<SkinnedMeshRenderer>().Length > 0) { player = p; break; }
            if (!player) return;
            var volume = GameObject.Find("RiverSurface").GetComponent<SurfaceWaterVolume>(); volume.Rebuild();
            var filter = volume.surface; var vertices = filter.sharedMesh.vertices; var triangles = filter.sharedMesh.triangles;
            bool found = false;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var p = filter.transform.TransformPoint((vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3);
                if (Physics.Raycast(p + Vector3.up * .1f, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                bool roomy = true;
                foreach (var direction in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    if (!volume.Sample(p + direction * 5, out _)) { roomy = false; break; }
                    var bottom = p + Vector3.down * .6f; var top = p + Vector3.up * .6f;
                    if (Physics.CapsuleCast(bottom, top, .3f, direction, 4f, ~0, QueryTriggerInteraction.Ignore)) { roomy = false; break; }
                }
                if (!roomy) continue;
                player.TestTeleport(p - Vector3.up * .9f, 0); found = true; break;
            }
            if (!found) { Finish("FAIL could not find deep-water test point"); return; }
            animator = player.GetComponent<Animator>(); PlayerController.TestMoveOverride = Vector2.zero;
            follow=Camera.main?Camera.main.GetComponent<CameraFollow>():null;
            if(!follow){Finish("FAIL no actual owner follow camera");return;}
            CameraFollow.TestLockLook=true;
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(CameraFollow).GetField("targetDistance",flags).SetValue(follow,3f);
            typeof(CameraFollow).GetField("currentDistance",flags).SetValue(follow,3f);
            deepestCamera=0;belowShot=aboveShot=false;
            log += "PASS rendered owner spawned and placed in real river at " + player.transform.position + " with clear 4m capsule paths in four directions\n";
            started = Time.time; lastSample = lastMoving = Time.time; maxPause = 0; phase = 1; return;
        }
        if (!player) { Finish("FAIL owner disappeared during phase " + phase); return; }
        if (phase == 1 && Time.time - started > .6f)
        {
            if (!player.GetComponent<PlayerSwimMotor>().IsActive || !animator.GetCurrentAnimatorStateInfo(0).IsName("Surface Swim")) { Finish("FAIL deep-water swim/state dropped while stationary"); return; }
            left = animator.GetBoneTransform(HumanBodyBones.LeftHand).position - player.transform.position;
            right = animator.GetBoneTransform(HumanBodyBones.RightHand).position - player.transform.position;
            normalStart = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            lastMoving = lastSample = Time.time; started = Time.time; phase = 2;
        }
        else if (phase == 2)
        {
            float elapsed=Time.time-started;follow.TestSetLook(0,elapsed<3?-20:70);
            deepestCamera=Mathf.Max(deepestCamera,UnderwaterEffectV7.DepthAt(Camera.main.transform.position));
            if((elapsed>2&&!belowShot)||(elapsed>5&&!aboveShot))
            {
                bool submerged=!belowShot;var cam=Camera.main;float depth=UnderwaterEffectV7.DepthAt(cam.transform.position);
                if(submerged&&depth<.1f){Finish("FAIL actual camera did not dip below surface, depth="+depth);return;}
                if(!submerged&&depth>.001f){Finish("FAIL actual camera remained submerged when raised");return;}
                using(var shot=new TempleV6Video.Shooter(960,540))File.WriteAllBytes("Docs/Hub/Overnight/reports/V7/owner_camera_"+(submerged?"under":"above")+".jpg",shot.Shot(cam.transform.position,cam.transform.position+cam.transform.forward*10,cam.fieldOfView));
                log+="PASS actual swimming-owner camera "+(submerged?"submerged":"raised")+" depth="+depth+" at "+cam.transform.position+"\n";
                if(submerged)belowShot=true;else aboveShot=true;
            }
            if (!player.GetComponent<PlayerSwimMotor>().IsActive || !animator.GetCurrentAnimatorStateInfo(0).IsName("Surface Swim")) { Finish("FAIL continuous swimming/state interrupted"); return; }
            if (Time.time - lastSample >= .12f)
            {
                var l = animator.GetBoneTransform(HumanBodyBones.LeftHand).position - player.transform.position;
                var r = animator.GetBoneTransform(HumanBodyBones.RightHand).position - player.transform.position;
                if (Vector3.Distance(left, l) + Vector3.Distance(right, r) > .008f) lastMoving = Time.time;
                maxPause = Mathf.Max(maxPause, Time.time - lastMoving); left = l; right = r; lastSample = Time.time;
            }
            if (maxPause > .65f) { Finish("FAIL visible swimming pause=" + maxPause); return; }
            if (Time.time - started > 11.2f)
            {
                float loops = animator.GetCurrentAnimatorStateInfo(0).normalizedTime - normalStart;
                if (loops < 5) { Finish("FAIL fewer than five continuous loops: " + loops); return; }
                if(!belowShot||!aboveShot){Finish("FAIL camera crossing captures missing");return;}
                log += "PASS stationary swim " + loops.ToString("F2") + " loops, longest near-still interval " + maxPause.ToString("F3") + "s\n";
                movingStart = player.transform.position; PlayerController.TestMoveOverride = Vector2.up; started = Time.time; phase = 3;
            }
        }
        else if (phase == 3 && Time.time - started > 1.1f)
        {
            float distance = Vector3.Distance(movingStart, player.transform.position);
            if (distance < 1 || !player.GetComponent<PlayerSwimMotor>().IsActive)
            {
                Finish("FAIL moving swim " + distance + " from " + movingStart + " to " + player.transform.position
                    + " active=" + player.GetComponent<PlayerSwimMotor>().IsActive + " owner=" + player.isOwner
                    + " capsule=" + player.GetComponent<CharacterController>().collisionFlags
                    + " cameraForward=" + (Camera.main ? Camera.main.transform.forward : Vector3.zero)); return;
            }
            log += "PASS moving swimming " + distance.ToString("F2") + "m\n"; PlayerController.TestMoveOverride = Vector2.zero;
            var p = player.transform.position; SurfaceWaterVolume.Find(p, out float h);
            shore = GameObject.CreatePrimitive(PrimitiveType.Cube); shore.name = "V7_Test_Shallow_Shore";
            shore.transform.position = new Vector3(p.x, h - .9f, p.z); shore.transform.localScale = new Vector3(4, .5f, 4);
            shore.GetComponent<Renderer>().enabled = false; Physics.SyncTransforms(); started = Time.time; phase = 4;
        }
        else if (phase == 4 && Time.time - started > 1)
        {
            if (player.GetComponent<PlayerSwimMotor>().IsActive || animator.GetBool("IsSwimming")) { Finish("FAIL shallow shore did not exit swimming"); return; }
            Finish("PASS shallow-water exit and actual owner camera dipping/raising; physical keyboard and remote player not verified by this test");
        }
    }
}
#endif
