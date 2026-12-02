# RootboundGate_Room — FAIL

Dependency hash: `3665215a810a59a2d8b95f859d65c051`

| From | Target | Role | Unresolved m | Resolved m | Lowest foot m | Bypass |
|---|---|---|---:|---:|---:|---|
| Socket_South | Socket_East | socket | 12.29 | 12.29 | -1.00 | False |
| Socket_South | Rootbound release / moved piece approach | optional | 7.33 | 7.33 | -1.00 | False |
| Socket_South | Rootbound release / action | optional | 6.05 | 6.05 | 0.00 | False |
| Socket_East | Socket_South | socket | 12.29 | 12.29 | -1.00 | False |
| Socket_East | Rootbound release / moved piece approach | optional | 9.96 | 9.96 | -1.00 | False |
| Socket_East | Rootbound release / action | optional | 1.98 | 1.98 | 0.00 | False |

-1 means no route found within the sampled search.

- Blind presses: upper bound 1 (all offered controls once, prerequisite order; wrong presses have no cost). This counts presses, not discovery or travel.
- OPTIONAL BENEFIT Socket_South -> Socket_East: unresolved 12.29 m, resolved 12.29 m (saves 0.00 m).
- OPTIONAL BENEFIT Socket_East -> Socket_South: unresolved 12.29 m, resolved 12.29 m (saves 0.00 m).
- FAIL NO BENEFIT: the optional gate shortens no socket route by 0.5 m or more and guards no required target; players walk around it closed.
- Sampled search: 0.30 m lattice; full 1.8 x 0.3 capsule, 0.35 m steps; supported walk segments at <=0.10 m, measured jump arcs. Climb risks are listed, not simulated. Negative reachability is limited by sampling; real traversal is separate.

Climbable colliders within 3 m:

- Studio Design/Buried service lintel near Rootbound release motion
- Studio Design/Fallen service partition near Rootbound release motion
- Studio Design/Cracked east screen near Rootbound release motion
- Studio Design/Linkage lower run near Rootbound release motion
- Studio Design/Broken roof section above the root near Rootbound release motion
- Studio Design/Linkage collar 0 near Rootbound release motion
- Studio Design/Linkage collar 1 near Rootbound release motion
- Studio Design/Fractured roof bearing 0 near Rootbound release motion
- Studio Design/Fractured roof bearing 1 near Rootbound release motion
