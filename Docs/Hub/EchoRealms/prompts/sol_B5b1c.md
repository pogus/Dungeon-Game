
# B5b-1c: finish the Grove look pass (v02, third agent)
Checkpoint commit 488efa7 holds the v02 state. Read evidence/B5b1/PROGRESS.md (end) and LEDGER ER-30..37 first. Trap ER-34: delete `<ver>-built.json` before rebuilding the same Studio version, or the build is a cached no-op.

Claude review of evidence/B5b1/contact_v01_v02.jpg and captures/b2-05-overlook_A.png - must fix, in this order:
1. The sky-shader distant ridge layers (`_HillNear/_HillFar` in GroveSky.shader) render as a pale, evenly scalloped ring that reads like a FENCE/WALL around the room. Either make them irregular (multi-octave noise silhouettes with varied height, dark blue-green, tree-crowned edge, fading into haze) or remove them; a fence-like ring is worse than nothing.
2. The escarpment top is a straight dark slab with rectangular battlements; break the top line (varied heights, rounded/eroded profiles, overhanging canopy and shrubs covering the rim edge) so no straight line or repeated block reads from the overlook or meadow fork.
3. Rim canopy reads as separate green puffs: make crowns dense, overlapping and varied in size/darkness, with trunks visible on the near rim and more trees along the cliff base, so the rim reads as forest.
4. Uncapped boxy pillars (inlet face, meadow outcrops, overlook B / spillway-from-south dark pillars) and the flat 0.25 m portal stones: break up/bevel.
5. Fix the 12 camera-clipping samples (orbit eye inside escarpment collision at north collar; spring stone 3; grass clumps - use a deterministic clearance mask that doesn't reshuffle the scatter RNG).
6. Budget: combine/instance scatter and crest woods so Play draws <= 250; measure draws/SetPass/tris AND a profiler CPU/GPU ms sample in Play on the fixed SW entry camera, and the same for a stock room (DoorViewsAndCost exists).
7. Walks (ER-37 - player moved 0 m with the editor unfocused): bring the Unity editor window to the foreground first (PowerShell: find the Unity process main window and call SetForegroundWindow via user32), then run the S->N and N->S play-routes incl. the doors (ER-33). mp4 >= 24 fps, luma < 20/255. Use this same run on one traditional job as the side-effect check for the shared tool edits (RoomStudioPlayTest/StudioRouteCheck/StudioWalkthroughRecorder).
Then re-run the full Studio validate on the final build, re-make the contact sheet (v01 | v02-final on the same cameras) and the reference sheet, and update REPORT/PROGRESS/LEDGER.
