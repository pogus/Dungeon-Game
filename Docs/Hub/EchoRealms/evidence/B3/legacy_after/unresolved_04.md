# SealwrightsWorkshop_Room — PASS

Dependency hash: `4b0cebacf01aa88b566f4fc885b643c5`

| From | Target | Role | Unresolved m | Resolved m | Lowest foot m | Bypass |
|---|---|---|---:|---:|---:|---|
| Socket_North | Socket_South | socket | -1.00 | 20.51 | -1.00 | False |
| Socket_North | North crossing payoff | required | 0.41 | 0.41 | -1.00 | False |
| Socket_North | Try comb stamp / action | optional | 8.34 | 8.34 | 0.00 | False |
| Socket_North | Try wave stamp / action | optional | 8.21 | 8.21 | 0.00 | False |
| Socket_North | Try rising stave stamp / moved piece approach | optional | 9.41 | 9.41 | -1.00 | False |
| Socket_North | Try rising stave stamp / action | optional | 8.21 | 8.21 | 0.00 | False |
| Socket_South | Socket_North | socket | -1.00 | 20.51 | -1.00 | False |
| Socket_South | North crossing payoff | required | -1.00 | 19.31 | -1.00 | False |
| Socket_South | Try comb stamp / action | optional | 8.34 | 8.34 | 0.00 | False |
| Socket_South | Try wave stamp / action | optional | 8.21 | 8.21 | 0.00 | False |
| Socket_South | Try rising stave stamp / moved piece approach | optional | 9.41 | 9.41 | -1.00 | False |
| Socket_South | Try rising stave stamp / action | optional | 8.34 | 8.34 | 0.00 | False |

-1 means no route found within the sampled search.

- Blind presses: upper bound 3 (all offered controls once, prerequisite order; wrong presses have no cost). This counts presses, not discovery or travel.
- BRUTE FORCE: 2 wrong control(s) cost nothing; pressing all 3 controls solves the room without reading the clue.
- Sampled search: 0.30 m lattice; full 1.8 x 0.3 capsule, 0.35 m steps; supported walk segments at <=0.10 m, measured jump arcs. Climb risks are listed, not simulated. Negative reachability is limited by sampling; real traversal is separate.

Climbable colliders within 3 m:

- Wall_North_Left near required North crossing payoff
- Wall_North_Right near required North crossing payoff
- Studio Design/West partition near Try rising stave stamp motion
- Studio Design/East partition near Try rising stave stamp motion
- Studio Design/West jamb near Try rising stave stamp motion
- Studio Design/East jamb near Try rising stave stamp motion
- Studio Design/Pocket cap and upper partition near Try rising stave stamp motion
- Studio Design/South pocket lintel near Try rising stave stamp motion
- Studio Design/North pocket lintel near Try rising stave stamp motion
