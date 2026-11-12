# V7 recovery and feedback package — 2026-11-11/12

Follow-up review: MASTER_PLAN_1112_V8.md / V8_PROGRESS.md supersede visual acceptance of hatch/seams, water boundaries/foam, collision scope and finale impact/coverage. The results below are historical V7 local-test evidence, not proof that the newly shown defects are resolved. V8 remains planned, not implemented.

Status: implemented and verified with the available Unity editor/local UDP checks. Final scene saved dormant; no commit or push. External/device and progression-sync limits are listed below.

Recovered Claude session `d8f7ecde-fe9c-4ed2-bddf-30ee86e6f207` under `C:/Users/pontu/.claude/projects/C--Users-pontu-Automation-always-on/`; Fable agent `a1949e291dcad5ddc`. Original recovery and actual unsaved Fable checkpoint are recorded in `../V6/REPORT_V6.md`. This V7 package implements the subsequent six screenshots, swimming recording, expanded finale story, and the user's additional all-wall/all-roof collision request. Existing uncommitted V6/user assets were retained. HEAD remains `384b175`, branch `refine/temple-awakening-v2`. No commit, push, publishing or messages sent.

The shared plan is `../../MASTER_PLAN_1111_V7.md`; the live ledger is `../../V7_PROGRESS.md`. Backups preserve both the initial live scene and the V7 continuation checkpoint. No backup was loaded over the user's live scene.

## Implemented and checked

| Area | Result and evidence |
|---|---|
| Continuous swim | Preserved the original local Mixamo FBX. Derived a 2.2s useful stroke from frames6–72, distributed seam correction and matched endpoint tangents. Shared Surface Swim state uses `SurfaceSwimCycleV7.anim`. Final actual owner:5.10 stationary loops, longest measured near-still interval0.000s, moving3.08m, shallow-water exit passed. `swim_play.txt`, `swim_cycle_check.txt`, `swim_retarget_check.txt`. |
| Underwater view | Camera-local URP depth fog, soft .18m crossing, triangle-bounded water lookup; no global RenderSettings fog edits. PC/Mobile renderer assets configured. Static dry-hall control exactly0 RGB difference. 69 depth/continuity/normal/dry checks and deep/foot/shallow/cave down-facing renders. Actual swimming follow camera submerged .327m, then rose to depth0; both captures reviewed. Mobile runtime remains unverified. |
| Waterfall/bank | Source mesh retained. 203 contact solutions,106 fold-safety reversions =97 net boundary moves. Solved residual .000283m is for solved contacts, not a whole-bank maximum. Foam-isolation renders identified the harsh white rim; final amount.65/max.14/width.35 softens it. Low-poly terrain contour remains intentional; no terrain or fishing layout was changed. `foot_softfoam.jpg`, `water_geometry_build.txt`. |
| Cave continuation | 21m descending ribbon continues the actual eastern river end into the short blocked passage. 43 centre stations continuous, upward normals; animated UV direction follows downstream. Surface-height floor rays account for the cave roof. Existing terrain stopped a 1.8m/.3m capsule atx258.19 after a requested20m approach fromx246; no blocker edited. Ribbon continues behind the obstruction rather than opening an explorable cave. `water_coverage.txt`, `cave_blocker_capsule.txt`, cave renders. |
| Walls/roofs/rocks | 235 added +72 updated structural MeshColliders,29 cached exact two-sided mesh assets. Full audit307 targets/7,522 bidirectional surface rays/0 failed targets. Includes3 Wall_FrontL and5 House_23 workshop structural pieces; all78 roof/canopy capsule landings,78 upward jump/underside contacts and3 portal-column/header approaches pass. Seven cliff-rock instances364 rays. Real door/window openings retained. Capsule geometry checks are not a claim that a live player walked every roof. |
| Flat wall and gaps | Rejected V5 hood archived inactive. Old notched/projecting permanent backing clipped from a preserved source copy. One solid no-door mask plus recessed flank seals grows16–20s, before facade dismantling; dormant entrance remains open. 354 front/oblique closure rays across six transition states. Front and inside renders reviewed; no projecting roof box. |
| Hall and upper access | Six full-scene capsule walking routes passed. Actual owner falling shaft grab, descent/lower landing, ascent/upper landing, jump-off and lower-hall approach grab all passed with the new mask/seals. `rope_play.txt`. Hatch interaction is invoked through the same Interact API; a physical E keyboard press was not performed. |
| Jetty | Actual real-time owner swam to the edge, grabbed, climbed onto parapet and continued onto deck at(170.39,55.38,309.60). This supersedes the earlier fixed-step fixture which stopped on the parapet. No traversal motor change was needed. `jetty_play.txt`. |
| Expanded finale | 54s, exceeding the36s opening. Buoyant inward-facing heads fan into safe orbital slots; paired beams originate from actual eye meshes. 24 pillars tilt inward, accelerate, converge as a large native faceted emerald forms, then sweep outward. Six colours reflect to measured ground points,365 batched terrain/mountain glyphs spread and hold, capped dust rises, beams fade, diamond and slow orbit remain.33 unsupported/sharp-ridge placements omitted. Existing completion hook is retained for later animal-return work. |
| Finale contract | 7,969 assertions pass: gates, true eye points, head facing, head separation, targets, dust presence/cap, final diamond/beam state, budgets, every retained rune corner and three arbitrary scrub/reverse cycles.1,460 corners have a maximum.060031m surface lift. Exact dormant hash AA78B12A736EAA90. Fine60Hz head-centre probe minimum8.5357m over first10s.1,748 new mesh vertices,20 main colour draws including dust, plus reused focus glow and gem depth/normal passes. `restoration_contract.txt`, `head_clearance.txt`. |

The corrected complete live run passed five-head gating,54s completion exactly once,57s forward owner stability with peak128dust particles,29s reverse and repeated activation. Owner displacement.02m; worst sampled editor frame1.108s including startup, not a standalone benchmark. A stopped-particle defect was caught and fixed before this run. At45s, all98 active dust particles were inside the renderer's world culling bounds. See `restoration_play.txt`.

## Corrections found during verification

`failed_attempts.txt` retains the failed fixtures and defects: lost owner during an early interrupted run; obstructed first swim fixture; animated JPEG mismatch; overly broad header collision probe; dynamic command namespace/API mistakes; stopped spirit dust; and crossing upper head paths. All-pair tests now enforce8m clearance, and the corrected particle-presence assertions pass. Early review stills showing the wrong gem winding, solid rune squares or outline ghosts were corrected with outward triangles, atlas alpha and URP depth/normal passes. Only the latest report/media should be used for review.

## Remaining verification limits

- Local UDP host/client swimming passed again after the grass fix: host moved3.081m with both rendered players connected; Guardian client observed3.67 continuous remote Surface Swim cycles. Actual two-person Steam and co-op finale/quest progression have not been verified. TempleHeadStates levelProgress and finale activation remain local as in V6; no new network synchronisation or persistence is implied.
- Standalone build, mobile device/profile and physical keyboard E input are unverified. Editor frame timing is not a standalone performance result; the first live run's worst sampled editor frame was1.192s including startup.
- Actual all-roof owner traversal and exhaustive island-wide camera exploration were not performed. Exact mesh rays/capsules and the named camera regions are the evidence above.
- Spirit animals, dungeon/credits transition, travel through the portal, and a new cave interior are later systems, outside this package.

## Review media

- `../../final_v5/V7_finale_54s_review.mp4`: normal-speed1280x720/24fps,1,344 frames/56s (54s story +2s saved-state orbit), gentle camera pullback during island restoration, no audio. All batches explicitly use ArtStyle_EtherealGlow's screen-outline settings; the earlier inconsistent capture was replaced. This is a deterministic Unity render, not a physical-keyboard gameplay recording.
- `../../final_v5/V7_finale_contact.jpg`:16 labelled timeline samples.
- `../../final_v5/V7_water_temple_contact.jpg`: actual owner camera crossings, water, cave and flat-mask views.

Final review contacts were inspected and video metadata verified with ffprobe. Rendering commands and contact-sheet script are retained under `../../scripts/`.

## Disconnect regression found by the extra peer check

After the host stopped, the client logged MissingReferenceException at GrassComputeScript.SetGrassDataUpdate: its one-second interactor cache still contained destroyed player components. The fix skips destroyed/disabled interactors, compacts live GPU entries, and explicitly sends a zero count when none remain. The repeated connect/swim/host-disconnect integration test passed: remote cycles observed, client continued after host exit, zero destroyed/null-reference or C# compiler errors, and its flagged test process exited itself. Evidence: `grass_disconnect_before.txt`, `grass_disconnect_after.txt`, `local_peer_host.txt`, `local_peer_clone_observation.txt`.

A direct private-method probe was blocked by the tool's namespace policy before execution and is not claimed as a passing test. Another dynamic probe lacked a HashSet assembly reference and was replaced with an integer mask. A cached local-test port mismatch was corrected by waiting for the host's confirmed port before launching the client. These fixture failures are retained separately from gameplay results.

## Final state and checks

- Actual player capsule and all307 structural targets use layer0; zero ignored player/structure layer pairs. Isolated capsule results therefore use the same collision-matrix pair as the game.
- Final A2 forecourt walks9/9; six temple routes; exact281-transform reverse hash AA78B12A736EAA90. Real progress gates checked independently of manual glow: zero/five flags stay off; six faded flags start the finale.
- New gem/rune/eye-beam/underwater/volume/cave shaders were found without shader errors. Final clean owner swim/camera/shore Play cycle passed again.
- One Unity.PlayMode.Editor DefaultScenario assertion occurred during the aborted/rapidly restarted port fixture. It was archived before console clearing and did not recur in the final clean Play cycle. Final main-console error/exception query returned zero entries. See `editor_restart_assertion.txt`; historical failures were not erased from the report.
- Scene is `Assets/_Game/Scenes/Lobby_scene.unity`, saved clean, stopped, not compiling; T0/finale0/hatch0/dust0. Test clone closed. Writer lock released to none. `final_saved_state.txt` records the state.
- `git diff --check` passes for changed scripts/docs (existing CRLF-normalisation notices only). HEAD384b175 unchanged. No commit, staging, push, branch switch, publish or send.

No current targeted check is failing. Manual Steam/device/keyboard and progression-authority verification remain explicitly unverified, not passing results. Do not rerun old full V4/V5/V6 builders over the saved V7 scene; use the V7 helpers and the shared plan.
