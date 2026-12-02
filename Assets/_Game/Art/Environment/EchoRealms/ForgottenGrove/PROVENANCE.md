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
