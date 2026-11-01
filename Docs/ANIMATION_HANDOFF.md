# Player movement & animation — handoff (2026-10-28)

## Update 2026-11-01: now driven directly in Unity

Claude Code on the Unity PC can run and record the game itself: see `Tools/MovementTests/README.md`. Sections 1 and 3 below are the older plan; these results replace parts of them.

- **Don't apply the `climbCurveY` values in section 3A.** Tested: the visible body and the camera didn't change at all, and the ledge fit offset grew from 0.87 m to 1.38 m. The clip lifts the body itself, so the low capsule is consistent with it, and a large fit near the end of the climb is expected. "Fit under 0.3 m" is the wrong goal. Judge a climb by steps in the drawn body and whether the hands stay on the ledge.
- **Jump:** the "fast spring" had two causes. Takeoff speed was 13.9 m/s, and the air poses were drawn about 0.75 m low, so the feet guard popped the body up 0.6 m at every takeoff. Fixed; see the jump numbers in `ANIMATION_SYSTEM.md`.
- **Ledge pops:** a drop went 0.55 m UP before going down, the end of a hang-up came 0.25 m down in a frame, and a climb started with a 0.13 m dip. Fixed by measuring the fit after the Animator and holding the hands relative to the capsule during arcs.

- **Wall climb** (Cube 12 and 13): air steering at 7 m/s² was too slow to cross the gap, so a wall jump arrived with no height gained. It now pushes away at `wallJumpPushSpeed` with `wallJumpSteerLock`: +1.87 m per jump, the top in 5 jumps, with Space only, W held or W/S alternating.
- **Pillar:** the shaft is fluted, with facets up to about 70° off radial. `SmoothWallNormal` reads the wall across a span, so a shimmy goes all the way round (465° in 6 s, was 31°). Ledges covered by the capital are rejected (they put the hands inside the stone). `TryFindNextLedge` searches height by height, so W+Space and S+Space reach ledges a single ray missed; reach is 4.6 m. Sliding down a wall grabs a ledge at the hands (`TryGrabAtHands`).
- **Input:** S+Space replaces Left Ctrl. A jump press during a ledge move is buffered 0.3 s. `ledgeMoveInput` stops A+Space or S+Space being read as Space alone when SyncInput resets before the physics step.
- **Shimmy height:** the fit holds the hands during shimmy and corner wrap too (they were 0.35 m above the ledge).
- **Run clips tried and rejected:** Mixamo "unarmed run forward" has the shortest stride (1.05 m) and looked dwarfish; "Running" and "Running (1)" have no clean loop; "jog forward" slides more. The current run is listed under "Still open".

Still open:
- The pillar's shaft ledge (top 4.78) is a seam inside the mesh. `pillar1 (1)` now has `ShaftRing` (mesh `Art/Environment/PillarRing.asset`) to show it. The ring has no collider on purpose: one sticking out from the shaft stops the head when jumping from the base, so the ledge can't be reached. Other pillars don't have it yet.
- **Run (chosen by the user):** `Animations/run_main.anim` on `RunSymmetric`, baked by `Scripts/Editor/RunClipBaker.cs` from `Source/run_standard.fbx` (hip and spine swing 0.4, Upper Leg In-Out -0.12, raised 2.5 cm, 1 smoothing pass). `runClipSpeed` 2.85, `maxClipSpeedup` 1.3. Hip twist ±14° to ±6°, knees 22-26 cm apart to 14-19 cm, lean unchanged, feet guard no longer moves the body.
- **Super sprint:** key 1 toggles it (test only; a power-up should replace that), and Shift then runs at `superSprintSpeed` 9.8 m/s. `Animations/run_super_sprint.anim` from `Source/run_athletic.fbx` (no tightening, raised 5 cm, 1 smoothing pass), on `SprintSymmetric`. Playback cap 2.0 gives 6.8 steps/s and 4.3 m/s foot slide; cap 2.6 made the foot kink much worse. Remote players are untested.
- **Traps from this:** the Locomotion tree has the run twice (4.2 and 4.9), or the sprint at 7 leaks 26% into the normal run. The test side and front cameras must follow the drawn model, not the capsule, or they stutter at 10 Hz. A baked clip must close its own loop, because the FBX's Loop Pose was hiding a gap at the seam.
- The capital's rim is bevelled ("top is too steep" at its corners), so a shimmy along its top edge stops at the first corner (18°).
- A 0.27 m step in the hips in the first frames of a hang-up (the arms change pose while the hands hold). Not yet judged in motion.
- Foot slide at full run speed went up slightly with the new clip (about 2.8 m/s, was 2.44).
- Free hang under overhangs (3A step 2) and the pose at the top of the climb, where the feet hover just outside the edge.
- Hop is a big leap: the capsule rises 1.2 m to cross a 0.8 m gap (`hopArcHeight`). Not a glitch; a tuning choice.
- Foot slide at full run speed.
- Remote players (section 3D) are untested. The hop/drop/hang-up fit runs on owner and server only, so remote players still see the clip heights.

Where we left off after three rounds of cloud sessions that worked from gameplay videos only. The next session runs Claude Code on the Unity PC, so it can see and drive the game directly. Use that.

## 1. Set up the PC first (10 minutes, saves hours)

1. **Install Claude Code** on the PC and run it from the project folder (`Dungeon-Game/`), so it picks up `CLAUDE.md`.
2. **Give it eyes on Unity.** The biggest problem so far: every fix was blind. Pick one:
   - **Unity MCP**: the project already has `com.unity.ai.assistant` (2.21.0-pre.1), which ships an MCP server for external agents. Enable it in Unity (Project Settings, AI / Assistant section; follow Unity's "MCP" setup doc for that package version) and register it with Claude Code (`claude mcp add ...` as the doc shows). Check with `/mcp` in Claude Code.
   - **Unity plugin for Claude Code** (the "unity" plugin with the `unity-cli` skill): controls a running editor from the terminal — play mode, console logs, running C# in the editor.
   
   Either way, test that Claude can: enter/exit play mode, read the Console, and grab a Game view screenshot.
3. **ffmpeg** on PATH (`winget install ffmpeg`) so Claude can read screen recordings frame by frame.
4. A **test course** in `Lobby_scene` (or a separate test scene): a plain 2 m box, a 3 m box, a thin round pillar, a pillar with an overhanging capital, two boxes 2 m apart for a hop, a stack for drop/hang-up. Same spot every time = comparable results. Ideally a small editor script that puts the player at a numbered start point so Claude can reproduce a case from a command.

## 2. What was fixed (and why — evidence was measured, not guessed)

| Problem | Cause found | Fix |
|---|---|---|
| Jump looked damped, sank into ground on landing | Air clips imported with Root Y "Based Upon: Center of Mass" — body drawn ~1 m low | Bake Y + Feet; feet-above-floor guard (`UpdateFootFloor`) |
| Hung mid-pillar, stuck at pillar base | Any surface a ray touched was a "ledge" (shaft bands, mouldings) | `TryResolveLedge`: lip + 0.15 m deep top + 0.35 m clearance + room to hang |
| Stuck under the capital | Snap/arcs used swept `controller.Move`, caught on the overhang; input could stop the snap part-way | Placement along an out-then-up path |
| One leg odd when running | `run_loop` is lopsided (R knee −140° vs L −125°; L foot 65° vs R 49° range) | 50/50 with its mirror, half a cycle offset (`RunSymmetric`) |
| Run legs frantic | Foot-sync played the run at 1.4× (measured from HUD clip time) | `maxClipSpeedup` 1.3 |
| Camera nod on small hops | Position smoothed but look-at was live | One smoothed follow height + 1 m air dead zone |
| Camera briefly clips into walls | Collision cast started at the smoothed (lagging) point, inside geometry during climbs | Cast from the live head |
| Jump looked "fast" | Air blend tree mixed 0.03 s / 0.18 s poses with a 0.7 s loop; time-sync raced the tree | Held poses are now as long as the fall loop (rebuilt automatically on next editor load) |

## 3. Still open — in order

### A. Climbing doesn't feel smooth (top priority)
What we know:
- The climb is `Braced to Crouch.anim` driven by `TraversalMotor.TickClimb` (capsule follows `climbCurveY`/`climbCurveXZ` over the clip's normalized time) plus `PlayerController.UpdateLedgeFit` (moves the model so hands stay on the ledge, then feet). The HUD showed **ledge fit offsets up to 1.3–2.0 m** — the fit is doing huge corrections, meaning the capsule path and the clip disagree a lot.
- `climbCurveY` on `main` is still the old hand-tuned curve (capsule stays low until ~85 % of the clip, then jumps). The clip's own body is fully up by ~79 %. The curve measured from the clip's own body motion (RootT y/z of `Braced to Crouch.anim`, normalized; time → value):
  - `climbCurveY`: 0→0, 0.088→0.062, 0.176→0.251, 0.265→0.451, 0.353→0.609, 0.441→0.719, 0.529→0.805, 0.618→0.887, 0.706→0.957, 0.794→1.004, 0.882→1.013, 0.971→1.005, 1→1
  - `climbCurveXZ`: 0→0, 0.088→−0.053, 0.176→0.082, 0.265→0.246, 0.353→0.330, 0.441→0.366, 0.529→0.418, 0.618→0.495, 0.706→0.624, 0.794→0.795, 0.882→0.934, 0.971→1, 1→1 (note: the user since unbaked the clip's XZ, so re-measure XZ before using it)

  Set them on the prefab's TraversalMotor and expect the ledge fit offset to drop well under 0.3 m.
- The braced-hang clips press the feet against a wall. Under an overhang there's no wall, so the legs look wrong.

To try:
1. Put the clip-derived climb curves back and watch "Ledge fit offset max" on the HUD (F3 to reset) for one climb onto a plain box. Goal: < 0.3 m.
2. Get Mixamo **"Hanging Idle"** (free hang, no wall) and **"Free Hang To Braced"**; play free hang when there's no wall within ~0.4 m under the lip (a ray from the hang position toward the wall at knee height).
3. Consider Mixamo **"Climbing" / "Climb To Top"** variants that suit short legs; judge by the ledge fit offset, not by eye alone.
4. Look at the hang→climb hand-off: `ClimbLedge` trigger transition is 0.05 s; the IK weight fades at 8/s. A pop at climb start usually lives there.

### B. Jump feel
- Physics: `jumpHeight` 3.5 m held, gravity −30, fall ×1.25 (prefab values). After the blend-tree speed fix, re-judge before touching these. If it still feels too quick, lower gravity (e.g. −24) rather than height — that lengthens air time with the same height.
- Low jumps blend straight from rise to fall poses in ~0.2 s; if that looks twitchy, raise the Air tree's rise threshold or add a short "hop" pose.

### C. Run
- Re-check after `RunSymmetric`. If the run still looks wrong, try a Mixamo run with a longer stride ("Running", "Fast Run") — the elves cover only 2.85 m/s with `run_loop` at 1×, and run speed is 5.2 m/s.
- `SteadyHead` look-at (weight 0.6) keeps the head level; if the body looks like it wobbles under a fixed head, lower it.

### D. Remote players
The ledge fit, hand IK and feet guard run only where the player is simulated (owner/server). Remote players see raw clips. Sync the traversal state if remote climbing looks broken.

## 4. How to report / test

- Every test: F2 HUD on. Lines that matter: clips + weights, Traversal state, Feet lifted (should stay ~0), Ledge fit offset (should stay small), Last ledge refused (why a grab didn't happen).
- A 20–60 s recording of one action repeated 3 times beats a long play session.
- After any clip change: `Tools > Reliquary > Animation > Audit Player Clips` → no PROBLEM lines.
