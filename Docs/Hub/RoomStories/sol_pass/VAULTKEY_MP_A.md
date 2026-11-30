# Vault key multiplayer Part A

2026-11-29. The editor-only [DevCloneRemote.cs](../../../../Assets/_Game/Scripts/Editor/Levels/DevCloneRemote.cs) adds file control for the ParrelSync clone and matching evidence helpers for the host. It checks ParrelSync's reflected `IsClone()` before registering its update callback and polls only while the main project's `Library/VaultKeyMp/remote/` folder exists. The clone uses the allowed fixed main-repo path, which matches the current Assets junction target. The coordinator launches the clone from their shell in Edit Mode, with `-logFile` pointing to a dedicated clone log and without the previous `DevCloneAutoPlay.PlayGameScene` startup argument. Part A leaves the separate `Library/VaultKeyMp/enabled` fixture flag absent.

## Commands

Publish each command by writing a temporary file in `Library/VaultKeyMp/remote/` and renaming it to `cmd_<n>.txt`. Use increasing integer IDs and keep the corresponding `ack_<n>.txt` files until the run is over. The clone checks roughly twice per second and consumes the lowest pending ID. It claims the input before running it and publishes an `OK` or `ERROR` acknowledgement by rename. A claim left behind by an interruption reports an error instead of replaying the operation. `play` and `stop` acknowledge the request. Use `dump` to check that the transition and network connection have settled before continuing.

| Command | Result |
| --- | --- |
| `play` | Opens `Lobby_scene` if needed and requests Play. `DevNetworkStarter` handles the clone's UDP client startup. |
| `stop` | Requests a return to Edit Mode. The file control stays available for the next round. |
| `dump <label>` | Writes `clone_<label>.txt` with Play, connection and ownership state, travel and generated serials, team key entries, HUD visibility and alpha, reward animation stage, door leaf positions and padlock visibility, and the live interaction prompt. |
| `render <label>` | Writes a 1280×720 `clone_<label>.png` from the local player camera, including the vault key HUD. The prompt is drawn by OnGUI and is recorded in the dump. |
| `move <x> <y> <z>` | Moves the local owned player with `PlayerController.TestTeleport`, retaining player yaw. Coordinates are world-space and use a decimal point. Wait for the networked position and prompt to update before using `interact`. |
| `interact` | Invokes `DoorInteractor.Current.Interact()`, the action E dispatches. The acknowledgement identifies the selected target and prompt. |
| `call <Type.Method>` | Invokes a public static parameterless method in a loaded assembly. Include the namespace for namespaced types, for example `call LevelFlowPlayTest.Status` for a global type. |
| `capturelog` | Reads the clone's Unity console log path and writes `clone_log_filtered.txt`. It keeps the requested `[DevNetwork]`, `[VaultKey]`, `[TeamKeyring]`, `[LevelSession]`, and `[PlayerCharacter]` lines plus exception headers and messages, with command-line material dropped and tokens masked. |

Labels accept 1 to 64 letters, digits, underscores or hyphens. Use the same label on both peers for each comparison. In main-editor Unity RunCommand, resolve `Type.GetType("DevCloneRemote, Assembly-CSharp-Editor")` and invoke the public static `HostDump(string)`, `HostRender(string)`, `HostMove(float, float, float)`, or `HostInteract()`. The host files use the `host_` prefix in the same directory.

## Verification

Main Unity `6000.6.5f1` loaded the current editor assembly with zero Console errors and `scriptCompilationFailed=False`. It stayed in Edit Mode. An Edit Mode smoke test wrote and read a host dump, checked label and coordinate validation, and confirmed the Play-only helpers rejected Edit Mode calls. Twelve synthetic log cases covered the tag allowlist, exception headers, credential masking and command-line suppression. The clone was not started, so the command loop against a live clone and the six gameplay checks remain for Part B. The remote folder is empty after removing the smoke-test output.

## Part B

Acquire the Unity write lock, create `Library/VaultKeyMp/enabled`, and start the host in `Lobby_scene`. First send an Edit Mode `dump` to verify the coordinator-started clone is polling. Then send `play`, confirm two distinct owner IDs on the UDP connection, and call `Reliquary.EditorTests.VaultKeyMultiplayerTest.StartFloor()` on the host. Use the Level03 copy and seed `125377451`. Wait for matching floor serials and the vault door on both peers before attempting the checks.

Run check 4 before collecting the key. Run check 6 on the connected session before starting the separate late-join round for check 5.

| Check | Steps and evidence |
| --- | --- |
| 1. Shared pickup | On the host, resolve the Cache controls and chest through the current interaction prompt. Capture paired dumps during the key flight and after the HUD fades in. Compare the resolved state, key entry for the current serial, completed visual stage, and visible HUD. |
| 2. Client unlock | Put the clone on the corridor side of the vault. Drive the final approach with movement input and record the change in clone position. If needed, expose the existing `PlayerController.TestMoveOverride` input path through a parameterless Part B action for `call`. Use `interact` on the vault from the clone. Compare locked/open state and settled leaf positions on both editors. |
| 3. Prompts and padlock | Capture both peers in reach of the door before pickup, after pickup, and after the client unlock. Compare `Locked - needs the vault key`, `E - Unlock with the vault key`, then `E - Close door`. Take paired door renders and check the padlock becomes inactive on both. |
| 4. Denial before pickup | At the locked vault on the fresh floor, use clone `interact` while both peers have an empty keyring. Compare before and after dumps for unchanged locked/closed state. |
| 5. Late join | Stop the clone and start a fresh host session. Generate the fixture and resolve the chest before sending clone `play` again. Check client connection and generated floor serial first, then compare the key, HUD, door, and reward animation. Record any missing floor or state as observed. |
| 6. Continue clears the key | On the connected run, complete Level03 and use Continue. Wait for both peers to settle on the next serial. Compare `hasVaultKey=False` and HUD visibility/alpha at zero. An old-serial entry may remain in `teamKeys` until a new grant. |

Save the paired evidence and filtered clone log for the report, stop both editors, remove the fixture flag, and release the write lock. The six gameplay checks are pending Part B.
