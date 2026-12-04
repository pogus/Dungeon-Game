# B7a report: Crystal Grotto foundation (candidate v04)

Base commit 8c922ff. Not committed (B7b owns the shared commit). Paths to commit: `commit_paths.txt`.

| Check | Result | Evidence |
| --- | --- | --- |
| Plan | PASS | `Docs/Hub/EchoRealms/GROTTO_PLAN.md` (updated to the built v04) |
| Studio build (job `crystal_grotto`, v04) | PASS | `Assets/_Game/Rooms/StudioDrafts/CrystalGrotto/v04/Studio_Room.prefab` |
| Validate 12/12 incl. echo_camera_volume | PASS | `validate_v04.json`, `validate_v04_checks.csv` (slope max 19.28 deg, water 2/2 exits, roof sweep 57 feet / 1140 views / 0 forbidden px, camera volume (0,9.65,0) size (54.8,25.1,64.8) 368 stations ownsRoomLights=True, bake hash ba481be0...cc78cc) |
| Candidate in floors | PASS | `validate_v04_floors.csv`: 3/3 floors, overlap 0, bad sockets 0, unreachable 0 |
| Pool on water contract, walk-out shore | PASS | validate water_bed_and_exits 2/2; `walk_ns/walk-ns_log.txt` wades to y -1.01 and walks out over (-0.5,-0.15) |
| Light rig, no leak past footprint | PASS (structural) | PostBuild log in `PROGRESS.md`: 14 lights, every sphere clamped inside x+-27.5 z+-32.5 y -3..22.3; 87 room renderers on Light Layer 4; 8 shadow-only hull twins |
| Seam hidden from main route + doors, seen from reveal spur | PASS | `seam_hidden_v04.csv`: main 0/71, camera eye 3.2 m 0/71, doors 0/2, spurs 0/16, reveal 8/37 (before: `seam_hidden_v02.csv`, main 45/71) |
| Walk S->N (with seam-bay detour) | PASS | `walk_sn/walk-sn_log.txt`, `walk_sn/walk_sn_luma.csv`: 88 s, luma max 11.60/255 (< 20) |
| Walk N->S (through the pool) | PASS | `walk_ns/walk-ns_log.txt`, `walk_ns/walk_ns_luma.csv`: 47.7 s, luma max 0.32/255 (45 pre-teleport frames trimmed) |
| Play cost, fixed pose S (0,1.65,-30 -> -3,0.6,0) | PASS | `playcost/grotto_v04_S_summary.txt`: 101 draws / 21 SetPass / 196,132 tris, CPU 5.98 ms (budget 250 / 100 / 600k) |
| Same-pose shots <= 960 px | PASS | `shots/shot_entry_S.png`, `shot_entry_N.png`, `shot_pool.png`, `shot_crystal_light.png`, `shot_reveal_seam.png` (960x540) |
| Contact sheet | PASS | `contact_sheet.png` (960x594, shots + walk captures) |
| Legacy hashes | PASS | `placement/legacy_hash_comparison.txt`: identical 600/600 |
| Resonance reserves A/B/C | PASS (markers only) | `Resonance reserve A` (11.5,1.24,-12.5), `B` (-9,0.08,15.9), `C` (6.5,0.07,21.2) |
| End state | PASS | Play stopped, Profiler off, console 0 errors, Lobby_scene active |

## Shared-code changes

- `Assets/_Game/Scripts/Editor/Room/RoomStudioTools.cs`: one line in CandidateFolder, `crystal_grotto -> StudioDrafts/CrystalGrotto/<ver>` (same pattern as forgotten_grove). Proof: v04 built into that folder; legacy hashes 600/600.
- No other shared file changed (validators and EchoCameraLook unchanged; the evidence runner adds EchoCameraLook to the Play camera only when it is missing).

## Known issues

- StudioPlayTest has no directional light, so the shadow-only hull twins (sun blockers) are not proven in Play; test in a generated floor with the Lobby sun (B7b).
- The wet bank around the pool reads as a rectangle in `shot_pool.png`; crystals glow faintly. Art polish.
- Walk mp4s are gitignored by `evidence/**/*.mp4`; force-add if wanted.
- Pre-existing changes in the tree, not B7a: `ProjectSettings/ProjectSettings.asset` (written 08:10, before the lock), `Marcellus SDF.asset`, RoomStories mp4s, `Assets/_Recovery`.