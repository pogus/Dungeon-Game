#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Review-video renders for the V5 temple fixes (2026-11-11). Read-only on the scene: every frame sets the P6 controller,
/// the altar hatch and the manual head glow to an exact state, renders a hidden copy of Camera.main (game look) and writes
/// frame_#####.jpg; the dormant state (T 0, hatch closed, manual glow off) is restored afterwards.
/// Segments: "dormant", "portal", "hall", "hatch", "heads". The awakening itself comes from AwakeningRender.RenderFullCycle.
/// Camera keys are temple-local (P6 root). Called from Unity MCP RunCommand: TempleV5Video.Render("hall", 0, 120).
/// Video: one ffmpeg input per segment (-framerate 24 -i seg/frame_%05d.jpg), drawtext label, concat, libx264 two-pass
/// at ~830 kb/s so 88 s stays under the 10 MB Discord limit. Output: Docs/Hub/Overnight/final_v3/.
/// </summary>
public static class TempleV5Video
{
    public const int Fps = 24, W = 1280, H = 720;
    public static string OutRoot = Path.Combine(Path.GetTempPath(), "v5video");

    struct Key { public float t; public Vector3 pos, look; public float fov; public Key(float t, Vector3 p, Vector3 l, float f) { this.t = t; pos = p; look = l; fov = f; } }

    static Key[] Keys(string seg)
    {
        switch (seg)
        {
            case "dormant": return new[] {
                new Key(0f, new Vector3(-52f, 108f, -62f), new Vector3(0f, 80f, 14f), 55f),
                new Key(4f, new Vector3(-34f, 104f, -72f), new Vector3(0f, 80f, 14f), 55f) };
            case "portal": return new[] {
                new Key(0f, new Vector3(-9f, 70.5f, -34f), new Vector3(0f, 74f, 6f), 58f),
                new Key(3.5f, new Vector3(-2f, 68.2f, -14f), new Vector3(0f, 72f, 8f), 60f),
                new Key(6f, new Vector3(0f, 67.6f, -5f), new Vector3(0f, 71f, 8.7f), 62f),
                new Key(8f, new Vector3(0f, 67.4f, -1.5f), new Vector3(0f, 80f, 6f), 70f),
                new Key(10f, new Vector3(3.5f, 67.4f, 1.5f), new Vector3(-3f, 75f, 8f), 70f) };
            case "hall": return null;      // pan, see Pose
            case "hatch": return new[] {
                new Key(0f, new Vector3(4f, 99f, 22f), new Vector3(1.5f, 94.3f, 33f), 55f),
                new Key(4f, new Vector3(7.5f, 99.5f, 24f), new Vector3(1.5f, 94.3f, 33f), 55f),
                new Key(6.5f, new Vector3(-1.2f, 98.5f, 30.5f), new Vector3(0f, 88f, 33f), 62f),
                new Key(8f, new Vector3(-0.9f, 97.5f, 32f), new Vector3(0f, 70f, 33.1f), 66f) };
            case "rope": return new[] {
                new Key(0f, new Vector3(0f, 68.2f, 19f), new Vector3(0f, 72f, 33f), 68f),
                new Key(3f, new Vector3(0f, 67.8f, 27f), new Vector3(0f, 84f, 33f), 72f),
                new Key(5f, new Vector3(-1.4f, 67.2f, 31.6f), new Vector3(0f, 94f, 33f), 75f) };
            case "heads":
            {
                // close-up on head 0: its eyes rise with the awakening, so the target is read from the live renderer
                var c = TempleAwakeningP6Build.Controller; var e = new Vector3(-20.6f, 77f, 0.9f);
                if (c && c.headStates && c.headStates.heads.Length > 0 && c.headStates.heads[0].eyes)
                    e = c.transform.InverseTransformPoint(c.headStates.heads[0].eyes.bounds.center);
                return new[] {
                    new Key(0f, new Vector3(0f, 88f, -50f), new Vector3(0f, 79f, 6f), 48f),
                    new Key(6f, new Vector3(0f, 86f, -44f), new Vector3(0f, 79f, 6f), 48f),
                    new Key(8f, e + new Vector3(5.5f, 1.5f, -13f), e + new Vector3(0f, -0.8f, 0f), 40f),
                    new Key(11f, e + new Vector3(4.5f, 1.2f, -11.5f), e + new Vector3(0f, -0.8f, 0f), 40f) };
            }
        }
        return null;
    }

    public static float Seconds(string seg)
    {
        if (seg == "hall") return 12f;
        var k = Keys(seg); return k == null ? 0f : k[k.Length - 1].t;
    }

    static Vector3 CR(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u)
    {
        return 0.5f * ((2f * b) + (c - a) * u + (2f * a - 5f * b + 4f * c - d) * u * u + (3f * b - a - 3f * c + d) * u * u * u);
    }

    static void Pose(string seg, float v, out Vector3 pos, out Vector3 look, out float fov)
    {
        if (seg == "hall")
        {
            // one full turn on the hall axis, the view tilting up into the riser corners and back down to the floor corners
            float u = Mathf.Clamp01(v / 12f), yaw = (180f + 360f * u) * Mathf.Deg2Rad;
            pos = new Vector3(0f, 68.6f, 23f);
            float pitch = 18f + 24f * Mathf.Sin(u * Mathf.PI * 4f);
            var dir = new Vector3(Mathf.Sin(yaw), Mathf.Tan(pitch * Mathf.Deg2Rad), Mathf.Cos(yaw));
            look = pos + dir * 10f; fov = 78f; return;
        }
        var k = Keys(seg); int n = k.Length, i = 0;
        v = Mathf.Clamp(v, 0f, k[n - 1].t);
        while (i < n - 2 && v > k[i + 1].t) i++;
        float w = Mathf.InverseLerp(k[i].t, k[i + 1].t, v);
        int a = Mathf.Max(0, i - 1), d = Mathf.Min(n - 1, i + 2);
        pos = CR(k[a].pos, k[i].pos, k[i + 1].pos, k[d].pos, w);
        look = CR(k[a].look, k[i].look, k[i + 1].look, k[d].look, w);
        fov = Mathf.Lerp(k[i].fov, k[i + 1].fov, w);
    }

    /// <summary>Scene state of a segment at second v. Pure function of (seg, v).</summary>
    static void Apply(TempleAwakeningP6 c, string seg, float v)
    {
        var hs = c.headStates; var ua = c.upperAccess;
        if (hs) foreach (var h in hs.heads) { h.useManual = false; h.manualGlow = 0f; }
        if (seg == "dormant") { c.SetState(0f, 0f); return; }
        c.SetState(0f, 0f);                       // closes the hatch (not unlocked -> openness 0)
        if (seg == "heads" && hs)
            for (int i = 0; i < hs.heads.Length; i++)
            {
                float up = Mathf.Clamp01((v - 0.8f - i * 0.7f) / 0.8f), down = seg == "heads" ? Mathf.Clamp01((v - 9.5f - (i == 0 ? 0f : -3.2f)) / 1f) : 0f;
                hs.heads[i].useManual = true; hs.heads[i].manualGlow = up * (1f - down);
            }
        c.SetState(1f, 4f + v);
        if (ua && (seg == "hatch" || seg == "rope"))
        {
            ua.SetOpen(true);
            ua.Advance(seg == "rope" ? 10f : Mathf.Max(0f, v - 1.2f));
        }
    }

    static void Restore(TempleAwakeningP6 c, float t0, float i0, bool aw)
    {
        if (c.headStates) foreach (var h in c.headStates.heads) { h.useManual = false; h.manualGlow = 0f; }
        c.SetState(0f, 0f); c.SetAwakened(aw); c.SetState(t0, i0);
    }

    class Shooter : System.IDisposable
    {
        readonly GameObject go; readonly Camera cam; readonly RenderTexture rt; readonly Texture2D tex; readonly bool async; readonly int w, h;
        public Shooter(int w, int h)
        {
            this.w = w; this.h = h;
            async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            var main = Camera.main;
            go = new GameObject("V5RenderCam") { hideFlags = HideFlags.HideAndDontSave };
            cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            var src = main != null ? main.GetComponent("UniversalAdditionalCameraData") : null;
            if (src != null) { var dst = go.AddComponent(src.GetType()); EditorUtility.CopySerialized(src, dst); }
            cam.farClipPlane = 1500f; cam.nearClipPlane = 0.15f; cam.useOcclusionCulling = false;
            rt = new RenderTexture(w, h, 24) { antiAliasing = 1 };
            tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
        }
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

    /// <summary>Render frames [from, to) of a segment to OutRoot/seg/frame_#####.jpg.</summary>
    public static string Render(string seg, int from = 0, int to = -1)
    {
        var c = TempleAwakeningP6Build.Controller; if (!c) return "no controller";
        int frames = Mathf.RoundToInt(Seconds(seg) * Fps); if (frames <= 0) return "unknown segment " + seg;
        if (to < 0 || to > frames) to = frames;
        string dir = Path.Combine(OutRoot, seg); Directory.CreateDirectory(dir);
        float t0 = c.T, i0 = c.IdleSeconds; bool aw = c.Awakened; int n = 0;
        try
        {
            using (var sh = new Shooter(W, H))
                for (int f = Mathf.Max(0, from); f < to; f++, n++)
                {
                    float v = f / (float)Fps;
                    Apply(c, seg, v);
                    Vector3 p, l; float fov; Pose(seg, v, out p, out l, out fov);
                    File.WriteAllBytes(Path.Combine(dir, "frame_" + f.ToString("00000") + ".jpg"), sh.Shot(c.transform.TransformPoint(p), c.transform.TransformPoint(l), fov));
                }
        }
        finally { Restore(c, t0, i0, aw); }
        return n + " of " + frames + " frames (" + seg + ") -> " + dir + " sceneDirty=" + c.gameObject.scene.isDirty;
    }

    /// <summary>One scouting still: the state of segment seg at second v, free temple-local camera.</summary>
    public static string Still(string name, string seg, float v, Vector3 camLocal, Vector3 lookLocal, float fov, int w = 960, int h = 540)
    {
        var c = TempleAwakeningP6Build.Controller; if (!c) return "no controller";
        string dir = Path.Combine(OutRoot, "scout"); Directory.CreateDirectory(dir);
        float t0 = c.T, i0 = c.IdleSeconds; bool aw = c.Awakened;
        try
        {
            Apply(c, seg, v);
            using (var sh = new Shooter(w, h))
                File.WriteAllBytes(Path.Combine(dir, name + ".jpg"), sh.Shot(c.transform.TransformPoint(camLocal), c.transform.TransformPoint(lookLocal), fov));
        }
        finally { Restore(c, t0, i0, aw); }
        return Path.Combine(dir, name + ".jpg");
    }

    /// <summary>Scouting still on a segment's own camera path.</summary>
    public static string PathStill(string seg, float v)
    {
        var c = TempleAwakeningP6Build.Controller; if (!c) return "no controller";
        float t0 = c.T, i0 = c.IdleSeconds; bool aw = c.Awakened;
        Vector3 p, l; float fov;
        try { Apply(c, seg, v); Pose(seg, v, out p, out l, out fov); } finally { Restore(c, t0, i0, aw); }
        return Still(seg + "_" + Mathf.RoundToInt(v * 10f).ToString("000"), seg, v, p, l, fov);
    }
}
#endif
