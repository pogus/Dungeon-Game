#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;

/// <summary>V8-10 finale cost check (editor Play mode, NOT a standalone benchmark). Start Play in Lobby_scene, wait for the
/// player, then FinaleProfileV8.Begin(). It swaps Camera.main for one fixed review camera per pose (player = forecourt eye
/// height, wide = V7 review pullback), measures windows of real frames with ProfilerRecorders and writes
/// Docs/Hub/Overnight/reports/V8/perf/profile.txt. Windows per pose: dormant hub, finale at 25 / 45 / 60 s (the finale runs
/// naturally from 1.5 s before), completed state. Every window also times IslandRestorationV7.Evaluate directly (x200).
/// Play-only state; Stop Play afterwards (nothing is saved).</summary>
public static class FinaleProfileV8
{
    public const string Out = "Docs/Hub/Overnight/reports/V8/perf/";
    static readonly (string name, float f)[] Windows = { ("dormant", 0), ("f25", 25), ("f45", 45), ("f60", 60), ("complete", 66) };
    static readonly string[] Poses = { "player", "wide" };
    static readonly (ProfilerCategory cat, string stat, double scale, string label)[] Stats =
    {
        (ProfilerCategory.Internal, "CPU Main Thread Frame Time", 1e-6, "mainMs"),
        (ProfilerCategory.Internal, "CPU Render Thread Frame Time", 1e-6, "renderMs"),
        (ProfilerCategory.Internal, "GPU Frame Time", 1e-6, "gpuMs"),
        (ProfilerCategory.Render, "Batches Count", 1, "batches"),
        (ProfilerCategory.Render, "SetPass Calls Count", 1, "setpass"),
        (ProfilerCategory.Render, "Draw Calls Count", 1, "draws"),
        (ProfilerCategory.Render, "Vertices Count", 1, "verts"),
        (ProfilerCategory.Memory, "GC Allocated In Frame", 1, "gcBytes"),
    };
    public static string Label = "run";
    public static float WindowSeconds = 4f, SettleSeconds = 1.5f;
    public static bool Running => state >= 0;
    public static string Last = "";
    static int state = -1, pose, window; static double until; static int framesAt;
    static List<ProfilerRecorder> recs = new List<ProfilerRecorder>();
    static Camera cam, main; static StringBuilder sb; static TempleAwakeningP6 c;

    public static string Begin(string label = "run")
    {
        if (!EditorApplication.isPlaying) return "Enter Play first";
        if (Running) return "already running";
        c = TempleAwakeningP6Build.Controller; if (!c || !c.finale) return "no controller/finale";
        main = Camera.main; if (!main) return "no Camera.main (player not spawned?)";
        Label = label; sb = new StringBuilder();
        sb.AppendLine("FinaleProfileV8 " + label + " " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  EDITOR PLAY MODE, not a standalone benchmark");
        sb.AppendLine("screen " + Screen.width + "x" + Screen.height + "  gfx " + SystemInfo.graphicsDeviceName + "  window " + WindowSeconds + " s after " + SettleSeconds + " s settle");
        sb.AppendLine("pose\twindow\tframes\tfps\t" + string.Join("\t", System.Array.ConvertAll(Stats, s => s.label + "(avg/p95/max)")) + "\tevalMs\tdust\tv8motes");
        var go = new GameObject("V8ProfileCam") { hideFlags = HideFlags.DontSave };
        cam = go.AddComponent<Camera>(); cam.CopyFrom(main);
        var src = main.GetComponent("UniversalAdditionalCameraData");
        if (src != null) { var dst = go.GetComponent(src.GetType()) ?? go.AddComponent(src.GetType()); EditorUtility.CopySerialized(src, dst); }
        main.enabled = false; cam.enabled = true; cam.tag = "Untagged";
        pose = 0; window = 0; state = 0; EditorApplication.update += Tick;
        return "started";
    }

    static void SetWindow()
    {
        var cp = FinaleShotsV8.Cams; var p = System.Array.Find(cp, x => x.name == Poses[pose]);
        var t = c.transform; cam.transform.position = t.TransformPoint(p.pos);
        cam.transform.rotation = Quaternion.LookRotation(t.TransformPoint(p.look) - cam.transform.position, Vector3.up); cam.fieldOfView = p.fov;
        float f = Windows[window].f;
        if (f <= 0) { TempleV6Video.Restore(c, 0, 0, false); }
        else
        {
            c.SetAwakened(true); c.SetState(1f, 5f);
            foreach (var h in c.headStates.heads) { h.useManual = true; h.manualGlow = 1f; }
            c.finale.SetState(Mathf.Max(0, f - SettleSeconds), Mathf.Max(0, f - SettleSeconds) + 5f);
        }
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) { Cleanup(); return; }
        double now = EditorApplication.timeSinceStartup;
        if (state == 0) { SetWindow(); until = now + SettleSeconds; state = 1; return; }
        if (state == 1 && now >= until)
        {
            recs.Clear(); foreach (var s in Stats) recs.Add(ProfilerRecorder.StartNew(s.cat, s.stat, 2000));
            framesAt = Time.frameCount; until = now + WindowSeconds; state = 2; return;
        }
        if (state == 2 && now >= until)
        {
            int frames = Time.frameCount - framesAt;
            var line = new StringBuilder(Poses[pose] + "\t" + Windows[window].name + "@" + c.finale.Seconds.ToString("F1", CultureInfo.InvariantCulture) + "\t" + frames + "\t" + (frames / WindowSeconds).ToString("F1", CultureInfo.InvariantCulture));
            for (int i = 0; i < recs.Count; i++) { line.Append("\t" + Summ(recs[i], Stats[i].scale)); recs[i].Dispose(); }
            recs.Clear();
            // direct script cost of the whole finale evaluation at the current second (same args as the clock would pass)
            var r = c.finale.restoration; float t0 = Time.realtimeSinceStartup;
            for (int k = 0; k < 200; k++) c.finale.Evaluate();
            float evalMs = (Time.realtimeSinceStartup - t0) * 1000f / 200f;
            int dust = r && r.dust ? r.dust.particleCount : 0, motes = r && r.extra && r.extra.motes ? r.extra.motes.particleCount : 0;
            line.Append("\t" + evalMs.ToString("F3", CultureInfo.InvariantCulture) + "\t" + dust + "\t" + motes);
            sb.AppendLine(line.ToString()); Last = line.ToString();
            window++; if (window >= Windows.Length) { window = 0; pose++; }
            if (pose >= Poses.Length) { Finish(); return; }
            state = 0;
        }
    }

    static string Summ(ProfilerRecorder rec, double scale)
    {
        int n = rec.Count; if (n == 0) return "n/a";
        var v = new List<double>(n); var buf = new List<ProfilerRecorderSample>(n); rec.CopyTo(buf);
        foreach (var s in buf) v.Add(s.Value * scale);
        v.Sort(); double sum = 0; foreach (var x in v) sum += x;
        string F(double x) => scale < 1 ? x.ToString("F2", CultureInfo.InvariantCulture) : x.ToString("F0", CultureInfo.InvariantCulture);
        return F(sum / n) + "/" + F(v[Mathf.Min(n - 1, (int)(n * .95))]) + "/" + F(v[n - 1]);
    }

    static void Finish()
    {
        Directory.CreateDirectory(Out); File.WriteAllText(Out + "profile_" + Label + ".txt", sb.ToString());
        Cleanup(); Last = "done: " + Out + "profile_" + Label + ".txt";
    }

    static void Cleanup()
    {
        EditorApplication.update -= Tick; state = -1;
        foreach (var r in recs) r.Dispose(); recs.Clear();
        if (c && EditorApplication.isPlaying) TempleV6Video.Restore(c, 0, 0, false);
        if (cam) Object.Destroy(cam.gameObject);
        if (main) main.enabled = true;
    }
    public static void Abort() => Cleanup();

    /// <summary>Edit mode A/B: GPU-synchronised render time of one review pose (render to a 1920x1080 target + 1 px readback,
    /// so CPU submit + GPU work are both inside the number) at finale seconds, with the finale effect renderers on, with only the
    /// V8 additions off, and with every finale effect off. Same scene state otherwise. Read-only: restores the dormant state.</summary>
    public static string RenderAB(string pose = "player", string seconds = "25,45,60", int n = 40, string label = "ab")
    {
        if (EditorApplication.isPlaying) return "Stop Play first";
        c = TempleAwakeningP6Build.Controller; var r = c.finale.restoration; var fl = r.flow; var x = r.extra;
        var v8 = new List<Renderer> { fl.groundFlow, fl.bridgeFlow, fl.motes, x.trailRenderer, x.motes ? x.motes.GetComponent<Renderer>() : null };
        var all = new List<Renderer>(v8) { r.dust ? r.dust.GetComponent<Renderer>() : null, r.focusGlow, r.diamondRenderer, c.finale.focusGlow, c.finale.skyBeam, c.finale.crown };
        all.AddRange(r.eyeRenderers); all.AddRange(r.twinEyeRenderers); all.AddRange(r.reflectionRenderers); all.AddRange(fl.bridgeRunes);
        var p = System.Array.Find(FinaleShotsV8.Cams, q => q.name == pose);
        float t0 = c.T, i0 = c.IdleSeconds; bool aw = c.Awakened;
        var main = Camera.main; var go = new GameObject("V8ProfileAB") { hideFlags = HideFlags.HideAndDontSave };
        var cm = go.AddComponent<Camera>(); if (main) cm.CopyFrom(main);
        var src = main ? main.GetComponent("UniversalAdditionalCameraData") : null;
        if (src != null) { var dst = go.GetComponent(src.GetType()) ?? go.AddComponent(src.GetType()); EditorUtility.CopySerialized(src, dst); }
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32); var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        cm.targetTexture = rt; cm.enabled = false;
        var t = c.transform; cm.transform.position = t.TransformPoint(p.pos);
        cm.transform.rotation = Quaternion.LookRotation(t.TransformPoint(p.look) - cm.transform.position, Vector3.up); cm.fieldOfView = p.fov;
        var o = new StringBuilder("RenderAB " + label + " pose " + pose + " 1920x1080, " + n + " renders each, ms per render incl. GPU sync (edit mode)\n");
        float Time()
        {
            for (int k = 0; k < 3; k++) cm.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = prev;
            float s = UnityEngine.Time.realtimeSinceStartup;
            for (int k = 0; k < n; k++) { cm.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = prev; }
            return (UnityEngine.Time.realtimeSinceStartup - s) * 1000f / n;
        }
        string F(float v) => v.ToString("F2", CultureInfo.InvariantCulture);
        try
        {
            TempleV6Video.Restore(c, 0, 0, false); o.AppendLine("dormant\t" + F(Time()));
            TempleV6Video.LitHeads = 6; TempleV6Video.FinaleSeconds = 0; TempleV6Video.SetScene(c, c.duration, 5, 0); o.AppendLine("awake_no_finale\t" + F(Time()));
            foreach (var text in seconds.Split(','))
            {
                float f = float.Parse(text, CultureInfo.InvariantCulture);
                TempleV6Video.FinaleSeconds = f; TempleV6Video.SetScene(c, c.duration, f, 0);
                float full = Time();
                var was = new List<bool>(); foreach (var q in all) was.Add(q && q.forceRenderingOff);
                foreach (var q in v8) if (q) q.forceRenderingOff = true; float noV8 = Time();
                foreach (var q in all) if (q) q.forceRenderingOff = true; float noFx = Time();
                for (int k = 0; k < all.Count; k++) if (all[k]) all[k].forceRenderingOff = was[k];
                o.AppendLine("f" + text + "\tfull " + F(full) + "\tnoV8 " + F(noV8) + "\tnoFinaleFx " + F(noFx));
            }
        }
        finally
        {
            TempleV6Video.LitHeads = 0; TempleV6Video.FinaleSeconds = 0; TempleV6Video.Restore(c, t0, i0, aw);
            cm.targetTexture = null; Object.DestroyImmediate(go); rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }
        Directory.CreateDirectory(Out); File.AppendAllText(Out + "render_ab.txt", o.ToString());
        return o.ToString();
    }
}
#endif
