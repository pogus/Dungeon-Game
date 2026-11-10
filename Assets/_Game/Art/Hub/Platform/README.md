# P1 Platform (orb altar in front of the temple)

> **A2 (2026-11-10): this layout was replaced by the temple forecourt, see `A2/README.md`. Do NOT run P1 Build Platform any more; it would destroy the sockets, P7 wiring and the A2 layout.**

Scene root: `P1_Platform` in `Lobby_scene` (at the old N1 altar centre 130.977, 0, 347.202, yaw 30.7 = temple yaw).
Builder: `Assets/_Game/Scripts/Editor/Hub/PlatformP1.cs`, menu **Tools/Reliquary/Hub/P1 Build Platform**.
Rebuild-safe: it replaces only `P1_Platform` and rewrites its own meshes in `Meshes/` (GUIDs kept).
The old platform `N1_OrbAltar` is kept as a disabled archive. Never delete it.

## Layout (altar-local metres, +z = toward the temple)
- Dais top y 62.75, half size 7.1, with two plinth tiers (-0.3 m and -0.6 m) and boxes buried to y 59.4.
- West: a wide stair (8 risers of 0.156 m, 0.5 m run, z -5.5..0.5) down to the circular market plaza (top 61.5).
  `Plaza_Landing` slabs are clipped to the plaza arc and run 0.3 m onto it.
- North: `Temple_Path` (x -4.5..0.5, top 62.81) up to the temple front stair at z 10.
- East: two flights (z -6.6..-4.6 and 0.06..2.06) that continue the House_18 stone steps at their own pitch (0.47 run, 0.17 rise).
- `Border_Wall`: mossy blocks (Hub_StoneMoss) 0.45 m thick and about 0.5 m tall, with posts at the corners and beside the W/N openings.
- `RuneFloor`: a square glyph band between two lines, a diamond inlay with glyph bands, a glyph ring, a centre disc,
  and radial beams to the pedestals. `Stair_Glyphs` sits on every west riser.
  Glyphs come from `Runes/RuneLibrary.asset` through `RuneSequence` (each band has its own seed, with a shared registry).
- `OrbSocket_1..3`: pedestals (2.55 m) with a diamond cradle. `Crystal_i` is `OrbAltar.diamonds[i]`.
  Each socket has a 1.25 m trigger sphere (for the P7 pickup) and a box collider.
- `Colliders`: one BoxCollider per walkable or solid box.

## OrbAltar wiring (API unchanged)
`OrbAltar` is on `P1_Platform`.
- runes = `Rune_Lines`, `Rune_Glyphs`, `Stair_Glyphs`
- beams = `Radial_Beams` and the 3 `Pedestal_Glyphs`

ApplyGlow now sets both `_RuneGlow` (line material) and `_Glow` (atlas glyphs).
`P6_TempleAwakening.altar` points here. The P6 conduit segments over the dais and path are re-seated on the new top
from the N4 source meshes (`PlatformP1.ReseatConduit`).

## Materials (copies, so N1 and the rune library stay untouched)
- `P1_RuneGlyph`: RuneAtlasGlow, `_Glow` 0 in the asset.
- `P1_RuneLine`: N1_Rune, with a lighter grey base so the dormant grooves read as carved stone.
- `P1_Crystal`: N1_Crystal.
- The stone uses the shared `Hub_Stone*` materials (world triplanar).

## Budget
- Stone: 2240 verts (budget 2500).
- Runes and lines: 2630 verts (budget 3000).
- Crystals: 72 verts.
