# Reference — PASS

Dependency hash: `dfbe531a610cc65643453f22fcce5977`

| From | Target | Role | Unresolved m | Resolved m | Lowest foot m | Bypass |
|---|---|---|---:|---:|---:|---|
| South socket | North socket | socket | 10.28 | 10.28 | -1.00 | False |
| South socket | Protected alcove | required | -1.00 | 11.39 | -1.00 | False |
| South socket | Raise the alcove gate / moved piece approach | optional | 9.04 | 9.04 | -1.00 | False |
| South socket | Raise the alcove gate / action | optional | 7.17 | 7.17 | 0.00 | False |
| North socket | South socket | socket | 10.28 | 10.28 | -1.00 | False |
| North socket | Protected alcove | required | -1.00 | 6.77 | -1.00 | False |
| North socket | Raise the alcove gate / moved piece approach | optional | 4.94 | 4.94 | -1.00 | False |
| North socket | Raise the alcove gate / action | optional | 2.17 | 2.17 | 0.00 | False |

-1 means no route found within the sampled search.

- Blind presses: upper bound 1 (all offered controls once, prerequisite order; wrong presses have no cost). This counts presses, not discovery or travel.
- PASS terrain_collision_continuity (7.41 ms): No violations
- PASS controller_slope (2.38 ms): Max 8.50°, controller limit 55.0°, radius 0.30 m, step 0.35 m, skin 0.08 m.
- PASS water_bed_and_exits (0.34 ms): 2/2 exits verified.
- PASS habitat_spawn_ground (0.04 ms): 1 authored markers. CrystalSpawnPoint reused as data.
- PASS deterministic_bake_hash (1002.36 ms): saved=8f7ce7b2e3a08d92682f7515d641cd626e874c9fae4a8e5681e0d26188ed596b first=8f7ce7b2e3a08d92682f7515d641cd626e874c9fae4a8e5681e0d26188ed596b second=8f7ce7b2e3a08d92682f7515d641cd626e874c9fae4a8e5681e0d26188ed596b
- PASS unresolved_route_bypass (408.68 ms): 0 bypasses in 8 route pairs.
- Sampled search: 0.30 m lattice; full 1.8 x 0.3 capsule, 0.35 m steps; supported walk segments at <=0.10 m, measured jump arcs. Climb risks are listed, not simulated. Negative reachability is limited by sampling; real traversal is separate.

Climbable colliders within 3 m:

