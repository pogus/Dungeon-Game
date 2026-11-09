using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Reliquary rune library: 64 hand-designed line-art glyphs in one atlas
/// (Assets/_Game/Art/Hub/Runes/RuneAtlas.png) plus their stroke definitions, so a glyph can be
/// drawn as a textured quad (bands, squares) or built as real extruded geometry (spinning rings).
/// Filled by Tools/Reliquary/Runes/Import Rune Library. See Assets/_Game/Art/Hub/Runes/README.md.
/// Assign glyphs with <see cref="RuneSequence"/>, never by hand-repeating one glyph.
/// </summary>
[CreateAssetMenu(menuName = "Reliquary/Rune Library", fileName = "RuneLibrary")]
public class RuneLibrary : ScriptableObject
{
    [Serializable]
    public class Glyph
    {
        public int id;
        public string name;
        [Tooltip("Atlas rect, Unity UV convention (origin bottom-left).")]
        public Rect uv;
        [Tooltip("Stroke tokens on a 4 x 6 grid, y down, centre (2,3). See make_runes.py.")]
        public string[] strokes;
    }

    public Texture2D atlas;
    [Tooltip("Stroke width in grid units (15 px / 33 px per unit in the atlas).")]
    public float strokeWidthUnits = 15f / 33f;
    [Tooltip("Dot radius in grid units.")]
    public float dotRadiusUnits = 15f * 0.85f / 33f;
    public List<Glyph> glyphs = new List<Glyph>();

    public int Count => glyphs.Count;

    public Glyph Get(int id) => glyphs[((id % glyphs.Count) + glyphs.Count) % glyphs.Count];

    // ---------- stroke parsing (shared by the extruded mesh builder) ----------

    /// <summary>Polylines and dots of a glyph in grid units (x right, y UP, centred on 0,0; 6 units tall).</summary>
    public void GetShapes(int id, List<List<Vector2>> lines, List<Vector2> dots, float degreesPerSegment = 30f)
    {
        lines.Clear(); dots.Clear();
        foreach (var s in Get(id).strokes)
        {
            var p = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 0) continue;
            if (p[0] == "d")
            {
                dots.Add(ToCentred(F(p[1]), F(p[2])));
            }
            else if (p[0] == "o" || p[0] == "a")
            {
                float cx = F(p[1]), cy = F(p[2]), r = F(p[3]);
                float a0 = 0f, a1 = 360f;
                if (p[0] == "a") { a0 = F(p[4]); a1 = F(p[5]); if (a1 < a0) a1 += 360f; }
                int n = Mathf.Max(3, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / degreesPerSegment));
                var pts = new List<Vector2>(n + 1);
                for (int i = 0; i <= n; i++)
                {
                    float a = Mathf.Deg2Rad * (a0 + (a1 - a0) * i / n);
                    pts.Add(ToCentred(cx + r * Mathf.Cos(a), cy - r * Mathf.Sin(a)));
                }
                lines.Add(pts);
            }
            else
            {
                var pts = new List<Vector2>(p.Length);
                foreach (var t in p)
                {
                    if (t.Contains(","))
                    {
                        var xy = t.Split(',');
                        pts.Add(ToCentred(F(xy[0]), F(xy[1])));
                    }
                    else pts.Add(ToCentred(t[0] - '0', t[1] - '0'));
                }
                lines.Add(pts);
            }
        }
    }

    static Vector2 ToCentred(float x, float y) => new Vector2(x - 2f, 3f - y);

    static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
}
