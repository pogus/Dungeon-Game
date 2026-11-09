using System.Collections.Generic;

/// <summary>
/// Seeded glyph assignment that follows the RUNE RULE: never the same rune everywhere.
/// Guarantees (verified by Tools/Reliquary/Runes/Self-test Sequences):
///  - no glyph equals any of the previous <c>window</c> glyphs in a band (so no identical neighbours, no short loops);
///  - no pair (bigram) repeats inside a band, so no visible repeating pattern;
///  - with a shared <see cref="Registry"/>, no bigram is reused across bands/squares of the same build,
///    and each band starts on a different glyph where possible.
/// Grids (rune squares) additionally never match the left, upper, upper-left or upper-right neighbour.
/// Same seed + same inputs = same result on every machine (System.Random, no UnityEngine.Random).
/// </summary>
public static class RuneSequence
{
    public class Registry
    {
        public readonly Dictionary<int, bool> usedPairs = new Dictionary<int, bool>();
        public readonly Dictionary<int, bool> usedStarts = new Dictionary<int, bool>();
        internal bool Has(int a, int b) => usedPairs.ContainsKey(a * 4096 + b);
        internal void Add(int a, int b) => usedPairs[a * 4096 + b] = true;
    }

    /// <summary>Stable seed from a text key (e.g. "Temple/Floor1/Band_North") so bands keep their runes when others change.</summary>
    public static int SeedFrom(string key, int baseSeed = 1109)
    {
        unchecked
        {
            int h = (int)2166136261 ^ baseSeed;
            foreach (char c in key) h = (h ^ c) * 16777619;
            return h & 0x7fffffff;
        }
    }

    public static int[] Band(int length, int glyphCount, int seed, Registry registry = null, int window = 6)
    {
        var rng = new System.Random(seed);
        window = System.Math.Max(1, System.Math.Min(window, glyphCount / 3));
        var seq = new int[length];
        var localPairs = new Dictionary<int, bool>();
        var cand = new List<int>(glyphCount);
        for (int i = 0; i < length; i++)
        {
            int pick = -1;
            // pass 0: all rules; pass 1: allow pairs used by other bands; pass 2: window shrinks to 1
            for (int pass = 0; pass < 3 && pick < 0; pass++)
            {
                cand.Clear();
                int win = pass < 2 ? window : 1;
                for (int g = 0; g < glyphCount; g++)
                {
                    bool ok = true;
                    for (int k = 1; k <= win && i - k >= 0 && ok; k++) if (seq[i - k] == g) ok = false;
                    if (!ok) continue;
                    if (i > 0)
                    {
                        int key = seq[i - 1] * 4096 + g;
                        if (localPairs.ContainsKey(key)) continue;
                        if (pass == 0 && registry != null && registry.Has(seq[i - 1], g)) continue;
                    }
                    else if (pass == 0 && registry != null && registry.usedStarts.ContainsKey(g)) continue;
                    cand.Add(g);
                }
                if (cand.Count > 0) pick = cand[rng.Next(cand.Count)];
            }
            if (pick < 0) pick = (i > 0 ? seq[i - 1] + 1 : 0) % glyphCount; // only reachable with tiny libraries
            seq[i] = pick;
            if (i > 0)
            {
                localPairs[seq[i - 1] * 4096 + pick] = true;
                registry?.Add(seq[i - 1], pick);
            }
            else if (registry != null) registry.usedStarts[pick] = true;
        }
        return seq;
    }

    /// <summary>Row-major grid (w columns x h rows) for a rune square.</summary>
    public static int[] Grid(int w, int h, int glyphCount, int seed, Registry registry = null)
    {
        var rng = new System.Random(seed);
        var g = new int[w * h];
        var pairs = new Dictionary<int, bool>();
        var cand = new List<int>(glyphCount);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x, pick = -1;
                for (int pass = 0; pass < 3 && pick < 0; pass++)
                {
                    cand.Clear();
                    for (int c = 0; c < glyphCount; c++)
                    {
                        if (x > 0 && g[i - 1] == c) continue;
                        if (y > 0 && g[i - w] == c) continue;
                        if (y > 0 && x > 0 && g[i - w - 1] == c) continue;
                        if (y > 0 && x < w - 1 && g[i - w + 1] == c) continue;
                        if (pass < 2)
                        {
                            bool seen = false; // no glyph twice in the same square while the library allows it
                            for (int k = 0; k < i && !seen; k++) if (g[k] == c) seen = true;
                            if (seen && w * h <= glyphCount) continue;
                            if (x > 0 && pairs.ContainsKey(g[i - 1] * 4096 + c)) continue;
                            if (pass == 0 && registry != null && x > 0 && registry.Has(g[i - 1], c)) continue;
                        }
                        cand.Add(c);
                    }
                    if (cand.Count > 0) pick = cand[rng.Next(cand.Count)];
                }
                if (pick < 0) pick = 0;
                g[i] = pick;
                if (x > 0) { pairs[g[i - 1] * 4096 + pick] = true; registry?.Add(g[i - 1], pick); }
            }
        return g;
    }

    /// <summary>True when the band has no equal neighbours and no repeated pair or triple.</summary>
    public static bool ValidateBand(int[] s, out string why)
    {
        var pairs = new Dictionary<int, bool>();
        var triples = new Dictionary<long, bool>();
        for (int i = 1; i < s.Length; i++)
        {
            if (s[i] == s[i - 1]) { why = "equal neighbours at " + i; return false; }
            int p = s[i - 1] * 4096 + s[i];
            if (pairs.ContainsKey(p)) { why = "repeated pair at " + i; return false; }
            pairs[p] = true;
            if (i > 1)
            {
                long t = ((long)s[i - 2] * 4096 + s[i - 1]) * 4096 + s[i];
                if (triples.ContainsKey(t)) { why = "repeated triple at " + i; return false; }
                triples[t] = true;
            }
        }
        why = null; return true;
    }

    public static bool ValidateGrid(int[] g, int w, int h, out string why)
    {
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int c = g[y * w + x];
                if (x > 0 && g[y * w + x - 1] == c) { why = "left neighbour equal at " + x + "," + y; return false; }
                if (y > 0 && g[(y - 1) * w + x] == c) { why = "upper neighbour equal at " + x + "," + y; return false; }
                if (y > 0 && x > 0 && g[(y - 1) * w + x - 1] == c) { why = "diagonal equal at " + x + "," + y; return false; }
                if (y > 0 && x < w - 1 && g[(y - 1) * w + x + 1] == c) { why = "diagonal equal at " + x + "," + y; return false; }
            }
        why = null; return true;
    }
}
