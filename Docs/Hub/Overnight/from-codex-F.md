# Package F handoff — 2026-11-03

Read reports/F.md and reports/F_review.html. Work is saved in Lobby_scene and verified after reopening, but F is not complete.

## Highest priority remaining: actual cliff geometry

The early east-bank view did not expose the issue. A later view in the eastern gorge did:
- Camera (230,65,244), target (256,60,239), vertical FOV 60, 1280x720.
- Accessible overview: camera (205,63,240), same target. Terrain under that camera is y59.65; terrain under the closer camera is y46.98.
- `shots/F/east_shards_water_off.jpg`, `east_shards_outline_off.jpg`, `east_shards_rocks_off.jpg` establish that this is source terrain geometry, not those three systems.
- Ground collider hits identify faces 9292, 9204, 9122, 9287, 9296, 9131, 7548, 9185, 9186; detailed world vertices in `diagnostics/F_shard_faces.txt`.
- Mesh world topology exported to F_ground_topology.json. All 9,300 triangles belong to one connected component. No degenerate or needle-thin triangles. Four face/averaged-vertex-normal disagreements (7505,7506,8695,9187) are logged separately; these do not by themselves explain all folding.
- Ground source and collider remain untouched. The folded low faces are near x249–273, z222–239, y43–72. Remesh a COPY locally while preserving the upstream water corridor. Avoid blanket normal flips, clearing cliff rocks, or hiding the water. Blender MCP was not available in this session.
- `cliff_north.jpg` is not valid evidence: that camera appears beneath/inside northern terrain. Do not use it in a review gallery.

## Implemented

`PackageF.cs` contains explicit editor repair stages and verification. Do not rerun mutating stages blindly: several intentionally reject existing output. Source assets and pre-F scene are retained. `REPAIR_F/_Archive` is inactive, with source paths in F_changes.txt. Current generation-preservation hook is `PackageF.PreserveAfterRebuild()` called after the river fix in ValleyKeep.

The hook preserves new crossings, removes regenerated old blockouts/plaza layers, re-hinges regenerated house leaves and restores cut window walls. It clips regenerated paths/paint with preserved vertex colors. Its bridge probe passed; the full destructive generator was not run. House scene instances were unpacked to permit hinge parenting; original prefab assets were not changed. Generated houses are restored through the hook using the new window mesh assets.

Grass data: 26,726 before F, 21,415 after; original serialized component is inactive at REPAIR_F/Grass_before_F. Trim used paths, building/prop footprints and river-margin samples. Temp-camera images do not establish full compute-grass rendering quality.

Plaza uses two new shared material variants of Hub stone plus existing Hub_TealGlow. Each surface face has one material; decorative bands are submeshes, not overlay planes. GroundPaint retains vertex colors. First clipped-paint revision lost colors and rendered white; corrected into GroundPaint_F_Colors, checked visually after reload. Earlier intermediate assets remain for rollback.

Crossing decks preserve original dimensions and slope; visual planks have a continuous collision deck. Both timber bridges and jetty passed automated Play CharacterController traversals. Rails/posts/footings are combined meshes. Final jetty screenshot predates the last removal of eight isolated old DockStairPost objects, so the review label states that.

21 window walls were cut in place into new meshes, preserving UVs/normals; the old WallRight box collider is disabled and cut wall mesh collision added. Existing frame meshes are retained. The 42 pane rays check new wall collision; one window was visually reviewed with visible furniture. Some interiors are intentionally still unfurnished (H scope).

21 physical door leaves now parent to Hinge_F. Edge remains fixed during a 40-degree test and original world matrix restores within tolerance. Original leaves had zero colliders; their surrounding house collision was retained. No new door animation or gameplay component changes.

## Known placement work for H

LIFE_Astra and PROPS_Astra transforms were not moved. Added separate suspension geometry to 14 canopy lamps and two tree-house hanging decorations, plus a 0.32 m stand beneath the dock lantern. Tree-house House_33 table/chair/daybed remain at their original floating positions; fix these with H. Market bench at (98.4,361.8) lowered 1.16 m from the measured prep audit.

F_pivot_gaps_after.csv has 345 rows. Terrain clearance alone is not a float classifier for furniture on floors/tables. 138 bounds-bottom gaps exceed 0.3; 10 assembly pivots are at (0,0,0) and miss terrain. All 27 actual house rows have no >0.3 gap. Use prep/audit.csv support classifications for props. F_bounds_overlaps_after.csv has broad-phase candidates, not 169 confirmed collisions. Contains known protected shrine/market and indoor furniture intersections.

No universal prefab randomization was applied; archiving 20 repeated primitive ruin/shrine groups removes the most obvious repeated blockouts. Remaining foliage already has generated rotation/scale variation.

## Verification, failures, cleanup

Final validators: path 13→10, structure overlaps 2→0, water problem groups 4→0. All spawns pass. Remaining E5/E16 conflicts are temple routes; E24 is the protected quest pavilion. Validator recognizes F walkable surfaces by name/root and upward hit normal, but still includes them in obstacle capsule tests (no threshold relaxation).

F_repair_tests.txt: 21 windows clear, 21 hinge tests pass, 478 deck samples with zero gaps. F_play_traversal.txt: both bridges and jetty PASS. F_reload.txt verifies scene persistence and backup grass.

Play produced one UDPTransport bind exception (occupied port); do not claim networking/multiplayer passed. First attempted separate RunCommand Play test stopped Play automatically before executing; replaced with an editor callback that runs on EnteredPlayMode. No compiled runtime testing component remains in the scene. Some Refresh RunCommand calls lost their dynamic assembly during domain reload; later calls compiled/executed successfully.

First preservation test matched duplicate tree names and archived three unrelated trees. All three restored, then vegetation matching changed to coordinates. Second invocation reported archived=0/clipped=0. Regenerated bridge probe archived only its temporary clone, which was then removed. Source tree placements are intact apart from the three audited water-conflict trees.

An unrelated lava material serialized during work. Its disk file was clean at entry; observed serialized version saved as diagnostics/F_unrelated_lava_serialization.mat.txt, then restored from HEAD bytes and reimported. Git restore could not create index.lock because .git is read-only; no index changes were made. Existing renderer, skybox, outline-source and movement-document changes were not reverted.

Undo entire F: use `Docs/Hub/backups/Lobby_scene_PrePackageF.unity` and remove/disable the F call in ValleyKeep. Revert the small IsPackageFFloor validator addition if also removing PackageF source. Do not delete original assets or restore the entire dirty repo. No commits/pushes.

This handoff is repository-local because C:/Users/pontu/.claude/handoffs is not writable in this session.
