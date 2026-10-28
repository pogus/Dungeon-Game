# Player animation system

How movement and animation fit together, so a fix is a measurement and not a guess.

## The rule

**The capsule (CharacterController) decides where the player is. Clips only supply the pose.**

`applyRootMotion` is off. Code moves the capsule (`PlayerController`, `TraversalMotor`). The model child is drawn at the capsule, and `PlayerController.ApplyVisualPose` applies three visual-only corrections:

| Correction | When | What |
|---|---|---|
| Interpolation | always (owner) | draws the model between physics steps |
| Ledge fit (`UpdateLedgeFit`) | climbing | hands on the ledge, then feet on the top, measured from the bones |
| Feet above floor (`UpdateFootFloor`) | everything else | lifts the model if a foot is drawn below the capsule bottom |

The ledge fit and the feet guard measure the real bones, so they work for every character's proportions.

## Import rules for every humanoid clip

These settings decide where Unity draws the body relative to the capsule. Get them wrong and the body floats or sinks.

| Clip kind | Root Transform Position (Y) | Based Upon |
|---|---|---|
| Locomotion, idle, air poses, falls, landings | **Bake Into Pose on** | **Feet** |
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
- room for the hanging capsule in front of the lip.

While falling, only tops at least `minGrabHeight` (1.0 m) above the feet are grabbed. Walking slowly off an edge only becomes a hang if the drop is at least `minHangDrop` (1.4 m). The F2 HUD shows **Last ledge refused** with the reason.

Other parts:

- **Ledge top:** found by walking up the wall face until it ends (`TryFindLedgeTop`), not from collider bounds. A MeshCollider's bounds top is the top of the whole mesh.
- **Shimmy:** re-projects onto the wall every step and turns smoothly toward it, so it follows round pillars.
- **Hands:** each hand is placed on the real surface (`PlaceHand`), so hands wrap a pillar instead of floating on a straight line.
- **Moving onto a ledge:** the grab snap and the hop/drop/hang-up arcs place the player along a path; they don't sweep the capsule. A swept move caught on overhangs and left the player stuck under the capital. Going up to a lip that sticks out, the snap moves out first and then up.
- **Climb:** the end point is checked for room first (`TryComputeClimbTarget`). Narrow tops get a shallower inset. If there's no room, the player stays hanging.

## Jump and run numbers

- Jump: `jumpHeight` 3.5 m when held (a tap gives about a third), gravity −30, falling ×1.25, max fall speed 20 m/s. About 0.9 s of air time, roughly 4.7 m across at run speed.
- Run: `runSpeed` 5.2 m/s. The run clip covers 2.85 m/s on the elves, so the foot-sync would play it 1.8× fast (frantic legs). `maxClipSpeedup` caps it at 1.3×; the feet slide a little at top speed instead.
- Run legs: the Mixamo `run_loop` is lopsided (right knee folds to −140° vs −125° left; left foot flexes 65° vs 49° right). The run plays 50/50 with its own mirror half a cycle later (`RunSymmetric` blend tree, built by **Tools > Reliquary > Animation > Use Symmetric Run**), so both legs move the same.
- Camera: one smoothed follow height drives both the camera position and where it looks. While airborne it holds still until the player rises `airDeadZone` (1 m) above the take-off height, so small hops don't bob the view.
- Air poses come from the two-foot standing jump (`air_rise_2foot`, `air_apex_2foot`, `air_fall_2foot`, built by **Tools > Reliquary > Animation > Use Two-Foot Jump Poses**). The old ones (`air_rise`, `air_apex`, `fall_loop_b`) were a running jump: one knee up, legs kicking.

## Measure, don't guess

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
