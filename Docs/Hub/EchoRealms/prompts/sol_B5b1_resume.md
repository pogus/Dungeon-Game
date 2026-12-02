
# B5b-1 resume (fresh agent): finish the Grove look pass v02
A previous agent did part of B5b-1 and was cut off. Read evidence/B5b1/PROGRESS.md and its handback notes below, then FINISH sol_B5b1.md. Don't redo done work.

State at handoff (17:09): Play stopped, compile clean, lock "owner: none". A Studio validate request `Library/RoomStudio/forgotten_grove/v02-validate.request.json` was queued at 17:06; wait for `v02-validate.reply.json` (or re-queue it if it never came) before other Unity work. Done: ER-30 skyline seal fixture, ER-32 spawn-camera fix (RoomStudioPlayTest spawns 4-5 m inside the door + neighbour corridor stubs), ER-33 collar rock bridge blocking the doors (fixed, rays clear, not yet walked), foliage PROVENANCE.md, LEDGER rows ER-30..33. Not done: dressing audit, mask/ID sweep result, walks, Play draw/profiler, contact + reference sheets, SKILL traps.

Claude (Opus orchestrator) review of v02 captures `Library/RoomStudio/forgotten_grove/v02-05-overlook_A.png` and `v02-11-spillway_from_south_collar_walk.png` - look at them first:
- Foreground is good: stylized trees, grass, flowers, paths and sky read as outdoors. Keep that family.
- BLOCKER 1: the far "ridges" are translucent flat green horizontal bands floating over the scene, like a roof rim. They must become real silhouettes: irregular ridge meshes with tree-line crowns (instanced tree cards or low LOD trees on the crest), opaque, layered at 2-3 depths with haze increasing with distance, meeting the sky with a broken edge. No horizontal straight lines anywhere on the horizon.
- BLOCKER 2: the cliff outcrops are an evenly spaced row of rectangular "teeth". Make them continuous, irregular cliff faces with strata, varied heights and widths, overlapping, with foliage at their base and on ledges, so they read as rock walls of a valley.
- The collar portal stones are boxy: bevel/fracture them.
- 462 renderers: combine static scatter and distant ridge trees (static batching / Graphics.DrawMeshInstanced via an existing or new scatter renderer, or mesh-combine per chunk) and prove Play draws <= 250.
- Walk the doors (ER-33) as part of the walks.
Then produce all evidence listed in sol_B5b1.md (v01/v02 contact sheet on the same cameras, reference sheet vs refs 01/02/05, walks both ways at >=24 fps with luma, Play draws/SetPass/tris + profiler CPU/GPU vs a stock room, ID sweep 0 shell px on route/overlook/collars, dressing audit, LEDGER, SKILL traps listed in PROGRESS). Review shared-tool changes (RoomStudioPlayTest, StudioRouteCheck, StudioWalkthroughRecorder) for side effects on other Studio jobs: run one traditional job's play test before/after.
