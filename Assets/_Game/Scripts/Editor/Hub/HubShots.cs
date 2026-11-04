#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor-only helper for the Keeper's Court hub: renders a still from any point in the open scene to a
/// PNG/JPG using a copy of the main camera (same URP renderer, outline and post-processing as the game).
/// Menu: Tools/Reliquary/Hub/Shot From Scene View. Scripted use: HubShots.Shoot(...).
/// </summary>
public static class HubShots
{
    public static string OutputDir = Path.Combine(Path.GetTempPath(), "HubShots");

    /// <summary>
    /// The project's ScreenSpaceOutline feature fills grazing-angle ground with black in scripted renders
    /// (seen 2026-11-01). Review shots turn it off by default; pass outline=true to see the real game look.
    /// </summary>
    public static bool OutlineOff = true;

    static System.Collections.Generic.List<UnityEngine.Rendering.Universal.ScriptableRendererFeature> SetOutline(bool on)
    {
        var changed = new System.Collections.Generic.List<UnityEngine.Rendering.Universal.ScriptableRendererFeature>();
        var asset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        if (asset == null) return changed;
        var f = typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var list = f != null ? f.GetValue(asset) as UnityEngine.Rendering.Universal.ScriptableRendererData[] : null;
        if (list == null) return changed;
        foreach (var rd in list)
            foreach (var feat in rd.rendererFeatures)
                if (feat != null && feat.name.ToLower().Contains("outline") && feat.isActive != on) { feat.SetActive(on); changed.Add(feat); }
        return changed;
    }

    /// <summary>Orthographic top-down view centred on (x, z); halfHeight = metres from centre to the top edge.</summary>
    public static string ShootTopDown(string name, float x, float z, float halfHeight, int width = 900, int height = 700)
    {
        return Shoot(name, new Vector3(x, 400f, z), new Vector3(x, 0f, z), 60f, width, height, halfHeight);
    }

    public static string Shoot(string name, Vector3 pos, Vector3 lookAt, float fov = 65f, int width = 900, int height = 520, float orthoHalfHeight = 0f)
    {
        Directory.CreateDirectory(OutputDir);
        var main = Camera.main;
        var go = new GameObject("HubShotCam");
        var outlineChanged = SetOutline(!OutlineOff);
        try
        {
            var cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            // Copy the URP camera data (renderer index, post processing, AA) too.
            var src = main != null ? main.GetComponent("UniversalAdditionalCameraData") : null;
            if (src != null)
            {
                var dst = go.AddComponent(src.GetType());
                EditorUtility.CopySerialized(src, dst);
            }
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt, orthoHalfHeight > 0f ? Vector3.forward : Vector3.up);
            cam.fieldOfView = fov;
            if (orthoHalfHeight > 0f) { cam.orthographic = true; cam.orthographicSize = orthoHalfHeight; }
            cam.farClipPlane = 1500f;
            cam.nearClipPlane = 0.3f;
            var rt = new RenderTexture(width, height, 24) { antiAliasing = 1 };
            cam.targetTexture = rt;
            cam.Render();
            cam.Render(); // second pass lets screen-space effects settle
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string path = Path.Combine(OutputDir, name + ".jpg");
            File.WriteAllBytes(path, tex.EncodeToJPG(85));
            Object.DestroyImmediate(tex);
            cam.targetTexture = null;
            rt.Release();
            Object.DestroyImmediate(rt);
            return path;
        }
        finally
        {
            foreach (var feat in outlineChanged) feat.SetActive(OutlineOff);   // restore what it was
            Object.DestroyImmediate(go);
        }
    }

    [MenuItem("Tools/Reliquary/Hub/Shot From Scene View")]
    static void ShootFromSceneView()
    {
        var sv = SceneView.lastActiveSceneView;
        if (sv == null) { Debug.LogWarning("No Scene view."); return; }
        var t = sv.camera.transform;
        Debug.Log("[HubShots] " + Shoot("sceneview", t.position, t.position + t.forward * 10f));
    }
}
#endif
