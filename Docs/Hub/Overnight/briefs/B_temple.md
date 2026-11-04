# PACKAGE B - One unified Expedition Temple
Read briefs/00_CONTEXT.md first. The user likes the front (stone facade, teal portal, monumental mood), but the newer front structure and the old Pyramid B (`temple_scene (1)`) still look like two buildings joined together. Repeated stair/terrace connection attempts failed (Connection_Polish3 is disabled for that reason). Do NOT stack more stairs and blocks.

Goal: ONE purpose-built temple: a single silhouette, a clear entrance, an integrated portal (keep HUB_KeepersCourt/Layout/Portal animated and functional, with its effects and materials), deliberate stepped terraces, a believable upper sanctuary, matching stone, carved details, coherent sides and rear, designed stairs and landings, ancient magical details. It must read well from the village approach, the river bridge, front, both sides, rear and above.

Method (your choice; justify in the report):
1. edit a mesh COPY of Pyramid B / Plane.041 in Blender via C:/Users/pontu/Tools/Guard-Blender.ps1 (cut away the conflicting front and stairs, keep the monolith body that works), or
2. build a clean new stepped body from a few large procedural meshes with proper UVs sharing the existing stone material, then archive the old one.
Archive (never delete) old pieces under `_Archive_Temple` (inactive) and keep the original `temple_scene (1)` recoverable. Remove hidden overlapping geometry; keep polycount reasonable and colliders simple. Keep everything under TEMPLE_Expedition (scene root) so rebuilds do not erase it; update Docs/Hub/keepers.json via ValleyKeep.Snapshot() if tracked objects move. Make the upper sanctuary reachable if feasible without blocking the portal.

Verify with screenshots (before/after): village approach, river bridge, front, left, right, rear, aerial. Acceptance: one convincing temple, no accidental stair/wall intersections, portal still animates.
