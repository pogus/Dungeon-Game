# IntakeLedger_Room — PASS

Dependency hash: `2919e80e9f17ac234d6f2e1a28c425aa`

| From | Target | Role | Unresolved m | Resolved m | Lowest foot m | Bypass |
|---|---|---|---:|---:|---:|---|
| Socket_North | Socket_South | socket | -1.00 | 32.51 | -1.00 | False |
| Socket_North | North crossing payoff | required | 0.41 | 0.41 | -1.00 | False |
| Socket_North | Seal -1 stave_rise / action | optional | -1.00 | 19.38 | -1.00 | False |
| Socket_North | Seal -1 comb_alt / action | optional | -1.00 | 19.01 | -1.00 | False |
| Socket_North | Seal -1 staff_ring / moved piece approach | optional | -1.00 | 20.51 | -1.00 | False |
| Socket_North | Seal -1 staff_ring / action | optional | -1.00 | 19.26 | -1.00 | False |
| Socket_North | Seal 1 thorn / action | optional | 9.36 | 9.36 | 0.00 | False |
| Socket_North | Seal 1 slant_cross / moved piece approach | optional | 10.31 | 10.31 | -1.00 | False |
| Socket_North | Seal 1 slant_cross / action | optional | 9.11 | 9.11 | 0.00 | False |
| Socket_North | Seal 1 fork_roots / action | optional | 9.24 | 9.24 | 0.00 | False |
| Socket_South | Socket_North | socket | -1.00 | 32.51 | -1.00 | False |
| Socket_South | North crossing payoff | required | -1.00 | 31.31 | -1.00 | False |
| Socket_South | Seal -1 stave_rise / action | optional | 9.48 | 9.48 | 0.00 | False |
| Socket_South | Seal -1 comb_alt / action | optional | 9.11 | 9.11 | 0.00 | False |
| Socket_South | Seal -1 staff_ring / moved piece approach | optional | 10.61 | 10.61 | -1.00 | False |
| Socket_South | Seal -1 staff_ring / action | optional | 9.36 | 9.36 | 0.00 | False |
| Socket_South | Seal 1 thorn / action | optional | -1.00 | 19.44 | -1.00 | False |
| Socket_South | Seal 1 slant_cross / moved piece approach | optional | -1.00 | 20.51 | -1.00 | False |
| Socket_South | Seal 1 slant_cross / action | optional | -1.00 | 19.31 | -1.00 | False |
| Socket_South | Seal 1 fork_roots / action | optional | -1.00 | 19.44 | -1.00 | False |

-1 means no route found within the sampled search.

- Blind presses: upper bound 6 (all offered controls once, prerequisite order; wrong presses have no cost). This counts presses, not discovery or travel.
- BRUTE FORCE: 4 wrong control(s) cost nothing; pressing all 6 controls solves the room without reading the clue.
- Sampled search: 0.30 m lattice; full 1.8 x 0.3 capsule, 0.35 m steps; supported walk segments at <=0.10 m, measured jump arcs. Climb risks are listed, not simulated. Negative reachability is limited by sampling; real traversal is separate.

Climbable colliders within 3 m:

- Wall_North_Left near required North crossing payoff
- Wall_North_Right near required North crossing payoff
- Studio Design/Theme Wall receipt station -1 -1 near Seal -1 staff_ring motion
- Studio Design/Theme Wall partial station -1 -1 near Seal -1 staff_ring motion
- Studio Design/Theme Wall ledger border -1 -1 2.5 near Seal -1 staff_ring motion
- Studio Design/Theme Wall receipt station -1 1 near Seal -1 staff_ring motion
- Studio Design/Theme Wall partial station -1 1 near Seal -1 staff_ring motion
- Studio Design/Theme Wall ledger border -1 1 2.5 near Seal -1 staff_ring motion
- Studio Design/Theme Wall receipt station 1 -1 near Seal 1 slant_cross motion
- Studio Design/Theme Wall partial station 1 -1 near Seal 1 slant_cross motion
- Studio Design/Theme Wall ledger border 1 -1 2.5 near Seal 1 slant_cross motion
- Studio Design/Theme Wall receipt station 1 1 near Seal 1 slant_cross motion
- Studio Design/Theme Wall partial station 1 1 near Seal 1 slant_cross motion
- Studio Design/Theme Wall ledger border 1 1 2.5 near Seal 1 slant_cross motion
