# Phase 2 build: route check upgrade + Keeper's Cache candidate v01

Builder: Claude (Opus), 2026-11-28, taking over from Codex Astra. Spec: `prompts/astra_phase2.md` Parts 1-2.
Nothing committed. The active pools, `lockDeadEndVaults`, `KeepersCache_Room.prefab` and its definition are unchanged
(all 9 files in `phase2-protected-hashes.json` re-hashed: identical). Console: 0 errors at the end. Play is stopped.

## Summary (12 lines)
1. `UnresolvedRouteCheck` now models real E-reach (2.5 m flat, |dy| <= 3 m, any point of a jump), one-way drops and lowest foot height.
2. New findings: FAIL STAIRCASE, FAIL GROUND BYPASS, FAIL NO BENEFIT, BRUTE FORCE, OPTIONAL BENEFIT; bypass counts only from `approachFrom` sockets.
3. All 17 story rooms re-run (`route_check_all.md`): 13 PASS, 4 FAIL.
4. Caught: OfferingBalance (crossing reachable unsolved, 18.3 m), RootboundGate (NO BENEFIT, saves 0.00 m), KeepersAscent (STAIRCASE + GROUND BYPASS, walk 24.9 m).
5. Also caught: SplitArchive (crossing reachable unsolved 28.8 m; brute force). KivaroChapel false positive fixed with intent `revealPayoff`.
6. Keeper's Cache candidate v01 built by `KeepersCacheCandidateBuilder` (menu Tools/Reliquary/Rooms/Build Keepers Cache Candidate v01), fully re-buildable.
7. Story: pull the rope ring -> climb the shelf stack -> break the jar seal on the 3.45 m deck -> press the floor seal -> grille rises -> open the chest.
8. Each ward fades in one leaf of the vault emblem (root, leaf, seed) over 2.5 s (`IndicatorFade`, smoothstep, no pulse or flicker).
9. Route check v01: PASS. Chest unreachable unsolved from both sockets; jar ward lowest press foot 3.45 m (needs >= 3.0).
10. Real traversal (PLAYER_master + CameraFollow): main route PASS (all 4 prompts, both sockets); bypass run PASS (grille jump blocked at x 3.80, fall off the shelf and re-climb).
11. Isolated floor audit (Level01 config, 3 seeds): PASS 3/3 after fixing two vines that stuck out of the footprint.
12. Chest reward event left EMPTY (all four `onAuthoritativeResolve` lists are empty); the user decides the reward.

## Part 1: route check
- Code: `Assets/_Game/Scripts/Editor/Room/UnresolvedRouteCheck.cs` (Astra's, extended). Self-test `UnresolvedRouteCheckTests.Run` passes.
- Table: `Docs/Hub/RoomStories/route_check_all.md`; progress log ends with COMPLETE (`route-audit-progress.txt`).
- Intent edits (Library/RoomStudio/<job>/phase2-route-intent.json): `approachFrom ["Socket_South"]` on required-crossing rooms (jobs 01, 04, 07, 10, 11, 12); BrokenFlume role none + jumpRouteRequired; KeepersAscent jumpRouteRequired; KivaroChapel revealPayoff.

| Room | Status | Why |
|---|---|---|
| KeepersAscent | FAIL | STAIRCASE (all rises < 1.0 m) + GROUND BYPASS (walk-only 24.9 m) |
| OfferingBalance | FAIL | South->North crossing reachable unresolved (18.3 m) |
| RootboundGate | FAIL | NO BENEFIT: gate saves 0.00 m, guards nothing |
| SplitArchive | FAIL | crossing reachable unresolved (28.8 m); BRUTE FORCE 2 wrong controls free |
| KivaroChapel | PASS | revealPayoff: its latch is a reveal, not a shortcut |
| Others | PASS | Sealwrights / IntakeLedger flagged BRUTE FORCE (info), Watchers saves 3.7 m, Floodgate 1.3 m |

## Part 2: Keeper's Cache candidate v01
- Prefab: `Assets/_Game/Rooms/StudioDrafts/20261128000000000000000000000002/v01/Studio_Room.prefab`
- Definition: `.../v01/Definitions/Studio_Room_Def.asset` (copy of the active one; name "Keeper's Cache (candidate v01)", tags [Puzzle] instead of [Vault]).
- Generated: `.../v01/Generated/` (Cache_M_* materials, `Cache_Meshes.asset`).
- Builder: `Assets/_Game/Scripts/Editor/Room/KeepersCacheCandidateBuilder.cs` (reads the active prefab with LoadPrefabContents, never saves it).
- Runtime: `Assets/_Game/Scripts/Gameplay/IndicatorFade.cs` (new component; no existing serialized fields changed).
- Concept match (`concepts/04_Keepers_Cache.png`): banded plank door with two iron rings on the west wall; dense stripped shelves with jars, cloth, rope and dust marks; big storage jar and two broken jars with shards; curved flagstone aisle with a spur to the vault; arched vault alcove with torches, candles, chest on a two-step dais and a carved leaf emblem; green vines.
- Collision: only the shelf stack (upper tier + counter step) is Climbable; every other collider was untagged so the vault sides and walls give no wall-jump bypass. Shards, vines and emblem glow have no colliders. The grille BoxCollider is 3.52 m tall and the vault is roofed at 4 m.

### Three results, kept separate
1. Idle launch (edit mode, no Play): builder runs clean, prefab and definition saved, console 0 errors; route check v01 PASS (`Library/RoomStudio/20261128000000000000000000000002/v01-unresolved-route.md`).
2. Structural audit: isolated floor audit Level01, 3 seeds: PASS, candidate present 3/3, 0 overlaps, 0 bad sockets, 0 wall holes (`.../floors_studio.csv`). First attempt FAILED 0/3: two vines pushed the mesh footprint past z -8 / x -9, so the end room could not attach; fixed by moving them.
3. Real traversal (PLAYER_master in Play, scripted input): main route PASS, bypass route PASS (`v01-route-check-main.txt`, `v01-route-check-bypass.txt`).
   - FAIL worth knowing: on one of four scripted counter-to-deck jumps (1.75 m rise, launched with no settle) the player fell back to the floor. It worked every time with a 0.3-0.6 s settle. A human will likely need a second try; consider lowering the deck to ~3.2 m or adding a mid step.
   - Out-of-order presses are impossible by construction (an action with an unresolved prerequisite offers no prompt); not separately play-tested.
   - Not tested: climbing the alcove sides with ledge grab from the shelf (9 m away, sides untagged); two-player co-op; network authority of the wards.

### Captures (same camera before/after, Temple theme, RoomStudioTools.Capture)
`Docs/Hub/RoomStories/captures/cache/` before_entrance, after_entrance, before_interaction, after_interaction (rope + jar wards resolved), before_payoff, after_payoff (all wards resolved, grille up, chest open).
After_entrance review: warm, no magenta. Fixed during review: Nordic S_Main props rendered magenta in Studio captures (remapped to URP Lit room materials), pale stone shelf uprights (now wood), grey vines (now green).
Remaining look issues: the aisle flagstones still read grey-blue in capture lighting; the sealed jar (Vase_03 at 0.6 scale) is small from the floor.

### For the user to decide / try
- The chest reward (event is empty).
- Whether to swap the active KeepersCache for v01 (not done; it needs the pool change you approve).
- Play it by hand: rope ring (west wall, south end) -> jump onto the counter -> deck -> E at the jar -> drop -> floor seal by the banded door -> chest.

## Keeper's Cache v02 (2026-11-28, Fable review fix pass)

v01 is untouched (all 28 files hash-identical before/after). The active `KeepersCache_Room.prefab`, its definition, the pools and lockDeadEndVaults were not touched. Nothing committed.

- Prefab: `Assets/_Game/Rooms/StudioDrafts/20261128000000000000000000000002/v02/Studio_Room.prefab`, definition `.../v02/Definitions/Studio_Room_Def.asset` ("Keeper's Cache (candidate v02)").
- Builder: `KeepersCacheCandidateBuilder.Build("v02")` (menu entry for v01 and v02; v01 output path and content unchanged). Captures: `KeepersCacheCandidateBuilder.CapturesV02()`.
- Tooling: `StudioRouteCheck` stops now log the TraversalMotor states seen (`traversal LedgeHang>Climb`) and accept `jumpWhenHanging` (let go of the stick, hang 0.4 s, press Space = climb). New `StudioWalkthroughRecorder` (arm, then Play: Camera.main to 1280x720 PNGs at 30 fps of game time + an ffmpeg concat list).

### What changed (Fable issues, in fix order)
1. Emblem (issue 1): moved to the OUTER west face of the arch spandrel (x 3.985, centre y 4.86, above the keystone), facing the aisle, parts 1.35x, medallion r 1.0. Leaf has two side leaflets. Brass motifs beside each part: rope coil (root), jar (leaf), ringed seal (seed). Each part glows in per ward (IndicatorFade). A plain carved copy stays on the vault back wall. Matching shapes carved at each ward: brass root on a taller plate above the rope peg, a leaf on a wax tag hanging from the jar lid, a brass seed glyph in the floor seal (new darker seal stone).
2. Vines (issue 2): they were never S_Main; v01 had flattened them to plain green. v02 keeps the Synty leaf atlas through `Hub_Vine.mat` (same texture, green tint). Arch vines moved clear of the emblem.
3. Jump fix: counter top 1.62 m deep (x -5.42..-3.8), contrasting timber lip on the deck edge (visual only).
4. Jar (issue 5): Vase_03 at 0.95 (lid at 4.91 m), steady warm light on it; interact point y 4.2.
5. Payoff frame (issue 4): arch ring, keystone, imposts and dais take the theme wall surface; torches smaller (0.6), higher and out at the jamb edges; torch lights follow.
6. Aisle (issue 3): two columns of ~0.8 x 0.6 flags with staggered joints and 4 cm grout gaps along the curve, 10 % darker paving, a paired-flag spur to the vault, 8 moss strips.
7. Kept seed (issue 6): a seed on a small stand inside the chest, `resolvedIndicator` of "Open chest", fades in over 3 s (smoothstep, no flashing). `onAuthoritativeResolve` (the reward event) is still EMPTY.
8. Door (issue 7): the cloth now lies at the door's foot over the seal rim; new `v02_door` capture.

### Three results, kept separate
1. Idle launch (edit mode): build clean, prefab + definition saved, console 0 errors. Unresolved route check: **PASS** (`Library/RoomStudio/20261128000000000000000000000002/v02-unresolved-route.md`): chest unreachable unsolved from both sockets (resolved 6.64 / 13.14 m), sockets connected both ways, jar ward only reachable from the deck (lowest foot 3.45).
2. Structural audit: isolated Level01 floor audit, 3 seeds: **PASS**, 3/3 end room, 0 overlaps, 0 bad sockets, 0 wall holes (`.../v02-checks/floors_studio.csv`).
3. Real traversal (PLAYER_master, CameraFollow, scripted input):
   - Main route **PASS**: all 4 prompts (rope, jar, seal, chest), both sockets (`v02-route-check-main.txt`).
   - Bypass + fall/retry **PASS**: grille jump blocked at x 3.80 before solving, fall off the deck, re-climb, grille still blocks at the end (`v02-route-check-bypass.txt`).
   - Counter -> deck with **no settle** (settleBeforeJump 0 on both jumps): **4/4 PASS**, twice (`v02-route-check-deck4.txt`, `-deck4-run1.txt`). The instrumented run shows plain jumps, no ledge grab needed.
   - Ledge grab (short 0.05/0.1 s jump at the deck face, hang, Space): **4/4 PASS**, `LedgeHang>Climb` each time, one with a shimmy first (`v02-route-check-ledge.txt`).
   - FAIL worth knowing: the first ledge-grab run timed out. Holding the stick toward the target while hanging made the player shimmy to the deck corner (-5.91, 1.96, -1.80) instead of climbing. That was the test driver (now lets go of the stick first), but a human holding a diagonal while hanging can do the same.
   - Not tested: two-player co-op, network authority of the wards, a human with keyboard.

### Captures (`Docs/Hub/RoomStories/captures/cache/`)
`v02_entrance`, `v02_interaction` (rope + jar resolved), `v02_payoff` (all resolved, seed lit), `v02_door` (new eye at (-2.6, 1.65, 6.0); the v01 eye now sits inside the wider counter), `v02_emblem` (eye 1.6 m on the aisle at x 0.2).
Review: the emblem reads clearly from the aisle at 1.6 m (medallion, root/leaf/seed, three motifs). The jar shows over the deck edge. Seed visible in the open chest.
Remaining look issues: the Hub_Vine tint reads dark grey-green in capture light; the flagstones are grey against the warm floor (by intent, 10 % darker paving); the emblem glow is shown at full in captures (edit mode skips the fade).

### Walkthrough video
`Docs/Hub/RoomStories/captures/cache/v02_walkthrough.mp4`: the main-route run recorded from the follow camera, H.264 1280x720 30 fps, 38.4 s (51.8 s of play at 1.35x). Frames deleted. One hard camera cut at 22.5 s (the route's snap-behind before the floor seal), no repeating brightness changes.

### For the user to decide / try
- The chest reward (event still empty).
- Swap the active KeepersCache for v02 (needs your pool change).
- Play it by hand, especially the counter -> deck jump and hanging on the deck lip.

## Keeper's Cache v03 (2026-11-29, composition + light pass, no mechanic changes)
Built by `Tools/Reliquary/Rooms/Build Keepers Cache Candidate v03` into `Assets/_Game/Rooms/StudioDrafts/20261128000000000000000000000002/v03/`. v01 and v02 are untouched (the v03 code is gated by `V3`).

### What changed
1. Focal read (concept 04): the vault south side wall now has a barred window (x 5.3..7.5, y 0.85..2.15, grate bars plus one box collider), two iron lanterns on the vault arch, and a warm arch glow. The two store barrels moved against the east wall so the window shows from the entrance. New capture `v03_entrance_focal` (eye (0, 1.6, -7), target (2, 1.5, 3)).
2. Light: darker room (studio ambient (.27, .245, .22), directional studio fills off), warm lantern pools (shelf stack, rope ward, door, vault arch), and one cool daylight shaft: a broken ceiling opening at (0.9, 6, -1.3), a static crossed-plane shaft at alpha 0.035, and a soft-shadow spot (.72, .84, 1). All lights are steady: no flicker, no animated intensity.
3. Path: warm bevelled cobbles (three warm tones) laid along a bend toward the vault (peak x 1.55 at z 2.5), with edge stones missing or shrunk, a mossy bed, dirt drifts, about 140 leaves, two leaf piles and a short spur to the vault arch. The first broken jar moved off the path.
4. Storeroom density: rope, cloth stacks, crate, jugs and jars on the shelf stack. Upper works: posts and a beam at y 5.86, braces, high bracket shelves at y 5.0 with jars, jug and rope. Store shelf clutter, a rope loop on an iron hook on the east wall (8.42, 2.42, -6.55), and pot shard clusters. Solid props have fitted colliders. Shards, leaves and dirt are flat and have none. Route stops are clear (the traversal below passes with the same stops as v02).
5. Blue rectangle in the north doorway: the studio camera clear colour (`RoomViewBackground` .19/.23/.29) seen through the open Socket_North (proven with a magenta background test). It is studio-only: in a floor, a neighbour room or the seal fills the socket. v03 captures and the play scene add dark, collider-free socket backdrop stubs, studio-only. They are not in the room prefab.

### Capture method change
`PreviewRenderUtility` (RoomStudioTools.Capture) ignores point lights and textures on URP Lit props, so the v02-style stills were misleading for a light pass. The v03 stills are rendered by a real camera in the isolated StudioPlayTest scene during Play (`KeepersCachePlayCapture.cs`). The actions are solved through `Interact()` for interaction and payoff. Report: `Library/RoomStudio/20261128000000000000000000000002/v03-play-captures.txt` (PASS, 4/4 actions solved).

### Three results, kept separate
1. Unresolved route check: **PASS** (`.../v03-unresolved-route.json`).
2. Structural audit, isolated Level01 floor audit, 3 seeds: **PASS**, candidate in 3/3 floors, 0 overlaps, 0 bad sockets, 0 wall holes, 0 unreachable (`.../v03-checks/summary_studio.csv`).
3. Real traversal, main route rerun once (PLAYER_master, scripted input): **PASS**. All 20 stops and all 4 prompts (rope, jar, seal, chest), deck climb included (`.../v03-route-check.txt`). The bypass, deck and ledge variants were not rerun; v03 did not touch the deck, counter or grille. Ignore `v03-traversal.txt` (0 m travelled, 01:46): it is a stale file from an aborted attempt.

### Captures (`Docs/Hub/RoomStories/captures/cache/`)
`v03_entrance`, `v03_entrance_focal`, `v03_interaction`, `v03_payoff`, `v03_door`, `v03_emblem`. Review: the lit vault arch, the window and the cool shaft lead the eye from the entrance, and the north doorway now reads dark, not blue. Remaining look note: the cobbles read neutral-grey under the dim ambient, warmer only where the lantern light falls on them.

### Walkthrough video
`Docs/Hub/RoomStories/captures/cache/v03_walkthrough.mp4`: main-route run, H.264 1280x720 30 fps, 38.4 s (51.9 s of play at 1.35x). Frames deleted. The largest frame-to-frame brightness change is 10.8/255, on a single frame: the route's camera position cut. No repeating brightness changes, no flashing.

### Findings for the game (not changed here)
- The in-game Lobby trilight ambient (sky .5/.64/.68) is much brighter than the v03 studio look and may wash out darker rooms like this one in a real floor. The v03 look uses ambient (.27, .245, .22) and turns the directional fills off.
- Incident: a `//` comment pasted mid-line swallowed code in the builder. The editor kept running the last good assembly, and Play requests were silently cancelled (ExitingEditMode -> EnteredEditMode) until it was fixed. Check `EditorUtility.scriptCompilationFailed` when Play will not start.

### For the user to decide / try
- Swap the active KeepersCache for v03 (needs your pool change).
- Walk it by hand in a real floor, to judge the ambient there against the studio look.

## Keeper's Cache v04 (2026-11-29, user review 11-29 + Dressing Audit)
Built by `Tools/Reliquary/Rooms/Build Keepers Cache Candidate v04` into `Assets/_Game/Rooms/StudioDrafts/20261128000000000000000000000002/v04/`. v01-v03 are untouched: the v04 code is gated by `V4`, and v03 rebuilds the same as before.

### What changed
1. C1, rope coil: replaced by a root lever on a bronze wall plate. The arm swings 100 degrees down onto a rest stop and stays there (tip travel about 0.9 m). There is no loose coil now. The action name ("Rope ring ward") and group path stay, so routes and captures keep working. New prompt: "Pull down the root lever".
2. C2, decorative door: the banded door group (leaf, posts, straps, cloth, vine) is gone. The floor seal stays. The room's only doors are its sockets now.
3. C3, emblem vs arch: the medallion is raised 0.14 m and scaled to 0.85, so it has about 0.36 m of clear wall above the arch ring and keystone.
4. Other Dressing Audit findings:
   - The kept seed sits below the closed lid.
   - Shelf goods sit on the measured board tops (0.73/1.12/1.52), at 85% size so they clear the board above. Crates and rope that floated at 1.8 m are on the top board, or removed.
   - The two high jars that went through the upper braces are removed, and so is the loose-stranded vault side vine.
   - The grille bands now reach into the jambs (no 2 cm gap that read as snapping).
   - All ward and seed payoff fades take 0.4 s (they were 2.5-3 s, only 10% visible at 0.5 s).

### Dressing Audit (new, `Assets/_Game/Scripts/Editor/Room/DressingAudit.cs`)
Checks floating, overlap/z-fight, door off socket, stair to nowhere, and action with no visible result within 0.5 s. RoomStudio ReadyToApply now also needs a current Dressing Audit PASS.
- v03 FAIL (4/12/1/0/8). **v04 PASS (0/0/0/0/0).**
- The table for all three candidates, and which of the user's issues it catches (L3 roots and debris are NOT caught), is in `dressing_audit_all.md`.

### Three results, kept separate
1. Unresolved route check: **PASS** (`.../v04-unresolved-route.json`).
2. Structural audit, isolated Level01 floor audit, 3 seeds: **PASS**, candidate in 3/3 floors, 0 overlaps, 0 bad sockets, 0 wall holes, 0 unreachable (`.../v04-checks/summary_studio.csv`).
3. Real traversal, main route (PLAYER_master, scripted input): **PASS**, all 20 stops and all 4 prompts (`.../v04-route-check.txt`). The bypass, deck and ledge variants were not rerun.

### Captures (`captures/cache/`)
- Stills: `v04_entrance`, `v04_entrance_focal`, `v04_interaction`, `v04_door` (the empty wall where the door was), `v04_emblem` (medallion clear of the arch), `v04_payoff`, and new `v04_lever` / `v04_lever_pulled` (C1 before and after).
- Walkthrough: `v04_walkthrough.mp4`, H.264 1280x720 30 fps, 38.4 s (51.8 s of play at 1.35x). The largest frame-to-frame luma change is 8.6/255, on a single frame (the route's camera cut). There is no flashing.
- Contact sheet: `v04_walkthrough_sheet.jpg`, 16 frames, reviewed. I saw nothing floating or interpenetrating. The doorways show the blue studio clear colour, because the route scene has no backdrop stubs; this is studio-only.

### For the user to decide / try
- Swap the active KeepersCache for v04 (needs your pool change).
- Pull the lever by hand: check that the 0.65 s swing feels right, and whether you would like a sound.
