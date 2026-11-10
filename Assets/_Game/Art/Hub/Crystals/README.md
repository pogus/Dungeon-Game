# P7 Crystals (pick up, carry, place on the pedestals)

Prefab: `Assets/_Game/Prefabs/Hub/Crystal_Pickup.prefab` (hex crystal, 24 tris / 72 verts, `P1_Crystal` material, soft cyan point light, 2.2 m trigger sphere).
Builder: `Assets/_Game/Scripts/Editor/Hub/CrystalP7.cs`, menu **Tools/Reliquary/Hub/P7 Build Crystal Prefab** (also `CrystalP7.WireSockets()`).
Scripts (`Assets/_Game/Scripts/Gameplay/`): `CrystalPickup`, `CrystalSocket`, `CrystalSpawnPoint`.
Edit-mode tests: `Assets/_Game/Scripts/Editor/Hub/CrystalP7Tests.cs` (PartA/B/C, run through Unity_RunCommand).

## Place them in the hub
- Drop `Crystal_Pickup.prefab` on walkable ground (its pivot is the ground point; the crystal hovers 0.9 m above it), or
- add an empty object with `CrystalSpawnPoint`, set `prefab`, put it on the ground. The prefab is instantiated at Start. Gizmo = cyan cube + name.
- 3 test crystals sit in `P7_Crystals` on the plaza at the foot of the west stair of P1_Platform.
- The scene is saved with all sockets EMPTY (OrbAltar.AllFilled = false), P6 dormant, no crystal on a pedestal.

## How it plays
Uses the existing `DoorInteractor` (E key, facing test, `PauseMenuController.GameIsPaused` gate, on-screen prompt), like `HouseDoor`.
- E near an OnGround crystal: pick up (max 1 per player). It floats 2.8 m above the player (SmoothDamp follow), slow bob 0.2 Hz, spin 0.15 Hz, no flicker.
- E near an EMPTY `OrbSocket_1..3` while carrying: the crystal snaps to the socket centre (`OrbAltar.diamonds[i]`) and `OrbAltar.SetFilled(i, true)`.
  While Placed the crystal's own mesh is hidden: the altar's `Crystal_i` (turned on by SetFilled) is the visible crystal.
- E near a FILLED socket while carrying nothing: take it back (`SetFilled(i, false)`), you carry it again.
- Far away (beyond 2.2 m horizontal, or more than 3 m height difference): nothing happens.
- Filling all three fires `OrbAltar.OnAllFilled` (P6 awakening); taking one out fires `OnNoLongerFilled` (reverse).

## API
`CrystalPickup`: `State` (OnGround/Carried/Placed), `CarriedBy` (int, 0 = local player, -1 none), `SocketIndex` (int, -1 none), `PickUp(int playerId)`,
`static LocalCarried`, test hooks `SampleAt(t)`, `ResetToGround(p)`, `SetTestAnchor(t)`.
`CrystalSocket` (on OrbSocket_i; `altar`, `index`): `TryPlace(crystal)`, `TryTake()`, `Occupant`, `IsEmpty`, `Centre`.
`CrystalSpawnPoint`: `prefab`, `SpawnNow()`, `Spawned`.

## Networking
LOCAL ONLY. State is plain values (state, carriedBy, socketIndex) ready for PurrNet SyncVars. HouseDoor's pattern needs a spawned NetworkBehaviour;
the scene-placed crystals are not network-spawned, so no sync was added (TODO marked in `CrystalPickup`). Each client currently carries and places on its own copy.
