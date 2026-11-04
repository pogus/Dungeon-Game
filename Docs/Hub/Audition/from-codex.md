# Architecture audition — Astra, 2026-11-02

Six completed kit-based prefabs are saved in Assets/_Game/Art/Hub/Village/Prefabs/.
Lobby_scene was NOT saved. No existing scenery was deleted or moved, no generator was rebuilt, and original kit assets/materials were not edited.

## Placement remains unresolved

No compliant flat 45 x 30 m clearing was found near the market. The expanded conservative survey also found none: 22,701 ground raycasts across x -60..260, z 190..470, 2 m spacing; checks included the real water mask, path-vertex distance, Physics.OverlapBox and visible tree canopy bounds. This is a conservative candidate search, not proof that no rotated or irregular site could ever fit.

An asynchronous question asked whether to use separate clear pockets or move farther away. No answer had arrived when this package was finished. Neither alternative was assumed approved.

The six scene instances are staged OFFSITE around (420,60,360), under VILLAGE_Astra/Audition. Audition is disabled to avoid leaving floating assets active in the valley. This is NOT a validated deployment area. Building footprint water corners, path clearance, ground burial and stairs-to-terrain contact are NOT verified. Next owner should select/approve a feasible site, place and ground-fit the buildings, run overlap/corner tests, and capture actual valley overview/street views.

## Saved assets

All paths below are relative to Assets/_Game/Art/Hub/Village/Prefabs/.

| Prefab | Width x depth | Triangles | Main kit assets |
| --- | --- | --- | --- |
| Village_ForestCottage.prefab | 8.85 x 8.77 m | 16146 | SlavicHut Wall/Door/Window/Floor/Stairs/BigShingle/GableBig/Pediment/Canopy/beams/barrel; temple block/vine; Meadow ground cover |
| Village_RiverStiltHome.prefab | 8.57 x 15.50 m | 24632 | PA_BambooHouse_1, Bambooset1_Stick1, Bamboolamp_Set1; Slavic shingle/floor/stairs; temple vine |
| Village_VillageWorkshop.prefab | 9.25 x 8.32 m | 16382 | Slavic canopy/roof/beams/bench/barrel/box/spade/wall; PA_Bambooset2_joint1; temple foundation |
| Village_ElvenTreeHouse.prefab | 11.13 x 16.53 m | 14568 | ST_Env_Tree_Huge_01; Slavic floor/shingle/beams/handrail/stairs/wall; vines |
| Village_AncientStoneDwelling.prefab | 9.35 x 9.12 m | 11556 | ST_Env_Block_01/Pillar_01/Vine_01/Vine_Wall_01/Vase_02; Slavic door/window/shingle/pediment/stairs |
| Village_HerbalistHut.prefab | 8.05 x 8.02 m | 14256 | Slavic wall/door/window/shingle/canopy/pediment/bench/stairs; temple vases/vines; SyntyMini ferns |

## Verified

- Saved prefab origins are zero, all static flags off, exactly one Footprint_WxD marker each.
- All six below 25,000 triangles, one LODGroup with a 0.015 cull threshold, no per-piece MeshColliders.
- All renderer materials are supported URP Lit; Village-only material copies preserve kit textures.
- 207 sampled capsule entry positions (r 0.4 m, h 1.8 m) had zero blocking colliders. Stair support envelope used to accommodate step rises. This is NOT a CharacterController play test.
- Simple wall/floor/step/prop colliders. Tree house has a trunk collider.
- Front 3/4 renders inspected and iterated: corrected backwards stair meshes, added multiple flights, closed dwelling gables, fixed inherited shader settings causing pale foliage/invisible door faces.
- Images: architecture-contact.png, Village_*_front.png, staging_overview.png, staging_eye_level.png. Staging views deliberately exclude existing world scenery; they are not deployment evidence.

## Kit traps

- Slavic materials were already URP but their texture sat in serialized _BaseColorTexture rather than _BaseMap. Only NEW Village copies were repaired.
- Clean opaque URP Lit settings and cull-off were needed on the new copies to remove inherited material render-state problems.
- PA_BambooHouse_1 is about 495,936 triangles from 861 separate pole mesh instances. Village copy uses a derived clustered pole mesh, removes four redundant horizontal rail groups, and replaces the dense pole roof with Slavic shingles. The source is untouched.
- SM_Stairs rises toward local -Z; rotate 180 degrees for stairs entering a south-facing door.
- Water CSV actually has NO header: 350 rows x 380 columns; origin (-80,150), 1 m cells. Existing layout.py confirms this.
- Unity RunCommand's enclosing namespace shadows Mesh; use UnityEngine.Mesh explicitly.

The requested external handoff path is outside this session's writable workspace; this local handoff is the available substitute.
No commits or pushes. Unity write lock released on final response.
