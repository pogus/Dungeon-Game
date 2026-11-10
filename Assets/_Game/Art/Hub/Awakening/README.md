# P6 The Awakening (scene root `P6_TempleAwakening`)

The temple's first-time opening. A 36 s sequence, played once, driven by one value (`TempleAwakeningP6.T`, 0..1) plus an idle clock.
It is fully reversible and deterministic, and nothing is created or destroyed at runtime.

- **Controller**: `Assets/_Game/Scripts/Gameplay/TempleAwakeningP6.cs` sits on the root, which is placed at the TEMPLE_Expedition pose,
  so local space is the same as temple local.
- **Builder**: `Tools/Reliquary/Temple/P6 Build Awakening` (`Assets/_Game/Scripts/Editor/Hub/TempleAwakeningP6Build.cs`). It regenerates
  every child, and the meshes in `Meshes/` and materials in `Materials/` are overwritten in place.
- **Renders**: `Assets/_Game/Scripts/Editor/Hub/AwakeningRender.cs` (see "Preview / render").

## Trigger
- `OrbAltar.OnAllFilled` calls `Awaken()`, which plays forward at 1x. `OrbAltar.OnNoLongerFilled` calls `Sleep()`, which plays back at 2x
  (`reverseSpeed`). In Play, if the altar is already full at start, the sequence plays from the beginning (`playOnStartIfFilled`).
- **Network or late joiners**: `SetAwakened(bool)` sets the state and the timeline runs to it. `JumpTo(bool)` snaps straight to the end state.
  `SetState(t, idleSeconds)` is pure.
- **Edit mode**: the context menu on the component, or `Tools/Reliquary/Temple/P6 Preview/...` (Play awakening, Reverse, Awakened, Dormant).
  Saving the scene always writes the dormant state, through a `sceneSaving` hook.

## Timeline (seconds)
| s | what |
|---|---|
| 2-8.4 | the conduit glows segment by segment from the orb altar to the door (12 N4 segments, copied) |
| 7.5-15 | rune waves: 348 different glyphs on the tier faces and sides light up from the door outward and upward (one mesh, `_Reveal`) |
| 8.5-15 | the bottom RuneSquares rotate (`RuneSquareSet.SetT`) |
| 14-22 | 4 corner towers telescope out of tier 1, 5 blocks and a cap each (24 m), and their glow slits light |
| 16-21 | 24 I-pillars rise out of the tier-3 terrace |
| 18-27 | 6 carved heads (guardian masks, rune tablets, crowned heads) rise from the ledges, hover over the tiers, open glowing eyes and bob slowly |
| 19.4-21 | a stone panel rises and closes the small door, and the interior room goes dark (light fades 19.5-21) and is hidden at 21 |
| 20.5-30 | the pillars spiral up into a floating ring (r 24 m, centre 109 m) that keeps turning slowly (5 deg/s) |
| 21.4-26.5 | the 24 facade slabs pull back and slide aside course by course, opening the full portal-sized doorway |
| 22-26.5 | two spike obelisks (13 m) rise beside the entrance |
| 25-35 | the P4 portal fills the doorway (`PortalFX.SetState`), and the DoorWall collider turns on at 25 |
| 28-34 | three soft sky shafts fade in |
| 35-36 | settle. The idle motion (ring spin, head bob, portal spin) continues |

Particles: one system with at most 128 particles (64 dust puffs from stone that moves, plus 64 slow motes). Positions are a pure function of time,
set with `SetParticles`. There is no flicker and no camera shake.

## Remove / undo
1. Delete the scene object `P6_TempleAwakening`. Its `OnDisable` restores everything it hid: the original portal renderers and
   PortalLight, the DoorWall collider and the altar's `Portal_Floor_Conduit`.
2. On `TEMPLE_Expedition/P4_Portal` (PortalFX), set `hideOriginalWhenActive` back to true. P6 turned it off because it hides the originals itself.
3. Optional: re-enable `_Archive_N4_TempleAwakening` and rename it to `N4_TempleAwakening`. It was disabled, not deleted.
4. The assets in this folder can then be deleted. Nothing else references them.
Scene backups: `Docs/Hub/backups/Lobby_scene_20261110_pre_P6.unity` (before) and `..._P6_saved.unity` (after).

## Preview / render
- `AwakeningRender.RenderSequence(outDir, fps, seconds, w, h, cameraName)` writes `frame_00000.png`...
  `cameraName` is "eye" (forecourt, eye height, slow push-in), "aerial" (wide orbit), or the name of any scene object.
  The menu has `P6 Render sequence eye/aerial 30fps` (into `Temp/`), and ffmpeg can turn the frames into a video.
- `AwakeningRender.KeyFrames()` writes `Docs/Hub/Overnight/reports/P6_t{000..100}_{eye|wide}.png` and `P6_contact.png`.
- `Tools/Reliquary/Temple/P6 Tests` runs the reverse hash test and the CharacterController walks.
