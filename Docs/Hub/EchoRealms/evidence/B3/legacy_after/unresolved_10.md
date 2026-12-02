# SplitArchive_Room — FAIL

Dependency hash: `d1b4cc5bc9b43790483ef54ae60cc05b`

| From | Target | Role | Unresolved m | Resolved m | Lowest foot m | Bypass |
|---|---|---|---:|---:|---:|---|
| Socket_North | Socket_South | socket | -1.00 | 22.83 | -1.00 | False |
| Socket_North | North crossing payoff | required | 0.35 | 0.35 | -1.00 | False |
| Socket_North | West archive seal / action | optional | 5.74 | 5.74 | 0.00 | False |
| Socket_North | North archive seal / moved piece approach | optional | 5.15 | 5.15 | -1.00 | False |
| Socket_North | North archive seal / action | optional | 3.95 | 3.95 | 0.00 | False |
| Socket_North | East archive seal / action | optional | 5.74 | 5.74 | 0.00 | False |
| Socket_South | Socket_North | socket | 29.43 | 22.53 | -1.00 | False |
| Socket_South | North crossing payoff | required | 28.76 | 21.63 | -1.00 | True |
| Socket_South | West archive seal / action | optional | 15.64 | 15.64 | 0.00 | False |
| Socket_South | North archive seal / moved piece approach | optional | 15.93 | 15.93 | -1.00 | False |
| Socket_South | North archive seal / action | optional | 14.73 | 14.73 | 0.00 | False |
| Socket_South | East archive seal / action | optional | 15.21 | 15.21 | 0.00 | False |

-1 means no route found within the sampled search.

- Blind presses: upper bound 3 (all offered controls once, prerequisite order; wrong presses have no cost). This counts presses, not discovery or travel.
- BRUTE FORCE: 2 wrong control(s) cost nothing; pressing all 3 controls solves the room without reading the clue.
- FAIL required payoff reachable with every action unresolved.
- Sampled search: 0.30 m lattice; full 1.8 x 0.3 capsule, 0.35 m steps; supported walk segments at <=0.10 m, measured jump arcs. Climb risks are listed, not simulated. Negative reachability is limited by sampling; real traversal is separate.

Climbable colliders within 3 m:

- Wall_North_Left near required North crossing payoff
- Wall_North_Right near required North crossing payoff
- Studio Design/Archive leaf -4.5 near North archive seal motion
- Studio Design/Archive leaf 4.5 near North archive seal motion
