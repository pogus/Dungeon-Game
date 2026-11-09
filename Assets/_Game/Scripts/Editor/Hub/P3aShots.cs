#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// P3a review renders: copy of the main camera (same URP renderer, outline ON as in game) to PNG.
/// Positions in temple-local space (TEMPLE_Expedition), eye shots snapped to ground + 1.7 m.
/// Also draws an optional wire overlay (line mesh of a mesh's edges) for before/after mesh comparisons.
/// </summary>
public static class P3aShots
{
    public static string Dir = "C:/Users/pontu/Desktop/GameDev_repo/Dungeon-Game/Docs/Hub/Overnight/reports";

    public static Transform Temple => GameObject.Find("TEMPLE_Expedition").transform;

    /// <summary>World point from temple-local; if eye=true, y is replaced by ground (raycast) + 1.7.</summary>
    public static Vector3 TL(float x, float y, float z, bool eye = false)
    {
        var p = Temple.TransformPoint(new Vector3(x, y, z));
        if (eye)
        {
            RaycastHit h;
            if (Physics.Raycast(p + Vector3.up * 300f, Vector3.down, out h, 600f, ~0, QueryTriggerInteraction.Ignore)) p.y = h.point.y + 1.7f;
        }
        return p;
    }

    public static string Shoot(string name, Vector3 pos, Vector3 lookAt, float fov = 60f, int w = 1280, int h = 800)
    {
        ShaderUtil.allowAsyncCompilation = false;
        var main = Camera.main;
        var go = new GameObject("P3aShotCam") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            var src = main != null ? main.GetComponent("UniversalAdditionalCameraData") : null;
            if (src != null) { var dst = go.AddComponent(src.GetType()); EditorUtility.CopySerialized(src, dst); }
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt, Vector3.up);
            cam.fieldOfView = fov; cam.farClipPlane = 1500f; cam.nearClipPlane = 0.2f;
            cam.useOcclusionCulling = false;
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 1 };
            cam.targetTexture = rt;
            cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = null;
            string path = Path.Combine(Dir, name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt);
            return path;
        }
        finally { Object.DestroyImmediate(go); }
    }

    /// <summary>Temporary line-mesh overlay of a mesh's triangle edges (black). Destroy the returned object after the shot.</summary>
    public static GameObject WireOverlay(UnityEngine.Mesh mesh, Transform at, Color col)
    {
        var v = mesh.vertices; var t = mesh.triangles;
        var idx = new System.Collections.Generic.List<int>();
        var seen = new System.Collections.Generic.Dictionary<long, bool>();
        for (int i = 0; i < t.Length; i += 3)
            for (int k = 0; k < 3; k++)
            {
                int a = t[i + k], b = t[i + (k + 1) % 3];
                long key = a < b ? (long)a * 1000000 + b : (long)b * 1000000 + a;
                if (seen.ContainsKey(key)) continue; seen[key] = true; idx.Add(a); idx.Add(b);
            }
        var lm = new UnityEngine.Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        lm.vertices = v; lm.SetIndices(idx.ToArray(), MeshTopology.Lines, 0);
        var go = new GameObject("P3aWire") { hideFlags = HideFlags.HideAndDontSave };
        go.transform.SetPositionAndRotation(at.position, at.rotation); go.transform.localScale = at.lossyScale;
        go.AddComponent<MeshFilter>().sharedMesh = lm;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = col };
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    public static void KillWire(GameObject go)
    {
        if (go == null) return;
        var mr = go.GetComponent<MeshRenderer>(); if (mr) Object.DestroyImmediate(mr.sharedMaterial);
        var mf = go.GetComponent<MeshFilter>(); if (mf) Object.DestroyImmediate(mf.sharedMesh);
        Object.DestroyImmediate(go);
    }

    /// <summary>Standard P3a set: front eye, 3/4 eye, wide aerial. Returns paths joined by ';'.</summary>
    public static string StandardSet(string prefix)
    {
        var portal = TL(-0.09f, 70f, 8.7f);
        var a = Shoot(prefix + "_front", TL(-0.5f, 0, -24f, true), TL(0, 71f, 6f), 60f);
        var b = Shoot(prefix + "_34", TL(-30f, 0, -30f, true), TL(-6f, 70f, 6f), 60f);
        var c = Shoot(prefix + "_wide", TL(-55f, 100f, -75f), TL(0, 72f, 25f), 55f);
        return a + ";" + b + ";" + c;
    }
}
#endif
