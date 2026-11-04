# Package F — substantial repairs saved; NOT fully complete
Saved/reopened Lobby_scene; reviewed final player-height/overhead renders. [Gallery](F_review.html).
Forecourt: archived Forecourt_Polish2, nine Forecourt strips and Junction3; replaced with one stone surface, stepped rim, basalt diamonds, restrained teal inlay, two pillars and market/village/east approaches.
Clipped underlying road/ground-paint faces into new mesh assets; original terrain FBX and original paint assets unchanged.
B1 and B2 bridges plus Jetty_V3 rebuilt with Hub timber planks, open rails, posts and stone footings; old crossings archived. Eight obsolete isolated dock posts archived; upper steps retained.
Archived 20 grey ruin/shrine groups and EastTerrace/Overlook blockouts; three offending riverbank trees and submerged E26 visual path archived.
Grass: 26,726 → 21,415 points (5,311 removed); full serialized backup at REPAIR_F/Grass_before_F, inactive.
Doors: 21 physical house leaves receive Hinge_F parents; world transforms unchanged (maximum matrix difference <0.000001). Rotation/restore tests pass; existing colliders retained, no animation added.
Door inventory found no separate active temple/sanctuary/gate leaves: portal/door-wall, lintels and cave entrance mesh were preserved.
Windows: 21 actual wall openings, UVs retained, stone reveals and replacement wall mesh collision; 42 pane rays find no nearby repaired wall obstruction. Interior furniture visible in reviewed House_7 render.
Added 16 suspension supports and one dock-lantern stand without moving LIFE_Astra/PROPS_Astra props; lowered the audited market bench 1.16 m.
Validator counts BEFORE → AFTER: path problems 13 → 10; structure overlaps 2 → 0; water problem groups 4 → 0. All five spawn checks pass.
Remaining path findings: E5 temple 6, E16 temple 1, E24 protected quest pavilion 3. Validator now samples the new plaza/approach floors; its capsule obstacle checks remain intact.
345 building/prop pivot rays recorded; no house bounds-bottom gap >0.3 m. 138 above-terrain results include indoor/tabletop/hanging props; 10 origin-pivot assemblies miss terrain. See F_pivot_gaps_after.csv, not a count of actual floats.
Bounds audit: 169 broad-phase intersections, including houses containing furniture and intentional stacks. Protected H placement conflicts remain for H; not declared clean. Active valley missing/error-shader materials: 0/0.
Verification: 21 hinge rotation tests, 21 window checks, 478 crossing deck samples (0 gaps), and Play-mode CharacterController traversals across both bridges and jetty all pass.
Console: 1 UDPTransport bind error during Play (port already occupied); no C# compile errors observed. Multiplayer/full player-controller traversal not verified.
P1 STILL OPEN: eastern gorge has folded source-terrain faces. Shards remain with water, outline and CliffRocks individually off; source terrain was not reshaped because this borders the upstream channel.
Terrain diagnosis: 9,300 triangles, 0 degenerates/slivers, 4 face/averaged-normal disagreements. Exact affected face hits and camera poses: diagnostics/F_shard_faces.txt and gallery. Blender MCP unavailable here; hand off source remodelling to Claude.
Other remaining work: House_33 floating furniture and protected prop-placement conflicts; full-valley grass appearance and complete prefab-variation pass. No blanket placement randomization.
Files: PackageF.cs; ValleyBuilder.cs floor sampling; ValleyKeep.cs preservation hook; new Art/Hub/PackageF assets; Lobby_scene; diagnostics/F_* and shots/F/*.
Persistence: new geometry at scene-root REPAIR_F; preservation hook tested with regenerated bridge probe and a no-change second run. Full destructive ValleyBuilder rebuild not run.
Undo: restore Docs/Hub/backups/Lobby_scene_PrePackageF.unity; disable/remove F preservation hook when reverting. Source meshes retained; archive origins logged in diagnostics/F_changes.txt. Do not blindly rerun build stages.
Handoff: ../from-codex-F.md. External Claude handoff directory is outside writable scope. No commit, push, publish or gameplay-component removal.
