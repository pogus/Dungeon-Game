# Temple detail (P3a, 2026-11-10)

Everything P3a added to the expedition temple sits in the scene under
`TEMPLE_Expedition/P3_TempleDetail`. The temple's own pieces were not reshaped, only cleaned (body mesh) and added to.

```
TEMPLE_Expedition/P3_TempleDetail
  _Archive_P3a/                      disabled, never delete
    Unified_Body_R2_archive          the old 3358-tri body (renderer + collider off)
    Ancient_Glyph_Inlays             the 40 identical "L + bar" inlays the squares replace
  IPillar_Additions                  one mesh: base slabs (and missing caps) that turn T pilasters into I
  RuneSquares                        RuneSquareSet
    Floor1_<Front|East|Back|West>/Chain<n>/
      Conduits                       static wall lines between/around the squares (RuneSolidGlow)
      RuneSquare_<face>_<chain>_<i>  RuneSquare, pivot = square centre
        Turntable/{Tile, Runes, Circuit}
```

## Body R3
`Meshes/Unified_Body_R3.asset` replaces R2 on `Unified_Body` (MeshFilter AND MeshCollider): 6716 v / 3358 t -> 1922 v / 1146 t,
same silhouette (117k-ray comparison, 0 differences over 1 cm; CharacterController walk test identical).
Made in headless Blender with `Source~/r3_dissolve.py` on an OBJ export of R2 (`Source~/r3.obj` is the result):
merge by distance 1 mm, limited dissolve 1 deg, dissolve degenerate, triangulate BEAUTY. Unity then splits normals per face and
box-projects UVs (the stone shader is world triplanar, so UVs barely matter). Switch back: put the R2 mesh from the archive
object on `Unified_Body` (MeshFilter + MeshCollider).

## I-pillars
`Meshes/Temple_IPillar_Additions.asset` (1240 v / 620 t, Hub_StoneCarved): a base slab mirroring the cap at the foot of each of
the 50 pilaster shafts on floors 2-4, plus 12 caps where the back shafts had none. A slab reaches down to the terrace when there
is a gap. Delete or disable `IPillar_Additions` to go back.

## RuneSquares (API for P6)
28 squares, one per carved panel on the bottom floor (front 6, sides 7+7, back 8), 1.8 m tiles, 6 chains.
Each square has its own 3x3 rune grid (RuneSequence, seed 1109 + path; no glyph shared with its chain neighbour) and a connector on
each edge. Solved layout = rotation 0 (runes upright, all 22 neighbour pairs line up). Dormant = scrambled 90 deg CW or CCW, at
least 3 edges off; `CheckAlignment` gives 10/22 dormant, 22/22 solved.

- `RuneSquareSet.SetT(t)` - 0 dormant .. 1 awakened; staggered wave from the door, exact and reversible (timeline-friendly).
- `RuneSquare.Rotate(int quarterTurns)` - eased (smoothstep) animated turn, + = CCW seen from the front.
- `RuneSquare.TurnTo(bool solved)`, `SetRotationImmediate`, `SetT`, `GlowAmount` (MPB `_Glow`, slow fades only), `IsSolved`, `WorldEdgeCode`.
- Context menus on both components preview dormant / half / awake.

Nothing is wired to the awakening yet (P6 does that).

## Rebuild
Editor code: `Assets/_Game/Scripts/Editor/Hub/TempleDetailP3a.cs` (menu `Tools/Reliquary/Temple/P3a ...`), review renders
`P3aShots.cs`. `BuildRuneSquares` and `BuildIPillars` rebuild their own children only and overwrite the meshes in `Meshes/`.

## Known imperfections
- The tile uses the world-triplanar stone, so the stone texture "swims" while a tile turns (runes and lines turn correctly).
  A local-UV stone material for the tiles would fix it.
- The back 8 squares had no inlays before; they are new detail there.
- The N4 preview copies portal meshes; any N4 copy of the old inlay glyphs is not touched.
- The 8 sphere portal gems are left for P4 (N4 copies portal meshes, so swapping them is not trivially safe).
