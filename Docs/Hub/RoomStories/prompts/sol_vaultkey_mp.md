You are Codex (GPT-6.2-Sol), Unity implementer and verifier for the user's co-op dungeon game. Repo: C:\Users\pontu\Desktop\GameDev_repo\Dungeon-Game. The Unity editor is open on this repo; you drive it through the Unity MCP (Unity_RunCommand, Unity_GetConsoleLogs / Unity_ReadConsole). Claude Opus coordinates and reviews your evidence afterwards. Do not trust claims without evidence: every result needs a file (log, csv, png) you wrote.

## Unity write lock (mandatory)
Before any Unity or asset edit, write `owner: codex-sol; vault key 2-player test; since <ISO time>` to `Docs/Hub/UNITY_WRITE_OWNER.txt`. When you finish (success or failure), set it to `owner: none`. You are the only writer while you hold it.

## Read first (sections, not whole files where large)
- `C:\Users\pontu\.claude\skills\shifting-reliquary\SKILL.md`: sections "Verify a change", "Multiplayer on one PC" (ParrelSync clone at C:\Users\pontu\Desktop\GameDev_repo\Dungeon-Game_clone_0, UDP dev host port 7777, `DevCloneAutoPlay.PlayGameScene`), "Traps already hit" (RunCommand limits: no `using System.Reflection`, NetworkBehaviour types don't compile in RunCommand -> GetComponent("TypeName") + reflection; Swedish decimal commas; stop Play before editing scripts or the UDP port leaks).
- `Docs/Hub/RoomStories/VAULT_KEY.md` (how the key works; files TeamKeyring.cs, VaultKeyReward.cs, VaultKeyHud.cs, LevelSession.cs teamKeys/RequestDoorUnlock/UnlockGeneratedDoorServerRpc, GeneratedRoomDoor.cs, FloorManager.ComputeVaultLocks; test harness Assets/_Game/Scripts/Editor/Levels/VaultKeyTest.cs with a pool COPY that adds Cache v04 and a known seed with a locked vault: Level03 copy seed 125377451).

## Task: verify the vault key with two players
Use a generated test floor from the pool COPY (never edit active pools / FloorConfigs / lockDeadEndVaults) that has the Cache v04 and a locked vault. Host = main editor; client = the ParrelSync clone (launch it per the skill; it auto-presses Play as a client). If the existing Play flow can't put both on the test floor, add a minimal editor/dev-only hook (e.g. an editor-only flag the server reads to use the pool copy + seed) and say exactly what you added.
Checks, each with evidence:
1. Player A (one machine) opens the Cache chest; both machines show the team key state (keyring SyncList contents + HUD visible) - log from BOTH editors.
2. Player B (the other machine) walks to the locked vault, gets the "unlock with the vault key" prompt, unlocks it; both machines show the same opened vault (door state/rotation logged on both).
3. Feedback consistency: both see the same prompt text before/after, the padlock gone on both.
4. Before the key: on both machines the vault is locked and E does nothing.
5. Late joiner: if the setup supports a client joining after the chest opened, check what it sees (key state, HUD, vault state, whether the key animation replays). If not supported, say why precisely.
6. Floor transition: advance/continue to the next floor (LevelSession flow) and verify the key is cleared on both machines.
Fix any reproducible state/sync bug you find (minimal change, stop Play before editing scripts, recompile, 0 errors) and rerun the affected check. Captures from each machine where useful (render the player camera to PNG; ScreenCapture doesn't work unfocused) into `Docs/Hub/RoomStories/captures/vaultkey_mp/`.
If two clients cannot run locally, report the PRECISE blocker (exact error/log line, which step) and stop that part; do not fake it.

## Rules
No commit/push. Don't touch the three room drafts' geometry. Never leave Play running in either editor; close the clone editor when done. Console 0 errors at the end. Append every path you changed/created to `Docs/Hub/RoomStories/commit_paths.txt`.
Deliver `Docs/Hub/RoomStories/sol_pass/VAULTKEY_MP.md`: setup used, each check PASS/FAIL/NOT RUN with the evidence file, bugs found + exact code changes (file:line, before/after), what's still unproven. Keep it distinct from the earlier single-player walkthrough. End with a 10-line summary on stdout.
