using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Shirel.EchoRealms.Baking
{
    internal sealed class EchoBakePlay
    {
        const string Evidence = EchoBakeFixture.Evidence;
        const int Fps = 24;
        readonly StringBuilder poses = new("render_frame,unity_frame,time_s,direction,waypoint,x_m,y_m,z_m,grounded,underwater_m,mean_luma_255,abs_mean_luma_delta\n");
        readonly StringBuilder stages = new("direction,waypoint,x_m,z_m,elapsed_s,remaining_m\n");
        Vector3[] route;
        PlayerController player;
        CharacterController controller;
        Camera eye;
        RenderTexture target;
        Texture2D image;
        string frames;
        int previousRate, leg = 1, index = 1, count, lastUnityFrame, maxFrameGap;
        int forwardHits, returnHits, forwardWet, returnWet, airborne, stalls;
        float start, stageStart, progressTime, nearest, stageElapsed, turnaroundStart = -1;
        float maxDepth, maxLumaJump;
        double previousLuma = double.NaN;
        bool asyncShaders;

        internal static void Begin()
        {
            var run = new EchoBakePlay();
            try { run.Start(); }
            catch (Exception ex) { run.Finish(ex); }
        }

        void Start()
        {
            if (SceneManager.GetActiveScene().path != EchoBakeFixture.ScenePath)
                throw new InvalidOperationException("The saved B2 scene did not become the Play start scene.");

            previousRate = Time.captureFramerate;
            asyncShaders = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            Time.captureFramerate = Fps;
            Directory.CreateDirectory(Evidence);
            frames = $"Library/EchoB2Walk-{DateTime.UtcNow:yyyyMMdd-HHmmss}";
            Directory.CreateDirectory(frames);

            var root = GameObject.Find("BakeFixture");
            var plan = EchoBakeFixture.Plan();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EchoBakeFixture.Player);
            EchoBakeChecks.Audit(root, plan, prefab.GetComponent<CharacterController>());
            route = plan.paths.Single().knots;
            var still = NewCamera("B2 evidence stills", false);
            TakeStill(still, "01_overview", new Vector3(103,87,-35), new Vector3(40,0,40), 45);
            TakeStill(still, "02_stream", new Vector3(31.7f,6.1f,30.4f), new Vector3(41.8f,.2f,45.5f));
            TakeStill(still, "03_cave", new Vector3(60.2f,2.1f,39.55f), new Vector3(70.4f,1.56f,40.5f));
            Object.DestroyImmediate(still.gameObject);

            eye = NewCamera("B2 local walking camera", true);
            eye.tag = "MainCamera";
            var spawn = route[0];
            PointCamera(spawn);
            player = Object.Instantiate(prefab, spawn + .08f * Vector3.up,
                Quaternion.LookRotation(Vector3.right)).GetComponent<PlayerController>();
            player.EnableStudioLocalPlay();
            controller = player.GetComponent<CharacterController>();
            PlayerController.TestMoveOverride = Vector2.zero;
            PlayerController.TestRunOverride = false;
            target = new RenderTexture(480, 270, 24) {hideFlags = HideFlags.DontSave};
            image = new Texture2D(480, 270, TextureFormat.RGB24, false) {hideFlags = HideFlags.DontSave};

            string hash = EchoBaker.SavedHash(EchoBakeFixture.BakedFolder);
            File.WriteAllText($"{Evidence}/walk_setup.csv", FormattableString.Invariant(
                $"scene,player_prefab,avatar,walk_mode,controller_height_m,controller_radius_m,controller_slope_deg,capture_fps,temporary_frames,manifest_hash\n{SceneManager.GetActiveScene().path},{EchoBakeFixture.Player},{player.GetComponent<PlayerCharacter>().CharacterId},studio_local_input,{controller.height:F3},{controller.radius:F3},{controller.slopeLimit:F3},{Fps},{frames},{hash}\n"));
            start = Time.time + 1.15f;
            stageStart = progressTime = start;
            nearest = float.PositiveInfinity;
            EditorApplication.update += Tick;
        }

        void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isPaused || Time.time < start ||
                Time.frameCount == lastUnityFrame) return;

            try
            {
                Vector3 p = player.transform.position;
                PointCamera(p);
                RecordFrame(p);

                if (turnaroundStart >= 0)
                {
                    if (Time.time - turnaroundStart < .65f) return;
                    turnaroundStart = -1;
                    leg = -1;
                    index = route.Length - 2;
                    ResetProgress();
                }

                Vector3 delta = route[index] - p;
                delta.y = 0;
                float distance = delta.magnitude;
                if (distance <= .16f)
                {
                    stageElapsed = Time.time - stageStart;
                    stages.AppendLine(FormattableString.Invariant(
                        $"{Direction},{index},{p.x:F4},{p.z:F4},{stageElapsed:F3},{distance:F4}"));
                    if (leg > 0) forwardHits++;
                    else returnHits++;

                    if (index == route.Length - 1)
                    {
                        PlayerController.TestMoveOverride = Vector2.zero;
                        turnaroundStart = Time.time;
                        return;
                    }
                    if (index == 0) { Finish(null); return; }
                    index += leg;
                    ResetProgress();
                    delta = route[index] - p;
                    delta.y = 0;
                    distance = delta.magnitude;
                }

                if (distance < nearest - .075f)
                {
                    nearest = distance;
                    progressTime = Time.time;
                }
                if (Time.time - progressTime > 1.25f)
                {
                    stalls++;
                    throw new InvalidOperationException($"Walk stalled {Direction} at waypoint {index}, position {p}.");
                }

                Vector3 front = Vector3.ProjectOnPlane(eye.transform.forward, Vector3.up).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, front);
                Vector3 intent = delta.normalized * Mathf.Clamp(distance * 1.4f, .52f, 1f);
                PlayerController.TestMoveOverride = new Vector2(Vector3.Dot(intent, right), Vector3.Dot(intent, front));
            }
            catch (Exception ex) { Finish(ex); }
        }

        string Direction => leg > 0 ? "west_to_east" : "east_to_west";

        void ResetProgress()
        {
            nearest = float.PositiveInfinity;
            progressTime = stageStart = Time.time;
        }

        void RecordFrame(Vector3 p)
        {
            if (lastUnityFrame != 0) maxFrameGap = Mathf.Max(maxFrameGap, Time.frameCount - lastUnityFrame);
            lastUnityFrame = Time.frameCount;
            Read(eye, target, image);
            var pixels = image.GetRawTextureData<byte>();
            long r = 0, g = 0, b = 0;
            for (int i = 0; i < pixels.Length; i += 3)
            {
                r += pixels[i]; g += pixels[i+1]; b += pixels[i+2];
            }
            double luma = (r*.2126 + g*.7152 + b*.0722) / (pixels.Length / 3);
            double diff = double.IsNaN(previousLuma) ? 0 : Math.Abs(luma - previousLuma);
            previousLuma = luma;
            maxLumaJump = Mathf.Max(maxLumaJump, (float)diff);

            float depth = 0;
            if (p.x > 37f && p.x < 43f) // The fixture ford and its measured water level.
                depth = Mathf.Max(0, -.005f - p.y);
            if (depth > .04f)
            {
                if (leg > 0) forwardWet++;
                else returnWet++;
            }
            if (!controller.isGrounded) airborne++;
            maxDepth = Mathf.Max(depth, maxDepth);
            File.WriteAllBytes($"{frames}/{count:D05}.png", image.EncodeToPNG());
            poses.AppendLine(FormattableString.Invariant(
                $"{count++},{lastUnityFrame},{Time.time-start:F4},{Direction},{index},{p.x:F4},{p.y:F4},{p.z:F4},{controller.isGrounded},{depth:F4},{luma:F4},{diff:F4}"));
        }

        void PointCamera(Vector3 playerPosition)
        {
            Vector3 position = playerPosition + new Vector3(-3.9f, 2.45f, -1.30f);
            Vector3 watch = playerPosition + new Vector3(2.8f, 1.13f, .1f);
            eye.transform.SetPositionAndRotation(position, Quaternion.LookRotation(watch - position));
        }

        void Finish(Exception error)
        {
            EditorApplication.update -= Tick;
            PlayerController.TestMoveOverride = null;
            PlayerController.TestRunOverride = false;
            Time.captureFramerate = previousRate;
            ShaderUtil.allowAsyncCompilation = asyncShaders;
            if (eye) Object.DestroyImmediate(eye.gameObject);
            if (target) { target.Release(); Object.DestroyImmediate(target); }
            if (image) Object.DestroyImmediate(image);
            File.WriteAllText($"{Evidence}/walk_pose.csv", poses.ToString());
            File.WriteAllText($"{Evidence}/walk_waypoints.csv", stages.ToString());
            bool passed = error == null && forwardHits == route.Length - 1 && returnHits == route.Length - 1 &&
                forwardWet > 0 && returnWet > 0 && airborne == 0 && stalls == 0 && maxLumaJump < 20 && maxFrameGap == 1;
            File.WriteAllText($"{Evidence}/walk_summary.csv", FormattableString.Invariant(
                $"passed,expected_waypoints_per_leg,forward_reached,return_reached,stall_count,forward_wet_frames,return_wet_frames,ungrounded_frames,captured_frames,max_unity_frame_step,max_feet_depth_m,max_luma_jump_255\n{passed},{(route?.Length ?? 1)-1},{forwardHits},{returnHits},{stalls},{forwardWet},{returnWet},{airborne},{count},{maxFrameGap},{maxDepth:F4},{maxLumaJump:F4}\n"));
            if (error != null)
            {
                File.WriteAllText($"{Evidence}/play_failure.md", error.ToString());
                Debug.LogError("[EchoB2] " + error.Message);
            }
            else Debug.Log($"[EchoB2] Play audit complete. Walk and luma PASS={passed} in {count} frames.");
        }

        static Camera NewCamera(string name, bool enabled)
        {
            var camera = new GameObject(name).AddComponent<Camera>();
            camera.enabled = enabled;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.37f,.48f,.53f);
            camera.fieldOfView = 59;
            camera.nearClipPlane = .09f;
            camera.farClipPlane = 220;
            return camera;
        }

        static void TakeStill(Camera camera, string name, Vector3 position, Vector3 watch, float fov = 59)
        {
            camera.fieldOfView = fov;
            camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(watch-position));
            var buffer = RenderTexture.GetTemporary(1440, 900, 24);
            var still = new Texture2D(1440, 900, TextureFormat.RGB24, false);
            try
            {
                Read(camera, buffer, still);
                Read(camera, buffer, still);
                File.WriteAllBytes($"{Evidence}/{name}.png", still.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(still);
                RenderTexture.ReleaseTemporary(buffer);
            }
        }

        static void Read(Camera camera, RenderTexture buffer, Texture2D texture)
        {
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            try
            {
                camera.targetTexture = buffer;
                camera.Render();
                RenderTexture.active = buffer;
                texture.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0, false);
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previous;
            }
        }
    }
}
