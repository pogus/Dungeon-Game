# V5 handoff

Read REPORT_V5.md and verification.txt in this folder. Work is on refine/temple-awakening-v2. Never load a backup over the user's open scene.

All four fixes are implemented. New scene geometry is driven by TempleFixesV5; runtime head controls are in TempleHeadStates. Source meshes and disabled components are retained. See Assets/_Game/Art/Hub/Temple/V5/README.md for object paths, rope coordinates and rebuild cautions.

The restored portal needed its old obstructing front backing/hall sections split out and retracted on existing slab timing. Lead must visually judge the new hood and approach; no images were viewed by Codex. Do not blindly rerun A4/V3/V4 on this scene. Original build order remains A4/V3, then V4, with V5 applied last on a reviewed fresh baseline. Do not run legacy full P4/P6 builders or replay source terrain/body over later hand edits.

Numeric regression details and the final delivery status are in REPORT_V5.md. Manual E-key feel, multiplayer and standalone tests remain unverified. Shared material P6_Eyes.mat changed from an existing in-memory user edit during SaveAssets and is intentionally excluded alongside the other unrelated materials.

New trap: clearing a generated mesh may null the sharedMesh on a disabled MeshCollider. RefreshGeneratedColliders restores generated references from MeshFilters without re-enabling the archived source colliders. Always run the 25-second gap check after mesh optimization.

This handoff is in the repository because the requested external .claude/handoffs location is outside the session's writable roots. Copy it there from an authorized session if needed.
