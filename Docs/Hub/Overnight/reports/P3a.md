# P3a temple detail - 2026-11-10 (Opus)

Scene clean at start; backup `Docs/Hub/backups/Lobby_scene_20261110_pre_P3a.unity`, saved after as `..._P3a_saved.unity`.
Console 0 errors. Compile + editor renders only, no Play test. Details and API: `Assets/_Game/Art/Hub/Temple/README.md`.

## 1. Body R3
- Unified_Body R2 6716 v / 3358 t -> R3 1922 v / 1146 t (MeshFilter and MeshCollider).
- Same shape: 117k-ray compare 0 diffs > 1 cm; CharacterController walk test (door, both stairs, portal) identical end points.
- R2 archived disabled at `P3_TempleDetail/_Archive_P3a/Unified_Body_R2_archive`.
- Shots: `P3a_01_body_R2_wire.png` / `P3a_01_body_R3_wire.png` (dense diagonals -> long clean tris), `P3a_01_afterR3_{front,34,wide}`.

## 2. I-pillars
- 50 shafts on floors 2-4 get a base slab mirroring the cap; 12 back shafts that had no cap get one. One mesh, 1240 v / 620 t.
- Slabs extend to the terrace where there was a 0.6-0.8 m gap.
- Shots: `P3a_02_pillars_{before,after}_{close,back}` - the T shapes now read as I on all three upper floors and the back.

## 3. RuneSquares
- 28 squares (front 6, sides 7+7, back 8), 6 chains, own 3x3 rune grid each, edge connectors, static conduits.
- Total 90 renderers, 4712 v / 2356 t drawn. No lights. RuneAtlasGlow / RuneSolidGlow, glow via MPB.
- Alignment: dormant 10/22 pairs, solved 22/22. Left at dormant (t=0).
- API only (P6 wires it): `RuneSquareSet.SetT`, `RuneSquare.Rotate/TurnTo/SetT/GlowAmount`.
- Old Ancient_Glyph_Inlays (40 identical L glyphs) archived disabled.
- Shots: `P3a_03_squares_{before,dormant,solved}_close`, `P3a_04_final_dormant_{front,34,wide}`, `P3a_04_final_solved_front`, `P3a_04_final_half_34`.

## Not done / imperfect
- Portal gems: left for P4 (N4 copies portal meshes).
- Triplanar stone swims on a turning tile (needs a local-UV stone material).
- The squares are modest at phone size from the plaza; the glow lines carry them more than the glyphs do.
- Not play-tested: the user should walk the bottom floor and stairs once (collider is R3) and look at the squares in game.
