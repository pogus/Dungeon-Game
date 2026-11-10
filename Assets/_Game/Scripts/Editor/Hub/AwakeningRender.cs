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
            // P6b: from the P1 west stair landing (plaza side, clear of the three pedestals at z -20.5 / -28), slow push-in
            // toward the foot of the temple stair; eye height 1.7 m over the ground under the camera
            var p = Vector3.Lerp(EyeA, EyeB, e);
            pos = root.TransformPoint(p); pos.y = Ground(pos) + 1.7f;
            look = root.TransformPoint(Vector3.Lerp(EyeLookA, EyeLookB, e));
            fov = Mathf.Lerp(64f, 60f, e);
            return true;
        }
        if (cameraName == "intro")
        {
            // P6b: on the P1 dais (south-west corner), the three pedestals in front with the temple behind them; the camera
            // eases back and up a little (u 0..1 = the first 3 s of RenderFullCycle)
            var p = Vector3.Lerp(IntroA, IntroB, e);
            pos = root.TransformPoint(p);
            look = root.TransformPoint(Vector3.Lerp(IntroLookA, IntroLookB, e));
            fov = Mathf.Lerp(50f, 56f, e);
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

    // ---- P6b camera presets (P6 root local = temple local; the P1 dais centre is (2, 62.75, -23)) ----
    public static Vector3 EyeA = new Vector3(-11f, 0f, -22f), EyeB = new Vector3(-6.5f, 0f, -18.5f);
    public static Vector3 EyeLookA = new Vector3(0f, 76f, 6f), EyeLookB = new Vector3(0f, 90f, 18f);
    public static Vector3 IntroA = new Vector3(-4.8f, 65.4f, -31.5f), IntroB = new Vector3(-6.2f, 66.4f, -32.6f);
    public static Vector3 IntroLookA = new Vector3(2.2f, 64.3f, -22.6f), IntroLookB = new Vector3(1.0f, 67f, -16f);

    /// <summary>Same shot as a preset but blended between two presets (pos and look lerped, fov lerped) with weight k.</summary>
    static void Blend(TempleAwakeningP6 c, string a, float ua, string b, float ub, float k, out Vector3 pos, out Vector3 look, out float fov)
    {
        Vector3 pa, la, pb, lb; float fa, fb;
        Pose(c, a, ua, out pa, out la, out fa); Pose(c, b, ub, out pb, out lb, out fb);
        k = Mathf.Clamp01(k); k = k * k * (3f - 2f * k);
        pos = Vector3.Lerp(pa, pb, k); look = Vector3.Lerp(la, lb, k); fov = Mathf.Lerp(fa, fb, k);
    }

    public const float IntroSeconds = 6f;
    public static readonly float[] CrystalTimes = { 0f, 1f, 2f };

    /// <summary>Camera of the full cycle at video second v (0 .. IntroSeconds + duration).</summary>
    public static void FullCyclePose(TempleAwakeningP6 c, float v, out Vector3 pos, out Vector3 look, out float fov)
    {
        float dur = c.duration, total = IntroSeconds + dur;
        if (v < 3f) { Pose(c, "intro", v / 3f, out pos, out look, out fov); return; }
        if (v < IntroSeconds) { Blend(c, "intro", 1f, "eye", 0f, (v - 3f) / (IntroSeconds - 3f), out pos, out look, out fov); return; }
        float u = (v - IntroSeconds) / dur;                 // eye path over the awakening
        const float tail = 8f;
        if (v < total - tail) { Pose(c, "eye", u, out pos, out look, out fov); return; }
        float k = (v - (total - tail)) / tail;               // last 8 s: eye -> aerial orbit
        Blend(c, "eye", u, "aerial", 0.3f + 0.25f * k, k, out pos, out look, out fov);
    }

    /// <summary>Altar state at video second v: crystals placed at CrystalTimes, pedestal glyphs light per crystal,
    /// floor runes and beams fade in after the third (OrbAltar.fadeSeconds). Pure function of v.</summary>
    static void ApplyAltar(OrbAltar altar, float v, MaterialPropertyBlock mpb)
    {
        if (!altar) return;
        for (int i = 0; i < 3; i++) SetCrystal(altar, i, v >= CrystalTimes[i]);
        float all = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((v - CrystalTimes[2]) / Mathf.Clamp(altar.fadeSeconds, 1.5f, 3f)));
        SetGlow(altar.runes, all, mpb);
        foreach (var r in altar.beams)
        {
            if (!r) continue;
            int owner = -1;
            for (int i = 0; i < 3; i++) if (altar.diamonds[i] && r.transform.IsChildOf(altar.diamonds[i].transform.parent)) owner = i;
            float g = owner < 0 ? all : Mathf.Max(all, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((v - CrystalTimes[owner]) / 0.8f)));
            SetGlow(new[] { r }, g, mpb);
        }
    }
    static void SetGlow(Renderer[] rs, float g, MaterialPropertyBlock mpb)
    {
        foreach (var r in rs) { if (!r) continue; r.GetPropertyBlock(mpb); mpb.SetFloat("_RuneGlow", g); mpb.SetFloat("_Glow", g); r.SetPropertyBlock(mpb); }
    }
    /// <summary>OrbAltar.SetFilled without the scene-dirty flag (it calls EditorUtility.SetDirty): same field, same diamonds.
    /// The altar events are not needed here (the render drives the awakening itself).</summary>
    static void SetCrystal(OrbAltar altar, int i, bool on)
    {
        var f = typeof(OrbAltar).GetField("filled", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var arr = (bool[])f.GetValue(altar);
        if (arr == null || arr.Length != 3) { arr = new bool[3]; f.SetValue(altar, arr); }
        arr[i] = on;
        if (altar.diamonds[i] && altar.diamonds[i].activeSelf != on) altar.diamonds[i].SetActive(on);
    }

    [MenuItem("Tools/Reliquary/Temple/P6b Render full cycle 30fps (Temp folder)")]
    static void MenuFull() { Debug.Log(RenderFullCycle("Temp/P6_full", 30, 1280, 720)); }

    /// <summary>The whole video: 0-6 s three crystals placed on the pedestals (altar glow reacts, camera on the dais, then
    /// easing back to the west landing), then the 36 s awakening on the eye path, blending into the aerial orbit for the
    /// last 8 s. frame_#####.png continuous. Deterministic, no Play; the altar (sockets empty, glow 0) and the controller
    /// are restored afterwards. framesFrom/framesTo (optional) render a subrange of frame indices.</summary>
    public static string RenderFullCycle(string outDir, int fps, int w, int h, int framesFrom = 0, int framesTo = -1)
    {
        var c = TempleAwakeningP6Build.Controller; if (!c) return "no P6_TempleAwakening in the scene";
        var altar = c.altar;
        Directory.CreateDirectory(outDir);
        float t0 = c.T, i0 = c.IdleSeconds; bool aw = c.Awakened;
        bool[] was = new bool[3];
        if (altar) for (int i = 0; i < 3; i++) was[i] = altar.diamonds[i] && altar.diamonds[i].activeSelf;
        var mpb = new MaterialPropertyBlock();
        float total = IntroSeconds + c.duration;
        int frames = Mathf.RoundToInt(total * fps);
        int f1 = framesTo < 0 ? frames : Mathf.Min(frames, framesTo), n = 0;
        try
        {
            using (var sh = new Shooter(w, h))
                for (int f = Mathf.Max(0, framesFrom); f < f1; f++, n++)
                {
                    float v = f / (float)fps;
                    ApplyAltar(altar, v, mpb);
                    float s = Mathf.Max(0f, v - IntroSeconds);
                    c.SetState(s / c.duration, 0f);
                    Vector3 pos, look; float fov;
                    FullCyclePose(c, v, out pos, out look, out fov);
                    File.WriteAllBytes(Path.Combine(outDir, "frame_" + f.ToString("00000") + ".png"), sh.Shot(pos, look, fov).EncodeToPNG());
                }
        }
        finally
        {
            if (altar)
            {
                for (int i = 0; i < 3; i++) SetCrystal(altar, i, was[i]);
                float g = altar.AllFilled ? 1f : 0f;
                SetGlow(altar.runes, g, mpb); SetGlow(altar.beams, g, mpb);
            }
            c.SetAwakened(aw); c.SetState(t0, i0);
        }
        return n + " of " + frames + " frames " + w + "x" + h + " @" + fps + " fps (full cycle " + total + " s) -> " + Path.GetFullPath(outDir);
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
