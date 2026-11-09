#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// O1 2026-11-09: waterfall foot / river start join. Capture + probe helpers (temporary hidden camera, destroyed after each batch).
// Views are named so before/after use the same framing. Called from RunCommand via reflection or directly.
public static class WaterJoinO1
{
    public const string Reports = "Docs/Hub/Overnight/reports/";

    public struct View { public string name; public Vector3 pos, aim; public float fov; public View(string n, Vector3 p, Vector3 a, float f = 60f) { name = n; pos = p; aim = a; fov = f; } }

    // ground under (x,z), ignoring water/trigger colliders
    public static float Ground(float x, float z)
    {
        var hits = Physics.RaycastAll(new Vector3(x, 400f, z), Vector3.down, 800f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NaN;
        foreach (var h in hits)
        {
            string n = h.collider.name;
            if (n.Contains("Water") || n.Contains("River")) continue;
            if (float.IsNaN(best) || h.point.y > best) best = h.point.y;
        }
        return best;
    }

    public static string Shoot(string prefix, View[] views, int w = 1280, int h = 800)
    {
        var go = new GameObject("O1_TempCamera") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        if (Camera.main) cam.CopyFrom(Camera.main);
        cam.enabled = false; cam.useOcclusionCulling = false; cam.depthTextureMode = DepthTextureMode.Depth;
        cam.nearClipPlane = .1f; cam.farClipPlane = 1500f;
        cam.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
        var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        var prev = RenderTexture.active; bool async = ShaderUtil.allowAsyncCompilation;
        var sb = new System.Text.StringBuilder();
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            cam.targetTexture = rt;
            foreach (var v in views)
            {
                cam.fieldOfView = v.fov;
                cam.transform.position = v.pos;
                if (v.aim == v.pos + Vector3.down) cam.transform.rotation = Quaternion.Euler(90, 0, 0); else cam.transform.LookAt(v.aim);
                cam.Render(); cam.Render();
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                string f = Reports + prefix + v.name + ".png";
                File.WriteAllBytes(f, tex.EncodeToPNG());
                sb.Append(f).Append('\n');
            }
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = async; RenderTexture.active = prev; cam.targetTexture = null;
            rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
        }
        return sb.ToString();
    }

    static Vector3 Eye(float x, float z, float up = 1.7f) { return new Vector3(x, Ground(x, z) + up, z); }

    // The standard O1 view set around the waterfall foot (cap line A(-39.3,364.3) B(-23.9,379.9), tail p17 (-34.1,373.2) -> p18 (-25.9,365.1)).
    public static View[] StandardViews()
    {
        return new[]
        {
            new View("top", new Vector3(-28f, 105f, 368f), new Vector3(-28f, 104f, 368f), 45f),
            new View("eye_NEbank", Eye(-14f, 382f), new Vector3(-34f, 59.5f, 368f), 60f),
            new View("eye_SWbank", Eye(-30f, 352f), new Vector3(-30f, 59.5f, 371f), 60f),
            new View("low_join", new Vector3(-18f, 60.7f, 360f), new Vector3(-34f, 59.8f, 374f), 55f),
            new View("img4_above", new Vector3(-16f, 66f, 352f), new Vector3(-30f, 59.5f, 372f), 55f),
            new View("img5_lowNW", new Vector3(-24f, 60.1f, 366f), new Vector3(-38f, 61f, 378f), 55f),
            new View("img5_lowNE", new Vector3(-26f, 60.1f, 364f), new Vector3(-14f, 60.3f, 378f), 55f),
        };
    }

    public static string ShootStandard(string state) { return Shoot("O1_" + state + "_", StandardViews()); }
}
#endif
