# V7 — water, temple integrity and island-restoration finale

Authorised by the user's feedback on 2026-11-11, after V6. Shared source of truth for **Codex and Claude**. Read this file and `V7_PROGRESS.md` before resuming; do not infer completion from a previous chat or V6 report.

## Working agreement and checkpoint rules

- Latest user continuation instruction: **continue until the whole task is complete or the available context/tokens are exhausted**. Do not end work merely because an ordinary package checkpoint is ready. Save scene/code/progress after each package and before compaction/limits, then continue. No commit/push remains in force.
- Collision scope expanded: audit **all solid village walls and roofs**, including `Wall_FrontL` and `House_23_Village_VillageWorkshop_Thatch`, not just the previously repaired shingle kit. Preserve real doors/windows/openings; exact structural meshes rather than whole-building boxes.

- Stay on the current branch (`refine/temple-awakening-v2`, HEAD initially `384b175`). **No commit, push, publishing or sending.** “Check in what is completed” means updating the progress files, not making git commits.
- Preserve all existing uncommitted work and the user's scene edits. Inspect git status and the live editor before edits. Never load an old scene over the user's current scene. Make a new saved-as-copy backup before scene mutations; do not edit scripts in Play.
- One Unity writer and one heavy job at a time. `Docs/Hub/UNITY_WRITE_OWNER.txt` is the writer record. Check GPU availability before heavy rendering. Do not alter Pi jobs/services.
- Use small serial packages. Every package ends with: paths changed, exact tests/commands and results, remaining defects, saved scene state, next action in `V7_PROGRESS.md`. Status vocabulary: TODO, ACTIVE, IMPLEMENTED/UNVERIFIED, VERIFIED, BLOCKED. Only VERIFIED receives a checked completion box.
- Keep reports under `reports/V7/`, review media under `final_v5/`, references under `user_feedback/1111_V7/`. Record failures as well as passes. Before leaving/compacting, update this progress file and `C:/Users/pontu/.claude/handoffs/from-codex.md`.
- The user reports **24% weekly allowance remaining**; that is user-supplied, not a measured tool quota. Avoid more agents/model consultations, repeated whole-scene scans, rebuilding old packages, long-context retries or full-video renders until the small checks pass. No model or account resets. If interrupted, the next session executes the next unverified step, not the whole plan again.
- Existing V6 remains useful implementation, **not visual acceptance**. A compile, 719 water samples or 105 hood rays did not prove continuous swimming, convincing underwater views or the missing collision/gaps the user has now shown.

## Feedback and acceptance contract

References are the six screenshots attached to the latest user message and the original recording:
`C:/Users/pontu/Videos/Skärminspelningar/Skärminspelning 2026-11-11 212921.mp4`.

1. Swimming has an active stroke followed by a long idle portion. Loop the useful stroke continuously for the whole time the player is swimming, including stationary swimming. Looking down below the water must visibly remain underwater, not expose ordinary dry-looking ground beneath a thin sheet. No diving controls.
2. Screenshot 1: fix the awkward waterfall/river/bank junction in the red outline. Also continue the river visibly into the cave on the far side of the island, descending/flowing naturally. Preserve the cave's short blocked-off playable limit; do not invent an explorable cave.
3. Screenshots 2–3: remove the rejected roof/box/tunnel arrangement at the temple front. There should be **one flat, solid temporary wall, with no small door cutout**, hidden while dormant. It arrives as transformation begins, masks the hall while the original front dismantles, and the large portal appears. The initial small doorway remains enterable before transformation. No boxed roof remains above the big portal. Later access is through the upper altar hatch/rope, not a replacement small door in the transformation wall.
4. Screenshot 4: big-portal stone has missing collisions (player intersects it). Also inspect/fix `storehouse_14` roof, `SM_Env_Rock_Cliff_01` instances and nearby analogous missing solid colliders. Do not put blocking boxes through doors, stairs, windows intended as openings, or the rope shaft.
5. Screenshots 5–6: close the **left and right** portal/flank gaps so outside views cannot peek into the hall after transformation. Retain the furnished hall and upper access. Verify render closure as well as physical collision; the old centre-line tests missed these oblique views.
6. Finale: replace the short V6 sky-beam/crown demonstration with the story below. Heads must face their beam destinations; no beams out of the backs of heads. Duration **at least the 36-second opening**; proposed working duration **54 seconds**, tunable after motion review. Continue slow orbiting heads around the master diamond in the restored state. Spirit animals returning to the village are the **next story stage**: expose a stable completion hook, not an invented animal system in this package.

## Package ledger (execution order is dependency/verification driven, not an imposed user priority)

| ID | Package | Dependencies | Completion evidence |
|---|---|---|---|
| V7-00 | Preserve references/checkpoint and inspect user's video | none | scene backup, reference index, original video metadata/contact sheet, baseline git/editor state |
| V7-01 | Continuous swim cycle | 00 | measured useful stroke range, trimmed loop asset, continuous pose motion across >=5 loops and idle/moving actual-player Play capture; walk/rope/ledge states still enter/exit |
| V7-02 | Real underwater presentation | 00, coordinate with 01 | above/below/straddling-camera samples at deep/shallow river, bank, waterfall foot and cave; bounded water colour/fog applied only inside water, no dry-land tint, no sky holes; camera dipping below while swimming tested |
| V7-03 | Waterfall foot / bank fit and cave continuation | 00, 02 | identify exact source meshes before changes, copy geometry/materials, bank contact rays and close/medium renders, downstream motion into cave, no floating water slab, no change to user fishing layout/cave blocker |
| V7-04 | Flat transformation mask replacing hood/box | 00 | dormant approach/entry, transition times, flat wall visibility and removal, no door cutout or roof, reverse deterministic; room and upper hatch preserved |
| V7-05 | Portal frame + named roof/rock collision fixes | 00; coordinate 04 | map exact instances and existing colliders, targeted mesh/compound colliders, capsule approach/walk tests and down-rays, pass both sides; no broad solid boxes occluding intended openings |
| V7-06 | Seal oblique portal gaps | 04, 05 | stone-matching recessed side/rear seals inside exterior envelope, rays and renders from screenshots' left/right angles at 0/early/mid/late/awake states, outside cannot see hall, top shaft stays usable |
| V7-07 | Expanded finale core choreography | 00; no need to rebuild unrelated art | 54s scrubbable state timeline, inward-facing heads and eye-origin beams, pillar attitude/orbit/convergence/burst, original master-diamond mesh, final stable orbit; deterministic reversal/reset |
| V7-08 | Island restoration colour/runes/dust | 07 | six coloured reflected beam hits on measured ground, terrain/mountain-conforming waves, multi-second rune glows then slow upward dust; no full-screen flashes/flicker; sustained final diamond and completion event once |
| V7-09 | Runtime/network/interaction regression | 01–08 | owner swim/shore/jetty exits and real-time host stability, all-six gate, repeated play/reset/reverse, physical E route if available, second-peer observations if available; label unavailable Steam/standalone/multiplayer checks honestly |
| V7-10 | Final review delivery and handoff | 09 | one final video after checks pass, labelled swim/underwater/waterfall/cave/temple/finale coverage, contact sheet, complete report, clean stopped dormant scene, writer none, resumable handoff |

## V7-01 investigation details

`SurfaceSwim.fbx` was copied from the local **“Swimming To Edge”** take. V6 set loopTime on its entire imported range; that does not make an approach/end-pause clip a good continuous swim cycle. Inspect hips/hands/head motion over time and compare it with the user's recording. Trim to the recurring useful stroke with matching boundary pose (or use a better existing local swim take if the library has one). Preserve Humanoid retargeting, in-place root locks and shared animator guards. Do not repeatedly cross-fade/restart the state to hide a pause. Continuous swimming still needs a shore/depth hysteresis check: verify the motor does not toggle the animator every shallow-water fixed step. Save source range and measurable pose deltas in the report.

## V7-02 water presentation details

V6's inward shell colours the underside of the surface, but does **not** tint the view when the camera looks down through the volume at ground. Diagnose in that viewing direction. Prefer a bounded camera underwater effect driven by the same river-triangle sampler, including depth-based colour/fog and a soft crossing of the surface. Avoid changing global fog/sky for unrelated cameras or leaving RenderSettings altered on disable. Share logic between the live follow camera and verification cameras. Keep the existing O1 shader copies/waterfall blend intact. Make source geometry/material copies before bank/cave changes. No paid packages or full-scene refraction framework.

## V7-04 / 06 transformation contract

The user rejects the structure visible in screenshots 2–3 even when it is only a transition part. Identify the actual selected meshes (the V5 hood plus any V4 backing/roof/enclosure or old carved doorway slabs); removing just the name `V5_PortalStoneHood` is insufficient if another box survives. Record local bounds/paths and archive old pieces safely. Build a double-sided flat slab with its matching collider and no doorway notch. Its position/depth must be measured against the original front and P4 portal; do not move the whole portal to conceal a gap.

- Dormant: original small door and hall traversable; temporary solid mask hidden/nonblocking.
- Start of transformation: mask eases into place before the dismantling exposes the hall; ground entrance becomes blocked. Do not introduce a visible box/roof.
- Portal arriving/awake: mask and recessed side seals prevent peeking into the hall behind the portal; no projecting roof above the portal. Stone frame remains solid to capsules. Portal face remains blocked as in current game until actual portal travel is implemented.
- Upper altar hatch: remains the later route into the persistent hall once awakening is complete. Keep shaft/rope/light and interior colliders intact.
- Reverse: restores the exact dormant entrance/mesh/collider/material states. Never remove a failing oblique closure test merely to obtain a pass.

## V7-07 / 08 proposed 54-second story timing

This develops the user's direction, not a substitute story. Tune pacing after watching the result at normal speed.

| Seconds | Story beat | Required motion/readability |
|---|---|---|
| 0–8 | Six heads answer the island | staggered buoyant arcs into a shared orbit; each rotates to face the centre **before** its eye beams start; no snapping/reversed lasers |
| 8–18 | Gathering | coloured paired eye beams converge on the focus; floating pillar ring tilts inward and gradually accelerates; heads keep looking at the moving focus |
| 18–26 | Master diamond forms | pillars follow curved inward paths, orbit tightens, energy condenses into a large original green/teal faceted diamond; form it progressively without a white flash |
| 26–32 | Magical outward release | pillar stones sweep outward into safe authored orbits/poses with eased deceleration; no player-hitting physics, no flashing “explosion” |
| 32–42 | Restore the island | the diamond reflects the six colours into distinct measured ground targets; rune/light waves travel over the island and selected mountains, following surfaces rather than floating in the sky |
| 42–50 | Spirits stir | runes hold for several seconds, then dissolve into capped, softly glowing dust rising into the sky; reflected beams and eye beams ease off |
| 50–54 and idle | The island is saved | master diamond remains afloat; heads settle into slow orbit while facing it; stable island-restored state; one completion event for the later spirit-animal return |

Implementation: extend/refactor the existing deterministic `TempleFinale`, do not add an independent real-time coroutine for each head. Capture authored rest references/baselines; P6 already evaluates heads/pillars before finale, so apply finale overrides after that base evaluation. Eye origins must come from the actual eye meshes, not forehead centres. Test head forward/eye-beam dot products at several times. Keep no-progress/fewer-than-six-heads off. Interrupted activation/reverse/reset must clean up all overrides and return exact transforms/visibility. Completion event is Play-only, once per real completion, not caused by an edit-mode scrub.

Use a native low-poly original gemstone (inspiration is a large fantasy emerald, not a copied Sonic asset). Use batched terrain-conforming rune overlays and capped dust rather than thousands of spawned objects. Initial working budgets: <=12k added visible vertices, <=24 added draws and <=128 active dust particles; measure actual counts and frame time, then adjust the design if the budget is exceeded. No rapid brightness oscillation, strobe, fast cuts or strong camera shake. Keep the 3090 available to the overnight queue.

## Regression baseline and known limitations to carry forward

V6 reports are in `reports/V6/`. They include exact reverse, A2 9/9, six temple routes, upper rope Play pass, initial swim Play pass, finale event pass, and a **failed** strict jetty-to-deck landing check (climb reaches the parapet). Expanded async tests also lost the owner during startup; that cause was not established. Do not silently replace those failures with a tag/collider count pass. The user's new screenshots supersede earlier closure/material/underwater acceptance claims.

Network state for heads/hatch/finale remains local in V6. V7-09 must either verify the necessary co-op sync with a peer or explicitly record it as remaining work; no claim that PurrNet animation sync alone synchronises the entire island restoration. Asset visual review is not equivalent to a gameplay/network test.
