#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Deterministic PNG renders of the P6 awakening without Play: every frame sets the controller to an exact time
/// (<see cref="TempleAwakeningP6.SetState"/>), renders a temporary hidden camera (copy of Camera.main incl. URP data, so the
/// outline/post look matches the game) and writes frame_00000.png ... The controller is restored afterwards.
/// Cameras: "eye" = player eye height on the forecourt below the stair, slow push-in; "aerial" = wide orbit; any other name =
/// a scene GameObject with that name (its pose is used, static).
/// Make a video from the frames with e.g. ffmpeg -framerate 30 -i frame_%05d.png -pix_fmt yuv420p awakening.mp4
/// </summary>
public static class AwakeningRender
{
    public const string Reports = "Docs/Hub/Overnight/reports";

    [MenuItem("Tools/Reliquary/Temple/P6 Render key frames (reports)")]
    static void MenuKeys() { Debug.Log(KeyFrames()); }
    [MenuItem("Tools/Reliquary/Temple/P6 Render sequence eye 30fps (Temp folder)")]
    static void MenuSeqEye() { Debug.Log(RenderSequence("Temp/P6_eye", 30, 40f, 1280, 720, "eye")); }
    [MenuItem("Tools/Reliquary/Temple/P6 Render sequence aerial 30fps (Temp folder)")]
    static void MenuSeqAir() { Debug.Log(RenderSequence("Temp/P6_aerial", 30, 40f, 1280, 720, "aerial")); }
    [MenuItem("Tools/Reliquary/Temple/P6 Tests (reverse hash + walks)")]
    static void MenuTests() { Debug.Log(TempleAwakeningP6Build.ReverseTest() + TempleAwakeningP6Build.WalkTests()); }

    /// <summary>Pose of a named preset at progress u (0..1 over the clip) in world space.</summary>
    public static bool Pose(TempleAwakeningP6 c, string cameraName, float u, out Vector3 pos, out Vector3 look, out float fov)
    {
        var root = c.transform; fov = 60f;
        u = Mathf.Clamp01(u); float e = u * u * (3f - 2f * u);
        if (cameraName == "eye")
        {
            var a = new Vector3(0.5f, 0f, -42f); var b = new Vector3(-3.5f, 0f, -33f); // forecourt behind the orb altar (z -23), looking up the stair
            var p = Vector3.Lerp(a, b, e);
            pos = root.TransformPoint(p); pos.y = Ground(pos) + 1.7f;
            look = root.TransformPoint(Vector3.Lerp(new Vector3(0f, 76f, 18f), new Vector3(0f, 88f, 24f), e));
            fov = Mathf.Lerp(64f, 60f, e);
            return true;
        }
        if (cameraName == "aerial")
        {
            float yaw = Mathf.Lerp(-35f, 35f, u) * Mathf.Deg2Rad; var centre = new Vector3(0f, 88f, 28f);
            var p = centre + new Vector3(Mathf.Sin(yaw) * 84f, 34f, -Mathf.Cos(yaw) * 84f);
            pos = root.TransformPoint(p); look = root.TransformPoint(centre + new Vector3(0f, 4f, 0f)); fov = 55f;
            return true;
        }
        var go = GameObject.Find(cameraName);
        if (go) { pos = go.transform.position; look = pos + go.transform.forward * 10f; var cm = go.GetComponent<Camera>(); if (cm) fov = cm.fieldOfView; return true; }
        pos = look = Vector3.zero; return false;
    }

    static float Ground(Vector3 p)
    {
        RaycastHit h;
        if (Physics.Raycast(new Vector3(p.x, 400f, p.z), Vector3.down, out h, 600f, ~0, QueryTriggerInteraction.Ignore)) return h.point.y;
        return p.y;
    }

    class Shooter : System.IDisposable
    {
        readonly GameObject go; public readonly Camera cam; readonly RenderTexture rt; readonly Texture2D tex; readonly bool async; readonly int w, h;
        public Shooter(int w, int h)
        {
            this.w = w; this.h = h;
            async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            var main = Camera.main;
            go = new GameObject("P6RenderCam") { hideFlags = HideFlags.HideAndDontSave };
            cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            var src = main != null ? main.GetComponent("UniversalAdditionalCameraData") : null;
            if (src != null) { var dst = go.AddComponent(src.GetType()); EditorUtility.CopySerialized(src, dst); }
            cam.farClipPlane = 1500f; cam.nearClipPlane = 0.2f; cam.useOcclusionCulling = false;
            rt = new RenderTexture(w, h, 24) { antiAliasing = 1 };
            tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
        }
        public Texture2D Shot(Vector3 pos, Vector3 look, float fov)
        {
            cam.transform.position = pos; cam.transform.LookAt(look, Vector3.up); cam.fieldOfView = fov;
            cam.Render(); cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }
        public void Dispose()
        {
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
            ShaderUtil.allowAsyncCompilation = async;
        }
    }

    static void SetTime(TempleAwakeningP6 c, float s)
    {
        if (s <= c.duration) c.SetState(s / c.duration, 0f); else c.SetState(1f, s - c.duration);
    }

    /// <summary>Render seconds*fps PNG frames of the awakening (from t=0) to outDir (project-relative or absolute).</summary>
    public static string RenderSequence(string outDir, int fps, float seconds, int w, int h, string cameraName)
    {
        var c = TempleAwakeningP6Build.Controller; if (!c) return "no P6_TempleAwakening in the scene";
        Directory.CreateDirectory(outDir);
        float t0 = c.T, i0 = c.IdleSeconds; bool aw = c.Awakened;
        int frames = Mathf.Max(1, Mathf.RoundToInt(seconds * fps));
        try
        {
            using (var sh = new Shooter(w, h))
                for (int f = 0; f < frames; f++)
                {
                    float s = f / (float)fps;
                    SetTime(c, s);
                    Vector3 pos, look; float fov;
                    if (!Pose(c, cameraName, s / seconds, out pos, out look, out fov)) return "unknown camera " + cameraName;
                    File.WriteAllBytes(Path.Combine(outDir, "frame_" + f.ToString("00000") + ".png"), sh.Shot(pos, look, fov).EncodeToPNG());
                }
        }
        finally { c.SetAwakened(aw); c.SetState(t0, i0); }
        return frames + " frames " + w + "x" + h + " @" + fps + " fps (" + cameraName + ") -> " + Path.GetFullPath(outDir);
    }

    public static readonly float[] KeyTs = { 0f, 0.1f, 0.2f, 0.35f, 0.5f, 0.65f, 0.8f, 1f };

    /// <summary>reports/P6_t{000..100}_{eye|wide}.png + P6_contact.png (4 x 4, eye and wide per t). Camera presets at progress u = t.</summary>
    public static string KeyFrames(string prefix = "P6", int w = 1280, int h = 720)
    {
        var c = TempleAwakeningP6Build.Controller; if (!c) return "no controller";
        Directory.CreateDirectory(Reports);
        float t0 = c.T, i0 = c.IdleSeconds; bool aw = c.Awakened;
        int tw = 480, th = 270; var sheet = new Texture2D(tw * 4, th * 4, TextureFormat.RGB24, false);
        var names = new List<string>();
        try
        {
            using (var sh = new Shooter(w, h))
                for (int k = 0; k < KeyTs.Length; k++)
                    for (int v = 0; v < 2; v++)
                    {
                        float t = KeyTs[k];
                        c.SetState(t, t >= 1f ? 4f : 0f);
                        Vector3 pos, look; float fov;
                        Pose(c, v == 0 ? "eye" : "aerial", t, out pos, out look, out fov);
                        var tex = sh.Shot(pos, look, fov);
                        string n = prefix + "_t" + Mathf.RoundToInt(t * 100).ToString("000") + "_" + (v == 0 ? "eye" : "wide") + ".png";
                        File.WriteAllBytes(Path.Combine(Reports, n), tex.EncodeToPNG()); names.Add(n);
                        // tile: row = k / 2 (two t per row), column = (k % 2) * 2 + v; top row first
                        int col = (k % 2) * 2 + v, row = 3 - k / 2;
                        for (int y = 0; y < th; y++)
                            for (int x = 0; x < tw; x++)
                                sheet.SetPixel(col * tw + x, row * th + y, tex.GetPixelBilinear((x + 0.5f) / tw, (y + 0.5f) / th));
                    }
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(Reports, prefix + "_contact.png"), sheet.EncodeToPNG());
        }
        finally { Object.DestroyImmediate(sheet); c.SetAwakened(aw); c.SetState(t0, i0); }
        return names.Count + " key frames + " + prefix + "_contact.png in " + Reports;
    }

    /// <summary>Single shot (temple-local camera pose) at one awakening time, for close-ups while iterating.</summary>
    public static string Shot(string name, float seconds, Vector3 camLocal, Vector3 lookLocal, float fov = 55f, int w = 1280, int h = 720)
    {
        var c = TempleAwakeningP6Build.Controller; if (!c) return "no controller";
        float t0 = c.T, i0 = c.IdleSeconds; bool aw = c.Awakened;
        Directory.CreateDirectory(Reports);
        try
        {
            SetTime(c, seconds);
            using (var sh = new Shooter(w, h))
            {
                var tex = sh.Shot(c.transform.TransformPoint(camLocal), c.transform.TransformPoint(lookLocal), fov);
                File.WriteAllBytes(Path.Combine(Reports, name + ".png"), tex.EncodeToPNG());
            }
        }
        finally { c.SetAwakened(aw); c.SetState(t0, i0); }
        return Path.Combine(Reports, name + ".png");
    }
}
#endif
