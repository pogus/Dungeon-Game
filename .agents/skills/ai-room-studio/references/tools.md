# Studio plan and tool contract

Run the tools from the Unity project root. Use the supplied job ID.

| Action | Command suffix after `python .agents/skills/ai-room-studio/scripts/room_studio.py` |
| --- | --- |
| Inspect the running Unity editor | `inspect JOB` |
| Search local cards by description and scale | `search JOB "stone arch" --pack "Temple"` |
| Resolve a catalog item in Unity | `select JOB "pack|guid"` |
| Import the selected item if it is absent | `select JOB "pack|guid" --import-selected` |
| Capture a Unity prefab preview | `preview JOB "Assets/path.prefab" --name short-name` |
| Model and export through Blender MCP | `blender JOB "Library/RoomStudio/JOB/model.py" --name unique-name` |

The search result includes dimensions in meters, visual style, role and available thumbnail paths. Inspect shortlisted images through an image tool. Unity previews are PNGs. Blender commands first query the live scene and use a temporary scene for modeling. Write the source script below the job folder. Use only the scratch scene for Blender changes, and never save over open work. Exported FBXs are placed in the job's draft asset directory. Preview the imported model before placing it.

Return one JSON object for planning. Use these keys and value shapes:

- `title`, `concept`, `focalFeature`, `gameplay` as strings.
- `routes` as an ordered list of route descriptions and `elevations` as a list of floor heights in meters.
- `designIntent` describes how the room works before geometry is built. Include `formerUse`, `arrivalPayoff`, `circulation` (entry, middle, arrival, estimated route distance and time), and `interactionRole` (`required`, `optional`, or `none`) as strings. Include `playChecks` as an ordered array of specific checks. Cover the unresolved and resolved routes for a required action, including likely bypasses and recovery. For an optional action record the direct route and the payoff. For a lore or traversal room check the intended reveal and the route. A floor audit is separate evidence.
- `width`, `depth`, `height` as positive meters. Room origin is centered at floor level. X is width, Z is depth, Y is up. North is +Z. Doors are 3 m wide, 4 m high, bottom at y=0.
- `doors` as an array containing applicable lowercase cardinal sides.
- `pieces` as objects with unique `name`, `kind`, and `position`, `rotation` and `size` each as an object with numeric `x`, `y`, `z`. Rotation is Euler degrees. Size is local scale. Cube and sphere primitives start at unit scale. Cylinder starts at 2 m height.
- Piece kinds are `prefab` (provide `asset` Unity path to prefab or FBX), `block`, `cylinder`, `sphere`, `point`, and `spot`. For a static fitted mesh, set `collision` to true where the mesh is the intended collision surface. Existing colliders are preserved. For geometry set optional `material` Unity asset path. For lights provide `color` as `{ "r": 1, "g": 1, "b": 1, "a": 1 }`, `intensity` and `range`.
- A `rune` piece takes an exact `glyph` name from `Assets/_Game/Art/Hub/Runes/RuneAtlas_index.json`. It uses the existing RuneLibrary and an extruded mesh in the local XY plane, one metre high before scaling. Use a material override for carved or dormant clues.
- `hideShell` optionally lists Room Creator children `Floor`, `Ceiling` or `Walls` to replace with the plan's own geometry. Keep socket positions, thresholds and collision consistent when replacing the shell.
- The job's Surface theme selects Level 1 through 6. Automatic uses Level 1 for new rooms and retains existing finishes for an existing-room revision. The selected theme covers the standard shell. For custom shell geometry name its pieces with the prefix `Theme Wall`, `Theme Floor`, or `Theme Ceiling` so they inherit the matching surface.
- `views` as named gameplay viewpoints. Each has `name`, `eye`, `target`, and vertical `fov` degrees. Use approximately 1.6 m eye height above the local floor. Include entrance, key route decisions and arrival, and cover the reverse approach where it changes the read. Use `resolvedActions` with exact action names for an editor snapshot of the solved state from that camera. Capture matching unresolved and solved cameras for visible moving parts. Automatic revisions preserve comparison cameras and can add views.
- `actions` optionally installs one-way room mechanisms with the game's E interaction. Each action has a unique `name`, a short `prompt` without the E prefix, and an interaction `position` in room coordinates. Set `moves` to the exact names of any pieces that move together, `pivot` to their shared hinge position, `travel` to their final translation, and `turn` to their final Euler rotation. All vectors use the same room coordinates as pieces. An `indicator` piece, if named, starts hidden and appears when the action resolves. A `prerequisite` names an earlier action in the array. Use `incorrectChoice` for a readable, immediately retryable seal choice. Make every action reachable from its intended approach and provide a return route from the resolved state.

For an existing room, the plan is applied to a copy of the original. Use the provided dimensions and object paths. Use `hideExisting` for exact, unique paths to objects being removed or replaced, and put all additions in `pieces`. Keep door sockets and their thresholds intact. Only include `resizeInstruction` when the current brief explicitly asks to resize the room. Quote the exact resize request from the brief and supply the requested dimensions. Each revision is rebuilt from the original, so include any earlier changes that still belong in the updated design.

Use the CLI only for tool calls. The runner builds from the returned plan and stores results under `Library/RoomStudio/JOB`, with draft Unity assets under `Assets/_Game/Rooms/StudioDrafts/JOB`. The Unity tab owns play and pool actions. Studio Play Test uses the game player and camera in a local scene. Test networking and multiplayer interactions in the normal game. Saved candidate feedback and the play-test report go into the next revision.

