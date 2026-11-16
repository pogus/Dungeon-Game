# Level flow: hub portal -> dungeon level -> back (2026-11-15)

## Scene architecture (decision)

Lobby + Hub + ONE parameterised level scene:

| Scene | Role | Loaded |
|---|---|---|
| `MainMenu` | Steam lobby, character select | first; replaced by Lobby_scene when all are ready |
| `Lobby_scene` | hub village, temple, NetworkManager, players, `LevelFlow` object | stays loaded the whole session |
| `Level_Dungeon` | one scene reused for levels 1-6: `LevelDirector` + `FloorManager` + `ReliquaryEntrance`, floor built at y = -1200 | additively on entering, unloaded on return |

Why:
- The player objects, NetworkManager and the hub stay alive, so there is no respawn and no reconnect. The hub's
  temple state (heads lit) is still there when you come back.
- One level scene means six levels cost one scene. A level is data (a `FloorConfig` + its index in
  `LevelCatalog`), not a scene file.
- The level scene has **no network objects**. Every machine generates the same floor from config + a shared seed
  (`GraphGenerator` is deterministic for config + seed + entry pose), so there is nothing to spawn or sync.
- The transition (screen swirl) covers the screen first; the scene loads/unloads only while covered.

## Runtime pieces (`Assets/_Game/Scripts/Levels/`)

| Script | Where | Job |
|---|---|---|
| `LevelFlow` (static) | - | session state: current travel, completed levels, events `TravelStarted/Finished`, `LevelCompleted(i)`, `HeadShotRequested(i)` |
| `LevelSession` (NetworkBehaviour) | Lobby_scene `LevelFlow` | requests -> ServerRpc -> server picks level + seed -> `BeginTravelObserversRpc` to all (host included). Each machine: cover, move its own player, uncover. Server loads/unloads Level_Dungeon via PurrNet scene module (public, additive). Offline it falls back to SceneManager |
| `HubPortalEntrance` | in front of P4_Portal (its outward face is local -Z of P4_Portal; the entrance object faces out) | oriented-box test of the owned player -> `RequestEnter()`, spins up the portal swirl |
| `HubReturnPoint` | court, 15 m out from the portal, facing away | where players land on return |
| `TempleHeadLevelHook` | Lobby_scene `LevelFlow` | `LevelCompleted(i)` -> `TempleHeadStates.Activate(i, true)`; logs `HeadShotRequested` (camera shot not built) |
| `TravelOverlay` | created at runtime | full-screen swirl (SwirlPortal shader) that grows from the centre and shrinks back. Slow, no flash |
| `LevelDirector` | Level_Dungeon | generates the floor for `LevelFlow.Current`, places the arrival swirl in the green room, lights, end-room trigger, choice pedestals |
| `ArrivalPortal` | runtime in the green room | borderless swirl; holds the player ~1 s, throws them out, then dissolves into motes |
| `LevelChoice` | red room | `IInteractable` (E): Continue -> `RequestContinue()`, Return -> `RequestReturn()` |
| `SwirlSpinner` | swirl disks | slow spin |
| `LevelCatalog` | `_Game/Levels/LevelCatalog.asset` | 6 entries -> `Level01..06_FloorConfig.asset` |

Fixed rooms: `Rooms/Level_Start_Room` (green, 12x12) and `Rooms/Level_End_Room` (red), made with the Create Room
tool (`RoomCreatorWindow.CreateRoom`), referenced by every level's `FloorConfig.startRoom/endRoom`.

## Flow

1. Player walks into the portal box -> `RequestEnter` -> server: `BeginTravel(EnterFromHub, NextLevelToPlay, seed)`.
2. Every machine covers (1.8 s). The server loads Level_Dungeon after the cover.
3. `LevelDirector` generates the floor for `(config, seed)`; each machine moves its own player into the arrival
   swirl, uncovers (2.2 s), and the swirl throws the player out and dissolves.
4. Entering the red room (and `LevelDirector.CanComplete(i)` not false) -> `RequestComplete(i)` -> ServerRpc ->
   `CompletedObserversRpc` -> `LevelFlow.MarkCompleted(i)` on all -> head `i` lights.
5. Red room choices: **Continue** regenerates the same scene for level i+1 (new seed) under the cover; **Return**
   (and Continue after level 6) moves everyone to `HubReturnPoint`, then the server unloads the level scene and
   `HeadShotRequested(i)` fires.

## How to add a level

1. Make a `FloorConfig` (copy `Level01_FloorConfig`), set its pool, path length, branches. Keep `startRoom` =
   Level_Start_Room_Def and `endRoom` = Level_End_Room_Def. Seed 0 = random per visit (the server's seed).
2. Put it into `LevelCatalog.asset` at the index of its temple head. `LevelFlow.LevelCount` is 6 (one per head).
3. No scene work needed.

## How objectives hook in

`LevelDirector.CanComplete = levelIndex => MyObjectives.Done(levelIndex);` (null = reaching the red room is enough).
It is asked every frame while a player stands in the red room. When objectives need network state, keep the
decision on the server and let the end-room check call `RequestComplete` only once it is true.

## Editor tools (menu Tools/Reliquary/Levels)

1 Build Level Assets (rooms, materials, configs, catalog) - 2 Build Level_Dungeon Scene (+ build lists) - 3 Wire
Hub (open Lobby_scene first; idempotent, archives the old in-hub FloorManager/ReliquaryEntrance as inactive) -
Repair Room Door-Frame Materials. Test driver: `LevelFlowPlayTest` (editor statics: `WalkIntoPortal`,
`WalkIntoEndRoom`, `WalkToChoice("Continue"|"Return")`, `PressE`, `DoorApproach/DoorOpenAndWalk/DoorResult`,
`Shoot`, `Status`), called by reflection from Unity MCP.

**Look at a floor in edit mode** (2026-11-16, `Editor/Levels/LevelDungeonPreview.cs`):
1. Tools/Reliquary/Levels/Preview Floor In Editor... opens a small window.
2. Pick Level and Seed (or tick Random seed), press Generate. The tool opens Level_Dungeon additively if
   needed, makes it the active scene (so the Scene view shows its own sky) and builds the floor under a
   hidden-from-save preview root.
3. Frame moves the Scene view onto the floor. Clear (or Tools/Reliquary/Levels/Clear Floor Preview) removes
   it and gives back the scene setup you had.
The preview never saves into a scene and clears itself on entering Play, on script reload and on quit, so
nothing leaks into Play and Lobby_scene stays clean.

Level_Dungeon has its own skybox `Art/Skybox/Space/LevelDungeon_Space.mat` (a copy of the space sky). At
runtime the sky still comes from the active scene (Lobby_scene), so it only shows in the edit preview.

## Room convention (V9, 2026-11-16)

- A room's footprint (floor bounds) is its outer boundary; the socket plane sits on that boundary. Walls,
  lintels, door-frame posts and FloorManager seals stand fully INSIDE it (outer face on the plane), so two
  joined rooms meet face to face with no shared wall volume and no z-fighting.
- `RoomCreatorWindow` builds walls that way; `Tools/Reliquary/Levels/Inset Room Walls (V9)` migrated the
  existing room prefabs (134 pieces in 10 prefabs).
- `GraphGenerator` uses the geometry footprint inset by 0.01 m and keeps `OverlapMargin` from every room except
  the parent. Sockets with |local y| > 0.5 m (`GraphGenerator.IsWalkable`) are never used as connections;
  they are sealed.
- Unused sockets get a 3.0 x 4.0 x 0.5 m seal set behind the plane. Doors between rooms are still open doorways
  (no door object yet).
- Audit: `Editor/Levels/WorldGenAuditV9.cs`, reports in `Docs/Hub/Overnight/reports/V9_rooms/`. Over 204 seeds:
  overlap pairs 19421 -> 0, bad sockets 190 -> 0, wall holes 1050 -> 0, end room reached 204/204.

## Hub doorways (V9, 2026-11-16)

Every hub doorway gives the CharacterController (h 1.8, r 0.3, skin 0.08, stepOffset 0.35) at least 2.40 m
clear height (2.31 m is the minimum) and 0.2 m side margin, through collision-only pieces
(`Tools/Reliquary/Hub/Apply V9 Door Collision`, idempotent). Re-audit with `DoorAuditV9` (Measure in edit mode;
BeginWalks / BeginClosedChecks in Play), CSVs in `Docs/Hub/Overnight/reports/V9_doors/`. Result: walks
216/243 -> 243/243, closed doors still block 21/21. House_23's stair entrance measures 2.27 m but walks clean.

## Secret cave rune door (2026-11-16)

The island's secret cave ends in a rune door (`SecretCaveDoor`). It reads `LevelFlow.IsCompleted(0..5)`: while
any level is open, E shows "Sealed. Six heads must awaken.". Once all six are done, E opens it host-authoritatively
(ServerRpc -> SyncVar). Force-complete for testing: `Tools/Reliquary/Secret Cave/Force-complete all six levels
(Play)`. Details, revert steps and audit numbers: `Assets/_Game/Art/Hub/SecretCave/README.md`.

## Known limits

- Progress is session-only (`LevelFlow` static); no save yet. Late joiners do not get the completed set or an
  in-progress level.
- Heads only render once the P6 awakening timeline has reached them; a head lit while dormant shows later.
- `HeadShotRequested` keeps only the latest pending level (Continue through several levels -> one shot).
- The head-lighting camera shot is a hook only.
- Two-client test over a real network not done yet (host-only over Steam and UDP verified).
