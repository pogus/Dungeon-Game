# V7 first implementation checkpoint — 2026-11-11

Shared plan: `Docs/Hub/Overnight/MASTER_PLAN_1111_V7.md`.
Resume/progress: `Docs/Hub/Overnight/V7_PROGRESS.md`.

This is **the start of the user's new package**, not a claim that all V7 work is finished. Full feedback and the proposed 54-second island-restoration finale are preserved in the plan. No commit, push, sending or publication. Existing uncommitted V6/user work retained; saved-as-copy V7 starting scene is `Docs/Hub/backups/Lobby_scene_20261111_V7_pre.unity`.

## Implemented and checked

- **Continuous swimming:** measured the full source take's near-still tail after 3.25 seconds, then derived a 2.2-second loop from source frames 6..72, with matched end values/tangents. Source FBX preserved. `SurfaceSwimCycleV7.anim` drives the shared `Surface Swim` state; old V6 recovery reruns retain the new clip. Five source-curve loops passed; retargeted Rebel paired-hand movement stayed .089.. .452m per .2 seconds across five cycles. Final actual-owner Play passed **5.10 stationary loops**, no measured near-still interval, **3.08m moving swim**, and shallow-water exit. Evidence: `swim_clip_baseline.txt`, `swim_cycle_check.txt`, `swim_retarget_check.txt`, `swim_play.txt`.
- **Underwater presentation implemented:** URP fullscreen depth fog/tint is bounded by the real camera's position in the sampled river volume. It colours the ground-facing view, not just the underside of the sheet. Dry, preview and reflection cameras skip it; global RenderSettings fog is untouched. Ground-facing before/after images inspected. Static dry-hall control: **0/255** RGB difference. Camera-depth samples: submerged .5m, above/dry 0. Installed on PC and Mobile renderer assets; Mobile asset was serialised/upgraded by the current Unity version, but mobile runtime/performance is not tested. Evidence: `underwater_down_before.jpg`, `underwater_down_after.jpg`, `underwater_dry_control.txt`.
- **Named collision repairs:** matching MeshColliders added to all seven `SM_Env_Rock_Cliff_01` instances (**364** physical surface rays), nine structural shingle-roof pieces across matching buildings including `storehouse_14` (**471** surface rays), and portal `Frame_Stone` (**48** surface rays). PortalFX's existing inactive Visuals parent hides collision when dormant and its frame transform carries collision during the rise. No solid collider was put across the portal opening. Player-sized capsule tests of exact geometry translated into empty space passed **both columns and header**, and **all nine roof landings**. These are physical capsule checks, not a live-owner walk across every structure. Evidence: `rock_collision_check.txt`, `roof_portal_collision_check.txt`, `capsule_collision_check.txt`.

## Still open

- Waterfall/bank red outline and river continuing into the blocked cave: **not changed**.
- Rejected hood/box/notched wall -> one flat transformation mask: **not changed**. Both oblique portal gaps still require the new side-seal package. Preserve upper altar access and the hall.
- Expanded finale, inward-facing heads/eye origins, pillar choreography, master diamond, reflected coloured ground/mountain runes and dust: **planned, not implemented**. Spirit animals themselves are the later story stage; the plan reserves a completion hook.
- Underwater fog needs wider camera-crossing/bank/deep-water/cave visual checks. No mobile performance test or full-river coverage claim.
- Other roof styles need auditing. Full-scene owner collision traversal, the older jetty-to-deck landing failure, second-peer/Steam/standalone and physical-keyboard interaction remain V7-09 work.
- No new final showcase video yet. V7-10 explicitly defers the full render until the remaining packages pass.

Failed attempts are retained in `failed_attempts.txt`. Do not confuse a source compile, isolated capsule pass or new clip boolean with all gameplay checks passing. Read `V7_PROGRESS.md` for the next package and repeatable helper names.

Final checkpoint regression: exact P6 reverse hash matched, six temple routes passed, A2 forecourt walks **9/9** passed. Final Unity state: stopped, not compiling, scene saved clean and dormant, hatch closed. Final console check returned zero errors after the earlier recorded test-probe failures were cleared. Writer released to none. Git HEAD remains `384b175`; `git diff --check` passed (existing CRLF normalisation notice only).
