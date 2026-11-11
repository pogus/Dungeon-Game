# Temple V5

The scene is on refine/temple-awakening-v2. Inspect the saved scene in place; do not load a backup over user edits.

- `P6_TempleAwakening/A4_Front/A4_Interior/V5_RiserCornerSeals` closes both exposed upper-riser corners with Hub_StoneRuin.
- `P6_TempleAwakening/V4_SealedAccess/V5_PortalClearance_*` retracts the former hall-front/backing obstructions on the existing slab timing. `V5_PortalStoneHood` closes the revealed portal vestibule. The P4 root is unchanged and Visuals has zero local offset, with the existing 1.1 scale.
- `TEMPLE_Expedition/Sanctuary_Altar` owns TempleUpperAccess. Its child `Sanctuary_AltarSlab` slides sideways. The original renderer/collider stay disabled on the parent as an archive. The altar's original mesh is retained.
- The existing `V4_SealedAccess/Awakened_Rope` now owns the active ClimbableRope. Coordinates remain portal-local: bottom (0.09, 1.24, 24.31), top (0.09, 28.97, 24.31), upper landing (0.09, 28.97, 21.91), lower landing (0.09, 1.24, 23.01). Use the serialized full precision values.
- `V5_RestoredFrontStone` permanently closes the old crown shaft. The former hatch component and rope component remain disabled; the former hole cover remains inactive. The crown remains on its original P6 timeline.
- The body and hall use copies cut for the new shaft; their original V3/V4 mesh assets remain intact. Original hall box colliders and backing mesh collider remain disabled on their objects. Their replacement MeshColliders match the new visible meshes.

To set a head manually, select `P6_TempleAwakening`, open TempleHeadStates > Heads, enable Use Manual for that head, and set Manual Glow from 0 to 1. Eyes and forehead rune share the setting. Disable Use Manual to return to levelProgress. All six overrides default off and their values default to zero.

Verification: `TempleFixesV5.VerifyAll()`, `TempleV4PlayChecks.Begin()` and `TempleGlowV5Checks.Begin()` (once in Edit, once in Play). Reports go to Docs/Hub/Overnight/reports/V5. Play checks use scripted input on an actual spawned owner player. They do not prove multiplayer synchronization.

Do not rerun the legacy P4/P6 builders. Do not replay the V3 ground/body source checkpoints over new hand edits. The V4 rebuild order remains existing A4/V3 first, V4 completion next, then V5 adjustments on a reviewed fresh baseline. V5 installation methods intentionally refuse duplicate installations. On the current scene use the checks, not the builders.

The mesh cleanup preserves normal and UV seams. If generated meshes are rewritten, run RefreshGeneratedColliders: Unity can clear the mesh reference of a disabled MeshCollider during Mesh.Clear. The 25-second gap regression caught this on the dormant portal hood.
