
# B6b: make per-room sky and light real on a floor, then re-prove isolation
State: commit 5801c97. Read evidence/B6/PROGRESS.md (known issues) and LEDGER ER-66..70, plus ARCHITECTURE.md (camera-scoped sky, room-local lighting). Before each Play step, check that no ConnectionApprovalDialog is open. If one is, do the Edit-mode work and report.

B6 found three gaps:
- (1) The Grove's `EchoRealmRoom.cameraVolume` is zero-size, so EchoCameraLook never registers the camera as inside it.
- (2) `ownsRoomLights` = 0, so LevelDirector adds a generic point light (range 16) at the room centre.
- (3) The shipped player camera has no `EchoCameraLook`. The test added it at runtime.

1. **Fix in the tools and generators,** not by hand-editing one prefab. Size the camera volume from the room envelope during the bake/Studio build (with a validator check: non-zero, contains the walk route, stays inside the footprint), and set ownsRoomLights for Echo rooms.
2. **Attach EchoCameraLook to the player camera** in the least invasive way: at spawn, where the follow camera is created, or on PLAYER_master. It must be a no-op outside Echo rooms. Prove that a non-Echo floor renders byte-identically before and after (same-pose captures, render settings dump), and that the legacy layout hashes still match.
3. **Re-run two-peer test (a)** with the real path. The host stands inside the Grove and the client in a neighbour room, then swap. Prove that EchoCameraLook reports currentRoom=Grove on the peer inside and none on the other, that sky/ambient/fog differ only for the peer inside, and that a doorway crossing transitions with no flash (luma < 20/255, fade >= 0.5 s). Check that the room-local light rig has no light leaking into the neighbour room.
4. Run a full validate (11/11) and re-measure the Play cost. Update PROGRESS (evidence/B6b/), LEDGER and commit_paths. The commit_paths file must contain bare paths only, with no comment lines.
