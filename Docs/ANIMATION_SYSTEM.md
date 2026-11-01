# Player animation system

How movement and animation fit together, so a fix is a measurement and not a guess.

## The rule

**The capsule (CharacterController) decides where the player is. Clips only supply the pose.**

`applyRootMotion` is off. Code moves the capsule (`PlayerController`, `TraversalMotor`). The model child is drawn at the capsule, and `PlayerController.ApplyVisualPose` applies three visual-only corrections:

| Correction | When | What |
|---|---|---|
| Interpolation | always (owner) | draws the model between physics steps |
| Ledge fit (`UpdateLedgeFit`, runs in LateUpdate after the Animator) | climbing | hands on the ledge, then feet on the top, measured from the bones |
| Ledge fit | hop, drop, hang-up | holds the hands at their hanging height above the capsule, so each clip's own body height can't pop the body |
| Feet above floor (`UpdateFootFloor`) | everything else | lifts the model if a foot is drawn below the capsule bottom |

The ledge fit and the feet guard measure the real bones, so they work for every character's proportions.

## Import rules for every humanoid clip

These settings decide where Unity draws the body relative to the capsule. Get them wrong and the body floats or sinks.

| Clip kind | Root Transform Position (Y) | Based Upon |
|---|---|---|
| Locomotion, idle, falls, landings | **Bake Into Pose on** | **Feet** |
| Hand-built air poses (`air_*_2foot.anim`) | Bake Into Pose on | **Original**, root height set in `TwoFootAirPoses` (Feet drew the hips about 0.75 m low on these) |
| Ledge clips (`*.anim` hang/shimmy/hop/drop/hang-up/climb) | Bake Into Pose on | Original |
| Rotation | Bake Into Pose on | Original |

**Never "Based Upon: Center of Mass".** That puts the root at the hips, so the whole pose is drawn about a metre too low. The air clips (`air_rise`, `air_apex`, `fall_loop_b`) had it. That made the jump look damped (the body was drawn ~1 m below where the capsule really was) and made the player sink into the ground on landing, when the correctly imported landing clip took over.

Root XZ can stay unbaked for in-place clips; applyRootMotion is off, so it is simply dropped.

## Ledges, pillars and any climbable object

Tag the collider `Climbable`. Box or MeshCollider, flat or round, all go through the same code.

**What counts as a ledge** (`TraversalMotor.TryResolveLedge`, used by every grab, shimmy step, hop, drop, hang-up and corner):
- a **lip**: the outermost vertical face just below the top, found from in front. An overhanging capital gives its outer edge, not the shaft under it, and the hang is placed in front of that lip.
- a **top** no steeper than `maxLedgeSlope` (35°) that reaches back at least `minLedgeDepth` (0.15 m) from the lip. Decorative bands and mouldings fail this; they used to make the player hang mid-pillar.
- **free space** of `minLedgeClearance` (0.35 m) above the top for the hands. A moulding with a block sitting on it fails this.
- **nothing sticking out** further than the lip just above it. Casts from inside a mesh see nothing, so this is checked from in front: a surface under a pillar's capital used to pass, with the hands inside the stone.
- **not a seam just under the real top** of a flat face.
- room for the hanging capsule in front of the lip.

While falling, only tops at least `minGrabHeight` (1.0 m) above the feet are grabbed. Walking slowly off an edge only becomes a hang if the drop is at least `minHangDrop` (1.4 m). The F2 HUD shows **Last ledge refused** with the reason.

Other parts:

- **Ledge top:** found by walking up the wall face until it ends (`TryFindLedgeTop`), not from collider bounds. A MeshCollider's bounds top is the top of the whole mesh.
- **Shimmy:** re-projects onto the wall every step and turns smoothly toward it, so it follows round pillars.
- **Hands:** each hand is placed on the real surface (`PlaceHand`), so hands wrap a pillar instead of floating on a straight line.
- **Moving onto a ledge:** the grab snap and the hop/drop/hang-up arcs place the player along a path; they don't sweep the capsule. A swept move caught on overhangs and left the player stuck under the capital. Going up to a lip that sticks out, the snap moves out first and then up.
- **Climb:** the end point is checked for room first (`TryComputeClimbTarget`). Narrow tops get a shallower inset. If there's no room, the player stays hanging.

## Jump and run numbers

- Jump: `jumpHeight` 2.35 m when held, gravity −16, falling ×1.4, released ×2.2, max fall speed 20 m/s. Measured: held 2.26 m, 0.95 s of air, takeoff 8.4 m/s, about 4.7 m across at run speed. A 0.08 s tap: 1.33 m, 0.58 s.
- Bounce pads: `jumpBoostForce` is scaled in `SetBounceVelocity` by the square root of (gravity / −30), so a pad reaches the height it was tuned for whatever the gravity (force²/60 metres).
- Wall jump: `wallJumpHeight` 2 m, always full height, plus a push of `wallJumpPushSpeed` 4.9 m/s away from the wall for `wallJumpSteerLock` 0.6 s (input can't steer back, sideways still works). About +1.87 m per jump across a 3.8 m gap.
- Run: `runSpeed` 4.9 m/s, clip `run_main`: the standard run from `Source/run_standard.fbx`, with hips and legs tightened by `RunClipBaker`. It covers about 2.85 m/s on the elves, so `maxClipSpeedup` 1.3× caps the foot-sync; the feet slide at top speed (2.2 m/s).
- Run legs: the run plays 50/50 with its own mirror half a cycle later (`RunSymmetric` blend tree), so both legs move the same.
- Super sprint: key 1 toggles it, Shift then runs at `superSprintSpeed` 9.8 m/s with `run_super_sprint` on `SprintSymmetric` (`maxSprintClipSpeedup` 2×, foot slide 4.3 m/s). The Locomotion tree is walk at 1.5, run at 4.2 and again at 4.9, sprint at 7; the second run entry keeps the normal run free of the sprint.
- To change a run clip: rerun `RunClipBaker.Bake` from its source FBX (the values are in `Docs/ANIMATION_HANDOFF.md`). It closes the loop itself, so don't rely on the FBX's Loop Pose.
- Camera: one smoothed follow height drives both the camera position and where it looks. While airborne it holds still until the player rises `airDeadZone` (1 m) above the take-off height, so small hops don't bob the view.
- Air poses come from the two-foot standing jump (`air_rise_2foot`, `air_apex_2foot`, `air_fall_2foot`, built by **Tools > Reliquary > Animation > Use Two-Foot Jump Poses**). The old ones (`air_rise`, `air_apex`, `fall_loop_b`) were a running jump: one knee up, legs kicking.

## Measure, don't guess

- **Movement tests** (`Tools/MovementTests/README.md`): scripted runs on the test course, recorded as per-frame data and side-by-side video. Run them after any movement or animation change.
- **F2** in play mode: the HUD shows the clips playing and their weights, traversal state, jump setting vs measured apex, feet lift, and ledge fit offset. **F3** resets the maxima.
  - **Feet lifted** should stay near 0. If it jumps up for a clip, that clip's import settings are wrong (see above). The guard hides it, but fix the clip.
  - When something looks off, send the HUD lines rather than a description.
- **Tools > Reliquary > Animation > Audit Player Clips** checks every clip in the controller against the import rules and writes `Docs/ANIMATION_AUDIT.md`. Anything marked PROBLEM needs fixing.

## Adding a clip

1. Import it Humanoid (copy the avatar from an existing clip) and set Root Y as in the table above.
2. Put it on its state or blend tree.
3. Run **Audit Player Clips**: no PROBLEM lines.
4. Play, press F2 and check that Feet lifted stays ~0.

## Known limits

- The ledge fit, hand IK and feet guard run where the player is simulated (owner/server). Remote players see the raw clips.
