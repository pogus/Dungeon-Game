# Studio_Room — PASS

Dependency hash: `83486a086825b79c7bb796f2f746d404`

| From | Target | Role | Unresolved m | Resolved m | Lowest foot m | Bypass |
|---|---|---|---:|---:|---:|---|
| Socket_North | Socket_South | socket | 28.74 | 28.74 | -1.00 | False |
| Socket_North | Urn alcove payoff | required | -1.00 | 22.14 | -1.00 | False |
| Socket_North | Touch the gold band | optional | 20.27 | 20.27 | 0.00 | False |
| Socket_North | Lift the urn lid | optional | -1.00 | 21.24 | -1.00 | False |
| Socket_North | Barred memorial landing payoff | payoff | 19.77 | 19.77 | -1.00 | False |
| Socket_South | Socket_North | socket | 28.74 | 28.74 | -1.00 | False |
| Socket_South | Urn alcove payoff | required | -1.00 | 26.48 | -1.00 | False |
| Socket_South | Touch the gold band | optional | 7.60 | 7.60 | 0.00 | False |
| Socket_South | Lift the urn lid | optional | -1.00 | 25.58 | -1.00 | False |
| Socket_South | Barred memorial landing payoff | payoff | 24.12 | 24.12 | -1.00 | False |

-1 means no route found within the sampled search.

- Blind presses: upper bound 2 (all offered controls once, prerequisite order; wrong presses have no cost). This counts presses, not discovery or travel.
- OPTIONAL BENEFIT Socket_North -> Socket_South: unresolved 28.74 m, resolved 28.74 m (saves 0.00 m).
- OPTIONAL BENEFIT Socket_South -> Socket_North: unresolved 28.74 m, resolved 28.74 m (saves 0.00 m).
- Sampled search: 0.30 m lattice; full 1.8 x 0.3 capsule, 0.35 m steps; supported walk segments at <=0.10 m, measured jump arcs. Climb risks are listed, not simulated. Negative reachability is limited by sampling; real traversal is separate.

Climbable colliders within 3 m:

