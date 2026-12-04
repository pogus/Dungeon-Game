
# B5b-1f: confirm the Grove cost in Play, then the Blender rock pass
State: commit c83b462, validate 11/11, walks pass. The MCP approval dialog is closed (12-04 ~08:00). Before every Play step, check that no `ConnectionApprovalDialog` EditorWindow is open (Resources.FindObjectsOfTypeAll). If one is, stop the Play steps and report; never close it yourself. Read the end of evidence/B5b1/PROGRESS.md and LEDGER ER-42..49 first.

1. **Play re-measure.** Use the same SW pose, focus the Game view (ER-46 trap), 240 frames, Profiler on only for that window. Measure Grove and stock 0010. Budgets: SetPass <= 100, tris <= 600k. If either is over, atlas or merge the tree materials (worth -28 SetPass in the experiment), then trim plant density. Re-measure until both pass.
2. **Blender pass.** Use the blender skill and mcp__blender__*, and check the socket is live first. Model these hero meshes with real erosion: rounded, undercut, with a talus/scree foot and no flat-cut tops.
   - (a) Rim rock: 3-4 modular eroded escarpment pieces that replace the stacked-block "battlement" look of the rim strata masses.
   - (b) West inlet pillars: rebuild them as rock that flares into a scree/root foot following the cross-slope, so they visibly rest on the ground (ER-49).
   - (c) Overlook parapet: a weathered top with broken edges.

   Export FBX into Assets/_Game/Art/Environment/EchoRealms/ForgottenGrove/Meshes/Blender/. Keep the .py source next to each file. Check scale, axes and winding. Wire the meshes into ForgottenGroveLook so they come from the tool, not by hand. Use the FantasyLandscape rock texture with triplanar or a good UV. Keep tris within budget, with LODs where it pays.
3. **Rebuild and check.** Delete v02-built.json, then rebuild, PostBuild, run full validate (must be 11/11) and RecordOrbitClearance if needed. Capture the same 11 views and make before/after sheets (c83b462 vs now) for the rim, the west inlet and the overlook. Re-measure the Play cost once more.
4. **Update** PROGRESS, LEDGER and commit_paths.
