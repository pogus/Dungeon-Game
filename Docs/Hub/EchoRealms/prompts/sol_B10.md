# B10: final art polish (Guardian + Painted Sky) and remove the Echo master switch
State: commit ea966db (pushed). Load reliquary-room-builder (follow it, especially lesson 9: Blender for natural shapes and hero pieces, look before export) and shifting-reliquary. Creature rule absolute. Evidence in `evidence/B10/`; PROGRESS.md after every step.

## 1. Sleeping Guardian polish (current v14, ~6.5/10). Max 3 versions (v15-v17).
- **Levers and counterweights** are plain blocks.
  - Make them Blender hero pieces: a carved stone lever post with a bronze/iron pivot hub, a worn wooden or bronze beam with straps, and a quadrant plate with deep notches and carved marks.
  - Make the counterweights carved stone blocks with lifting rings, chains and moss.
  - The puzzle behaviour, pivots and colliders stay identical. Re-prove the offline puzzle.
- **Flat overcast light.** Add a key light onto the gate face: a soft warm sun break through the gorge top, with visible static light shafts. Give the cliffs value steps (lit vs shade).
  - Keep it within the room's own lights (ownsRoomLights, layer 4).
  - No flicker.
- **If cheap:** bolder basin clue bands, and break up the flat pale culvert covers.

## 2. Beyond the Painted Sky polish (current v04, ~7/10). Max 3 versions (v05-v07).
- **The anchor frames are boxy beige columns.** Rebuild them in Blender as elegant carved obelisk frames:
  - tapered, with mouldings, inset panels, a bronze aperture ring with engraved stops, and a weathered stone base;
  - a second variant, so the three frames are not identical.

  Keep the ring pivots, interaction points and colliders the same.
- **The cotton-ball clouds** (round puffs near the islands).
  - Replace them with soft, flattened, layered cloud banks: wispy edges, alpha or soft-particle style, painterly to match the banded sky.
  - Keep the cloud sea below and add a few long low streaks. No outline on clouds.
- **If cheap:**
  - a carved Heart dais instead of plain rings;
  - the ring sky mark reading as a ring, not a pentagon;
  - lighter toon outlines on far island undersides.

## 3. Remove the Echo master switch (user: "we don't need the old way")
- Remove the master toggle field from EchoRealmPoolSettings and every code path that checks it. Echo planning is always on. min/max/average/enabled/weight stay.
  - Keep `runSeed 0 = no plan` only as the internal path the MP room fixtures use, if they still need it. It is not a user setting.
- Update EchoRunPlanTest:
  - drop the switch-off legacy comparison;
  - keep the stats, edge cases (minus "switch off"), audit and the on-baseline;
  - re-run Stats (1000 seeds) and Edge to prove nothing changed: the same numbers as B9 (mean 2.49, 0 repeats).
- Update the shifting-reliquary skill's "Echo Realms in real runs" paragraph and the asset's tooltips.

## For both rooms (proof)
- Scorecard per version. Honest scores: the coordinator re-scores from the sheet.
- validate 12/12, temple sweep, walks, offline puzzle, Play cost within budget, and a quick two-peer smoke per room (solve once + late join).
- A before/after same-pose sheet per room.
- Point the pool settings and Integration Defs at the final versions. Delete superseded drafts (v14/v04 once the final passes).

Write commit_paths.txt (bare paths, no BOM, no '#' lines, no frame folders, no spacecustom.mat / MainMenu / _Recovery / __pycache__). Do not commit or push. Add traps to room-traps.md and update the status table.

Hand back:
- the PASS/FAIL line;
- the two scorecards;
- cost;
- the stats re-run;
- the sheet paths;
- what is still weak.
