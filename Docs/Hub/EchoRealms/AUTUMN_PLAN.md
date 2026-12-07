# Eternal Autumn: room plan (B8a)

Third Echo Realm. An ordinary temple door opens onto an endless autumn valley at golden hour. The Studio job is
`eternal_autumn`, the drafts are in `Assets/_Game/Rooms/StudioDrafts/EternalAutumn/<ver>`, the art is in
`Assets/_Game/Art/Environment/EchoRealms/EternalAutumn`, and the tools are in `Assets/_Game/Scripts/Editor/EchoRealms/Autumn`.
Autumn coordinates are room-local: x is east, z is north, and the doors are at z = +-35.

## Layout (85 x 70 m, height 25 m)

| element | where | notes |
|---|---|---|
| South door / gate | (0, -35) | Stacked gate stones to 12 m plus a stone arch at z -29.2. The first view is the whole valley. |
| Main route | (0,-33.5) (-2,-24) (-5,-17) (-6,-9) (-4,-2) (0,4) (3,10) (4,17) (2,24) (0,33.5) | A 2 m band, grade at most 25 %, a gentle S curve through the trees. |
| Pond | centre (13,-3), 8 x 5.5 m, water at -0.55 m | Uses the water contract (Water_00). It is wadeable, at most 0.36 m deep, with shore exits at (6.9,-3) and (6.9,-4.1). It reflects the sky through a custom probe. |
| Brazier A | (-14.6,-12.1) at the end of spur A | Seen first, framed by copper trees. |
| Brazier B | (5.4,-13.8) at the end of spur B | Across the route from A. |
| Brazier C | (13,18.8) at the end of spur C | North of the pond. |
| Glyph stele | (-5.5,4.4), faces north to the end of the stele spur (-5.5,6.9) | Has to be read: three rows of studs, a bar and a glyph. |
| Ruin / temple | ashlar front x -34.6..-27.4, z 13, facing +Z, in a cleft behind two terrain shoulders | Reached only by the reveal spur: (3,10) (-4,14) (-12,18) (-20,21) (-26,20.5) (-29.2,17.6). |
| North door / gate | (0, 35) | A mirror of the south gate. |
| Rim | wooded slope 4.2 m, then a 74:1 wall up to 20.9 m (no flat plateau, so no legal foot outside the bowl) | Rim trees use the hazed AtlasFar material. A smooth, watertight sky bowl (superellipse n=5, 41.95 x 34.45 m, inside the shell walls' inner faces) runs from -1.5 m to a 24.75 m cap with a doorway gap of 3 x 4 m at each door. North screen knolls (3.2 m and 4.6 m) hide the temple from the north route. |

## Sightlines

- From the south door: the valley, the pond and the low sun over the west rim. The braziers' flames are visible from
  the route, which pulls the player off it.
- The temple is hidden. Two terrain shoulders cover the cleft, and two north knolls cover it from the north route
  (v06 to v07). `EternalAutumnEvidence.TempleSweep` raycasts 112 targets on the ashlar face from every 1 m station on
  the main route and the spurs (at 1.6 m eye height and at the 3.2 m camera height) and from both doors. All of them
  must be 0. The reveal spur must see the face.
- Reveal: the cache slab in the temple niche sinks 1.75 m over 2.4 s (ease-out). The relic leaf, the rune over the
  niche and the niche light fade in over 1.6 s, and the brazier flames warm over 3 s.

## Puzzle

There are three braziers. Each has a bronze shutter drum with three glyph panels (leaf, sun, wave) at 0/120/240 deg.
E turns the drum one step forward (0.9 s ease-out, about 70 % done at 0.4 s, with a soft grind). The glyph stele shows
the targets: one stud is brazier A, which needs the sun; two studs are B, which needs the wave; three studs are C,
which needs the leaf. Each brazier carries the matching studs on its pedestal.
The server is authoritative through LevelSession room controls 0..2, the same path as the Grotto. When a turn leaves
all three on target, the server calls `ServerResolveRoomAction` once on the reward TempleRoomAction, which nobody can
press. Its `onAuthoritativeResolve` is the reward hook. A player who joins late has every visual snapped (no turn,
fade or sound). Everything is built in `EternalAutumnBuilder.PostBuild`, so a rebuild keeps it.

## Light plan (owns its lights: `ownsRoomLights` true)

- The low sun is baked, not lit. Every model is URP Lit and carries a per-face sun exposure in UV.x into a 16-row
  gradient atlas, which is both BaseMap and EmissionMap. Lit faces glow warm and shadowed faces go plum. The models are
  placed at yaw 0.
  - Sun towards = Unity (-0.85, 0.30, -0.25), low in the west-south-west.
  - The FBX export maps Blender normals (x,y,z) to Unity (x,z,y), so the Blender sun is (-0.85,-0.25,0.30).
- The ground paint carries the long tree shadows, which fall east-north-east.
- Ambient trilight is warm through the EchoRealmProfile: sky (.98,.76,.62), equator (.94,.64,.44), ground (.44,.28,.22).
- Haze is exponential-squared fog (.97,.72,.52) at density .011.
- The sky is the existing `Shirel/Echo/Grove Sky` shader with golden-hour parameters, on one smooth superellipse bowl (PostBuild BuildSkyBowl, self-checks 'stray open edges 0'),
  with a camera sky behind it.
- Real lights:
  - 3 brazier fire lights, point, about 6 m after the clamp, steady, with no flicker;
  - the niche light, faded in by the reveal;
  - the player fill, on the Default layer.
  - All have shadows off. The masks are Default plus Light Layer 4, and every room renderer is on Light Layer 4, so the
    Lobby sun never reaches the room.
- Falling leaves: 2 particle layers.
  - The valley layer is a 66 x 54 m box at a rate of 9.
  - The route layer is 18 x 58 m at a rate of 4.
  - Leaves fall at 0.34-0.46 m/s and spin at most 35 deg/s.
  - Alpha fades in and out over each leaf's life, and leaves fade near the camera between 1.2 and 3.5 m.
  - Fixed seeds, prewarmed. Nothing flashes.

## Budgets

| budget | limit | how it is checked |
|---|---|---|
| SetPass | <= 100 | ForgottenGrovePlayCost at the hero pose |
| Triangles | <= 600k | same |
| Draws | <= 250 | same |
| Lights | 5 real | PostBuild log |
| Frame-to-frame luma jump | < 20/255 | walk films (walk-sn, walk-ns) |
| Fades | >= 0.4 s | code: drum 0.9 s, dim 1.2 s, slab 2.4 s, glow 1.6 s, solved 3 s |
