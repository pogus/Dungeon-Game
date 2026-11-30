# Dressing Audit - story room candidates

Generated 2026-11-29 10:04 by `DressingAudit.RunStoryCandidates` (Tools/Reliquary/Rooms/Dressing Audit Story Candidates).

| Room | Job / version | Status | Floating | Overlap/z-fight | Door off socket | Stair to nowhere | Action no visible result |
|---|---|---|---|---|---|---|---|
| Keeper's Cache | `20261128` v03 | **FAIL** | 4 | 12 | 1 | 0 | 8 |
| Keeper's Cache | `20261128` v04 | **PASS** | 0 | 0 | 0 | 0 | 0 |
| The Last Way Out | `96c6f18e` v01 | **FAIL** | 14 | 1 | 1 | 1 | 1 |
| Hall of Missing Faces | `bc218f20` v01 | **FAIL** | 8 | 0 | 0 | 0 | 2 |

## Keeper's Cache (v03)

- FAIL [floating] `Studio Design/Vault alcove/Vault side vine` @(3.87, 2.13, 1.08): 2 of 3 loose pieces inside this mesh touch nothing (largest 2.31 m across, 0.99 m above the surface below): flying strands/debris
- FAIL [floating] `Studio Design/Banded door/Banded door iron ring` @(-8.15, 1.02, 5.95): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 0.44 m)
- FAIL [floating] `Studio Design/Storeroom clutter/Store shelf crate/SM_WoodenCrate_LOD0` @(-5.60, 1.80, -7.17): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 0.00 m)
- FAIL [floating] `Studio Design/Storeroom clutter/Store shelf rope/SM_Rope02_LOD0` @(8.21, 1.80, -1.95): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 0.00 m)
- FAIL [overlap] `Studio Design/Kept seed/Kept seed body` x `Studio Design/Chest lid hinge/Chest Lid` @(7.15, 1.06, 3.50): distinct props share space: 46% of the smaller bounds inside the other, depth 0.12 m
- FAIL [overlap] `Studio Design/Vault alcove/Vault arch ring` x `Studio Design/Vault alcove/Vault emblem/Emblem medallion` @(3.94, 3.98, 3.50): wall pieces nearly touch (7.9 cm apart on y): reads as meshes snapping; separate by >= 10 cm or join them
- FAIL [overlap] `Studio Design/Vault alcove/Vault arch keystone` x `Studio Design/Vault alcove/Vault emblem/Emblem medallion` @(3.95, 4.24, 3.50): wall pieces nearly touch (7.0 cm apart on y): reads as meshes snapping; separate by >= 10 cm or join them
- FAIL [overlap] `Studio Design/Storeroom clutter/Store shelf jug` x `Studio Design/Stripped stores/Store shelf/SM_Shelf_LOD0` @(-7.30, 1.23, -7.20): distinct props share space: 100% of the smaller bounds inside the other, depth 0.07 m
- FAIL [overlap] `Studio Design/Storeroom clutter/Store shelf jar` x `Studio Design/Stripped stores/Store shelf/SM_Shelf_LOD0` @(-5.15, 0.82, -7.20): distinct props share space: 100% of the smaller bounds inside the other, depth 0.08 m
- FAIL [overlap] `Studio Design/Storeroom clutter/Store shelf jar` x `Studio Design/Stripped stores/Store shelf/SM_Shelf_LOD0` @(-8.20, 1.61, -6.35): distinct props share space: 100% of the smaller bounds inside the other, depth 0.07 m
- FAIL [overlap] `Studio Design/Storeroom clutter/Store shelf jar` x `Studio Design/Stripped stores/Store shelf/SM_Shelf_LOD0` @(-3.00, 1.22, 7.20): distinct props share space: 100% of the smaller bounds inside the other, depth 0.07 m
- FAIL [overlap] `Studio Design/Storeroom clutter/Store shelf jug` x `Studio Design/Stripped stores/Store shelf/SM_Shelf_LOD0` @(8.22, 1.63, -5.50): distinct props share space: 98% of the smaller bounds inside the other, depth 0.07 m
- FAIL [overlap] `Studio Design/Storeroom clutter/Store shelf jar` x `Studio Design/Stripped stores/Store shelf/SM_Shelf_LOD0` @(8.22, 0.82, -3.95): distinct props share space: 100% of the smaller bounds inside the other, depth 0.08 m
- FAIL [overlap] `Studio Design/Storeroom clutter/Store shelf jar` x `Studio Design/Stripped stores/Store shelf/SM_Shelf_LOD0` @(8.22, 1.21, -1.70): distinct props share space: 100% of the smaller bounds inside the other, depth 0.07 m
- FAIL [overlap] `Studio Design/Shelf stack upper works/High shelf jar` x `Studio Design/Shelf stack upper works/Upper works brace` @(-8.34, 5.19, -0.95): distinct props share space: 37% of the smaller bounds inside the other, depth 0.08 m
- FAIL [overlap] `Studio Design/Shelf stack upper works/High shelf jar` x `Studio Design/Shelf stack upper works/Upper works brace` @(-8.34, 5.17, 2.95): distinct props share space: 36% of the smaller bounds inside the other, depth 0.06 m
- FAIL [door] `Studio Design/Banded door` @(-7.79, 2.80, 6.03): door-like mesh not at a ConnectionSocket and not a working gate: a door to nowhere
- FAIL [action] `Studio Design/Open chest` @(7.00, 1.00, 3.50): resolve result fades in too slowly  Kept seed light at 7% by 0.5 s: reach >= 50% within 0.5 s
- FAIL [action] `Studio Design/Rope ring peg/Rope ring` x `Studio Design/Rope ring ward` @(-8.30, 1.55, -4.00): pull/rope/chain/lever control only travels 0.16 m when used: a real mechanism must visibly move (>= 0.25 m) and stay moved
- FAIL [action] `Studio Design/Rope ring ward` @(-8.20, 1.45, -4.00): resolve result fades in too slowly  Emblem root light at 10% by 0.5 s: reach >= 50% within 0.5 s
- FAIL [action] `Studio Design/Rope ring peg/Rope ring peg dowel` x `Studio Design/Rope ring ward` @(-8.36, 1.72, -4.00): control prop (rope/chain/lever/pull) next to the action does not move when used: fake mechanism
- FAIL [action] `Studio Design/Rope ring peg/Rope ring peg plate` x `Studio Design/Rope ring ward` @(-8.48, 1.78, -4.00): control prop (rope/chain/lever/pull) next to the action does not move when used: fake mechanism
- FAIL [action] `Studio Design/Rope ring peg/Rope ring root mark` x `Studio Design/Rope ring ward` @(-8.45, 1.93, -4.00): control prop (rope/chain/lever/pull) next to the action does not move when used: fake mechanism
- FAIL [action] `Studio Design/Sealed jar ward` @(-8.00, 4.20, 1.00): resolve result fades in too slowly  Emblem leaf light at 10% by 0.5 s: reach >= 50% within 0.5 s
- FAIL [action] `Studio Design/Floor seal ward` @(-6.90, 0.30, 5.70): resolve result fades in too slowly  Emblem seed light at 10% by 0.5 s: reach >= 50% within 0.5 s

## Keeper's Cache (v04)

- no FAIL findings

## The Last Way Out (v01)

- FAIL [floating] `Studio Design/Trailing ivy 2` @(-3.96, 7.50, 1.02): 1 of 3 loose pieces inside this mesh touch nothing (largest 5.07 m across, 4.99 m above the surface below): flying strands/debris
- FAIL [floating] `Studio Design/LWO3 carved calls Kiva` @(2.61, 0.81, 0.76): 12 of 12 base points hang in the air (up to 0.81 m above the next surface): the prop spreads past the edge it stands on
- FAIL [floating] `Studio Design/LWO3 carved calls Kiva lip` @(2.61, 0.80, 0.75): 12 of 12 base points hang in the air (up to 0.80 m above the next surface): the prop spreads past the edge it stands on
- FAIL [floating] `Studio Design/Gate leaf tree emblem outer` @(-1.58, 1.74, -2.33): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 1.74 m)
- FAIL [floating] `Studio Design/Gate leaf ring` @(-1.64, 1.10, -4.10): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 0.98 m)
- FAIL [floating] `Studio Design/Lantern hook bracket` @(2.65, 2.34, -0.60): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below none within 3 m)
- FAIL [floating] `Studio Design/Theme Wall canal pier base 0` @(6.50, 0.45, -11.50): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 0.45 m)
- FAIL [floating] `Studio Design/Theme Wall canal pier base 1` @(6.50, 0.45, -6.00): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 0.45 m)
- FAIL [floating] `Studio Design/Theme Wall canal pier base 2` @(6.50, 0.45, 6.00): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 0.45 m)
- FAIL [floating] `Studio Design/Theme Wall canal pier base 3` @(6.50, 0.45, 11.50): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 0.45 m)
- FAIL [floating] `Studio Design/Trailing ivy 0` @(-9.98, 4.00, -3.76): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 0.77 m)
- FAIL [floating] `Studio Design/Trailing ivy 1` @(-9.98, 7.50, 11.24): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 0.60 m)
- FAIL [floating] `Studio Design/LWO2 steady sconce gate outer` @(-6.10, 1.54, 1.20): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 1.54 m)
- FAIL [floating] `Studio Design/LWO2 dropped plank/SM_Plank01_LOD0` @(3.20, 0.05, 3.10): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 0.05 m)
- FAIL [overlap] `Studio Design/LWO2 dropped bowl 2/SM_Bowl02_LOD0` x `Studio Design/LWO2 fallen jar` @(5.30, 0.04, -1.60): distinct props share space: 101% of the smaller bounds inside the other, depth 0.04 m
- FAIL [door] `Studio Design/Gate leaf fitted oak` @(-1.98, 2.47, -2.60): door-like mesh not at a ConnectionSocket and not a working gate: a door to nowhere
- FAIL [stair] `stair Studio Design/Theme Floor daylight stair` x `socket Socket_North` @(-9.25, 6.00, 10.80): stair to nowhere: top landing (6.0 m up) reaches no socket, action or payoff within 3 m, directly or by one jump (nearest socket Socket_North at 11.8 m)
- FAIL [action] `Studio Design/Hang the lantern` @(2.65, 1.00, -2.40): resolve result fades in too slowly  Hung lantern glow at 10% by 0.5 s: reach >= 50% within 0.5 s

## Hall of Missing Faces (v01)

- FAIL [floating] `Studio Design/W pier torch 0` @(-2.55, 1.64, -13.00): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 1.60 m)
- FAIL [floating] `Studio Design/W pier torch 1` @(-2.55, 1.64, -7.00): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 1.60 m)
- FAIL [floating] `Studio Design/W pier torch 2` @(-2.55, 1.64, -1.00): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 1.60 m)
- FAIL [floating] `Studio Design/W pier torch 3` @(-2.55, 1.64, 5.00): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 1.60 m)
- FAIL [floating] `Studio Design/W pier torch 4` @(-2.55, 1.64, 11.00): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 1.60 m)
- FAIL [floating] `Studio Design/E pier torch 0` @(2.55, 1.64, -13.00): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 1.60 m)
- FAIL [floating] `Studio Design/E pier torch 1` @(2.55, 1.64, -7.00): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 1.60 m)
- FAIL [floating] `Studio Design/E pier torch 2` @(2.55, 1.64, -1.00): no support within 0.05 m below and not wall/ceiling mounted (nearest surface below 1.60 m)
- FAIL [action] `Studio Design/Touch the gold band` @(6.21, 2.46, -3.86): resolve result fades in too slowly  Alcove lamp at 10% by 0.5 s: reach >= 50% within 0.5 s
- FAIL [action] `Studio Design/Lift the urn lid` @(5.70, 4.90, 11.95): resolve result fades in too slowly  Kept face light at 7% by 0.5 s: reach >= 50% within 0.5 s


## Coverage of the user's 11-29 review (hand-written; a rerun regenerates only the part above)

| Issue | Caught by the audit? |
|---|---|
| C1 rope coil ward | Yes: rope ring travels 0.16 m (< 0.25 m), plus the peg, plate and mark are flagged as a fake mechanism. Fixed in v04 (root lever). |
| C2 door behind the shelf leads nowhere | Yes: "Banded door" door to nowhere. Fixed in v04 (removed). |
| C3 emblem / arch z-fight | Yes in the v03 tuning run (medallion 7-8 cm from the arch ring and keystone). Fixed in v04 (raised and scaled). |
| L1 gate leaf misaligned | Partly: "Gate leaf fitted oak" fails as a door off the socket. The audit cannot tell that it needs two leaves. |
| L2 stair to nothing | Yes (daylight stair, top at 6.0 m, nearest socket 11.8 m away). It was missed until the "light" exclusion stopped matching "daylight". |
| L3 flying roots / debris | **No.** "Daylight roots" sink 0.23 m into the landing and "Fallen arch stone" rests on the roots. Both count as supported. Open thread. |
| L4 lantern shows no visible result | Yes: the "Hang the lantern" glow reaches only 10% by 0.5 s. |
| H1 odd statues / H2 white egg | No. These are taste and modelling problems, which a static audit cannot judge. |

Heuristic static audit: PASS means none of these patterns were found. It does not replace watching the walkthrough contact sheet.
