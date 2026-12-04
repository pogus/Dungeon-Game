using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Shirel.EchoRealms.Grove
{
    /// B5b-1f: repeatable Play cost sample at a fixed camera pose (ER-46 method).
    /// Begin(scene, "x,y,z,tx,ty,tz", csvPrefix) opens the scene, enters Play, holds Camera.main at the pose, focuses and
    /// repaints the Game view every frame, sets runInBackground, waits Warmup frames, turns the Profiler on only for the
    /// Frames-long window, writes &lt;prefix&gt;_frames.csv + &lt;prefix&gt;_summary.txt + &lt;prefix&gt;_view.png, turns the
    /// Profiler off (frames cleared) and leaves Play. State crosses the Play domain reload through SessionState.
    [InitializeOnLoad]
    public static class ForgottenGrovePlayCost
    {
        const string Key = "B5b1f.PlayCost";
        public static int Warmup = 90, Frames = 240;

        public static string Status => SessionState.GetString(Key + ".status", "idle");

        public static void Begin(string scenePath, string pose, string prefix)
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[PlayCost] already playing"); return; }
            SessionState.SetString(Key, Path.GetFullPath(prefix) + "|" + pose);
            SessionState.SetString(Key + ".status", "entering " + System.DateTime.UtcNow.ToString("s"));
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        /// Rebuilds the candidate's StudioPlayTest.unity (a rebuild deletes it) through RoomStudioPlayTest.Start, then cancels
        /// the Play request it makes and restores the previous play-mode start scene. Returns the scene path.
        public static string MakePlayScene(string jobId, string version)
        {
            if (EditorApplication.isPlaying) return "playing";
            var before = EditorSceneManager.playModeStartScene;
            var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(RoomStudioTools.CandidateFolder(jobId, version) + "/Definitions/Studio_Room_Def.asset");
            if (!def) return "no definition";
            RoomStudioPlayTest.Start(def, jobId, version);
            EditorApplication.isPlaying = false;
            EditorSceneManager.playModeStartScene = before;
            SessionState.EraseBool("Reliquary.RoomStudio.PlayScenePending");
            SessionState.EraseString("Reliquary.RoomStudio.RestorePlayScene");
            return RoomStudioTools.CandidateFolder(jobId, version) + "/StudioPlayTest.unity";
        }

        static ForgottenGrovePlayCost()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode) return;
                var arg = SessionState.GetString(Key, "");
                if (arg == "") return;
                SessionState.EraseString(Key);
                var parts = arg.Split('|');
                Run(parts[0], parts[1]);
            };
        }

        static void Run(string prefix, string pose)
        {
            var inv = CultureInfo.InvariantCulture;
            var v = System.Array.ConvertAll(pose.Split(','), x => float.Parse(x, inv));
            Vector3 eye = new Vector3(v[0], v[1], v[2]), target = new Vector3(v[3], v[4], v[5]);
            int n = 0, got = 0;
            Application.runInBackground = true;
            var rows = new StringBuilder("frame,unscaledDtMs,cpuMainFrameMs,cpuRenderFrameMs,gpuFrameMs,us_draws,us_setpass,us_tris,us_verts,us_shadowCasters,camX,camZ\n");
            ProfilerRecorder main = default, render = default, gpu = default;
            var dt = new float[Frames]; var cpu = new float[Frames]; var gpuMs = new float[Frames];
            long trisSum = 0; int setpassMax = 0, drawsMax = 0; long trisMax = 0;
            EditorWindow game = null;
            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>()) if (w.GetType().Name == "GameView") game = w;
            SessionState.SetString(Key + ".status", "playing");
            EditorApplication.update += Tick;

            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                Application.runInBackground = true;
                var cam = Camera.main;
                if (cam)
                {
                    foreach (var b in cam.GetComponents<MonoBehaviour>())
                        if (b.GetType().Name == "CameraFollow" || b.GetType().Name == "EchoCameraLook") b.enabled = false;
                    cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                }
                if (game) { game.Focus(); game.Repaint(); }
                n++;
                if (n == Warmup)
                {
                    UnityEditorInternal.ProfilerDriver.enabled = true;
                    main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Main Thread Frame Time");
                    render = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Render Thread Frame Time");
                    gpu = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "GPU Frame Time");
                    return;
                }
                if (n <= Warmup) return;
                float m = main.Valid ? main.LastValue / 1e6f : -1, r = render.Valid ? render.LastValue / 1e6f : -1, g = gpu.Valid ? gpu.LastValue / 1e6f : -1;
                var p = cam ? cam.transform.position : Vector3.zero;
                rows.Append(Time.frameCount).Append(',').Append((Time.unscaledDeltaTime * 1000f).ToString("0.00", inv)).Append(',')
                    .Append(m.ToString("0.00", inv)).Append(',').Append(r.ToString("0.00", inv)).Append(',').Append(g.ToString("0.00", inv)).Append(',')
                    .Append(UnityStats.drawCalls).Append(',').Append(UnityStats.setPassCalls).Append(',').Append(UnityStats.triangles).Append(',')
                    .Append(UnityStats.vertices).Append(',').Append(UnityStats.shadowCasters).Append(',')
                    .Append(p.x.ToString("0.00", inv)).Append(',').Append(p.z.ToString("0.00", inv)).Append('\n');
                dt[got] = Time.unscaledDeltaTime * 1000f; cpu[got] = m; gpuMs[got] = g;
                trisSum += UnityStats.triangles; trisMax = System.Math.Max(trisMax, UnityStats.triangles);
                setpassMax = Mathf.Max(setpassMax, UnityStats.setPassCalls); drawsMax = Mathf.Max(drawsMax, UnityStats.drawCalls);
                got++;
                if (got < Frames) return;

                EditorApplication.update -= Tick;
                main.Dispose(); render.Dispose(); gpu.Dispose();
                UnityEditorInternal.ProfilerDriver.enabled = false;
                UnityEditorInternal.ProfilerDriver.ClearAllFrames();
                Directory.CreateDirectory(Path.GetDirectoryName(prefix));
                File.WriteAllText(prefix + "_frames.csv", rows.ToString());
                System.Array.Sort(dt); System.Array.Sort(cpu); System.Array.Sort(gpuMs);
                var sum = new StringBuilder();
                sum.AppendLine("scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);
                sum.AppendLine("pose " + pose + "  warmup " + Warmup + "  frames " + Frames + "  utc " + System.DateTime.UtcNow.ToString("s"));
                sum.AppendLine("last: draws " + UnityStats.drawCalls + " setpass " + UnityStats.setPassCalls + " tris " + UnityStats.triangles + " verts " + UnityStats.vertices + " shadowCasters " + UnityStats.shadowCasters);
                sum.AppendLine("max: draws " + drawsMax + " setpass " + setpassMax + " tris " + trisMax + "  mean tris " + (trisSum / Frames));
                sum.AppendLine("median ms: frame " + dt[Frames / 2].ToString("0.00", inv) + " cpuMain " + cpu[Frames / 2].ToString("0.00", inv) + " gpu " + gpuMs[Frames / 2].ToString("0.00", inv));
                File.WriteAllText(prefix + "_summary.txt", sum.ToString());
                if (cam)
                {
                    var rt = new RenderTexture(960, 540, 24) { hideFlags = HideFlags.DontSave };
                    cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                    RenderTexture.active = rt;
                    var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(prefix + "_view.png", tex.EncodeToPNG());
                    Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
                }
                SessionState.SetString(Key + ".status", "done " + System.DateTime.UtcNow.ToString("s"));
                Debug.Log("[PlayCost] " + sum.ToString().Replace('\n', ' '));
                EditorApplication.isPlaying = false;
            }
        }
    }
}
