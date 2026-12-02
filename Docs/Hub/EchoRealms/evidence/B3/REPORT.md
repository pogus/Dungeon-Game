# Echo Realms B3 validation

B3 adds validation for rooms that bind an `EchoRealmRoom` profile. The four existing validators continue to run their traditional room paths and produce the same legacy audit tables on the inputs exercised here. The Echo tests use a 12 × 12 m slabless draft, a protected alcove, two generated doorway connections, and separate Play fixtures. The deterministic check rebuilds the approved B2 plan twice and compares the results with the saved manifest. [Fixture assets](../../../../../Assets/_Game/Rooms/StudioDrafts/EchoValidatorFixtures), [B2 manifest](../../../../../Assets/_Game/Art/Environment/EchoRealms/BakeFixture/Baked/manifest.json), [legacy comparison](legacy_compare.csv).

## Built

- **WorldGenAuditV9** reads the Echo placement volume, validates physical collider extents and socket collars, and checks the capsule and jump envelope using the generated socket and seal state. The per-floor Echo table includes node, seed, first failure position, probe count and duration. [Audit source](../../../../../Assets/_Game/Scripts/Editor/Levels/WorldGenAuditV9.cs), [generated fixture audit](dispatch/echo_fixture.csv).
- **DressingAudit** dispatches authored organic footing, physical contact, coplanar faces, vegetation clearance and feature-to-landing checks. The validator uses the legacy coplanar triangle test for organic renderers and samples interior contact for closed non-convex collision meshes. [Audit source](../../../../../Assets/_Game/Scripts/Editor/Room/DressingAudit.cs), [fixture dressing table](dispatch/dressing.echo.csv).
- **UnresolvedRouteCheck** adds terrain seams, slope, water, marker and bake checks alongside its unresolved and resolved capsule search. The reference alcove is protected until a gate moves. The failing prefab removes a side partition and exposes it from both socket approaches. [Audit source](../../../../../Assets/_Game/Scripts/Editor/Room/UnresolvedRouteCheck.cs), [protected fixture](dispatch/route_reference.md), [bypassed fixture](dispatch/route_bypass.md).
- **StudioRouteCheck** adds a room-local camera and shell ID sweep, follows camera clearance in Play and samples the visible action response after the real interaction. A separate two-room fixture repeats B1's same-process AB and BA comparison with an isolated light and a deliberately leaking global light. [Audit source](../../../../../Assets/_Game/Scripts/Editor/Room/StudioRouteCheck.cs), [validation tools](../../../../../Assets/_Game/Scripts/Editor/EchoRealms/Validation), [paired render table](play_checks.csv).

## Evidence

The control tables report actual outcomes. An intentionally broken fixture must produce FAIL and a reference fixture must produce PASS. The package check passes when both outcomes match the expected outcomes. Durations measure the individual probes, including synchronous rendering and readback where applicable. Interaction response uses elapsed wall time and records game time separately. [Edit controls](edit_checks.csv), [Play controls](play_checks.csv), [machine-readable comparison](checks.csv).

The interrupted checkout had a missing coplanar helper and a renamed snapshot with an invalid constructor. The first Edit run also exposed four faulty reference cases. The final rerun uses the corrected socket inset, ramp transition, camera-based depth rendering and isolated bake calls. [Compile recovery](compile_resume.csv), [first Edit run](first_edit_checks.csv), [corrected Edit run](edit_checks.csv).

The first Echo Studio walk completed the eight stops and moved the gate within 0.013 seconds. The route camera clipped into the temporary backdrop past the south socket at room-local Z = −7.48 m. The revised Studio scene uses supported, walled approaches and the route crosses both thresholds. [First route](dispatch/studio_first_route.md), [camera finding](dispatch/studio_first_play.csv), [revised route input](dispatch/studio_input.json), [fixture dependency hashes](fixture_inputs.csv).

On the revised run PLAYER_master reached both ends at Z = ±7.25 m, walked into the alcove after operating the gate, and passed all eight stops. The follow-camera probe found zero obstructions across 979 samples. The gate first changed visibly at 0.013 seconds, with a maximum consecutive mean-luma change of 0.114/255. [Route outcome](dispatch/studio_v01-route-check.md), [Play checks](dispatch/studio_v01-echo-play.csv), [frame timing](dispatch/studio_v01-echo-stop-3_frames.csv), [south approach](dispatch/studio_v01-play-00-south-approach.png), [north approach](dispatch/studio_v01-play-07-north-approach.png).

In the final paired-room Play fixture, the local profile and light change affected 92,627 pixels in room A and zero in room B. Both camera orders matched. The deliberate spill changed 88,372 pixels in room B. The fixed gate view recorded a visible change at 0.019 seconds and 5,500 changed pixels by 0.109 seconds. The delayed indicator first changed at 0.739 seconds and failed the deadline. The largest consecutive mean-luma change across the two response controls was 0.421/255. [Lighting pixels](light_reference_pixels.csv), [spill pixels](light_spill_pixels.csv), [Play controls](play_checks.csv), [gate frame trace](response_reference_frames.csv), [delayed frame trace](response_late_frames.csv).

## Results

| Check | Result | Passing control and time | Failing controls and time | Evidence |
| --- | --- | --- | --- | --- |
| Socket alignment and collar flatness | PASS | reference PASS (3.668 ms) | socket off plane FAIL (0.496 ms)<br>collar tilt FAIL (0.531 ms) | [Edit control table](edit_checks.csv) |
| Footprint and vertical bounds | PASS | reference PASS (5.114 ms) | collider outside vertical bound FAIL (0.548 ms)<br>collider outside footprint FAIL (0.489 ms) | [Edit control table](edit_checks.csv) |
| Terrain and collision continuity | PASS | reference PASS (25.709 ms) | collision tile removed FAIL (3.430 ms) | [Edit control table](edit_checks.csv) |
| Controller slope | PASS | reference PASS (2.836 ms) | grade over controller limit FAIL (3.491 ms) | [Edit control table](edit_checks.csv) |
| Natural-object grounding | PASS | reference PASS (2.870 ms) | floating rock FAIL (0.074 ms)<br>buried rock FAIL (0.047 ms) | [Edit control table](edit_checks.csv) |
| Organic overlap and z-fight | PASS | reference PASS (7.263 ms)<br>separate non convex rocks PASS (0.093 ms) | duplicate rock faces FAIL (11.570 ms)<br>overlapping organic solids FAIL (0.162 ms)<br>overlapping non convex rocks FAIL (2.579 ms) | [Edit control table](edit_checks.csv) |
| Vegetation clear width and headroom | PASS | reference PASS (5.803 ms) | foliage over route FAIL (2.934 ms) | [Edit control table](edit_checks.csv) |
| Stairs, ramps and bridges | PASS | reference PASS (5.468 ms) | unconnected feature landing FAIL (1.885 ms)<br>raised ramp landing FAIL (1.472 ms) | [Edit control table](edit_checks.csv) |
| Water bed and exits | PASS | reference PASS (3.271 ms) | ford has no bed FAIL (0.381 ms)<br>ford exit blocked FAIL (0.291 ms) | [Edit control table](edit_checks.csv) |
| Habitat and spawn marker ground | PASS | reference PASS (3.649 ms) | unsupported marker FAIL (0.058 ms) | [Edit control table](edit_checks.csv) |
| Boundary capsule and jump containment | PASS | reference PASS (27.180 ms) | slabless perimeter open FAIL (21.743 ms)<br>jumpable perimeter FAIL (19.452 ms) | [Edit control table](edit_checks.csv) |
| Roof, backdrop and seam ID sweep | PASS | reference PASS (2895.199 ms) | roof peek FAIL (2795.289 ms)<br>roof seam FAIL (2826.805 ms) | [View table](mask_reference.csv), [roof](mask_roof_peek.csv), [seam](mask_roof_seam.csv) |
| Camera clipping along the route | PASS | reference PASS (8.925 ms) | camera eye inside crossbar FAIL (4.947 ms)<br>camera hits render only geometry FAIL (6.055 ms) | [Edit control table](edit_checks.csv) |
| Two-room lighting isolation | PASS | room local light PASS (151.958 ms) | light spills to second room FAIL (175.806 ms) | [Isolated pixels](light_reference_pixels.csv), [spill pixels](light_spill_pixels.csv) |
| Visible interaction within 0.4 seconds | PASS | gate responds PASS (1094.072 ms) | indicator after point four seconds FAIL (1073.455 ms) | [Gate frames](response_reference_frames.csv), [delayed frames](response_late_frames.csv) |
| Deterministic bake hash | PASS | reference PASS (1363.322 ms) | changed bake seed FAIL (1025.373 ms) | [Edit control table](edit_checks.csv) |
| Unresolved route bypass | PASS | reference PASS (408.685 ms) | bypass FAIL (285.654 ms) | [Reference](dispatch/route_reference.echo.csv), [bypass](dispatch/route_bypass.echo.csv) |

| Verification | Result | Evidence |
| --- | --- | --- |
| mixed WorldGen dispatch | PASS | [Three generated floors](dispatch/summary_fixture.csv), [per-node checks](dispatch/echo_fixture.csv) |
| DressingAudit dispatch | PASS | [Dressing report](dispatch/dressing.md) |
| UnresolvedRouteCheck dispatch | PASS | [Reference](dispatch/route_reference.md), [bypass](dispatch/route_bypass.md) |
| StudioRouteCheck dispatch | PASS | [Controller route](dispatch/studio_v01-route-check.md), [Play checks](dispatch/studio_v01-echo-play.csv) |
| Unity closeout | PASS | [Editor state](editor_state.csv), [scope](scope.csv) |
| Git HEAD legacy comparisons | PASS | [Comparison table](legacy_compare.csv) |

### Captures

- [Roof and backdrop ID contact sheet](01_mask_contact.png)
- [Two-room lighting contact sheet](02_lighting_contact.png)
- [Interaction response contact sheet](03_response_contact.png)

## Legacy baseline

The before run compiled source read from Git HEAD `ff2d0a9`. The transient copies renamed classes, omitted duplicate menu registrations and used a separate Studio pending key. The before and after runs consumed the same live read-only floor inputs, scene and player dependencies. Floor and summary CSV files were compared byte for byte. Dressing JSON and props tables and unresolved-route JSON were compared with timestamp and checker hash metadata excluded. [Source provenance](legacy_sources.csv), [before tables](legacy_before), [after tables](legacy_after), [comparison](legacy_compare.csv).

All 204 generated floor rows, four dressing candidates and 17 unresolved route reports matched. The dressing outputs retained three PASS and one FAIL. The unresolved-route outputs retained 13 PASS and four FAIL. Both full Keepers Cache v04 Studio runs passed 21 stops with 26 matching outcome rows and a maximum stop position delta of 0.036 m. One earlier patched replay timed out at spawn after Unity was observed at frame 2. Staging Game view and requesting a player loop update preceded the successful repeat. [Studio before](legacy_before/studio_route.md), [Studio after](legacy_after/studio_route.md), [initial timeout](legacy_after/studio_first_timeout.md), [timeout state](legacy_after/studio_timeout_state.csv), [comparison](legacy_compare.csv).

The temporary HEAD validator copies and comparison driver were removed after the tables matched. Unity compiled the remaining package and the final Dressing comparison was rerun on the delivered source. [Compile recovery](compile_resume.csv), [scope](scope.csv), [comparison](legacy_compare.csv).

## Reproduce

In idle Edit mode use **Tools → Reliquary → Echo B3 → Build fixtures**, then **Run Edit controls**. Use **Arm presentation fixtures** and enter Play for paired lighting and response controls. **Arm Studio route** stages the controller fixture for a separate Play run. Both Play tests return to Edit mode when their output is written. Run the evidence checker and contact sheet tool from the project root. [Evidence checker](check_evidence.py), [contact sheet tool](build_contact_sheets.py).

## Open issues

The fixture coverage is sampled. New candidates still need their own declared routes, contacts, water exits, and excluded shell renderers. The camera check retains LOD0 mesh geometry and the supported collider set. The non-convex contact probe samples vertices and face centroids on closed collision meshes. Full-size Grove and Grotto camera, traversal and performance runs remain with their assigned packages.

## Closeout

Unity rewrote the dynamic MainMenu font atlas during fixture import. The file was restored byte for byte. The scope readback found zero changed shipped scenes, live pool or catalog assets, or build profile and project configuration files. The original MainMenu remains open in Edit mode with zero Console errors. [Scope readback](scope.csv), [editor closeout](editor_state.csv).

The external Claude handoff directory is outside this session's writable workspace. This report is the handoff. [Package files](commit_paths.txt), [ledger](../../LEDGER.md).
