# OfferingBalance_Room — FAIL

Dependency hash: `c3bad916b200978121db9a01c33195f5`

| From | Target | Role | Unresolved m | Resolved m | Lowest foot m | Bypass |
|---|---|---|---:|---:|---:|---|
| Socket_North | Socket_South | socket | 21.48 | 19.34 | -1.00 | False |
| Socket_North | North crossing payoff | required | 0.15 | 0.15 | -1.00 | False |
| Socket_North | Balance Lever / moved piece approach | optional | 10.96 | 13.32 | -1.00 | False |
| Socket_North | Balance Lever / action | optional | 14.96 | 10.67 | 0.00 | False |
| Socket_South | Socket_North | socket | 19.36 | 19.22 | -1.00 | False |
| Socket_South | North crossing payoff | required | 18.29 | 18.14 | -1.00 | True |
| Socket_South | Balance Lever / moved piece approach | optional | 9.52 | 9.52 | -1.00 | False |
| Socket_South | Balance Lever / action | optional | 4.35 | 4.35 | 0.00 | False |

-1 means no route found within the sampled search.

- Blind presses: upper bound 1 (all offered controls once, prerequisite order; wrong presses have no cost). This counts presses, not discovery or travel.
- FAIL required payoff reachable with every action unresolved.
- Sampled search: 0.30 m lattice; full 1.8 x 0.3 capsule, 0.35 m steps; supported walk segments at <=0.10 m, measured jump arcs. Climb risks are listed, not simulated. Negative reachability is limited by sampling; real traversal is separate.

Climbable colliders within 3 m:

- Wall_North_Left near required North crossing payoff
- Wall_North_Right near required North crossing payoff
- Walls/Wall_West near Balance Lever motion
- Studio Design/Weight stand near Balance Lever motion
- Studio Design/Balance axle near Balance Lever motion
- Studio Design/West weighing wall near Balance Lever motion
- Studio Design/East weighing wall near Balance Lever motion
- Studio Design/Balance control plinth near Balance Lever motion
- Studio Design/Counterweight lever grip near Balance Lever motion
- Studio Design/Balance threshold west jamb near Balance Lever motion
- Studio Design/Balance threshold east jamb near Balance Lever motion
