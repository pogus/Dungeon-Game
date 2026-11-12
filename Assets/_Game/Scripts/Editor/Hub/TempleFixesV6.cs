#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// V6 temple fixes (2026-11-11): head halos + bigger top heads, the finale (ribbons, sky beam, crown). Each step is
/// idempotent (finds its objects by name and rebuilds them). Called from Unity MCP RunCommand.
/// </summary>
public static class TempleFixesV6
{
    public const string Folder = "Assets/_Game/Art/Hub/Temple/V6";
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;
    static TempleAwakeningP6 C { get { return TempleAwakeningP6Build.Controller; } }

    static Material Mat(string name, string shader)
    {
        string path = Folder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find(shader);
        if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        else if (m.shader != sh) m.shader = sh;
        return m;
    }

    static UnityEngine.Mesh Save(UnityEngine.Mesh mesh, string name)
    {
        string path = Folder + "/" + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        mesh.name = name;
        if (!old) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        old.Clear();
        old.SetVertices(mesh.vertices); old.SetUVs(0, new List<Vector2>(mesh.uv));
        var uv2 = new List<Vector4>(); mesh.GetUVs(1, uv2); if (uv2.Count > 0) old.SetUVs(1, uv2);
        old.SetTriangles(mesh.triangles, 0); old.bounds = mesh.bounds;
        EditorUtility.SetDirty(old);
        return old;
    }

    static GameObject Child(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t) return t.gameObject;
        var g = new GameObject(name); g.transform.SetParent(parent, false);
        return g;
    }

    static Renderer Rend(GameObject g, UnityEngine.Mesh mesh, Material mat)
    {
        var mf = g.GetComponent<MeshFilter>(); if (!mf) mf = g.AddComponent<MeshFilter>();
        var mr = g.GetComponent<MeshRenderer>(); if (!mr) mr = g.AddComponent<MeshRenderer>();
        mf.sharedMesh = mesh; mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return mr;
    }

    /// <summary>Billboard quads: centres + radii (metres). The shader expands them towards the camera.</summary>
    static UnityEngine.Mesh HaloMesh(List<Vector3> centres, List<float> radii)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector4>(); var tri = new List<int>();
        var b = new Bounds(centres[0], Vector3.zero);
        for (int i = 0; i < centres.Count; i++)
        {
            int n = v.Count;
            for (int k = 0; k < 4; k++) { v.Add(centres[i]); uv2.Add(new Vector4(radii[i], 0, 0, 0)); }
            uv.Add(new Vector2(-1, -1)); uv.Add(new Vector2(1, -1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(-1, 1));
            tri.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            b.Encapsulate(new Bounds(centres[i], Vector3.one * radii[i] * 2f));
        }
        var m = new UnityEngine.Mesh();
        m.SetVertices(v); m.SetUVs(0, uv); m.SetUVs(1, uv2); m.SetTriangles(tri, 0); m.bounds = b;
        return m;
    }

    /// <summary>Halo quads on each head's eyes + rune, and the two crowned heads (index 4, 5) scaled up.</summary>
    public static string Halos(float crownedScale = 3f, float eyeRadius = 1.9f, float runeRadius = 1.5f)
    {
        var c = C; var hs = c.headStates; var sb = new StringBuilder();
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/Temple", "V6");
        var mat = Mat("V6_EyeHalo", "Reliquary/Hub/EyeHalo");
        for (int i = 0; i < hs.heads.Length; i++)
        {
            var h = hs.heads[i]; if (h == null || !h.eyes) continue;
            var head = h.eyes.transform.parent;
            float scale = i >= 4 ? crownedScale : 2f;
            head.localScale = Vector3.one * scale;
            var em = h.eyes.GetComponent<MeshFilter>().sharedMesh;
            Vector3 l = Vector3.zero, r = Vector3.zero; int nl = 0, nr = 0;
            float cx = em.bounds.center.x;
            foreach (var p in em.vertices) { if (p.x < cx) { l += p; nl++; } else { r += p; nr++; } }
            var centres = new List<Vector3>(); var radii = new List<float>();
            float k = scale / 2f;
            if (nl > 0) { centres.Add(l / nl); radii.Add(eyeRadius * k); }
            if (nr > 0) { centres.Add(r / nr); radii.Add(eyeRadius * k); }
            if (h.rune) { centres.Add(h.eyes.transform.InverseTransformPoint(h.rune.bounds.center)); radii.Add(runeRadius * k); }
            // radii are world metres in the shader; bounds are local (head scale) -> shrink the bound extents accordingly
            var mesh = Save(HaloMesh(centres, radii), "V6_Halo_" + i);
            var g = Child(h.eyes.transform, "V6_Halo");
            h.halo = Rend(g, mesh, mat);
            sb.AppendLine("head " + i + " " + head.name + " scale " + scale.ToString("0.#", IC) + " halo quads " + centres.Count);
        }
        EditorUtility.SetDirty(hs);
        AssetDatabase.SaveAssets();
        c.SetState(c.T, c.IdleSeconds);
        return sb.ToString();
    }

    static void Quad(List<Vector3> v, List<Vector2> uv, List<int> tri, Vector3 a, Vector3 b, Vector3 c2, Vector3 d, float u0, float u1, float v0, float v1)
    {
        int n = v.Count; v.Add(a); v.Add(b); v.Add(c2); v.Add(d);
        uv.Add(new Vector2(u0, v0)); uv.Add(new Vector2(u1, v0)); uv.Add(new Vector2(u1, v1)); uv.Add(new Vector2(u0, v1));
        tri.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
    }

    /// <summary>Crossed cards along +z (0..1), given half width.</summary>
    static UnityEngine.Mesh CardMesh(float half, int planes)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int i = 0; i < planes; i++)
        {
            float a = Mathf.PI * i / planes; var side = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * half;
            Quad(v, uv, tri, -side, side, side + Vector3.forward, -side + Vector3.forward, 0f, 1f, 0f, 1f);
        }
        var m = new UnityEngine.Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds();
        return m;
    }

    /// <summary>Unit ring in xz: a flat annulus plus an upright band, uv.x across the band.</summary>
    static UnityEngine.Mesh CrownMesh(int seg, float flatHalf, float bandHalf)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int i = 0; i < seg; i++)
        {
            float a0 = 2f * Mathf.PI * i / seg, a1 = 2f * Mathf.PI * (i + 1) / seg;
            var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            Quad(v, uv, tri, d0 * (1f - flatHalf), d0 * (1f + flatHalf), d1 * (1f + flatHalf), d1 * (1f - flatHalf), 0f, 1f, 0.5f, 0.5f);
            Quad(v, uv, tri, d0 - Vector3.up * bandHalf, d0 + Vector3.up * bandHalf, d1 + Vector3.up * bandHalf, d1 - Vector3.up * bandHalf, 0f, 1f, 0.5f, 0.5f);
        }
        var m = new UnityEngine.Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds();
        return m;
    }

    /// <summary>Build the finale objects under the P6 root and wire TempleFinale.</summary>
    public static string Finale(float beamBase = 94.6f, float beamTop = 270f)
    {
        var c = C; var sb = new StringBuilder();
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/Temple", "V6");
        var root = Child(c.transform, "V6_Finale");
        var fin = root.GetComponent<TempleFinale>(); if (!fin) fin = root.AddComponent<TempleFinale>();
        fin.controller = c; fin.headStates = c.headStates;
        Vector3 ring = TempleAwakeningP6Build.RingCentre;
        fin.focus = new Vector3(0f, ring.y, 33f);

        var ribbonMat = Mat("V6_FinaleRibbon", "Reliquary/Hub/FinaleBeam"); ribbonMat.SetFloat("_EndFade", 1f); ribbonMat.SetFloat("_Core", 0.55f);
        var skyMat = Mat("V6_FinaleSky", "Reliquary/Hub/FinaleBeam"); skyMat.SetFloat("_EndFade", 1f); skyMat.SetFloat("_Core", 0.8f);
        var crownMat = Mat("V6_FinaleCrown", "Reliquary/Hub/FinaleBeam"); crownMat.SetFloat("_EndFade", 0f); crownMat.SetFloat("_Core", 0.7f);
        var focusMat = Mat("V6_FinaleFocus", "Reliquary/Hub/EyeHalo"); focusMat.SetFloat("_Strength", 1.3f); focusMat.SetFloat("_Pull", 0f);
        foreach (var m in new[] { ribbonMat, skyMat, crownMat, focusMat }) { m.SetFloat("_Alpha", 0f); m.SetFloat("_Glow", 0f); EditorUtility.SetDirty(m); }

        var ribbonMesh = Save(CardMesh(0.8f, 2), "V6_Ribbon");
        var skyMesh = Save(CardMesh(3.2f, 3), "V6_SkyBeam");
        var crownMesh = Save(CrownMesh(96, 0.05f, 1.6f), "V6_Crown");
        var focusMesh = Save(HaloMesh(new List<Vector3> { Vector3.zero }, new List<float> { 11f }), "V6_Focus");

        int n = c.headStates.heads.Length;
        fin.ribbons = new Transform[n]; fin.ribbonRenderers = new Renderer[n];
        for (int i = 0; i < n; i++)
        {
            var g = Child(root.transform, "Ribbon_" + i);
            fin.ribbons[i] = g.transform; fin.ribbonRenderers[i] = Rend(g, ribbonMesh, ribbonMat);
        }
        var sky = Child(root.transform, "SkyBeam");
        sky.transform.localPosition = new Vector3(0f, beamBase, 33f);
        sky.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
        sky.transform.localScale = new Vector3(1f, 1f, beamTop - beamBase);
        fin.skyBeam = Rend(sky, skyMesh, skyMat);
        var focus = Child(root.transform, "Focus");
        focus.transform.localPosition = fin.focus;
        fin.focusGlow = Rend(focus, focusMesh, focusMat);
        var crown = Child(root.transform, "Crown");
        crown.transform.localPosition = new Vector3(0f, ring.y, ring.z);
        fin.crown = Rend(crown, crownMesh, crownMat); fin.crownTransform = crown.transform; fin.crownRadius = 29f;

        c.finale = fin;
        EditorUtility.SetDirty(fin); EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
        fin.SetState(0f, 0f);
        sb.AppendLine("finale built: " + n + " ribbons, focus " + fin.focus.ToString("0.0", IC) + ", crown r " + fin.crownRadius.ToString("0.#", IC));
        return sb.ToString();
    }

    /// <summary>Finale test: runs the real Step loop with k heads lit (manual glow 1) and reports the finale clock.</summary>
    public static string FinaleGateTest()
    {
        var c = C; var hs = c.headStates; var fin = c.finale; var sb = new StringBuilder();
        float t0 = c.T, i0 = c.IdleSeconds; bool aw = c.Awakened;
        try
        {
            for (int k = 0; k <= 6; k++)
            {
                fin.SetState(0f, 0f);
                for (int i = 0; i < 6; i++) { hs.heads[i].useManual = true; hs.heads[i].manualGlow = i < k ? 1f : 0f; }
                c.SetState(1f, 5f);
                for (int s = 0; s < 400; s++) fin.Step(0.05f);
                sb.AppendLine(k + "/6 lit, temple awake: finale " + fin.Seconds.ToString("0.00", IC) + " s, complete " + fin.Complete);
            }
            // all six lit but the temple not fully awake
            fin.SetState(0f, 0f); c.SetState(0.9f, 0f);
            for (int s = 0; s < 400; s++) fin.Step(0.05f);
            sb.AppendLine("6/6 lit, temple at T 0.9: finale " + fin.Seconds.ToString("0.00", IC) + " s");
            // one head goes dark again -> reverses to 0
            c.SetState(1f, 5f); fin.SetState(12f, 12f); hs.heads[3].manualGlow = 0f;
            int back = 0; for (; back < 1000 && fin.Seconds > 0f; back++) fin.Step(0.05f);
            sb.AppendLine("head 3 dark from complete: back to " + fin.Seconds.ToString("0.00", IC) + " in " + back + " steps (2x)");
            // levelProgress path (no manual): real eased amounts
            for (int i = 0; i < 6; i++) { hs.heads[i].useManual = false; hs.heads[i].manualGlow = 0f; }
            var saved = (bool[])hs.levelProgress.Clone();
            for (int i = 0; i < 6; i++) hs.levelProgress[i] = i != 5;
            for (int s = 0; s < 200; s++) { hs.Advance(0.05f); fin.Step(0.05f); }
            sb.AppendLine("levelProgress 5/6: finale " + fin.Seconds.ToString("0.00", IC));
            hs.levelProgress[5] = true;
            for (int s = 0; s < 400; s++) { hs.Advance(0.05f); fin.Step(0.05f); }
            sb.AppendLine("levelProgress 6/6: finale " + fin.Seconds.ToString("0.00", IC) + ", complete " + fin.Complete);
            for (int i = 0; i < 6; i++) hs.levelProgress[i] = saved[i];
            for (int s = 0; s < 400; s++) { hs.Advance(0.05f); fin.Step(0.05f); }
            sb.AppendLine("levelProgress restored: finale " + fin.Seconds.ToString("0.00", IC));
        }
        finally
        {
            foreach (var h in hs.heads) { h.useManual = false; h.manualGlow = 0f; }
            fin.SetState(0f, 0f); c.SetState(0f, 0f); c.SetAwakened(aw); c.SetState(t0, i0);
        }
        return sb.ToString();
    }
}
#endif
