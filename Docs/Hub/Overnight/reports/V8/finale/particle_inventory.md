# V8-06 particle / effect inventory (2026-11-15)

In the project (prefabs with a ParticleSystem): Furniture_candlestick1 (MarketGoodsC), P_Fire01 (NordicH2), PA_Bamboolamp_Set2 (PolyArtVillage). Flames only, no magic/impact/trail prefab. The scene holds 38 particle systems, all authored for this hub. Soft additive mote material already in use: Awakening/Materials/P6_SoftMote.mat.

Library D:\GameAssets (catalog/unity_contents.csv), not imported:

| pack | prefabs | candidates | fit | notes |
|---|---|---|---|---|
| Synty_POLYGON_ParticleFX | 180 | FX_Sparkles_Small_01, FX_GlowSpot_02, FX_RainbowSparkle_01, FX_Impact_Large_01, FX_Trail_Dust_01 | closest style match (low poly) | built-in pipeline materials, need URP conversion; time-simulated |
| Synty_POLYGON_DungeonRealms | 36 | FX_Big_Sparkle_01, FX_Gold_Sparkle_01, FX_Sparks_01/02, FX_Dust_Large_Soft_01, FX_FallingDust_01 | good for dust/sparkle | same conversion need |
| MasterMagicFX | 83 | auras, bursts | too bright/busy, several pulse | flashing risk, rejected |
| Particle Pack Starter Assets | 69 | sparks, dust | generic | Unity sample pack |
| RPGFPS Game Assets v90 | 971 | hit/explosion effects | combat style | rejected on theme |
| Gabriel Aguiar packs | - | AoE magic, shields | strong look | several need VFX Graph; many pulse |

Decision: none imported, and none previewed in the scene. Every library effect is time-simulated (it cannot be scrubbed or reversed exactly, which the finale contract requires) and several pulse or flash. V8-06 therefore reuses P6_SoftMote.mat with positions computed from the finale second (V8_FormationMotes, cap 300) and one analytic trail ribbon (V8_PillarTrails). If a richer sparkle texture is wanted later, the FX_Sparkles_Small_01 / FX_Big_Sparkle_01 textures are the first to try, as a local URP material copy on the same deterministic system.
