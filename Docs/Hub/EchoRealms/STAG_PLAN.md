# Sanctuary of the Stag: room plan (B8b)

Fourth Echo Realm. An ordinary temple door opens onto a quiet highland meadow on a cool, clear morning. Studio job
`sanctuary_stag`, drafts in `Assets/_Game/Rooms/StudioDrafts/SanctuaryStag/<ver>`, art in
`Assets/_Game/Art/Environment/EchoRealms/SanctuaryStag`, tools in `Assets/_Game/Scripts/Editor/EchoRealms/Stag`.
Room coordinates: x east, z north, y = 0 at both sockets, doors at z = +-45. Bake = room + (45, 0, 45).

**Creature rule (absolute).** The name is only a name. No stag, no animal, no antler shape, no animal silhouette, not in
carvings and not in the reflection. The theme comes from architecture, water and light.

## Look brief (written before building)

| | value | use |
|---|---|---|
| sky zenith / horizon | `#7EA8D8` / `#D9E6EE` | pale clear blue, near-white haze at the horizon |
| meadow lit / shadow | `#9CC06E` / `#4E6E52` | soft spring green; cool blue-green shade |
| water | `#C8D6DF` silver, deep `#5D7890` | near-mirror, the sky colour with a cooler centre |
| stone lit / shadow | `#DCC6A2` warm / `#6C6A78` cool lavender-grey | warm key on the faces, cool shade: the one warm thing in a cool room |
| accents | flowers white `#F3F1E7`, butter `#E9D36A`, heather `#9C86C8`; drum inlays gold `#E8B84A`, pale blue `#8FC4EC`, rose `#D8768A` | small saturated points |

- **Focal point from the south door:** across the lake, the ring of tall stones on the north shore, backlit by nothing:
  the key light comes from the south-east, so the lake-facing (south) faces of the stones are lit warm against the cool
  green slope and pale sky behind them. Their reflections hang in the silver water below them.
- **Big shapes (silhouettes):** 1. the stone ring (9 uprights, 4-6.5 m, one fallen lintel pair on two of them);
  2. the lake (34 x 20 m, flat, bright); 3. the north slope rising behind the ring to the far hills;
  4. the west bluff (a rocky headland that hides the seal cove); 5. a few lone dark pines on the rim slopes for scale.
- **Depth layers (value steps):** near = flower and grass clumps beside the path, darkest greens and brightest whites;
  mid = the lake (brightest value) and the stones (warm mid values); far = rim hills hazed toward the horizon colour by
  the far atlas and pale-blue exponential fog, then the painted far ridges and mist in the sky bowl (lightest).
- **Key light:** a morning sun, low in the south-east, towards-sun = Unity (0.55, 0.42, -0.72). Baked per face into the
  gradient atlas (Blender (0.55, -0.72, 0.42)): south and east faces warm-lit, north faces cool lavender shade. Ground
  paint carries the long shadows of stones and pines, falling north-west.
- **Ground:** meadow paint (green, lighter where sun-facing), worn pale earth paths, wet dark-green bank band at the
  lake, flower speckle beds. Blender grass and flower clumps over it in groups (feature rules first).
- **What must NOT happen** (from the Grove/Autumn lessons): a uniform far band, flat-lit stone faces turned away from the
  key, big plain surfaces near the camera, thin parts that become outline scribbles (blades and petals >= 6 cm wide).

## Layout (90 x 90 m, height 25 m)

| element | where | notes |
|---|---|---|
| South door | (0, -45) | Gate stones around the doorway, a pair of carved door monoliths at z -38. First view: the lake and the ring. |
| Main route | (0,-43.5) (0,-36) (5,-28) (13,-21) (20,-12) (22,-2) (20,8) (13,14) (6,16) (0,17) (-2,24) (0,33) (0,43.5) | East shore, then through the ring (between two uprights) and north. 2 m band, grade <= 25 %. |
| Lake | centre (0,-5), visible water about 31 x 17.5 m (z -13.7..3.7), level -0.6, depth 0.3 | Water contract (Water_00). Wadeable, exits on the south shore. Opaque silver surface sheet + sky probe. |
| Stone ring | centre (0,16), radius 7, 9 uprights at -130 (A), -90 (B), -50 (C), -10..190 deg | South arc stands on the north bank. Uprights A/B/C (south arc, facing the lake) carry the drums. |
| Reading stone | (0,-15) end of the shore spur | A flat stone on the south shore; from here (and from the follow camera) the drum reflections are read. |
| West bluff | ridge x -20..-27, z -16..12, up to 5.5 m | Hides the seal cove from the lake, the ring and the routes. |
| Seal cove / temple | seal set in the rim bank at (-36.4, -5), facing east; west bluff (-25,-4) h 6 and two NW knolls screen it | A carved surround (the temple) with the seal disc; reached only by the reveal spur round the bluff's south end. |
| North door | (0, 45) | Mirror of the south gate. |
| Rim | grassy slope to 4.5 m, then steep (no legal foot outside the bowl) | Lone pines, boulders, far atlas. Sky bowl (superellipse, centre fan, door gaps 3 x 4 m). |

## Sightlines

- South door: lake + ring + slope; the bluff on the left, the east meadow on the right.
- The seal cove is hidden: `SanctuaryStagEvidence.TempleSweep` raycasts the targets on the seal surround from every 1 m
  station of the main route and spurs (1.6 m eye and 3.2 m camera eye) and both doors: all 0. The reveal spur sees it.

## Puzzle (room controls, no new network path)

- Three uprights (A west, B centre, C east of the ring's south arc) each carry a rotating carved stone drum with three
  inlaid faces at 0/120/240 deg: **sun** (gold disc with 8 rays), **moon** (pale-blue crescent opening sideways), **star**
  (rose four-point star). Shape and colour differ for every face, and every shape is symmetric about a horizontal axis,
  so a vertical mirror (the reflection) shows the same shape.
- The face that points at the lake is the drum's setting. E turns it one step (0.9 s ease-out, about 70 % at 0.4 s).
- **The clue:** a reflection-only copy of the ring (mirrored meshes under the water plane, drawn only where the lake
  surface is visible through a stencil mask, unlit, softly faded) shows each drum turned to its TARGET face. The real
  drums start on sun/sun/sun; targets A moon, B star, C moon. A player has to look at the water to read them.
- Server: LevelSession room controls 0..2 + `IRoomControlHost.ServerInteract` (reach 2.5 m). When a turn leaves all three
  on target, `ServerResolveRoomAction` once on the reward TempleRoomAction; its `onAuthoritativeResolve` is the hook.
- Reveal: the seal's inlay rings light over 2.2 s (ease, emission capped, no flash), then the disc rolls aside into the
  bank over 2.6 s, showing the cache (a pale crystal on a plinth, niche light fading in). The three drum inlays glow
  softly once solved (3 s). Late join snaps everything; a wrong state does nothing.

## Light plan (`ownsRoomLights` true)

- Baked sun in the atlas + ground paint; renderers on Light Layer 4, shadows off.
- Ambient trilight (cool): sky (.72,.80,.90), equator (.70,.76,.72), ground (.34,.38,.30). Fog exp2 (.80,.87,.93) at .008.
- Real lights: the niche light (faded in by the reveal), the player fill (Default layer). All shadows off, inside the footprint.

## Budgets

| budget | limit |
|---|---|
| SetPass | <= 100 |
| Triangles | <= 600k |
| Draws | <= 250 |
| Frame-to-frame luma jump | < 20/255 |
| Fades | >= 0.4 s (drum 0.9, glow 2.2, roll 2.6, solved 3) |
