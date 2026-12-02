# KeepersAscent_Room — FAIL

Dependency hash: `beb53feb7f18c1385c9a1814589937b2`

| From | Target | Role | Unresolved m | Resolved m | Lowest foot m | Bypass |
|---|---|---|---:|---:|---:|---|
| Socket_North | Socket_South | socket | 23.03 | 23.03 | -1.00 | False |
| Socket_South | Socket_North | socket | 22.74 | 22.74 | -1.00 | False |

-1 means no route found within the sampled search.

- Blind presses: upper bound 0 (all offered controls once, prerequisite order; wrong presses have no cost). This counts presses, not discovery or travel.
- FAIL STAIRCASE: every authored jump rise is below 1.0 m (measured apex 2.26 m); all supplied landing heights verified against collision support.
- FAIL GROUND BYPASS: Socket_North -> Socket_South connects by walking only (24.91 m); the jump route is not needed.
- FAIL GROUND BYPASS: Socket_South -> Socket_North connects by walking only (24.74 m); the jump route is not needed.
- Sampled search: 0.30 m lattice; full 1.8 x 0.3 capsule, 0.35 m steps; supported walk segments at <=0.10 m, measured jump arcs. Climb risks are listed, not simulated. Negative reachability is limited by sampling; real traversal is separate.

Climbable colliders within 3 m:

