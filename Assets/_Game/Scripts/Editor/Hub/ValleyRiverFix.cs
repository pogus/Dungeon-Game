// Public entry points now apply ValleyRiverV3. The V2 implementation below is retained as
// historical/recovery code only; it is never called by the builder or the V3 repair.
// Original V2 notes: the RiverSurface (a 12 cm raised copy of the WaterSpline ribbon) has a top boundary that hovers
// above the terrain at many bank vertices and only ~500 long triangles, which shows as pale ledges / lips and abrupt endings.
// We rebuild the VALLEY part (surface below y=70) as a smooth 1 m heightfield from the real-water mask: every visible water cell, plus a
// dilated apron of cells where the terrain is above the surface, so the water edge is the natural intersection with the terrain.
// The upstream part (y >= 70, cliff waterfall) keeps the original triangles. Writes a NEW mesh asset (original untouched). Idempotent.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class ValleyBuilder
{
    const string RiverSrcPath = "Assets/_Game/Art/Hub/Prefabs/Meshes/Hub_RiverSurface.asset";
    const string RiverDstPath = "Assets/_Game/Art/Hub/Valley/Hub_RiverSurface_V2.asset";

    public static string BuildRiverSurface() { return ValleyRiverV3.Apply(); }

    // Retained for provenance only. V3 never calls or overwrites this V2 generator.
    static string BuildRiverSurfaceV2()
    {
        var rsGo = GameObject.Find("HUB_KeepersCourt/Water/RiverSurface"); if (rsGo == null) return "river surface: object missing";
        var src = AssetDatabase.LoadAssetAtPath<Mesh>(RiverSrcPath); if (src == null) return "river surface: source mesh missing";
        string maskLog = BuildWaterMask();
        float Cell(int ix, int iz) { return (ix < 0 || iz < 0 || ix >= WNX || iz >= WNZ) ? float.NaN : wSurf[iz * WNX + ix]; }
        const float Ymax = 70f;
        // 1) visible cells
        var use = new bool[WNX * WNZ]; var yy = new float[WNX * WNZ];
        int vis = 0;
        for (int iz = 0; iz < WNZ; iz++) for (int ix = 0; ix < WNX; ix++)
        { int id = iz * WNX + ix; if (wDist[id] == 0f && !float.IsNaN(wSurf[id]) && wSurf[id] < Ymax) { use[id] = true; yy[id] = wSurf[id]; vis++; } }
        // 2) apron: dilate 3 cells into terrain that sits above the surface
        int apron = 0;
        for (int round = 0; round < 3; round++)
        {
            var add = new List<int>();
            for (int iz = 1; iz < WNZ - 1; iz++) for (int ix = 1; ix < WNX - 1; ix++)
            {
                int id = iz * WNX + ix; if (use[id]) continue; float best = float.NaN; int hit = 0; float sum = 0;
                for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) { int n = (iz + dz) * WNX + ix + dx; if (use[n]) { hit++; sum += yy[n]; } }
                if (hit == 0) continue; best = sum / hit;
                float gy = GY(WX0 + ix + .5f, WZ0 + iz + .5f); if (float.IsNaN(gy) || gy < best + 0.25f) continue;   // only where terrain is clearly above the water
                add.Add(id); yy[id] = best;
            }
            foreach (var id in add) { use[id] = true; apron++; }
        }
        // 3) heightfield: vertex at each cell corner, y = average of used neighbouring cells
        var vIndex = new Dictionary<int, int>(); var verts = new List<Vector3>(); var tris = new List<int>(); var uvs = new List<Vector2>();
        int VId(int cx, int cz)
        {
            int k = cz * (WNX + 1) + cx; if (vIndex.TryGetValue(k, out int v)) return v;
            float s = 0; int c = 0;
            for (int dz = -1; dz <= 0; dz++) for (int dx = -1; dx <= 0; dx++) { int ix = cx + dx, iz = cz + dz; if (ix < 0 || iz < 0 || ix >= WNX || iz >= WNZ) continue; int id = iz * WNX + ix; if (use[id]) { s += yy[id]; c++; } }
            float y = c > 0 ? s / c : 0f; v = verts.Count; verts.Add(new Vector3(WX0 + cx, y + 0.12f, WZ0 + cz)); uvs.Add(new Vector2((WX0 + cx) * 0.1f, (WZ0 + cz) * 0.1f)); vIndex[k] = v; return v;
        }
        for (int iz = 0; iz < WNZ; iz++) for (int ix = 0; ix < WNX; ix++)
        {
            if (!use[iz * WNX + ix]) continue;
            int a = VId(ix, iz), b = VId(ix + 1, iz), c = VId(ix + 1, iz + 1), d = VId(ix, iz + 1);
            tris.Add(a); tris.Add(d); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(b);
        }
        // 4) keep the original upstream triangles (all vertices >= Ymax) so the cliff waterfall is unchanged
        var sv = src.vertices; var st = src.triangles; var suv = src.uv; int baseV = verts.Count; var remap = new Dictionary<int, int>(); int kept = 0;
        for (int i = 0; i < st.Length; i += 3)
        {
            var wa = rsGo.transform.TransformPoint(sv[st[i]]); var wb = rsGo.transform.TransformPoint(sv[st[i + 1]]); var wc = rsGo.transform.TransformPoint(sv[st[i + 2]]);
            if (Mathf.Min(wa.y, wb.y, wc.y) < Ymax) continue;
            for (int e = 0; e < 3; e++) { int o = st[i + e]; if (!remap.TryGetValue(o, out int nv)) { nv = verts.Count; verts.Add(sv[o] + Vector3.zero); uvs.Add(suv != null && suv.Length > o ? suv[o] : Vector2.zero); remap[o] = nv; } tris.Add(nv); }
            kept++;
        }
        var m = new Mesh { name = "Hub_RiverSurface_V2", indexFormat = IndexFormat.UInt32 };
        // the heightfield verts are in WORLD space; RiverSurface transform is (0,0.12,0) with unit scale, so convert to local
        var local = new Vector3[verts.Count];
        for (int i = 0; i < verts.Count; i++) local[i] = i < baseV ? rsGo.transform.InverseTransformPoint(verts[i] - new Vector3(0, 0.12f, 0) + new Vector3(0, 0.12f, 0)) : verts[i];
        m.vertices = local; m.uv = uvs.ToArray(); m.triangles = tris.ToArray(); m.RecalculateNormals(); m.RecalculateBounds();
        System.IO.Directory.CreateDirectory("Assets/_Game/Art/Hub/Valley");
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(RiverDstPath);
        if (old != null) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); m = old; EditorUtility.SetDirty(old); } else AssetDatabase.CreateAsset(m, RiverDstPath);
        AssetDatabase.SaveAssets();
        rsGo.GetComponent<MeshFilter>().sharedMesh = m;
        rsGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var ws = GameObject.Find("WaterSpline"); if (ws) { var wr = ws.GetComponent<MeshRenderer>(); if (wr) wr.shadowCastingMode = ShadowCastingMode.Off; }
        return "river surface rebuilt: " + vis + " visible cells + " + apron + " buried apron cells, " + (tris.Count / 3) + " tris (" + kept + " upstream kept); shadows off on water. " + maskLog;
    }
}

public static class ValleyRiverFix
{
    public static string Fix() { return ValleyBuilder.BuildRiverSurface(); }
    public static string Apply() { return Fix(); }
}
