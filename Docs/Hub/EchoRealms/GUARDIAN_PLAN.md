# The Sleeping Guardian: room plan (B8c)

Fifth Echo Realm. A temple door opens onto an overgrown runoff ruin in a damp green gorge after rain. Studio job
`sleeping_guardian`, drafts in `Assets/_Game/Rooms/StudioDrafts/SleepingGuardian/<ver>`, art in
`Assets/_Game/Art/Environment/EchoRealms/SleepingGuardian`, tools in `Assets/_Game/Scripts/Editor/EchoRealms/Guardian`.
Room coordinates: x east, z north, y = 0 at both sockets, doors at z = +-35. Room 60 x 70 m, height 30 m. Bake = room + (30, 0, 35).

**Creature rule (absolute).** The "sleeping guardian" is the dormant temple MACHINE (a sluice regulator with counterweights).
No guardian, giant, statue, face, body, sleeping figure or creature silhouette anywhere: not in carvings, rock shapes,
gate towers or the counterweights (plain blocks and drums, no "head + shoulders" stacks, no paired round holes).

## Look brief (written before building)

| | value | use |
|---|---|---|
| shadow / wet stone | `#2E3B36` / `#3A4440` | deep green-grey in the gorge shade, wet stone at the foot of walls |
| stone lit | `#B4B59E` | pale grey-green ashlar where the overhead light falls |
| moss dark / lit | `#3F5A30` / `#86A85A` | cushions on ledges, tops of walls, channel rims |
| ivy | `#5E8A3C` | big leaf cards (0.35 m) on broken walls |
| water | `#7FA9A4`, foam `#E4EEEA` | thin waterfall, header pool, the flowing channels after the solve |
| mineral stain | crust `#DCD8C2`, tide band `#2A302C` | the clue: pale crust over a dark tide band (reads in grayscale) |
| accent | bronze fittings `#A0643A`, lichen `#C9C06A` | gate bands, lever pivots; small warm points in a cool room |
| sky slot | `#C9D6D4` overcast after rain, shafts `#F2E6C4` | a narrow bright strip between the cliff tops |

- **Focal point from the south door:** straight ahead and slightly below, the regulator gate at the north end of the dry
  basin: two 9 m stone towers, a 6 x 5 m sluice gate slab with bronze bands, a stone beam with two hanging counterweights.
  A soft light shaft falls onto the gate face. Behind it, high on the far (north-west) cliff, the thin white waterfall.
- **Big shapes:** 1. the gorge walls (vertical, layered, moss ledges) on both sides and the far north cliff; 2. the regulator
  (vertical towers + horizontal beam); 3. the sunken basin (dark rectangle, pale stain lines); 4. the waterfall (thin bright
  vertical line); 5. broken ivy walls on the terraces.
- **Depth layers (value steps):** near = mossy terrace stones and ivy walls beside the door path (darkest greens);
  mid = basin + regulator (lit pale stone against shaded cliffs); far = north cliff with the waterfall, hazed by the far
  atlas toward the green-grey fog colour; top = the bright overcast sky slot.
- **Key light:** overhead after rain, from high south-east: towards-light (Unity) = (0.30, 0.85, -0.43). Baked per face into
  the gradient atlas: tops and south/east faces lit, west-facing (east cliff) faces in cool shade; the west cliff's
  east-facing face catches light, so the two gorge walls differ in value. Ground paint carries soft shade under cliffs.
  2-3 additive light-shaft planes with camera fading (off the route bands).
- **Ground:** wet green-grey ground paint: moss mats, dark wet gravel at wall feet, pale worn paving on the terraces,
  puddle-dark in the basin. Moss cushions in beds near viewpoints only; colour patches carried by paint.
- **What must NOT happen:** a uniform far band (cliffs need ledges, strata breaks and moss shelves), flat-lit faces turned
  away from the key, big plain surfaces near the camera, thin parts (< 6 cm) that turn into outline scribbles, any
  creature-like silhouette in the machine or rocks.

## Layout (60 x 70 m, height 30 m)

| element | where | notes |
|---|---|---|
| South door | (0, -35) | Gate wall + broken ivy walls framing the view. First view: slope down into the basin, regulator, waterfall. |
| Main route | (0,-33.5) (0,-27) (4,-19) (10,-12) (12,-3) (12,7) (10,15) (5,22) (1,28) (0,33.5) | East terrace past the basin, then north to the door. |
| Basin | floor y -1.5, x -8..8, z -7..7 | Walls W/N/E (Blender), open south apron sloping up to y 0 at z -14. |
| Regulator gate | towers at x +-4.2, z 8.5; slab between | Gate slab 6 x 5 m lifts 4.2 m on solve; counterweights drop. |
| Header trough + pool | pool (-9, 23) level -0.35; trough pool -> gate | Waterfall from the NW cliff (y ~22) into the pool. Studio water = the pool. |
| Channels A/B/C | culverts from the basin W wall at z -4 / 0 / +4, open troughs x -14..-22 | Each with a counterweight lever on its north bank at x -14. |
| Clue wall | basin west wall, above each channel mouth | Carved gauge (triangle up / disc / triangle down) and a pale-crust + dark tide-band stain at one mark. |
| Lever path | (-2,-20) (-8,-14) (-11.5,-8) (-11.5,8) | Over the covered culverts; levers 1.6 m north of each channel. |
| Basin spur | (4,-19) (1,-12) (0,-6) (-3,0) | Reading spot on the basin floor facing the west wall. |
| West buttress | ridge centre (-18,-17), rx 3.5 rz 8, h 6 | Hides the old waterfall niche. |
| Old waterfall / temple | niche in the W cliff at (-26,-19), facing +X; dry spill lip above | Carved surround + stone shutter (the hidden temple) + cache crystal. |
| Reveal spur | (0,-27) (-8,-29) (-16,-30) (-21,-27) (-23,-21) | Round the buttress's south end. |
| North door | (0, 35) | Between the north cliffs. |
| Gorge rim | cliffs |x| > 20 rising steeply to ~22 m, north cliff z > 28 except the door corridor | Blender cliff pieces on the faces. |

## Puzzle (room controls, no new network path)

- Three counterweight levers A/B/C (room controls 0..2), each with three notched positions: 0 = low (triangle down),
  1 = middle (disc), 2 = high (triangle up), cut as notches in a stone quadrant and carved beside each notch. Shape + angle,
  never colour alone. Start: all low (0).
- Clue: the basin west wall carries a gauge (the same three marks) above each channel mouth and a dry stain at one mark:
  A high, B middle, C low -> targets 2 / 1 / 0. C starts correct, so a solve needs A x2 and B x1.
- E moves a lever one notch (0->1->2->0), beam swings over 0.9 s ease-out (70 % at 0.4 s), soft stone thud.
- All three right: server resolves once (`ServerResolveRoomAction`), the gate slab lifts over 5 s (ease-in-out), the
  counterweights drop, water planes in the header trough, basin pool and channels rise over 4-6 s (slow, no flash), the
  shutter in the old-waterfall niche rises over 3 s from 2 s, cache crystal + niche light fade in. Wrong states: nothing.
- Late join inside 1 s of the room becoming ready snaps every visual.

## Light plan (`ownsRoomLights` true)

- Baked overhead light in the atlas + ground paint; renderers on Light Layer 4, shadows off.
- Ambient trilight (cool green): sky (.66,.74,.72), equator (.48,.55,.50), ground (.24,.28,.22). Fog exp2 (.62,.70,.66) .010.
- Real lights: niche light (revealed), the player fill. Light shafts = additive unlit planes with camera fading.

## Shot list (960 px, same poses every version)

door_S, door_N, hero (gate from the south apron), basin_clue (from the basin floor at the west wall) + grayscale,
levers (lever path), lever_A/B/C (each state), gate_lift, water_flow, solved, cache (niche), gorge_E, gorge_W, waterfall.

## Budgets

| budget | limit |
|---|---|
| SetPass / Draws / Tris | <= 100 / <= 250 / <= 600k |
| Frame-to-frame luma jump | < 20/255 |
| Fades | >= 0.4 s (lever 0.9, gate 5, water 5, shutter 3, glow 2.2) |
