Continue the Shifting Reliquary hub work (repo Desktop\GameDev_repo\Dungeon-Game, branch main, Unity Editor open on Lobby_scene).

1. Read memory project-reliquary-overhaul-state-20261104 (its 11-08 UPDATE paragraph), Docs/Hub/Overnight/TODO_NEXT.md, N_RULES.md and N_PROGRESS.md.
2. Start the Astra night chain in the background NOW (it waits for the ChatGPT limit by itself, reading the time from the error message; the limit resets 11:14 PM tonight, then every 5 h; stop time 08:00):
   nohup bash C:/Users/pontu/Tools/reliquary_night.sh 08:00 > /dev/null 2>&1 &
   Then check Docs/Hub/Overnight/logs/night.log after a minute. Do not close this session, Unity or the PC: that kills the chain.
3. Meanwhile do the B list from TODO_NEXT.md. Opus for B1 (river mesh remake): spawn the shifting-reliquary-agent or code-agent with model "opus" and the full B1 spec; Sonnet for B2 and B3. Astra's packages N1/N2 write to the scene during its windows: before ANY scene write check Docs/Hub/UNITY_WRITE_OWNER.txt says 'owner: none', take the lock as 'owner: claude <reason>', and release it after. Outside the lock only write code and assets (generator, shader, meshes), not the scene.
4. After each Astra package or window: look at its renders yourself (and let Sol review via ask_gpt.py --model gpt-6.1-sol --image for anything visual), then save the scene and back it up to Docs/Hub/backups, and tell the user what you verified. Remember the user judges by eye and the user's hand edits (interiors, doors, stairs, his waterfall and particles) must not be overwritten.
5. When something is saved and verified, commit to main (no spare branches: the user wants everything on main), do not commit Docs/Hub/backups new files (local only).
Report to the user in plain language with what you verified and what you could not.
