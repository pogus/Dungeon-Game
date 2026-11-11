# V5 temple Play-feedback fixes - 2026-11-11

Work stayed on `refine/temple-awakening-v2`. No backup was loaded over the open scene. The scene was clean at entry. Before changing it, I copied it to `Docs/Hub/backups/Lobby_scene_20261111_074653_V5_pre.unity`. The launcher's scene lock already named Astra.

The work followed the requested order: hall gaps, original portal position, altar hatch/rope, then head glow controls.

## What changed

The hall fan reproduced 66 open sight lines across dormant and awake states. They clustered around the two ends of the upper riser removed for V4's front access. Two closed stone patches add 48 vertices and 24 triangles with inside-facing and outside-facing surfaces. They use the exact Hub_StoneRuin material. The same initial fan then passed 83,764/83,764 rays.

The portal visuals now have zero local position, as in the baseline builder and the commit before 1a5757f. The existing 1.1 scale from A4 is retained. P4_Portal's root pose is unchanged. The blocker transform is back at original portal-local (0, 7.15, 0.9), confirmed against the archived original DoorWall. Its collision volume still closes the broad entrance. The former V4 backing and hall-front sections obstructed the restored portal. Their centre sections now retract on the existing 23-26.7 second slab timing; a stone hood closes the revealed vestibule. The small door's existing timeline was not reordered. This hood and the new portal approach need the lead's visual review.

The access component is now on Sanctuary_Altar at the temple top. Its stone slab slides sideways with E after awakening. The old crown is fixed again, and its former shaft and riser opening are filled with matching stone. The new 2.4 m square shaft cuts through copies of the body roof and hall ceiling and has stone lining. The rope, interaction point and lower latch have moved to the altar shaft. The rope is hidden while dormant. Bottom is portal-local (0.09, 1.24, 24.31), top is (0.09, 28.97, 24.31), upper landing is (0.09, 28.97, 21.91), lower landing is (0.09, 1.24, 23.01). The former components, collider definitions, cover and source meshes are retained disabled or as source assets, not deleted.

TempleHeadStates now exposes Use Manual and Manual Glow for each head. The override controls eyes and forehead rune together and survives P6 writes in Edit and Play. Disable Use Manual to return to levelProgress. Defaults remain off/zero. Existing level-progress activation and eased fades still pass A5.

## Verification and changed expectations

See `verification.txt`, `play_check.txt`, `glow_edit.txt`, `glow_play.txt`, `hall_final.txt`, `hall_hatch_open.txt`, and the mesh-count files.

- Final closed-hatch hall fan: 81,570/81,570 front-face triangle rays, zero misses. Open hatch: 81,561/81,561, zero misses. The intentional front entrance is excluded; the awake front vestibule has a larger opening because the portal is back in its original place. The open-hatch test additionally excludes nine rays through the intended shaft aperture. These are sampled geometric checks, not a proof for every possible camera position.
- V4 backing/roof rays: 126/126 across six timeline stages. The check now requires rendered stone collision surfaces across the replacement structure, rather than the old single backing collider. A floor or invisible portal blocker cannot satisfy a roof check.
- Portal position checks pass; all 12 approach-to-portal-face sight lines are clear.
- Shaft capsule clearance: 111/111 samples, plus a clear capsule cast to the upper landing. Closed/open hatch rays now check the altar roof and dais floor instead of the obsolete front shaft.
- P6 walks: 6/6. Their active portal stopping expectation moved from z about -8.9 to z about 0.05. A4 routes also pass at the restored position.
- P6 exact reverse: dormant and reversed hashes both `7ACC2E2321F38A6A`, 256 transforms. The former hash changed because five new animated clearance/hood transforms and the restored portal pose are now included. The exact-equality test remains intact.
- A2 walks: 9/9. A5 head checks pass. Both Edit and Play manual tests held 1 and then 0 on all 12 eye/rune renderers over separate two-second periods and a P6 step.
- Royal hall checks: roof 36/36, fitted collision mesh present, floor probes pass, envelope minimum clearance 0.419 m, terrain intrusion 0/25. Disabled source colliders are now treated as archives; the replacement mesh and physical floor checks are required.
- Full adapted TempleV4PlayChecks route passed with a real spawned owner player: falling grab, descent, lower landing, ascent, upper landing clear of the hole, jump-off, and approach grab from below. This is scripted input and interaction API testing, not a physical keyboard E walkthrough.

The mesh cut initially made unnecessary subdivisions. The final cut preserves triangles outside the aperture bounds and welds only identical position/normal/UV data. Unified_Body changed from 1,922 vertices / 1,128 triangles to 1,905 / 1,138. The fitted hall changed from 3,972 / 1,544 to 3,448 / 1,646, with its separated retracting front sections listed independently in mesh_counts.txt. Pre-optimization generated assets are archived under Docs/Hub/backups and excluded from version control.

A final regression caught Unity clearing the disabled hood collider's mesh reference during Mesh.Clear. The cleanup now restores generated collider references from their MeshFilters while preserving disabled source colliders. The complete numeric checks passed again after that correction.

## Review files and limits

Renders are saved as JPGs: step1*, step3*, step2*, altar_open.jpg, step4_head_manual_0/1.jpg and final*. I did not view or visually approve any image. The lead must review the hall corners, portal hood/approach, altar opening and head appearance. No video or image-based comparison with the user's screenshots was performed.

No multiplayer, peer synchronization, standalone build, Steam lobby, physical E-key feel or rope hand-placement test was performed. The access remains the existing local prototype. No swimming, water, finale beam or separately planned small-door sequence redesign was implemented. Work was serial; CPU temperature telemetry was unavailable from the queried LibreHardwareMonitor namespace, so no temperature claim is made.

The user's unrelated material edits remain outside the change: spacecustom.mat, P3b_Embers.mat and P6_Eyes.mat. The last was an in-memory value of 0.26 that became visible on disk during asset saving; it was not reset or staged. Backups, UNITY_WRITE_OWNER.txt, existing unrelated images, the brief/log and A3 README.meta are excluded.

Final scene/save and Git delivery status are recorded below after the final operations. The scene is already tracked by Git LFS. The external handoff path under C:/Users/pontu/.claude/handoffs is outside this session's writable roots, so the handoff is provided as `FROM_CODEX_V5.md` beside this report.

## Final state and delivery block

Unity saved Assets/_Game/Scenes/Lobby_scene.unity successfully. Immediately after saving it reported dirty=False, T=0, hatch=0 and ropeActive=False. All manual overrides and level-progress flags were checked dark. The saved-state gap check passed 126/126. The final console error query returned zero errors; see console_final.json. The complete owner-player rope route was rerun after the final mesh optimization and passed again.

No commit or push could be made in this session. Git LFS failed to write under `.git/lfs/tmp` with Access is denied. Explicit staging of the selected V5 paths then failed with `Unable to create .git/index.lock: Permission denied`. This environment mounts .git read-only and offers no approval escalation. Commit and push were not attempted after staging failed, so no stale or partial commit was pushed. HEAD remains a0f66db.

The exact intended paths are in commit_paths.txt. COMMIT_MESSAGE.txt was explicitly written as ASCII without a BOM and contains the requested Codex gpt-6-astra co-author trailer. In a session with Git write permission, review those paths, stage them, run `git commit -F Docs/Hub/Overnight/reports/V5/COMMIT_MESSAGE.txt`, and push refine/temple-awakening-v2. Include the scene once through the existing LFS tracking. Do not include backups, the scene-lock file or the unrelated material edits. No branch switch or merge was performed.
