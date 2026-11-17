# Current: sculpted original full cavern (2026-11-17 review revision)

Authoritative builder: `CavernRevision.Build()` / **Tools > Reliquary > Secret Cave > Revise full cavern from original mesh**. Generic SecretCaveBuilder.Build and the old Epic menu redirect here. It preserves the accepted six-section seal, removes the rejected z532 rear wall and opens the complete original chamber to its original z711 rock hull.

- Actual source island mesh sculpt: 373 original cave faces -> 95,488 detailed cave faces, with 35 integrated floor/ceiling formations. Rolling ground, wall shelves and irregular ceiling rock; a smooth walking strip through the bend. All 8,927 non-cave triangles and original exterior vertices remain exact. Main render and collider share `Revision/Ground_SculptedFullCavern.asset`. Imported FBX and prior copied meshes untouched.
- Full 360-degree, 12.5m stone entrance passage covers the original roof/side seam, with existing library outcrops. Its lower surface is buried in the terrain to avoid an entry lip.
- Original prefab colliders restored, replacement overrides reverted. Rock model imports now explicitly pre-bake triangle collision; each entrance rock has one collider and no removed-component entry.
- Original small altar retained and its rune circle refitted. Existing near-room furnishings retained. Full original rear chamber furnished to z691 with 12 tall pillars, 12 real scene flame-card torches, outcrops, broken columns and a 26m fitted rune circle. No small room/shell/end cap replaces the original chamber.
- Sphere flames removed. All 16 torches use the existing `P3b_FlameCards` mesh/material from the scene. Same slow sway/breath shader, no intensity flicker. Cave-only shader uses stable local lighting and confines entrance moss to the actual entrance.

Evidence/review/checklist: `Docs/Hub/Overnight/reports/CaveRevision/`. Audits: `CavernRevisionAudit.Run/Geometry/Seal`. Actual-owner driver in Play: `CavernRevisionPlay.Start()`. Scene backup before this review revision: `Docs/Hub/backups/Lobby_scene_20261117_CaveRevision_pre.unity`.

Do not call legacy SecretCaveEpic.Build or SecretCaveReshape.Build directly over this scene: those are historical recovery builders and can restore the rejected room truncation or miniature opening.

## Historical earlier passes, superseded above
# Current cave: full stone seal and sanctuary (2026-11-17)

Authoritative builder: `SecretCaveEpic.cs`, menu **Tools > Reliquary > Secret Cave > Build full stone seal and sanctuary**. Save/review before building. The older reshape builder is recovery history; rerunning it replaces the full-size seal with the rejected miniature opening.

- Full imported `cave_door` silhouette becomes six bevelled stone sections, about 31.4 x 25.2 m including embedded edges. The original slab and collider are disabled but preserved. The miniature door, frame and jambs are removed.
- The existing `SecretCaveDoor` keeps its six-level ServerRpc/SyncVar gate. Its optional stone-section array samples absolute closed-to-open transforms with slow row staggering over 8.2 seconds; late-join snaps use the same endpoint. Stones retreat 22 m sideways into the rock.
- All recovered island vertex positions and triangles are identical. 28 rear interior triangles change material assignment only. The imported FBX and both earlier ground copies are untouched. Render mesh and collider share `Epic/Ground_CaveSanctuary.asset`.
- Two-sided triplanar cave rock, moss fading across 15 m, and 24 existing Meadow Forest rocks soften the entrance. The cave shader has constant ambient/brazier contributions because URP's four-per-renderer light selection otherwise misses local lights on the island-sized renderer; actual point lights remain for characters and smaller props. No time-dependent intensity or flashing.
- Original altar retained. Six Synty temple pillars, four temple torches with steady stylized flames, fitted runes, rear rubble and a broad rock closure at the existing rear junction (z532) create a generic sanctuary. This adds a rear wall; it does not alter or delete the original terrain behind it. No reward, quest, persistence or new room purpose is assumed.

Review/checklist/evidence: `Docs/Hub/Overnight/reports/CaveEpic/`. Geometry audit: `CaveEpicAudit.Geometry()`. Live-owner driver: `CaveEpicPlay.Start()` in Play. Baseline scene backup: `Docs/Hub/backups/Lobby_scene_20261116_CaveEpic_pre.unity`.

## Prior recovered reshape implementation (superseded where above differs)
# Secret cave: original island mesh reshaped

Current implementation: `SecretCaveReshape.cs`. The smaller inner shell described in the
historical notes below was rejected and has been removed from the scene.

- The cave is part of the island mesh again. A versioned copy of `Ground_CaveLipV8` replaces
  only 266 measured interior faces, subdividing and rounding them into 17,024 triangles.
- All 9,034 other triangles and original vertex positions remain identical. Entrance and
  rear-junction boundary edges are pinned. The island FBX and the V8 source asset are untouched.
- Render mesh and MeshCollider use the same `Reshaped/Ground_SecretCaveReshaped.asset`.
  The exterior keeps Hub_Ground; a second submesh gives the cave the existing grey rock material.
- The original full-width `ground/cave_door` is visible again. Its copied mesh has a doorway
  cut through it; the existing animated emerald door is refitted to this opening. The original
  imported slab remains untouched. The six-completed-level gate and door animation are retained.
- Vines and steady lights are refitted to the original walls; the placeholder room uses the
  original rear-chamber floor. No smaller tunnel or independent cave floor is added.

Rebuild: **Tools > Reliquary > Secret Cave > Reshape original island cave (preserve volume)**.
The old public builder entry point redirects here so it cannot accidentally recreate the narrow shell.
Save/review the current scene before rebuilding, then explicitly save the generated result.

Audit: **Tools > Reliquary > Secret Cave > Audit reshaped original cave**.
Evidence and local review page: `Docs/Hub/Overnight/reports/CaveReshape/`.
Compare widths at the same height: the original sloping floor is much narrower at ankle height,
and the bend has no north side wall because it opens into the original rear chamber.

Revert the reshaping: use the local pre-change scene backup
`Docs/Hub/backups/Lobby_scene_20261116_CaveReshape_pre.unity` (this restores the rejected shell too),
or restore the ground filter/collider to `Ground_CaveLipV8`, its original single ground material,
and `ground/cave_door` to its imported FBX mesh/material. Versioned pre-reshape mesh assets are
also kept in `Reshaped/`. Deleting `SecretCave` alone no longer reverts the island mesh.

## Historical notes: rejected shell implementation (superseded)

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
