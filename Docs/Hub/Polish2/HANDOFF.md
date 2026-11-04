# TEMPLE_Expedition polish round 2 — UNSAVED

Lobby_scene remains dirty and was NOT saved. No portal components, terrain, river, outlines or shared materials were changed.

- Pavilion_Quest (EntityId 28098:4352), VALLEY_Reclaimed/Reused, moved from (127,61.11,356) to (161.98,59.77,356.18). Approx. 30 m along requested right vector plus 18 m along axis. Full roof footprint water clearance 46.6 m; sampled ground variation 0.41 m; no roof overlap at destination. Original pose retained as TEMPLE_Expedition/_Undo/Polish2_Pavilion_Quest_original_28098:4352 (172071:256).
- Forecourt_Polish2 (172200:256): 16 x 18 m, yaw 30.7, 288 thin 0.1 m slabs aligned to ground raycast normals. Uses original Hub_StoneRuin. No ground edits.
- Hub_StoneRuin_Warm (172076:256): in-memory material copy, tint (0.68,0.635,0.535), assigned to 121 temple renderers. No material asset saved.
- Threshold_Cyan_Polish2 (174220:256): point light at (143.8,67.1,372.9), #3FD0D8, intensity 1.6, range 9, no shadows, no animation or new emission.
- No short Vegetation GameObject instances in footprint. Recorded NONE in _Undo. Separate GrassComputeScript holder (28114:256) has 129 of 38881 grass points inside footprint. Left untouched: user specified SetActive only on Vegetation instances; asked whether narrowly masking those procedural points is allowed. Pending answer.

Verification: 140 capsule sweep segments along 28 m forecourt/stair route, radius 0.3 m, height 1.8 m, step allowance 0.32 m: zero blockers, max support rise 0.176 m. Static physics check, not a Play walk-through. Console has two pre-existing camera-tool missing-ID errors at 19:35; no new errors observed.

Before: before.png. After: after-final-verified.png. Both (122,68,340) looking at (146,76,378), 60 degree FOV, 1200x800. Earlier after images had a stale pavilion from GPUResidentDrawer cache; reinitialized that cache without changing rendering settings. Temporary capture camera removed.

Handoff stored here because this session can only write inside the workspace; C:/Users/pontu/.claude/handoffs/from-codex.md is outside permitted write roots.
