# Shirel room production

2026-11-21. Active generation destination is `Assets/_Game/Levels/Level01_FloorConfig.asset`. It started with six regular pool entries plus fixed start and end rooms. Preserve those references. Work through each Studio job in order and record the candidate version, screenshots, played actions and floor seeds before adding it.

| Room | Planned action | Status |
| --- | --- | --- |
| The Keeper’s Cache | Release the service grille and open the empty chest on its dais. | Registered. Solo and two-peer UDP checks passed. |
| Sunwalk Observatory | Follow the sighting ring to the remaining upper crossing, with stairs to a lower recovery path. | Registered. Both routes walked. |
| The Floodgate Court | Drop a sluice bridge across the channel from a side control. | Registered after the raised and deployed routes passed in both directions. |
| The Sealwright’s Workshop | Match the unfinished rune to a stamp. Wrong stamps give a prompt and can be retried immediately. | Registered after the real player tried a wrong seal, chose the match and traversed both ways. |
| The Watcher’s Passage | Use the sheltered stop to open the old defensive shutter. | Registered after the closed bypass, stop, recovery lever and open center path passed. |
| The Keeper’s Ascent | Jump stepped masonry to the watch landing. A broad landing beneath catches a miss. | Registered after the jumps, intact stairs and lower recovery route passed. |
| The Offering Balance | Work the counterweight lever and watch the weighted stone move clear. | Registered after the lifted barrier and wider west return lane passed. |
| The Rootbound Gate | Trace the service linkage around the roots and open the short return route. | Registered after walking to the east exit and crossing back through the released leaf. |
| The Echo Alcove | Look for the intact relay and follow the steady lights as they turn on in sequence. | Registered after activating the relay and following the lit western turn. |
| The Split Archive | Inspect a carved clue, circle the fallen wall and choose the matching relief. | Registered after the wrong choice, matching door and return loop passed. |

The Unity bridge identified MainMenu as the open scene. The terminal runner's first planner launch failed with Windows access denied in the Codex profile temp directory. An approved retry started the planner. The local catalog returned chest candidates, and Unity captured the imported temple vase preview. The generated scene builds rooms independently on each peer. The reusable action uses the level session, a floor serial, deterministic room/action indices and a server-authoritative replicated list. The local Studio interaction origin uses the Studio player. Runtime, co-op and reward-hook behavior need verification before pool edits.

## Keeper’s Cache

- Job `20261121000000000000000000000001`. v01 passed the graph audit. The first capture returned an empty frame, then the saved candidate resumed successfully and captured all six views. v02 used four fitted Blender pieces. Three of those imported on the wrong axes and produced six bad sockets and 36 wall holes across three audited floors. v03 restored the continuous shell and chest panels, kept the fitted barred grille and trimmed the canopy to the jamb after review.
- v03 candidate assets are `Assets/_Game/Rooms/StudioDrafts/20261121000000000000000000000001/v03/Studio_Room.prefab` and `Assets/_Game/Rooms/StudioDrafts/20261121000000000000000000000001/v03/Definitions/Studio_Room_Def.asset`.
- Studio audit found the candidate connected between start and end on seeds 1000, 105729 and 210458 with zero overlaps, bad sockets or wall holes. The canopy trim and action wiring do not touch the sockets.
- Cache Play Test initially stalled at simulation frame 2 while Unity lacked focus. The test driver enabled background simulation for the retry and restored the prior setting. The real player walked from the south entrance to the grille, picked up each expected interaction prompt, operated the latch and chest, backtracked across the grille and reached the north threshold. The chest rejected interaction before release and remained open after a second call. A temporary listener counted one authoritative callback. The prefab reward hook is empty.
- Evidence is under `Library/RoomStudio/20261121000000000000000000000001`. See `cache-play-check.txt`, `v03-checks/floors_studio.csv`, `play-entrance.png`, `play-release.png`, `play-grille-open.png`, `play-chest-closed.png` and `play-chest-open.png`. The room still has material stretching on narrow masonry faces and shelf edges.
- Local UDP host and clone generated seed 1000 with the Cache selected in a temporary config. The clone requested the grille release successfully, both clients issued the chest interaction twice, and both saw the chest remain fully open. One callback ran on the host and zero on the clone. See `cache-peer-host.txt` and `cache-peer-client.txt`. Steam and late joining remain unverified. The clone exited and the host returned to Edit Mode.

Studio job IDs run from `20261121000000000000000000000001` through `20261121000000000000000000000010`, in table order. Each folder retains the plan versions, repeated comparison cameras and validation reports.

## Sunwalk Observatory

- Job `20261121000000000000000000000002`. The first candidate had a readable route but a block-built ring. The fitted Blender ring in v02 came into Room Studio lying flat because placement replaces the FBX root rotation. v03 applied the measured −90° X conversion and restored the vertical silhouette. v02 and v03 each reported two corner wall samples per floor. v04 adjusted the inner side-wall planes so the audit ray starts outside the side collider and can hit the end wing.
- v04 candidate assets are `Assets/_Game/Rooms/StudioDrafts/20261121000000000000000000000002/v04/Studio_Room.prefab` and `Assets/_Game/Rooms/StudioDrafts/20261121000000000000000000000002/v04/Definitions/Studio_Room_Def.asset`.
- Real player walked from the south socket to the north socket across the upper gallery, then back through the lower ravine and both stair flights. Logged 58.98 m of horizontal travel and a 2 m floor drop on the lower route. The three isolated generated floors passed with zero overlaps, bad sockets or wall holes.
- See `sunwalk-play-check.txt`, `v04-checks/floors_studio.csv` and the three `v04-0*.png` renders under the job folder. The masonry texture still stretches on long walls and the lower stair mouth is less prominent than the upper crossing. Traversal uses the base player controller and no shared puzzle state.

## Active Level 1 pool

The Keeper’s Cache and Sunwalk Observatory have final copies under `Assets/_Game/Rooms` as `KeepersCache_Room.prefab` and `SunwalkObservatory_Room.prefab`, with linked `Definitions/KeepersCache_Room_Def.asset` and `Definitions/SunwalkObservatory_Room_Def.asset`. Retain their Studio model folders because the final copies reference the fitted meshes there.

`Level01_FloorConfig.asset` preserves the existing six room entries in the original order, the fixed start and end, and the original generation settings. Level 1 reports are under `Library/RoomStudio/ShirelPool`. The 48 physical floor audits passed for the two-room pool update and for the later additions. The first coverage sample found both Cache and Sunwalk together in seeds 3142870, 3561786, 3666515, 3980702 and 4294889.

## Floodgate Court

Job ending 03, candidate v02. Added a fitted open-rim wheel, planked deck, receiving seat, and recessed inlet after reviewing the raised bridge. The real player walked both ways down the maintenance stair while the bridge was raised, used the sluice wheel from a dry bank, walked the dropped bridge north and returned south. The route report records 87.82 m and screenshots of both bridge states before and after the E action. The level audit passed three isolated seeds and the updated Level 1 pool passed 48 mixed seeds. Final files are `Assets/_Game/Rooms/FloodgateCourt_Room.prefab` and `Assets/_Game/Rooms/Definitions/FloodgateCourt_Room_Def.asset`. The shared interaction was tested in co-op on Cache. Floodgate's bridge interaction was tested solo.

## Sealwright’s Workshop

Job ending 04, candidate v02. The unfinished rising stave is a carved workbench template. The stamp bank uses three actual RuneLibrary glyphs in the service grille and works from either approach. Real player tried the comb stamp, saw the immediate rejection, tried the rising stave and crossed the open grille twice. Three isolated floor seeds and the 48-seed updated pool audit passed. Final files are `Assets/_Game/Rooms/SealwrightsWorkshop_Room.prefab` and `Assets/_Game/Rooms/Definitions/SealwrightsWorkshop_Room_Def.asset`. The selection and movement were tested solo.

The serial terminal runner for jobs 05 to 10 is `Library/RoomStudio/run_shirel_serial.py`. It records start and outcome per job in `Library/RoomStudio/shirel-serial.log`. The editor menu **Tools → Reliquary → Rooms → Check Studio Route From JSON** reads `Library/RoomStudio/route-check.json`. The per-room `route-v01.json` files are route fixtures for the initial authored geometry. Check the final plan before using those waypoints on a later revision.

## Watcher’s Passage

Job ending 05, candidate v02. The project had no compatible damage trap, so the live control secures a moving defensive shutter from a sheltered booth. The real player reached the far threshold by the west bypass while it was closed, then used the stop and parked the recovery lever. Afterward the player walked the central passage to the exit. See `v02-route-check.txt` and the before/after captures in the job folder. Three isolated floor audits and the updated 48-seed mixed pool passed. Final files are `Assets/_Game/Rooms/WatchersPassage_Room.prefab` and `Assets/_Game/Rooms/Definitions/WatchersPassage_Room_Def.asset`.

## Keeper’s Ascent

Job ending 06, candidate v02. Three jump rises are 0.64 m each. Real `PLAYER_master` jumped to standing heights 0.72, 1.36 and 2.00 m including its normal floor offset, crossed the lookout, descended the return stairs and walked the lower recovery floor back to the entrance. See `v02-route-check.txt` and `v02-play-07-watch-balcony.png`. The final play route used the terminal Studio bridge. The first dispatch needed a manual menu kick while Unity was unfocused. The following route started through the revised dispatcher.

## Offering Balance

Job ending 07, candidate v02. Recessed the fixed walls from the sweeping beam, joined the hangers to their masses, and separated the moving slab from the jambs. The lever moved the counterweight and lifted the blocking stone. The first return test hit the low end of the moved beam at x = −5.39 m. The repeat used the visible outer west lane at x = −6.6 m and completed all eight route stops. See the final route report, earlier timestamped report and the paired `v02-play-01-*-counterweight-released.png` screenshots.

## Rootbound Gate

Job ending 08, candidate v03. The previewed temple roots initially intruded into the control camera. Their revised fit leaves the linkage, the release and the route reachable. Two fitted masonry bearings support the broken roof section surrounding the root. The player followed the linkage, lifted the leaf, reached the east socket, then crossed the gate back toward the south socket. See `v03-route-check.txt` and `v03-play-02-service-gate-open.png`.

## Echo Alcove

Job ending 09, candidate v02. The player picked the intact jade relay and lit a steady sequence from the relay through the corner post to the exit jamb. The player reached the west socket following the lit turn. The alcove uses visual signaling. See `v02-route-check.txt`, `v02-play-03-relay-marker.png` and `v02-play-06-exit.png`.

## Split Archive

Job ending 10, candidate v02. The real player visited the carved family mark, circled the fallen partition, tried the wrong relief and received immediate rejection, then opened the matching door. The player reached the north socket and returned via the eastern loop. See `v02-route-check.txt`, `v02-play-01-clue.png` and `v02-play-05-archive-open.png`.

## Final registration verification

Level 1 contains 16 pool entries. The original six are unchanged, and each new definition is present once. The final mixed audit passed all 48 seeds. Individual new-room selection counts in those samples were 7 Cache, 8 Sunwalk, 11 Floodgate, 10 Sealwright, 9 Watcher, 7 Ascent, 6 Balance, 4 Rootbound, 11 Echo, and 8 Archive. See `Library/RoomStudio/ShirelPool/installed.txt`, `coverage.txt` and `floors_proposed.csv`. Each final candidate separately passed three isolated physical floor checks.

The local UDP host and clone also exercised both mandatory seal gates in the registered room prefabs. On generated seed 1000, the clone tried the wrong seal and requested the right seal twice in each room. Workshop serial 190 and Archive serial 191 both raised and held their gates on both peers. See the host and client reports in `Library/RoomStudio/ShirelPool/SealPeers-fa01215e46cf492888046a6078db01e7`. Cache, Workshop and Archive have direct two-peer interaction evidence. The other rooms have solo gameplay and generated-floor evidence. Steam lobby travel, late joining, and a full two-player walk of every room were outside the completed checks.

The Studio render reviews retain visual polish notes, especially broad wall materials and some crop angles. The main interactions and live entrance-to-exit routes were exercised on the registered revisions.

| Room | Prefab under `Assets/_Game/Rooms` | Definition under `Assets/_Game/Rooms/Definitions` |
| --- | --- | --- |
| The Keeper’s Cache | `KeepersCache_Room.prefab` | `KeepersCache_Room_Def.asset` |
| Sunwalk Observatory | `SunwalkObservatory_Room.prefab` | `SunwalkObservatory_Room_Def.asset` |
| The Floodgate Court | `FloodgateCourt_Room.prefab` | `FloodgateCourt_Room_Def.asset` |
| The Sealwright’s Workshop | `SealwrightsWorkshop_Room.prefab` | `SealwrightsWorkshop_Room_Def.asset` |
| The Watcher’s Passage | `WatchersPassage_Room.prefab` | `WatchersPassage_Room_Def.asset` |
| The Keeper’s Ascent | `KeepersAscent_Room.prefab` | `KeepersAscent_Room_Def.asset` |
| The Offering Balance | `OfferingBalance_Room.prefab` | `OfferingBalance_Room_Def.asset` |
| The Rootbound Gate | `RootboundGate_Room.prefab` | `RootboundGate_Room_Def.asset` |
| The Echo Alcove | `EchoAlcove_Room.prefab` | `EchoAlcove_Room_Def.asset` |
| The Split Archive | `SplitArchive_Room.prefab` | `SplitArchive_Room_Def.asset` |
