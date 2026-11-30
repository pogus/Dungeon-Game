# Vault key multiplayer verification

## Earlier host-only run

Run date 2026-11-29. **The two-player run was blocked before the clone entered Play.** The main editor completed a host-only run with its UDP server active. This is a separate run from the offline walkthrough in [VAULT_KEY.md](../VAULT_KEY.md).

### Setup

- Main editor `6000.6.5f1` opened `Lobby_scene` in Play Mode as the default forest elf. It started the UDP dev host on port 7777 and spawned one owned player, `001`. [Host trace](../captures/vaultkey_mp/host_state.txt)
- The fixture used an in-memory copy of the Level03 catalog and floor config, with Cache v04 appended by `VaultKeyTest.PoolCopy(3)`. Seed `125377451` generated one locked vault, `ConnectedDoor_6`. The fixed seed went through the compiled LevelSession travel RPC and its normal additive scene loader. [Host retest](../captures/vaultkey_mp/host_retest.txt)
- The ParrelSync clone was launched with `-executeMethod DevCloneAutoPlay.PlayGameScene -character guardian`. Its window reported `Unity Editor Software Terms`. At startup the log reported `[Licensing::IpcConnector] Connection to channel LicenseClient-pontu refused`, then `[Licensing::Module] Timed-out after 60.03s, waiting for channel: "LicenseClient-pontu"` and `[Licensing::Module] Error: Licensing initialization failed after 74.84s`. Unity recorded exit code 1. This happened before the clone reached the local UDP client startup. [Launch trace](../captures/vaultkey_mp/clone_launch.txt) · [Clone startup log](../captures/vaultkey_mp/client_editor.txt)
- Host interactions used the owned player, fixture positioning, and the live target chosen by `DoorInteractor`. The final approach to the vault used player movement input. The synthetic keyboard event lacked a positive delivery trace, so the host checks called `DoorInteractor.Current.Interact()`, the method dispatched by E. Camera renders show the HUD and geometry. The prompt values come from the live interactor trace because camera renders omit the OnGUI text.

### Acceptance checks

| Check | Two-player result | Observed evidence |
| --- | --- | --- |
| 1. Player A opens the chest and both show the team key | **NOT RUN** | Host chest resolved, SyncList contained `1:0xc98d3336`, the key animation reached stage 2, and HUD visibility and alpha both reached 1. Client startup was blocked. [Trace](../captures/vaultkey_mp/host_state.txt) · [HUD PNG](../captures/vaultkey_mp/host_chest_hud.png) |
| 2. Player B walks to the vault and unlocks it on both peers | **NOT RUN** | Host-only substitute walked to the vault and used the key. Door yaw stayed at 0°, leaf yaw stayed at 0°/180°, leaf X moved from ±0.75 to ±1.5, and the blocker was disabled. The leaves slide. [Trace](../captures/vaultkey_mp/host_state.txt) · [Open PNG](../captures/vaultkey_mp/host_vault_open.png) |
| 3. Both see matching prompts and the padlock disappears | **NOT RUN** | Host prompts were `Locked - needs the vault key`, `E - Unlock with the vault key`, then `E - Close door`. The padlock became inactive. [Trace](../captures/vaultkey_mp/host_state.txt) · [Locked PNG](../captures/vaultkey_mp/host_locked.png) · [Open PNG](../captures/vaultkey_mp/host_vault_open.png) |
| 4. Before the key, the vault remains locked on both peers after E | **NOT RUN** | On a fresh host run, the selected vault was locked with no key. Calling the E handler's target interaction left it locked and closed. Physical keyboard delivery and the client check remain unverified. [Retest](../captures/vaultkey_mp/host_retest.txt) |
| 5. A client joins after chest resolution | **NOT RUN** | Clone startup failed before it could connect. In source, [LevelSession.cs:301](../../../../Assets/_Game/Scripts/Levels/LevelSession.cs#L301) sends travel through an unbuffered ObserversRpc, and [LevelDirector.cs:71](../../../../Assets/_Game/Scripts/Levels/LevelDirector.cs#L71) and [LevelDirector.cs:79](../../../../Assets/_Game/Scripts/Levels/LevelDirector.cs#L79) generate from standalone or active travel state. Whether a late client can reconstruct an already generated floor, and its key, HUD, door and animation results, remain unverified. [Clone startup log](../captures/vaultkey_mp/client_editor.txt) |
| 6. Continue to the next floor and clear the key on both peers | **NOT RUN** | The host used `LevelSession.RequestContinue()` and arrived on Level04, serial 2. `Has` became false and HUD visibility/alpha reached 0. The SyncList retained the serial 1 entry, which is ignored on serial 2 and cleared on the next grant by design. [Trace](../captures/vaultkey_mp/host_state.txt) |

### Code changes and teardown

- Before, the available vault harness generated the fixture offline. Added [VaultKeyMultiplayerTest.cs:27](../../../../Assets/_Game/Scripts/Editor/Levels/VaultKeyMultiplayerTest.cs#L27) to send the fixed Level03 travel from the dev host and [VaultKeyMultiplayerTest.cs:42](../../../../Assets/_Game/Scripts/Editor/Levels/VaultKeyMultiplayerTest.cs#L42) to substitute a cloned catalog at dungeon scene load in each editor. It is opt-in through the main project's `Library/VaultKeyMp/enabled` file. With both editors in the lobby, invoke the public static `StartFloor()` in the main editor through Unity RunCommand. The flag was removed after the run.
- The initial test-only probe looked up the woven RPC wrapper with nonpublic-only reflection and recorded a `NullReferenceException`. Its experimental Cache positioning also used a nested transform and missed the rope. The retained helper searches public and nonpublic instance methods, contains only setup code and passed a fresh host run. Fixture positions for the host chest run used the generated room root. [Initial host trace](../captures/vaultkey_mp/host_state.txt) · [Final host retest](../captures/vaultkey_mp/host_retest.txt)
- No gameplay sync bug was reproduced with two peers. The gameplay scripts, active pools, FloorConfigs, `lockDeadEndVaults`, and draft room geometry were outside the edits.
- The clone exited before Play. The main editor finished in Edit Mode, with compilation idle and zero Console errors. Both Console MCP calls returned `MCP tool call requires approval, but approval policy is never`, so the main count came from Unity's `LogEntries.GetCountsByType` via RunCommand. No clone Console existed to inspect. [Shutdown trace](../captures/vaultkey_mp/clone_launch.txt) · [Final host Console and Play status](../captures/vaultkey_mp/host_retest.txt)

## Two-player run (Part B)

2026-11-29, Unity 6000.6.5f1. The coordinator's ParrelSync clone answered in Edit Mode. After the UDP port correction below, the main editor hosted on port 7778, with host owner `001` and clone owner `002` (Guardian). Both generated the in-memory Level03 copy with Cache v04 at seed `125377451`, travel serial 1 and generated serial 1. Both identified `ConnectedDoor_6` at `(0,-1200,32)` as the locked vault. [Edit Mode host](../captures/vaultkey_mp/host_b00_edit.txt) · [Edit Mode clone](../captures/vaultkey_mp/clone_b00_edit.txt) · [UDP host](../captures/vaultkey_mp/host_b00_udp.txt) · [UDP clone](../captures/vaultkey_mp/clone_b00_udp.txt) · [Floor host](../captures/vaultkey_mp/host_b00_floor.txt) · [Floor clone](../captures/vaultkey_mp/clone_b00_floor.txt)

### Acceptance checks

| Check | Result | Observation and paired evidence |
| --- | --- | --- |
| 4. Denial before pickup | **PASS** | The clone invoked `interact` on `ConnectedDoor_6` while both keyrings were empty. Both still showed locked, closed, leaves at ±0.75 m, and padlock active. Before [host](../captures/vaultkey_mp/host_b04_before.txt) / [clone](../captures/vaultkey_mp/clone_b04_before.txt). After [host](../captures/vaultkey_mp/host_b04_after.txt) / [clone](../captures/vaultkey_mp/clone_b04_after.txt), images [host](../captures/vaultkey_mp/host_b04_after.png) / [clone](../captures/vaultkey_mp/clone_b04_after.png). |
| 1. Host pickup and shared HUD | **PASS** | The host used the lever, jar, seal and chest prompts in sequence. Both peers saw the chest resolved, `1:0xc98d3336`, and reward stage 1 with `inFlight=1` and HUD hidden. Both settled at stage 2 with HUD visibility and alpha 1. Flight [host](../captures/vaultkey_mp/host_b01_flight.txt) / [clone](../captures/vaultkey_mp/clone_b01_flight.txt), images [host](../captures/vaultkey_mp/host_b01_flight.png) / [clone](../captures/vaultkey_mp/clone_b01_flight.png). Settled [host](../captures/vaultkey_mp/host_b01_settled.txt) / [clone](../captures/vaultkey_mp/clone_b01_settled.txt), images [host](../captures/vaultkey_mp/host_b01_settled.png) / [clone](../captures/vaultkey_mp/clone_b01_settled.png). |
| 3. Prompts and padlock | **PASS** | Both reported `Locked - needs the vault key`, then `E - Unlock with the vault key` while the padlock remained active, then `E - Close door` with padlock inactive. Before pickup images [host](../captures/vaultkey_mp/host_b04_before.png) / [clone](../captures/vaultkey_mp/clone_b04_before.png). With key [host](../captures/vaultkey_mp/host_b03_key.txt) / [clone](../captures/vaultkey_mp/clone_b03_key.txt), images [host](../captures/vaultkey_mp/host_b03_key.png) / [clone](../captures/vaultkey_mp/clone_b03_key.png). Open [host](../captures/vaultkey_mp/host_b02_open.txt) / [clone](../captures/vaultkey_mp/clone_b02_open.txt), images [host](../captures/vaultkey_mp/host_b02_open.png) / [clone](../captures/vaultkey_mp/clone_b02_open.png). |
| 2. Client unlock | **PASS** | The clone walked about 2.15 m using forward movement input, from `(-0.55,-1199.92,27.5)` to `(-0.289,-1199.92,29.632)`. Its interaction unlocked and opened the same door on both peers. Both leaves settled at local X ±1.5 m. Walk start [host](../captures/vaultkey_mp/host_b02_walk_start.txt) / [clone](../captures/vaultkey_mp/clone_b02_walk_start.txt). In range [host](../captures/vaultkey_mp/host_b02_walk_end.txt) / [clone](../captures/vaultkey_mp/clone_b02_walk_end.txt). Open [host](../captures/vaultkey_mp/host_b02_open.txt) / [clone](../captures/vaultkey_mp/clone_b02_open.txt), images [host](../captures/vaultkey_mp/host_b02_open.png) / [clone](../captures/vaultkey_mp/clone_b02_open.png). |
| 6. Continue clears the key | **PASS** | The host completed Level03 and used the Continue pedestal. On Level04 at serial 2, both reported `hasVaultKey=False` and HUD visibility/alpha 0. The old serial 1 list entry remained and was ignored. Before [host](../captures/vaultkey_mp/host_b06_before.txt) / [clone](../captures/vaultkey_mp/clone_b06_before.txt). After [host](../captures/vaultkey_mp/host_b06_after.txt) / [clone](../captures/vaultkey_mp/clone_b06_after.txt), images [host](../captures/vaultkey_mp/host_b06_after.png) / [clone](../captures/vaultkey_mp/clone_b06_after.png). The buffered-RPC build also passed. [Retest host](../captures/vaultkey_mp/host_b06_fixed_after.txt) / [retest clone](../captures/vaultkey_mp/clone_b06_fixed_after.txt). |
| 5. Late join after chest resolution | **FAIL before fix, PASS on retest** | The host resolved the chest while the clone was in Edit Mode. Before the fix the clone connected twice and received the team key list entry, but stayed in the hub with the dungeon scene loaded, travel serial 0 and generated serial −1. After the fix it arrived on Level03 with serial 1, replayed the reward, and settled at stage 2 with HUD visibility/alpha 1. The vault remained locked and displayed the unlock prompt on both until the clone unlocked it. |

Check 5 evidence

- Before clone Play on the fixed build [host](../captures/vaultkey_mp/host_b05_fixed_prejoin.txt) / [clone](../captures/vaultkey_mp/clone_b05_fixed_prejoin.txt).
- Original failure [host](../captures/vaultkey_mp/host_b05_orig_join.txt) / [clone](../captures/vaultkey_mp/clone_b05_orig_join.txt), images [host](../captures/vaultkey_mp/host_b05_orig_join.png) / [clone](../captures/vaultkey_mp/clone_b05_orig_join.png). Reproduced [host](../captures/vaultkey_mp/host_b05_orig_repeat.txt) / [clone](../captures/vaultkey_mp/clone_b05_orig_repeat.txt).
- Fixed arrival and cloned reward in flight [host](../captures/vaultkey_mp/host_b05_fixed_join.txt) / [clone](../captures/vaultkey_mp/clone_b05_fixed_join.txt). Settled chest and HUD [host](../captures/vaultkey_mp/host_b05_fixed_chest.txt) / [clone](../captures/vaultkey_mp/clone_b05_fixed_chest.txt), images [host](../captures/vaultkey_mp/host_b05_fixed_chest.png) / [clone](../captures/vaultkey_mp/clone_b05_fixed_chest.png).
- Fixed-build vault prompt and lock [host](../captures/vaultkey_mp/host_b05_fixed_vault.txt) / [clone](../captures/vaultkey_mp/clone_b05_fixed_vault.txt). After the late client used its key [host](../captures/vaultkey_mp/host_b05_fixed_open.txt) / [clone](../captures/vaultkey_mp/clone_b05_fixed_open.txt), images [host](../captures/vaultkey_mp/host_b05_fixed_open.png) / [clone](../captures/vaultkey_mp/clone_b05_fixed_open.png).

### Bugs, fixes and setup recoveries

- **Late-join floor sync.** The clone log confirms `[PlayerCharacter] local player 002 is Guardian`. The paired dumps show the missing travel packet's effect. Before, `BeginTravelObserversRpc` used `[ObserversRpc]`; after, it uses `[ObserversRpc(bufferLast: true)]` so new observers receive the latest travel serial, level and seed for the existing additive scene. Both editors stopped before the edit and recompiled. The clone answered an Edit Mode dump before the retest. [Gameplay change](../../../../Assets/_Game/Scripts/Levels/LevelSession.cs#L302) · [Filtered clone log before the fix](../captures/vaultkey_mp/clone_b05_orig_log.txt) · [Clone recompile dump](../captures/vaultkey_mp/clone_b05_post_patch_edit.txt)
- **UDP port mismatch.** Initial filtered clone log line: `[DevNetwork] Local test port 7778; character guardian`. The host was listening on 7777 and the clone disconnected without an owner. The fixture previously relied on the clone's cached EditorPrefs value. Added `SetCloneHostPort()` to read the active host's selected port from the fixture remote folder and set the clone's preference in Edit Mode. A restarted host selected 7778, which was published and used by the clone for the successful connection. [Fixture code](../../../../Assets/_Game/Scripts/Editor/Levels/VaultKeyMultiplayerTest.cs#L28) · [Host state](../captures/vaultkey_mp/host_b00_port_mismatch.txt) · [Clone state](../captures/vaultkey_mp/clone_b00_port_mismatch.txt) · [Filtered port-mismatch log](../captures/vaultkey_mp/clone_b00_port_mismatch_log.txt)
- **Fixture readiness and capture.** `StartFloor()` originally allowed a host server to start travel before its own client had an owner. One early request loaded the scene with serial 0 and no generated floor. The guard now requires `LevelSession.LocalPlayer()`. On the post-fix fresh session the host local client disconnected once while its server stayed connected. A local `StartClient()` request restored owner `001` before floor generation. The clone was still in Edit Mode during this step. Added camera aiming, a bounded forward-input approach, and a paired key-flight capture to the existing fixture. The flight callback samples stage 1 after the rise and hover and removes itself before capture. [Host disconnect dump](../captures/vaultkey_mp/host_b05_fixed_host_status.txt) · [Start guard](../../../../Assets/_Game/Scripts/Editor/Levels/VaultKeyMultiplayerTest.cs#L115) · [Aiming and movement](../../../../Assets/_Game/Scripts/Editor/Levels/VaultKeyMultiplayerTest.cs#L46) · [Flight trigger](../../../../Assets/_Game/Scripts/Editor/Levels/VaultKeyMultiplayerTest.cs#L88) · [Paired writer](../../../../Assets/_Game/Scripts/Editor/Levels/DevCloneRemote.cs#L54)
- **Editor routing.** One MCP endpoint selected the clone during initial setup and requested Play. The clone returned to Edit Mode through `stop`, and the main project's identity and host connection were then verified through the other endpoint. [Edit Mode and connection evidence above](#two-player-run-part-b)

### Scope and teardown

The test used two editors on local UDP, fixture positioning, and the live interaction method dispatched by E. The final vault approach used `PlayerController.TestMoveOverride`. The dumps capture live prompt text because the camera renders omit OnGUI. Real Steam transport with two accounts, physical keyboard delivery, and a late join after Continue or after Return to Hub remain unverified. The separate [single-player walkthrough](../VAULT_KEY.md) covers the offline route.

Both editors finished in Edit Mode, with the clone editor left running. The host Console count was 0 errors and 0 warnings, with compilation idle and no script compilation failure. The fixture flag was removed, the remote folder emptied and the lock released. [Host teardown](../captures/vaultkey_mp/host_b99_edit.txt) · [Clone teardown](../captures/vaultkey_mp/clone_b99_edit.txt) · [Filtered clone log](../captures/vaultkey_mp/clone_log_filtered.txt)


## Open test list (kept by Opus, 11-29)
- Real Steam transport with two accounts and two PCs (local UDP only so far).
- Real keyboard E press on both machines (tests invoked the same Interact path).
- Late join AFTER Continue (new floor serial) and AFTER Return to Hub - the bufferLast travel RPC should cover both; not run.
- Pre-existing: LevelCompleted is not replayed to late joiners (temple heads / completed levels).
- Clone renders the opened vault interior darker than the host - unexplained.
Commit status (11-29 17:50): vault key + generated doors + tests committed locally as 4e6cc76 (after 169fedd). Not pushed. Still OPEN: the real Steam two-account test and the real keyboard E press above.

## Clean-checkout check of 4e6cc76 (11-29 17:55, Opus)
Worktree `DG_vaultcheck` at 4e6cc76, fresh Library, batchmode Unity 6000.6.5f1. A worktree-only harness (not committed) called the committed test entry points.
- Compile: 0 errors (`scriptCompilationFailed` false).
- `Structural(2000)`: committed pools lock 0 floors under either rule; pool copies with Cache v04 have key rooms on 792/932/1134 floors, 0 locked vaults, 0 locked without a key, 0 keys behind a lock.
- `AuditCopies(200)`: 600 floors, 0 overlaps, 0 bad sockets, 0 wall holes, 0 no-end, 0 unreachable.
- `FindLockedFloors(1..3, 2000)`: none on any level.
- Play walk NOT run from the commit: no committed pool produces a locked vault. The 16 rooms that make dead-end vaults (KeepersCache, KeepersAscent, SplitArchive, ...) and their pool entries in Level0N_FloorConfig.asset are uncommitted, and the pools are protected. The earlier working-tree walk (L3 seed 125377451) PASS stands as the only Play evidence.

## Two-editor Play walk on 4e6cc76 + temporary test pool (11-29 19:05, Opus)
Option B. The committed pools never lock a vault, so this run added a temporary test pool to the clean checkout. Nothing from it is committed. The live repo and its pools are untouched: the Levels diff in the main repo is still the same 72 lines. Evidence: [captures/vaultkey_mp_4e6cc76](../captures/vaultkey_mp_4e6cc76/).

**Setup (test checkout only)**
- Checkout: `DG_vaultcheck`, reset with `git checkout -f --detach 4e6cc76 && git clean -fdq`. Everything after that was copied in.
- Temporary assets:
  - the working-tree `Assets/_Game/Levels/Level03_FloorConfig.asset` (+12 pool entries, surfaceTheme);
  - its GUID closure from the main working tree: 55 assets + 73 metas. That is 11 room defs, 11 room prefabs including KeepersCache, the RedCave theme, the Veilroot/Sanctuary materials, the generated door art, and 8 StudioDrafts folders. No scripts.
  - Full list: [temp_assets_copied.txt](../captures/vaultkey_mp_4e6cc76/temp_assets_copied.txt).
- Seed: **Level03 (index 2), seed 125377451**. With the temporary pool, `FindLockedFloors(3,2000)` returns exactly this seed:
  - locked edge 6 (5_Room_Def <-> KeepersCache_Room_Def);
  - the Cache v04 is one hop from the door side;
  - 8 rooms, 1 key room.
  - The batch import had 0 compile errors. ([seedcheck.txt](../captures/vaultkey_mp_4e6cc76/seedcheck.txt))
- Test-only path patch: the committed tooling hardcodes the live project path, so `DevCloneRemote.MainProject` and `VaultKeyMultiplayerTest.MainProject` were pointed at `DG_vaultcheck`. ([diff](../captures/vaultkey_mp_4e6cc76/test_path_patch.diff))
- Harness: `_VaultMpRun.cs` is a test-only host driver ([copy](../captures/vaultkey_mp_4e6cc76/_VaultMpRun.cs.txt)).
  - It drives the host editor and sends DevCloneRemote file commands to a ParrelSync clone `DG_vaultcheck_clone_0` (junctions to the test checkout, `-character guardian`).
  - Transport is the local UDP dev host, not Steam.
- Movement and input:
  - Host: teleports to each Cache stand point and fires E through `DevCloneRemote.HostInteract`, only once `DoorInteractor.Current` is the right action. The direct-Interact fallback was never needed.
  - Clone: placed 3.2 m in front of the vault, then walks in with `TestMoveOverride`. Its E is the `interact` remote command: the same Interact path the E key calls, not a physical key press.

**Results: 45 PASS, 0 FAIL** ([results.txt](../captures/vaultkey_mp_4e6cc76/results.txt))
- A, both players from the start:
  - both on floor 1, seed 125377451, with one locked vault `ConnectedDoor_6`;
  - the clone at the vault sees "Locked - needs the vault key"; E without the key leaves it `locked=True open=False` on both;
  - the host solves the Cache through the four real prompts (root lever, jar seal, floor seal, cache chest) and the key settles (VisualStage 2);
  - both show `hasVaultKey=True` and HUD visibility 1;
  - the clone gets "E - Unlock with the vault key"; E -> host and clone both show `locked=False open=True padlockActive=False`.
- B, late join after the key pickup:
  - the host alone generates the floor and takes the key (`players=1` dump);
  - the clone then joins and lands on floor 1 (generatedSerial 1, dungeonLoaded), with the team key, the HUD visible and the chest `resolved=True visualStage=2`;
  - it walks to the vault and gets the unlock prompt; E -> open on both, padlock gone.
  - Renders: [clone join](../captures/vaultkey_mp_4e6cc76/clone_b2_join.png) · [vault open](../captures/vaultkey_mp_4e6cc76/clone_b4_open.png)
- Teardown: both editors returned to Edit Mode after each scenario. The host and clone editor logs have 0 `error CS`, and the filtered clone logs have no exceptions.

**Still OPEN (not run):**
- real Steam transport with two accounts;
- a physical E key press;
- a late join after Continue or Return to Hub.

This walk proves only the commit's code, using a temporary pool. The vault rooms and their pool entries are still uncommitted in the live repo.

## Rerun recipe: Level 3 seed 125377451 on 4e6cc76 (written 11-29 for the next session)
Everything below is test-only and uncommitted. Both test checkouts are kept on disk for now.

**Where the temporary pieces live**
| Piece | Location |
|---|---|
| Test checkout (host) | `C:/Users/pontu/Desktop/GameDev_repo/DG_vaultcheck`: detached at 4e6cc76; Library already imported |
| Clone (second editor) | `C:/Users/pontu/Desktop/GameDev_repo/DG_vaultcheck_clone_0`: `.clone` + `.parrelsyncarg` (`-character guardian`); `Assets` and `ProjectSettings` are junctions into DG_vaultcheck; own `Packages` and `Library` copies. Not a git repo. |
| Temporary pool | `DG_vaultcheck/Assets/_Game/Levels/Level03_FloorConfig.asset`: the live working-tree copy, untracked change in the test checkout only |
| Temporary room assets (55 + metas) | In DG_vaultcheck, listed in [temp_assets_copied.txt](../captures/vaultkey_mp_4e6cc76/temp_assets_copied.txt). Made with [closure.py](../captures/vaultkey_mp_4e6cc76/closure.py.txt): `py closure.py <Dungeon-Game> <DG_vaultcheck> Assets/_Game/Levels/Level03_FloorConfig.asset` prints the missing asset and meta paths to copy. |
| Driver | `DG_vaultcheck/Assets/_Game/Scripts/Editor/_VaultMpRun.cs` (untracked). Classes `VaultMpRun.Begin` (the walk) and `VaultSeedCheck.Run` (batch compile and seed scan). Backup copy: [_VaultMpRun.cs.txt](../captures/vaultkey_mp_4e6cc76/_VaultMpRun.cs.txt) |
| Path overrides | `DG_vaultcheck/Assets/_Game/Scripts/Editor/Levels/DevCloneRemote.cs` (`MainProject`) and `.../VaultKeyMultiplayerTest.cs` (`MainProject`), both pointed at DG_vaultcheck, marked `TEST CHECKOUT ONLY`. Diff: [test_path_patch.diff](../captures/vaultkey_mp_4e6cc76/test_path_patch.diff) |
| Fixture flag + command folder | `DG_vaultcheck/Library/VaultKeyMp/enabled` (the flag must exist) and `.../remote/` (cmd_/ack_ files, dumps, renders) |

**Before rerunning**
- The driver's output folder is the constant `Out` in `_VaultMpRun.cs`. It points at a Claude session scratchpad that will be gone after a clear. Change it, for example to `Docs/Hub/RoomStories/captures/vaultkey_mp_rerun`. `VaultSeedCheck.Run` has the same hardcoded path in its variable `o`.
- Close any editor already running on DG_vaultcheck or its clone. Delete the clone's `Temp/` if it was killed while in Play, or a "Scene Backup" dialog blocks startup.
- Don't let the live editor host UDP at the same time. The host port goes through EditorPrefs `Reliquary.DevHostPort`, which is machine-wide, and the driver writes it to `remote/host_port.txt` for the clone.
- Never print the raw Editor logs or the Unity command lines: they contain the Hub access token. Search them for `": error CS"` only.

**Run (Git Bash)**
```
U="/c/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Unity.exe"
# optional: compile + confirm the seed still locks (writes seedcheck.txt to Out)
"$U" -batchmode -projectPath C:/Users/pontu/Desktop/GameDev_repo/DG_vaultcheck -logFile <out>/seed_batch.log -executeMethod VaultSeedCheck.Run
# 1) clone editor, graphical, no method; wait until it answers: write "dump ping" to remote/cmd_1.txt -> ack_1.txt "OK ..."
"$U" -projectPath C:/Users/pontu/Desktop/GameDev_repo/DG_vaultcheck_clone_0 -logFile <out>/clone_editor.log &
# 2) host editor, graphical, runs scenario A then B and exits itself (writes <out>/DONE)
"$U" -projectPath C:/Users/pontu/Desktop/GameDev_repo/DG_vaultcheck -logFile <out>/host_editor.log -executeMethod VaultMpRun.Begin
```
- The run takes about 3 minutes. The result is `<out>/results.txt` (11-29: 45 PASS, 0 FAIL), along with `run.log`, the clone_/host_ dumps and PNG renders.
- The clone editor stays open afterwards. Close it by finding the Unity.exe whose command line contains `DG_vaultcheck_clone_0`, without printing that command line.
- If the copied pool is ever refreshed from the live repo, run `VaultSeedCheck.Run` first: seed 125377451 only locks with the pool as copied on 11-29.

**Cleanup when no longer needed:** delete `DG_vaultcheck_clone_0` and remove the `DG_vaultcheck` worktree. Neither is referenced by the live repo, and none of the temporary files above may be committed.

## Handoff (11-29)
- **Vault key:** committed locally as 4e6cc76, not pushed. Verified by the two-editor walk above. Steam with two accounts, a physical E press, and a late join after Continue or Return to Hub are still open. The 16 vault rooms and their pool entries are still uncommitted in the live repo, and the pools stay protected.
- **Hall of Faces v04: waiting for the user's playthrough.** Open it in Room Studio: job `bc218f2025874358868c648f4d51414c` → v04. It is out of every spawn pool. Report: [HALL_V04.md](HALL_V04.md); captures in `captures/hall_v04/`. Opus verdict: better than v03 and fine to play once; the face and plaque are fixed. Known nits: the light beam through the niche arch, a skin-coloured block in the casket, the camera squeezing past the niche wall, and the face holds only about 0.5 s. Decide after playing: promote it to a pool, another polish pass, or keep v03.
- **Report page:** https://claude.ai/artifact/Hp8SoqNn9wjKGtzBqAHvpC (v12). Source: `Docs/Hub/RoomStories/report/`.
