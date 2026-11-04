# The Keeper's Court: start hub (built 2026-11-01, branch `claude/jungle-hub`)

The permanent multiplayer start hub in `Lobby_scene`: a small cared-for courtyard at the foot of the north-west
pyramid, an Expedition Portal at the top of a ceremonial stair, a river on the south-west side.
Concept: ancient Mesoamerican temple civilisation reclaimed by Balinese jungle, a few Seekers still living there.

Everything the build adds is under ONE scene object, **`HUB_KeepersCourt`**. Delete it and the hub is gone.

## Where things are

```
Assets/_Game/Art/Hub/
  Kit/SyntyTemples/      Synty SIMPLE Temples pieces we use (162 files: prefabs, FBX, atlas). Not edited.
  Kit/MeadowForest/      Synty Nature Biomes Meadow pieces (125 files: bushes, flowers, rocks). Materials converted to URP.
  Materials/             Hub_Stone* (5 stone families + Ruin + Path), Hub_Ground/Foliage/Vine (tinted copies),
                         Hub_TealGlow, Hub_Gold, Hub_Thatch, Hub_Timber, Hub_Cloth, Hub_PondWater,
                         Hub_PortalGlow, Hub_RingSoft, Hub_DaySky, Hub_Firefly
  Shaders/               HubStone.shader (world-space triplanar stone: moss on tops, damp near ground, rune glow)
                         HubGlow.shader  (steady additive glow for the portal disc; turns slowly, never flickers)
  Textures/              generated: stone albedo, rune mask, portal pattern, soft dot
  Prefabs/Structures/    Hub_Portal, Hub_Pavilion_Archive / Equipment / Quest / Social
  Prefabs/Props/         Hub_LanternPost
  Prefabs/Meshes/        ring, disc and hip-roof meshes, Hub_RiverSurface (from the spline water)
Assets/_Game/Scripts/Editor/Hub/
  HubBuilder.cs          builds / removes / validates the whole hub (menu Tools/Reliquary/Hub/...)
  HubShots.cs            review screenshots from any point (outline feature off by default)
Assets/_Game/Scenes/_Backups/Lobby_scene_PreHub_backup.unity   the scene exactly as it was before the hub
Docs/Hub/                review screenshots
```

## Layout (world metres; axis x=54, south to north)

| What | Where |
|---|---|
| Spawn plaza (5 spawn points, face north) | (54, 331), 16 m round |
| Promenade, pillars, lantern posts, planters | z 339 to 350, 7 m wide |
| Relic fountain | (54, 343.5) |
| Ceremonial stair, 9 steps, to the terrace | z 350 to 356.5, up 2.7 m |
| **Expedition Portal** | (54, 62.6, 358.3), faces the spawn |
| Archive / Equipment / Quest / Social pavilions | (39.5, 347) / (39.5, 335) / (68.5, 347) / (68.5, 335) |
| Lily pond | (79, 326) |
| River | the existing spline corridor, plus a visible teal surface (`Water/RiverSurface`) |
| Secrets | rune stone behind the archive (30, 353), stone arch (66, 325.6), rune stone (74.5, 326.5), gem cache on the bank (33, 322) |
| Ring garden | the existing glowing ring to the east, tamed (`Hub_RingSoft`) so the portal is the brightest teal |

Pavilions are open placeholders: the props inside (plinths with gems, bench, notice board, fire bowl) mark where the
future archive, equipment, quest and social systems go. No gameplay systems were built.

## Rebuild, remove, check

- `Tools/Reliquary/Hub/Build Keepers Court`  rebuilds all stages (about 5 s). Seeded, so the result is the same each time.
- `Tools/Reliquary/Hub/Remove Keepers Court`  removes the root object.
- `Tools/Reliquary/Hub/Restore Original Sky and Ground`  puts the space skybox, original ground material and sun back.
- `Tools/Reliquary/Hub/Validate Keepers Court`  spawn points, 5 routes, materials, collider and triangle counts.
- `Tools/Reliquary/Hub/Shot From Scene View`  writes a JPG to `%TEMP%\HubShots`.
- Layout numbers are constants at the top of `HubBuilder.cs`. Stages are: 1 materials/prefabs, 2 layout, 3 jungle, 4 details, 5 water/sky/light.

## Things the build changes outside the hub root (all reversible)

- Temple renderers in the scene use Hub stone materials (the original `stone`/`grass` materials are untouched on disk).
- Scene-instance material overrides: `ground` -> `Hub_Ground`, `circle_brick` -> `Hub_RingSoft`.
- MeshColliders added to the pyramid bodies (they had none, so players walked through them).
- Spawn points moved to the plaza (old positions: `Tools/MovementTests/README.md`).
- Scene lighting: procedural day sky, gradient ambient, light fog, sun colour 1.6 soft shadows. Restore with the menu item above.

## Known issues and open items

- **Outline feature**: with the project's `ScreenSpaceOutlineFeature` on, scripted renders fill grazing-angle ground with black
  (see `Docs/Hub/`). Check in a real Play session; the shots here have it off. Not caused by hub assets (the ground is black too without them).
- Not play-tested: the hub is validated by raycasts and capsule overlap tests, not by walking it with the player controller or two players.
- Foliage is not wind-animated (the Synty wind shader is not URP). Flat-shaded low-poly, no LODs.
- ~177k triangles drawn in the hub root (plus about 200k already in the scene: the ring is 133k). 10 point lights, none with shadows.
- Water: the original spline water (waterfall, foam) is kept; its river surface is nearly invisible, so `RiverSurface` sits 0.12 m above it.
- Licence: Synty packs are paid assets, commit only to the private repo.
- Unity's package trust dialog blocks `.unitypackage` imports; the kit was unpacked from the library packages straight into the project instead
  (see skill `unity-scene-assets`).

## Valley blockout (Phase A, 2026-11-02)
The Keeper's Court was superseded by the whole-valley plan "The Reclaimed Kingdom". `Scripts/Editor/Hub/ValleyBuilder.cs` + `ValleyData.cs` build a reversible blockout under `VALLEY_Reclaimed`
(paths, bridges, buildings, canopy blobs, landmarks), move the pyramids/tower/ring/portal/pavilions/spawns, and archive the rest under `ARCHIVE_Valley_Originals` (inactive).
Run order: `ValleyBuilder.Step1()` then `Step2(146.4, 374, 30.7)` then `Validate()` (all via reflection from a Unity_RunCommand). Undo: menu Tools/Reliquary/Valley/Remove Valley Blockout.
Scene before: Scenes/_Backups/Lobby_scene_PreValley_backup.unity. Data was generated from the approved plan (scratchpad gen_data.py, not in repo).
