# B8b: Sanctuary of the Stag (room 4), foundation + art + puzzle
State: commit 2fa08cb. **Load the reliquary-room-builder skill first and follow it**: the 10 lessons, the Blender-or-code table, the definition of done, and the far-field depth-layer note in the proof section. Templates: GROVE_PLAN.md, GROTTO_PLAN.md, AUTUMN_PLAN.md and the Autumn builder/PostBuild/evidence code.

**Creature rule, absolute.** The name is only a name. Make no stag, animal, antler sculpture, animal statue or animal silhouette anywhere, not even in carvings or the reflection. The theme comes from architecture, water and light.

**Own only these paths:**
- `Rooms/StudioDrafts/SanctuaryStag/`
- `Art/Environment/EchoRealms/SanctuaryStag/`
- `Scripts/Editor/EchoRealms/Stag/`
- `evidence/B8b/`
- Studio job `sanctuary_stag` (add the one CandidateFolder line)

**The fantasy (ARCHITECTURE row):** an ordinary temple door opens onto a quiet highland meadow at a cool clear morning, about 90 x 90 m. It has a still, mirror-like lake and a ring of tall carved standing stones (uprights) on the shore. Their reflections in the water show carvings that differ from the real stones. That mismatch is the clue, and it works without knowing the room's name. A shore-side seal (a carved stone disc set in the bank) is the reveal and reward. The temple shows only to a player who explores on purpose.

**Look brief:** write it in STAG_PLAN.md before building. Cover:
- the palette: cool morning, pale blue sky, soft green meadow, silver water, warm stone;
- the focal point from the south door: the stone ring across the lake;
- depth layers: near flowers and grass, mid stones and lake, far hills and mist;
- the key light on the stone faces.

The room must look clearly different from the Grove (forest) and Autumn (warm valley): open, airy and reflective.

**Puzzle on room controls** (LevelSession roomControls + IRoomControlHost; no new network path):
- 3 of the uprights have a rotating carved drum, each with 3 faces, using shape and colour; never colour alone.
- The lake reflection shows the target face for each. Do this with a reflection-only copy: a mirrored mesh under the water surface showing the target faces, not a real-time planar reflection of the drums.
- A player must look at the water to read it. The answer must be legible from the shore at 960 px.
- When all three match, the server resolves once, and the shore seal slowly lights and opens to reveal a cache. No flash.
- A wrong state does nothing harmful.

**Steps (the skill's pipeline):**
1. Plan.
2. Build v01.
3. Emission/ambient sanity render.
4. At least 2 art iterations, judged on the 960 px sheet, with Blender (looked at before export) for: uprights, drums, the seal, shore rocks, meadow flowers and grass clumps, and far hills if they are meshes.
5. Puzzle and offline test.
6. Full evidence:
   - validate 12/12 and the temple sweep;
   - walks, luma < 20/255;
   - Play cost;
   - legacy hashes 600/600;
   - same-pose sheet: both doors, hero, lake reflection, each drum state, seal reveal, solved.

A two-peer smoke run is only needed if time allows. Otherwise list it as next.

Write evidence/B8b/PROGRESS.md after every step, and commit_paths.txt (bare paths, no BOM, no frame folders; include the step logs or delete them). Delete superseded drafts at the end. Append new traps to the skill's references/room-traps.md, and update its room status table.
