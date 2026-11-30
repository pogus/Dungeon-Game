# Studio_Room — PASS

Dependency hash: `75c0718ce2d51d92fcec35b387562a13`

| From | Target | Role | Unresolved m | Resolved m | Lowest foot m | Bypass |
|---|---|---|---:|---:|---:|---|
| Socket_North | Socket_South | socket | 28.74 | 28.62 | -1.00 | False |
| Socket_North | Urn alcove payoff | required | -1.00 | 23.47 | -1.00 | False |
| Socket_North | Touch the gold band | optional | 17.67 | 17.67 | 0.95 | False |
| Socket_North | Lift the urn lid | optional | -1.00 | 22.02 | -1.00 | False |
| Socket_South | Socket_North | socket | 28.74 | 28.62 | -1.00 | False |
| Socket_South | Urn alcove payoff | required | -1.00 | 27.85 | -1.00 | False |
| Socket_South | Touch the gold band | optional | 10.40 | 10.39 | 0.95 | False |
| Socket_South | Lift the urn lid | optional | -1.00 | 26.38 | -1.00 | False |

-1 means no route found within the sampled search.

- Blind presses: upper bound 2 (all offered controls once, prerequisite order; wrong presses have no cost). This counts presses, not discovery or travel.
- OPTIONAL BENEFIT Socket_North -> Socket_South: unresolved 28.74 m, resolved 28.62 m (saves 0.12 m).
- OPTIONAL BENEFIT Socket_South -> Socket_North: unresolved 28.74 m, resolved 28.62 m (saves 0.12 m).
- Sampled search: 0.30 m lattice; full 1.8 x 0.3 capsule, 0.35 m steps; supported walk segments at <=0.10 m, measured jump arcs. Climb risks are listed, not simulated. Negative reachability is limited by sampling; real traversal is separate.

Climbable colliders within 3 m:

