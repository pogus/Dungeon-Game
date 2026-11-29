# Vault key: the Keeper's Cache chest opens locked vaults

Date: 2026-11-29. Status: built and verified offline in Play. The 2-instance network test was not run.

## What the player sees
1. A locked vault door has a padlock on both sides. The prompt reads **"Locked - needs the vault key"**, and E does nothing.
2. Solving the Keeper's Cache (v04) and opening the chest makes a gold key rise from the chest, hover, and fly to the
   nearest player (on every machine, driven by the synced `TempleRoomAction.Resolved`). The light fades in and out over
   0.4 s; nothing flashes.
3. After the key arrives, a bottom-left badge fades in over 0.4 s: "Vault key - Team key - opens locked vaults on this floor".
4. At a locked vault the prompt becomes **"E - Unlock with the vault key"**. E unlocks and opens it: the padlocks shrink
   away over 0.4 s while the leaves slide. The key is not used up, so it opens every locked vault on that floor.
5. The key is gone when the floor or level changes.

## How it works
| Part | Where |
|---|---|
| Key ownership | `Gameplay/TeamKeyring.cs` (static). Networked: `LevelSession.teamKeys` SyncList<long> of `(GeneratedSerial << 32) \| FNV(key)`. When the serial changes, old keys stop counting and the server clears the list on the next grant. Offline: a local list that `FloorManager.ClearFloor` resets. |
| Grant | `Gameplay/VaultKeyReward.cs` on Cache v04 `Studio Design/Open chest`. The chest's `onAuthoritativeResolve` calls `GrantKey` (a persistent UnityEvent call). This runs on the server only (or offline). |
| Key visual | `VaultKeyReward.Update`, collider-free cubes (URP Lit, low metallic plus emission so it does not render dark), point light. `InFlight` makes the HUD wait. |
| HUD | `UI/VaultKeyHud.cs`, auto-booted DontDestroyOnLoad overlay canvas. `UseCamera(cam)` is only for test captures. |
| Unlock | `GeneratedRoomDoor.Interact`. Networked: `LevelSession.RequestDoorUnlock` -> `UnlockGeneratedDoorServerRpc` checks the serial, that the door is locked, that the team has the key and that the sender is in reach, then calls `TryUnlockWithKey` + opens it. The open/unlock state syncs through the existing door state. |
| Lock rule | `FloorManager.ComputeVaultLocks` (static, pure, uses no RNG). A dead-end room tagged Vault (degree 1, not the start or end room) is locked only if at least one key room (a prefab with a `VaultKeyReward` for that key) can be reached from the start room without passing a locked door. A vault that holds the key is never locked. Otherwise nothing is locked. `LockDeadEndVaults` and the pools are unchanged. |

## Verification (2026-11-29)
- **Compile**: the open editor recompiled with 0 errors (`scriptCompilationFailed` false).
- **Layouts**: `MaxInstancesTest` Levels 1-3 x 200 seeds are identical 600/600 to `hashes_ml_after` (the baseline before this change). Only the lock state changed.
- **Structural** (`VaultKeyTest.Structural(2000)`, `captures/vaultkey/structural.txt`):
  - Real pools: the old rule locked 2/3/5 floors out of 2000 (Levels 1/2/3) with no key anywhere, so those doors could never open. Now 0.
  - Pool copies with Cache v04 added: key rooms on 305/416/485 floors, locked vaults on 0/1/1 floors. 0 floors are locked without a reachable key, and 0 keys sit behind a lock.
  - With 200 seeds no copy floor locks at all, because the old KeepersCache is rarely a dead end.
- **WorldGenAuditV9** on the copies (200 seeds x 3): 0 overlaps, 0 bad sockets, 0 wall holes, 0 no-end, 0 unreachable (`summary_vaultkey_copy.csv`).
- **Play traversal** (`VaultKeyTest.BeginWalk(3, 125377451, true)`, Level03 copy, PLAYER_master, report `walk_L3_125377451.txt`): PASS.
  - The vault prompt is shown, E keeps it shut, and walking into it stops 0.49 m short of the plane.
  - Opened the next door, then ran the Cache route (rope, jump to the deck, jar, seal, chest).
  - The key rose and the HUD reached 1.
  - Went back: the prompt read "E - Unlock with the vault key", the door opened, and the player walked 2.47 m into the vault.
- **Captures**: `captures/vaultkey/1_locked_prompt, 2_key_rising, 3_hud_team_key, 4_unlock_prompt_with_key, 4_vault_open, 5_through_the_vault_door.png`. The prompt text in the captures is a test-only mirror of `DoorInteractor`'s OnGUI text in the same position, because `camera.Render` does not draw OnGUI.
- **Video**: `captures/vaultkey/vaultkey_walkthrough.mp4` (1280x720 H.264, 37.9 s, played at 1.2x) plus `vaultkey_contact_sheet.jpg` (16 frames). The largest frame-to-frame luma jump is 12.5/255, at the scripted camera snaps (chest look and door turn). No repeated flicker.
- **DressingAudit** Cache v04: PASS.
- **Network**: NOT RUN. The code follows the door and room-action patterns (server-checked ServerRpc plus SyncList), but host/client sync is unproven. To test: ParrelSync clone plus UDP 7777, put Cache v04 in a pool copy, solve it on the client, and check the HUD on both, then unlock from the other player.

## Known limits / next
- No real pool has a key room yet, so in the shipped game no vault locks (this is the fix). Adding Cache v04 to a pool is a design call.
- A late joiner after the chest opened sees the key animation play once (Resolved is already true).
- The key flies to the nearest player, not necessarily the one who opened the chest.
