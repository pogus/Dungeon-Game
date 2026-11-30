# The Last Way Out: candidate build (2026-11-29)

Shirel story room. Astra (Codex) built the first pass and ran out of limit partway through traversal.
Claude Opus took over at 02:59, kept Astra's v01 and polished it in place (`LastWayOutCandidate.PolishV2`, idempotent).
**Candidate only: not in any FloorConfig pool** (checked: 0 FloorConfig references to the definition). Nothing committed.

## Paths

| What | Path |
|---|---|
| Prefab | `Assets/_Game/Rooms/StudioDrafts/96c6f18e52d94b049c1a2b381bee41ce/v01/Studio_Room.prefab` |
| Definition | `Assets/_Game/Rooms/StudioDrafts/96c6f18e52d94b049c1a2b381bee41ce/v01/Definitions/Studio_Room_Def.asset` |
| Generated meshes/materials | `.../v01/Generated/` (LWO2_* = this pass), Blender fits in `.../Models/`, lantern in `.../LibraryAssets/` |
| Builder | `Assets/_Game/Scripts/Editor/Room/LastWayOutCandidate.cs` (FinishCandidate, PolishV2, ArmLook, Route(record), Capture) |
| Plans | `Docs/Hub/RoomStories/plans/LastWayOut_plan.json`, `LastWayOut_build_plan.json`, author `Tools/RoomStories/lwo_author.py` |
| Captures, first pass (Astra) | `Docs/Hub/RoomStories/captures/lwo/{entrance,gate_outer,gate_inner,landing,payoff}.png` (+ `review01/`) |
| Captures, v2 (this pass) | `Docs/Hub/RoomStories/captures/lwo/v2_{entrance,gate_outer,gate_inner,landing,payoff}.png` (real Play camera) |
| Walkthrough | `Docs/Hub/RoomStories/captures/lwo/walkthrough.mp4` (1280x720 H.264, 37.0 s, frames deleted) |
| Evidence (outside git) | `Library/RoomStudio/96c6f18e52d94b049c1a2b381bee41ce/`: `v01-unresolved-route.json`, `v01-checks/summary_studio.csv` + `floors_studio.csv`, `route-main.json` + `route-main-pass-v2.txt`, `route-recovery.json` + `route-recovery-pass-v2.txt`, `v01-play-captures-v2_txt`, first-pass prefab backup `v01-firstpass-Studio_Room.prefab.bak` |

## Results (final prefab, all three re-run after the last change)

**1. Idle launch / UnresolvedRouteCheck: PASS.** Socket to socket 28.61 m both ways, lowest foot -1.00 m (canal bed),
optional "Lit answer Ro." interaction reachable, 1 blind press, no climbables listed, route saving 0 m
(the lantern is an optional story beat, not a shortcut, as planned).

**2. Structural audit (isolated Level01, seeds 1000 / 105729 / 210458): PASS.** Candidate placed in 3/3 floors;
0 overlaps, 0 bad sockets, 0 wall holes, 0 no-end, 0 unreachable.

**3. Real-controller traversal (PLAYER_master via StudioRouteCheck): PASS both routes.**
- Main route, 22 stops: entrance -> gate outer face (-3.4, 3.6) -> through the gate -> gate inner face (2.9, -3.6)
  -> daylight stair (-8.8, 0 -> 3 -> 6) -> landing (-6, 6, 13) -> back down -> "Hang the lantern" (E pressed,
  state flipped) -> other socket (0, 0, 13) -> back to the entrance. All stops reached, all interaction states as expected.
- Fall/recover route, 13 stops: jump into the canal and climb back out at south (z -10), middle (z -4) and
  north (z 9) bays; each fall lands at y -0.92 and each recovery is back on the walk at y 0.08; ends at the far socket.

Not tested: multiplayer, wall-jump bypass attempts around the gate (no Climbable tags in the room, so wall jumps
are off), and a human play-through. Suggested hand test: walk the stair edge and the canal kerb at speed, and try
to jump from the landing parapet back to the walk.

## Changes vs the plan

From Astra's first pass (kept): fitted SM_Door oak leaf in a 5.8 m gate wall, SM_Lantern01 on a Blender hook,
Blender rope/wedge/sole/arch fits, grate bars 0.17 m, stair balustrade shortened after the first main-route failure.

This pass (`PolishV2`):
- **Light**: removed the five broad fills that flattened everything orange; sconces warm, steady (I 5, r 6.5);
  canal lamps cool and low; one cool daylight spot aimed down the stair and through the gate, plus a soft bounce on
  the outer side; candle pool by the inner door, torch on the gate's outer face. Darker ambient (0.2, 0.19, 0.175).
  The hung lantern fades in over 2.5 s and then holds steady: no flicker anywhere.
- **Daylight shaft**: the opaque white plank became 6 crossed additive planes (alpha 0.035) that fade at both ends
  and fade out within 1.5-5 m of the camera, so the follow camera can walk through it without the screen washing out.
- **Runes**: the TMP words were unlit (glowed in the dark). Replaced by text baked to meshes with a lit, alpha-clipped
  material: 14 "Kiva?" scratches on the gate's outer face (readable from outside), "Ro." with her mark on the inner
  face, readable only once light reaches it (dim before the lantern, clear after).
- **Materials**: dark teal glossy canal water, green-tinted ivy (was near black).
- **Clutter with purpose**: sacks and a plank where someone camped by the gate, a fallen jar and bowls,
  a bucket by the canal, rubble on the landing. Only the sacks have colliders (low, off the route).
- **Collision fix**: sconce 3 hung in the open arcade bay at z 9 and its collider stopped the player
  (recovery route failure, below). Moved onto pier 3's west face; all wall sconces are now decorative (above 1.5 m, no colliders).

## Failures on the way

- First-pass main route: stalled on the stair balustrade (Astra fixed by shortening it; PASS at 02:58).
- Astra's recovery run ended "FAIL missing Studio player" at stop 9 (Play stopped when the session ended).
- My first recovery run: FAIL at stop 10, player blocked at (5.79, 0.08, 9.33) by sconce 3's collider in the arcade gap. Fixed as above, re-run PASS.
- First walkthrough: brightness jumps up to 20/255 between frames when the camera passed through the shaft.
  After the camera fade, the max frame-to-frame change is 4.8/255 (no flashing).
- `StudioWalkthroughRecorder` threw a MissingReferenceException at Play exit (its RenderTexture was created during Play
  and destroyed by Unity first). Frames were already written; fixed with DontSave + a guarded release.

## Look: what still falls short of the Veilroot reference

- The door leaf reads as a dim slab from the entrance: it needs a rim light or a carved face that catches the torch.
- "Ro." is faintly readable before the lantern is hung. The story beat works, but the reveal could be stronger.
- The shaft still reads as a broad column when the camera stands at its base (v2_gate_outer).
- The project's outline post-effect draws lines on the shaft and on the big flat walls.

## v3: Fable review fix pass (2026-11-29, Claude Opus, `LastWayOutCandidate.PolishV3`, idempotent)

Before this pass the v2 prefab was backed up as `v01/Studio_Room_v2backup.prefab` (same folder, new GUID, not referenced by the definition).
All v3 materials are new `Generated/LWO3_*` assets, so the backup still renders as v2.

What changed, in Fable's order:
1. **Words are carved strokes now (FIX FIRST).** The font is gone. A 7-glyph stroke table (K i v a ? R o .) emits each stroke as a
   jittered quad (end points ±0.015 m, ±8° per letter) in a dark groove material (stone × 0.45), with a lighter lip quad 1.2 cm below
   it (stone × 1.25). 14 "Kiva?" crowd the opening at hand height (x -6.3..-2.3 and 2.3..4.9, y 1.0-2.3). Three are large and tilted
   ±10-14°, two overlap, one is an unfinished "Kiv" with a long slip stroke, and three sit above 2.5 m. "Ro." is 0.45 m tall, tilted
   -1.5°, with a 5 cm groove, and evenly cut.
2. **"Ro." stays hidden until the lantern hangs.** The answer strokes are on rendering layer 2, which only the lantern glow lights. They
   are also parented under `Hung lantern glow`, which TempleRoomAction switches on. Before the lantern nothing is there; after it the
   glow fades in over 2.5 s. Her mark stays as the faint clue (scale 0.51, on the same rendering layer). The glow moved to z -1.05.
3. **Gate leaf:** a warm spot (1, .7, .45; intensity 6, range 6.5, 40°) shines from (1.2, 3.4, -5.5) onto the leaf face. The tree
   emblem is now a light wood. The oak wedge is 1.5× larger in x/z and 1.2× in y (its top stays under the 0.35 m step offset), in
   pale fresh-cut wood.
4. **Daylight:** the shaft is rebuilt as 3 planes, 0.36-0.5 m wide, in warm gold (alpha dips on the shared axis). The daylight spot
   and landing fill are gold, and the spot is 26°. The outer bounce is warm. The canal lamps (teal .35, .75, .75; intensity 3.5,
   range 6) now carry the cool side.
   Not done: the outline post-effect still draws edges on the shaft. `ScreenSpaceOutlineFeature` has no layer mask (it works on the
   depth/normals buffers), so excluding the shaft needs a change to the feature, not a one-line mask edit.
6. **Dressing:** the ivy is solid green. Six fern copies line the gate wall and the kerb (no colliders). The gate-outer torch has a
   steady unlit flame (2 spheres), and its light moved to the flame. The canal water is teal (.05, .18, .2), smoothness 0.9.
   Environment reflections are off on these materials, because in the first v3 capture the studio sky reflection turned the smooth
   prints, ferns and water pale blue.
   Not done: the sacks were not swapped.
5. **Footprints:** Astra's speck prints are hidden (renderers off, objects kept). The new prints are sole-shaped quads (0.27 × 0.10 m,
   narrower at the heel, 0.65 m stride, ±0.12 m lateral) in a damp dark material (albedo .05, smoothness .45). Three overlapping crowd
   trails run from (0, -6) through the opening, curve to the stair foot and go up one print per tread. One set comes back in along
   x 5.6 from z 12, through the gate, to her answer at (3.1, -1.5).
7. **Camera:** a `stair` view is added to `Capture` (eye (-4, 1.7, 2.5) looking at (-10, 7, 13), fov 64), taken before the lantern beat.

No walk, stair, gate or canal collider changed; only the wedge collider scaled with the wedge. For that reason the recovery route was not rerun.

### Results (final prefab)

**1. UnresolvedRouteCheck: PASS** (`Library/RoomStudio/<job>/v01-unresolved-route.json`).

**2. Isolated Level01 audit, 3 seeds: PASS.** Candidate in 3/3 floors; 0 overlaps, 0 bad sockets, 0 wall holes, 0 no-end, 0 unreachable.

**3. Main traversal (PLAYER_master, 22 stops, StudioRouteCheck): PASS.** All stops and interaction states as expected (`route-main-pass-v3.txt`).
The walkthrough was recorded during this run. The recorder's DontSave RenderTexture fix ran in Play for the first time: 0 console errors at Play exit.

Captures: `captures/lwo/v3_{entrance,gate_outer,gate_inner,landing,stair,payoff}.png` (real Play camera).
Walkthrough: `captures/lwo/v3_walkthrough.mp4` (1280x720 H.264, 37.0 s, frames deleted). The largest frame-to-frame mean-luma change
is 5.5/255, so there is no flashing.

### Failures on the way
- First v3 capture: the prints, ferns and water read pale blue (sky reflections on smooth materials), and "Ro." could still be read before
  the lantern. Dark strokes on a lit wall show by contrast even when unlit, so the rendering layer alone could not hide them. Fixed by
  turning environment reflections off and parenting the answer under the glow object.
- First compile failed with CS0266: `Light.renderingLayerMask` is an int, while `Renderer.renderingLayerMask` is a uint.

### Still short of the bar
- "Ro." reads near-black in the lantern pool. It is legible and looks carved, but the lip highlight does not show at capture distance.
- The gate leaf is better lit, but its carving still reads small from the entrance.
- The shaft still has outline edges (see 4). The ivy still reads as thin dark strands at range, because the outline dominates thin geometry.


## v4 (2026-11-29): open gate, real upper door, grounding, instant lantern payoff

Prefab handling: v01 was backed up to `v01/Studio_Room_v3backup.prefab`, and v4 was built in place in `v01/Studio_Room.prefab`.
`LastWayOutCandidate.PolishV4()` always starts from that backup, so it can be rerun safely.

1. **L1 gate: two leaves hinged at the jambs.** `LWO4 gate leaf west/east` (SM_Door 1.8 x 4.9 x 0.16, oak) are pivoted at x +-1.8, z -0.93.
   They are opened 100 deg back against the gate wall and keep only the LOD0 MeshCollider.
   The old single leaf, the emblems, the ring and the rope are removed.
   The oak wedge now sits on the closing side of the west leaf, and the gate spot is re-aimed at that leaf.
   The Kiva? scratches on the outer faces and the jamb wall are unchanged.
2. **L2 upper door at the landing (y 6).** Wall_West is cut into 4 pieces around a 3 x 4 m hole at z 11.4-14.4, y 6-10.
   The arch jambs and head are reframed 0.2 m proud of the wall, outside the 3 m width.
   `Socket_West_Upper` sits at (-11, 6, 12.9), faces -X and has `upperLevel = true`.
   When unused, FloorManager's slab seals it, and it reads as plain wall with no fake opening (`v4_upper_door_landing_sealed.png`).
   Daylight now comes from a high slit at (-8.65, 9.95, 14.5).
   The old fake doorway (fallen arch stone, daylight roots, backdrop) is gone.
   `RoomStudioTools.Validate` no longer flags upperLevel sockets as "exceeds walkable height".
3. **L3 grounding.**
   - The canal pier bases are removed.
   - Ivy 0 is now flush on x -10.5.
   - Ivy 2 and 3 are half their old height and flush on z +-0.755.
   - The outer gate sconce sits back on the wall.
   - The plank lies at its flattest rotation. It is 0.36 m tall because it rests across debris.
   - Bowl 2 is moved off the path.
   - The return prints are rebuilt along the real walking line.
4. **L4 lantern payoff.**
   - The hook is turned to Euler(270, 180, 0), with its back on the wall.
   - The lantern now travels from the floor straight to the hook and hangs upright.
   - A new flame and the glow fade in over 0.4 s (IndicatorFade). The glow has intensity 7 and range 6.
   - "Ro." is rebuilt at 0.6 m tall at (3.6, 1.9, -0.75), with a brighter lip (stone x 1.8).
   - "Ro." shows only under the lantern (rendering layer + parenting), and it can be read from the route stop 4.5 m away (`v4_payoff_after.png`).
5. **Audit tool fixes.**
   - DressingAudit Overhang skips thin carvings that overlap a wall or shell. These were false "floating" hits.
   - DressingAudit Doors passes a leaf hinged at the jamb of an internal opening when the opening is clear, and fails it when the leaf stands in the opening.
   - MultiLevelSocketTest.BuildTestRoom makes a plain copy, with no cut, when the source already has an upper socket.

### Results (final prefab)

**Dressing audit: PASS.** 0 floating and 0 overlap. Both gate leaves, the stair to the upper socket and the lantern action pass (`<job>/v01-dressing-audit.md`).

**UnresolvedRouteCheck: PASS.** Socket_West_Upper is reachable both ways:
- N to Upper: 24.45 m
- Upper to N: 13.25 m
- S to Upper: 33.93 m

**1. Isolated Level01 audit, 3 seeds: PASS.**
- The candidate appears in 3/3 floors.
- 0 overlaps, 0 bad sockets, 0 wall holes, 0 no-end and 0 unreachable.
- The upper socket was used in 3 floors and sealed in 3. No main path needs it (`v01-checks/summary_studio.csv`).

**2. Main traversal (PLAYER_master, 22 stops): PASS** (`route-main-pass-v4.txt`). The walkthrough was recorded during this run.

**3. Fall/recover route (13 stops, canal): PASS** (`route-recovery-pass-v4.txt`). route-v01.json was restored to the main route afterwards.

**Upper-door walk: PASS.** This ran MultiLevelSocketTest on a pool COPY with `LWO_UpperDoor_Test`. Active pools and FloorConfigs were not touched.
- Stats(60): the test room was placed 48 times. Its upper socket was used 27 times and sealed 21 times.
- Seed 105729: landing, then E - Open door, then the upper room, then back to the landing. The player stayed grounded throughout with no fall (`multilevel/walk_105729.txt`).

Captures (real Play camera) are in `captures/lwo/`:
- `v4_{entrance,gate_outer,gate_inner,stair,upper_door_landing_sealed,payoff_before,payoff_after}.png`
- `v4_upper_door_walk_{1_landing_side_closed,2_landing_side_open,3_upper_side_looking_back,4_back_on_landing}.png`

Walkthrough: `v4_walkthrough.mp4` (1280x720 H.264, 36.6 s; the frames were deleted).
The largest frame-to-frame mean-luma change is 4.9/255, and none is above 10, so there is no flashing.

`v4_walkthrough_sheet.jpg` (16 frames) shows:
- the gate open, with both leaves against the walls
- slit daylight instead of a fake door
- the lantern hung and lit, with "Ro." readable

### Failures on the way
- Validate would have failed the new upper socket with "Socket exceeds walkable height". The check now skips upperLevel sockets.
- On the first rotation pick the plank was 0.44 m tall. It now takes the flattest rotation.
- Overhang still flagged the Kiva groove, because the groove rests on its own lip. A wall/shell OverlapBox test now skips it.
- The capture `Prefix` static reset on the Play domain reload. It is now kept in SessionState.

### Still short of the bar
- The upper-door walk covers one seed (105729). It runs in the test room, so it shows the generator's door rather than this room's own landing approach.
- The slit daylight pane is a flat, bright, unlit rectangle. It reads as daylight, but it is plain.
- The outline post-effect still draws edges on the shaft (carried over from v3).
