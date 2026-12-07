# B9 PROGRESS (Echo Realms into real pools)
Spec: Docs/Hub/EchoRealms/prompts/sol_B9.md. Lock claimed in Docs/Hub/UNITY_WRITE_OWNER.txt. No commit/push.

## Steps
- [x] 0 Lock claimed, Unity editor open (pid 134328) -> drive via MCP.
- [x] 1 Findings (read code):
  - A RUN = one run seed per session: `LevelSession.GetRunSeed()` = `RoomCode.RunSeed(lobby code)` (Steam lobby property, or EditorRunCode / random code on the UDP dev host). 6 levels (`LevelFlow.LevelCount`, `LevelCatalog` Level01..06, main path 3..8). Floor seed = `RoomCode.FloorSeed(runSeed, level)`.
  - Floors are generated PER LEVEL on travel (not all at start): server -> `BeginTravelObserversRpc(serial, kind, level, floorSeed)` (bufferLast) -> every machine `LevelDirector.Generate(level, seed, serial)` -> `FloorManager.GenerateFloor(cfg, seed)` -> `GraphGenerator.Generate` (pure, deterministic). Clients never get the run seed today.
  - Pools: `FloorConfig.roomPool`, `GraphGenerator.TryPlaceAnyRoom` = weighted shuffle (spawnWeight), first room that fits; soft cap maxInstancesPerFloor.
  - B6/B7b/B8 test pools: per-room Def COPY with spawnWeight 6 + a Level01 copy with that Def appended (StudioDrafts/EchoIntegration, <Room>/Integration); MP fixtures swap LevelDirector.catalog for an unsaved copy at Level_Dungeon load and call BeginTravelObserversRpc by reflection with a fixed floor seed.
  - Legacy hash tools: MaxInstancesTest.Hashes (FNV, Docs/Hub/RoomStories/max_instances) and EchoPlacementSweep.Run(lane,0,false) vs evidence/B1/placement_legacy_after.csv (SHA, used by B6-B8d). Baseline before B9 code: hashes_b9_before.csv.
  - Editor state at start: MainMenu active + dirty (never save), Play off, Profiler off, compile OK. A pending Unity MCP `ConnectionApprovalDialog` ("New MCP Connection") is open: user's call, not touched; it makes Play frames very slow.
- Design chosen (step 2):
  - `EchoRealmPoolSettings` SO (Assets/_Game/Levels/EchoRealmPoolSettings.asset) referenced from LevelCatalog (no scene edit).
  - `EchoRealmRunPlanner` (pure): run seed -> K rooms (min + binomial toward averagePerRun), weighted without replacement, one per floor (more only if floors < min), each verified to fit by generating that floor with the room forced; moves to another floor / swaps in a reserve room when it can't fit.
  - `GraphGenerator.Generate(..., forcedRooms, excludedRooms, out allForcedPlaced)`: forced room tried first on the main path from a side-rng start index, then on unused main-path sockets; derived-seed retries like the end room. null lists = old code path, no extra RNG (legacy byte-identical).
  - Network: run seed added as a 5th int to the existing `BeginTravelObserversRpc` (no new RPC). Every machine plans the same from (runSeed, assets, entry pose). Fixtures pass runSeed 0 = no planning (old behaviour).
- [x] 2 Code written + compiled (0 errors): WorldGen/Echo/EchoRealmPoolSettings.cs, WorldGen/Echo/EchoRealmRunPlanner.cs, GraphGenerator (forced/excluded overload), FloorManager (overload, ExclusionZonesFor, Entrance), LevelCatalog.echoRealms, LevelFlow.Travel.runSeed, LevelSession RPC +runSeed, LevelDirector.PlanFor/Generate(…, runSeed), 8 fixture reflection calls +runSeed 0, WorldGenAuditV9.FloorOverride hook, Editor/Levels/EchoRunPlanTest.cs.
- [x] 3 Settings asset Assets/_Game/Levels/EchoRealmPoolSettings.asset (6 finals, weight 1, min 1 max 6 avg 2.5, master on), wired into LevelCatalog.asset.
- [x] 4 Legacy: master off 600/600 and "on, no Echo on floor" 600/600 identical to B1 placement_legacy_after.csv (legacy_hash_comparison.txt); MaxInstancesTest b9_before vs b9_after identical 600/600.
- [x] 5 Planner 1000 runs (planner_default_1000_summary.csv): mean 2.49; 1:17.6% 2:35.5% 3:30.4% 4:13.6% 5:2.9%; repeats 0, below min 0, regeneration check fail 0, moved 0, replaced 0; main path 2471 / branch 16; per room 15.0-17.5% share vs 16.7%; plan p50 1.6 ms p95 5.1 max 21 ms.
- [x] 6 Edge cases all PASS (planner_edge_cases.txt), incl. forced fallbacks (moves 152, replacements 94).
- [x] 7 New baselines (baseline_on_200.csv): 1200 floors, 697 identical to off, 503 Echo floors all changed, 0 non-Echo floors changed.
- MP candidate run code: ECHO000 -> L1 Crystal Grotto, L2 Sanctuary of the Stag, L3 Grove, L5 Painted Sky, L6 Autumn.
- NEXT: V9 audit of Echo floors; Autumn test Def -> v14 + v10 refs; ProjectSettings; validate x6; Play walk + two-peer (blocked by MCP approval dialog?).
- [x] 8 V9 audit over 60 Echo floors (10 per level, real plans): overlap 0, bad sockets 0, wall holes 0, no end 0, unreachable 0; Echo checks 60x3 PASS (summary_b9_echo_floors.csv, echo_b9_echo_floors.csv).
- [x] 9 Autumn test Def B8a_Autumn_Def re-pointed v10 -> v14 (CopySerialized from v14 Studio def, weight 6 kept; only the prefab line changed). Nothing outside v10 referenced v10's 17 GUIDs -> EternalAutumn/v10 deleted (3.3 MB). Integration test pools KEPT as fixture-only data (each MP fixture loads its own Def+config by path); none is in a live pool.
- [x] 10 ProjectSettings: m_StackTraceTypes 'i' reverted; runInBackground 1 kept.
- [~] 11 Validate x6 requested 19:50 local (Library/RoomStudio/<job>/<ver>-validate.request.json); replies pending.
- [x] 12 MP fixture written: Editor/Levels/EchoRunMp.cs (HostEnter/HostContinue/Report/GoEchoEntry0-1/WalkEcho0-1; normal run code from Library/EchoRunMp/code.txt, default ECHO000) + FloorManager.GetGeneratedRoomRoot. Not compiled yet (waiting for validates). Puzzle on L1 Grotto via existing EchoGrottoMp helpers (GoResA/B/C, GoCommitWest, Press, Report; solution A=1, B=2, C=0, commit).
- STOPPED at handback (coordinator forced). Validate status at stop:
  - forgotten_grove v02 PENDING
  - crystal_grotto v14 "passed": true 12/12 19:51
  - eternal_autumn v14 "passed": true 12/12 19:52
  - sanctuary_stag v12 PENDING
  - sleeping_guardian v14 PENDING
  - painted_sky v04 PENDING
  (replies dated 19:51+ are this run; older times = old reply, request still pending in the Studio queue.)
- NOT DONE: compile of EchoRunMp.cs (written, not refreshed), two-peer normal run (ECHO000: L1 Grotto, L2 Stag), Echo door-walk luma on a real floor, console check, end-state checks. A Unity MCP ConnectionApprovalDialog is open (user's call) and slows Play.
- RESUME: let the 4 pending validates finish (or rerun), Refresh, check EchoRunMp compiles, then MP per sol_B9 using EchoRunMp + EchoGrottoMp helpers.
- Validate final: all 6 rooms passed 12/12 (19:51-20:02).

## Finish session (2nd agent, 12-07 ~23:00)
- [x] F1 Editor check: Play off, Profiler off, MainMenu active (dirty, not saved). `ConnectionApprovalDialog` ("New MCP Connection") STILL OPEN (not touched).
- [x] F2 EchoRunMp.cs did NOT compile (CS1061 IReadOnlyList.FindIndex at line 131) -> replaced with a loop; Refresh -> scriptCompilationFailed=false, EchoRunMp type found, console 0 errors. Lock claimed.
- [x] F3 Play probe with the dialog still open: Lobby_scene (playModeStartScene) Play entered in ~13 s, host player spawned, ~40 fps (frame 7 -> 914 in ~28 s). Usable -> continue. Remote folder parked to Library/VaultKeyMp/remote_before_B9; Library/EchoRunMp/code.txt = ECHO000.
- [x] F4 Clone launched (no autoplay) -> Refresh, EchoGrottoMp.AdoptHostPort (7777), play -> "[PlayerCharacter] local player 002 is Guardian"; host players=2. HostEnter: code ECHO000 run 245608412, L1 seed 2029223067. Reports r01_level1: both floorHash F1B68B7B rooms 5 edges 4, plan lines identical (5 rooms: L1 Grotto, L2 Stag, L3 Grove, L5 Painted Sky, L6 Autumn), echoOnThisFloor=Crystal Grotto on both (node 2, main path).
- [x] F5 Clone GoEchoEntry0 (ConnectedDoor_1 at z 10, closed) + WalkEcho0: opened at 1.5 s, crossed 6.03 m past the door in 8.5 s, 337 frames, maxLumaJump 0.59/255 (RESULT crossed).
- [x] F6 Grotto puzzle on the real floor: clone A x1 (GoResA+Press), host B x2, C untouched -> clone report synced A=1 B=2 C=0, unsolved; host GoCommitWest+Press -> both peers solved=True, resolvedRoomActions=[4295098368] on both, host rewardHookCount=1 lastServerEvent 'commit solved'. Clone at the commit afterwards has no prompt (commit inactive once solved).
- [x] F7 Late join: clone stop + play -> rejoined (t 7.5 s): travelSerial 1, floorHash F1B68B7B (same), Grotto solved=True A1 B2 C0 shown, resolvedRoomActions 1 entry, clone hook 0; host rewardHookCount still 1 (no replay), players 2.
- [x] F8 HostContinue (LevelSession.RequestContinue, normal path): both peers travelSerial 2 ContinueToNext level 2 seed 1192802853 runSeed 245608412, floorHash 3A416BBA rooms 6 edges 5, node/plan lines identical, echoOnThisFloor=Sanctuary of the Stag on both. Evidence text copied to evidence/B9/mp/.
- [x] F9 Teardown: clone Play stopped + editor closed (CloseMainWindow), host Play stopped, playModeStartScene null, Library/EchoRunMp removed, remote parked to Library/VaultKeyMp/remote_B9 (fresh empty remote), no Library/*/enabled flags, lock owner: none. Console 0 errors, scriptCompilationFailed false, Profiler off, MainMenu active (not saved). The MCP approval dialog is still open (user's call).
- [x] F10 commit_paths.txt: + EchoRunMp.cs.meta, + prompts/sol_B9.md (31 bare paths, no BOM, no '#', ProjectSettings.asset OUT, evidence/B9 incl. mp/ text only). Skill updated.
- RESULT: PASS. Not committed. Remaining noise to keep out: spacecustom.mat, ProjectSettings.asset, Assets/_Recovery, ForgottenGrove __pycache__.
