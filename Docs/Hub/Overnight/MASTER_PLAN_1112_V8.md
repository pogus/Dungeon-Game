# V8 implementation plan — user review, 2026-11-12

This is the work package shared by Codex and Claude. Plan/checkpoint f48c189 was completed 2026-11-12. The user authorised implementation on 2026-11-13, progressing in complete packages and updating Markdown before context/token limits. See V8_PROGRESS.md for actual state. No push. Keep the current branch and preserve unrelated working changes.

## Baseline and what is actually finished

V7 baseline: `reports/V7/REPORT_V7.md`, `V7_PROGRESS.md`, and the saved Lobby_scene. At planning inspection Unity was stopped, not compiling, with a clean saved scene. Existing uncommitted V6/V7 implementation is being checkpointed, not labelled visually accepted.

Retain the verified continuous swim cycle, bounded underwater camera effect, repaired village structural collision, upper hatch/rope gameplay, inward-facing heads/actual-eye beams, deterministic finale clock/reverse, and grass-disconnect fix. V7's local checks passed: 307 structural targets/7,522 rays; 78 roof landings and 78 underside contacts; owner swim/camera/shore, jetty and rope routes; local UDP remote swimming; 7,969 finale assertions. **Those checks did not prove all scene objects have collision, all portal/top seams are closed, the bank silhouette is correct, or the finale has enough impact.**

Latest visual review reopens the hatch surroundings, top/portal seams, bank geometry/foam, cave lip/flow and finale presentation. V7's 354 closure rays missed the new sight lines; its foam reduction is explicitly rejected; its 365 rune locations miss major left-side mountains; its small dust is not sufficiently readable. Do not carry those items forward as visually finished.

References: `user_feedback/1112_V8/reference_01.png` through `reference_07.png`. Screenshot index and original paths are in that directory's README. User feedback takes precedence over earlier V7 design assumptions.

## Work ledger

Only mark VERIFIED after implementation plus the evidence below. After each package update V8_PROGRESS.md with changed paths, exact results, saved scene state, remaining defects and next action. Preserve source meshes/materials before edits; stop Play before script edits; one Unity writer; no old whole-scene builders. Check GPU availability before heavy particle previews or rendering. No flashes, strobes or fast cuts.

| ID | Package | Initial status | Dependencies |
|---|---|---|---|
| V8-00 | Preserve review, plan and V7 checkpoint | ACTIVE | none |
| V8-01 | Reveal the intended V4_HatchStone design with surgical edits | TODO | 00 |
| V8-02 | Close real top-edge and both portal-flank seams | TODO | 01 |
| V8-03 | Correct protruding bank/water geometry; restore liked foam | TODO | 00 |
| V8-04 | Make water visibly clear the cave lip and continue inward | TODO | 03 |
| V8-05 | Whole-scene solid-object collision investigation and repairs | TODO | 00; rerun touched geometry after 01–04 |
| V8-06 | Inventory existing particle assets; strengthen crystal formation | TODO | 00 |
| V8-07 | Route all six outgoing crystal beams outward | TODO | 06 |
| V8-08 | Connected rune-flow network over the entire island/mountains | TODO | 07 |
| V8-09 | Readable rune release/dust climax and lasting bridge glow | TODO | 08 |
| V8-10 | Regression, performance, review media and handoff | TODO | 01–09 |

## V8-01 — hatch stone and interior (reference 01)

1. Identify the exact selected `V4_HatchStone`, `SolidFlatMask`, `A4_Interior` and `V5_RestoredFrontStone` instances, mesh assets, local bounds, colliders and timeline ownership. Capture their current surfaces from the user's raised front angle and from inside.
2. Keep the hatch's liked design and the furnished A4 interior. Lower/trim only the mask's excessive top and the small obstructing interior strip. Prefer a versioned mesh copy with a bounded triangle/vertex edit over moving/scaling the entire hall or removing its ceiling. Preserve furniture, wall thickness, headroom, floor and rope shaft.
3. Trace `V5_RestoredFrontStone` at dormant, transforming, awake, hatch-open and reversed states. Archive/disable it if redundant; if it currently closes something, replace that necessary closure deliberately before removing it. Do not blindly delete by name.
4. Verify mask height/placement still blocks the ground entrance during transformation, without covering the hatch surround or recreating a hood/roof box. Compare untouched interior mesh regions against the source, not just a transform hash.

Accept: hatch design readable from reference 01's angle; no unwanted stone canopy in front; original room otherwise intact; closed/open hatch and full real-owner rope route pass; exact dormant restoration.

## V8-02 — top and portal seams (references 02–03)

Map every visible opening around the edited hatch terrace/top edge and both sides of the large portal. Inspect missing faces, back-face culling, disconnected surfaces, retired front-stone dependencies and timeline motion separately. Repair the actual missing surface with matching stone and collision where appropriate. Keep the outside silhouette continuous and the intended hatch opening functional; do not add another enclosing box.

Replace the weak visibility proof: an arbitrary stone hit somewhere along a ray is insufficient. From the user's elevated left/right/top angles, trace through each marked opening toward the intended boundary/interior and verify the **first relevant visible closure is at that boundary**, not a distant statue, backing wall or unrelated stone. Include front, raised flank, grazing and reverse/inside views. Render the exact circled regions at useful resolution.

Accept at dormant, early/mid/late transformation, awake and hatch-open states: no unintended see-through top/flank gaps, no visible hall from the circled exterior positions, no floating overlaps/roof cover, shaft remains usable. Retain negative controls for the real dormant doorway and opened hatch so tests cannot pass by sealing every opening.

## V8-03 — bank silhouette and foam (reference 04)

The target is the pointed water/shore protrusion in the circle, not merely the appearance of foam. Isolate the river, waterfall pool, water-volume shell, foam and ground one at a time from the exact near-vertical screenshot angle. Record which triangles create each spike. Use measured water/ground intersection and versioned geometry to trim/refit that local boundary; do not move the whole river or alter unrelated fishing/shore layouts.

Restore the fuller foam the user liked. Compare preserved V6/before-V7 material settings and user's recording; restore that appearance while solving the shape geometrically. Do not globally suppress foam to conceal a bad outline. Keep waterfall impact foam and the river/pool material transition convincing.

Accept: no pointed tongue/sheet sticking onto the bank from top, close oblique or player-height views; no new holes/folded triangles; fuller foam retained; existing swimming depth, banks and dry-camera controls still work. Show foam-on and geometry-isolation evidence separately.

## V8-04 — cave lip and visible continuation (reference 05)

Measure the actual cave entrance lip, existing floor/ceiling, blocker and water heights. The current water ribbon extending behind rock is not enough: it must visibly clear the marked edge and lead into darkness.

Preferred option: lower only the small obstructing lip using a copied local mesh/collider, if it can be done without deforming the surrounding mountain or exposing a hole. Fallback: author a local upstream surge/raised water reach feeding the cave, justified by the waterfall, then a descending flow inside. Do not raise the entire river or flood paths/buildings. Blend the water height, normal flow, foam and cross-section into the existing channel; no floating slab, hard water step or underwater ground leak.

Keep the short non-explorable limit. Accept from outside/player height: water visibly flows over/through the lip and continues into the passage; no exposed dry sill stopping it; existing player blocker remains effective. Verify changed floor/ceiling contact from below the roof, water sampler continuity, swim/shore regressions and exterior silhouette.

## V8-05 — whole-scene collision investigation

Expand beyond building-name matching. Start with a **read-only, per-instance inventory of every scene renderer/mesh and existing collider**, including `SM_Env_Rock_Pile_03`, other rock piles/cliffs/boulders, solid props, tree trunks, foundations, floors, stairs, walls, roofs, bridges/docks and portal/temple structure. Include inactive or animated objects in their relevant visible state and account for LOD groups rather than repairing every LOD duplicate.

Classify each instance as: solid with adequate coverage; solid missing/partial/disabled/wrong collision; deliberate pass-through decoration; trigger/interaction volume; water/VFX; archived/hidden; or needs investigation. Every exclusion needs a reason. Unknowns stay open rather than silently disappearing from the report. Check parent/compound colliders before adding duplicates, layer matrix against the actual player, scale/winding, triggers, MeshCollider cooking and moving/Rigidbody restrictions. Not every leaf, particle or grass blade should become solid.

Produce a persistent CSV/JSON plus readable summary: full hierarchy path, mesh/prefab, category, existing collision, missing reason, proposed repair and verification status. Group shared sources to avoid repeated investigation, but retain instance exceptions. Repair exact meshes or deliberate compound proxies; preserve real doors/windows/rope shafts and intended gaps. Avoid whole-object boxes through openings and blanket collider-add scripts.

Verification must cover sampled surface rays **and player-sized sweeps/contacts in relevant directions**: walls from both sides, roofs landing and jumping underneath, rocks/piles approached from multiple sides, floors/steps walked, bridge/deck traversal and dynamic states. Use actual collision layers. Close each manifest row with evidence or a documented intentional exemption; deliver remaining-unknown count explicitly. No claim of a scene-wide audit based on the previous 307-target family filter.

## V8-06 — wider emerald, much faster pillars and formation impact

Keep the emerald's approved green colour and head-facing/eye-origin fixes. Prototype a clearly wider silhouette (starting point about 1.8× current X/Z width, height retained; tune visually). Rebuild the facets as needed rather than making an accidental rounded egg. Keep its beam attachment points on the widened crystal.

Increase the peak pillar speed substantially: prototype roughly 3–4× the current peak with a smooth acceleration curve, strong spiral convergence, and a readable outward release. The user referenced a near-light-ring impression; use continuous trails/energy arcs to convey speed, not flashing intensity. Preserve head clearance and avoid player-hitting physics.

Inventory existing project/asset-library magic, impact, spark, trail and dust prefabs before building new effects. Record candidates, provenance/availability, URP compatibility, visual fit and measured cost. Preview a small shortlist in isolation. Reuse suitable assets with local material copies; no paid tooling or unnecessary imports of entire packs.

At convergence, visibly combine pillar energy and head beams into the crystal: a sustained compression glow, curved trails, then a controlled radial spark/mote release and crystal growth. Avoid a white flash or a single invisible burst. Review normal-speed impact and release at player distance before choosing final timing/budgets.

## V8-07 — outgoing beams (reference 06)

Replace the two downward paths that enter the temple. Author six clear outward island/mountain directions from the crystal's facets. Sample candidate targets against the full transformed temple/hall/roof envelope plus world occluders, not only a ground collider. Reject any outgoing segment that intersects temple structure before reaching the outside target. Recheck across the crystal's rotation/bob and the complete reflection phase.

Accept: all outgoing beams visibly leave the temple toward island regions; none enter roof, hall or facade. First world contact is the intended exposed ground/mountain site. Pair beam colours with the subsequent flow network. Head-to-crystal beams remain separate from these outward reflections.

## V8-08 — connected flow and full mountain coverage (reference 07)

Reuse the visual language and timing/data approach of the starting crystal-to-temple flow: inspect `PlatformEnergyA2`, its authored overlay meshes/materials, `RuneSquareSet` and `BridgeRunesA6`. Do not replace it with disconnected random glyphs or unrelated neon lines.

Build a surface-following connection graph from the six reflection hits through rune clusters, village ground/routes, bridges and **all major island/mountain regions**, especially the large left/back mountains in reference 07. Derive coverage from actual world/terrain bounds and a region inventory, not V7's limited rectangular grid. Include relevant separate rock/mountain meshes. Make arrival travel visibly along links and light each connected rune; branch and climb surfaces naturally, blending around sharp ridges with supported segments.

Provide an overhead/region coverage map with sampled sites, graph connectivity, arrival times and uncovered areas. Distinguish deliberate exclusions (water/sky/unsupported surfaces) from missed terrain. Fit every retained corner/segment to a surface and preserve readability at player distance; do not solve gaps merely by dropping large mountain regions.

Accept: a coherent coloured energy wave visibly connects the island rather than scattered isolated marks; all reference-07 regions participate; no floating lines, terrain clipping or water-crossing glow slabs. Reuse the established rune library.

## V8-09 — visible climax and restored island state

Replace the anticlimactic fade with a clearly readable release: connected runes charge/hold, lift as luminous glyph fragments or thin magical silhouettes, gently break into coloured motes, and rise into the sky in a travelling wave. Use enough visible size, duration and density that the player cannot miss the event; do not treat particleCount>0 as proof of visible impact. Existing particle-prefab shortlist informs implementation. No strobe, harsh screen flash or rapid camera cuts.

Bridge runes become lit as the wave reaches them and **remain visibly lit in the completed island state**, with restrained residual ambient motes/other suitable existing rune landmarks. The emerald and slow head orbit remain. Coordinate beam fade with the final release rather than fading the build-up before anything happens. Restore baseline on test reset/reversal without leaking particle/trail/light state.

Working pacing proposal: preserve the first head-answer beat, amplify gathering/formation, then allow a longer connected-wave/sky-release finale—about 64–68 seconds total if needed. This is a planning target, not an implemented duration or final artistic choice. Keep at least the opening animation's length; tune after normal-speed review. One completion event at the actual end. Spirit-animal return remains the next story hook, not an invented animal system.

Retained lit bridges are a visual completed-state requirement. Document its scope clearly: current progression is local; do not silently claim save persistence or shared party authority. Network/save integration, if expanded, needs an explicit design package rather than incidental SyncVars.

## V8-10 — verification and delivery

Regression: preserve V7 useful tests but update tests tied to changed geometry/timing. Exact reset/reverse, actual owner swim/camera/shore/jetty, original hall/door access, upper hatch/rope, all-six progression gate, completion once, repeated activation, local two-peer animation and clean disconnect. Archive failed attempts before clearing console. Start host fully and confirm its port before launching the clone; its cached EditorPrefs can be stale. A real Steam pair, device/mobile and standalone results stay unverified unless actually run.

Profile baseline and peak impact/wave/release in comparable Play cameras, including draw calls, particles/overdraw and frame-time distribution. V7's 128-particle/24-draw working budgets were too restrictive to serve as an artistic acceptance rule; replace them with measured, capped scalable effects. Do not use unlimited particles to conceal weak staging. Keep batching, culling and sensible PC/mobile quality controls. Editor frame timing is not a standalone benchmark.

Deliver one final normal-speed review after smaller checks pass: matched user angles for hatch/seams/bank/cave; clear before/after foam; collision manifest/report; crystal impact, six outward beams, connected whole-island flow, visible rune-to-sky release and lasting bridge state. Include ground/player-height and wide shots so readability is demonstrated. Hold one explicit game art preset across all capture batches; the V7 mixed-preset capture mistake must not recur.

Finish with saved clean dormant scene, writer:none, own test clone closed, exact passed/failed/unverified report, updated V8_PROGRESS.md and `C:/Users/pontu/.claude/handoffs/from-codex.md`. No push. Further implementation commits only within the user's continuing authorisation; do not mistake a checkpoint for visual acceptance.
