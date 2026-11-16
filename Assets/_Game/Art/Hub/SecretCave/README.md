# Secret cave (island) + rune door

Built 2026-11-16 by `Tools/Reliquary/Secret Cave/Build (rock shell + rune door + room)`
(`Assets/_Game/Scripts/Editor/Hub/SecretCaveBuilder.cs`). The builder can be run again: it replaces the scene
root `SecretCave` and overwrites the mesh/material assets in this folder. It does not run any old V4-V9 builder.

Not this cave: the water cave on the river side (`V8_CaveBlocker` at 258.4/52/234.2) is a different cave and
is not touched.

## Approach: a new shell, not an edit of the mountain mesh

The cave route is the old gully/tunnel inside `ground` (ground.fbx). Its interior was green terrain with
see-through gaps. The builder adds a new rock tube inside it and does not change ground.fbx:

- Centreline: from the mouth (x 173.5, z 499.5) it runs west, through a 7.5 m bend, then north along x 125
  to the door (z 510) and the room (ends at z 525.5). The floor follows the old floor but is smoothed, and it
  never goes below the old ground (old ground + 0.12 m). It ramps to 50.3 three metres before the door.
- `Shell`: low-poly flat-shaded rock with Perlin noise on the cross-section (superellipse arch). Every point
  is pulled inside the old cave by rays, so the outside silhouette does not change. The MeshCollider uses a
  welded copy (`SecretCave_ShellCollision`).
- `Details_StalactitesFins`: 108 stalactites (tips at least 2.75 m above the floor) and 53 rock fins (at least
  2.35 m up). Visual only, with no collider.
- Vines: 31 Synty Temples vine prefabs (free kit already in the project), colliders removed, re-materialled
  with `SecretCave_Vine` (plain leaf green).
- Lights: 4 soft point lights, no shadows, no flicker.
- The old pink slab `ground/cave_door` has its MeshRenderer disabled. Its mesh stays in ground.fbx.

Measured (audit `Tools/Reliquary/Secret Cave/Audit`, CC capsule r 0.38, from floor+0.43 to floor+1.93):
- 217 route samples, 0 blocked with the door closed.
- Headroom at least 4.59 m in the tunnel and 2.88 m under the door lintel. The opening is 2.8 x 3.45 m,
  against the rule of at least 2.31 m (target 2.40).
- 0 floor holes, 0 leaks out of 3248 wall/ceiling rays.
- With the door open the only blocker is the pedestal (intended).
- Known rough spot: in the first ~1.5 m inside the mouth, the old V-shaped ground pokes up to 0.23 m through
  the side of the new floor (both are walkable, it is the seam where terrain meets shell).

## Rune door

`RuneDoor` at (125, 50.3, 510), tunnel side -Z:
- Look: two stone leaves with temple-library rune bands, an emerald seam and frame inlays (RuneMeshBuilder +
  `SecretCave_RuneEmerald`).
- Script: `SecretCaveDoor` (NetworkBehaviour, IInteractable).
- Locked (any of the 6 LevelFlow levels not done): E shows "Sealed. Six heads must awaken." (slow fade, local
  player only). Nothing moves.
- All 6 done: E sends a ServerRpc. The server re-checks LevelFlow and sets `SyncVar<bool> opened`. Every
  machine then plays the same 3.6 s opening: the runes and inlays fade up over 1.6 s, then the leaves slide
  1.45 m into the walls over 2.6 s with dust. No pulsing. The door stays open, and a late joiner snaps to open.
- Progress is session-only (LevelFlow is not saved). After a restart the door is sealed again.
- Not verified with two clients. The networking path copies HouseDoor/LevelSession (ServerRpc
  requireOwnership:false + SyncVar), but only a single editor (UDP dev host) was played.

## Secret room

`SecretRoom` (125, 50.3, 519) holds a placeholder: a flat rune floor circle, an octagonal pedestal (capsule
collider) and an emerald crystal. The circle and crystal fade up with the door.

## Force-complete (testing)

- In Play: `Tools/Reliquary/Secret Cave/Force-complete all six levels (Play)`, or the RuneDoor component's
  context menu "Debug: Force-complete all six levels".
- Both call `SecretCaveDoor.ForceCompleteAllLevels()`, which is the same `LevelSession.RequestComplete(i)`
  path as finishing a level, so the temple heads light up too.
- Play driver (reflection): `SecretCavePlayTest.TeleportOutside / Walk("in"|"room"|"out", s) / FaceDoor /
  PressE / ForceComplete / DoorState / Result`.

## Revert

1. Delete the scene object `SecretCave` in Lobby_scene.
2. Enable `ground/cave_door`'s MeshRenderer.
3. Optionally delete this folder plus `Scripts/Gameplay/SecretCaveDoor.cs` and
   `Scripts/Editor/Hub/SecretCaveBuilder.cs`.

ground.fbx and every other existing asset are unchanged, so nothing else needs restoring. Local scene backup
from before the change: `Docs/Hub/backups/Lobby_scene_20261116_SecretCave_pre.unity` (gitignored).
