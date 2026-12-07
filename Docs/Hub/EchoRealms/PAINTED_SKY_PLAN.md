# Beyond the Painted Sky: room plan (B8d)

Sixth Echo Realm. A temple door opens onto a high place above the clouds at golden dusk. Studio job `painted_sky`,
drafts `Assets/_Game/Rooms/StudioDrafts/PaintedSky/<ver>`, art `Assets/_Game/Art/Environment/EchoRealms/PaintedSky`,
tools `Assets/_Game/Scripts/Editor/EchoRealms/PaintedSky`. Room coords: x east, z north, y 0 at both sockets (z = +-45).
Room 90 x 90 m, height 36 m, placement envelope y -10.5 .. 36.3. Bake = room + (45, 0, 45).
Single source of layout truth: `Art/.../PaintedSky/Meshes/layout.json` (islands, bridges, anchors, marks), read by
`painted_sky_art.py` (Blender) and `PaintedSkyBuilder` (Unity).

**Creature rule (absolute).** No birds, dragons, sky whales, faces or figures, not in clouds, carvings, stars or rock
undersides. Constellation marks are pure geometry (triangle, diamond, ring of five). The theme is sky, light, architecture.

## Look brief (written before building)

| | hex | use |
|---|---|---|
| sky horizon / belt / mauve / violet / zenith | `#F4C67A` / `#E58C8F` / `#9A6A9E` / `#4B3A7A` / `#241D45` | wide soft horizontal bands, painted, static (looking north = away from the sun: the rose "belt" over violet) |
| sun glow (south-west, low) | `#FFD58A` | warm horizon glow behind the south door; key light direction |
| cloud sea lit / shade / deep | `#F6D9C0` / `#A88AB0` / `#6E5A8E` | billow tops peach on the sun side, lilac shade, violet gaps (depth) |
| stone lit / shade | `#E9D6B4` / `#6F6585` | pale warm stone in the low sun, violet-grey shade |
| grass lit / shade | `#B8B85A` / `#4E5A4E` | gold-green turf on the island tops |
| accent gold / lens | `#F0B860` / `#FFF1C8` | anchor trims, aperture lens, beams, temple outline |
| marks | `#FFF4DA` | constellation marks: cream lines + soft star discs on the violet band (reads in grayscale) |

- **Focal point from the south door:** straight ahead along a wide arched stone bridge, the central island with a stepped
  round dais (the Heart). Behind it, the far north door island; above it in the north sky the three faint constellation
  marks and (after the solve) the glowing temple outline. Left and right, the tall anchor frames A (west) and B (east)
  frame the view; anchor C stands on the north-west island.
- **Big shapes:** 1. sky bands (horizontal); 2. cloud sea (horizontal, soft billows, gaps of violet depth); 3. islands
  (pale flat tops + dark tapering undersides); 4. anchors (tall verticals, 8 m); 5. bridges (long horizontals with arches).
- **Depth layers (value steps):** near = south landing stone, parapets, turf (warm mid); mid = hero bridge + central island +
  anchors A/B (lit warm faces vs violet shade); far = islands C/N/cache + far floating islands (hazed toward the mauve
  horizon); sky = bands + planet + marks.
- **Key light:** low golden sun from the south-west. Towards-light (Unity) = (-0.55, 0.42, -0.72) normalised, Blender
  (-0.55, -0.72, 0.42). Baked per face into the gradient atlas (u = light): south/west faces warm gold, north/east faces
  violet. No real sun (ownsRoomLights); ambient trilight warm sky / rose equator / violet ground.
- **Ground:** gold-green turf with pale worn stone paths and flagged plazas; cloud-floor paint (peach/lilac billows).
- **Must NOT happen:** greybox or C# box stacks for natural shapes; a uniform far band; flicker (stars and clouds static);
  thin parts < 6 cm (outline scribbles); any creature silhouette in clouds, rocks or marks.

## Layout (90 x 90 m)

| element | centre (x,z) | radii | notes |
|---|---|---|---|
| South landing S | (0,-37.5) | 8.5 x 7.5 | door S at z -45, gate masonry |
| Central island H | (0,-1.5) | 13.5 x 12 | the Heart dais (y +0.9, ramps), centre node above it |
| Anchor island A | (-31,-6) | 7.5 x 7 | anchor A, sigil RING |
| Anchor island B | (31,1) | 7.5 x 7 | anchor B, sigil TRIANGLE |
| Mid islet M | (0,19.5) | 5 x 4.2 | junction to C and (after the solve) the cache bridge |
| Anchor island C | (-25,22) | 6.5 x 6 | anchor C, sigil DIAMOND |
| North landing N | (0,37.5) | 8.5 x 7.5 | door N |
| Cache island K | (26,24) | 6 x 5.5 | rock mound with an east-facing alcove = the hidden temple seal + cache crystal |

Island tops are baked terrain at y 0 (flat + small noise); edges drop to the cloud floor at y -9 (painted cloud). Blender
skirts (eroded, moss drapes, roots) cover the edges down below the cloud billows. Bridges = Blender decks with colliders
(declared Studio features): SH hero arch bridge, HA bridge, HB stepping-slab causeway, HM and MN bridges, MC bridge,
MK hidden bridge (rests 12 m down, rises on the solve). Low parapets on every bridge.

Falls: the game only has LevelDirector's 40 m kill depth (back to the start room). The room adds `PaintedSkyFallCatch`:
on each machine its own player (owner; offline the only player) below y -3.5 inside the footprint fades the camera to cloud
colour over 0.5 s, teleports to the route knot nearest the last grounded spot, snaps the camera, fades back over 0.8 s.

## Puzzle (room controls, no new network path)

- Three anchors (room controls 0..2). Each frame holds an aperture ring on a vertical axle; E (at the plinth capstan) turns
  it to the next of 3 stops (0 -> 1 -> 2 -> 0, 1.1 s ease-out, visibly moving at 0.4 s). Each stop aims the ring at one sky
  mark; the plinth's dial carries the 3 shapes cut as notches at the stops, the pointer shows the current one; the plinth
  front carries the anchor's own sigil (its target shape). Shape + direction, never colour alone.
- **Clue:** three faint constellation marks on the north sky (triangle NW, diamond N, ring of five NE). An anchor aimed at
  its matching mark: a soft beam (1.2 m wide, fades in over 1.5 s) joins the mark to the lens and the lens to the centre
  node above the Heart. C starts aligned (teaches what "right" looks like); A needs 2 turns, B 1.
- **All three aligned:** server resolves once (`ServerResolveRoomAction`). 0-5 s: a rising beam from the centre node to the
  outline base, then the temple outline traces itself in the north sky (base, columns, pediment, apex at the diamond), slow,
  no flash. 4-9 s: the hidden bridge rises from the clouds to the cache island. 6-9 s: the alcove seal lifts, the cache
  crystal and its light fade in. Wrong states: nothing (beams only for matched anchors). Late join: snap.

## Light plan (`ownsRoomLights` true)

Baked low SW sun in the atlas + ground paint; renderers on Light Layer 4, shadows off. Ambient trilight: sky (.80,.66,.70),
equator (.72,.56,.56), ground (.38,.32,.46). Fog exp2 mauve (.78,.62,.66) .006. Real lights: cache light (revealed) + player
fill. Beams/outline/marks are unlit additive geometry (Shirel/Echo/PaintedSkyLine).

## Shot list (960 px, same poses every version)

door_S, door_N, hero (bridge from the south landing), sky_clue (marks from the Heart) + grayscale, anchor_A/B/C (each
state), outline (drawing), bridge_rise, solved, cache, clouds_W, clouds_E.

## Budgets

SetPass <= 100, draws <= 250, tris <= 600k; frame-to-frame luma < 20/255; fades >= 0.4 s.
