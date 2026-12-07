# B8d: Beyond the Painted Sky (room 6), whole room in ONE package
State: commit 67e65bf. **Load the reliquary-room-builder skill first and follow it**, and shifting-reliquary for the MP-on-one-PC recipe. Templates: GUARDIAN_PLAN.md, STAG_PLAN.md and the Guardian builder/PostBuild/evidence/Mp code. Read the Guardian scorecards in evidence/B8c and evidence/B8c2: they show what went wrong (box-stack cliffs in C#) and what fixed it (the Blender kit).

**Creature rule, absolute.** No birds, dragons, sky whales, faces or figures, not in clouds or carvings either. The theme comes from sky, light and architecture.

**Own only:** `Rooms/StudioDrafts/PaintedSky/`, `Art/Environment/EchoRealms/PaintedSky/`, `Scripts/Editor/EchoRealms/PaintedSky/`, `evidence/B8d/`, Studio job `painted_sky` (one CandidateFolder line).

## The fantasy (ARCHITECTURE row), about 95 x 95 m
A temple door opens onto a high place above the clouds at golden dusk.
- **Sky:** a banded celestial backdrop, like a painted ceiling come alive. Wide horizontal bands of warm gold, rose and deep violet, with a few large soft stars and a pale ringed planet or moon low on the horizon. It is painterly and slow, never flickering.
- **Islands:** authored islands of pale stone and grass float on a sea of clouds. The safe routes are stone bridges, stepping slabs and stairs. All are walkable and wide, with low parapets where a fall is likely.
- **Anchors:** three tall architectural projection anchors (stone obelisk frames, each holding a lens or aperture ring) stand on different islands.

It must look clearly different from the other five rooms: open, vertical-airy, warm dusk, cloud sea below.

**Falls:** check how the game handles falling out of a room today (kill volume / respawn / floor below). Use that. If there is nothing safe, add a hidden catch floor inside the envelope that returns the player to the last bridge, server-safe. Prove it in the offline test and the two-peer run.

## Quality bar (learned from rooms 4-5)
- **No greybox and no C# box stacks for natural shapes.** Before v01: write PAINTED_SKY_PLAN.md (palette, focal point from the door, depth layers, key light, shot list). Then build the Blender kit and look at each piece in Blender before export:
  - 4-6 island rock undersides: eroded, tapering, with roots and hanging moss;
  - bridge and stair pieces, the anchors, the temple-outline pieces;
  - cloud-sea layers;
  - far islands as silhouettes.

  Reuse the Guardian cliff-kit recipe (guardian_art.py) and the Grove tree atlas.
- Pre-flight trap checklist ticked in PROGRESS.md before v01.
- Scorecard (same 8 columns) on every version. Score honestly: the coordinator re-scores from the sheet, and Guardian was over-scored by about 1 point. Fix the 3 worst issues every version.
- **Target 8/10 by v06, hard cap v10.** Debug captures are `scratch_*`.

## Puzzle on room controls (LevelSession roomControls + IRoomControlHost; no new network path)
- Each of the 3 anchors has a rotating aperture ring with 3 stops. Use shape notches + carved marks, never colour alone.
- **The clue:** the sky bands carry three faint constellation-like geometric marks (abstract shapes, not figures). When an anchor's aperture points at its matching mark, a soft light beam joins it to the centre. Readable at 960 px and in grayscale.
- **All three aligned:** the server resolves once. Over ~5 s, with a sustained transition and no flash, the beams draw the glowing outline of the hidden temple in the sky. A hidden bridge then rises to a cache island.
- Wrong states do nothing harmful.

## Steps
1. Plan + pre-flight.
2. Blender kit.
3. v01 (already art).
4. Iterations with scorecards.
5. Puzzle + offline test (including the fall).
6. The two-peer run in this same package (coverage as sol_B8b2.md section 2: different peers on different anchors, wrong state, same-tick double press once, late join, look isolation, Lobby sun, door fades, luma < 20/255 including the first walk frame, ~1 s wait after teleport, plus one peer falling and returning).

## Evidence
- validate 12/12 and the temple sweep;
- walks;
- Play cost (within 250 draws / 100 SetPass / 600k tris);
- legacy hashes 600/600;
- a same-pose sheet:
  - door_S, door_N, hero;
  - the sky clue and its grayscale;
  - each anchor state, the outline drawing, the bridge rising, solved, cache;
- the scorecard table;
- two-peer films and state files.

Write evidence/B8d/PROGRESS.md after every step, and commit_paths.txt (bare paths, no BOM, no '#' lines, no frame folders). Delete superseded drafts. Add traps to room-traps.md and update the status table. Point the Integration test assets at the final version. Do not commit.

Hand back:
- the PASS/FAIL line;
- the scorecard and version count;
- cost;
- two-peer results;
- the sheet path;
- what is still weak.
