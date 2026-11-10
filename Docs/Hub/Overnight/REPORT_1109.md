# Overnight report 2026-11-09/10

Everything in the plan is built, saved in Lobby_scene and committed to main. The scene is saved dormant: crystals on the plaza, pedestals empty.
NOTHING was tested in Play mode. All checks were done in the editor: edit-mode tests, ray and capsule tests, renders.

Video: `Docs/Hub/Overnight/final/Reliquary_awakening_full_cycle.mp4` (42 s, 1280x720, 24 fps, 8.6 MB). 0-6 s crystals placed, then the 36 s awakening, ending on an aerial orbit.
Images: `Docs/Hub/Overnight/final/` (contact sheet, 6 hero stills, 3 collages, before/after images).

## What was done
- S1 housekeeping: 10 Door_SinglePlank doors x1.3 wide, x1.02 tall (hinge kept, capsule test 21/21). 4 old bridges and the old jetty exported to D:\GameAssets\Archive\Dungeon-Game_old_bridges and removed from the scene. Your 3 new bridges and the fishing bridge kept. (ec18902)
- O1 water join: copies of the water shaders/materials (_O1) in Assets/_Game/Tools/Water/O1. Tail lifted to pool level, wide slow foam, no hard straight edge. Originals untouched. (4eb5b4c)
- T0 study: TEMPLE_VISION.md, rune library of 64 different glyphs, assignment tool that never repeats a rune next to itself. (8c0f106)
- P3a: temple body 3358 -> 1146 triangles, same shape. 50 pillars got base slabs so T reads as I. 28 rune squares, each its own runes, rotate 90 degrees to line up (dormant 10/22 pairs aligned, solved 22/22). (8afe033)
- P3b: 32 relief panels (all different) plus 8 friezes, 2 braziers with slow flames, 76 hanging vines + 10 corner climbers (5864 verts). (3a7ff0d)
- P4 portal: square stone frame, 23 different rune glyphs, 3 counter-rotating rune rings, light shafts. (e3d4e3a)
- P1 platform: new dais, wide west stair to the round plaza, north path to the temple stair, east flights to House_18, rune floor, 3 taller pedestals. 5/5 walk routes pass. (29299a0)
- P6/P6b awakening: one reversible 36 s sequence. Conduit glow, 348 rune wave, squares rotate, 4 towers, 24 pillars into a floating ring, 6 carved heads, small door closes, slabs slide aside, portal fills the doorway. Reverse is exact, 6/6 walk tests pass. (1c2e32a, 6385fac)
- P7 crystals: 3 pick-up crystals. E to pick up, carry, place on a pedestal, take back. Third crystal starts the awakening, removing one reverses it. (4fd7d27)

## Please test in Play (about 10 min)
1. Walk the temple bottom floor, both stairs and the portal doorway (the body collider changed).
2. Walk the west stair, north path and east flights.
3. E on a crystal, carry it, place all 3, watch the awakening.
4. Take one crystal off: the temple should reverse.
5. Walk past both braziers (colliders).
6. Check vines do not block the small door or the stairs.
7. Open and close the 10 single-plank doors.
8. Fishing bridge still there and working.
9. Look at the water join in motion.
10. Watch the frame rate during the awakening.

## Not done / imperfect
- No network sync: crystal state and the awakened bool are local only (PurrNet sync still to do).
- No Play test at all.
- New stone on heads, towers and pillars is a bit paler than the temple stone.
- Water: a slightly bluer band above the foam; spline right edge about 1-2 m short of the NE bank.
- East platform flights next to the House_18 steps look like two ladders.
- First video seconds are low and the crystals are small in frame; camera barely moves between about 6 s and 18 s.
- Rune squares are modest at phone size.
- Lobby_scene.unity is 65 MB (GitHub warns above 50 MB; consider Git LFS).

## Rollback (each feature has a README)
- Awakening: delete P6_TempleAwakening, set hideOriginalWhenActive true on P4_Portal (Assets/_Game/Art/Hub/Awakening/README.md).
- Crystals: delete P7_Crystals (Assets/_Game/Art/Hub/Crystals/README.md).
- Portal: Assets/_Game/Art/Hub/Portal/README.md. Platform: disable P1_Platform, enable N1_OrbAltar.
- Temple details: Assets/_Game/Art/Hub/Temple/README.md (old body archived disabled under P3_TempleDetail/_Archive_P3a).
- Water: reports/O1.md. Runes: Assets/_Game/Art/Hub/Runes/README.md.
- Scene backups: Docs/Hub/backups (never load one over your own edits).

## Questions for you
1. Should the active portal block the whole interior (as now) or sit deeper so the room stays visible?
2. Is 36 s right? It is one duration value.
3. Do you want specific scenes or real faces in certain relief panels?
4. Should the awakening play once per world, or every time the 3 crystals are placed?
