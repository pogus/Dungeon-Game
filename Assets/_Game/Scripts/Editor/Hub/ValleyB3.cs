// Phase B3: grouped jungle (clusters with gaps, zone-specific species), cliff-foot rocks, and a draped forest-floor paint mesh.
// Driven by GPT critique (2026-11-02): groups of 5-11 trees, anchors, bamboo groves, litter/soil/earth/damp surfaces, rock deposits.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;

public static partial class ValleyBuilder
{
    static readonly List<Vector3> vegTrunks = new List<Vector3>();                // x, z, trunk radius (this build)
    static float Nz(float x, float z, float sc, float off) { return Mathf.PerlinNoise(x / sc + off, z / sc + off * 1.7f); }
    static float ClusterN(float x, float z) { return 0.65f * Nz(x, z, 24f, 11.3f) + 0.35f * Nz(x, z, 9f, 3.1f); }
    static float ClusterGain(float n) { float t = Mathf.Clamp01((n - 0.34f) / 0.28f); t = t * t * (3 - 2 * t); return 0.10f + 1.75f * t; }
    static float Sm(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    public static float PMul = 1.4f, UMul = 0.42f;

    static bool BuildVegetationB3()
    {
        vegTrunks.Clear();
        var palm = new[] { MakeSp("palm2", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile2.prefab", 0.8f, 1.25f, true, 4), MakeSp("palm4", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile4.prefab", 0.8f, 1.25f, true, 4) };
        var banana = MakeSp("banana", "PolyArtVillage/Prefabs/PA_TreeSet2_Pile1.prefab", 0.55f, 0.95f, false);
        var broad = MakeSp("broad", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile3.prefab", 0.85f, 1.3f, true, 2);
        var fruit = MakeSp("fruit", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile5.prefab", 0.9f, 1.35f, true, 2);
        var bamb = new[] { MakeSp("bamb8", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile8.prefab", 0.85f, 1.3f, false), MakeSp("bamb9", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile9.prefab", 0.85f, 1.3f, false), MakeSp("bamb10", "PolyArtVillage/Prefabs/PA_TreeSet1_Pile10.prefab", 0.85f, 1.3f, false) };
        var huge = MakeSp("huge", "SyntyTemples/Prefabs/Environment/ST_Env_Tree_Huge_01.prefab", 0.9f, 1.3f, true, 1);
        var fern = new[] { MakeSp("fern1", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Fern_01.prefab", 1.1f, 2.0f, false, 6), MakeSp("fern2", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Fern_02.prefab", 1.1f, 2.0f, false, 6), MakeSp("fern3", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Fern_03.prefab", 1.1f, 2.0f, false, 6) };
        var bush = new[] { MakeSp("bush1", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Bush_01.prefab", 0.9f, 1.5f, false, 3), MakeSp("bush2", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Bush_02.prefab", 0.9f, 1.5f, false, 3), MakeSp("bush3", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Bush_03.prefab", 0.9f, 1.5f, false, 3), MakeSp("bushL", "SyntyMini/PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Bush_Large_01.prefab", 0.8f, 1.2f, false, 2) };
        var fernM = new[] { M("FernA", new Color(.17f, .44f, .14f), true), M("FernB", new Color(.24f, .52f, .17f), true), M("FernC", new Color(.12f, .36f, .16f), true) };
        var bushM = new[] { M("BushA", new Color(.11f, .34f, .14f), true), M("BushB", new Color(.16f, .40f, .15f), true) };
        foreach (var f in fern) if (f != null) f.mats = fernM;
        foreach (var b in bush) if (b != null) b.mats = bushM;
        if (palm[0] == null || banana == null || broad == null) { Log("vegetation prefabs missing - kept the blob canopy"); return false; }
        var g = Group("Vegetation", root); var groups = new Dictionary<string, Transform>(); int n = 0, nU = 0, nOuter = 0, nAnchor = 0;
        // zone species mix: palm / banana / broadleaf / fruit / bamboo / hero
        var mix = new Dictionary<string, float[]> {
            { "jungle-dense", new[] { 30f, 12f, 30f, 8f, 6f, 1f } }, { "outer", new[] { 36f, 14f, 26f, 6f, 5f, 1f } }, { "rock-slope", new[] { 38f, 14f, 24f, 6f, 4f, 1f } },
            { "jungle-open", new[] { 30f, 16f, 24f, 16f, 6f, 1f } }, { "settlement", new[] { 30f, 16f, 18f, 32f, 3f, 0f } }, { "garden", new[] { 24f, 14f, 26f, 28f, 6f, 2f } },
            { "clearing", new[] { 28f, 16f, 10f, 40f, 0f, 0f } }, { "temple", new[] { 28f, 10f, 30f, 10f, 4f, 3f } }, { "ruin", new[] { 26f, 10f, 34f, 14f, 6f, 3f } },
            { "water", new[] { 36f, 14f, 16f, 6f, 22f, 0f } } };
        var prob = new Dictionary<string, float> { { "jungle-dense", .80f }, { "jungle-open", .42f }, { "settlement", .15f }, { "garden", .33f }, { "temple", .14f }, { "ruin", .24f }, { "rock-slope", .62f }, { "clearing", .04f }, { "water", .28f }, { "outer", .62f } };
        // bamboo groves: 8 centres on jungle/water ground away from water and settlement
        var groves = new List<Vector2>(); int tries = 0;
        while (groves.Count < 8 && tries++ < 4000)
        {
            float gx = -40 + (float)rng.NextDouble() * 280f, gz = 190 + (float)rng.NextDouble() * 250f; int rr = RegionAt(gx, gz); string tt = rr >= 0 ? regType[rr] : "outer"; float ggy = GY(gx, gz);
            if (float.IsNaN(ggy) || ggy > 75f || (tt != "jungle-dense" && tt != "water" && tt != "jungle-open" && tt != "ruin")) continue;
            if (Excluded(gx, gz, tt, 6f)) continue; bool far = true; foreach (var q in groves) if ((q - new Vector2(gx, gz)).magnitude < 40f) far = false; if (far) groves.Add(new Vector2(gx, gz));
        }
        float x0 = -75, z0 = 160, step = 4.6f;
        for (float z = z0; z <= 485; z += step) for (float x = x0; x <= 280; x += step)
        {
            float jx = x + (float)(rng.NextDouble() - .5) * 4.5f, jz = z + (float)(rng.NextDouble() - .5) * 4.5f;
            int r = RegionAt(jx, jz); float gy = GY(jx, jz); if (float.IsNaN(gy)) continue;
            string t = r >= 0 ? regType[r] : "outer";
            if (r < 0) { if (gy > 165f || gy < 52f) continue; }
            float cn = ClusterN(jx, jz); float pr = prob[t] * (t == "clearing" || t == "settlement" ? 1f : ClusterGain(cn)) * PMul; if (gy > 90f) pr *= Mathf.Clamp(1f - (gy - 90f) / 110f, 0.25f, 1f);
            if (rng.NextDouble() > pr) continue;
            float sl = 0; foreach (var o in new[] { new Vector2(3, 0), new Vector2(0, 3) }) { float y2 = GY(jx + o.x, jz + o.y); if (!float.IsNaN(y2)) sl = Mathf.Max(sl, Mathf.Atan2(Mathf.Abs(y2 - gy), 3f) * Mathf.Rad2Deg); }
            if (sl > ((t == "outer" || t == "rock-slope") ? 62f : 50f)) continue;   // fewer trees clinging to steep faces
            if (Excluded(jx, jz, t)) continue;
            var w = mix[t]; float tot = 0; foreach (var q in w) tot += q; float pick = (float)rng.NextDouble() * tot; int k = 0; while (k < 5 && pick > w[k]) { pick -= w[k]; k++; }
            Sp sp = k == 0 ? PickOf(palm) : k == 1 ? banana : k == 2 ? broad : k == 3 ? (fruit ?? broad) : k == 4 ? PickOf(bamb) : (huge ?? broad);
            if (k == 4) { bool inGrove = false; foreach (var q in groves) if ((q - new Vector2(jx, jz)).magnitude < 9f) inGrove = true; if (!inGrove && rng.NextDouble() < 0.85) sp = broad; }
            else if (k != 4) { foreach (var q in groves) if ((q - new Vector2(jx, jz)).magnitude < 7f && rng.NextDouble() < 0.7) { sp = PickOf(bamb); break; } }
            if (sp == null) sp = PickOf(palm);
            if (sp.key == "huge") { int heroes = 0; foreach (var tq in vegTrunks) if (tq.z > 2f) heroes++; if (heroes >= 12) sp = broad; }
            float trr = sp.key == "huge" ? 2.2f : sp.key == "broad" ? 1.3f : sp.key.StartsWith("bamb") ? 1.1f : 0.9f; bool clash = false;
            foreach (var tq in vegTrunks) { float dxq = tq.x - jx, dzq = tq.y - jz; float mn = tq.z + trr + 0.6f; if (dxq * dxq + dzq * dzq < mn * mn) { clash = true; break; } }
            if (clash) continue; vegTrunks.Add(new Vector3(jx, jz, trr));
            float mul = 0.9f + 0.2f * (float)rng.NextDouble(); bool anchor = cn > 0.58f && sp.key != "banana" && !sp.key.StartsWith("bamb") && rng.NextDouble() < 0.16; if (anchor) { mul = 1.3f + 0.12f * (float)rng.NextDouble(); nAnchor++; }
            string gid = r >= 0 ? regId[r] : "outer"; if (!groups.TryGetValue(gid, out var grp)) { grp = Group("Veg_" + gid + "_" + t, g); groups[gid] = grp; }
            Spawn(sp, grp, jx, jz, gy, mul); n++; if (r < 0) nOuter++;
        }
        // understory: grouped ferns and bushes, concentrated on the edges between gaps and dense groups
        var under = new Dictionary<string, float> { { "jungle-dense", 0.50f }, { "outer", 0.30f }, { "rock-slope", 0.26f }, { "jungle-open", 0.40f }, { "water", 0.40f }, { "ruin", 0.40f }, { "garden", 0.40f }, { "temple", 0.20f }, { "settlement", 0.17f }, { "clearing", 0.04f } };
        var ug = Group("Understory", g);
        for (float z = z0; z <= 485; z += 4.2f) for (float x = x0; x <= 280; x += 4.2f)
        {
            float jx = x + (float)(rng.NextDouble() - .5) * 3.5f, jz = z + (float)(rng.NextDouble() - .5) * 3.5f;
            int r = RegionAt(jx, jz); float gy = GY(jx, jz); if (float.IsNaN(gy)) continue; string t = r >= 0 ? regType[r] : "outer";
            if (r < 0) { if (gy > 110f || gy < 52f) continue; }
            float cn = ClusterN(jx, jz); float edge = 1f - Mathf.Clamp01(Mathf.Abs(cn - 0.46f) / 0.22f); if (rng.NextDouble() > under[t] * (0.15f + 1.7f * edge) * 0.55f * UMul) continue;
            int cntU = 2 + rng.Next(4);
            for (int i = 0; i < cntU; i++)
            {
                float px = jx + (float)(rng.NextDouble() - .5) * 3.6f, pz = jz + (float)(rng.NextDouble() - .5) * 3.6f; float pgy = GY(px, pz); if (float.IsNaN(pgy)) continue;
                if (Excluded(px, pz, t, 0.8f)) continue; var sp = rng.NextDouble() < 0.68 ? PickOf(fern) : PickOf(bush); if (sp == null) continue;
                Spawn(sp, ug, px, pz, pgy, 0.7f + 0.55f * (float)rng.NextDouble()); nU++;
            }
        }
        Log("vegetation B3: " + n + " trees (" + nOuter + " outer belt, " + nAnchor + " anchors, " + groves.Count + " bamboo groves), " + nU + " understory pieces");
        return true;
    }

    // ------------------------------------------------------------------ cliff-foot rocks
    static string BuildCliffRocks()
    {
        string[] names = { "SM_Env_Rock_01", "SM_Env_Rock_02", "SM_Env_Rock_03", "SM_Env_Rock_04", "SM_Env_Rock_05", "SM_Env_Rock_06", "SM_Env_Rock_Pile_03", "SM_Env_Rock_Pile_05", "SM_Env_Rock_Cliff_01" };
        var pf = new List<GameObject>(); foreach (var nm in names) { var p = Pf("MeadowForest/PNB_Meadow_Forest/Prefabs/" + nm + ".prefab"); if (p != null) pf.Add(p); }
        if (pf.Count == 0) return "rocks: prefabs not found";
        var rg = Group("CliffRocks", root); int placed = 0, clusters = 0; var centres = new List<Vector2>();
        for (float z = 170; z <= 470; z += 3f) for (float x = -70; x <= 270; x += 3f)
        {
            float gy = GY(x, z); if (float.IsNaN(gy) || gy > 85f) continue;
            float sl = 0; foreach (var o in new[] { new Vector2(3, 0), new Vector2(-3, 0), new Vector2(0, 3), new Vector2(0, -3) }) { float y2 = GY(x + o.x, z + o.y); if (!float.IsNaN(y2)) sl = Mathf.Max(sl, Mathf.Atan2(Mathf.Abs(y2 - gy), 3f) * Mathf.Rad2Deg); }
            if (sl < 22f || sl > 58f) continue;
            // cliff foot: a nearly flat, lower neighbour within 7 m
            bool foot = false; foreach (var o in new[] { new Vector2(6, 0), new Vector2(-6, 0), new Vector2(0, 6), new Vector2(0, -6), new Vector2(5, 5), new Vector2(-5, 5), new Vector2(5, -5), new Vector2(-5, -5) })
            { float y2 = GY(x + o.x, z + o.y); if (float.IsNaN(y2) || y2 > gy - 0.8f) continue; float f = 0; foreach (var q in new[] { new Vector2(3, 0), new Vector2(0, 3) }) { float y3 = GY(x + o.x + q.x, z + o.y + q.y); if (!float.IsNaN(y3)) f = Mathf.Max(f, Mathf.Atan2(Mathf.Abs(y3 - y2), 3f) * Mathf.Rad2Deg); } if (f < 16f) { foot = true; break; } }
            if (!foot) continue; if (rng.NextDouble() > 0.22) continue;
            bool near = false; foreach (var c in centres) if ((c - new Vector2(x, z)).sqrMagnitude < 15f * 15f) { near = true; break; } if (near) continue;
            if (Excluded(x, z, "rock-slope", 3.5f)) continue;
            centres.Add(new Vector2(x, z)); clusters++; int cnt = 3 + rng.Next(4);
            var grp = Group("RockDeposit" + clusters, rg);
            for (int i = 0; i < cnt; i++)
            {
                float px = x + (float)(rng.NextDouble() - .5) * 8f, pz = z + (float)(rng.NextDouble() - .5) * 8f; float pgy = GY(px, pz); if (float.IsNaN(pgy)) continue; if (Excluded(px, pz, "rock-slope", 3.0f)) continue;
                var src = pf[i == 0 ? Mathf.Min(pf.Count - 1, 3 + rng.Next(Mathf.Max(1, pf.Count - 3))) : rng.Next(Mathf.Min(pf.Count, 6))];
                var go = (GameObject)PrefabUtility.InstantiatePrefab(src, grp); float sc = (i == 0 ? 1.1f : 0.7f) + 0.5f * (float)rng.NextDouble();
                go.transform.position = new Vector3(px, pgy - 0.35f * sc, pz); go.transform.rotation = Quaternion.Euler((float)(rng.NextDouble() - .5) * 14f, (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() - .5) * 14f); go.transform.localScale = Vector3.one * sc;
                foreach (var cdr in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(cdr);
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic); var rr2 = go.GetComponentsInChildren<Renderer>(); var lg2 = go.AddComponent<LODGroup>(); lg2.SetLODs(new[] { new LOD(0.035f, rr2) }); lg2.RecalculateBounds(); placed++;
            }
        }
        return "cliff rocks: " + placed + " rocks in " + clusters + " deposits";
    }

    // ------------------------------------------------------------------ forest-floor paint (draped vertex-coloured mesh, soft alpha edges)
    static string BuildGroundPaint()
    {
        string shPath = "Assets/_Game/Art/Hub/Shaders/GroundPaint.shader"; var sh = AssetDatabase.LoadAssetAtPath<Shader>(shPath); if (sh == null) return "ground paint shader missing";
        const float cs = 1.5f; float gx0 = -70, gz0 = 165; int nx = Mathf.CeilToInt((275 - gx0) / cs) + 1, nz = Mathf.CeilToInt((475 - gz0) / cs) + 1;
        var verts = new Vector3[nx * nz]; var cols = new Color[nx * nz]; var nrm = new Vector3[nx * nz]; var ok = new bool[nx * nz];
        Color litter = Hex("625B3D"), deep = Hex("414B35"), earth = Hex("A78A59"), damp = Hex("4B6050"), rocky = Hex("5C5B46");
        // bucket the trunks for speed
        var bucket = new Dictionary<long, List<Vector3>>(); foreach (var tk in vegTrunks) { long key = ((long)Mathf.FloorToInt(tk.x / 8f) << 20) + Mathf.FloorToInt(tk.y / 8f); if (!bucket.TryGetValue(key, out var l)) bucket[key] = l = new List<Vector3>(); l.Add(tk); }
        var psB = new Dictionary<long, List<Vector4>>(); foreach (var ps in pathSamples) { long key = ((long)Mathf.FloorToInt(ps.x / 8f) << 20) + Mathf.FloorToInt(ps.y / 8f); if (!psB.TryGetValue(key, out var l)) psB[key] = l = new List<Vector4>(); l.Add(ps); }
        int kept = 0;
        for (int iz = 0; iz < nz; iz++) for (int ix = 0; ix < nx; ix++)
        {
            float x = gx0 + ix * cs, z = gz0 + iz * cs; int id = iz * nx + ix; float gy = GY(x, z); verts[id] = new Vector3(x, float.IsNaN(gy) ? 0 : gy + 0.06f, z); nrm[id] = Vector3.up; if (float.IsNaN(gy)) continue;
            int r = RegionAt(x, z); string t = r >= 0 ? regType[r] : "outer"; if (r < 0 && (gy > 100f)) continue;
            if ((new Vector2(x, z) - new Vector2(103, 349)).magnitude < 17.2f) continue;                    // under the stone ring
            float wd = WaterDist(x, z); if (wd == 0f) continue;                                              // never paint over the water
            float sl = 0; foreach (var o in new[] { new Vector2(2, 0), new Vector2(0, 2) }) { float y2 = GY(x + o.x, z + o.y); if (!float.IsNaN(y2)) sl = Mathf.Max(sl, Mathf.Atan2(Mathf.Abs(y2 - gy), 2f) * Mathf.Rad2Deg); }
            // litter under and around trunks
            float wl = 0; int bx = Mathf.FloorToInt(x / 8f), bz = Mathf.FloorToInt(z / 8f);
            for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) if (bucket.TryGetValue(((long)(bx + dx) << 20) + (bz + dz), out var lst)) foreach (var tk in lst) { float d = Mathf.Sqrt((tk.x - x) * (tk.x - x) + (tk.y - z) * (tk.y - z)) - tk.z; wl = Mathf.Max(wl, 1f - Mathf.Clamp01(d / 5.5f)); }
            float cn = ClusterN(x, z); float wp = Nz(x, z, 6f, 21f); wl *= 0.55f + 0.7f * wp; if (t == "clearing") wl *= 0.15f; else if (t == "settlement") wl *= 0.5f;
            float wdeep = Sm(0.52f, 0.72f, cn) * wl * 1.2f;
            // worn earth: path shoulders and building aprons
            float we = 0; for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) if (psB.TryGetValue(((long)(bx + dx) << 20) + (bz + dz), out var pl)) foreach (var ps in pl) { float d = Mathf.Sqrt((ps.x - x) * (ps.x - x) + (ps.y - z) * (ps.y - z)) - ps.z; if (d < 0.1f) { we = Mathf.Max(we, 0f); continue; } we = Mathf.Max(we, (1f - Mathf.Clamp01((d - 0.1f) / (0.4f + 0.7f * Nz(x, z, 3f, 5f)))) * 0.85f); }
            foreach (var br in bldRects) { float d = PtRectDist(x, z, br[0], br[1], br[2], br[3], br[4]); if (d < 1.6f) we = Mathf.Max(we, (1f - d / 1.6f) * (0.7f + 0.3f * Nz(x, z, 2.5f, 8f))); }
            float wdamp = (wd < 1.8f && sl < 22f) ? (1f - wd / 1.8f) : 0f;
            float wrock = (gy < 70f) ? Sm(26f, 44f, sl) * 0.55f : 0f;
            float wsum = wl + we + wdamp + wrock; if (wsum < 0.04f) continue;
            Color c = (litter * Mathf.Max(0, wl - wdeep) + deep * wdeep + earth * we + damp * wdamp + rocky * wrock) / Mathf.Max(0.001f, Mathf.Max(0, wl - wdeep) + wdeep + we + wdamp + wrock);
            float a = Mathf.Clamp01(Mathf.Max(wl * 0.6f + wdeep * 0.25f, we * 0.85f, wdamp * 0.8f, wrock * 0.8f)); a = Mathf.Min(a, 0.6f); if (a < 0.05f) continue;
            c.a = a; cols[id] = c; ok[id] = true; kept++;
        }
        var tris = new List<int>();
        for (int iz = 0; iz < nz - 1; iz++) for (int ix = 0; ix < nx - 1; ix++)
        {
            int a = iz * nx + ix, b = a + 1, c = a + nx, d = c + 1; if (!(ok[a] || ok[b] || ok[c] || ok[d])) continue;
            foreach (int v in new[] { a, b, c, d }) if (!ok[v]) { cols[v] = new Color(cols[a].r, cols[a].g, cols[a].b, 0); }   // transparent fringe vertices
            tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
        }
        var mesh = new Mesh { name = "GroundPaint", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.vertices = verts; mesh.colors = cols; mesh.normals = nrm; mesh.triangles = tris.ToArray(); mesh.RecalculateBounds();
        string mp = RingDir + "Valley/GroundPaint.asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(mp); if (old != null) AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
        string matp = RingDir + "Materials/Hub_GroundPaint.mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(matp); if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matp); }
        mat.shader = sh; EditorUtility.SetDirty(mat);
        var go = new GameObject("GroundPaint"); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = true;
        return "ground paint: " + kept + " painted vertices, " + (tris.Count / 3) + " triangles";
    }
    static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); c.a = 1f; return PlayerSettings.colorSpace == ColorSpace.Linear ? c.linear : c; }
    static void BuildB3Extras() { Log(BuildCliffRocks()); Log(BuildGroundPaint()); }
}
