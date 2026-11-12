#if UNITY_EDITOR
using System.IO;
using UnityEngine;

public static class RecoveryV6Video
{
    public const int Fps = 24, Frames = 1656;
    public static string DirectoryPath = Path.Combine(Path.GetTempPath(), "recovery_v6_frames");
    public static string Render(int from, int count)
    {
        Directory.CreateDirectory(DirectoryPath);
        var c = TempleAwakeningP6Build.Controller; float oldT = c.T, oldIdle = c.IdleSeconds; bool aw = c.Awakened;
        try
        {
            using (var sh = new TempleV6Video.Shooter(1280, 720))
            for (int i = from; i < Mathf.Min(Frames, from + count); i++)
            {
                float sec = i / (float)Fps;
                float s = Mathf.Clamp(sec - 3, 0, 36), idle = Mathf.Max(0, sec - 39);
                Vector3 pos = new Vector3(-7, 70, -42), look = new Vector3(0, 80, 15); float fov = 62;
                TempleV6Video.LitHeads = 0; TempleV6Video.FinaleSeconds = 0;
                float hatch = 0;
                if (sec >= 39 && sec < 45)
                {
                    float u = (sec - 39) / 6;
                    pos = Vector3.Lerp(new Vector3(7, 69, 10), new Vector3(4, 69, 25), u);
                    look = new Vector3(-7, 68, 25); fov = 75;
                }
                else if (sec >= 45 && sec < 51)
                {
                    pos = new Vector3(6, 100, 24); look = new Vector3(0, 94, 33); fov = 55;
                    hatch = Mathf.Clamp01((sec - 46) / 2.5f);
                }
                else if (sec >= 51)
                {
                    float v = sec - 51;
                    TempleV6Video.LitHeads = Mathf.Clamp(Mathf.FloorToInt(v / .6f) + 1, 0, 6);
                    TempleV6Video.FinaleSeconds = Mathf.Max(0, v - 3);
                    float u = Mathf.SmoothStep(0, 1, v / 18);
                    pos = Vector3.Lerp(new Vector3(-7, 72, -48), new Vector3(-30, 80, -120), u);
                    look = Vector3.Lerp(new Vector3(0, 86, 20), new Vector3(0, 110, 30), u); fov = 60;
                }
                TempleV6Video.SetScene(c, s, idle, hatch);
                File.WriteAllBytes(Path.Combine(DirectoryPath, "frame_" + i.ToString("00000") + ".jpg"), sh.Shot(c.transform.TransformPoint(pos), c.transform.TransformPoint(look), fov));
            }
        }
        finally { TempleV6Video.LitHeads = 0; TempleV6Video.FinaleSeconds = 0; TempleV6Video.Restore(c, oldT, oldIdle, aw); }
        return "Rendered " + from + ".." + Mathf.Min(Frames, from + count) + " / " + Frames;
    }
}
#endif
