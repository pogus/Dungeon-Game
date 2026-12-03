using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Shirel.EchoRealms.Grove
{
    /// B5a walk evidence: while armed, samples the Studio PLAYER_master every frame of the next Play session
    /// (time, feet position, grounded, ground normal angle under the capsule, camera position) into a CSV.
    /// Arm with SessionState "B5a.GroveWalkProbe" = absolute CSV path (survives the Play domain reload).
    [InitializeOnLoad]
    public static class ForgottenGroveWalkProbe
    {
        public const string Key = "B5a.GroveWalkProbe";

        public const string FixedKey = "B5a.GroveWalkProbe.FixedCamera";

        public static void Arm(string csvPath) => SessionState.SetString(Key, Path.GetFullPath(csvPath));

        /// Optional: hold Camera.main at a fixed pose for the whole session ("x,y,z,tx,ty,tz", or "auto" = 1.5 m inside the
        /// south-west corner of all room renderers, looking at their centre). Used for draw/SetPass cost comparisons.
        public static void ArmFixedCamera(string pose) => SessionState.SetString(FixedKey, pose);

        static ForgottenGroveWalkProbe()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode) return;
                var path = SessionState.GetString(Key, "");
                if (path == "") return;
                SessionState.EraseString(Key);
                var pose = SessionState.GetString(FixedKey, "");
                SessionState.EraseString(FixedKey);
                Record(path, pose);
            };
        }

        static void Record(string path, string pose)
        {
            var inv = CultureInfo.InvariantCulture;
            var rows = new StringBuilder("t,frame,x,y,z,grounded,groundAngle,groundCollider,camX,camY,camZ,drawCalls,setPassCalls,renderTextures,triangles,frameMs,cpuMainMs,gpuMs\n");
            EditorApplication.update += Tick;

            void Tick()
            {
                if (!EditorApplication.isPlaying)
                {
                    EditorApplication.update -= Tick;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, rows.ToString());
                    return;
                }
                var player = Object.FindAnyObjectByType<RoomStudioWalker>();
                if (!player) return;
                var cc = player.GetComponent<CharacterController>();
                var p = player.transform.position;
                float angle = -1; string under = "";
                // Sphere cast from the capsule's lower sphere centre: the surface the controller actually rests on.
                var origin = p + Vector3.up * (cc.radius + .05f);
                if (Physics.SphereCast(origin, cc.radius * .9f, Vector3.down, out var hit, .5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    angle = Vector3.Angle(hit.normal, Vector3.up);
                    under = hit.collider.name.Replace(',', ' ');
                }
                if (pose != "" && Camera.main) HoldCamera(Camera.main, player.transform, pose);
                var cam = Camera.main ? Camera.main.transform.position : Vector3.zero;
                rows.Append(Time.time.ToString("0.000", inv)).Append(',').Append(Time.frameCount).Append(',')
                    .Append(p.x.ToString("0.000", inv)).Append(',').Append(p.y.ToString("0.000", inv)).Append(',').Append(p.z.ToString("0.000", inv)).Append(',')
                    .Append(cc.isGrounded).Append(',').Append(angle.ToString("0.00", inv)).Append(',').Append(under).Append(',')
                    .Append(cam.x.ToString("0.000", inv)).Append(',').Append(cam.y.ToString("0.000", inv)).Append(',').Append(cam.z.ToString("0.000", inv)).Append(',')
                    .Append(UnityStats.drawCalls).Append(',').Append(UnityStats.setPassCalls).Append(',')
                    .Append(UnityStats.renderTextureCount).Append(',').Append(UnityStats.triangles).Append(',')
                    // B5b-1c: frame cost in ms. FrameTimingManager gives CPU main-thread and GPU time where the platform reports
                    // them (GPU is often 0 in the editor); frameMs is the unscaled delta as a fallback.
                    .Append((Time.unscaledDeltaTime * 1000f).ToString("0.00", inv)).Append(',')
                    .Append(Timing(true).ToString("0.00", inv)).Append(',').Append(Timing(false).ToString("0.00", inv)).Append('\n');
            }
        }

        static readonly FrameTiming[] timings = new FrameTiming[1];
        static double Timing(bool cpu)
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) < 1) return -1;
            return cpu ? timings[0].cpuMainThreadFrameTime : timings[0].gpuFrameTime;
        }

        static void HoldCamera(Camera camera, Transform player, string pose)
        {
            foreach (var b in camera.GetComponents<MonoBehaviour>())
                if (b.GetType().Name == "CameraFollow") b.enabled = false;
            Vector3 eye, target;
            if (pose == "auto")
            {
                var bounds = new Bounds();
                bool any = false;
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
                {
                    if (r.transform.IsChildOf(player)) continue;
                    if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
                }
                eye = new Vector3(bounds.min.x + 1.5f, player.position.y + 1.65f, bounds.min.z + 1.5f);
                target = new Vector3(bounds.center.x, eye.y - .4f, bounds.center.z);
            }
            else
            {
                var v = System.Array.ConvertAll(pose.Split(','), x => float.Parse(x, CultureInfo.InvariantCulture));
                eye = new Vector3(v[0], v[1], v[2]); target = new Vector3(v[3], v[4], v[5]);
            }
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
        }
    }
}
