# Hall of Missing Faces v04

Studio job `bc218f2025874358868c648f4d51414c` · 2026-11-29

v04 is a copy of the saved v03 candidate. The 16 × 30 m shell, arcades, vault, 14 stair treads with 0.257 m risers, 3.60 m landing, memorial niche, casket placement and sockets match v03. Unity compared all 208 colliders and their owning transforms, both sockets, both action bindings and the rise component. It found zero v04 dependencies across the eight FloorConfig and LevelCatalog assets it checked. [Unity comparison](hall_v04_structure.log)

## Art changes

| Object group | Saved v04 changes |
| --- | --- |
| Gold keeper and roof shaft | The keeper stays at (6.04, 1.45, −5.62), with the existing carved and textured stone. The shaft spot drops from 53 to 22 intensity, with RGB (1.00, .91, .77), 10 m range and 30°/54° inner and outer cones. The 4.60 m limestone bounce moves from (5.22, 4.06, −7.12) to (4.93, 3.22, −7.02), drops from 6.9 to 2.9 intensity and uses RGB (1.00, .88, .73) to pick out the lower folds. The existing shaft planes use **Soft daylight volume**, RGBA (1.00, .85, .64, .37), down from .58 opacity. |
| Gold wrist band and glyph | The cuff stays centered at (5.731, 3.387, −6.502). Its fitted mesh now measures about .314 m across and .254 m along the wrist. The band and glyph use **Warm gold cuff**, RGB (.84, .49, .115), metallic .68, smoothness .39, with steady emission RGB (.39, .12, .017). The bronze inset and the existing resolved inlay fade remain in place. |
| Barred arch | Added **Steady warm light on the barred arch**, an unshadowed static-in-use spot at (2.27, 5.87, 7.48), aimed at (2.75, 6.42, 9.25). Intensity 3.8, range 4.45 m, inner and outer cones 34°/72°, RGB (1.00, .80, .58). The front arch picks up a small warm edge. In the matched entrance crop at x600–646 and y244–268, 190 pixels gain at least 8/255 luma and the full crop gains 1.72/255 on average. |
| Kept face | Replaced the mask mesh with one closed carving, .482 × .626 × .247 m in local bounds. The mesh forms the brow, inset eyelids, cheek planes, nose, nostrils and lips. A chip cuts up to 68 mm into the front rim and continues through the stone. **Weathered face limestone** derives from the keeper's stone material, with RGB (.53, .53, .51), smoothness .13 and a 384 × 384 mottled albedo. The front bounce is now 2.5 over 5.25 m with RGB (1.00, .93, .82). The face light is now fixed in the niche at (2.74, 5.24, 12.07), at steady intensity .80 over 2.50 m with RGB (.92, .96, 1.00). The existing rise travels .47 m over .62 s after .23 s of lid clearance. |
| Memorial plaque | Removed the face-shaped inset mesh from the plaque. The retained honey limestone slab is .67 × .75 × .09 m, centered at (3.23, 5.43, 14.22). |

[Saved values and component comparison](hall_v04_structure.log) · [Face at interaction distance](../captures/hall_v04/face_closeup.png) · [Plain plaque](../captures/hall_v04/plaque.png)

## Entrance at player height

I used v03's exact eye (0, 1.70, −13.60), aim (2, 2.40, 0), vertical FOV 62° and 1280 × 720 output. The main keeper's hood, sleeve and robe now show steps from shade to light. Its mean linear sRGB luminance is **0.35568**, or **2.53×** the other visible keepers' pixel-weighted mean of 0.14074. **182 of 25,094** visible keeper pixels, **0.73%**, hit luma 250 or above. The v03 capture measured 5.55% with its original object mask. I used Rec. 709 coefficients on the image's 8-bit RGB for the clipping threshold and on linearized sRGB for the mean ratio. [Matched entrance](../captures/hall_v04/entrance.png) · [Side-by-side](../captures/hall_v04/compare_v03_v04_entrance.png) · [Play camera log](hall_v04_capture.log) · [Object mask](hall_v04_entrance_mask.png) · [Measurements](hall_v04_entrance_metrics.csv)

The visible wrist band, plate and glyph occupy a **25 × 29 px** bounding box with 270 visible tagged pixels. At 390 px wide, that projects to about **8 × 9 px**. I can pick out the small gold wrist accent at that size. [Phone-size preview](hall_v04_entrance_phone.png) · [Reveal sheet](../captures/hall_v04/reveal_sheet.jpg)

## Checks

- **DressingAudit PASS.** Zero floating, overlap, door, stair or action warnings or failures. [Audit](hall_v04_dressing-audit.md) · [Machine-readable findings](hall_v04_dressing-audit.json)
- **UnresolvedRouteCheck PASS.** The landing is reachable from both sockets. The sampled search found no route to the casket or lid prompt before the cuff. After it resolves, the casket route is 22.14 m from north and 26.48 m from south. [Search](hall_v04_unresolved-route.md) · [Machine-readable result](hall_v04_unresolved-route.json) · [Route intent](hall_v04_route-intent.json)
- **StudioRouteCheck PASS.** The real `PLAYER_master` passed all 24 stops, climbed the stair, found no prompt at the barred landing and stopped at z 9.27 in both the walk and jump attempts. It touched the band, crossed the raised grille, opened the lid and walked back down the stair to both sockets. After anchoring the face light in the niche, the final 16-stop filmed route passed again. [Runtime route](hall_v04_route_full.log) · [Route definition](hall_v04_route_full.json) · [Traversal distance](hall_v04_traversal_full.log) · [Final filmed route](hall_v04_route_film.log)
- **Compile and console PASS.** Unity reported zero console errors and zero warnings, with Play stopped, no pending Play transition and no compilation failure. [Editor counters](hall_v04_unity_state.log)
- **Isolation PASS.** All 238 protected SHA-256 entries match, covering v01, v02, v03, their builders, Levels and the root floor configurations. The timestamp scan found zero files outside v04 written in the Studio drafts during the lock. [Before](hall_v04_hashes_before.txt) · [After](hall_v04_hashes_after.txt) · [Scope check](hall_v04_scope_verification.log)

## Play reveal

The final cut starts 1.24 s before the cuff resolves and runs continuously through the raised face. StudioWalkthroughRecorder captured the real `PLAYER_master` at `Time.timeScale = 1.000`. I kept the recorder timestamps at 1.0× and encoded a **10.43 s**, **1280 × 720**, **H.264** video at 30 fps. A soft-faded simultaneous inset shows the grille rising across the hall while the main camera stays on the cuff. There are no cuts within the reveal.

The grille moves from y 5.30 to 8.55 m, the lid reaches 171° and the stone rises from y 4.084 to 4.554 m. I inspected the first take, anchored the face light, re-recorded and inspected the final 12-frame sheet. The rising face clears the lid and remains visible beside the player, without visible floating or z-fighting in the reviewed views. The largest adjacent whole-frame mean-luma change in the encoded video was 6.51/255. [Reveal video](../captures/hall_v04/casket_reveal.mp4) · [12-frame sheet](../captures/hall_v04/reveal_sheet.jpg) · [Frame timestamps](hall_v04_reveal_sheet_frames.csv) · [Action trace](hall_v04_interaction_events.csv) · [Codec probe](hall_v04_reveal_ffprobe.json) · [Luma scan](hall_v04_reveal_timing.log)

## Concept and verdict

The gallery stays axial and enclosed. The concept bends around an open drop and has more extensive broken masonry and larger plants. The arcade pier partly masks the origin of the roof shaft from the entrance, and the game's strong outlines remain visible.

**Verdict: ready for independent Play review.** v04 is registered in the Hall Studio job and remains outside every pool. The Unity write lock was released at closeout. No commit or push was made.

The file manifest enumerates the generated Unity assets and metadata, the new editor code, the captures and the supporting evidence. The local Studio index and recorder frames live in Unity's Library. The workspace report is the handoff for Claude because the external handoff folder is outside the writable roots. [File manifest](hall_v04_file_manifest.txt) · [Studio registration](hall_v04_studio_registration.log) · [Paths for review](../commit_paths.txt)
