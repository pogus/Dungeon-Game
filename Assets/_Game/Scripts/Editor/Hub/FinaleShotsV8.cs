#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>V8-06..09 matched finale stills. Read-only: sets the finale to exact seconds, renders under the review preset
/// ArtStyle_EtherealGlow and restores the dormant state. FinaleShotsV8.Shots("before", "14,20,23,26.5,28.5,33").</summary>
public static class FinaleShotsV8
{
    public const string Reports = "Docs/Hub/Overnight/reports/V8/finale/";
    // temple-local cameras: player on the forecourt, wide pullback (the V7 review end camera), near the crystal
    public static readonly (string name, Vector3 pos, Vector3 look, float fov)[] Cams =
    {
        ("player", new Vector3(-7, 72, -48), new Vector3(0, 100, 28), 62),
        ("wide", new Vector3(-30, 80, -120), new Vector3(0, 110, 30), 60),
        ("near", new Vector3(26, 122, -22), new Vector3(0, 112, 31.5f), 55),
        ("aerial", new Vector3(-60, 330, -250), new Vector3(0, 90, 60), 62),
        ("back", new Vector3(40, 190, 330), new Vector3(0, 100, 30), 62),
    };
    public static string Shots(string prefix, string seconds, string only = null, int w = 960, int h = 540)
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Stop Play first");
        Directory.CreateDirectory(Reports);
        var oldOutline = ScreenSpaceOutlineFeature.RuntimeOverride; var style = Object.FindAnyObjectByType<ArtStyleManager>();
        if (!style || !style.ActivePreset || style.ActivePreset.name != "ArtStyle_EtherealGlow") throw new System.Exception("Review preset is not ArtStyle_EtherealGlow");
        var p = style.ActivePreset; ScreenSpaceOutlineFeature.RuntimeOverride = new ScreenSpaceOutlineFeature.OutlineSettings
        { outlineColor = p.enableScreenOutline ? p.screenOutlineColor : Color.clear, outlineWidth = p.enableScreenOutline ? p.screenOutlineWidth : 0, depthThreshold = p.screenOutlineDepthThreshold, normalThreshold = p.screenOutlineNormalThreshold, depthMultiplier = p.screenOutlineDepthMultiplier };
        var c = TempleAwakeningP6Build.Controller; float t0 = c.T, i0 = c.IdleSeconds; bool aw = c.Awakened; int n = 0;
        try
        {
            using (var sh = new TempleV6Video.Shooter(w, h))
                foreach (var text in seconds.Split(','))
                {
                    float f = float.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
                    TempleV6Video.LitHeads = 6; TempleV6Video.FinaleSeconds = f; TempleV6Video.SetScene(c, c.duration, f, 0);
                    foreach (var cam in Cams)
                    {
                        if (only != null && cam.name != only) continue;
                        File.WriteAllBytes(Reports + prefix + "_" + cam.name + "_" + text.Replace('.', 'p') + ".jpg", sh.Shot(c.transform.TransformPoint(cam.pos), c.transform.TransformPoint(cam.look), cam.fov)); n++;
                    }
                }
        }
        finally { TempleV6Video.LitHeads = 0; TempleV6Video.FinaleSeconds = 0; TempleV6Video.Restore(c, t0, i0, aw); ScreenSpaceOutlineFeature.RuntimeOverride = oldOutline; }
        return "Captured " + n + " finale stills as " + prefix + "_* under " + p.name;
    }
}
#endif
