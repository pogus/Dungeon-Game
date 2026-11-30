# Multi-level sockets (2026-11-29)

User decision (USER_REVIEW_1129, L2): the staircase in The Last Way Out climbs to a landing at y 6 that leads nowhere;
it should end at a real door into another room. This pass teaches the generator to do that. It is minimal and opt-in.
The LWO candidate itself is **not** changed; the upper door was tried on a copy only.

## Design

- **Opt-in flag.** `ConnectionSocket.upperLevel` (new serialized bool, default false; shown in the inspector with a tooltip).
  `GraphGenerator.IsElevated(socket)` = flag set AND local y > `MaxSocketRise` (0.5 m). A high socket WITHOUT the flag
  stays unusable as before (edit_samuel_Room's door 13 m up a bare wall is still never connected).
- **Geometry.** An upper socket at height h only ever STARTS a branch. The branch room enters through one of its own
  floor-level sockets, which is put exactly on the upper socket (same world position, facing back, Y-only rotation).
  That places the neighbour h metres higher with its floor on the landing. No new maths was needed: the placement code
  already matched the full 3D socket position. The overlap test was already 3D (footprint bounds include height; the
  y extent is not inset beyond the 1 cm touch epsilon), so a raised room cannot sink into a room below or beside it.
- **Never required.** Upper sockets are never used as an entry and never as a main-path exit (both still require
  `IsWalkable`). The main path therefore never depends on them, and the room must work without the upper door.
- **Branch preference (my choice).** On each main-path room, every unused upper socket gets a branch attempt **before**
  the normal branch roll and **without** the `BranchChance` roll. Length is the normal `1..MaxBranchLength`. A landing
  that was built to lead somewhere should lead somewhere whenever a room fits. Upper sockets on branch rooms are not
  used, because branches only start from main-path rooms, so they are sealed. This keeps the change small.
- **Sealing.** An unused upper socket is sealed by `FloorManager.SealUnusedSockets`, which is unchanged: the same 3 x 4 x 0.5 m
  wall slab in the theme's wall material, inside the room, outer face on the socket plane. A room author has to cut the
  3 x 4 m opening at the socket, exactly like a floor-level door, so a sealed upper door reads as a bricked-up arch.
- **Byte-identical when unused.** A room without upper sockets consumes no random numbers in the new loop, so every
  existing floor is unchanged.

## What changed

| File | Change |
|---|---|
| `Assets/_Game/Scripts/WorldGen/Placement/ConnectionSocket.cs` | `upperLevel` field + `UpperLevel` property; replaced the stray non-UTF-8 byte (0x97) in a comment |
| `Assets/_Game/Scripts/WorldGen/Data/SocketData.cs` | `UpperLevel` copied from the socket |
| `Assets/_Game/Scripts/WorldGen/Graph/GraphGenerator.cs` | `IsElevated`; `BuildBranches` tries unused upper sockets first; the branch body moved into `BuildBranch` with the same order of rng calls |
| `Assets/_Game/Scripts/Editor/Levels/WorldGenAuditV9.cs` | new checks: an edge must leave through a floor-level or an upper socket and enter through a floor-level one; walls are probed for holes at each upper socket height + 1 m too; counts upper used/sealed; `floorsWhoseMainPathNeedsAnUpperSocket` (start -> end search with upper edges removed) |
| `Assets/_Game/Scripts/Editor/Levels/MultiLevelSocketTest.cs` (new) | `BuildTestRoom`, `TestConfig` (in-memory pool copy), `Stats(seeds, audit)`, `AuditLevel01`, `BeginWalk(seed)` (Play walk + captures) |
| `Assets/_Game/Rooms/_Tests/MultiLevel/` (new, test only) | `LWO_UpperDoor_Test.prefab` (LWO v01 copy), `LWO_UpperDoor_Test_Def.asset` (weight 5), `MultiLevelPlayTest.unity` |

Not changed: any FloorConfig, any pool, `lockDeadEndVaults`, the LWO candidate prefab, `FloorManager`, `RoomPlacer`.

### The test room (copy of LWO v01)
- Upper socket `Socket_West_Upper` at local (-11, 6, 13.2), facing -X, West, `upperLevel` on. It sits in the existing
  west "daylight arch" over the landing, which the arch jambs/head now frame.
- `Wall_West` replaced by four pieces around a 3 x 4 m hole (z 11.7..14.7, y 6..10).
- Disabled in the copy because they block or fill the opening: `Daylight beyond` (backdrop inside the arch),
  `Fallen arch stone`, `Daylight roots`, `Trailing ivy 1`. **The real LWO pass needs the same decisions**: the rubble
  stone sits 0.8-1 m above the landing right in front of the arch, and the roots cover the south half of the approach.

## Numbers

### 1. Existing behaviour (no upper sockets in any pool)
- Layout hashes `GraphGenerator.Generate`, Level01..03 x 200 seeds, recorded BEFORE the change and after:
  **identical 600/600** (`Docs/Hub/RoomStories/max_instances/hashes_ml_before.csv`, `hashes_ml_after.csv`).
- WorldGenAuditV9, real pools, Levels 1-6 x 200 seeds (1200 floors), new code: overlap 0, bad sockets 0, wall holes 0,
  no end 0, unreachable 0, upper used/sealed 0/0 (`Docs/Hub/Overnight/reports/V9_rooms/summary_multilevel_realpools.csv`).

### 2. Test pool (Level01 copy in memory + LWO_UpperDoor_Test at weight 5), 200 seeds
- The test room was placed 150 times: 134 on the main path and 16 as a branch tip.
- Upper socket **used 86** and **sealed 64**. Of the 64, 48 were on the main path with no room fitting, and 16 were on branch tips, which by design never branch.
  So on the main path it is used in 86/134 = **64%** of placements.
- 79 of 200 floors use an upper connection. There were 19 different neighbour rooms upstairs, including 16 cases of another copy of the test room.
- WorldGenAuditV9 on the same 200 floors: **overlap pairs 0 (3D renderer AABBs, connected and other), bad sockets 0
  (incl. the new edge-height rules and the sealed-upper ray check), wall holes 0 (incl. the extra probe at y 7),
  no end 0, unreachable 0, main path needing an upper socket 0**.
  Files: `Docs/Hub/RoomStories/multilevel/stats.txt`, `summary_multilevel_test.csv`, `floors_multilevel_test.csv`.

## Verification, kept separate

| Check | What it proves | Result |
|---|---|---|
| Idle compile (open editor, Unity MCP) | scripts compile, `scriptCompilationFailed` false, console 0 errors | PASS |
| Layout hash 600 floors | existing floors unchanged | identical 600/600 |
| Structural audit (WorldGenAuditV9) 1200 real + 200 test floors | no 3D overlaps, sockets connected or sealed, no wall holes, main path never needs an upper door | 0 failures |
| Real traversal (Play, PLAYER_master, real FloorManager pipeline, scripted input) | a CharacterController walks landing -> generated door (E prompt from the landing, opened by `Interact`) -> upper room -> back to the landing, grounded, no jump, no traversal state | PASS on seeds 105729 (socket faces +Z) and 210458 (faces -X) |

Walk reports and captures (doorway from each side): `Docs/Hub/RoomStories/multilevel/walk_<seed>.txt` and
`walk_<seed>_{1_landing_side_closed,2_landing_side_open,3_upper_side_looking_back,4_back_on_landing}.png`.
Rerun with `MultiLevelSocketTest.BeginWalk(seed)` (seeds in `stats.txt`).

**Not done:** a human play-test, a multiplayer check of the upper door (it is a normal `GeneratedRoomDoor` edge, so it
uses the same networked toggle), a visual check of a SEALED upper door in a real floor (the audit only proves by ray that it is closed),
and the real LWO change (step "then add the upper socket + door to LWO" in USER_REVIEW_1129).

## Failures and notes on the way
- First walk captures were empty (background colour only): `CameraFollow` finds its target only via `isOwner`, which is false
  without a network. The Studio play tests get their target through `RoomStudioWalker`. A custom Play driver must call
  `CameraFollow.SetTarget(player/CameraTarget)` itself. The walk itself passed in both runs.
- The generated door leaves are 3 m wide and the arch jambs narrow the opening to 2.4 m, so the leaf edges slide behind
  the jambs. That is fine for walking, but check it when the real LWO door is built.
- The theme (Level01 surface theme) repaints the copied LWO walls by name, as it does for every pooled room.

## For the real LWO pass
1. Add `Socket_West_Upper` (ticked upper level) at (-11, 6, 13.2) facing -X. Cut the 3 x 4 m hole in `Wall_West`.
2. Move or remove `Fallen arch stone`, `Daylight roots`, `Trailing ivy 1` and the `Daylight beyond` backdrop. Then decide what the
   sealed state should look like. The plain theme-wall slab fills the arch, so it reads as a walled-up arch. If that is not
   enough, add a recessed carved panel inside the hole that only shows when the socket is sealed.
3. Rerun the Dressing Audit, UnresolvedRoute, the main traversal, then `WorldGenAuditV9` + this walk on the real pool.
