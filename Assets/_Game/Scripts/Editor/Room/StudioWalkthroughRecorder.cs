using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

/// Records Camera.main (the Studio follow camera) to numbered PNGs at ~30 fps of game time during the next Play session,
/// plus a frames.txt ffmpeg concat list with each frame's real duration. Arm before a StudioRouteCheck run; encode with ffmpeg afterwards.
[InitializeOnLoad]
internal static class StudioWalkthroughRecorder
{
    const string Key = "Reliquary.StudioWalkthroughRecorder";
    const int Width = 1280, Height = 720;

    internal static void Arm(string folder) => SessionState.SetString(Key, Path.GetFullPath(folder));

    static StudioWalkthroughRecorder()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            var folder = SessionState.GetString(Key, "");
            if (folder == "") return;
            SessionState.EraseString(Key);
            Record(folder);
        };
    }

    static void Record(string folder)
    {
        Directory.CreateDirectory(folder);
        // Created inside Play: without DontSave Unity destroys them on exit before Tick releases them (MissingReferenceException).
        var target = new RenderTexture(Width, Height, 24) { hideFlags = HideFlags.DontSave };
        var image = new Texture2D(Width, Height, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };
        var writes = new List<Task>();
        var times = new List<float>();
        float next = 0;
        EditorApplication.update += Tick;

        void Tick()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorApplication.update -= Tick;
                Task.WaitAll(writes.ToArray());
                var list = new StringBuilder();
                for (int i = 0; i < times.Count; i++)
                {
                    list.AppendLine($"file 'f{i:D5}.png'");
                    float d = i + 1 < times.Count ? times[i + 1] - times[i] : 1f / 30f;
                    list.AppendLine("duration " + d.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture));
                }
                if (times.Count > 0) list.AppendLine($"file 'f{times.Count - 1:D5}.png'");
                File.WriteAllText(Path.Combine(folder, "frames.txt"), list.ToString());
                if (target) { target.Release(); Object.DestroyImmediate(target); }
                if (image) Object.DestroyImmediate(image);
                Debug.Log($"[Walkthrough] {times.Count} frames, {(times.Count > 0 ? times[^1] : 0):F1} s game time -> {folder}");
                return;
            }
            var camera = Camera.main;
            if (!camera || Time.time < next) return;
            next = Mathf.Max(next + 1f / 30f, Time.time - 1f / 30f);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            var bytes = image.GetRawTextureData<byte>().ToArray();
            var path = Path.Combine(folder, $"f{times.Count:D5}.png");
            times.Add(Time.time);
            writes.Add(Task.Run(() => File.WriteAllBytes(path,
                ImageConversion.EncodeArrayToPNG(bytes, GraphicsFormat.R8G8B8_SRGB, Width, Height))));
        }
    }
}
