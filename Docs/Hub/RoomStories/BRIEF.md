# Shirel story rooms: shared brief (2026-11-28)

Both models (Codex Astra and Claude Fable) get this same brief. Opus 5.5 coordinates and decides.

## The user's goal
Improve Shirel's dungeon room generation and start building rooms that tell the game's story.
The current rooms are a useful playable first version. **Keep the level textures the user likes** (the six level
surface themes: Temple, Castle, RedCave, DarkCavern, Mystic, Divine). The problems the user sees:
1. Many rooms look bleak up close and say little about the world.
2. Rooms can be solved without engaging with their intended mechanics: some puzzles can be brute-forced, some
   obstacles walked around, some parkour routes are just two jumps.

Find concrete examples (room name + what exactly happens) and say what would fix each one: room design,
missing authoring capability, or validation that lets weak rooms through.

## Project facts (verify, don't trust blindly)
- Repo: `C:\Users\pontu\Desktop\GameDev_repo\Dungeon-Game`, Unity 6000.6.5f1, URP. The user's Unity editor is OPEN
  on `Lobby_scene` (idle, clean) and reachable through Unity MCP (`Unity_RunCommand`).
- Lore: `Docs/WORLD_LORE.md` (Shirel = the one who stayed behind to get everyone out; Kivaro = "Kiva?" "Ro." =
  "Still there?" "Right here."; Oruva = "I remember you", the temple's first answer; Veil/Verilroot = tree grown from
  a seed Veril pressed into a stone figure's hand).
- Room pipeline: Room Creator (`Assets/_Game/Scripts/Editor/RoomCreatorWindow.cs`), AI Room Studio
  (`Scripts/Editor/Room/RoomStudio*.cs`, `Scripts/Gameplay/RoomStudioWalker.cs`) and its Codex skill
  `.agents/skills/ai-room-studio/` (SKILL.md, references/tools.md = plan JSON contract incl. `actions`,
  references/room-design.md, scripts/room_studio.py runner). Studio jobs/captures live in `Library/RoomStudio/<JOB>/`.
- Rooms: `Assets/_Game/Rooms/*.prefab` + `Rooms/Definitions/*_Room_Def.asset`; pools in
  `Assets/_Game/Levels/Level01..06_FloorConfig.asset` (16-18 rooms each; start/end rooms fixed). Generator:
  `Scripts/WorldGen/` (GraphGenerator, RoomPlacer, FloorManager, FloorConfig). Audit: `Scripts/Editor/Levels/WorldGenAuditV9.cs`.
- Previous Studio rooms + their evidence: `Docs/Hub/Overnight/SHIREL_FIVE_ROOM_PROGRESS.md`,
  `SHIREL_ROOM_STUDIO_PROGRESS.md`. Rooms already exist named KivaroChapel, OruvasListeningWell, **KeepersCache**,
  EchoAlcove, FloodgateCourt, KeepersAscent, OfferingBalance, RootboundGate, SealwrightsWorkshop, SplitArchive,
  SunwalkObservatory, WatchersPassage, BrokenFlume, IntakeLedger, RedglassDraught. Check them before proposing duplicates.
- Player: `PLAYER_master` (CharacterController h 1.8, r 0.3; walk/run ~4.2 m/s, jump ~2.35 m, ledge grab/shimmy/
  hang-up, wall jump/slide on `Climbable`-tagged colliders, E to interact). Doors: 3 m wide x 4 m high sockets; the
  generator places one themed door per connected pair. Co-op is PurrNet (server-authoritative state).
- Many uncommitted changes are in the working tree from earlier Codex work. Don't revert or "clean" anything.

## Concept art (Docs/Hub/RoomStories/concepts/)
- `00_Veilroot_quality_reference.png`: the QUALITY BAR. A giant root tree grows through a broken ceiling into a
  masonry court; a hooded stone figure sits in a root hollow holding a glowing seedling; stairs climb the root to an
  upper gallery; lantern-lit arches; small pool; god rays. Roots, masonry, stairs and light form one believable place.
- `01_Kivaro_Threshold.png`: two facing listening niches with brass horns across a stone bridge over a misty gorge
  and waterfall; one niche warm-lit, the far one green-lit; a sealed carved door beyond.
  Brief: the niches suggest a keeper ritual. Players signal and notice which part of the room answers. Must work
  solo, with something extra for co-op players to notice or communicate.
- `02_Oruva_Cistern.png`: a round cistern pool, a waterfall from a broken aqueduct spout, a curved rim lined with
  small offering bowls; ONE bowl still overflows; a lit tunnel beyond the far wall.
  Brief: reading where the water comes from and where it goes should lead to the discovery.
- `03_Hall_of_Missing_Faces.png`: an arcade of robed statues whose faces were chiselled off; one statue in a
  sunbeam still wears a gold wrist ornament; a matching ornament is carved on a raised alcove/urn up the stairs; a
  toppled statue. Brief: the faces were erased but the wrist ornament survived; players connect the statue and
  the carving through exploration. (Lore tie: Shirel = the figure missing from the old carvings.)
- `04_Keepers_Cache.png`: a storeroom (shelves, jars, rope, cloth, a heavy banded door) leading to a lit vault
  alcove with a carved leaf/seed emblem above a treasure chest. Brief: read the old protection around the vault and
  reach an openable chest. Check the existing KeepersCache room / any chest or treasure implementation first. The
  chest reward is left for the user to decide later.
- `05_Last_Way_Out.png`: a heavy carved door (tree emblem) held by a wooden wedge, a rope tied from the door to a
  bollard, a dropped lantern, footprints leading up stairs toward daylight, a canal under arches. Brief: the wedge,
  lantern and route to daylight tell of someone staying behind. Let the player piece together what happened by
  following the evacuation route and seeing the gate from both sides. (Lore tie: Shirel stayed behind.)

Use the concepts as visual direction; adapt layouts to our real camera, movement, sockets and solo/co-op play.

## Rules for any room we build
For each room: agree an **entrance view**, a **meaningful player action**, and a **visible payoff**.
A quiet story room earns its place through a discovery. A challenge room must make its intended mechanic matter.
A fun, deliberate shortcut can stay as a reward for skill or observation. Check for accidental bypasses,
brute-force solutions easier than reading the clue, and unrecoverable failure states.
Save editable prefabs + definitions through the existing pipeline. Keep candidates OUT of the active spawn pools
until reviewed. No flashing or flicker effects (photosensitivity): slow fades only.

## Replayability
Target feel: Spelunky 2's surprise and discovery in 3D, with authored rooms selected and arranged more like The
Binding of Isaac. Treat ~100 launch rooms as a planning hypothesis. Look at how the generator supports
guaranteed rooms, ordinary pools, rare discoveries and story prerequisites; what variety comes from route layouts,
room selection, rarity and meaningful variants; and what genuinely needs more authored rooms. Keep proposals to
small changes we can use and verify with the rooms we build.

## Working rules
- ONE Unity writer at a time: Astra. Claim `Docs/Hub/UNITY_WRITE_OWNER.txt` before writing, release after.
  Assessment phase is READ-ONLY for everyone (inspecting, reading, rendering to PNG is fine; no asset/scene/pool saves,
  never leave the editor in Play mode).
- Write outputs under `Docs/Hub/RoomStories/` (assessments, designs, captures in `captures/`).
- Report what was verified separately: idle launch, structural audit, real controller traversal.
