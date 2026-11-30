# Five Shirel rooms

2026-11-22. Tested one room at a time in MainMenu's isolated Room Studio Play Test using `PLAYER_master` and its `CameraFollow`. Candidate assets and plans are recoverable by the saved versions below. The Studio floor audits used seeds 1000, 105729, and 210458 for each final candidate. Each reported three connected floors, zero overlaps, zero bad sockets, and zero wall holes.

| Room | Intended active level | Candidate | Real-player Unity images | Reports |
| --- | --- | --- | --- | --- |
| The Broken Flume | 1 Temple | v03 | [Entrance](../../../Library/RoomStudio/20261121000000000000000000000011/v03-play-00-entrance.png) · [Middle](../../../Library/RoomStudio/20261121000000000000000000000011/v03-play-11-sill.png) · [Arrival or payoff](../../../Library/RoomStudio/20261121000000000000000000000011/v03-play-15-arrival.png) | [Route](../../../Library/RoomStudio/20261121000000000000000000000011/v03-route-check.txt) · [Floors](../../../Library/RoomStudio/20261121000000000000000000000011/v03-checks/floors_studio.csv) |
| The Intake Ledger | 2 Castle | v03 | [Entrance](../../../Library/RoomStudio/20261121000000000000000000000012/v03-play-00-entrance.png) · [Middle](../../../Library/RoomStudio/20261121000000000000000000000012/v03-play-14-before-second-gate.png) · [Arrival or payoff](../../../Library/RoomStudio/20261121000000000000000000000012/v03-play-15-exit.png) | [Route](../../../Library/RoomStudio/20261121000000000000000000000012/v03-route-check.txt) · [Floors](../../../Library/RoomStudio/20261121000000000000000000000012/v03-checks/floors_studio.csv) |
| Oruva’s Listening Well | 4 Dark Cavern | v03 | [Entrance](../../../Library/RoomStudio/20261121000000000000000000000013/v03-play-00-approach.png) · [Middle](../../../Library/RoomStudio/20261121000000000000000000000013/v03-play-04-sounding-plate.png) · [Arrival or payoff](../../../Library/RoomStudio/20261121000000000000000000000013/v03-play-09-arrival.png) | [Route](../../../Library/RoomStudio/20261121000000000000000000000013/v03-route-check.txt) · [Floors](../../../Library/RoomStudio/20261121000000000000000000000013/v03-checks/floors_studio.csv) |
| The Kivaro Chapel | 1 Temple | v02 | [Entrance](../../../Library/RoomStudio/20261121000000000000000000000014/v02-play-00-approach.png) · [Middle](../../../Library/RoomStudio/20261121000000000000000000000014/v02-play-02-facing-statues.png) · [Arrival or payoff](../../../Library/RoomStudio/20261121000000000000000000000014/v02-play-11-earlier-seats.png) | [Route](../../../Library/RoomStudio/20261121000000000000000000000014/v02-route-check.txt) · [Floors](../../../Library/RoomStudio/20261121000000000000000000000014/v02-checks/floors_studio.csv) |
| The Redglass Draught | 3 Red Cave | v02 | [Entrance](../../../Library/RoomStudio/20261121000000000000000000000015/v02-play-00-entrance.png) · [Middle](../../../Library/RoomStudio/20261121000000000000000000000015/v02-play-04-cradles.png) · [Arrival or payoff](../../../Library/RoomStudio/20261121000000000000000000000015/v02-play-08-packed-shipment.png) | [Route](../../../Library/RoomStudio/20261121000000000000000000000015/v02-route-check.txt) · [Floors](../../../Library/RoomStudio/20261121000000000000000000000015/v02-checks/floors_studio.csv) |

## The Broken Flume

A gravity-fed transfer hall with a dry basin. The broken walkway forces jumps from bank to pier, up to the divider, and across the opposite pier. Bright thresholds frame a fitted stone feeder arch. A fall enters a catchment whose stairs return to the same bank. The east and west edge runs dropped and stopped at opposite sides of the lower divider. Both recovery stairs worked. A direct held sprint-jump toward the center sill also fell into the catchment. The full four-jump route worked both ways. V02 failed end-room placement after masonry panels extended the footprint. Moving the backstops inboard corrected the floor audit in v03.

## The Intake Ledger

Castle freight clerks matched missing consignments to their outbound destinations. The two seals flank a dispatch yard. The player can walk among the manifests with either entrance upstream. V02's table obstructed the recorded aisle. V03 faces the table into a wider side aisle and the live route passed from both entrances, with a fresh local state for the reverse test. Both walls were probed, the gate jump attempts stopped, wrong seal choices rejected and could be retried, and both correct seals opened. The capture pairs retain the same camera angle. The gate sequence is one-way within a generated floor and a fresh play session resets it.

## Oruva’s Listening Well

An excavated site where the founders first heard the ruins answer. Offset baffles screen the chamber until the player turns in. The fitted stone plate, repaired overhead fixings, and votive jars give the answer a location. V03 corrected the lettering axes and was checked facing both sides. The player went around the plate, through the exit approach and back via the elevated rim.

## The Kivaro Chapel

Travelers shared a call and response under twin arches. Opposed statues frame the raised central aisle and the service lever reveals the earlier pair of greeting seats. V02 replaced broad headers with fitted arch masonry, mounted the niche glyphs, and exposed readable lettering in the alcove. The player walked the center aisle with the slab closed, returned to operate the lever, entered the alcove, and exited again. The v01 attempt to approach the lever cut into a nave pier. The v02 test followed the outer aisle around the pier.

## The Redglass Draught

A break from gates and required jumps. Players can follow the cold intake to a warm vent where glassworkers kept cooling racks. The inspection shelf reveals how the cradles line up with the vent, and a finished stack waits on the shipping bed. V02 moved the fitted vent rock away from the rack feet, added smoked-glass material, and framed the delivery threshold. The player used the shelf, walked to the shipment and exit, and returned along the lower aisle.

## Spoiler — The Intake Ledger

At the south bulkhead, compare the full three-mark manifest with the matching partial manifest across the approach aisle. The ring staff is absent. Press **ring staff**. At the north bulkhead, the complete and partial freight manifests again identify **ring staff**. This bulkhead is keyed to destination glyphs. Find the transfer table in the side aisle and follow the line from ring staff to **slanted cross**, then press **slanted cross** at the gate. Entering from the north reverses the order. Each correct press lifts its own seal. Incorrect seals give the rejection prompt and another attempt is immediately available.




## Two-peer UDP check

The normal Lobby scene and ParrelSync clone generated controlled seed 1000 for the two ledger seals and the chapel latch. The clone exercised the ledger rejection prompts and requested each mechanism twice. Both peers reported the same open result at floor serials 190, 191, and 192. [Host log](../../../Library/RoomStudio/FiveRoomPeers/SealPeers-2a4eabd7c7d64034a039a0b6d89be728/host.txt) · [Clone log](../../../Library/RoomStudio/FiveRoomPeers/SealPeers-2a4eabd7c7d64034a039a0b6d89be728/client.txt)

Steam lobby travel, late join, and a full traversal of each room with two players remain untested.

## Active pools

All five rooms are registered exactly once. Level 1 keeps its 16 previous entries and now has 18. Levels 2, 3, and 4 each keep 16 previous entries and now have 17. The physical audit passed all 48 baseline and all 48 proposed seeds per level. Confirmed selection seeds include 210458 for Broken Flume and Kivaro Chapel, 943561 for Intake Ledger, and 105729 for Redglass Draught and Oruva’s Listening Well. [Level 1 coverage](../../../Library/RoomStudio/FiveRoomPool/level1_coverage.txt) · [Level 2 coverage](../../../Library/RoomStudio/FiveRoomPool/level2_coverage.txt) · [Level 3 coverage](../../../Library/RoomStudio/FiveRoomPool/level3_coverage.txt) · [Level 4 coverage](../../../Library/RoomStudio/FiveRoomPool/level4_coverage.txt)

| Room | Active prefab | Active definition |
| --- | --- | --- |
| The Broken Flume | [BrokenFlume_Room.prefab](../../../Assets/_Game/Rooms/BrokenFlume_Room.prefab) | [BrokenFlume_Room_Def.asset](../../../Assets/_Game/Rooms/Definitions/BrokenFlume_Room_Def.asset) |
| The Intake Ledger | [IntakeLedger_Room.prefab](../../../Assets/_Game/Rooms/IntakeLedger_Room.prefab) | [IntakeLedger_Room_Def.asset](../../../Assets/_Game/Rooms/Definitions/IntakeLedger_Room_Def.asset) |
| Oruva’s Listening Well | [OruvasListeningWell_Room.prefab](../../../Assets/_Game/Rooms/OruvasListeningWell_Room.prefab) | [OruvasListeningWell_Room_Def.asset](../../../Assets/_Game/Rooms/Definitions/OruvasListeningWell_Room_Def.asset) |
| The Kivaro Chapel | [KivaroChapel_Room.prefab](../../../Assets/_Game/Rooms/KivaroChapel_Room.prefab) | [KivaroChapel_Room_Def.asset](../../../Assets/_Game/Rooms/Definitions/KivaroChapel_Room_Def.asset) |
| The Redglass Draught | [RedglassDraught_Room.prefab](../../../Assets/_Game/Rooms/RedglassDraught_Room.prefab) | [RedglassDraught_Room_Def.asset](../../../Assets/_Game/Rooms/Definitions/RedglassDraught_Room_Def.asset) |

Keep the Studio model and candidate resource folders. The named prefabs reference the fitted models, lettering, and rune meshes there.


## Follow-up collision, traversal and rune feedback

Both freestanding catalog masonry backstops were removed from the registered Broken Flume. Both Kivaro Traveler statues now use fitted solid mesh colliders. Existing solid surfaces on 26 room prefabs and 1,156 lobby architecture colliders were processed using the controller's Climbable tag. Deliberate traversal restrictions include the Flume catchments and shortcut surfaces, sealed puzzle geometry, moving mechanism parts, triggers, and lobby barriers. The legacy new_doors_Test room could not be saved with its existing missing script. It is absent from the active pools.

The Intake Ledger now depresses the rune plates on both sides of the gate for a real press and springs them back. It uses gradual amber rejection and green acceptance tints. The three-choice solution logic remains. Room Studio and Claude's game skill and agent now require solid-prop collision and traversal checks. The Studio skill also requires blind-enumeration testing for future reasoning puzzles.

[48-floor audit summary](reports/V9_rooms/summary_traversal_followup.csv) · [Traversal authoring log](../../../Library/RoomStudio/TraversalFollowup/authoring.txt)

The live Ledger replay logged 0.09 m of button travel on both wrong and correct attempts and verified that the plates returned. The Redglass movement probe detected a wall slide, confirmed a jump away and up, and recorded a 1.76 m shelf ledge grab followed by a pull-up. The probe used the shipped player controller.

[Amber rejection](../../../Library/RoomStudio/20261121000000000000000000000012/v04-play-05-pressed-wrong-seal.png) · [Green acceptance](../../../Library/RoomStudio/20261121000000000000000000000012/v04-play-06-pressed-first-gate.png) · [Ledger route](../../../Library/RoomStudio/20261121000000000000000000000012/v04-route-check.txt) · [Redglass movement](../../../Library/RoomStudio/TraversalFollowup/movement.txt)

The registered room prefabs are the source for future revisions of these changes. The original Studio candidates are historical checkpoints.

The final Flume replay passed both crossing directions, a held-jump bypass attempt, and south catchment recovery using the active prefab. Previous replays drifted off the narrow sill or corrected toward the bank lip. The passing probe settled briefly on takeoff points and used the overlap of the pier widths. [Flume replay](../../../Library/RoomStudio/20261121000000000000000000000011/v04-route-check.txt)
