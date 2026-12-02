# Echo Realms B4

**RESULT: FAIL.** The traditional replay and the Echo integration checks passed. Studio reopened the Echo job, but the capture API returned desktop wallpaper. The managed workspace blocked the repo agent skill update.

## Built

- AI Room Studio and Room Creator offer six room kinds. A saved job or revision can override the default kind and its validation mode. The same Studio workflow accepts freeform briefs and reference images. Recipes use ordered Unity [layer sets](../../../../../Assets/_Game/Scripts/Editor/Room/RoomStudioLayerSet.cs), optional B1 camera profiles, optional B2 bake inputs, and explicit renderer material slots. The editor saves the chosen settings beside the prefab. [Studio build and validation](../../../../../Assets/_Game/Scripts/Editor/Room/RoomStudioTools.cs), [composition and capture](../../../../../Assets/_Game/Scripts/Editor/Room/RoomStudioCapabilities.cs), [Room Creator](../../../../../Assets/_Game/Scripts/Editor/RoomCreatorWindow.cs).
- **B2 Terrain Study v04** lives under `Assets/_Game/Rooms/StudioDrafts/EchoStudioFixture/v04/`. The plan mounts the baked terrain at the Studio origin, replaces the fixture perimeter with the socketed Studio shell, and clears scatter that crosses the sampled camera orbit. The ordered layers select the B2 ground and override WarmLook with CoolLook. The isolated pool contains this single candidate plus the stock start and end room settings. [Plan](echo_plan.json), [job](echo_job.json), [Unity build response](echo_build_reply.json), [room listing and pool readback](studio_room_listing.csv).
- **Floodgate Court** reopened in its existing Studio job. The replay used its saved v02 plan and previous candidate and saved a new draft under `Assets/_Game/Rooms/StudioDrafts/EchoStudioFixture/Traditional/v03/`. The first scratch replay changed material slots when it reapplied the default theme. The final replay preserved all 68 renderer-slot bindings using the prior candidate for unchanged pieces on automatic-theme revisions. [Job open](traditional_job_open.csv), [first comparison](traditional_first_material_comparison.csv), [final comparison](traditional_material_comparison.csv), [replay capture](traditional_replay.png).

## Checks

| Check | Result | Evidence |
| --- | --- | --- |
| Traditional job reopened and regenerated | PASS | [Job open](traditional_job_open.csv), [regenerated south entry](traditional_replay.png) |
| Traditional material bindings preserved | PASS | [68 matching slots](traditional_material_comparison.csv), [before](traditional_materials_before.csv), [after](traditional_materials_after.csv) |
| Traditional validation output preserved | PASS | Fresh before/after floor and summary CSVs matched byte for byte for seeds 1000, 105729 and 210458. [Before floors](traditional_before_floors.csv), [after floors](traditional_after_floors.csv), [before summary](traditional_before_summary.csv), [after summary](traditional_after_summary.csv) |
| Echo plan bakes the B2 fixture, with ordered layer overrides | PASS | Seed 1201 and the B2 manifest SHA-256 matched. The candidate uses CoolLook from the last layer. [Manifest](echo_bake_manifest.json), [candidate checks](echo_checks.csv), [profile readback](studio_room_listing.csv) |
| Versioned Echo room appears in the normal Room Definition picker | PASS | Unity reopened the job in AI Room Studio and found the candidate in the standard RoomDefinition asset query. [Job data](echo_job.json), [Unity registry readback](studio_room_listing.csv) |
| Isolated generated-floor coverage | PASS | Candidate present in 3/3 floors. All nine Echo socket, bounds and containment checks passed. [Floor rows](echo_floors.csv), [B3 generated checks](echo_generated_checks.csv), [pool readback](studio_room_listing.csv) |
| B3 route grade, collision continuity, and water | PASS | 10,175 continuity samples, 2,575 slope samples, and two verified walk-outs. The maximum measured route grade was 16.41°. [B3 candidate checks](echo_checks.csv) |
| B3 grounding, overlap, vegetation and feature dispatch | PASS | The checks ran. This fixture declares no manual organic contact groups, stairs, ramps or bridges. The B2 bake supplies its procedural scatter checks. [Studio dressing report](echo_dressing.md), [B3 candidate checks](echo_checks.csv), [B2 scatter evidence](../B2/scatter_instances.csv) |
| B3 camera clipping and skyline | PASS | 2,960 route camera samples and 2,640 sealed-aperture skyline views. The final checks found zero forbidden pixels and zero camera obstructions. [Camera result](echo_checks.csv), [skyline samples](echo_mask.csv), [ID witness](echo-mask.png) |
| B3 unresolved route | PASS | Both socket directions were reachable in the sampled capsule search. The fixture has no required mechanism. [Route report](echo_unresolved_route.md), [per-check data](echo_route_checks.csv) |
| Echo capture dispatch | PASS | [West approach](echo_west_approach.png), [ford](echo_ford.png), [fitted cave](echo_cave.png), [reverse approach](echo_reverse_approach.png) |
| Studio window screenshot with kind selector | FAIL | The Studio window had Unity focus while the editor application was inactive. Standard and DPI-adjusted reads returned wallpaper, and the MCP barred the native Windows API. [Window state](studio_window.csv) |
| Repo agent skill updated | FAIL | Managed filesystem rejected the write to `.agents/skills/ai-room-studio/`. The staged patch passed `git apply --check`. [Proposed skill and tool contract](agent_skill.patch) |
| Scope and editor closeout | PASS | Console reported 0 errors in Edit mode. The Unity lock was released and the scoped change list contains no shipped scene, catalog, build profile or live pool. [Editor state](editor_state.csv), [scope](scope.csv), [files](commit_paths.txt) |

## Reproduce

The local job is `Library/RoomStudio/echo_studio_fixture`. Open its `job.json` in AI Room Studio. The tracked job, plan and route intent preserve the selections used here. The Studio job operations `build`, `validate`, `capture`, `dressing-audit` and `unresolved-route` produced the results above. Run [check_evidence.py](check_evidence.py) to compare the exported traditional and Echo outputs.

## Open issues

- The Studio window still needs a capture from a foreground Unity desktop, and the staged skill patch needs to be applied where the repo skill directory is writable.
- B4 used a sampled capsule search and static camera captures. It did not repeat B2's live controller walkthrough. The enclosure is a test shell with visible masonry. Presentation, generated door transitions and live interaction timing for authored realms remain with their assigned packages.
- The legacy B3 unresolved-route tool still expects a bake manifest for any Echo-bound prefab. Studio's static validation treats the bake as optional. A hand-fitted Echo room without a manifest needs the B3 tool owner to align that approval check.

The external Claude handoff directory is outside this session's writable workspace. This report is the handoff.
