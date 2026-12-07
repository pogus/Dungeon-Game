# B8c: The Sleeping Guardian (room 5), whole room in ONE package
State: commit 5f8aa26. **Load the reliquary-room-builder skill first and follow it** (lessons, Blender-or-code table, definition of done, room-traps.md), and shifting-reliquary for the MP-on-one-PC recipe. Templates: STAG_PLAN.md, AUTUMN_PLAN.md and the Stag/Autumn builder, PostBuild, evidence and Mp code.

**Creature rule, absolute.** No guardian, giant, statue, face, body, sleeping figure or creature silhouette anywhere, not in carvings or rock shapes either. The "sleeping guardian" is the dormant temple machine itself.

**Own only:** `Rooms/StudioDrafts/SleepingGuardian/`, `Art/Environment/EchoRealms/SleepingGuardian/`, `Scripts/Editor/EchoRealms/Guardian/`, `evidence/B8c/`, Studio job `sleeping_guardian` (one CandidateFolder line).

## The fantasy (ARCHITECTURE row), about 60 x 70 m
A temple door opens onto an overgrown runoff ruin in a damp green gorge after rain: moss-covered stone channels, a dry sluice basin, ivy on broken walls, a thin waterfall high on the far side. A dormant stone regulator (a huge sluice gate with counterweights) sits in the middle. Restoring it makes water run through the channels: that is the "guardian waking". It must look clearly different from Grove (forest), Grotto (cave), Autumn (warm valley) and Stag (open lake): enclosed, vertical, wet, green-grey, dramatic shafts of light from above.

## Quality bar: fewer versions, higher score
The user's verdict on Stag: 12 versions for 6.5-7/10 is not good enough. Target **8/10 by v06, hard cap v10.** Rules:
1. **No greybox v01.** Before the first capture: write GUARDIAN_PLAN.md (palette, focal point from the door, depth layers, key light, a shot list), then build the Blender hero meshes (regulator gate, counterweights, channel segments, sluice basin, broken walls, gorge cliffs) and look at each in Blender before export. Reuse proven kits instead of rebuilding: the Grove rock/cliff pieces and tree atlas, Autumn pond bank, Stag shore stones/reeds/flower clumps.
2. **Pre-flight checklist** before v01: tick every trap in room-traps.md that applies (emission GI flag, shader ambient, outline black dots, route clipping, far-field depth layers, neighbour RoomLights reach). Write the ticks in PROGRESS.md.
3. **Scorecard on every version.** After each 960 px sheet, score 0-10 for: focal read from the door, depth/far field, materials, light, ground/dressing, clue legibility, outdoor illusion (no shell visible), difference from other rooms. Write the total, the 3 worst defects and the fix for each. Fix all 3 in the next version. A version that does not raise the score: say why and change approach, don't polish the same thing.
4. Debug or test captures are not versions: name them `scratch_*`.

## Puzzle on room controls (LevelSession roomControls + IRoomControlHost; no new network path)
- 3 counterweight levers along the channel, each with 3 notched positions (shape notches + carved marks, never colour alone).
- The clue: dry water-stain lines on the basin wall show the old water level each channel needs (high, middle, low). Readable from the basin floor at 960 px, grayscale too.
- All three right: the server resolves once, the sluice gate slowly lifts, water fills the channels over ~4-6 s (slow, no flash), and a cache behind the old waterfall becomes reachable. Wrong states do nothing harmful.

## Steps
Plan + pre-flight, hero meshes, v01 (already art), iterations with scorecards, puzzle + offline test, then **the two-peer run in this same package** (same coverage as sol_B8b2.md section 2: different peers on different levers, wrong state, same-tick double press once, late join, look isolation, Lobby sun, door fades, luma < 20/255, ~1 s wait after teleport).

## Evidence
validate 12/12 and temple sweep, walks, Play cost (within budget), legacy hashes 600/600, a same-pose sheet (door_S, door_N, hero, basin clue + grayscale, each lever state, gate lifting, water flowing, solved, cache), scorecard table per version, two-peer films + state files.

Write evidence/B8c/PROGRESS.md after every step, and commit_paths.txt (bare paths, no BOM, no '#' lines, no frame folders). Delete superseded drafts. Add new traps to the skill's references/room-traps.md, update its status table. Hand back: the PASS/FAIL line, final score, version count, cost numbers, and the next fixes.
