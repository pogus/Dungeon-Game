# Generated dungeon doors

Each active floor connection gets one `ConnectedDoor_<edge index>` under the FloorManager's `_GeneratedRooms`. Room prefabs supply walkable sockets. Legacy door children under those sockets and the socket markers are suppressed on the generated instances. Unused sockets are sealed by the floor.

Press **E** from either approach to open or close. An occupied doorway refuses to close. The floor uses the connected-door mesh and materials on its `RoomSurfaceTheme`. The two leaves have matching reliefs on both sides.

## Vault locks

With **Lock Dead End Vaults** enabled on a floor config, a Vault-tagged room at the end of an optional branch gets a brass lock. The generated route between the fixed start and end rooms stays traversable.

For a test without inventory, enable **Test Unlock Doors** on the level's `FloorConfig` in the Unity Inspector. For one runtime door, select `ConnectedDoor_<edge index>` in Play Mode and enable **Test Unlock** on the **Generated Room Door** component. Use the host Inspector in multiplayer. Press E to unlock and open. The checkboxes apply in the Unity Editor.

The door exposes its `RequiredKey`. Authoritative gameplay code can call `TryUnlockWithKey(keyId)` after checking the player's inventory or spell. The default credential is `reliquary-vault-key`. Key pickups and spell inventory are separate gameplay work.

## Studio and asset authoring

Use a clear 3 m by 4 m doorway at the socket. The Room Creator's **Preview Door** field is for inspecting a door inside a standalone room. Internal puzzle doors and moving stone gates belong in the room that owns their mechanism.

The production meshes and trims are in `Assets/_Game/Art/Props/Doors/Generated`. The Blender sources and Unity renders are in `Library/RoomStudio/20261121000000000000000000000016`.

[Six-level physical floor audit](Overnight/reports/V9_rooms/summary_connected_doors.csv) · [Theme and lock check](../../Library/RoomStudio/20261121000000000000000000000016/door-check.txt)

## Verification

The final Unity audit checked 16 fixed seeds on each of the six levels. All 96 floors passed. The legacy test room on seed 1000 retained four old socket-door children in its prefab, and generation disabled all four instances. Its two active connections each received one generated door and both directions were clear when open. [Legacy and floor-wide override results](../../Library/RoomStudio/20261121000000000000000000000016/legacy-and-floor-override.txt)

On Castle seed 1046, the UDP clone opened the ordinary door from its side and the host closed it from the opposite side. Both peers observed the door refuse to close on an occupied threshold, and both saw the padlocked branch unlock and open after the host's per-door Inspector override. The probe used the interaction callback bound to E after a virtual key event in the background editor timed out. Steam and late join were outside this check. [Host report](../../Library/RoomStudio/20261121000000000000000000000016/DoorPeers-fd77960ce8254467991a2b07fc9264ce/host.txt) · [Clone report](../../Library/RoomStudio/20261121000000000000000000000016/DoorPeers-fd77960ce8254467991a2b07fc9264ce/client.txt)

[Temple closed](../../Library/RoomStudio/20261121000000000000000000000016/level-1-closed.png) · [Temple open](../../Library/RoomStudio/20261121000000000000000000000016/level-1-open.png) · [Castle in Play Mode](../../Library/RoomStudio/20261121000000000000000000000016/DoorPeers-fd77960ce8254467991a2b07fc9264ce/ordinary-closed.png) · [Brass lock in Play Mode](../../Library/RoomStudio/20261121000000000000000000000016/DoorPeers-fd77960ce8254467991a2b07fc9264ce/vault-closed.png) · [Red Cave](../../Library/RoomStudio/20261121000000000000000000000016/level-3-closed.png) · [Dark Cavern](../../Library/RoomStudio/20261121000000000000000000000016/level-4-closed.png) · [Mystic](../../Library/RoomStudio/20261121000000000000000000000016/level-5-closed.png) · [Divine](../../Library/RoomStudio/20261121000000000000000000000016/level-6-closed.png)
