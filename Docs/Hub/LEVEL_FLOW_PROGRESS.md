# LEVEL_FLOW progress (2026-11-15/16)

| Step | State | Evidence |
|---|---|---|
| WorldGen fixes (deterministic seed, sealed sockets, clear after reload, same-frame regenerate, door-frame materials) | done | compile 0 errors; level 1 -> 2 regenerate in Play |
| Fixed green start / red end rooms via Create Room tool | done | Level_Start_Room / Level_End_Room prefabs + defs |
| Level_Dungeon scene + build profile + EditorBuildSettings | done | both lists hold guid 8d3b7fb2... |
| Hub wiring (LevelFlow, entrance, return point, head hook) | done | Lobby_scene saved; backup Docs/Hub/backups/Lobby_scene_20261115_LevelFlow_pre.unity (local) |
| Entrance on the portal's outward face | done | walk from the court 13 m out -> travel starts at the doorway |
| UDP dev host loop | done | portal -> green room -> red room -> level 1 complete (head 0 lit) -> Continue -> level 2 -> Return -> hub court, level scene unloaded, 0 errors |
| Steam path | done | MainMenu Play -> CreateRoom + ToggleLocalReady -> Lobby_scene on SteamTransport -> portal -> green -> red -> Continue -> level 2, 0 errors (1 pre-existing SceneSwitcher duplicate-call warning) |
| House doors still enterable | done | 2 of 21 HouseDoors opened with E and walked through (ForestCottage, ForestCottage_Thatch) |
| Two clients | NOT done | needs the ParrelSync clone or a 2nd PC |
| Head-lighting camera shot | hook only | `HeadShotRequested` logged |
