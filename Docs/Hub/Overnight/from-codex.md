# Package A handoff — 2026-11-03

The river repair is applied and saved in `Assets/_Game/Scenes/Lobby_scene.unity`. See [the result report](reports/A_river.md) and [final player-height view](shots/A_player_final.png).

`ValleyRiverFix.Apply()` / `Fix()` delegate to `ValleyRiverV3.Apply()`. `ValleyKeep.Apply()` calls the repair, including when keepers.json is absent. The original private V2 implementation is retained but no longer called. V3 always derives from the immutable V2 mesh, so repeated calls do not lower or expand cumulatively. All added/archived scene objects live in `RIVER_Astra`, outside `VALLEY_Reclaimed`.

The water ribbon had ended about six metres above the carved riverbed. V3 caps downstream height smoothly over x=110..145, never raises existing water, and extends the dock/bridge reach into the rising bank. The jetty now joins the retained stair at y=55.3 above y=54.6 water. The source terrain was not edited. The repaired surface also feeds the placement water mask on later rebuilds.

The normal renderer still produced a wide black band at player height after the geometry fix. Its outline shader mistook a planar depth slope for an edge. `ScreenSpaceOutline_V3.shader` uses raw-depth second differences, preserving object silhouettes and suppressing planar fills. The original shader remains intact; `ScreenSpaceOutlineFeature.shaderOverride` and `PC_Renderer.asset` select V3. This affects outlines across this renderer, not just water. Existing width/color/threshold settings are unchanged. Apply reassigns the override if needed.

Verified in the open Unity editor: four baseline and six final views, with final outlines enabled; original mesh coordinates/triangles unchanged; 2,114 upstream/waterfall triangles preserved; no active duplicate water at target samples; no exposed target boundary above terrain; zero underwater understory footprints after archiving three bushes; zero of the 104 unwanted grass points remain. The 26,830-point backup remains intact (live 26,726).

Regression restored all 18 archived objects to their original generated groups and restored the original grass list, then called Apply. All three V3 mesh asset files were byte-identical, the archive returned to 18 objects, and all four scene checks passed. Full ValleyBuilder Step1/Step2 was not executed because it also moves spawns/portal and reconstructs unrelated work. Play-mode movement/multiplayer was not tested. Original angular terrain and waterfall sheet segmentation remain visible.

Final console: zero errors; 13 pre-existing warnings in MovementTestRunner, PlayerController, TraversalMotor, AssetLibraryBridge, ValleyBuilder, and the unused legacy V2 Cell local function. Unity licensing messages appeared in Editor.log during reload; the editor completed compilation and saved successfully.

## Rollback

For a complete rollback before later packages change the scene: restore the pre-A source files below and load `Docs/Hub/backups/Lobby_scene_PrePackageA.unity`, then save it to the intended scene path. The backup was made with both original water objects active. Restore the PC renderer snapshot too. Keep V3 assets for review; no deletion is necessary.

Scoped rollback if later packages have already changed the scene:

1. Restore `ValleyRiverFix.cs`, `ValleyWater.cs`, and `ValleyKeep.cs` from `diagnostics/*_PreA.cs.txt` so future rebuilds stop reapplying V3.
2. Assign `Hub_RiverSurface_V2.asset` to RiverSurface, `WaterSpline_Source_V2.asset` to WaterSpline, and `GroundPaint.asset` to VALLEY_Reclaimed/GroundPaint.
3. Move the 15 dock/stair objects from `RIVER_Astra/_Archive_PackageA` back to `VALLEY_Reclaimed/Landmarks`, retaining world transforms, and activate them. Move its three Bush objects to `VALLEY_Reclaimed/Vegetation/Understory`, also retaining world transforms, and activate them.
4. Copy the full GrassComputeScript list from `RIVER_Astra/_Undo/Grass_before_PackageA` to `Grass System - Holder`, call Reset, dirty the component. This restores the entire pre-A list; merge selectively if later grass edits exist.
5. Disable RIVER_Astra, retaining its replacement jetty/piles and backup for recovery.
6. Clear `shaderOverride` on the PC renderer's ScreenSpaceOutlineFeature and call Create, or restore `ScreenSpaceOutlineFeature_PreA.cs.txt` and `PC_Renderer_PreA.asset.txt`. Save assets and scene.

## Capture trap and follow-up

GPU Resident Drawer cached disabled/modified renderers during early isolation shots. Only `A_dry_uncached.jpg` is a valid dry-river isolation; earlier `A_isolate_*` / `A_dry_*` are diagnostic failures, not proof. Temporarily disabling GPU Resident Drawer made isolation reliable; its original `InstancedDrawing` setting was restored before final normal-renderer shots and save. No global outline feature was left disabled.

Use `diagnostics/CaptureA_Final.cs.txt` with Unity_RunCommand to repeat the six final captures. `ValidateA.cs.txt` verifies source geometry, waterfall, overlapping layers and plants; `ReapplyA.cs.txt` exercises restored-input reproducibility. The image regression results are in `diagnostics/A_outline_check.txt`.

The workspace sandbox does not permit writing `C:/Users/pontu/.claude/handoffs/from-codex.md` or editing the external skill. This repository handoff is the durable replacement. Suggested skill learning: check Application.dataPath, disable/reinitialize GPU Resident Drawer for renderer-isolation captures, and distinguish first-order depth slopes from actual silhouettes when investigating broad black outline fills.
