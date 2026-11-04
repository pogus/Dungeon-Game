// Shared water-placement truth for the valley: rasterises the REAL WaterSpline mesh (its rendered surface triangles) into a
// 1 m grid with a distance field, exports it for the Python generator, and validates finished meshes / footprints against it.
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;

public static partial class ValleyBuilder
{
    const float WX0 = -80f, WZ0 = 150f; const int WNX = 380, WNZ = 350;
    static float[] wSurf, wDist, wNear; static bool waterReady;
    const string WaterCsv = "Docs/Hub/valley_tools/water_dist.csv";

    public static string BuildWaterMask()
    {
        var wsGo = GameObject.Find("WaterSpline"); if (wsGo == null) return "WaterSpline not found";
        var mesh = wsGo.GetComponent<MeshFilter>().sharedMesh; var tf = wsGo.transform;
        // Rebuild placement must follow the rendered V3 surface, not the raised source ribbon.
        var repaired = GameObject.Find("HUB_KeepersCourt/Water/RiverSurface");
        if (repaired && repaired.GetComponent<MeshFilter>().sharedMesh.name == "Hub_RiverSurface_V3")
        { mesh = repaired.GetComponent<MeshFilter>().sharedMesh; tf = repaired.transform; }
        var vs = mesh.vertices; var ts = mesh.triangles;
        wSurf = new float[WNX * WNZ]; wDist = new float[WNX * WNZ]; wNear = new float[WNX * WNZ];
        for (int i = 0; i < wSurf.Length; i++) { wSurf[i] = float.NaN; wDist[i] = 999f; }
        int tris = 0;
        for (int t = 0; t < ts.Length; t += 3)
        {
            Vector3 a = tf.TransformPoint(vs[ts[t]]), b = tf.TransformPoint(vs[ts[t + 1]]), c = tf.TransformPoint(vs[ts[t + 2]]);
            var n = Vector3.Cross(b - a, c - a).normalized; if (Mathf.Abs(n.y) < 0.6f) continue; tris++;
            float minx = Mathf.Min(a.x, b.x, c.x), maxx = Mathf.Max(a.x, b.x, c.x), minz = Mathf.Min(a.z, b.z, c.z), maxz = Mathf.Max(a.z, b.z, c.z);
            int ix0 = Mathf.Max(0, Mathf.FloorToInt(minx - WX0)), ix1 = Mathf.Min(WNX - 1, Mathf.CeilToInt(maxx - WX0));
            int iz0 = Mathf.Max(0, Mathf.FloorToInt(minz - WZ0)), iz1 = Mathf.Min(WNZ - 1, Mathf.CeilToInt(maxz - WZ0));
            for (int iz = iz0; iz <= iz1; iz++) for (int ix = ix0; ix <= ix1; ix++)
            {
                bool hit = false;
                for (int k = 0; k < 5 && !hit; k++)
                {
                    float px = WX0 + ix + (k == 0 ? .5f : (k == 1 || k == 3) ? 0f : 1f), pz = WZ0 + iz + (k == 0 ? .5f : (k == 1 || k == 2) ? 0f : 1f);
                    hit = InTri(px, pz, a, b, c);
                }
                if (!hit) continue;
                int id = iz * WNX + ix; float y = (a.y + b.y + c.y) / 3f;
                if (float.IsNaN(wSurf[id]) || y > wSurf[id]) wSurf[id] = y;
                wDist[id] = 0f; wNear[id] = wSurf[id];
            }
        }
        // the mesh is wider than what is visible: a cell only counts as water where the terrain is below the surface
        ground = GameObject.Find("ground").GetComponent<MeshCollider>(); Physics.SyncTransforms();
        int hidden = 0;
        for (int iz = 0; iz < WNZ; iz++) for (int ix = 0; ix < WNX; ix++)
        {
            int id = iz * WNX + ix; if (wDist[id] != 0f) continue;
            float gy = GY(WX0 + ix + .5f, WZ0 + iz + .5f);
            if (!float.IsNaN(gy) && gy > wSurf[id] + 0.12f) { wDist[id] = 999f; wSurf[id] = float.NaN; hidden++; }
        }
        // chamfer distance transform (metres), carrying the nearest water surface height
        for (int pass = 0; pass < 2; pass++)
        {
            if (pass == 0)
                for (int iz = 0; iz < WNZ; iz++) for (int ix = 0; ix < WNX; ix++) Relax(ix, iz, new[] { -1, 0, -1, 1 }, new[] { 0, -1, -1, -1 });
            else
                for (int iz = WNZ - 1; iz >= 0; iz--) for (int ix = WNX - 1; ix >= 0; ix--) Relax(ix, iz, new[] { 1, 0, 1, -1 }, new[] { 0, 1, 1, 1 });
        }
        waterReady = true;
        int cells = 0; foreach (var d in wDist) if (d == 0f) cells++;
        // export for the generator
        var sb = new StringBuilder();
        for (int iz = 0; iz < WNZ; iz++)
        {
            for (int ix = 0; ix < WNX; ix++) { float d = Mathf.Min(wDist[iz * WNX + ix], 40f); sb.Append(d.ToString("0.#", CI)); sb.Append(ix == WNX - 1 ? "\n" : ","); }
        }
        string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", WaterCsv));
        Directory.CreateDirectory(Path.GetDirectoryName(full)); File.WriteAllText(full, sb.ToString());
        return "water mask (visible only, " + hidden + " buried cells discarded): " + tris + " surface triangles, " + cells + " water cells (1 m), exported " + WaterCsv + " origin (" + WX0 + "," + WZ0 + ") " + WNX + "x" + WNZ;
    }
    static void Relax(int ix, int iz, int[] dx, int[] dz)
    {
        int id = iz * WNX + ix;
        for (int k = 0; k < dx.Length; k++)
        {
            int nx = ix + dx[k], nz = iz + dz[k]; if (nx < 0 || nz < 0 || nx >= WNX || nz >= WNZ) continue;
            int nid = nz * WNX + nx; float step = (dx[k] != 0 && dz[k] != 0) ? 1.4142f : 1f;
            if (wDist[nid] + step < wDist[id]) { wDist[id] = wDist[nid] + step; wNear[id] = wNear[nid]; }
        }
    }
    static bool InTri(float px, float pz, Vector3 a, Vector3 b, Vector3 c)
    {
        float d1 = (px - b.x) * (a.z - b.z) - (a.x - b.x) * (pz - b.z), d2 = (px - c.x) * (b.z - c.z) - (b.x - c.x) * (pz - c.z), d3 = (px - a.x) * (c.z - a.z) - (c.x - a.x) * (pz - a.z);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0; return !(neg && pos);
    }
    // distance in metres from (x,z) to the nearest rendered water surface (0 = inside)
    public static float WaterDist(float x, float z)
    {
        if (!waterReady) BuildWaterMask();
        int ix = Mathf.FloorToInt(x - WX0), iz = Mathf.FloorToInt(z - WZ0); if (ix < 0 || iz < 0 || ix >= WNX || iz >= WNZ) return 999f;
        return wDist[iz * WNX + ix];
    }
    static float WaterSurfNear(float x, float z)
    {
        int ix = Mathf.FloorToInt(x - WX0), iz = Mathf.FloorToInt(z - WZ0); if (ix < 0 || iz < 0 || ix >= WNX || iz >= WNZ) return float.NaN;
        return wNear[iz * WNX + ix];
    }
    static bool OnBridge(Vector2 p, float lateral)
    {
        foreach (var bs in ValleyData.Bridges) { var bp = Pts(bs.Split('|')[2]); if (SegD(p, bp[0], bp[1]) < lateral) return true; }
        return false;
    }
    // vegetation / props must keep their trunk this far from the water
    public static float TrunkClearance = 2.4f, PlantClearance = 0.8f;

    // ------------------------------------------------------------------ validator: finished meshes against the real water
    public static string ValidateWater()
    {
        ground = GameObject.Find("ground").GetComponent<MeshCollider>(); BuildWaterMask();
        var sb = new StringBuilder(); int bad = 0;
        var rt = GameObject.Find("VALLEY_Reclaimed"); if (rt == null) return "no valley root";
        // 1. finished path meshes: every vertex, triangle centroid and edge midpoint
        foreach (var grpName in new[] { "Paths" })
        {
            var grp = rt.transform.Find(grpName); if (grp == null) continue;
            foreach (Transform ch in grp)
            {
                var mf = ch.GetComponent<MeshFilter>(); if (mf == null) continue;
                var vs = mf.sharedMesh.vertices; var ts = mf.sharedMesh.triangles; int inW = 0, buried = 0, near = 0; Vector3 worst = Vector3.zero; float wd = 1e9f;
                var samples = new List<Vector3>();
                foreach (var v in vs) samples.Add(ch.TransformPoint(v));
                for (int t = 0; t < ts.Length; t += 3)
                {
                    Vector3 a = ch.TransformPoint(vs[ts[t]]), b = ch.TransformPoint(vs[ts[t + 1]]), c = ch.TransformPoint(vs[ts[t + 2]]);
                    samples.Add((a + b + c) / 3f); samples.Add((a + b) / 2f); samples.Add((b + c) / 2f); samples.Add((a + c) / 2f);
                }
                foreach (var p in samples)
                {
                    var p2 = new Vector2(p.x, p.z); if (OnBridge(p2, 4.2f)) continue;
                    float d = WaterDist(p.x, p.z); if (d < wd) { wd = d; worst = p; }
                    if (d <= 0.01f) inW++; else if (d < 0.8f) near++;
                    float sy = WaterSurfNear(p.x, p.z); if (!float.IsNaN(sy) && d < 3f && p.y < sy + 0.05f) buried++;
                }
                if (inW > 0 || buried > 0 || near > 0) { bad++; sb.AppendLine("PATH " + ch.name + ": " + inW + " samples in water, " + buried + " below surface, " + near + " within 0.8 m; closest " + wd.ToString("F2") + " m at " + worst.ToString("F1")); }
            }
        }
        // 2. buildings / ruins / reused pavilions: base footprint vertices (anything within 1.2 m of the ground)
        foreach (var grpName in new[] { "Buildings", "Ruins", "Reused" })
        {
            var grp = rt.transform.Find(grpName); if (grp == null) continue;
            foreach (Transform ch in grp)
            {
                float wd = 1e9f; Vector3 worst = Vector3.zero; int inW = 0;
                foreach (var mf in ch.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue; if (mf.name.Contains("Crown") || mf.name.Contains("Roof")) continue;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        var p = mf.transform.TransformPoint(v); float gy = GY(p.x, p.z); if (float.IsNaN(gy) || p.y - gy > 1.2f) continue;
                        float d = WaterDist(p.x, p.z); if (d <= 0.01f) inW++; if (d < wd) { wd = d; worst = p; }
                    }
                }
                if (wd < 2.0f && !ch.name.ToLower().Contains("fountain")) { bad++; sb.AppendLine("STRUCT " + ch.name + ": base within " + wd.ToString("F2") + " m of water (" + inW + " verts in water) at " + worst.ToString("F1")); }
            }
        }
        // 3. vegetation: trunk (instance origin) and understory clearance, rooted below the surface
        var veg = rt.transform.Find("Vegetation"); int vBad = 0, vBadU = 0, vBury = 0; var vSamples = new List<string>();
        if (veg != null)
            foreach (var tr in veg.GetComponentsInChildren<Transform>())
            {
                if (tr.parent == null || tr.name.StartsWith("Veg_") || tr.name == "Understory" || tr.name == "Vegetation") continue;
                if (tr.parent.name != "Understory" && !tr.parent.name.StartsWith("Veg_")) continue;
                bool under = tr.parent.name == "Understory"; float d = WaterDist(tr.position.x, tr.position.z);
                float need = under ? PlantClearance : TrunkClearance;
                if (d < need) { if (under) vBadU++; else vBad++; if (vSamples.Count < 6) vSamples.Add(tr.name + "@" + tr.position.ToString("F0") + " d=" + d.ToString("F1")); }
                float sy = WaterSurfNear(tr.position.x, tr.position.z); if (!float.IsNaN(sy) && d < 4f && tr.position.y < sy) vBury++;
            }
        sb.AppendLine("VEG trunks too close to water: " + vBad + ", understory too close: " + vBadU + ", rooted below the surface: " + vBury + (vSamples.Count > 0 ? "  e.g. " + string.Join("; ", vSamples) : ""));
        // 4. landmarks: docks, terraces, statues (report only)
        var lm = rt.transform.Find("Landmarks");
        if (lm != null) foreach (Transform ch in lm)
            {
                float wd = 1e9f; foreach (var rd in ch.GetComponentsInChildren<MeshFilter>()) { if (rd.sharedMesh == null) continue; foreach (var v in rd.sharedMesh.vertices) { var p = rd.transform.TransformPoint(v); float gy = GY(p.x, p.z); if (float.IsNaN(gy) || p.y - gy > 1.2f) continue; wd = Mathf.Min(wd, WaterDist(p.x, p.z)); } }
                sb.AppendLine("LANDMARK " + ch.name + ": nearest base to water " + wd.ToString("F1") + " m");
            }
        sb.Insert(0, "WATER VALIDATION: " + (bad + vBad + vBadU + vBury) + " problem groups (" + bad + " mesh groups, " + vBad + " trunks, " + vBadU + " plants, " + vBury + " buried)\n");
        return sb.ToString();
    }
    [MenuItem("Tools/Reliquary/Valley/Validate Water Placement")]
    static void MenuValidateWater() { Debug.Log(ValidateWater()); }
}
