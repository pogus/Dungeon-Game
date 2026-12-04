# B7a: Crystal Grotto foundation (room 2)
State: commit 8c922ff. Read PHASE_B_PACKAGES.md (B7 row), ARCHITECTURE.md (Crystal Grotto row, capability matrix, camera-scoped sky), GROVE_PLAN.md (use it as the template for a GROTTO_PLAN.md), the LEDGER and the B6b known issues in evidence/B6b/PROGRESS.md. The creature rule is absolute: no creatures, statues of creatures, or placeholders.

Own only these paths: `Rooms/StudioDrafts/CrystalGrotto/`, `Art/Environment/EchoRealms/CrystalGrotto/`, `Scripts/Editor/EchoRealms/Grotto/`, `Docs/Hub/EchoRealms/evidence/B7a/`, plus a Studio job `crystal_grotto`. Shared tools (RoomStudioTools, validators, EchoCameraLook) get only additive, generic changes. Never touch live pools.

The fantasy: an ordinary temple door opens onto a cave vault, about 55 x 65 m. It has a turquoise pool, damp layered wall strata, and crystal clusters that give off light. The temple shows only to a player who explores on purpose (for example, a squared-off masonry seam behind a crystal curtain).

1. **Write GROTTO_PLAN.md.** Cover the layout, the route, sightlines from both doors, the reveal, the light plan and the budgets. The budgets are the same as the Grove's: SetPass ≤ 100, tris ≤ 600k, draws ≤ 250.
2. **Build the room with the Studio and bake pipeline,** reusing the Grove's generators. The room needs:
   - a fitted cave envelope that hides walls and ceiling;
   - a pool through the water contract, with a shore you can walk out of;
   - a walkable route between both doors;
   - a sized camera volume and ownsRoomLights=1;
   - its own light rig. Crystals are the light sources, and there must be no light leak past the footprint.
3. **Art through Blender MCP** (it is live). Make a family of crystal clusters, the strata rock, and the vault ribs, as FBX files under the art dir. Use URP Lit-compatible materials so per-room ambient reaches them (B6b issue 1). The room sky can be a dark cave or a vault "sky" that fades, but there must be no pop on entry (B6b issue 5).
4. **Evidence:**
   - validate (all checks, including echo_camera_volume);
   - two-direction walks with luma (< 20/255 jump);
   - Play cost at a fixed pose;
   - same-pose shots at ≤ 960 px: entry from each door, the pool, the crystal light, the reveal seam;
   - a contact sheet;
   - legacy hashes 600/600.

Resonance controls and the shared commit are B7b. Don't build them now; only reserve their three spots in the plan and the room.

Update PROGRESS.md (in evidence/B7a/), the LEDGER and the skill traps. commit_paths.txt must hold bare paths only.
