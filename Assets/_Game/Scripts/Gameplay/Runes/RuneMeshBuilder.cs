using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds rune meshes from a <see cref="RuneLibrary"/>:
///  - <see cref="BuildBand"/>: one textured quad per glyph (atlas UVs), 4 verts / 2 tris per glyph. For static bands,
///    squares and frames on walls. Use with the Reliquary/RuneAtlasGlow material.
///  - <see cref="BuildExtruded"/>: real line geometry (one box per stroke segment, hexagonal prism per dot), for glyphs
///    that move or spin (portal rings). No back faces unless asked: ~16 verts per straight segment.
///  - <see cref="BuildRing"/>: N extruded glyphs around a circle in one mesh, seeded and pattern-free.
/// Local space: the glyph is read by a viewer on the -Z side (like a Unity Quad), x right, y up, centred;
/// extrusion goes from z=0 back to z=depth. glyphHeight = the 6-unit glyph grid in metres.
/// </summary>
public static class RuneMeshBuilder
{
    // ---------- flat quads ----------

    /// <summary>Glyphs side by side along +X (or down -Y when vertical), centred on the origin.</summary>
    public static UnityEngine.Mesh BuildBand(RuneLibrary lib, int[] ids, float glyphHeight, float gap, bool vertical, string name = "RuneBand")
    {
        float cellW = glyphHeight * (4f + lib.strokeWidthUnits * 2f) / 6f; // ink is 4 units wide
        float cellH = glyphHeight * (6f + lib.strokeWidthUnits * 2f) / 6f;
        float step = (vertical ? cellH : cellW) + gap;
        float total = step * ids.Length - gap;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int i = 0; i < ids.Length; i++)
        {
            float c = -total * 0.5f + step * i + (vertical ? cellH : cellW) * 0.5f;
            Vector3 centre = vertical ? new Vector3(0f, -c, 0f) : new Vector3(c, 0f, 0f);
            AddGlyphQuad(lib, ids[i], centre, cellW, cellH, v, uv, t);
        }
        return Finish(name, v, uv, t, null);
    }

    /// <summary>Row-major w x h grid of glyph quads (a rune square), centred, cell pitch = glyphHeight + gap.</summary>
    public static UnityEngine.Mesh BuildGrid(RuneLibrary lib, int[] ids, int w, int h, float glyphHeight, float gap, string name = "RuneGrid")
    {
        float cellW = glyphHeight * (4f + lib.strokeWidthUnits * 2f) / 6f;
        float cellH = glyphHeight * (6f + lib.strokeWidthUnits * 2f) / 6f;
        float px = cellW + gap, py = cellH + gap;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var centre = new Vector3((x - (w - 1) * 0.5f) * px, ((h - 1) * 0.5f - y) * py, 0f);
                AddGlyphQuad(lib, ids[y * w + x], centre, cellW, cellH, v, uv, t);
            }
        return Finish(name, v, uv, t, null);
    }

    static void AddGlyphQuad(RuneLibrary lib, int id, Vector3 c, float w, float h, List<Vector3> v, List<Vector2> uv, List<int> t)
    {
        // the atlas cell is square (256 px) with the 4 x 6 unit glyph centred; crop the UVs to the glyph's box
        var r = lib.Get(id).uv;
        float unitsU = (4f + lib.strokeWidthUnits * 2f) * (33f / 256f), unitsV = (6f + lib.strokeWidthUnits * 2f) * (33f / 256f);
        float u0 = r.x + r.width * (0.5f - unitsU * 0.5f), u1 = r.x + r.width * (0.5f + unitsU * 0.5f);
        float v0 = r.y + r.height * (0.5f - unitsV * 0.5f), v1 = r.y + r.height * (0.5f + unitsV * 0.5f);
        int b = v.Count;
        v.Add(c + new Vector3(-w * .5f, -h * .5f)); uv.Add(new Vector2(u0, v0));
        v.Add(c + new Vector3(-w * .5f, h * .5f)); uv.Add(new Vector2(u0, v1));
        v.Add(c + new Vector3(w * .5f, h * .5f)); uv.Add(new Vector2(u1, v1));
        v.Add(c + new Vector3(w * .5f, -h * .5f)); uv.Add(new Vector2(u1, v0));
        t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3); // faces -Z
    }

    // ---------- extruded geometry ----------

    static readonly List<List<Vector2>> sLines = new List<List<Vector2>>();
    static readonly List<Vector2> sDots = new List<Vector2>();

    public static UnityEngine.Mesh BuildExtruded(RuneLibrary lib, int id, float glyphHeight, float depth, bool backFaces = false, string name = null)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
        AppendExtruded(lib, id, Matrix4x4.identity, glyphHeight, depth, backFaces, v, n, t);
        return Finish(name ?? ("Rune_" + lib.Get(id).name), v, null, t, n);
    }

    /// <summary>Ring of extruded glyphs in the XY plane, glyph "up" pointing outward, reading clockwise.</summary>
    public static UnityEngine.Mesh BuildRing(RuneLibrary lib, int[] ids, float radius, float glyphHeight, float depth, string name = "RuneRing")
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < ids.Length; i++)
        {
            float a = 90f - 360f * i / ids.Length; // start at the top, go clockwise
            var rot = Quaternion.Euler(0f, 0f, a - 90f);
            var m = Matrix4x4.TRS(rot * new Vector3(0f, radius, 0f), rot, Vector3.one);
            AppendExtruded(lib, ids[i], m, glyphHeight, depth, false, v, n, t);
        }
        return Finish(name, v, null, t, n);
    }

    public static void AppendExtruded(RuneLibrary lib, int id, Matrix4x4 m, float glyphHeight, float depth, bool backFaces,
        List<Vector3> v, List<Vector3> n, List<int> t)
    {
        float s = glyphHeight / 6f;            // metres per grid unit
        float hw = lib.strokeWidthUnits * 0.5f * s;
        lib.GetShapes(id, sLines, sDots);
        foreach (var line in sLines)
            for (int i = 0; i + 1 < line.Count; i++)
            {
                Vector2 a = line[i] * s, b = line[i + 1] * s;
                Vector2 d = (b - a); float len = d.magnitude; if (len < 1e-5f) continue;
                d /= len;
                // extend by half a stroke at both ends so joints and caps close without extra geometry
                a -= d * hw; b += d * hw;
                Vector2 p = new Vector2(-d.y, d.x) * hw;
                AddPrism(new[] { a + p, b + p, b - p, a - p }, depth, backFaces, m, v, n, t);
            }
        float r = lib.dotRadiusUnits * s;
        foreach (var dot in sDots)
        {
            var c = dot * s; var poly = new Vector2[6];
            for (int k = 0; k < 6; k++) { float a = Mathf.PI * 2f * k / 6f + Mathf.PI / 6f; poly[k] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
            AddPrism(poly, depth, backFaces, m, v, n, t);
        }
    }

    /// <summary>Convex polygon (counter-clockwise seen from -Z) extruded from z=0 (front) to z=depth.</summary>
    static void AddPrism(Vector2[] poly, float depth, bool back, Matrix4x4 m, List<Vector3> v, List<Vector3> n, List<int> t)
    {
        // make the polygon counter-clockwise in xy; front triangles are then emitted reversed (clockwise as seen from -Z)
        float area = 0f;
        for (int i = 0; i < poly.Length; i++) { var a = poly[i]; var b = poly[(i + 1) % poly.Length]; area += a.x * b.y - b.x * a.y; }
        if (area < 0f) System.Array.Reverse(poly);
        Vector3 fwdN = m.MultiplyVector(Vector3.back).normalized;
        int b0 = v.Count;
        foreach (var p in poly) { v.Add(m.MultiplyPoint3x4(new Vector3(p.x, p.y, 0f))); n.Add(fwdN); }
        for (int i = 1; i + 1 < poly.Length; i++) { t.Add(b0); t.Add(b0 + i + 1); t.Add(b0 + i); }
        if (back)
        {
            int bb = v.Count; var backN = -fwdN;
            foreach (var p in poly) { v.Add(m.MultiplyPoint3x4(new Vector3(p.x, p.y, depth))); n.Add(backN); }
            for (int i = 1; i + 1 < poly.Length; i++) { t.Add(bb); t.Add(bb + i); t.Add(bb + i + 1); }
        }
        for (int i = 0; i < poly.Length; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % poly.Length];
            // polygon is counter-clockwise in xy, so the outward edge normal is (e.y, -e.x)
            var e = b - a; var sideN = m.MultiplyVector(new Vector3(e.y, -e.x, 0f)).normalized;
            int s0 = v.Count;
            v.Add(m.MultiplyPoint3x4(new Vector3(a.x, a.y, 0f))); v.Add(m.MultiplyPoint3x4(new Vector3(b.x, b.y, 0f)));
            v.Add(m.MultiplyPoint3x4(new Vector3(b.x, b.y, depth))); v.Add(m.MultiplyPoint3x4(new Vector3(a.x, a.y, depth)));
            n.Add(sideN); n.Add(sideN); n.Add(sideN); n.Add(sideN);
            t.Add(s0); t.Add(s0 + 1); t.Add(s0 + 2); t.Add(s0); t.Add(s0 + 2); t.Add(s0 + 3);
        }
    }

    static UnityEngine.Mesh Finish(string name, List<Vector3> v, List<Vector2> uv, List<int> t, List<Vector3> normals)
    {
        var mesh = new UnityEngine.Mesh { name = name };
        if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(v);
        if (uv != null) mesh.SetUVs(0, uv);
        mesh.SetTriangles(t, 0);
        if (normals != null) mesh.SetNormals(normals); else mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
