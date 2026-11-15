using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

/// V8-04: the cave flow must visibly clear the sill and continue inward (reference_05).
/// Cause (measured, reports/V8/cave/lip_ground_triangles.txt): one 6 m terrain quad between x 255.33 and 261.39 is a saddle whose diagonal
/// B(261.39,49.57,241.62)-D(255.33,50.85,226.84) forms a ridge 0.4-1.3 m ABOVE the water, straight across the channel between its two low
/// corners A(255.33,43.11,234.91) and C(261.39,42.86,229.95). That ridge was also the only thing that stopped the player.
/// Build: (1) copy the ground mesh and flip that one diagonal to A-C (no vertex moves, same four boundary edges, so no hole and no change
/// to the mountain around it); render mesh and collider both use the copy. (2) an invisible wall on the old ridge line keeps the short
/// non-explorable limit. (3) the cave flow is rebuilt along the valley that is now open, bank to bank, descending into the dark.
/// Revert: ground MeshFilter + MeshCollider -> Art/Hub/Temple/V3/Ground_OutsideRoyalHall.asset, V7_CaveFlow mesh -> Art/Hub/Water/V7/CaveFlow.asset,
/// delete V8_CaveBlocker. Sources are never written.
/// Shots(prefix) renders the fixed review cameras under ArtStyle_EtherealGlow; nothing in the scene is changed by it.
public static class WaterCaveV8
{
    const string Reports = "Docs/Hub/Overnight/reports/V8/cave/";
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    const string SourceGround = "Assets/_Game/Art/Hub/Temple/V3/Ground_OutsideRoyalHall.asset", GroundV8 = "Assets/_Game/Art/Hub/Temple/V8/Ground_CaveLipV8.asset";
    const string SourceFlow = "Assets/_Game/Art/Hub/Water/V7/CaveFlow.asset", FlowV8 = "Assets/_Game/Art/Hub/Water/V8/CaveFlowV8.asset";
    const int TriB = 7539, TriA = 7540;                       // the two triangles of the saddle quad
    const int VB = 12801, VC = 12802, VD = 12803, VA = 12804;   // B,D = ridge ends, A,C = low corners
    const float Step = .5f, Tuck = .35f, MaxHalf = 8f, Slope = .15f;
    // centre line of the flow: starts on the old ribbon, then follows the valley A -> C -> onward
    static readonly Vector2[] Path = { new Vector2(248, 236.2f), new Vector2(252, 235.4f), new Vector2(255.3f, 234.6f), new Vector2(258.4f, 232.6f), new Vector2(261.4f, 230.8f), new Vector2(267.5f, 228.8f), new Vector2(272.5f, 227.6f) };   // ends before x 273, where the left bank falls away into a side hollow

    // name, camera position, look-at, field of view
    static readonly (string name, Vector3 pos, Vector3 look, float fov)[] Cams =
    {
        ("entry", new Vector3(246, 52.2f, 236.6f), new Vector3(266, 47.6f, 236.3f), 60),
        ("arch", new Vector3(256, 50.3f, 236.3f), new Vector3(268, 47.4f, 236.4f), 60),
        ("above", new Vector3(266, 70, 236.5f), new Vector3(266, 47, 236.6f), 50),
        ("back", new Vector3(276, 52, 237), new Vector3(262, 47.5f, 236.3f), 60),
    };

    static void Folder(string parent, string name) { if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name); }

    static UnityEngine.Mesh SaveMesh(UnityEngine.Mesh built, string path)
    {
        var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (!asset) { AssetDatabase.CreateAsset(built, path); return built; }
        // through the Mesh API so the GPU copy is refreshed too (CopySerialized would keep the old one on screen)
        asset.Clear(); asset.indexFormat = built.indexFormat; asset.SetVertices(built.vertices); asset.SetNormals(built.normals); asset.SetTangents(built.tangents);
        asset.SetColors(built.colors); var uv = new List<Vector2>(); for (int c = 0; c < 4; c++) { built.GetUVs(c, uv); if (uv.Count > 0) asset.SetUVs(c, uv); }
        asset.subMeshCount = built.subMeshCount; for (int i = 0; i < built.subMeshCount; i++) asset.SetTriangles(built.GetTriangles(i), i);
        asset.RecalculateBounds(); EditorUtility.SetDirty(asset); Object.DestroyImmediate(built); return asset;
    }

    static bool Floor(Collider ground, float x, float z, float from, out float y)
    {
        bool hit = ground.Raycast(new Ray(new Vector3(x, from, z), Vector3.down), out var h, 40); y = hit ? h.point.y : float.NaN; return hit;
    }

    static List<Vector2> Centre()
    {
        var pts = new List<Vector2>();
        for (int i = 0; i < Path.Length - 1; i++) { float len = Vector2.Distance(Path[i], Path[i + 1]); int n = Mathf.CeilToInt(len / .1f); for (int k = 0; k < n; k++) pts.Add(Vector2.Lerp(Path[i], Path[i + 1], k / (float)n)); }
        pts.Add(Path[Path.Length - 1]);
        for (int pass = 0; pass < 200; pass++) for (int i = 1; i < pts.Count - 1; i++) pts[i] = (pts[i - 1] + pts[i] * 2 + pts[i + 1]) / 4;   // round the corners
        var result = new List<Vector2> { pts[0] }; float acc = 0;
        for (int i = 1; i < pts.Count; i++) { acc += Vector2.Distance(pts[i - 1], pts[i]); if (acc >= Step) { result.Add(pts[i]); acc = 0; } }
        return result;
    }

    public static string Build()
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Stop Play first");
        var log = new System.Text.StringBuilder();
        var groundGo = GameObject.Find("ground"); var gFilter = groundGo.GetComponent<MeshFilter>(); var gCollider = groundGo.GetComponent<MeshCollider>();
        var source = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(SourceGround); if (!source) throw new System.Exception("Missing " + SourceGround);
        var copy = Object.Instantiate(source); var tri = copy.triangles; var gv = copy.vertices; var gn = copy.normals;
        int[] expect = { VB, VC, VD, VB, VD, VA };
        for (int i = 0; i < 6; i++) if (tri[TriB * 3 + i] != expect[i]) throw new System.Exception("Source quad is not the expected one");
        // quad cycle B,C,D,A: diagonal B-D (ridge) -> A-C (valley)
        tri[TriB * 3] = VC; tri[TriB * 3 + 1] = VD; tri[TriB * 3 + 2] = VA; tri[TriA * 3] = VB; tri[TriA * 3 + 1] = VC; tri[TriA * 3 + 2] = VA;
        Vector3 n1 = Vector3.Cross(gv[VD] - gv[VC], gv[VA] - gv[VC]).normalized, n2 = Vector3.Cross(gv[VC] - gv[VB], gv[VA] - gv[VB]).normalized;
        if (Vector3.Dot(n1, gn[VD]) < 0 || Vector3.Dot(n2, gn[VB]) < 0) throw new System.Exception("Flipped triangles face the wrong way");
        gn[VD] = n1; gn[VB] = n2; gn[VA] = gn[VC] = (n1 + n2).normalized;
        copy.triangles = tri; copy.normals = gn; copy.name = "Ground_CaveLipV8";
        Folder("Assets/_Game/Art/Hub/Temple", "V8"); var groundMesh = SaveMesh(copy, GroundV8);
        gFilter.sharedMesh = groundMesh; gCollider.sharedMesh = null; gCollider.sharedMesh = groundMesh; Physics.SyncTransforms();
        EditorUtility.SetDirty(gFilter); EditorUtility.SetDirty(gCollider);
        var t = groundGo.transform; Vector3 A = t.TransformPoint(gv[VA]), B = t.TransformPoint(gv[VB]), C = t.TransformPoint(gv[VC]), D = t.TransformPoint(gv[VD]);
        log.AppendLine("Ground copy " + GroundV8 + ": triangles " + TriB + "/" + TriA + " re-diagonalised from ridge B" + B.ToString("F2", CI) + "-D" + D.ToString("F2", CI) + " to valley A" + A.ToString("F2", CI) + "-C" + C.ToString("F2", CI) + "; 0 vertices moved.");

        // invisible wall on the old ridge line: the short non-explorable limit
        var flowTr = GameObject.Find("V7_CaveFlow").transform; var parent = flowTr.parent;
        var wallTr = parent.Find("V8_CaveBlocker"); if (!wallTr) { wallTr = new GameObject("V8_CaveBlocker").transform; wallTr.SetParent(parent, false); }
        Vector3 d = B - D; d.y = 0; float length = d.magnitude + 8; Vector3 mid = (B + D) / 2;
        wallTr.SetPositionAndRotation(new Vector3(mid.x, 52, mid.z), Quaternion.LookRotation(d.normalized, Vector3.up)); wallTr.localScale = Vector3.one;
        var box = wallTr.GetComponent<BoxCollider>(); if (!box) box = wallTr.gameObject.AddComponent<BoxCollider>(); box.isTrigger = false; box.center = Vector3.zero; box.size = new Vector3(.8f, 30, length);
        wallTr.gameObject.layer = groundGo.layer; wallTr.gameObject.isStatic = true; EditorUtility.SetDirty(wallTr.gameObject); Physics.SyncTransforms();
        log.AppendLine("V8_CaveBlocker box .8 x 30 x " + length.ToString("F1", CI) + " m on the old ridge line, y 37-67, layer " + LayerMask.LayerToName(groundGo.layer) + ".");

        // flow ribbon
        var river = GameObject.Find("RiverSurface").GetComponent<SurfaceWaterVolume>(); var centre = Centre(); int n = centre.Count; float total = (n - 1) * Step;
        var vertices = new List<Vector3>(); var uvs = new List<Vector2>(); var colors = new List<Color>(); var triangles = new List<int>(); float last = 50.04f; int open = 0;
        for (int i = 0; i < n; i++)
        {
            Vector2 c = centre[i], dir = (centre[Mathf.Min(i + 1, n - 1)] - centre[Mathf.Max(i - 1, 0)]).normalized, across = new Vector2(-dir.y, dir.x); float dist = i * Step;
            if (river.Sample(new Vector3(c.x, 0, c.y), out float h)) last = Mathf.Min(last, h); else last -= Slope * Step;
            float y = last + .012f; float alpha = Mathf.SmoothStep(0, 1, dist / 3) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(total - 5, total, dist)));
            for (int side = -1; side <= 1; side += 2)
            {
                float reach = MaxHalf; bool found = false;
                for (float r = .1f; r <= MaxHalf; r += .1f) { var q = c + across * side * r; if (!Floor(gCollider, q.x, q.y, y + 2.5f, out float g) || g >= y - .02f) { reach = r + Tuck; found = true; break; } }
                if (!found) open++;
                var e = c + across * side * reach; float ey = y;
                if (Floor(gCollider, e.x, e.y, y + 2.5f, out float ge) && ge < y) ey = ge - .02f;   // bank dips again behind the contact: tuck the edge down with it
                vertices.Add(new Vector3(e.x, ey, e.y)); uvs.Add(new Vector2(side * .5f + .5f, -dist * .12f)); colors.Add(new Color(.8f, 0, .5f, alpha));
            }
            if (i > 0) { int a = (i - 1) * 2; triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
        }
        var mesh = new UnityEngine.Mesh { name = "CaveFlowV8" }; mesh.SetVertices(vertices); mesh.SetUVs(0, uvs); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        if (mesh.normals[0].y < 0) { for (int i = 0; i < triangles.Count; i += 3) { int tmp = triangles[i + 1]; triangles[i + 1] = triangles[i + 2]; triangles[i + 2] = tmp; } mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); }
        mesh.RecalculateTangents(); mesh.RecalculateBounds();
        Folder("Assets/_Game/Art/Hub/Water", "V8"); mesh = SaveMesh(mesh, FlowV8);
        var filter = flowTr.GetComponent<MeshFilter>(); filter.sharedMesh = mesh; EditorUtility.SetDirty(filter);
        var water = flowTr.GetComponent<SurfaceWaterVolume>(); water.surface = filter; water.Rebuild(); EditorUtility.SetDirty(water);
        log.AppendLine("Cave flow " + FlowV8 + ": " + n + " sections, " + total.ToString("F1", CI) + " m along the valley, surface " + vertices[0].y.ToString("F2", CI) + " -> " + vertices[vertices.Count - 1].y.ToString("F2", CI)
            + ", both edges tucked " + Tuck.ToString("F2", CI) + " m into the banks; sides whose bank was not found within " + MaxHalf + " m: " + open + ". Source " + SourceFlow + " untouched.");
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(groundGo.scene); AssetDatabase.SaveAssets();
        Directory.CreateDirectory(Reports); File.WriteAllText(Reports + "cave_build.txt", log.ToString()); return log.ToString();
    }

    public static string Check()
    {
        var log = new System.Text.StringBuilder(); int checks = 0;
        var groundGo = GameObject.Find("ground"); var gCollider = groundGo.GetComponent<MeshCollider>(); var now = groundGo.GetComponent<MeshFilter>().sharedMesh;
        if (AssetDatabase.GetAssetPath(now) != GroundV8 || gCollider.sharedMesh != now) throw new System.Exception("Ground render/collider mesh is not the V8 copy");
        var source = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(SourceGround); Vector3[] a = source.vertices, b = now.vertices; int[] ta = source.triangles, tb = now.triangles;
        if (a.Length != b.Length || ta.Length != tb.Length) throw new System.Exception("Ground topology size changed");
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) throw new System.Exception("Ground vertex moved " + i);
        int changed = 0;
        for (int i = 0; i < ta.Length; i += 3) if (ta[i] != tb[i] || ta[i + 1] != tb[i + 1] || ta[i + 2] != tb[i + 2]) { changed++; if (i / 3 != TriA && i / 3 != TriB) throw new System.Exception("Unexpected ground triangle changed " + i / 3); }
        if (changed != 2) throw new System.Exception("Expected 2 changed triangles, got " + changed); checks += a.Length + ta.Length / 3;
        log.AppendLine("ground: " + a.Length + " vertex positions identical, " + (ta.Length / 3 - 2) + " triangles identical, 2 re-diagonalised");

        var flow = GameObject.Find("V7_CaveFlow"); var mesh = flow.GetComponent<MeshFilter>().sharedMesh; if (AssetDatabase.GetAssetPath(mesh) != FlowV8) throw new System.Exception("Cave flow mesh is not V8");
        var v = mesh.vertices; var nrm = mesh.normals; int n = v.Length / 2; float minDepth = float.PositiveInfinity, worstEdge = float.NegativeInfinity; int covered = 0;
        for (int i = 0; i < n; i++)
        {
            Vector3 l = v[i * 2], r = v[i * 2 + 1], c = (l + r) / 2;
            if (i > 0 && Mathf.Max(l.y, r.y) > Mathf.Max(v[i * 2 - 2].y, v[i * 2 - 1].y) + 1e-4f) throw new System.Exception("Flow rises at section " + i);
            if (nrm[i * 2].y < .9f || nrm[i * 2 + 1].y < .9f) throw new System.Exception("Flow normal not upward at " + i);
            // no dry sill: on the whole cross-section the ground stays below the surface except in the tucked ends
            for (int k = 1; k < 20; k++)
            {
                var p = Vector3.Lerp(l, r, k / 20f); if (!Floor(gCollider, p.x, p.z, p.y + 2.5f, out float g)) continue;
                float inset = Mathf.Min(k, 20 - k) / 20f * Vector3.Distance(l, r);
                if (inset > Tuck + .15f && g > p.y) throw new System.Exception("Dry ground through the flow at section " + i + " " + p.ToString("F2", CI) + " by " + (g - p.y).ToString("F2", CI));
                if (k == 10) minDepth = Mathf.Min(minDepth, p.y - g); checks++;
            }
            foreach (var e in new[] { l, r })
            {
                if (Floor(gCollider, e.x, e.z, e.y + 2.5f, out float g)) { worstEdge = Mathf.Max(worstEdge, e.y - g); if (e.y - g > .05f) throw new System.Exception("Flow edge floats at section " + i + " by " + (e.y - g).ToString("F2", CI)); }
                checks++;
            }
            if (SurfaceWaterVolume.Find(new Vector3(c.x, 0, c.z), out float h) && Mathf.Abs(h - c.y) < .2f) covered++;
        }
        if (covered < n - 1) throw new System.Exception("Water sampler covers only " + covered + " of " + n + " sections"); checks += n;
        log.AppendLine("flow: " + n + " sections never rise, normals up, no ground above the surface inside the banks, shallowest centre depth " + minDepth.ToString("F2", CI) + " m, highest edge over ground " + worstEdge.ToString("F2", CI) + " m, sampler height matches on " + covered + "/" + n);

        // player limit: capsules pushed downstream from the river must stop at the wall, at every height and across the channel
        var wall = GameObject.Find("V8_CaveBlocker").GetComponent<BoxCollider>(); Vector3 normal = wall.transform.right; if (normal.x < 0) normal = -normal; int casts = 0; float furthest = float.NegativeInfinity;
        for (float y = 44; y <= 60; y += 1f)
            for (float z = 228; z <= 242; z += 1f)
                foreach (float yaw in new[] { -35f, -15f, 0f, 15f, 35f })
                {
                    var from = new Vector3(251, y, z); if (!Floor(gCollider, 251, z, 62, out float startFloor) || y < startFloor + .35f) continue;   // starts inside the terrain are not player positions
                    if (Physics.CheckCapsule(from, from + Vector3.up * 1.2f, .3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var dir = Quaternion.Euler(0, yaw, 0) * Vector3.right; casts++;
                    if (!Physics.CapsuleCast(from, from + Vector3.up * 1.2f, .3f, dir, out var hit, 40, ~0, QueryTriggerInteraction.Ignore)) throw new System.Exception("Capsule escaped from " + from.ToString("F1", CI) + " yaw " + yaw);
                    float beyond = Vector3.Dot(from + dir * hit.distance - wall.transform.position, normal); furthest = Mathf.Max(furthest, beyond);
                    if (beyond > 0) throw new System.Exception("Capsule passed the limit from " + from.ToString("F1", CI) + " yaw " + yaw + " by " + beyond.ToString("F2", CI));
                }
        if (casts < 200) throw new System.Exception("Too few capsule casts " + casts); checks += casts;
        log.AppendLine("limit: " + casts + " player capsule casts (heights 44-60, z 228-242, 5 headings) all stop before the wall plane; closest approach " + furthest.ToString("F2", CI) + " m");
        if (UnderwaterEffectV7.DepthAt(new Vector3(-200, 120, 100)) != 0) throw new System.Exception("Dry volume leak"); checks++;
        if (!SurfaceWaterVolume.Find(new Vector3(80, 0, 237), out float riverH) || Mathf.Abs(riverH - 58.672f) > .002f) throw new System.Exception("River height changed"); checks++;
        log.AppendLine("PASS " + checks + " checks. Editor geometry/physics only: no Play swim, and the look needs the before/after renders.");
        File.WriteAllText(Reports + "cave_check.txt", log.ToString()); return log.ToString();
    }

    public static string Shots(string prefix)
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Stop Play first");
        Directory.CreateDirectory(Reports);
        var oldOutline = ScreenSpaceOutlineFeature.RuntimeOverride; var style = Object.FindAnyObjectByType<ArtStyleManager>();
        if (!style || !style.ActivePreset || style.ActivePreset.name != "ArtStyle_EtherealGlow") throw new System.Exception("Review preset is not ArtStyle_EtherealGlow");
        var p = style.ActivePreset; ScreenSpaceOutlineFeature.RuntimeOverride = new ScreenSpaceOutlineFeature.OutlineSettings
        { outlineColor = p.enableScreenOutline ? p.screenOutlineColor : Color.clear, outlineWidth = p.enableScreenOutline ? p.screenOutlineWidth : 0, depthThreshold = p.screenOutlineDepthThreshold, normalThreshold = p.screenOutlineNormalThreshold, depthMultiplier = p.screenOutlineDepthMultiplier };
        try
        {
            using (var sh = new TempleV6Video.Shooter(1280, 960))
                foreach (var c in Cams) File.WriteAllBytes(Reports + prefix + "_" + c.name + ".jpg", sh.Shot(c.pos, c.look, c.fov));
        }
        finally { ScreenSpaceOutlineFeature.RuntimeOverride = oldOutline; }
        return "Captured " + Cams.Length + " cave views as " + prefix + "_* under " + p.name;
    }

    /// Floor height under the roof: rays start just above the water so the mountain above the arch is skipped.
    public static string FloorGrid()
    {
        var ground = GameObject.Find("ground").GetComponent<Collider>();
        var sb = new System.Text.StringBuilder("ground height, rays down from y=51; rows x 250..278, cols z 230..243 step 1; last column = cave water height at z 236.2\n");
        for (float x = 250; x <= 278; x += 1f)
        {
            sb.Append(x.ToString("F0", CI) + ":");
            for (float z = 230; z <= 243; z += 1f) sb.Append(ground.Raycast(new Ray(new Vector3(x, 51, z), Vector3.down), out var h, 30) ? " " + h.point.y.ToString("F1", CI) : "  -- ");
            sb.AppendLine(SurfaceWaterVolume.Find(new Vector3(x, 50, 236.2f), out float w) ? "  w " + w.ToString("F2", CI) : "  w -");
        }
        Directory.CreateDirectory(Reports); File.WriteAllText(Reports + "floor_grid.txt", sb.ToString());
        return sb.ToString();
    }
}
