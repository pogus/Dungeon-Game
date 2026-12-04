# B5b-2 progress (opus-B5b2)

- 07:30Z lock taken at 7d8205b. Editor: not playing, no ConnectionApprovalDialog, Profiler off. Read prompts, GROVE_PLAN, ARCHITECTURE, LEDGER ER-46..53, B5b1 PROGRESS tail, skill.

## 2026-12-04 ~07:50Z step 0-3 code written
- 0b: `Meshes/Blender/CollarSurround.py` (+ .fbx, preview): one voxel-fused rock (two cliffs + bridge + a full-width crown cap), doorway cut by boolean (MANIFOLD solver; EXACT returned an empty mesh), depth compressed over the door into the old bridge box. Placed by `SurroundMass` (ForgottenGroveB5b2.cs) in metres; crown scaled under the old cliff tops; old cliff/bridge BlenderMass calls now feed a throwaway builder so their box colliders stay unchanged.
- 0a: `EnsureTreeAtlas` builds Materials/Atlas/TreeLeavesAtlas.png (3x2 x 1024, tints baked) + TreeBarkAtlas.png (3x2 x 512); Tree prefabs use only Leaves_Atlas + Bark_Atlas; `AtlasTreeMesh` remaps uv0 per look cell (16 px padding).
- 1: `Scripts/GroveSurveyStone.cs` + `Shaders/GroveReveal.shader` (2x multiplicative blend, ripple 2.6 m/s from the stone side, 0.6 s ramp, hold to 6.4 s, 3 s fade); panel mesh conforms to the terrain face by raycasts (x ~ -33.5..-35), z 9.3..12.9, y 1.9..5.4.
- 2: `Scripts/GroveShrine.cs` + latch TempleRoomAction (grip press face, bolt drawn 0.25 m west) + slab sinking 1.16 m into a floor slot over 3.2 s after 0.45 s; niche brightness/tint + cyan gauge via property blocks; late-join snap.
- 3: `Audio/synth_grove_audio.py` -> 6 WAVs (no birdsong); `Scripts/GroveAmbience.cs` room-local gain (4 m crossfade at the footprint edge).
- Hook: `PostBuild` calls `ApplyB5b2(root, folder)`. Compile OK (0 errors). PrepareLook("v02") ran; build requested.

## ~07:55Z rebuild + look pass
- Studio build v02 OK, PostBuild: `B5b2: panel misses 0, x -34.974..-32.494; stone ground 1.5; stream emitters 3`. Prefab materials now include Leaves_Atlas / Bark_Atlas only for trees (atlas OK).
- Edit captures in `look/` + `sheet_look1.png`: reveal too faint at 6 m -> engraving made pale (fresh stone) with dark rim, wider grooves; slab/niche were the boulder StoneProp texture -> new `ShrineSlab.png` (carved survey sign, mirrored for the cube's front-face UV) + `ShrineDressed.png`; slab drop 1.16 -> 1.62 (flush, no step left in front of the sill). `sheet_look2.png` after fixes.
- `ReapplyB5b2(version)` added (re-runs only the B5b2 group on a post-built candidate).
- GroveShrine.OnEnable re-arms the late-join check (seen=false) so a re-enabled room snaps open.

## ~08:00Z evidence walk started
- `ForgottenGroveB5b2Walk.Begin(StudioPlayTest, evidence/B5b2/walk)`: fixed 30 fps recorder, smooth yaw (<=75 deg/s), both detours, captures, timing.csv, late-join check at the end. No approval dialog open before Play.

## ~08:45Z evidence walk PASS
- Continuous walk south collar -> survey stone (pressed twice) -> shrine (latch) -> north collar, 156.4 s, 4692 frames at 30 fps. `walk/walk_v02_b5b2.mp4` (re-encoded crf 31, 31.6 MB), luma max jump 2.49/255 at frame 3603 -> PASS (`walk_v02_b5b2_luma.csv`). Frames deleted after encoding; `walk_v02_b5b2_contact.jpg` keeps 12.
- `reveal_timing.csv`: plate visible 0.033 s, >= 0.25 m at 0.133 s (both presses); latch grip 0.09 m at 0.067 s; bolt 0.25 m at 0.600 s; slab starts 0.467 s, open 3.667 s. Reveal ripple 0.6 s ramp, hold, 3 s fade (no step > 2.5/255).
- Late join (GroveShrine disabled/enabled with the latch resolved): fully open after 0.033 s.
- Honest read: the reveal is clear in the edit captures at 6 m; in the walk (camera ~9 m behind the player) it is visible but subtle.

## ~08:55Z audio leak check
- `LeakCheck` first run: worst outside 0.685 (survey ripple/press audible at x=-42, west outside the rock wall). Fix: one-shot ranges 10-14 m and the ripple emitter moved to x=-31.6. Re-run: every outside point 0.000 (`audio_leak_check.csv`); bed gain 0 at both doorways.
- The walk mp4 was recorded before this range change (sound ranges only; visuals identical).

## ~09:00Z Play cost re-measure
- SW pose (same as ER-53): 199 draws / 82 SetPass (max 83) / 597,628 tris, CPU 6.49 ms, GPU 2.49 ms. Before 185 / 98 / 582,124. SetPass -16 (tree atlas), tris +15.5k (collar surround + shrine + stone). Within 100 SetPass / 600k tris, tris margin 2.4k.
- West inlet pose: 91 / 69 / 326,882. Profiler off after both.

## validate
- Full validate v02: passed true, 11/11 PASS, floors 3 / overlap 0 / unreachable 0 / no end 0 (`v02-validate.reply.json`).

## End state
- Play stopped, Profiler off, console 0 errors, write lock released. Not committed (paths in `commit_paths.txt`).
