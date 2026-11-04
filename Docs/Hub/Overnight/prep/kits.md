# Asset kits per scene type (shortlist, checked against the D:/GameAssets cards 2026-11-03)
Pick from here; no searching needed. Sizes are W x H x D in metres from the cards. "IN PROJECT" = already imported, use directly.
Everything else: `py -X utf8 C:/Users/pontu/Tools/extract_library_assets.py "<Pack>" _Game/Art/Hub/Kit/<Folder> "<name-regex>" ...`,
then AssetDatabase.Refresh and convert materials to URP Lit (_MainTex -> _BaseMap). Leartes (DM) and Hivemind (PI) prefabs live under
`HDRP/` folders: expect HDRP/Lit materials, convert them the same way (BaseColorMap -> _BaseMap). If the extractor is blocked, append
`Pack|Dest|regex` lines to Docs/Hub/Overnight/import_requests.txt.

## Source packs (style match, licence)
| key | pack name for the extractor | look | prefab folder inside the package | licence |
|---|---|---|---|---|
| SH | Fantasy Slavic Hut Environment Stylized House Medieval | the village houses themselves (BEFOUR) | IN PROJECT: Assets/_Game/Art/Hub/Kit/SlavicHut/FantasySlavicHut/Prefabs/ | Asset Store EULA |
| NV | Medieval Nordic Village Environment | same studio + texel style as SH: best match | Assets/BefourStudios/NordicVillage/Art/Prefabs/ | Asset Store EULA |
| FL | Fantasy landscape | hand-painted, low tris; subset IN PROJECT as MarketGoodsC | Assets/FantasyEnvironments/Environments/Town/Prefabs/ (in project: Assets/_Game/Art/Hub/Kit/MarketGoodsC/Environments/Town/Prefabs/) | Asset Store EULA |
| ST | Synty_SIMPLE_Temples | the temple/Mayan stone kit already used | Assets/SimpleTemple/Prefabs/{Environment,Props}/ (part IN PROJECT: Assets/_Game/Art/Hub/Kit/SyntyTemples/Prefabs/) | Synty licence (Humble bundle), game use OK |
| PA | PolyArt - Ancient Village Pack | bamboo / Balinese; part IN PROJECT | Assets/POLYART_Ancient Village/Prefabs/ (in project: Assets/_Game/Art/Hub/Kit/PolyArtVillage/Prefabs/) | Asset Store EULA |
| DM | Dark Medieval Village Environment Megapack Modular with Full Interiors | realistic PBR (Leartes), widest interior range | Assets/LeartesStudios/DarkMedieval/HDRP/Art/Prefabs/ | Asset Store EULA |
| SV | Stronghold Village | realistic, older (Daelonik) | Assets/_DLNK/Stronghold Village/[PREFABS]/... | Asset Store EULA |
| PI | Pirate Island Pirate Pirates Island Environment | realistic PBR (Hivemind) | Assets/Hivemind/PirateIsland/HDRP(Default)/Art/Prefabs/ | Asset Store EULA |
All are paid/licensed packs: keep them in the private repo only (rule in 00_CONTEXT). Prefer SH/NV/FL/ST/PA; use DM/SV/PI only for items marked so.
Heavy meshes to avoid in bulk: NV SM_Lantern01/02 (~20k tris each), NV SM_Ladder (28k), NV SM_BedSheet01 (12k), DM SM_DM_MeatRack (11k).

## Building blocks (one line each: asset | size | note)
Furniture: FL Furniture_bed 2.0x0.8x1.0 (MG in project) | NV SM_Bed 2.3x0.7x1.1 + SM_BedSheet02 1.1x0.0x1.5 | DM SM_Bed_104 1.5x1.2x2.3 |
FL Furniture_table 1.5x0.9x2.9, Furniture_table_round 1.3x1.1x1.3, Furniture_table_small 1.5x0.9x1.3 (MG), Furniture_tablecloth(_small) |
NV SM_Table 2.4x0.9x1.0, SM_Bench 1.9x0.5x0.5 | FL Furniture_chair1 0.5x0.6x0.6 (stool-like), chair2 (MG), chair3 0.6x1.3x0.6, chair4 0.8x1.4x0.8 (armchair) |
DM SM_Stool_01_24 0.5x0.4x0.5 | FL Furniture_cupboard1 1.5x2.2x0.9, cupboard2 1.5x2.2x0.7 (MG), cupboard3 0.7x2.2x0.7 | NV SM_Shelf 1.4x1.8x0.4 |
DM SM_Shelf_4 0.8x0.2x0.3 (wall shelf) | DM SM_Chest_01_162 1.1x0.7x0.7 | SV Carpet01 2.7x2.7, Carpet02 1.1x1.5, Carpet05 2.1x3.5 (rugs) |
FL WoodenHouse_fireplace 2.2x8.1x1.6 (full chimney, outside wall) | DM SM_FIREPLACE2 1.2x1.4x0.8 (indoor hearth) | NV SM_PotStand 2.2x1.2x1.4 (cooking tripod + pot).
Table-top: FL Food_bread_1, Food_pie, Food_plate, Food_cup1-3, Food_fish 0.3x0.1x0.6, Food_apple/corn (MG), Food_bottle1/2 (MG) | NV SM_Bowl01/02,
SM_BeerMug01, SM_Carafe, SM_SmallCup, SM_Candle, SM_CandleStand 0.2x1.1x0.2 | FL Furniture_book1-3, Furniture_scrolls, Furniture_candlestick1, Furniture_elixir1-3 (QA: odd colours, check).
Storage: FL storage_barrel 1.0, storage_barrel_small 0.6x0.7, storage_barrel_fish 1.0, storage_jug 0.5x0.9, storage_jug_small, storage_basket 0.9x1.1 (MG),
storage_basket_small (MG), storage_bag_potato/beet/carrot(MG)/seeds | NV SM_WoodenCrate 0.6x0.5x0.5, SM_Barrel 0.7x1.0, SM_Sack01 1.0x0.3x0.6, SM_Sack03 0.4x0.8x0.6,
SM_Bucket 0.5, SM_WoodenTub 0.7x0.3x0.7 | SH SM_Box, SM_Barrel (in project) | DM SM_Basket_A_46 0.6, SM_Basket_B_80 0.5x0.3.
Tools: SH SM_Spade (in project) | NV SM_Axe 0.2x0.7, SM_GrindStone 1.4x1.2x1.0, SM_Anvil 0.6x0.8x0.5 (on stump), SM_WeaponsRack 1.5x1.2x1.0 (use as tool rack) |
DM SM_ChoppingLog_AA_41 0.3x0.4, SM_Grindstone_210 | SV AnvilTrunk 0.7.
Wood: SH SM_Logs 1.1x0.3x0.4, SM_Stump (in project) | NV SM_Log 0.4x0.4x1.1, SM_Plank01 0.3x2.0x0.1, SM_BurntLog01/02 | DM SM_BranchWoodLogs_AB2_39.
Posts/beams: NV SM_LogPillar01 0.4x2.2 (post), SM_LogPillar03 0.5x5.0, SM_Pillar01 0.2x2.2 (thin pole) | SH SM_Column01 0.5x3.8, SM_HangingColumn 0.7x1.2 (wall bracket), SM_ThickBeam (in prefabs).
Lights: MarketWoodC SM_LightSet_Baloon (in project, the current lantern) | PA PA_Bamboolamp_Set1 1.2x1.9 (standing, in project), PA_Bamboolamp_Set2 2.6x4.8 (tall, in project) |
NV SM_WallTorch 0.3x0.8 | DM SM_DM_StreetLamp_3 1.6x3.5x0.3 (post + arm + hanging lamp) | ST ST_Prop_Torch_01 0.3x1.7 (in project), ST_Prop_Brazier_01 1.3, ST_Prop_Brazier_02 1.0x2.1.

## Interiors: 6 layouts per house type (5-10 items each, keep a 1.2 m clear lane from the door at local (0,-z) to room centre)
Room sizes from the prefabs: ForestCottage floor ~6.6 x 6.0 (local x +-3.3, z +-3.0, door wall z=-2.9); Herbalist ~6.1 x 6.0 (door wall z=-2.4);
stilt/tree/workshop: use their Accessible_Interior floor (House_13/15/17/9/33/23). Place on SM_Floor top (floorY in audit_houses.csv). Mirror (scale x -1 on the
group, or swap left/right) and rotate 180 for variants. Window wall = local +X: keep tall furniture off it if the window gets opened.
Cottage (ForestCottage*, 14 houses):
1. Sleeper: FL Furniture_bed (back-left corner, head to back wall), SV Carpet02 beside bed, NV SM_WoodenCrate as night table + SM_Candle, FL Furniture_cupboard3 (back-right), FL storage_basket_small, FL Furniture_chair1.
2. Kitchen: DM SM_FIREPLACE2 (centre of left wall), NV SM_Bowl01 x2 + SM_Carafe on FL Furniture_table_small, FL Furniture_chair2 x2, FL storage_jug, storage_bag_potato, NV SM_Shelf (right wall) + SM_Bowl02.
3. Family: FL Furniture_table (along back wall) + Furniture_tablecloth, NV SM_Bench x2 both sides, FL Food_bread_1 + Food_pie + Food_cup1 x2, SV Carpet05 under table, FL Furniture_candlestick1.
4. Storage loft: FL storage_barrel x2 (corner), NV SM_Sack01 + SM_Sack03, NV SM_WoodenCrate x2 stacked, FL storage_basket, SH SM_Spade leaning on wall, FL storage_bag_seeds.
5. Reader: FL Furniture_chair4 (armchair) by SV Carpet01, FL Furniture_table_round + Furniture_book1/2 + Furniture_scrolls, NV SM_CandleStand, FL Furniture_cupboard1 (back wall), DM SM_Shelf_4 on wall + 2 books.
6. Weaver/craft: DM SM_Table4 (long, back wall), DM SM_Stool_01_24, NV SM_WoodenTub, DM SM_Basket_A_46 + SM_Basket_B_80, NV SM_Sack01, FL storage_jug_small, DM SM_Chest_01_162 at bed foot (if bed) or right wall.
Herbalist (House_18/25/28):
1. Drying room: DM SM_DM_MeatRack_01_2 as herb rack on back wall (heavy, 1 per scene) or NV SM_Shelf, FL Furniture_elixir1-3 on shelf, FL Furniture_table_small + Furniture_candlestick1, DM SM_Basket_B_80 x2 with FL Plant2/Flower3 tops.
2. Apothecary: FL Furniture_cupboard2 + cupboard3 side by side, FL Furniture_table_round + elixirs + NV SM_Bowl01, FL Furniture_chair3, FL storage_jug_small x2.
3. Brewer: NV SM_PotStand (cauldron tripod) centre-left, NV SM_WoodenTub, FL storage_barrel_small, NV SM_Bucket, NV SM_Shelf + SM_Carafe, SM_BeerMug01.
4. Healer: FL Furniture_bed (cot), SV Carpet02, FL Furniture_table_small + Furniture_book1 + candle, FL Furniture_chair1, DM SM_Chest_01_162.
5. Seed store: FL storage_bag_seeds/beet/carrot, DM SM_Basket_A_46 x2, NV SM_Sack03, FL Furniture_cupboard1, NV SM_WoodenCrate.
6. Scribe: DM SM_Table4 + FL Furniture_scrolls + Furniture_book2/3, FL Furniture_chair3, DM SM_Shelf_4 x2 on walls, NV SM_CandleStand.
Stilt hut (RiverStiltHome, 13/15/17):
1. Fisher's sleep: FL Furniture_bed, FL storage_barrel_fish, DM SM_Basket_A_46, NV SM_Rope01 coil on floor, FL Food_fish on a crate.
2. Net loft: NV SM_Rope02 x2, DM Ropes_SM_Rope2_2 hung between two posts, NV SM_WoodenCrate x2, PI SM_Oar_01 against wall.
3. Smokehouse: NV SM_PotStand, NV SM_BurntLog01 x3, FL Food_fish x3 on FL Furniture_table_small, FL storage_jug.
4. Mender: NV SM_Bench, DM SM_Stool_01_24, NV SM_Rope01, DM SM_Basket_B_80, FL storage_bag_seeds (as float sack).
5. Store: FL storage_barrel x2, NV SM_Sack01 x2, NV SM_WoodenTub, NV SM_Bucket.
6. Day room: SV Carpet01, FL Furniture_table_round, FL Furniture_chair1 x2, FL Food_plate + Food_cup1, PA PA_Bamboolamp_Set1.
Tree dwelling (ElvenTreeHouse 9/33):
1. Reader nook: FL Furniture_chair4, FL Furniture_table_round, Furniture_book1-3, NV SM_CandleStand, SV Carpet01.
2. Sleeper: FL Furniture_bed, NV SM_BedSheet02 (on bed), DM SM_Chest_01_162, FL storage_basket_small.
3. Star-gazer: FL Furniture_scrolls, ST ST_Prop_Gem_01 on ST_Prop_Plinth_01 (0.9x1.5), FL Furniture_chair3, FL Furniture_candlestick1.
4. Herb attic: NV SM_Shelf + FL Furniture_elixir1-3, DM SM_Basket_B_80 x2, FL Plant2 in pots.
5. Musician/crafter: DM SM_Table4, DM SM_Stool_01_24, NV SM_Bowl02, FL Furniture_cupboard3.
6. Guest: two FL Furniture_bed (head to opposite walls), SV Carpet05 between, FL storage_jug.
Workshop (VillageWorkshop 23):
1. Carpenter: NV SM_Table (workbench) + NV SM_Axe + SH SM_Spade, SH SM_Logs, NV SM_Plank01 x4 leaning, DM SM_ChoppingLog_AA_41.
2. Wheelwright: NV SM_CartWheels, SH SM_Cart (half-built), NV SM_GrindStone, NV SM_WoodenCrate.
3. Cooper: FL storage_barrel x3 (one on side), NV SM_WoodenTub, NV SM_Plank01, DM SM_Stool_01_24.
4. Tool store: NV SM_WeaponsRack (as tool rack), NV SM_Axe, SH SM_Spade, NV SM_Sack01, NV SM_WoodenCrate x2.
5. Grinder: NV SM_GrindStone centre, NV SM_Bucket, DM SM_Basket_A_46, NV SM_Bench.
6. Joiner: DM SM_Table4, FL Furniture_chair1 x2 (half-made), FL Furniture_cupboard3, NV SM_Plank01 x3.

## Outdoor scenes (assets | rough footprint | placement rule)
- Garden bed: NV SM_FenceShort 2.3x1.3 x4 as a 2.3 x 4.6 m rectangle beside a house's side wall (not in front of the door); inside: FL Rye, Sunflower, Plant1-5,
  FL storage_bag_seeds at the gate; SH SM_Spade standing in the bed or leaning on the fence; NV SM_Bucket. Bed edge >= 1 m from paths.
- Woodshed: SH SM_Logs stack x3-4 + NV SM_Log, DM SM_ChoppingLog_AA_41 with NV SM_Axe, SH SM_Stump; against a house side/back wall or under SH SM_Canopy on 2 NV SM_LogPillar01 posts. Footprint ~2.5 x 1.5.
- Washing line: two NV SM_LogPillar01 (2.2 m) 4-5 m apart + DM Ropes_SM_Rope2_2 (2.8 m, scale to span) or SV HangingClothes (5.3x2.4, line + cloth in one);
  alt SA_Prop_WashingLine_01 (Synty, 8.8 m, style outlier). Behind or beside a house, never across a path; NV SM_WoodenTub + FL storage_basket under it.
- Well with buckets: DM SM_Old_Well_4 1.4x2.1x1.2 (best size) or MeadowForest SM_Prop_Well_01 1.9x3.0 (Synty) or SV Well 4.8x4.3 (large, square plaza);
  + NV SM_Bucket x2 + DM SM_Wood_Bucket_01_20 + NV SM_WoodenTub. At a junction or small plaza (J5/J6/J10 are 4.6 m discs), 2 m clear ring around it.
- Campfire with seats: NV SM_FirePit 1.3x0.3x1.2 (+ NV SM_BurntLog01/02 inside) or DM SM_DarkMedieval_SET_01_SM_FIREPIT_5; 3-4 NV SM_Log or SH SM_Stump around at 1.8-2.2 m radius,
  one NV SM_Bench; NV SM_PotStand optional. In a clearing >= 6 m from houses and trees.
- Smithy yard: NV SM_Anvil (on stump) + SV AnvilTrunk, NV SM_GrindStone, NV SM_WoodenTub (quench), NV SM_WeaponsRack, NV SM_Barrel, NV SM_BurntLog pile; optional SV Forge00 4.6x6.2x6.3 as the forge building.
  Next to the workshop (House_23, 67.6,355.0) on its side, not in the street.
- Fishing dock gear: NV SM_Rope01/02 coils on deck, FL storage_barrel_fish, FL Food_fish on NV SM_WoodenCrate, PI SM_Oar_01 leaning on a post, PI SM_RopeDebris_01a,
  PA PA_GroundAssetset_boat1 8.2x1.6x6.5 (in project) moored beside the jetty, PI SM_JollyBoat_01 2.2x1.3x7.1 alt; drying net: DM Ropes + NV SM_LogPillar01 rack or
  PI SM_FenceRope_01 0.3x1.8x4.1 as net fence. Only ON the deck/jetty or on the bank within 3 m of it.
- Market lane: existing MarketWoodC stalls (in project) + DM SM_FoodStand_01_7 2.5x2.1x1.5, FL cart1 1.6x1.4x4.3 / cart3, FL storage_* and Food_* on counters,
  NV SM_Sack01/03 at stall feet, DM SM_Notice_Board_01_128 1.8x2.0 at the lane mouth. Stalls on both sides of a 3-4 m lane, fronts to the lane.
- Path-lantern posts: DM SM_DM_StreetLamp_3 (post+arm+lamp, 3.5 m) or NV SM_LogPillar01 + SH SM_HangingColumn bracket + SM_LightSet_Baloon hung from the bracket,
  or PA PA_Bamboolamp_Set1 (standing, 1.9 m). Every 10-14 m along main paths, 0.8 m off the path edge, alternate sides; none in open fields.
- Bridge / jetty dressing: NV SM_LogPillar01 posts at rail ends + SM_LightSet_Baloon on SH SM_HangingColumn, NV SM_Rope01 at bollards (NV SM_LogPillar01 cut short / SH SM_Stump),
  PI SM_PlankSet_02 5.0x3.2 / SM_Plank* for deck patches, ST ST_Env_Bridge_01 5x5 (stone, in project) or ST_Env_Bridge_Rope_01 10.3 m for small crossings.
- Temple forecourt (tribal paving): ST ST_Env_Floor_01-04 5x5 tiles (in project), ST_Env_FloorStep_01 8.2x1.3x8.2 (raised step platform, in project), ST_Env_Path_01 3.1x6.3,
  ST_Env_Gold_Edge_01 5.0x1.7x5.2 (rim), ST_Env_Pillar_01 1x5 (in project) + ST_Env_PillarCap_01, ST_Env_Pillar_03 2.5x1.5 (stub), ST_Prop_Brazier_01/02,
  ST_Prop_Plinth_01, ST_Prop_Statue_01 1.0x1.9, ST_Prop_Moss_01, ST_Prop_WallDeco_01; materials Hub_StoneCarved / Hub_StoneRuin / Hub_StoneLimestone / Hub_TealGlow
  (Assets/_Game/Art/Hub/Materials/). Align to temple yaw 30.7; braziers/pillars flank the stair foot in pairs.
- Window fix options (all 21 windows sit on solid SM_Wall today):
  A. Swap the side wall for SH SM_WallWindow01/02/03 or SM_WallSideWindow (in project, same kit as SM_Wall; 6.0x4.0x0.3) and put SM_Window into its opening; verify the
     opening is a real hole and that the interior behind is furnished.
  B. Keep the wall, add NV SM_WindowShutter 0.8x1.0x0.1 closed over the SM_Window (reads as a shuttered window).
  C. Keep the wall, put a dark quad (unlit, near-black or warm-lit) 2 cm behind the glass panes inside the SM_Window frame (cheapest).
  D. Remove SM_Window from the wall (as the brief allows).
