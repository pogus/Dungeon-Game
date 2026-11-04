# Scene audit for Astra (read-only, measured 2026-11-03 ~20:50-21:00)
Measured in the open editor (Lobby_scene, already dirty from earlier work, NOT saved by me). Method: CPU ray vs. real mesh
triangles of every active MeshRenderer above y=20 (4844 renderers), so gaps are against visible surfaces, not colliders.
Files in this folder: `audit.csv` (318 props, one row each, with flag), `audit_houses.csv` (27 houses, full window/door data),
`raw_lanterns.csv` (40 lamps), `raw_prims.txt` (all primitive-mesh groups), `raw_pavilions.txt` (path pieces + pavilions),
`raw_forecourt.txt` (stacked-surface scan), `raw_props.csv` (unflagged). Positions are world metres; y is up; house front = local -Z.

## 1. Houses (27 prefab instances under VALLEY_Reclaimed/Buildings/<slot>/House_N_*)
Window test: ray from 1 m outside each SM_Window, inward. Door test: ray at floor+1 m through the doorway centre along +Z.
| House | type | pos (x,y,z) yaw | door | interior visible | windows | LIFE inside | LIFE outside |
|---|---|---|---|---|---|---|---|
| 7 | ForestCottage_Shingle | 120.4,60.1,235.2 y348 | SM_Door leaf OPEN | yes, ray reaches back wall 5.3 m | 1 (+X wall) solid SM_Wall 0.08 m behind | table, 2 bottles, chair, basket, lantern | firewood, pot+flowers |
| 8 | ForestCottage | 134.9,60.1,217.4 y116 | OPEN | yes | 1, solid behind | same 6-item set | firewood, pot |
| 9 | ElvenTreeHouse | 119.4,60.1,207.4 y192 | no door mesh | opening (ray to back wall) | no SM_Window | reading table, chair, daybed, hanging decor (Accessible_Interior) | firewood, pot, lantern on crate |
| 10 | ForestCottage_Thatch | 106.2,60.1,217.4 y252 | OPEN | yes | 1, solid | 6-item set | firewood, pot |
| 11 | ForestCottage | 107.9,60.1,234.8 y308 | OPEN | yes | 1, solid | 6-item set | firewood, pot |
| 12 | ForestCottage | 48.6,60.0,364.6 y35 | OPEN | yes | 1, solid | 6-item set | firewood, pot |
| 13 | RiverStiltHome_Bamboo | 33.8,60.0,370.2 y27 | no door mesh | opening | none | basket, tackle, daybed | net-mending spot at 22.8,349 (creel, crate, bench, rope, lantern on crate) |
| 14 | ForestCottage_Thatch | 187.4,60.2,340.1 y59 | OPEN | yes | 1, solid | 6-item set | firewood, pot |
| 15 | RiverStiltHome_Bamboo | 187.7,60.5,328.2 y113 | no door mesh | opening | none | basket, tackle, daybed | crate + doorstep lantern + pot (189.5,332.6) |
| 16 | ForestCottage_Shingle | 137.9,60.1,243.0 y270 | OPEN | yes | 1, solid | 5-item set | firewood, pot, lantern |
| 17 | RiverStiltHome_Thatch | 153.7,60.1,237.3 y83 | no door mesh | opening | none | basket, tackle, daybed | net-mending spot at 161.4,243.6 |
| 18 | HerbalistHut_Clay | 140.5,61.0,319.2 y223 | OPEN | yes (shelves first at 4.7 m) | 1, solid | herb table, 2 bottles, chair, shelves, lantern | 2 pots, gathered herbs |
| 19 | ForestCottage | 169.5,60.1,243.9 y331 | OPEN | yes | 1, solid | 6-item set | firewood, pot |
| 20 | ForestCottage_Thatch | 155.7,60.1,221.8 y159 | OPEN | yes | 1, solid | 6-item set | firewood, pot |
| 21 | ForestCottage_Thatch | 165.5,60.1,227.5 y158 | OPEN | yes | 1, solid | doorstep lantern only | crate, pot |
| 22 | ForestCottage_Shingle | 73.5,60.0,340.7 y170 | OPEN | yes | 1, solid | 5-item set | firewood, pot, lantern |
| 23 | VillageWorkshop_Thatch | 67.6,60.0,355.0 y353 | no door mesh | opening | none | lantern, interior workbench, sorted parts | workbench, spade, timber stack, offcuts crate (74.5,355.8) |
| 24 | ForestCottage_Thatch | 127.0,63.3,314.7 y177 | OPEN | yes | 1, solid | 5-item set | firewood, pot, lantern |
| 25 | HerbalistHut | 113.3,63.4,316.7 y185 | OPEN | yes | 1, solid | EMPTY | delivery box, tincture, pot |
| 26 | ForestCottage_Shingle | 94.3,60.5,318.3 y189 | OPEN | yes | 1, solid | 5-item set | firewood, pot, lantern |
| 27 | ForestCottage_Shingle | 80.5,60.0,320.8 y193 | OPEN | yes | 1, solid | EMPTY | nothing |
| 28 | HerbalistHut_Thatch | 65.7,60.0,327.9 y202 | OPEN | yes | 1, solid | EMPTY | delivery box, tincture, pot |
| 29 | ForestCottage_Thatch | 83.9,60.0,336.0 y15 | OPEN | yes | 1, solid | doorstep lantern only | crate, pot |
| 30 | ForestCottage_Shingle | 44.3,60.0,346.6 y210 | OPEN | yes | 1, solid | doorstep lantern only | crate, pot |
| 31 | AncientStoneDwelling | 34.1,60.0,351.3 y209 | OPEN | yes | 1, vine + ST_Env_Block 0.09 m behind | EMPTY | crate, doorstep lantern, pot |
| 32 | ForestCottage | 159.4,58.6,332.2 y333 | OPEN | yes | 1, solid | doorstep lantern only | crate, pot |
| 33 | ElvenTreeHouse | 196.0,60.2,232.0 y123 | no door mesh | opening | none | reading table, chair, daybed (FLOAT 1.28 m, see 2) | firewood, pot, lantern on crate, hanging decor |
Window facts: all 21 SM_Window houses have exactly ONE window, on the local +X side wall at about local (wall+0.2, floor+1.75, 0.2);
in every case a solid SM_Wall (ST_Env_Block for House_31) sits 0.08-0.09 m behind it. No house has a real window opening today.
"6-item set" = Supper_table + Water_bottle + Stoppered_bottle + Chair + Household_storage + Steady_lantern (the shot-18 clone).
Only 3 distinct interior sets exist: cottage set (14 houses), herbalist set (House_18), stilt set (13/15/17), tree set (9/33), workshop (23).

## 2. Props (LIFE_Astra 208 items, PROPS_Astra 18, MARKET_Astra 92) -> audit.csv
Flags: ok 203, STACKED 70 (rests on a sibling in its own vignette), FLOATING 23, SUNK 16, OVERHANG 6.
FLOATING (gap > 0.15 m under the item centre, nothing of its own group below):
- 13 yard "Steady_lantern" under door canopies (Houses 7,8,10,11,12,14,16,18,19,20,22,24,26 + workshop 23): bottom 1.54-2.22 m above ground,
  0.14 m below SM_Canopy (0.36 m for House 23). No hook or chain: they hover under the canopy (see section 4).
- House_33 Accessible_Interior: Compact_reading_table, Reading_chair, Daybed float 1.28 m above SM_Floor; Hanging_decor 2.88 m above floor, 0.28 m under roof.
- House_9 Accessible_Interior Hanging_decor: 1.62 m above floor, 1.54 m below roof (nothing holds it).
- Fishing_spot_dock_extension/Timber_working_deck (171.9,55.2,303.5): 0.64 m above RiverSurface (on 4 Grounded_dock_pile posts; check visually). Dock_lantern on it: 0.32 m above the deck = floating.
- House_13 Steady_lantern 0.16 m above ground (its crate stand is beside, not under it).
- MARKET_Astra/Seating/Timber_bench at (98.4,361.8): 1.16 m above circle_brick under its centre (other bench at 107.6,336.2 is fine).
- MARKET_Astra/circle_brick: 0.40 m above terrain at the centre ray (sits on Curved_Ashlar_Foundation ring; not a visible float).
SUNK/overlaps worth a look: Doorstep_lantern of Houses 21,29,30,32 has its top 0.49 m inside SM_Canopy; Quest_Pavilion/Approach_Steps 0.35 m into Junction13;
MARKET Entrance_90 Tread_1 0.33 m into Forecourt_Polish2 paving; Entrance_180 Grounded_Approach_180 0.33 m into GroundPaint. Lantern-on-crate pairs
read as SUNK only because lantern and crate overlap (artifact). Stalls Herbalist/Provisions overhang the ring edge by up to 1.65 m at one corner.
Shot-22 vase: the herbalist door vases are prefab children (ST_Prop_Vase_03_Assembly at local -2.2/+2.2, -3.32) of House_18/25/28, not LIFE props; not in audit.csv.

## 3. Grey / primitive blocks still in the valley (mesh = Unity primitive or <=24 verts; * = material without texture)
Untextured grey (VB_RuinStone*/VB_TempleStone*, Unity Cube):
| group | centre | size | parts |
|---|---|---|---|
| VALLEY_Reclaimed/Ruins/ruin_33 | 65.7,61.3,392.0 | 4.8x2.7x5.7 | 6 |
| ruin_34 | 65.7,64.0,415.5 | 8.2x5.9x8.2 | 7 |
| ruin_35 | 12.3,61.4,409.5 | 7.4x3.4x7.4 | 5 |
| ruin_36 | 19.0,63.0,423.9 | 7.9x5.1x7.9 | 6 |
| ruin_37 | 58.5,66.5,444.1 | 7.3x3.1x7.3 | 6 |
| ruin_42 | 9.2,61.2,296.7 | 5.1x2.0x5.7 | 6 |
| ruin_46 | 115.0,62.6,425.0 | 8.7x5.8x8.7 | 7 |
| ruin_48 | 125.5,62.6,437.5 | 8.7x5.4x8.7 | 6 |
| ruin_50 | -7.9,60.9,375.5 | 9.0x3.5x9.0 | 7 |
| ruin_51 | -6.3,60.9,409.1 | 4.3x1.9x3.2 | 5 |
| ruin_53 | 38.0,63.9,446.0 | 8.9x5.9x8.9 | 7 |
| ruin_57 | 196.0,62.4,349.0 | 9.5x4.7x9.5 | 5 |
| ruin_59 | 118.0,60.7,252.0 | 7.4x3.1x7.4 | 6 |
| ruin_60 | 97.0,62.3,215.0 | 9.4x5.2x9.4 | 5 |
| ruin_61 | 182.9,62.1,212.0 | 9.3x4.7x9.3 | 5 |
| shrine_38 | 62.0,62.2,408.0 | 4.1x4.3x4.1 | 6 |
| shrine_39 | -1.0,61.6,394.0 | 3.8x3.2x3.8 | 5 |
| shrine_43 | -4.0,64.5,270.0 | 4.6x4.8x4.6 | 6 |
| shrine_49 | 120.2,63.1,396.5 | 4.6x4.2x4.6 | 6 |
| shrine_58 | 200.0,69.6,372.0 | 3.5x4.1x3.5 | 6 |
| VALLEY_Reclaimed/Landmarks (EastTerrace 181,61.6,361 + Overlook 190,62.1,354 + dock treads/posts) | 179.9,58.7,340.1 | 25x8x54 | 31 (VB_TempleStone*, VB_Timber*) |
| VALLEY_Reclaimed/Bridges/B1_timber | 151.0,56.3,291.0 | 6.2x9.7x56.4 | 27 (VB_Bridge*) |
| Bridges/B2_timber | 41.0,56.3,317.0 | 38.4x9.7x47.7 | 27 |
| Bridges/B3_rope | 185.0,60.2,288.5 | 1.9x2.6x57.3 | 11 (VB_Rope*) |
| RIVER_Astra (Jetty_V3 + 4 JettyPile_V3) | 169.0,54.4,307.6 | 2.4x1.8x12.4 | 5 (VB_Timber*) |
The grey wedge slab beside the temple wall in shots 14/15/21 is in the Landmarks group (EastTerrace/Overlook area, x 176-195, z 340-365).
Textured cubes (Hub stone materials, intentional): TEMPLE_Expedition/Forecourt_Polish2 (288 paving cubes), MARKET_Astra/Entrance_0/90/180/270 steps,
PLACEMENT_H/Extra_Steps (32), H_StoneSteps in 20 houses, PROPS_Astra/Quest_Pavilion (floor, steps, Zone_Quest board: D_Hub_Cloth* untextured),
HUB_KeepersCourt/Layout/Portal/ExpeditionPortal (27, keep). Lobby/FloorManager rooms (y<45) are outside the valley.

## 4. Hanging lanterns / lamps and what holds them (raw_lanterns.csv)
- 13 Steady_lantern under cottage door canopies (list in 2): gap above = 0.14 m to SM_Canopy, nothing between -> NO support.
- Doorstep_lantern Houses 21,29,30,32: top pushed into the canopy (touching only; no hook).
- Doorstep_lantern House 31 (27.4,351.6) and House 15 (189.5,332.6): stand on a crate (Household_storage), ok.
- Steady_lantern + Lantern_stand (crate) pairs: Houses 9 (127.5,204.0), 13 (21.9,350.7), 17 (161.7,241.8), 33 (202.1,238.3), Market_street_supper (80.9,363.0): lantern stands 0.16-0.18 m above the crate LOD3 mesh (visually resting).
- LIFE_Astra/Fishing_spot_dock_extension/Dock_lantern (172.8,55.8,304.2): 0.32 m above deck, nothing above -> FLOATING (shot 16 lamp).
- House_9 / House_33 Accessible_Interior/Hanging_decor (SM_LightSet_Baloon): 1.54 m / 0.28 m below roof, no cord -> NONE.
- MARKET stalls: Pottery/Lantern and Produce/Lantern hang 0.02 m under the stall roof (ok); Herbalist/Lantern and Provisions/Lantern have nothing above (99 m) and sit 0.72 m above the stall counter -> floating.
- PA_Bamboolamp_Set1 on stilt houses 13/15/17: on bamboo stick (ok).

## 5. Pavilion / quest board and path junctions (raw_pavilions.txt)
- Active: PROPS_Astra/Quest_Pavilion centre 176.4,62.9,339.8 (floor 8.4x7.6, roof SM_MiniPavilionRoof_1, steps to Junction13 at 176,338 @1.8 m).
  Nearest junctions: Junction13 1.8 m, Junction14 (169,56.7,316) 24.9 m, Junction2 (151,59.6,320) 32.2 m. Shot 21: the temple base wall is directly west of it (distance not measured).
- Old positions (all inactive): _Archive_Props/Pavilion_Quest 162.4,62.6,356.2; TEMPLE_Expedition/_Undo/Polish2_Pavilion_Quest_original 127,61.1,356;
  _Archive_H/Pavilion_Equipment 130.4,63.1,336.0; Pavilion_Social 82.0,62.7,370.4; Pavilion_Archive 36.0,62.7,370.6.
- Junctions (centre): J0 147,226 | J1 145,252 | J2 151,320 | J3 141,342 (forecourt) | J4 103,324 (market south) | J5 57,338 | J6 57,347 | J7 34,360 |
  J8 8,384 | J9 74,402 | J10 103,374 (market north) | J11 25,296 | J12 176,240 | J13 176,338 | J14 169,316 (dock stairs). Village/market-side
  candidates: J4, J5, J6, J10 (all flat, 4.6 m discs).

## 6. Temple forecourt objects (user_feedback/27.png)
- GREEN TILE FLOOR with black grid = `TEMPLE_Expedition/Forecourt_Polish2/Paving_RR_CC` (288 children). Each is a Unity **Cube** primitive,
  ~1.37 x 0.21-0.35 x 1.37 m, material `Hub_StoneRuin` (Assets/_Game/Art/Hub/Materials/Hub_StoneRuin.mat, shader Reliquary/Hub/Stone),
  rotated to the temple axis (yaw ~30.7). Group bounds centre 129.3,61.6,348.2, size 22.9x2.6x23.6. Tiles step with the slope, so their
  edges/outlines make the grid; terrain (`ground`, GroundPaint) cuts through between them.
- BEIGE SHEET = `VALLEY_Reclaimed/Paths/Forecourt-4 ... Forecourt4` (9 strips), generator meshes (no asset file), 24 x 2.1 m each,
  centred x=140, z=334..350, material `VB_Plaza` (Assets/_Game/Art/Hub/Valley/Materials/VB_Plaza.mat, URP Lit, no texture). They lie on/under
  `ground` (ground.fbx, Hub_Ground) and `VALLEY_Reclaimed/GroundPaint` (GroundPaint_River_V3.asset, Reliquary/GroundPaint) within 0.25 m, so
  terrain shards poke through. They also overlap `Paths/Junction3` (141,342), `E4_main`, `E5_road`, `E6_lane`, `E24_lane` (all VB_Path*, untextured).
- Overlap zone: paving x 120-138 vs. plaza strips x 128-152 -> both stacked over x 128-138, z 338-350 (the green shards in the beige).
- Also in the forecourt: MARKET_Astra/Entrance_90 (stairs+Grounded_Approach_90 at 121-125,349) sits on paving row 01; PROPS_Astra/shrine_54 (116,61.4,366).
- Rebuild note: Paths/Forecourt* and Junction3 belong to VALLEY_Reclaimed (generator output); archive, do not delete, or a rebuild restores them.
