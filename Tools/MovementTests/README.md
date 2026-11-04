# Movement tests

Scripted runs of the player on the test course in `Lobby_scene`, recorded as per-frame data and video, so a movement or animation change can be measured and watched.

## Run

In Play mode, through Unity MCP `Unity_RunCommand` (RunCommand has to reach the class by reflection):

```csharp
var t = System.Type.GetType("MovementTestRunner, Assembly-CSharp");
t.GetMethod("Run").Invoke(null, new object[]{"climb_box3", true});   // false = data only, no images
```

The result appears in the Console as `[MovementTest] name: OK, ...`, or `timed out: ...` if the player never reached the expected state.

Then, from a terminal:

```
python Tools/MovementTests/analyze.py climb_box3     # jump height and air time, foot slide, biggest hips steps
powershell Tools/MovementTests/video.ps1 climb_box3  # side-by-side MP4, game camera and side view
```

Everything lands in `Recordings/MovementTests/<name>/` (gitignored). A run replaces the folder of the same name, so copy `data.csv` first if you want a before/after.

Stop Play before editing scripts. Recompiling during Play leaks PurrNet's UDP port.

## Scenarios

| File | Checks |
|---|---|
| `jump_full`, `jump_tap`, `jump_run` | height, air time, takeoff and landing speed; body pop (footLift) |
| `climb_box3` | grab, hang, climb onto a plain 3 m box |
| `climb_box2` | running jump at a 2 m box |
| `pillar_capital` | grab and climb the overhanging capital of `pillar1 (1)` |
| `pillar_base` | jump at the pillar shaft from the ground: no mid-pillar hang |
| `hop` | side hop between two boxes and back |
| `shimmy_corner` | shimmy round a corner and back |
| `ledges_up_down` | hang-up to a higher ledge (W+Space), then drop back (S+Space) |
| `drop_release` | S+Space with no ledge below: let go and fall |
| `wall_jump` | wall jumps in the corridor between the tall walls |
| `wall_climb`, `wall_climb_held`, `wall_climb_alt` | wall jump all the way up between Cube (12) and (13): Space only, W held, W/S alternating |
| `pillar_round_mid`, `pillar_round_top` | shimmy all the way round the shaft and the capital |
| `pillar_route` | shaft ledge to capital with W+Space, back with S+Space, climb on top. Starts with the `grab` shortcut, which teleports onto the ledge |
| `pillar_real` | the same climb from the ground with no shortcut |
| `pillar_round_up` | from the ground, W+Space and S+Space from several sides of the pillar. A test passing only means it didn't time out: read the state list |
| `run_main` | steady run, with close side, front and back views; `run_compare.py run_main` gives steps, stride, bob, lean and foot slide |
| `sprint`, `sprint_jump` | super sprint (key 1 + Shift): speed, start and stop, a jump at full speed, turning it off mid-run |
| `pillar_slide_grab`, `pillar_under` | catching a shaft ledge while falling; the spot under the capital |
| `mushroom` | bounce height on the red and brown pads |
| `run_straight` | walk, run, stop: speeds and foot slide |

Commands are documented at the top of `Assets/_Game/Scripts/Player/MovementTestRunner.cs`.

## The course

- `TestCourse` (scene root): `Box_2m`, `Box_3m`, `Hop_A`/`Hop_B`, `LedgeWall_*`, `PillarStep`. All tagged `Climbable`.
- `pillar1 (1)`: tagged `Climbable` for these tests.
- `spawnpoints`: since 2026-11-01 they sit on the Keeper's Court spawn plaza (x 49-59, y 60.05, z ~331, facing +Z; see `Assets/_Game/Art/Hub/README.md`), collider and mesh off. The movement test course (`TestCourse`, `Cube (9)` etc.) stays at the old test hub near the origin; teleport there for movement tests. Spawn positions used for the test hub: z 1.5.

Original spawn positions, for when the game should start at the temple island again (x, y, z):
spawn1 153.32, 59.86, 187.90 / spawn2 151.53, 59.86, 187.90 / spawn3 149.78, 59.86, 187.90 / spawn4 148.01, 59.86, 187.90 / spawn5 146.45, 59.86, 187.90. Re-enable the BoxCollider and MeshRenderer on them too.
