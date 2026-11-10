#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// A2 (MASTER_PLAN_1110_V2) review renders: a hidden temporary camera copied from Camera.main (same URP renderer and post),
/// poses given in the P1 altar frame (PlatformP1.ToWorld). Writes PNGs to Docs/Hub/Overnight/reports/A2/.
/// Nothing in the scene is changed or saved (camera is HideAndDontSave and destroyed after each call).
/// </summary>
public static class A2Shots
{
    public const string Out = "Docs/Hub/Overnight/reports/A2";

    public sealed class Shooter : System.IDisposable
    {
        readonly GameObject go; public readonly Camera cam; readonly RenderTexture rt; readonly Texture2D tex; readonly bool async; readonly int w, h;
        public Shooter(int w, int h)
        {
            this.w = w; this.h = h;
            async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            var main = Camera.main;
            go = new GameObject("A2RenderCam") { hideFlags = HideFlags.HideAndDontSave };
            cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            var src = main != null ? main.GetComponent("UniversalAdditionalCameraData") : null;
            if (src != null) { var dst = go.AddComponent(src.GetType()); EditorUtility.CopySerialized(src, dst); }
            cam.farClipPlane = 1500f; cam.nearClipPlane = 0.2f; cam.useOcclusionCulling = false; cam.orthographic = false;
            rt = new RenderTexture(w, h, 24) { antiAliasing = 1 };
            tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
        }
        public Texture2D Shot(Vector3 pos, Vector3 look, float fov, float ortho = 0f)
        {
            cam.orthographic = ortho > 0f; if (ortho > 0f) cam.orthographicSize = ortho;
            cam.transform.position = pos;
            var up = Mathf.Abs(Vector3.Dot((look - pos).normalized, Vector3.up)) > 0.95f ? PlatformP1.Rot * Vector3.forward : Vector3.up;
            cam.transform.LookAt(look, up); cam.fieldOfView = fov;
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

    public struct View { public string name; public Vector3 cam, look; public float fov, ortho; }

    /// <summary>Standard A2 views in the altar frame (+z = toward the temple, -x = plaza side, +x = east / House_18).</summary>
    public static View[] Views = {
        new View { name = "top",   cam = new Vector3(-6f, 140f, 2f),   look = new Vector3(-6f, 60f, 2.01f), fov = 40f, ortho = 22f },
        new View { name = "eye",   cam = new Vector3(-22f, 63.2f, -9f), look = new Vector3(0f, 63.3f, 2f), fov = 60f },
        new View { name = "east",  cam = new Vector3(20f, 63.5f, -9f), look = new Vector3(4f, 62.5f, -1f), fov = 60f },
        new View { name = "34",    cam = new Vector3(-24f, 78f, -22f), look = new Vector3(0f, 62f, 3f), fov = 50f },
        new View { name = "se",    cam = new Vector3(22f, 74f, -20f),  look = new Vector3(0f, 62f, 2f), fov = 50f },
        new View { name = "temple",cam = new Vector3(-2f, 64.6f, -9f), look = new Vector3(-2f, 66f, 14f), fov = 60f },
    };

    public static View Find(string name) { foreach (var v in Views) if (v.name == name) return v; return Views[0]; }

    /// <summary>Render the named views with prefix, e.g. Shoot("before", "top","eye").</summary>
    public static string Shoot(string prefix, int w, int h, params string[] names)
    {
        Directory.CreateDirectory(Out);
        var sb = new System.Text.StringBuilder();
        using (var sh = new Shooter(w, h))
            foreach (var n in names)
            {
                var v = Find(n);
                var tex = sh.Shot(PlatformP1.ToWorld(v.cam), PlatformP1.ToWorld(v.look), v.fov, v.ortho);
                string p = Path.Combine(Out, prefix + "_" + n + ".png");
                File.WriteAllBytes(p, tex.EncodeToPNG()); sb.Append(p).Append('\n');
            }
        return sb.ToString();
    }

    /// <summary>One shot from explicit altar-local poses.</summary>
    public static string ShootAt(string file, Vector3 camLocal, Vector3 lookLocal, float fov, int w, int h, float ortho = 0f)
    {
        Directory.CreateDirectory(Out);
        using (var sh = new Shooter(w, h))
        {
            var tex = sh.Shot(PlatformP1.ToWorld(camLocal), PlatformP1.ToWorld(lookLocal), fov, ortho);
            string p = Path.Combine(Out, file + ".png");
            File.WriteAllBytes(p, tex.EncodeToPNG());
            return p;
        }
    }
}
#endif
