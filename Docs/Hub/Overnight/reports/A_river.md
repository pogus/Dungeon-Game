# Package A — river repair (2026-11-03)
Done: applied and saved in Lobby_scene; reviewed four baseline angles and six final angles (including player height and above).
Cause: both water layers were ~6 m above the dock/bed and ended before the rising bank; V2's apron rejected the low shelf. Ground paint added rectangular patches. The outline depth-gradient test added broad black fills at grazing angles.
V3 lowers the downstream water gradually into the existing channel (54.6 m at the bridge/jetty), adds 113 bank cells and removes 1,268 overlapping raised spline faces. Terrain and river route are unchanged.
Jetty rebuilt at (169,55.175,307.6), connected to retained upper steps; 15 original dock/stair pieces archived under RIVER_Astra/_Archive_PackageA.
104 grass points removed through GrassComputeScript's data list; full pre-A data (26,830 points) retained at RIVER_Astra/_Undo/Grass_before_PackageA.
Three water-intersecting shrubs archived: two near (-26.26,353.2), one near (91.9,234.8). Final understory footprint audit: zero intersections.
Files: ValleyRiverFix.cs, ValleyRiverV3.cs, ValleyWater.cs, ValleyKeep.cs, RiverSurfaceSampler.cs, ValleyRiverReview.cs (Assets/_Game/Scripts/Editor/Hub).
Assets: Hub_RiverSurface_V3, WaterSpline_V3, GroundPaint_River_V3; immutable WaterSpline_Source_V2 snapshot. Existing V2/source geometry verified unchanged.
Outline: new ScreenSpaceOutline_V3.shader rejects planar depth slopes; optional shaderOverride added to ScreenSpaceOutlineFeature.cs and assigned in PC_Renderer.asset by Apply. Original shader retained.
Outline regression: same water ROI black coverage 79.3% before, 2.5% in the saved final PNG; object outlines remain enabled.
Persistence: ValleyKeep calls ValleyRiverFix.Apply/Fix; missing keepers.json also applies the river fix. RIVER_Astra is outside the generator's destruction scope.
Rebuild-stage regression: restored all 18 archived objects and original grass, then reapplied; all three V3 meshes byte-identical, archive count stable, all four geometry/grass checks pass.
Preservation: source geometry unchanged; all 2,114 upstream/waterfall spline triangles retained; zero overlapping water layers at target samples.
Before: ../shots/A_{oblique,player,above,reverse}_before.jpg. Final: ../shots/A_{oblique,player,above,reverse,downstream,waterfall}_final.png (1280x720, normal outlines enabled).
Verification scripts and results: ../diagnostics/{ReapplyA,ValidateA,CaptureA_Final}.cs.txt and A_*check*.txt / A_final_validation.txt.
Unity compilation complete; SaveOpenScenes=True; final console: 0 errors, 13 existing warnings (obsolete APIs, unused fields/local function).
Not run: Play-mode traversal, multiplayer, or a full destructive ValleyBuilder rebuild; tested the repair/rebuild hook with restored inputs instead.
Remaining: original faceted/angular terrain and upstream waterfall sheet segmentation are retained; this is not a whole-valley art pass.
Undo: see ../from-codex.md. Full pre-A scene: ../../backups/Lobby_scene_PrePackageA.unity; pre-change scripts/renderer snapshot in ../diagnostics/*_PreA.*. No commits or pushes.
