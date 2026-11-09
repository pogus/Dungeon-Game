# Reliquary rune library

64 designed line-art runes. Use them for the temple bands, the RuneSquares, the portal rings and anywhere else runes appear.
RUNE RULE: never place the same rune everywhere. Always assign glyphs with `RuneSequence`.

| File | What |
|---|---|
| `RuneAtlas.png` | 2048 px, 8x8 cells of 256 px, white on transparent, stroke 15 px |
| `RuneAtlas_index.json` | Per glyph: id, name, uv `[u, v, w, h]` (bottom-left origin), ink box, stroke tokens |
| `RuneLibrary.asset` | The ScriptableObject made from the JSON (`Tools/Reliquary/Runes/Import Rune Library`) |
| `RuneAtlasGlow.shader` | `Reliquary/RuneAtlasGlow`. It is unlit and transparent. `_Glow` blends between the dormant colour (0) and the glow colour (1); fade it slowly and never pulse it. `_Solid` = 1 is for extruded meshes |
| `RuneAtlasGlow.mat` / `RuneSolidGlow.mat` | Atlas quads / extruded geometry |
| `Meshes/` | Samples: `RuneBand_Sample24`, `RuneSquare_Sample4x4`, `RuneRing_Sample16` (1980 v) |
| `Source~/make_runes.py` | The generator (Unity ignores `~` folders) |

## Edit the glyphs
1. Edit `GLYPHS` in `Source~/make_runes.py`. The grid is 5x7 points (x 0-4, y 0-6, y down).
   - `"20 26"` is a polyline. Points can also be written `"x,y"`.
   - `"d x y"` is a dot.
   - `"o cx cy r"` is a circle.
   - `"a cx cy r a0 a1"` is an arc in degrees (0 = +x, 90 = up).
2. Run `cd Source~ ; py -I make_runes.py ../../../../../Docs/Hub/Overnight/temple_vision/T0_rune_contact_sheet.png`.
   It prints the most similar pairs. Keep the max IoU at or below 0.75, and look at the sheet and the `_32px` sheet.
3. Run `Tools/Reliquary/Runes/Import Rune Library`, then `Self-test Sequences`. The self-test must report 0 failures.

Keep glyph ids stable once scenes use them. Append new glyphs instead of reordering.

## Code (`Assets/_Game/Scripts/Gameplay/Runes/`)
- `RuneSequence.Band(len, lib.Count, RuneSequence.SeedFrom("Temple/Floor1/North"), registry)`
- `RuneSequence.Grid(w, h, ...)`
- `RuneMeshBuilder.BuildBand / BuildGrid` builds quads, 4 verts per glyph.
- `BuildExtruded / BuildRing` builds real geometry, 60-320 verts per glyph, for spinning rings.
- Share one `RuneSequence.Registry` per build so no two bands repeat a pair.
