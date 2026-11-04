# PACKAGE A - Repair the river near the small bridge/jetty (HIGHEST PRIORITY)
Read briefs/00_CONTEXT.md first. Reference: the user's annotated screenshot C:/Users/pontu/Pictures/Screenshots/Skärmbild 2026-11-02 234121.png (view it if you can). It shows a main timber bridge on piles over water; a small jetty/platform stub on the bank (a plank slab at the water edge); plank steps on the bank; grey spiky compute grass; and a darker water/bank boundary running FARTHER UP the river than the geometry beneath it: a flat dark teal ledge/step at the bank, as if a second water layer or a lowered terrain shelf ends abruptly. Likely area: main bridge near x 160-175, z 300-330, dock at (169, 304.2).

Task: find the actual visual cause (inspect WaterSpline, RiverSurface, terrain heights, hidden or buried meshes, dock and bridge geometry, bank terrain steps; the dark band may be a terrain shelf under shallow water, a shadow, or a second water surface). Fix it so that:
- water visibly continues through the channel under the bridge;
- there is no abrupt edge, ledge, step or overlapping surface;
- the bank to water transition is natural;
- the jetty touches water properly (or is repositioned/archived) and the steps lead to it sensibly.
Preserve the river route and source assets; keep it reversible (new mesh asset names *_V3, keep V2). The fix must survive ValleyBuilder rebuilds: put the logic into ValleyRiverFix.cs / ValleyKeep so Apply() reproduces it, or use a scene-root RIVER_Astra object.
Also fix: the one plant still below the water surface (find vegetation under the water surface), and the grey spiky compute-grass blades around the bank/steps/jetty (remove those grass points reversibly via the GrassComputeScript list, with a backup like Polish3).
Check from 4+ camera angles incl. player height and from above, BEFORE and AFTER. Acceptance: no visibly unnatural termination or ledge in the targeted area; bridges, banks and waterfall still correct.
