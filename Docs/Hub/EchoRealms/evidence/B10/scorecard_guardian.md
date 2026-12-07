# Sleeping Guardian B10 scorecard (960 px, same poses as B8c2)
Columns (0-10): focal | depth/far | materials | light | ground/dressing | clue | outdoor | difference from other rooms. Agent scores; the coordinator usually lands about 1 lower.

| ver | focal | depth | mat | light | ground | clue | outdoor | diff | total | /10 |
|---|---|---|---|---|---|---|---|---|---|---|
| v14 (B8c2) | 7 | 7 | 6 | 5 | 6 | 6 | 8 | 9 | 54 | 6.8 |
| v15 | 7 | 7 | 7 | 5 | 6 | 6 | 8 | 9 | 55 | 6.9 |
| v16 | 7 | 7 | 7 | 6 | 6 | 6 | 8 | 9 | 56 | 7.0 |
| v17 (final) | 7 | 7 | 7 | 6 | 6 | 6 | 8 | 9 | 56 | 7.0 |

## v15 (Blender hero levers + counterweights, per-slab culvert tone, bolder clue band, cliff value steps)
Worst 3 -> v16: 1. no key light reads on the gate; 2. key shafts point at the viewer (invisible from door_S); 3. clue band only slightly bolder.
## v16 (key spot "Key sun break" + 2 gate shafts along KeyDir)
Worst 3 -> v17: 1. spot range clamped to 14.9 against a 14.6 m target distance = no light arrives; 2. validate route_camera_clipping (orbit eye at y 15.2 in Shaft 3); 3. culvert covers still pale by lever C.
## v17 final (KeyPos (-5.5,9.5,2.5) range 12.4; gate shafts steepened (GateShaftDir), start y 17.5)
Validate 12/12 on the 3rd build. Still weak: the warm key on the gate face is faint at 960 px (light sits within budget of the room's own rig but the toon ramp flattens it); shafts read as two pale streaks top-centre, not as a sun break; the gorge floor near door_N is still soft green/brown; clue bands only modestly bolder.
