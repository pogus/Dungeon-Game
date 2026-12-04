# Forgotten Grove art: provenance and licence

## FantasyLandscape/ (one foliage family: trees, plants, rocks, their textures)

- Source package: Pxltiger, "Fantasy landscape" (Unity Asset Store).
- Local file: `D:\GameAssets\asset-store\Asset Store-5.x\Pxltiger\3D ModelsEnvironments\Fantasy landscape.unitypackage`,
  which is the user's own Asset Store download cache (an account-licensed purchase or free download).
- Licence: Standard Unity Asset Store EULA (Extension Asset). It may be used in and shipped as part of a game built by
  the licensee. It may not be redistributed as source assets on their own.
- Imported 2026-12-02 for B5b-1 (Echo Realms, Forgotten Grove v02). Only FBX meshes and textures were taken. Its demo
  scenes, materials and scripts were not imported.
- Used through baked copies (`Meshes/`, `Prefabs/`) built by `ForgottenGroveLook.cs`. These are re-pivoted, the
  plant clumps are combined, and the materials are re-made on the Grove shaders. Changing them does not alter the
  licence terms.

## Made in this project (no third-party source)

- `Shaders/` (GroveSky, GroveLit, GroveWater), `Materials/`, `GroveLook.asset`: written for B5b-1.
- Generated meshes in `Meshes/` (rock strata masses, rim escarpment, ridge woods, stream, ground AO): procedural, from
  `Assets/_Game/Scripts/Editor/EchoRealms/Grove/ForgottenGroveLook.cs`.
- The ground, path, bank, rock-strata and masonry surfaces use the package's `ground_*` textures, from
  `FantasyLandscape/Textures`. They fall under the same EULA as above.

## B5b-2 additions (2026-12-04, all made in this project, CC0 by construction)

- `Meshes/Blender/CollarSurround.py` -> `CollarSurround.fbx` (+ `_preview.png`): one joined collar rock surround, modelled
  in headless Blender 5.2 from primitives (voxel remesh, smooth, erode, boolean doorway cut). No source meshes.
- `Materials/Atlas/TreeLeavesAtlas.png`, `TreeBarkAtlas.png`: packed by `ForgottenGroveB5b2.cs` from the FantasyLandscape
  tree textures (same Asset Store EULA as above; only re-packed and tinted).
- `Textures/make_shrine_textures.py` -> `ShrineSurveyRecord.png`, `ShrineGaugeStrip.png`, `ShrineSlab.png`,
  `ShrineDressed.png`: procedural (numpy noise + Pillow drawing), seeded 1204.
- `Audio/synth_grove_audio.py` -> `grove_wind_leaves_loop.wav` (30 s stereo bed: wind + leaves, no birdsong),
  `grove_stream_loop.wav` (20 s stream), `survey_plate_press.wav`, `survey_reveal_ripple.wav`, `shrine_latch.wav`,
  `shrine_slab_sink.wav`: synthesised from seeded noise and sines (seed 20261204). No recorded samples, no library
  sounds, nothing downloaded. Loops are seamless (circular filtering, periodic modulation).
- `Shaders/GroveReveal.shader`, `Scripts/GroveSurveyStone.cs`, `GroveShrine.cs`, `GroveAmbience.cs`: written for B5b-2.
