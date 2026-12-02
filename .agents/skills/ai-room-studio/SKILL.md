---
name: ai-room-studio
description: Author and revise Shirel's playable Reliquary rooms through AI Room Studio, including catalog selection, fitted Blender geometry, Unity render review and floor compatibility checks.
---

# AI Room Studio

Read [the tool contract](references/tools.md) for the plan format and runner commands. Work within the supplied Studio job. Keep existing rooms, assets, open scenes and generation pools intact.

Read [room design and play review](references/room-design.md) before planning. Start with what the place was built for, how its layout changes the player's experience, and what they can discover or affect. Design the room as a sequence of spaces, including its edges and transitions. Favor substantial routes with a reveal, decision, or change of pace along the way. For a lore room, let the location and its physical traces carry the story.

Classify the main interaction as required, an optional shortcut or discovery, or absent in a room centered on traversal or lore. Test a required interaction with the room unresolved first. Try edge routes, jumps, the lower floor, and other connected approaches. Once resolved, walk the route and check that a solo player can recover and backtrack. Give an optional mechanism a payoff worth taking the detour for. A gameplay suggestion in the plan is a design note unless a compatible Unity prefab or supported mechanism implements it.

Use the selected level's surface theme on the shell and its custom architectural equivalents. Build character into the geometry through structural features such as retaining walls, ravine edges, vaults, recesses, supports, and changes in elevation. Search catalog cards by function, scale and compatible visual style. Prefer a matching Unity prefab. Inspect thumbnails or Unity previews before locking placement. Use the Blender command when fitting or shaping geometry is otherwise impractical. Model in the temporary scene, export only the new meshes, and verify their imported axes and extents in Unity before placement. Keep source scripts with the job.

The runner calls Room Creator, builds a new candidate for each revision, renders named gameplay views, launches a separate visual review with the rendered pixels, and runs floor checks. Plan the visible architecture and circulation using the room's actual dimensions. Keep landmarks readable at player height. Use a socket door on each intended connected boundary, preserve a walkable threshold, and keep wall volumes inside the room footprint.

When reviewing, rely on the attached pixels. Judge the layout and silhouette as well as seams and materials. Name the affected view and visible feature, distinguish evidence from uncertainty, and suggest changes to geometry, placement, materials or lighting. For a revision, return a complete new plan and keep the comparison cameras. Add views when a route, join or outcome lacks evidence. The runner stops at its remaining revision budget and records unresolved findings. The floor audit verifies compatibility. Record play evidence separately for the intended route, interaction and recovery before treating a room as finished.

Inspect fitted geometry from entry, exits, both sides of major junctions, and along the player route. Check for visible interpenetration, coplanar surfaces that flicker, props lodged in walls or stairs, and obstructions in doorways or along stair and ledge transitions. Intentional embedded supports and clean masonry joins are fine. Fix visible intersections by moving, trimming or removing the offending piece and compare the same view in the next render. Include the piece and location in any finding that still needs work.


## Collision and climbing review

In the saved Unity prefab or scene, inspect every object a player reasonably expects to be solid, including imported statues, rocks, furniture, stairs, walls, roofs and bridges. Asset previews show meshes and can hide missing physics. Check for an enabled, correctly fitted non-trigger collider or an intentional compound collider. Use appropriate primitives or a static mesh collider and keep decorative effects and invisible bounds out of the movement route.

For surfaces intended to be climbed, apply the existing Climbable tag to the GameObject that owns the hit collider. Play-test contact, ledge grabs, wall slides and wall jumps with PLAYER_master. Check both socket directions and try the newly climbable walls as bypasses around closed gates or across required crossings. Record deliberate traversal exclusions. A floor audit alone does not prove prop collision or traversal.

## Puzzle trial review

For a required reasoning puzzle, give each control immediate visible feedback such as a short mechanical press and return or a sustained color change. Avoid flashing. Play-test blind enumeration as well as the intended solution. Avoid independent low-choice controls that reveal a correct choice immediately. Prefer several clue-derived settings with one shared commit, general rejection feedback, readable reset and server-authoritative state for co-op. Verify repeat attempts, reverse approaches and climb bypasses.

## Generated doorway ownership

Build each room boundary as a walkable, clear socket opening. The floor generator places one themed E-operated door per connected pair and seals unused sockets. Keep standalone preview door children under their socket's Door child so the generator can suppress them and exclude them from placement bounds. Internal puzzle gates belong in the room itself. Test the open connector from both approaches. Keep locked vaults optional until their credential can be obtained.

## Room kinds and Echo rooms

A job may set a room kind: Traditional architectural, Outdoor illusion (Echo), Natural cavern, Environmental/biome, Hybrid architectural+natural, or Custom experimental. Kinds and Echo profiles are optional starting layers, never templates; the brief and references drive the room. Compose only the layers the room needs (ground, paths, water, scatter, rock/cliff, ruins, haze, sky/backdrop, light rig, ambience, habitat markers, boundary reveal); a new biome is new data, not new code. Plan fields and the Echo check schema are in [the tool contract](references/tools.md). For a baked room, run bake -> validate (the kind picks architectural or Echo checks) -> capture -> isolated test pool, and walk the route with the real player. Never build or place creatures; habitat markers are data only.

## Ledger

After each room, add each reproducible fault, its fix and the evidence to `Docs/Hub/EchoRealms/LEDGER.md`. A fault that recurs becomes an executable check with a passing case and a deliberate failure, not more text here. Close the entry when the next room passes with the improved tool.

## Outdoor illusion lessons (B5a Forgotten Grove)

List paths in bake order: a later path overrides earlier levels within halfWidth + gradeBlend, so bake the main route last near junctions. Validation bands must follow the baked surface every 1 m; a band interpolated between sparse knots floats over blends. A deck or bridge is a feature, not Ground: split the continuity band at it. Shell door frames show through a collar opening; line the reveal and keep 2.8 m clear. Capture requests need `plan.views` with grounded eyes, or only a default entrance renders. The play-route harness leaves Skyline unsealed, so void through open sockets there is a harness artefact; judge shell leaks with the sealed Studio ID sweep. Capture the Studio window from its own back buffer (`ForgottenGroveWindowGrab.Grab`), never from screen reads.
