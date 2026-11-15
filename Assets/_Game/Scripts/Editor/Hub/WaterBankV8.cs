#if UNITY_EDITOR
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// V8-03: removes the pointed water tongue on the north-east bank at the waterfall foot and restores the fuller V6 river foam.
/// The tongue was the right edge of WaterSpline_new (mesh BankFitted_A7): sections 1584/1590 hovered 0.18-0.25 m over a flat
/// bank shelf and section 1596 had been pushed 0.8 m outward on its own. Build always starts from the untouched A7 mesh and the
/// untouched RiverV7 material, writes versioned copies under .../V8 and only touches those three sections.
/// Switch back: WaterSpline_new MeshFilter -> O1/A7/BankFitted_A7, RiverSurface material -> Art/Hub/Water/V7/RiverV7.
/// </summary>
public static class WaterBankV8
{
    const string SourceMesh = "Assets/_Game/Tools/Water/O1/A7/BankFitted_A7.asset";
    const string MeshFolder = "Assets/_Game/Tools/Water/O1/V8";
    const string OutMesh = MeshFolder + "/BankFitted_V8.asset";
    const string SourceMat = "Assets/_Game/Art/Hub/Water/V7/RiverV7.mat";
    const string MatFolder = "Assets/_Game/Art/Hub/Water/V8";
    const string OutMat = MatFolder + "/RiverV8.mat";
    const string Reports = "Docs/Hub/Overnight/reports/V8/bank/";
    static readonly int[] Sections = { 1584, 1590, 1596, 1602 };
    const float Bury = .06f, Inward = 2.5f;
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;

    static float Ground(Collider ground, Vector3 p)
    {
        return ground.Raycast(new Ray(new Vector3(p.x, 350, p.z), Vector3.down), out var hit, 500) ? hit.point.y : float.NaN;
    }
    static void Folder(string parent, string name) { if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name); }

    public static string Build()
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Stop Play first");
        var spline = GameObject.Find("WaterSpline_new").GetComponent<MeshFilter>();
        var river = GameObject.Find("RiverSurface").GetComponent<Renderer>();
        var ground = GameObject.Find("ground").GetComponent<Collider>();
        var source = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(SourceMesh);
        var copy = Object.Instantiate(source); var v = copy.vertices; var log = new StringBuilder();
        // Section layout (6 vertices): +1 left edge, +2 right edge, +3 right lip, +5 right wall bottom.
        // The tongue is the 0.5 m band of sections 1584-1602 lying over the crease between the steep fall bed and the flat bank shelf:
        // there is no bank at their right edge, so the sheet hovered 0.03-0.25 m over the shelf out to the mesh edge. Their right edge is
        // pulled Inward metres along the own cross-section, onto the line where the neighbouring sections already meet the ground, and tucked.
        foreach (int k in Sections)
        {
            Vector3 edge = v[k + 2], lipDelta = v[k + 3] - v[k + 2]; Vector3 across = edge - v[k + 1]; across.y = 0; across.Normalize();
            Vector3 target = edge - across * Inward;
            float g = Ground(ground, spline.transform.TransformPoint(target));
            float y = Mathf.Min(target.y, g - Bury);
            log.AppendLine("section " + k + " edge " + edge.ToString("F3", CI) + " -> " + new Vector3(target.x, y, target.z).ToString("F3", CI) + " ground " + g.ToString("F3", CI)
                + " (old edge was " + (edge.y - Ground(ground, edge)).ToString("F3", CI) + " m above ground)");
            v[k + 2] = new Vector3(target.x, y, target.z);
            var lip = target + lipDelta; float gl = Ground(ground, lip); v[k + 3] = new Vector3(lip.x, Mathf.Min(y, gl - Bury), lip.z);
            v[k + 5] = new Vector3(target.x, v[k + 5].y, target.z);
        }
        // Source normals/tangents are kept: the mesh is double-sided on shared vertices, so RecalculateNormals cancels them out (striped foam).
        copy.vertices = v; copy.RecalculateBounds();
        Folder("Assets/_Game/Tools/Water/O1", "V8"); Folder("Assets/_Game/Art/Hub/Water", "V8");
        var mesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(OutMesh);
        if (!mesh) { copy.name = "BankFitted_V8"; AssetDatabase.CreateAsset(copy, OutMesh); mesh = copy; }
        else
        {
            mesh.Clear(); mesh.indexFormat = copy.indexFormat; mesh.SetVertices(copy.vertices); mesh.SetNormals(copy.normals); mesh.SetTangents(copy.tangents);
            mesh.SetUVs(0, copy.uv); if (copy.uv2.Length > 0) mesh.SetUVs(1, copy.uv2); mesh.SetColors(copy.colors); mesh.subMeshCount = copy.subMeshCount;
            for (int s = 0; s < copy.subMeshCount; s++) mesh.SetTriangles(copy.GetTriangles(s), s);
            mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); Object.DestroyImmediate(copy);
        }
        spline.sharedMesh = mesh; EditorUtility.SetDirty(spline);

        var material = AssetDatabase.LoadAssetAtPath<Material>(OutMat);
        if (!material) { material = new Material(AssetDatabase.LoadAssetAtPath<Material>(SourceMat)); AssetDatabase.CreateAsset(material, OutMat); }
        // The fuller foam the user liked: exact values of Art/Hub/Temple/V6/V6_RiverSurface.mat (V7 had cut them to .65/.14/.35/.12).
        material.SetFloat("_FoamAmount", 2f); material.SetFloat("_FoamMax", .55f); material.SetFloat("_FoamWidth", .7f); material.SetFloat("_FoamInterior", .3f);
        EditorUtility.SetDirty(material); river.sharedMaterial = material; EditorUtility.SetDirty(river);
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(river.gameObject.scene);
        log.AppendLine("Mesh " + OutMesh + " (source " + SourceMesh + " untouched). River material " + OutMat + " foam 2/.55/.7/.3 = V6 values (source " + SourceMat + " untouched).");
        File.WriteAllText(Reports + "bank_build.txt", log.ToString()); return log.ToString();
    }

    public static string Check()
    {
        var log = new StringBuilder(); int checks = 0;
        var spline = GameObject.Find("WaterSpline_new").GetComponent<MeshFilter>(); var ground = GameObject.Find("ground").GetComponent<Collider>();
        var source = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(SourceMesh); var mesh = spline.sharedMesh;
        if (AssetDatabase.GetAssetPath(mesh) != OutMesh) throw new System.Exception("V8 mesh not assigned");
        var a = source.vertices; var b = mesh.vertices; if (a.Length != b.Length) throw new System.Exception("Vertex count changed");
        int moved = 0; for (int i = 0; i < a.Length; i++) if ((a[i] - b[i]).sqrMagnitude > 1e-10f)
            {
                moved++; bool allowed = false; foreach (int k in Sections) if (i == k + 2 || i == k + 3 || i == k + 5) allowed = true;
                if (!allowed) throw new System.Exception("Unexpected moved vertex " + i);
            }
        checks++; log.AppendLine("moved vertices " + moved + " of " + a.Length + ", all right edge/lip/wall of sections 1584-1602");
        float tilt = 0;
        for (int s = 0; s < source.subMeshCount; s++)
        {
            var ta = source.GetTriangles(s); var tb = mesh.GetTriangles(s); if (ta.Length != tb.Length) throw new System.Exception("Triangle count changed");
            for (int i = 0; i < ta.Length; i++) if (ta[i] != tb[i]) throw new System.Exception("Index changed");
            // No folded surface triangle: every top-facing source triangle must still face up.
            for (int i = 0; i < ta.Length; i += 3)
            {
                float before = Vector3.Cross(a[ta[i + 1]] - a[ta[i]], a[ta[i + 2]] - a[ta[i]]).normalized.y, after = Vector3.Cross(b[tb[i + 1]] - b[tb[i]], b[tb[i + 2]] - b[tb[i]]).normalized.y;
                if (Mathf.Abs(before) > .3f && before * after <= 0) throw new System.Exception("Folded triangle s" + s + " t" + i / 3);
                if (Mathf.Abs(before) > .3f) tilt = Mathf.Max(tilt, Mathf.Abs(before) - Mathf.Abs(after));
                checks++;
            }
        }
        log.AppendLine("triangle indices identical, no folded surface triangle; largest loss of upward normal on the thin cross-stream triangles " + tilt.ToString("F3", CI));
        // The whole right waterline from section 1566 to 1620 must now be tucked under the ground: 21 samples on every edge segment.
        int samples = 0; float worst = float.NegativeInfinity;
        for (int k = 1566; k <= 1614; k += 6)
            for (int i = 0; i <= 20; i++)
            {
                var p = Vector3.Lerp(b[k + 2], b[k + 8], i / 20f); float over = p.y - Ground(ground, spline.transform.TransformPoint(p)); worst = Mathf.Max(worst, over); samples++;
                if (over > 0f) throw new System.Exception("Right waterline above ground at section " + k + " sample " + i + " by " + over.ToString("F3", CI));
            }
        checks += samples;
        log.AppendLine(samples + " samples along the right waterline of sections 1566-1620, highest water-minus-ground " + worst.ToString("F3", CI) + " m (must be <= 0; the A7 source hovered up to +0.254)");
        // Swimming volume untouched: the river mesh asset and its sampler are the same objects as before this package.
        var river = GameObject.Find("RiverSurface"); var volume = river.GetComponent<SurfaceWaterVolume>();
        if (AssetDatabase.GetAssetPath(river.GetComponent<MeshFilter>().sharedMesh) != "Assets/_Game/Art/Hub/Water/V7/BankFittedRiver.asset") throw new System.Exception("River mesh changed");
        var regions = new[] { new Vector3(80, 0, 237), new Vector3(-30, 0, 375), new Vector3(252, 0, 235.5f) };   // the cave interior belongs to WaterCaveV8.Check since V8-04
        foreach (var region in regions)
        {
            if (!SurfaceWaterVolume.Find(region, out float h)) throw new System.Exception("No water at " + region);
            var p = region; p.y = h;
            foreach (float depth in new[] { -.4f, -.02f, .02f, .09f, .18f, .6f })
            {
                if (Mathf.Abs(UnderwaterEffectV7.DepthAt(p - Vector3.up * depth) - Mathf.Max(0, depth)) > .002f) throw new System.Exception("Camera depth mismatch at " + region + " " + depth);
                checks++;
            }
            log.AppendLine("water " + region.ToString("F1", CI) + " surface " + h.ToString("F3", CI) + ", six camera depths exact");
        }
        if (UnderwaterEffectV7.DepthAt(new Vector3(-200, 120, 100)) != 0) throw new System.Exception("Dry volume leak"); checks++;
        var m = river.GetComponent<Renderer>().sharedMaterial; var v6 = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Temple/V6/V6_RiverSurface.mat");
        foreach (string prop in new[] { "_FoamAmount", "_FoamMax", "_FoamWidth", "_FoamInterior", "_FoamNoise", "_FoamNoiseScale", "_Opacity", "_WaveSpeed" })
        {
            if (Mathf.Abs(m.GetFloat(prop) - v6.GetFloat(prop)) > 1e-5f) throw new System.Exception("Foam differs from V6: " + prop); checks++;
        }
        if (m.shader != v6.shader || m.GetColor("_FoamColor") != v6.GetColor("_FoamColor")) throw new System.Exception("Foam shader/colour differs from V6"); checks++;
        log.AppendLine("river material foam/opacity/wave values and shader identical to V6_RiverSurface.mat");
        log.AppendLine("PASS " + checks + " checks. Geometry/sampling only: the silhouette itself needs the before/after renders.");
        File.WriteAllText(Reports + "bank_check.txt", log.ToString()); return log.ToString();
    }

    /// <summary>Matched before/after renders under the game's active art preset, plus isolation of the after state.</summary>
    public static string Capture()
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Stop Play first");
        var splineFilter = GameObject.Find("WaterSpline_new").GetComponent<MeshFilter>(); var spline = splineFilter.GetComponent<Renderer>();
        var river = GameObject.Find("RiverSurface").GetComponent<Renderer>();
        var afterMesh = splineFilter.sharedMesh; var afterMat = river.sharedMaterial;
        var beforeMesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(SourceMesh); var beforeMat = AssetDatabase.LoadAssetAtPath<Material>(SourceMat);
        var oldOutline = ScreenSpaceOutlineFeature.RuntimeOverride; var style = Object.FindAnyObjectByType<ArtStyleManager>();
        if (!style || !style.ActivePreset || style.ActivePreset.name != "ArtStyle_EtherealGlow") throw new System.Exception("Review preset is not ArtStyle_EtherealGlow");
        var p = style.ActivePreset; ScreenSpaceOutlineFeature.RuntimeOverride = new ScreenSpaceOutlineFeature.OutlineSettings
        { outlineColor = p.enableScreenOutline ? p.screenOutlineColor : Color.clear, outlineWidth = p.enableScreenOutline ? p.screenOutlineWidth : 0, depthThreshold = p.screenOutlineDepthThreshold, normalThreshold = p.screenOutlineNormalThreshold, depthMultiplier = p.screenOutlineDepthMultiplier };
        bool dirty = river.gameObject.scene.isDirty;
        try
        {
            using (var sh = new TempleV6Video.Shooter(1280, 960))
            {
                foreach (bool before in new[] { true, false })
                {
                    splineFilter.sharedMesh = before ? beforeMesh : afterMesh; river.sharedMaterial = before ? beforeMat : afterMat; string label = before ? "before" : "after";
                    File.WriteAllBytes(Reports + label + "_top.jpg", sh.Shot(new Vector3(-27, 100, 384.5f), new Vector3(-27, 58, 386), 40));
                    File.WriteAllBytes(Reports + label + "_top_wide.jpg", sh.Shot(new Vector3(-30, 150, 368), new Vector3(-30, 55, 370), 50));
                    File.WriteAllBytes(Reports + label + "_oblique.jpg", sh.Shot(new Vector3(-17, 70, 376), new Vector3(-27.5f, 60.6f, 386), 45));
                    File.WriteAllBytes(Reports + label + "_player.jpg", sh.Shot(new Vector3(-21.5f, 61.9f, 388.5f), new Vector3(-28, 60.8f, 385.5f), 60));
                    File.WriteAllBytes(Reports + label + "_river_foam.jpg", sh.Shot(new Vector3(20, 75, 345), new Vector3(8, 57, 356), 50));
                }
                spline.forceRenderingOff = true; File.WriteAllBytes(Reports + "after_iso_river_only.jpg", sh.Shot(new Vector3(-27, 100, 384.5f), new Vector3(-27, 58, 386), 40)); spline.forceRenderingOff = false;
                river.forceRenderingOff = true; File.WriteAllBytes(Reports + "after_iso_fall_only.jpg", sh.Shot(new Vector3(-27, 100, 384.5f), new Vector3(-27, 58, 386), 40)); river.forceRenderingOff = false;
            }
        }
        finally
        {
            splineFilter.sharedMesh = afterMesh; river.sharedMaterial = afterMat; spline.forceRenderingOff = false; river.forceRenderingOff = false; ScreenSpaceOutlineFeature.RuntimeOverride = oldOutline;
        }
        return "Captured before/after top, wide, oblique, player-height and river-foam views under " + p.name + "; scene dirty before=" + dirty + " after=" + river.gameObject.scene.isDirty;
    }
}
#endif
