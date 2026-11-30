# Hall of Missing Faces: build record (2026-11-29)

Room Studio **candidate**. It is not in any pool, and no FloorConfig was changed.
Job `bc218f2025874358868c648f4d51414c` (also in `hall-job.txt`), version v01. Built from Fable's plan in FABLE_DESIGNS.md.

## Paths
| What | Path |
|---|---|
| Prefab | `Assets/_Game/Rooms/StudioDrafts/bc218f2025874358868c648f4d51414c/v01/Studio_Room.prefab` |
| Definition | `.../v01/Definitions/Studio_Room_Def.asset` |
| Generated meshes/materials (52) | `.../v01/Generated/Hall_*` |
| Builder (idempotent polish, captures, route) | `Assets/_Game/Scripts/Editor/Room/HallOfFacesCandidate.cs` |
| Route checker (new `expectNoPrompt` + `lookAt` stop fields) | `Assets/_Game/Scripts/Editor/Room/StudioRouteCheck.cs` |
| Evidence | `Docs/Hub/RoomStories/captures/hall/` (`final_*.png` from a Play camera at 1280x720, `route_*.png` from the real-controller run, `walkthrough.mp4`) |
| Outside git | `Library/RoomStudio/<job>/`: plan-built backup `v01-planbuilt-Studio_Room.prefab.bak`, `v01-route-intent.json`, `route-v01.json`, `v01-route-check.txt`, `v01-unresolved-route.json`, `v01-checks/*.csv`, `v01-polish.txt` |

Rebuild: `HallOfFacesCandidate.Polish()` restores the plan-built backup and re-dresses the room, so the same result comes out every run.

## What the room is
- A temple nave with six hooded keeper statues on balustrades, three per side. Each has a chisel-scarred blank face and a wrist cuff carrying a glyph band.
- W -4 is a stump. Its keeper lies toppled in the aisle (solid, box collider).
- Clue: a sunbeam through a roof breach lights the keeper at E -4. Its cuff is gold and carries the `ring_branch` glyph. The same glyph is carved in gilt on the header above the urn alcove grille, readable from the aisle, and also on the urn's band.
- Interaction:
  1. "Touch the gold band" on the E -4 cuff opens the grille.
  2. The E2 steps and stair lead up to the alcove.
  3. "Lift the urn lid" reveals the kept face: a carved stone head with a slow warm glow (IndicatorFade, no flicker).
- Steady lights only: torches recoloured warm, two cool high fills, the sun spot, the alcove lamp, the face glow and votives. Temple surface textures are kept through theme.Apply(level 1).

## Results

### Idle launch
- Play enters and exits cleanly for every capture and route run.
- Console after the session: 0 errors, 0 warnings, Info only. `scriptCompilationFailed = false`.
- Old `error CS0266` lines for `LastWayOutCandidate.cs(397)` are still in `Logs/Editor.log`. They are from an earlier session and do not reproduce now.

### Structural audit
**UnresolvedRouteCheck: PASS**
- correctControls 2, incorrectControls 0, blindPresses 2. **No BRUTE FORCE finding: the brute-force count is 2.** Only the two story controls exist, and wrong statues have no control at all.
- Payoff unreachable while unsolved from both sockets. Once solved it is reached in 23.5 m from N and 28.0 m from S.
- Sockets connect both ways (28.6 m).
- The band's lowest foot spot is 0.95 m (balustrade only).
- The lid is unreachable while unsolved.
- No climbable risks near the gates; 0 Climbable-tagged colliders in the prefab. Jump reach 4.9 m, apex 2.26 m.

**Isolated Level01 floor audit (validate v01, 3 seeds 1000/105729/210458): PASS**
- Present in 3/3 floors.
- Overlap 0, bad sockets 0, wall holes 0, no end 0, unreachable 0.
- The first run failed technically on "Missing mesh" (Breach daylight, Sunbeam shaft planes). Those meshes were built inline; they are now saved as assets.

### Real traversal
**StudioRouteCheck with PLAYER_master, 23 stops: PASS**
- Entrance stop.
- Wrong-statue attempt: jump onto the W 2 balustrade. It reports "No prompt at stop 3" (new expectNoPrompt check).
- Jump onto the E -4 balustrade and invoke "E - Touch the gold band". The grille opens.
- E2 steps and stair to the alcove, then invoke "E - Lift the urn lid".
- Backtrack down to the N socket (0,0,13.3), then the S socket (0,0,-13.3).
- Re-run after the last collider change (solid fragment, vase and stones): PASS.

**Collider review**
- Solid: statues and plinths, the toppled keeper, the urn and pedestal (mesh), the broken plinth fragment, the fallen vase and the breach stones (boxes).
- Collider-free: torches and ferns.

**Not verified**
- A human play-test.
- Multiplayer.
- Wall-slide/ledge bypass attempts around the grille by hand.

## Walkthrough
`captures/hall/walkthrough.mp4`: H.264 1280x720, 30 fps, 37.97 s. Game-time playback runs at 1.95x and the frames are deleted.
- Frame-to-frame mean-luma check (0-255): range 9.8..54.0.
- Largest change: -22.8 at 19.20 s. It is a **single hard camera cut** at the urn stop: the route snaps the camera behind the player, from the warm stair wall to the dimmer alcove. It does not repeat.
- Other changes are 16.8 (18.53 s), 15.3 / -11.1 (9.73 / 9.83 s, the camera passing the gold-band torch) and 10.5 (21.40 s).
- There is no alternating sequence, so it does not meet a flash pattern (more than 3 opposing changes per second).
- Dimming the alcove lamp (range 5.5 -> 3.2) did not change the 19.20 s cut much. It is the camera snap itself.

## Look iteration (done)
v2 -> v4 -> final:
- White ferns got a green Lit material.
- The hood shadowed the overhead sun, so the spot was moved in front.
- The egg face got carved brow, nose, cheeks and slits.
- The hovering lid now leans against the urn.
- The gilded glyph was added over the grille.
- The shaft alpha went from .1 to .04 with camera fade.

## Look gaps (honest)
- The palette is monotone orange: the theme plus warm torches dominate. The cool fills barely register.
- Thin dark outline edges are visible on the box geometry (the style's outline pass on stand-in boxes).
- The sun shaft still reads as a soft pale column in `final_clue_gold_band`. It is acceptable but not a beam.
- Statue faces read as blank ovals at aisle distance. The "missing face" idea needs stronger chisel scars or a darker scar material.
- The urn-window clue view (`final_clue_carving_window`) is weak. The gilt header glyph is the real carving clue.
- The kept face is a stylised carved head, not a sculpted face.

## Failures during the build (fixed)
- Face scars landed at the origin (world vs local pose).
- The fern prefab path was missing.
- Ferns rendered white (atlas material).
- The sun was blocked by the hood.
- The v1 captures were overwritten because a static prefix reset on the Play reload.
- Missing inline meshes failed the floor audit.
- The straight walk to the urn stop clipped the pedestal; a waypoint was added (route now 23 stops).

## v2 fix pass (2026-11-29, after FABLE_REVIEW_hall.md)

Same candidate, same job and version folder (v01), still not in any pool. The pre-v2 prefab is kept as
`v01/Studio_Room_v1backup.prefab`. `HallOfFacesCandidate.Polish()` still rebuilds from the plan-built backup, so v2 can be rebuilt the same way.

### What changed (Fable item -> change)
- **#1 FIX FIRST, bay dividers.** All 8 `Theme Wall [EW] bay divider N` are now 0.3 m slabs behind the aisle piers (x +-3.8..4.1, height 6.2 kept).
  - The review's 1 m pilaster (x 3.8..4.8) was tried first and measured. The ray from the socket eye (0,1.7,-13.6) to the gold keeper still hit divider 1 at x 4.27, z -7.30, so the keeper stayed hidden.
  - At 0.3 m the ray passes x 4.1 at z -7.54, outside the slab, and reaches the keeper.
  - The 1.6 m gaps between plinths are filled at plinth height (1.2 m) and balustrade height (0.95 m). These are 5 pairs of `Theme Floor plinth link` / `Theme Wall balustrade link`, so each side is one terrace with no pits behind the slabs.
- **New matched pair from the gold keeper's plinth:** `v2_band_before` / `v2_band_after` (eye 6.0,2.9,-4.6 -> target 6.5,5.3,9.7, FOV 50).
  - The `v2_entrance` target moved to (2.0,2.4,0).
  - `v2_payoff` is now shot from the stair head (6.6,5.25,8.6). The old close view is `v2_payoff_close`.
- **#2 faces.**
  - The face is cut back to z .10 (was .13).
  - The scar is a dish recessed under a broken rim: centre z .109, rim ~.14, 9-point outline, jitter .45.
  - Each face has 8-10 chisel strokes in a mid-dark stone. Black strokes read as eyes at aisle distance.
  - 3 of the 6 standing keepers have a stub of the old brow.
  - `Hall_FreshChisel` darkened to (.78,.70,.58).
  - The chips now lie on the plinth right under each face.
- **#3 glyphs.**
  - The cuff glyph is now at scale .2 and faces the statue's front.
  - The gold cuff has a dark bronze inlay plate under a gold glyph.
  - The balustrade glyphs moved up to y .72. E -4's is gold.
- **#4 kept face.**
  - Built from the keepers' own hood mesh, cut at the shoulders (`Hall_KeptHood`), at scale .65.
  - It sits in the urn mouth at urnBase + (0,.9,-.04), tilted -15 deg, with the carved head inside.
  - The brow is flattened to -4 deg, for a calm, closed-eyed face. IndicatorFade covers both renderers.
- **#5 palette.**
  - Pier torches: 1.3 at 4.5 m.
  - Three cool high fills (.55,.66,.9) at 13 / 12 / 12, one of them new over the entrance run.
  - The review's 3.2 / 3.0 did almost nothing from 8.8 m up (point-light falloff), so these values are about 4x.
- **#6 breach.**
  - The sky quad is now sky blue (.72,.82,.92) at y 10.25. The review's 10.6 would pass the shell top at 10.3, and every mesh counts toward the footprint.
  - Shaft alpha went from .04 to .08; the camera fade stays.
  - A new steady floor-pool spot sits under the beam (intensity 8, 30 deg).
  - The Synty `ST_Env_Tree_Roots_01` clutter was dropped. At any useful scale it is 5-6 m wide and stuck out of the shell (bounds to x 9.6, y 14.2).

### Results (each one separate)
**UnresolvedRouteCheck: PASS**
- Correct controls 2, incorrect 0, blind presses 2, no BRUTE FORCE finding.
- The payoff and the lid are unreachable from both sockets while unsolved.
- Once solved, the payoff is 23.47 m from N and 27.97 m from S.
- The band's lowest foot spot is still 0.95 m. The new continuous terraces opened no reach onto the alcove.

**Isolated Level01 floor audit (3 seeds 1000/105729/210458): PASS**
- Present in 3/3 floors.
- Overlap 0, bad sockets 0, wall holes 0, no end 0, unreachable 0.

**Real traversal (StudioRouteCheck, PLAYER_master, 23 stops): PASS**
- Wrong statue W 2: "No prompt at stop 3".
- The gold band is pressed from the E -4 balustrade.
- E2 steps and the stair, then the urn lid.
- Backtrack to the N socket, then the S socket.

**Captures** (`captures/hall/v2_*.png`, real Play camera, 1280x720, 13 views)
- Entrance: the sunlit hooded keeper and a faint shaft now show in the E -4 bay from the socket eye.
- Band pair: the grille, the stair and the gilded glyph are visible from the plinth. After the touch, the bars are gone and the lit urn shows.

**Walkthrough** `captures/hall/v2_walkthrough.mp4`
- H.264 1280x720, 37.47 s, game time x1.98. The frames are deleted.
- Mean luma 13.7..56.3.
- The largest change is -23.2 at 18.97 s. It is the same single camera snap at the urn stop as in v1.
- 2 changes above 10, and at most 1 opposing flip in any 1 s. That is not a flash pattern.
- Play is stopped and the console shows 0 errors and 0 warnings.

### Failures in this pass
- The review's 1 m pilaster still blocked the entrance view (measured above). It was replaced with the 0.3 m slab.
- At the review's values the cool fills made the hall darker, not cooler (first capture set). They were raised about 4x.
- The roots clutter went outside the shell and was removed.
- The first chisel strokes (black, 5-7 per face) read as eyes. They are now mid-dark stone, 8-10 per face.

### Remaining gaps (honest)
- **Entrance view: partial.**
  - The gold keeper is small, at the right of the frame, behind the second pier.
  - From the socket axis, the aisle piers (x 3.0..3.8) still hide the urn alcove and the far bays. Moving the dividers can't fix that; the piers or the camera would have to move.
- **Palette: still mostly orange.**
  - The theme's stone textures are orange-brown. The cool fills lift the aisle only a little.
  - The west statues are now near-black in `v2_clue_wrong_statue`, because the torch drop to 1.3 costs readability there.
  - User call: brighter west torches, or a cool spot per bay.
- **Faces:** up close they read as a recessed pale scar with chisel marks (`v2_clue_gold_band`, `v2_interaction`). No one has judged them at aisle distance yet.
- **Kept face:** it now sits in the urn and has the keepers' hood shape. The rounded hood crown still reads partly as an egg (`v2_payoff`, `v2_payoff_close`).
- **Shaft:** it still reads as a soft column, not a hard beam.
- **Outlines:** the outline edges on the stand-in boxes are unchanged.
- **Not tested:**
  - No human play-test and no multiplayer test.
  - No wall-slide or ledge bypass tried by hand on the new continuous terraces. The sampled route check found no new reach.

## v3 (2026-11-29): user review H1/H2, slow payoffs, floating torches

Built by `HallOfFacesCandidate.PolishV3()` (menu Tools/Reliquary/Rooms/Hall of Missing Faces/Polish v3), file `HallOfFacesCandidate.V3.cs`.
It is rerunnable: every run copies `v01/Studio_Room_v2backup.prefab` (the v2 room) over `Studio_Room.prefab` first. The candidate is still NOT in any pool.

### Assets and licences
- **Keeper statue:** Remesh Games "Stylized Dungeon - Modular Environment", `Statue.fbx` (a hooded, robed figure with clasped hands, 3002 tris).
  - Found via the asset catalog cards. It came from `D:\GameAssets\asset-store-extract\...`.
  - Licence: Unity Asset Store package under the standard Unity Asset Store EULA. Commercial use in a shipped game is allowed, it has no territorial exclusion for Sweden/EU, and it costs nothing (already in the library).
  - Imported to `Assets/_Game/Art/Props/HallKeepers/`.
  - The LOD0 mesh was baked into `Keeper_Statue.asset`: y-up, 2.3 m tall, front +Z, UVs and tangents kept. `Keeper_Stump.asset` is the same mesh clipped at 0.55 m.
  - The albedo was desaturated and lifted to a mean luma of 147 (`T_Keeper_StoneAlbedo.png`); `T_Statue_Normal.png` is the package normal map. Material: `Hall_KeeperStatueStone.mat`.
- **Rejected:**
  - DungeonRealms statues: dwarves.
  - Stronghold praying figures: realistic nudes.
  - Stronghold Statue00: realistic copper.
  - Platformer angels.
  - SIMPLE_Temples statues: Moai.
- **Everything else** is built in code: the reliquary, the face relief (a height-field mesh, `Generated/Hall_KeptFaceRelief.asset`) and `Hall_KeptFacePlate.mat`.

### What changed
- **H1:**
  - The five standing keepers, the W -4 stump and the toppled keeper now use the real statue.
  - Every keeper face is chiselled: a pale scar dish plus chisel strokes, on a "Face anchor" child scaled onto the measured face block.
  - The glyph cuffs moved to the measured left wrist (x 0.82). The gold cuff on E -4 is at (6.01, 2.33, -4.24); the "Touch the gold band" action follows it, and the sunbeam is re-aimed at it.
  - Each keeper outside the sunbeam got a cool low fill. Under ambient alone the hand-painted stone was nearly black.
  - The toppled keeper lies on its back in the aisle with a box collider, at x -2.96..-0.54 and z -4.60..-2.60.
- **H2:**
  - The urn and the "egg" are gone.
  - New stone reliquary: an 18 cm plinth, a 0.8 x 0.4 x 0.6 base with a gold band, and the ring_branch glyph on the grille side and the window side.
  - A hinged stone cover with a gold rim and bronze hinges opens 100 degrees over the back.
  - Inside stands the kept face: a carved relief 0.26 x 0.36 m on a 0.30 x 0.40 tablet, with brow, closed eyes, nose, nostrils, lips and chin, facing the stair. It reads as a face at 3 m (`v3_reveal_after`, `v3_payoff_close`).
- **Payoffs:**
  - The Kept face and Alcove lamp `IndicatorFade` duration went from 3 / 2.5 s to 0.35 s.
  - The lamp was dimmed to 1.0 at 2.2 m. In the first v3 walkthrough it lit the back wall, and the urn-stop camera cut jumped +29/-25 luma.
- **Torches:** all 8 pier torches are moved so their back edge sits 1 cm inside the pier face (they stood 5 cm proud before).

### Results (each one separate)
**DressingAudit: PASS.** Floating 0, overlap 0, door 0, stair 0, action 0.
- Gold band: the motion moves 2.81 m by 0.5 s and the alcove lamp is on.
- Lift the urn lid: the motion moves 0.61 m by 0.5 s, the kept face and tablet fade in, and the face light is on.

**UnresolvedRouteCheck: PASS.**
- The payoff and the lid are unreachable from both sockets while unsolved.
- Solved: N 23.47 m, S 27.97 m.
- Gold band reach: lowest foot 0.95 m, the same as v2.

**Isolated Level01 floor audit (validate v01, seeds 1000/105729/210458): PASS.** Present 3/3; overlap 0, bad sockets 0, wall holes 0, no end 0, unreachable 0.

**Main traversal (StudioRouteCheck, PLAYER_master, 23 stops): PASS.**
- Stop 3, the wrong statue: no prompt (as expected).
- The gold band is pressed from the balustrade.
- Up the stair to the lid, then both sockets.
- The run was re-recorded after the lamp fix; it passed both times.

**Captures** (`captures/hall/v3_*.png`, real Play camera, 1280x720, 16 views)
- The 13 v2 views.
- New: `v3_statue_closeup`, `v3_reveal_before` and `v3_reveal_after` (same eye). The payoff views are re-aimed at the reliquary height.

**Walkthrough** `v3_walkthrough.mp4`
- H.264 1280x720, 37.37 s, game time x1.97.
- Mean luma 14.2..53.4.
- Two changes above 10 luma: +16.6 at 18.13 s and -21.0 at 18.83 s. They are the route's own camera snap to the lid and back, the same cut as in v2 (-23.2). There is no repeated flicker.
- Contact sheet: `v3_walkthrough_sheet.jpg` (16 frames). I reviewed it: nothing floats or overlaps, and the statues read as stone keepers.
- Play stopped, 0 console errors and 0 warnings.

### Failures in this pass
- The first statue bake faced -Z (the FBX node turns 180). Fixed by baking with yaw 180.
- The first face relief was invisible: wrong winding, and a viewer on +Z sees x mirrored. A z-fighting incised-line overlay was also dropped, and the relief depth was raised x3.2.
- The library statue under the hall's ambient was nearly black. Fixed by lifting the albedo and adding one fill per keeper.
- First walkthrough: the lamp lit the back wall, a +29/-25 luma jump at the urn stop. Fixed by dimming the lamp and recording again.

### Remaining gaps (honest)
- All five standing keepers are defaced. The only intact face is the one kept in the reliquary, which is how I read the design ("all but the kept one").
- This stylized statue has a carved face block. The scar covers the upper face, but the rounded lower block (jaw) is still there. Up close it reads as broken, not as a fully erased face.
- The reliquary is made of themed stone boxes (the room's `stone`), not a library model. The open cover stands nearly upright behind the plate.
- No human play-test. Things to try:
  - Press E at the gold cuff from the balustrade and from the plinth.
  - Watch the lid open from the stair head.
  - Bump the toppled keeper in the aisle.
