# PACKAGE F - Remove major visual artifacts
Read briefs/00_CONTEXT.md first. Inspect and fix in priority order:
1. black cliff shards / malformed terrain geometry (dark spiky streaks at cliff feet that persist with the water disabled; find the cause: inverted normals, degenerate triangles, outline-shader black ground, cliff rock instances);
2. broken spiky grey compute grass on banks, paths and buildings (trim the points reversibly with a backup);
3. floating structures/foundations (raycast every building/prop pivot to the terrain, report gaps over 0.3 m, fix with foundations/skirts/local lowering);
4. overlapping props (bounds overlap check; nudge or archive);
5. unfinished materials (pink, missing, flat grey: use shared URP materials);
6. awkward terrain-to-building transitions (skirts, stone footings, paths);
7. broken riverbank details;
8. obviously repeated prefabs (vary scale, rotation, variant).
Preserve systems; where something is genuinely broken, disable it reversibly. Do not remove gameplay components. Re-run the ValleyBuilder validators if available (menu Tools/Reliquary/Valley/...) and report counts before and after.

## F2 additions after the user's review (11-03) - modelling items, Astra owns these
Look at Docs/Hub/Overnight/user_feedback/01..15.png first (placement items are Claude's package H; do not touch LIFE_Astra/PROPS_Astra placement).
a) Remake the jetty (V3, shot 08) and the main bridge (shot 09) in the art style of the temple/village (wood planks with the Hub wood material, posts, rails, matching stone footings), one material family, no purposeless props; keep the crossing walkable and keep the archive/rollback habit.
b) Any grey flat primitive block left in the valley (ruins, shrines, wells, wedges, slabs next to the temple wall; shots 10-13,15) must be replaced with proper models or archived.
c) The hard-edged sand square at the temple front (shot 15): soften it or remove it.
d) For floating structures use a raycast gap check as written above and fix gaps over 0.3 m.

## OVERRIDE 11-03 20:50 - temple forecourt (user_feedback/27.png, also shots 15, 24, F2c)
Do NOT "soften" the sand square. REBUILD the whole space in front of the temple stairs as ONE designed tribal forecourt: today a green tiled paving floor with black grid lines (z-fighting) has a flat beige sheet laid on top of it with green shards poking through. Find what both are (old ground paint / plane / Polish3 leftovers / generator output), archive them, and build a single paved plaza that fits the temple: patterned stone paving in the Hub stone materials (step-fret / diamond / concentric motif, inlaid teal glyph lines used sparingly), clean edges, integrated with the temple stairs, flanking pillars or braziers, a stone rim that meets terrain with no gap, and path connections to the market and village. No overlapping coplanar surfaces anywhere in it. Judge it at player height and from above.

## PREP (Claude Opus, read-only, 11-03 21:00): read Docs/Hub/Overnight/prep/audit.md first (measured facts: every window has a solid wall 0.08 m behind it, 23 floating props, 20 grey ruin groups, forecourt = Forecourt_Polish2 paving cubes + Paths/Forecourt-4..4 strips with VB_Plaza material), then prep/kits.md (real asset paths, 30 interior layouts, outdoor scenes, window fixes) and prep/shots.md (camera poses for the 27 user shots; 8 are only representative). Do not re-search the library or re-measure.

## ADD 11-03: door pivots
For EVERY door in the valley (houses, temple, sanctuary, gates): move the transform pivot to the hinge edge (a parent/pivot object at the hinge, door mesh as child, world position unchanged) so an open/close rotation turns around the door edge. Do not add animation; report the count and keep colliders working.
## ADD 11-03: window fix
Audit says each window sits 0.08 m in front of a solid wall: cut real openings (or hide the wall patch and add an interior backing) so you can see into the house; choose the cleanest option from prep/kits.md.
