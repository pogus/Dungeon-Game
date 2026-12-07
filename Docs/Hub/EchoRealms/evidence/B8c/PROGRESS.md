# B8c Sleeping Guardian progress

- 2026-12-07 lock taken (opus-B8c). Base 5f8aa26. Pre-existing dirty, not mine (never stage/revert): ProjectSettings.asset, spacecustom.mat, Assets/_Recovery, Grove __pycache__, RoomStories mp4s, prompts/sol_B8c.md. Never save MainMenu.unity.
- STEP 0: reading Stag templates (builder/PostBuild/StagDrums/Evidence/Mp).
- STEP 1 PLAN: Docs/Hub/EchoRealms/GUARDIAN_PLAN.md (look brief, layout, puzzle, shot list). GPT unavailable (ask_gpt: models not supported) -> art direction by Claude.
- STEP 2 BLENDER (live, scene GuardianArtB8c): Art/.../SleepingGuardian/Meshes/guardian_art.py -> 24 FBX exported (Gd_GateFrame/GateSlab/Counterweight/Rope/Basin(clue wall)/Channel/Culvert/HeaderTrough/LeverBase/LeverArm/Cliff E_A,E_B,W_A,W_B,S_A,S_B,N_A/RuinWall_X,Y/Niche/Shutter/Waterfall/FallFoam/FallLip). Looked at: regulator assembly, clue wall from the basin floor (A high, B mid, C low tide zones read clearly), lever with notched quadrant (marks up/disc/down), niche + shutter (fixed a plate that covered the opening), cliffs (reworked: dipping strata, cracks, u-streaks, ivy). Atlas rows: same 16-row layout as Stag (row 0 stone .. 15 tide) so Stag rocks/shore/cushions/relic reuse with GuardianAtlas.
- NEXT: Scripts/Editor/EchoRealms/Guardian/SleepingGuardianBuilder.cs (+PostBuild, runtime GuardianLevers in Art/.../SleepingGuardian/Scripts), Studio CandidateFolder line, then v01.
- STEP 3 CODE (uncompiled yet): cliffs reworked (recessed cracks/ends, front clamped, N_A depth 2) + re-exported; Blender window scene back to StagArtB8b. Written: Art/.../SleepingGuardian/Scripts/GuardianLevers.cs, GuardianLeverControl.cs, GuardianFlow.cs; Scripts/Editor/EchoRealms/Guardian/SleepingGuardianBuilder.cs (Prepare/terrain/routes/pieces/views), SleepingGuardianPostBuild.cs (sky bowl, fill, puzzle, water, shafts, light layer); RoomStudioTools CandidateFolder line for sleeping_guardian.
- NEXT: GuardianEvidence.cs (sweep/walks/shots/offline puzzle/cost) -> compile via Unity MCP -> pre-flight checklist -> Prepare("v01").
- STEP 4 COMPILED: GuardianEvidence.cs added (sweep/walks/shots+offline puzzle/BeginCost); console 0 errors after one fix (CS0136 local 'v' in BuildShafts).
- PRE-FLIGHT TRAP CHECKLIST (before v01):
  [x] emission GI flag: Normalize() sets RealtimeEmissive on every Lit material with emission (None strips _EMISSION); relic/basin emission capped (relic .50/.72/.66).
  [x] shader ambient: atlas uses the Echo gradient shader (u = baked light); ambient from GuardianLook profile (sky .66/.74/.72) - verify no black underside at v01.
  [x] outline black dots: no outline/edge pass on Guardian materials; check door_S/hero at 960 px for dark speckle on thin ivy leaves.
  [x] route clipping: RouteGradeReport + validator capsule/orbit-eye checks; ruin walls 3.2 m off routes; moss beds have orbit-eye exclusion; cliffs front clamped <= 2.2 m.
  [x] far-field depth layers: near ruin/rocks, mid regulator + cliffs, far = AtlasFar cliffs (E_B, W_B far, S_B), rim pines, waterfall, sky bowl haze.
  [x] neighbour RoomLights reach: ownsRoomLights, all room lights clamped inside the footprint (PostBuild clamp), renderers on Light Layer 4, player fill only on Default.
- v01 built + PostBuild + shots (scratch sheets in scratchpad). Score 37/80 (4.6). Fixes for v02: wall-name re-skin, bar marks, cliff seeps; reveal spur cut (grade 39 -> 21 deg). Puzzle plan fixed. NEXT: v02 build.
- v02 built/shot: 40/80. Puzzle offline PASS (plan fixed). Fixes for v03: PALE above clue line, niche apron flatten, brighter stone + shafts.
- v03: 45/80, shots+puzzle PASS, temple sweep FAIL (north gap). v04 fixes: screen cliff N_A (-23,-10.5), pale regulator, paved basin floor.
- v04: 47/80, temple sweep PASS, shots+puzzle PASS. v05 fixes: warm-lit/cool-shade stone, streak-free pale regulator, door cliffs closer.
- v05: 48/80. v06 fixes: rock-backed ridge screen, SW corner cliffs (E_C, N_A).
- v06: 49/80 (6.1) - target 8 by v06 missed, approach change logged in scorecard.md. v07: leaning cliff bands, SW slope dropped.
- v07: 52/80 (6.5). v08: buttress -> Gd_RidgeE rock ridge, boulders to its foot.
- v08: 53/80 (6.6), sweep PASS, shots PASS, validate 9/12 (validate_v08.json). v09: route knot, paving no-collider mesh, shaft 3 moved.
- v09: validate 9/12 (validate_v09.json), sweep PASS. v10 (cap): route knot (11.2,-16), E_B x0.8, shafts start 8.5 m up.
- v10 first validate 9/12 (validate_v10_first.json). v10 rebuilt IN PLACE for validator-only fixes (cap reached): lever spur knot (-12,-14.5), cliff tops <= 20.5 m, sky bowl wall 26.5/R 3, shafts start y 11.
- v10 rebuild 2: validate 10/12 (roof eye at (-29.1,28.8,17) over cliff E_B far; shaft 1). Rebuild 3: cliff tops <= 18 m near the shell, shaft 1 foot x -2.6.
- v10 rebuilds: 11/12 then 12/12 in-room but floor audit wall holes (Cliff 01 below envelope y -3) -> cliff base clamp; then Cliff 12 (E_C) past x -30 and an orbit eye inside the ridge end -> E_C x -27, ridge x -23.4 scale .88.
- v10 rebuilds 8-13: ridge core+tip boxes, corner cliff cap 12, spur knot (-11,-8.5), E_C cap 15 -> 11/12 (camera clipping PASS); roof eye (-26,22.9,-33.6) outside the N=10 superellipse corner -> bowl N 24.
- v10 VALIDATE 12/12 passed=True (validate_v10.json). Temple sweep PASS (main 0/81, spurs 0/66, reveal 12/34). Next: v10 shots, walks, cost, hashes, MP.
- v10 shots PASS (15 shots + puzzle 5 phases, END 210 hook 1). Basin paving orange re-skin fixed in PostBuild, re-validated 12/12. v10 scored 53/80 = 6.6 (scorecard). Next: walks.
- walk S-N PASS (134 s, complete at north door; 4085 frames, min sampled luma 57/255, 0 dark). walk_sn/.
- walk N-S PASS (93 s, niche found, complete at south door; 2796 frames, min sampled luma 44/255, 0 dark). walk_ns/.
- Play cost v10 hero (3,2.2,-15 -> 0,3,2): draws 124/125 max, setpass 27/28, tris 186.7k, shadow casters 0, median cpuMain 6.39 ms gpu 2.43 ms (frame 25 ms = editor pacing, same as Stag). Within ARCHITECTURE budget (250/100/600k).
- luma frame-to-frame: S-N max jump 1.36 (luma_walk_sn_v10.csv); N-S max 20.81 at f00001 = the teleport cut before walking (walk starts frame 45), max 1.2 after walk start (luma_walk_ns_v10.csv).
- Legacy hashes 600/600 (legacy_hash_comparison.txt, placement_b8c_legacy.csv). Next: same-pose sheet + grayscale clue, then two-peer MP.
- Same-pose sheet sheet_v10_same_pose.png (20 panels) + basin_clue_v10_gray.png. Next: two-peer MP (GuardianMp.cs from EchoStagMp.cs).
- MP: GuardianMp.cs written (copy of EchoStagMp), test assets Integration/B8c_* (weight 6, guardian on 20/40), seed 419916 node 2 main; flags Library/GuardianMp/{enabled,seed.txt} SET (remove at teardown).
- host Play Lobby_scene (port 7777), clone launched without autoplay pid 38016.
- Two-peer PASS (mp/): seed 419916 Guardian room index 2. Wrong state: clone B, host A + C -> 111 synced both, no solve, hook 0. Prep to 200 (no 210 on the way). Both armed on lever B at the same unix ms, 2 presses each in one frame (4 RPCs one tick, late 27/23 ms): solved once, host rewardHookCount=1, last 'ignored 1 solved'. Late join (clone stop/play): solved=True gate/water/reveal 1.00 at t=4.45 s, clone hook 0, host still 1; no prompt after solve. Look isolation: clone outside camera sky none/currentRoom none while host in room GuardianCameraSky; global RenderSettings unchanged; Lobby sun mask 1, 126/126 renderers on layer 4 only. Door fade film 1.44/255. Teardown: clone closed, host Play stopped, playModeStartScene null, flags removed, remote parked as Library/VaultKeyMp/remote_B8c.
- Teardown verified: Play off, Profiler off, playModeStartScene null, compile OK, console 0 errors; MainMenu.unity dirty in editor (not saved, not touched). Drafts v01-v09 deleted (v10 kept), shot folders v02-v08 + raw walk frames deleted. Next: commit_paths, skill updates, lock release.
- DONE: commit_paths.txt (10 entries, dry-run 323 files, none of ProjectSettings/spacecustom/MainMenu/Marcellus/_Recovery/pycache). Skills updated (room-traps 7 traps, status table, echo-realms-log, shifting-reliquary learning log). Lock released (owner: none = HEAD). RESULT FAIL on the 8/10 quality target (6.6 at the v10 cap); all function/evidence gates PASS.
