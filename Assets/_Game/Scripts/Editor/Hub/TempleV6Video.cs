#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// V6 review renders (2026-11-11). Read-only on the scene: sets the P6 controller to an exact (seconds, idle) state, renders a
/// hidden copy of Camera.main (game look) and restores the previous state. Cameras are temple-local (P6 root) unless noted.
/// Called from Unity MCP RunCommand. Stills go to %TEMP%/v6video/scout, sequences to %TEMP%/v6video/[seg]/frame_#####.jpg.
/// </summary>
public static class TempleV6Video
{
    public const int Fps = 24, W = 1280, H = 720;
    public static string OutRoot = Path.Combine(Path.GetTempPath(), "v6video");

    public sealed class Shooter : System.IDisposable
    {
        readonly GameObject go; readonly Camera cam; readonly RenderTexture rt; readonly Texture2D tex; readonly bool async; readonly int w, h;
        public Shooter(int w, int h)
        {
            this.w = w; this.h = h;
            async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            var main = Camera.main;
            go = new GameObject("V6RenderCam") { hideFlags = HideFlags.HideAndDontSave };
            cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            var src = main != null ? main.GetComponent("UniversalAdditionalCameraData") : null;
            if (src != null) { var dst = go.AddComponent(src.GetType()); EditorUtility.CopySerialized(src, dst); }
            cam.farClipPlane = 1500f; cam.nearClipPlane = 0.15f; cam.useOcclusionCulling = false;
            rt = new RenderTexture(w, h, 24) { antiAliasing = 1 };
            tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
        }
        /// <summary>World-space camera.</summary>
        public byte[] Shot(Vector3 pos, Vector3 look, float fov)
        {
            cam.transform.position = pos; cam.transform.LookAt(look, Vector3.up); cam.fieldOfView = fov;
            cam.Render(); cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            return tex.EncodeToJPG(95);
        }
        public void Dispose()
        {
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
            ShaderUtil.allowAsyncCompilation = async;
        }
    }

    static TempleAwakeningP6 C { get { return TempleAwakeningP6Build.Controller; } }

    /// <summary>One still at timeline second s (0..36) + idle seconds, temple-local camera. hatchOpen: 0 closed .. 1 open.</summary>
    public static string Still(string name, float s, float idle, Vector3 camLocal, Vector3 lookLocal, float fov, float hatchOpen = 0f, int w = 960, int h = 540)
    {
        var c = C; if (!c) return "no controller";
        string dir = Path.Combine(OutRoot, "scout"); Directory.CreateDirectory(dir);
        float t0 = c.T, i0 = c.IdleSeconds; bool aw = c.Awakened;
        try
        {
            SetScene(c, s, idle, hatchOpen);
            using (var sh = new Shooter(w, h))
                File.WriteAllBytes(Path.Combine(dir, name + ".jpg"), sh.Shot(c.transform.TransformPoint(camLocal), c.transform.TransformPoint(lookLocal), fov));
        }
        finally { Restore(c, t0, i0, aw); }
        return Path.Combine(dir, name + ".jpg");
    }

    public static void SetScene(TempleAwakeningP6 c, float s, float idle, float hatchOpen)
    {
        c.SetState(0f, 0f);
        c.SetState(Mathf.Clamp01(s / c.duration), idle);
        var ua = c.upperAccess;
        if (ua && hatchOpen > 0f && ua.Unlocked) { ua.SetOpen(true); ua.Advance(hatchOpen * ua.travelSeconds); }
        if (c.headStates) for (int i = 0; i < c.headStates.heads.Length; i++) { var h = c.headStates.heads[i]; h.useManual = LitHeads > 0; h.manualGlow = i < LitHeads ? 1f : 0f; }
        if (c.finale) c.finale.SetState(FinaleSeconds, FinaleSeconds + idle);
        c.SetState(Mathf.Clamp01(s / c.duration), idle);
    }

    /// <summary>Stills/sequences: how many heads are lit (manual glow, 0 = leave to level progress) and the finale second.</summary>
    public static int LitHeads = 0;
    public static float FinaleSeconds = 0f;

    public static void Restore(TempleAwakeningP6 c, float t0, float i0, bool aw)
    {
        if (c.headStates) foreach (var h in c.headStates.heads) { h.useManual = false; h.manualGlow = 0f; }
        if (c.finale) c.finale.SetState(0f, 0f);
        c.SetState(0f, 0f); c.SetAwakened(aw); c.SetState(t0, i0);
    }
}
#endif
