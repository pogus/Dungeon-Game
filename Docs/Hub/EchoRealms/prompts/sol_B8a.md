# B8a: Eternal Autumn (room 3)
State: commit f6aa1c8. Grove (v02) and Grotto (v14) are done. Read:
- ARCHITECTURE.md: the Eternal Autumn row and the capability matrix;
- PHASE_B_PACKAGES.md: the B8 row;
- GROVE_PLAN.md and GROTTO_PLAN.md as templates;
- LEDGER;
- the B7a2/B7b/B7c known issues and skill traps (emission GI flags, material normalisation, shared materials across versions, no raw frame folders in evidence).

The creature rule is absolute.

**Own only these paths:**
- `Rooms/StudioDrafts/EternalAutumn/`
- `Art/Environment/EchoRealms/EternalAutumn/`
- `Scripts/Editor/EchoRealms/Autumn/`
- `Docs/Hub/EchoRealms/evidence/B8a/`
- Studio job `eternal_autumn`

Shared tools get only additive, generic changes, with proof. Reuse the room-control path (LevelSession roomControls + IRoomControlHost) for the controls; don't add a new network path.

**The fantasy:** an ordinary temple door opens onto an endless autumn valley at golden hour, about 85 x 70 m. It has a warm low sun, layered falling leaves (slow; no flicker), copper and crimson trees, leaf drifts, a stream or still pond reflecting the orange sky, and old stone braziers. The temple shows only to a player who explores on purpose. Its look must be clearly different from the Grove: warm, low-angle, long shadows, hazy distance.

**Puzzle (from ARCHITECTURE):** steady brazier shutters set by glyphs reveal a route marker or a cache.
- There are 3 braziers. Each has a shutter a player can rotate through 3 positions, and each position shows one glyph.
- The target glyphs are shown somewhere a player has to read.
- When all three are set, the server resolves once and reveals a route marker or cache (TempleRoomAction reward hook).
- "Steady" means no flicker: brazier light changes fade slowly (≥ 0.4 s, no flashing).

**Steps:**
1. Write AUTUMN_PLAN.md: layout, route, sightlines, reveal, light plan and budgets (SetPass ≤ 100, tris ≤ 600k, draws ≤ 250).
2. Build it with the Studio and bake pipeline:
   - fitted envelope hiding the walls and ceiling;
   - terrain with leaf drifts;
   - water through the water contract, if you use any;
   - sized camera volume, ownsRoomLights;
   - its own light rig inside the footprint.
3. Art through Blender MCP (load the blender skill): autumn tree family (atlas), braziers, leaf cards, rocks and ruins. Use URP Lit-compatible materials and RealtimeEmissive where things glow.
4. Puzzle as above, built in PostBuild so a rebuild keeps it.
5. **Evidence:**
   - validate (all checks) and a seam/reveal sweep;
   - two-direction walks with luma < 20/255;
   - Play cost;
   - same-pose shots at ≤ 960 px (both doors, the hero view, braziers in each state, the glyph source, the reveal) and a contact sheet;
   - offline puzzle test, plus a two-peer smoke run (solve once on both, late join);
   - legacy hashes 600/600.
6. Judge each iteration on the 960 px sheet. At least 2 art iterations. Does it read as a magical autumn valley from the door, at phone size?

Write PROGRESS.md (evidence/B8a/), the LEDGER and the skill traps. commit_paths.txt must be bare paths, no BOM, with no raw frame folders: encode them to mp4 or a sheet, then delete them.
