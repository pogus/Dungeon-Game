# WatchersPassage_Room — PASS

Dependency hash: `ee7ccb443ee3c12620590dfea873c77d`

| From | Target | Role | Unresolved m | Resolved m | Lowest foot m | Bypass |
|---|---|---|---:|---:|---:|---|
| Socket_North | Socket_South | socket | 28.19 | 24.48 | -1.00 | False |
| Socket_North | Watcher Stop / moved piece approach | optional | 9.48 | 9.48 | -1.00 | False |
| Socket_North | Watcher Stop / action | optional | 32.19 | 23.57 | 0.00 | False |
| Socket_North | Recovery Control / moved piece approach | optional | 35.94 | 27.32 | -1.00 | False |
| Socket_North | Recovery Control / indicator approach | optional | 36.11 | 27.49 | -1.00 | False |
| Socket_North | Recovery Control / action | optional | 11.42 | 11.42 | 0.00 | False |
| Socket_South | Socket_North | socket | 28.24 | 24.41 | -1.00 | False |
| Socket_South | Watcher Stop / moved piece approach | optional | 13.31 | 13.31 | -1.00 | False |
| Socket_South | Watcher Stop / action | optional | 11.15 | 11.15 | 0.00 | False |
| Socket_South | Recovery Control / moved piece approach | optional | 14.90 | 14.90 | -1.00 | False |
| Socket_South | Recovery Control / indicator approach | optional | 15.07 | 15.07 | -1.00 | False |
| Socket_South | Recovery Control / action | optional | 13.32 | 13.32 | 0.00 | False |

-1 means no route found within the sampled search.

- Blind presses: upper bound 2 (all offered controls once, prerequisite order; wrong presses have no cost). This counts presses, not discovery or travel.
- OPTIONAL BENEFIT Socket_North -> Socket_South: unresolved 28.19 m, resolved 24.48 m (saves 3.71 m).
- OPTIONAL BENEFIT Socket_South -> Socket_North: unresolved 28.24 m, resolved 24.41 m (saves 3.83 m).
- Sampled search: 0.30 m lattice; full 1.8 x 0.3 capsule, 0.35 m steps; supported walk segments at <=0.10 m, measured jump arcs. Climb risks are listed, not simulated. Negative reachability is limited by sampling; real traversal is separate.

Climbable colliders within 3 m:

- Walls/Wall_East near Recovery Control motion
- Studio Design/West corridor shield near Watcher Stop motion
- Studio Design/East shield before slit near Watcher Stop motion
- Studio Design/East shield after slit near Watcher Stop motion
- Studio Design/East shield after slit near Recovery Control motion
- Studio Design/Viewing slit sill near Watcher Stop motion
- Studio Design/Viewing slit sill near Recovery Control motion
- Studio Design/Viewing slit lintel near Watcher Stop motion
- Studio Design/Viewing slit lintel near Recovery Control motion
- Studio Design/Slit center mullion near Watcher Stop motion
- Studio Design/Housing lower cheek near Watcher Stop motion
- Studio Design/Housing lower cheek near Recovery Control motion
- Studio Design/Housing upper cheek near Watcher Stop motion
- Studio Design/Housing upper cheek near Recovery Control motion
- Studio Design/Housing rear wall near Watcher Stop motion
- Studio Design/Housing rear wall near Recovery Control motion
- Studio Design/Housing capstone near Watcher Stop motion
- Studio Design/Housing capstone near Recovery Control motion
- Studio Design/Booth rear masonry and housing end near Recovery Control motion
- Studio Design/Keeper lower jaw near Watcher Stop motion
- Studio Design/Keeper lower jaw near Recovery Control motion
- Studio Design/Keeper upper jaw near Watcher Stop motion
- Studio Design/Keeper upper jaw near Recovery Control motion
- Studio Design/Keeper end stop near Recovery Control motion
- Studio Design/Exposed housing guide near Watcher Stop motion
- Studio Design/Exposed housing guide near Recovery Control motion
- Studio Design/Watcher Stop plinth near Recovery Control motion
- Studio Design/Watcher Stop mounting bracket near Recovery Control motion
- Studio Design/Watcher Stop disk near Recovery Control motion
- Studio Design/Watcher Stop linkage near Recovery Control motion
- Studio Design/Linkage bell crank near Recovery Control motion
- Studio Design/Recovery lever plate near Recovery Control motion
