# Echo Realms B1

Revision `ff2d0a9` plus the files in [commit_paths.txt](commit_paths.txt). The stock control is the Level01 start room. The Play fixture uses a generated connector at world Z = 0 and seed 1000. All greybox assets are under the Studio draft.

## Implementation

- [EchoIsolation draft](../../../../../Assets/_Game/Rooms/StudioDrafts/EchoIsolation) contains separate 80 × 80 m and 95 × 95 m prefabs, their room definitions and a fixture scene. Each prototype has two 3 × 4 m doorway sockets, a baffled collar, solid enclosure, projected inner sky, 5.5 m overlook, reflection swatch and a finite key light. The auxiliary magenta plate sits 3 m above the physical roof.
- [RoomDefinition](../../../../../Assets/_Game/Scripts/WorldGen/Data/RoomDefinition.cs) binds an optional prefab-root physical volume. [GraphGenerator](../../../../../Assets/_Game/Scripts/WorldGen/Graph/GraphGenerator.cs) reads it ahead of the existing mesh-union cache. This lets a future authored far-scenery renderer live outside placement occupancy while protecting collisions inside the declared volume.
- [Presentation scripts and shaders](../../../../../Assets/_Game/Scripts/EchoRealms/Presentation) define the versioned profile, room-local effect assets and per-camera selection. [LevelDirector](../../../../../Assets/_Game/Scripts/Levels/LevelDirector.cs) skips the automatic point light for a room with an assigned profile and the authored-light opt-in.
- [Isolation harness](../../../../../Assets/_Game/Scripts/Editor/EchoRealms/Isolation) records real FloorManager generation, V9, player motion and camera captures. [build_media.py](build_media.py) labels captures, measures mean RGB and Rec.709 luma on the 8-bit RGB output, and packages the recording.

## Placement

Each lane used the actual Level01, Level02 and Level03 configurations copied in memory, 200 seeds per level and the existing 1 m overlap gap. The added room had weight 1, an instance cap of 1 and two opposing ground sockets. The variants entered the pool separately. Path length is the number of edges from the fixed start to the fixed end.

| Lane | Echo floors in L01 | Echo floors in L02 | Echo floors in L03 | Missing end / truncated | Main path edges by level | V9 overlap / socket / hole / reachability failures |
| --- | ---: | ---: | ---: | ---: | --- | ---: |
| Legacy | 0 / 200 | 0 / 200 | 0 / 200 | 0 / 0 | 4 / 5 / 6 | 0 / 0 / 0 / 0 |
| Echo 80 m | 24 / 200 | 40 / 200 | 41 / 200 | 0 / 0 | 4 / 5 / 6 | 0 / 0 / 0 / 0 |
| Echo 95 m | 24 / 200 | 40 / 200 | 40 / 200 | 0 / 0 | 4 / 5 / 6 | 0 / 0 / 0 / 0 |

Echo appeared in 105/600 floors at 80 m and 104/600 at 95 m. Similar placement at both sizes and zero structural regressions support using the authored envelope with the existing picker. A higher inclusion rate would be a content weighting decision. The baseline uses hashes captured before the generator edit and after it on the same legacy inputs. Six witness seeds, one per level and size, each generated the same hash in three reruns. Timings are GraphGenerator-only, with Editor logging disabled. [Placement summary and generation times](placement_summary.csv), [pre-change hashes](placement_legacy_before.csv), [post-change hashes](placement_legacy_after.csv), [80 m repeats](repeat_echo80.csv), [95 m repeats](repeat_echo95.csv).

The selected full-floor layouts are recorded at [80 m L01](floor_echo80_level1.csv), [80 m L02](floor_echo80_level2.csv), [80 m L03](floor_echo80_level3.csv), [95 m L01](floor_echo95_level1.csv), [95 m L02](floor_echo95_level2.csv) and [95 m L03](floor_echo95_level3.csv). V9 ran the same seed series through FloorManager for each lane. [Legacy audit](floors_legacy_after.csv), [80 m audit](floors_echo80.csv), [95 m audit](floors_echo95.csv).

## Local cameras and remote clients

Each local camera with `EchoCameraLook` resolves the room from its own eye in room-root coordinates during its render. A camera's Skybox component keeps its own binding. The depth-writing inner cap and physical backing hide the world above the enclosure. The collar blocks the profile-bearing sky and reflecting surface from the stock camera during crossing. Diffuse, haze and cube sampling on the swatches are material inputs. The local point light has its own range, color and intensity. Ambient mode, ambient RGB, scene sky and fog were recorded before and after the paired renders. [Camera and sky bindings](panel_poses.csv), [Play environment](play_environment.csv).

A remote client builds the same room and uses the camera on that client to choose its view. The viewer can see an independently moving avatar in the neighbouring room. Its lit surfaces respond to the finite light at its world position, while the viewer's camera retains its own sky. Player-room membership never needs to feed the camera of another peer. B1 exercised two cameras in one Play process, including both orders in the same Unity frame. Live network travel and late-join visuals belong to the later generated-floor test. [AB/BA and profile deltas](panel_differences.csv), [contact sheet](01_isolation_contact.png).

## Checks

| Check | Result | Observation and evidence |
| --- | --- | --- |
| Physical occupancy and roof | PASS | Both footprints cover y = −3 to +26 m. All 54 box colliders are enabled, solid and inside their declared footprint within a 1 mm boundary tolerance. In Play the upward probe hits the physical roof at +25.5 m. [Collider measurements](physical_shell.csv), [Play ray](play_environment.csv). |
| Real-pool placement, V9 and repeats | PASS | 600 floors per lane. Zero missing ends, truncated paths, overlap, socket, wall-hole and reachability failures. 600/600 legacy SHA-256 layout hashes matched. The six mixed witness seeds held their hashes across all three repeats. [Placement](placement_summary.csv), [legacy comparison](legacy_hash_comparison.csv), [80 m repeats](repeat_echo80.csv), [95 m repeats](repeat_echo95.csv). |
| Local cameras and render order | PASS | On Unity frame 28, camera A used CoolCameraSky and then WarmCameraSky. Camera B used the scene default. Every AB/BA pair matched pixel for pixel at 960 × 540. The warm profile changed 205,048 pixels in A and zero in B. [Contact sheet](01_isolation_contact.png), [camera state](panel_poses.csv), [RGB means](panel_colour.csv), [pixel differences](panel_differences.csv). |
| Stock room, water and avatar | PASS | Closed stock renders matched with the Echo instance present and absent. With the door open, the absent/present difference was confined to the doorway region, where the sky or the greybox collar is visible. The warm sky, synthetic reflection cube and finite-light change had zero pixel effect on the stock view that contains the avatar and stock reflection swatch. The Echo water swatch visibly changed. LevelDirector produced the single stock room light. [Contact sheet](01_isolation_contact.png), [diff bounds](panel_differences.csv), [light check](play_environment.csv). |
| Raised, jump/orbit and roof views | PASS | Ground and +5.5 m overlook captures show the projected horizon. The real controller jumped from the overlook during the orbit probe and reached y = 7.813 m. The paired roof shots match with or without the magenta witness, which is visible from outside. [Enclosure contact sheet](02_envelope_contact.png), [camera positions](panel_poses.csv), [pixel differences](panel_differences.csv). |
| Real-player transition and luma | PASS | PLAYER_master used its 1.8 × 0.6 m CharacterController through `PlayerController.TestMoveOverride`, with `CameraFollow.SetTarget` on CameraTarget. It reached 8/8 waypoints and walked from Z = −4.70 m to +10.24 m and back to −4.02 m. All 596 captured frames were grounded. Maximum consecutive mean-luma change was **15.92/255** in the source PNGs and **15.81/255** in the decoded MP4. Within 3 m of the doorway, the source maximum was **1.61/255**. All are below 20/255. [Doorway contact sheet](03_doorway_contact.png), [MP4](doorway_walk.mp4), [all PNG frames](doorway_frames.zip), [poses](walk_pose.csv), [PNG luma](walk_luma.csv), [MP4 luma](walk_video_luma.csv). |
| First rendering budget sample | PASS | RTX 3090, 1920 × 1080 render target, `Camera.Render()` followed by a synchronous one-pixel readback. 64 samples per camera in AB/BA batches, with four warm-up renders skipped per batch. Stock median/p95 **3.66/6.96 ms**. Echo median/p95 **3.40/7.05 ms**. Echo p95 was **+0.09 ms** in this fixture. These timings include CPU submission and GPU synchronization. [Samples](render_timing_1080p.csv), [GPU before Play](gpu_before_play.csv). |
| Editor closeout | PASS | Edit mode and zero Unity Console errors at closeout. The B1 lock was released after verification. [Editor state](editor_state.csv), [lock](../../../UNITY_WRITE_OWNER.txt). |

The first walk stalled before the sideways collar turn. The revised waypoints clear the cheeks in both directions. The original shallow placement bound also excluded the bottoms of eight colliders per size. The final slab and footprint extend to −3 m. [Initial walk](first_attempt_walk.md), [initial collider extents](first_footprint_extents.csv).

To repeat the Play fixture, use **Tools → Reliquary → Echo B1 → Build isolation drafts**, then **Arm fixture for Play** and enter Play. The recorder writes the pose and image evidence when it finishes. Stop Play and pass the FFmpeg executable to [build_media.py](build_media.py) to regenerate the sheets and clip.

## Art decision

**GO for Grove art preparation.** Both envelope sizes are viable as ordinary weighted pool candidates. The technical basis is the generated shell, physical collar and per-camera presentation. Grove's B5a geometry and route acceptance still gate the B5b art pass.

Open checks for the later packages are the final Grove collar and palette in motion, full water and atmosphere shading, all legal art viewpoints, standalone CPU and GPU budgets, and live peer travel and late join. B1's water proof uses swatches and its active scene is the draft fixture.

This report is the Claude handoff. Workspace permissions rejected the append to the external `from-codex.md`.
