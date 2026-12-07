# B8c Sleeping Guardian - scorecard per version (0-10 per item)

| ver | focal | depth/far | materials | light | ground/dressing | clue | outdoor | difference | total /80 | /10 |
|---|---|---|---|---|---|---|---|---|---|---|
| v01 | 5 | 5 | 2 | 5 | 4 | 4 | 6 | 6 | 37 | 4.6 |
| v02 | 5 | 5 | 5 | 4 | 5 | 4 | 6 | 6 | 40 | 5.0 |
| v03 | 5 | 5 | 6 | 5 | 5 | 7 | 6 | 6 | 45 | 5.6 |
| v04 | 6 | 5 | 6 | 5 | 6 | 7 | 6 | 6 | 47 | 5.9 |
| v05 | 6 | 5 | 6 | 6 | 6 | 7 | 6 | 6 | 48 | 6.0 |
| v06 | 6 | 6 | 6 | 6 | 6 | 7 | 6 | 6 | 49 | 6.1 |
| v07 | 6 | 6 | 7 | 6 | 6 | 7 | 7 | 7 | 52 | 6.5 |
| v08 | 6 | 6 | 7 | 6 | 7 | 7 | 7 | 7 | 53 | 6.6 |
| v09 | 6 | 6 | 7 | 6 | 7 | 7 | 7 | 7 | 53 | 6.6 |
| v10 | 6 | 6 | 7 | 6 | 7 | 7 | 7 | 7 | 53 | 6.6 |

## v01 worst 3 defects -> fix in v02
1. Basin walls + ruin walls render in the shell's orange brick `Wall` material (pieces whose name contains "wall" are re-skinned by the Studio). Fix: rename to "Basin masonry" / "Ruin masonry NN".
2. Lever quadrant marks (triangle/disc/triangle on a pale fan) read as little skull faces from the door (creature rule). Fix: count bars 1/2/3 (low/middle/high) on a dark wet-stone fan, same bars on the clue gauge.
3. Cliffs are grey stacked slabs with little damp green. Fix: coherent vertical moss/lichen seeps on the faces, wet-stone foot, ~2x ivy.
Puzzle offline v01: mechanics PASS but the scripted plan hit the target mid-round (A 1->2 made 210); plan changed so intermediates stay wrong.

## v02 (all 3 v01 fixes landed: no orange walls, bar marks, green seeps; score +3) worst 3 -> fix in v03
1. Clue wall: the tide line is there but the stone above it is nearly as dark as the stain; from the basin floor the three heights do not pop. Fix: dry bleached PALE band above each line (dark below / pale above = a hard edge at the target height, also in grayscale).
2. Niche half buried: terrain at the niche front is 1.6 m (rock bump + gorge foot), the cache shot shows rock where the opening is. Fix: flatten an apron + recess (x +-3.4 m, to NicheZ+2.6) to 0.
3. Overall dim and flat grey (light 4). Fix: stone emission share .42 -> .50, wetstone .22 -> .30, light shafts alpha .55 -> .75.

## v03 (clue now dark-below / pale-above, reads in grayscale at 960 px; niche opening clear with the crystal on its plinth) worst 3 -> fix in v04
1. Temple sweep FAIL: the niche's flank/top is seen from the north end of the main path, the lever terrace and door N (gap between the west cliff and the buttress). Fix: a north-facing cliff (Gd_CliffN_A) at (-23,-10.5) closing the gap.
2. Focal from door_S: the regulator towers are dark grey on dark cliffs, low contrast. Fix: pale limestone courses for the regulator (mossy base PALE), dark gorge behind.
3. Basin floor: loose pale/dark slabs look like floating UI tiles. Fix: a full wet flagstone grid with missing/lifted flags, tide-dark edges, a little moss.

## v04 (temple sweep PASS 0/79 main, 0/65 spurs, doors 0, reveal 16/34; paved basin floor reads as a built basin) worst 3 -> fix in v05
Score rose only +2: the room is one flat grey value from floor to rim. Change of approach for v05: light as a vertical value gradient (cool green shade low, warm sun on the upper faces) instead of more geometry.
1. Flat grey value everywhere (light 5). Fix: stone row shade (.22,.29,.28) cool green -> lit (.86,.82,.64) warm; upper faces carry the light.
2. West regulator tower still dark (wet-stone streak noise landed on it). Fix: regulator courses without streaks: PALE faces, wet-stone foot, moss tops.
3. door_S: a bare smooth green terrain slope fills the top-left of the first frame. Fix: the two south cliffs moved in to x -11.2 / 11.6 to cover it.

## v05 (warm upper faces / cool shade reads as light from above; regulator towers both pale; sweep PASS) worst 3 -> fix in v06
1. door_S top-left: a flat green plane = the flat BACK of the screening cliff (N_A depth 2) seen over the cove. Fix: a free-standing ridge mesh with rock on both sides (Gd_CliffRidge) at (-23,-8.9).
2. SW corner: the smooth 20 m terrain slope of the west gorge shows between cliffs behind the reveal path (blobby, no strata). Fix: Gd_CliffE_C (depth 2) at (-27.9,-25) as the cove's west wall + N_A at (-23,-33) on the south rim.
3. Depth: far rim is one value; the waterfall is hidden from the door. (Not fixed in v06; tracked.)

## v06 (target 8 missed: 6.1). Why: each version fixed real defects (+1..+5) but the room's base read did not change: the cliffs are vertical extruded bands = stacked bricks, and the outline pass draws every band edge. Approach change for v07: rock FORM, not more fixes - every cliff band now leans back or overhangs per band with noise (battered faces catch light unevenly), and the SW gorge slope is dropped so cliffs, not terrain, make the wall.
1. Brick-stack cliffs (materials/outdoor). Fix: leaning/overhanging band faces (prism top_poly), all 9 cliff meshes re-exported.
2. SW corner: E_C cliff buried in the 18 m terrain slope, only its top blocks poke out (floating). Fix: west gorge rise x0.15 for z < -22.
3. Haze: fog .010 -> .013 landed in v06 (depth 5 -> 6); keep.

## v07 (leaning bands read as weathered rock, not bricks; +3) worst 3 -> fix in v08
1. West buttress = a smooth 6.5 m green terrain mound with two boulders (blob) in gorge_W/door views. Fix: rock ridge mesh Gd_RidgeE (rock both sides, 9 m) on a 1.6 m foot; boulders moved to its foot.
2. SW E_C cliff looks like it floats behind that mound. Fix: same (the mound is gone, the cliff base shows).
3. Waterfall reads as a straight blue strip on the cliff (no spray, no wet streak). Tracked for v08 if budget allows.

## v08 (ridge reads as rock; split waterfall strand) - validate 9/12 -> fix in v09
1. terrain_collision_continuity 448/24109: main path band at (10,-12) brushed the basin's east wing wall. Fix: route knot -> (11.8,-12.5), ruin Y -> (16.6,-10).
2. roof_backdrop_id_sweep: eye start (0,-1.5,-6) inside a flagstone collider (flags 4 cm proud). Fix: paving split into Gd_BasinFloor, no collider.
3. route_camera_clipping 12/10864: camera eye inside light Shaft 3. Fix: shaft 3 foot -> (19.6,0,-9.5), width 3.0.

## v09 (technical pass, look unchanged: validate 9/12 -> remaining 3) -> fix in v10 (cap)
Score flat because v09 was spent on validator defects, not art (stated, not hidden).
1. terrain_collision_continuity 59/24244: band edge (x 8.2-9.4, z -14.2..-13.2) clips the east wing-wall end. Fix: route knot (11.2,-16) then (12,-12.5).
2. roof_backdrop_id_sweep 12/1450: orbit eye at (-29.1, 28.8, -7) from the top of the west cliff E_B leaves the sky bowl (cap curve). Fix: that cliff scaled 0.8, x -24.3.
3. route_camera_clipping 5/10996: eyes inside light Shaft 1. Fix: all shafts start 8.5 m above the ground.

## v10 (cap)
Validator-only rebuilds (12/12 reached): cliff tops capped by distance to the shell, cliff bases kept above the envelope floor, ridge core/tip boxes, counterweight colliders, basin shaft removed and the other two start at y 14, reveal spur pulled off the south cliff, sky bowl superellipse N 10 -> 24 with a 29 m wall. One look regression caught in the 960 px sheet and fixed: the Studio re-skinned Gd_BasinFloor (mesh name has "Floor") with the orange theme Floor; PostBuild now puts the atlas back. Look unchanged from v09: 53/80 = 6.6. Worst 3 still: (1) cliff bands read as stacked slabs, not weathered rock; (2) the pale gate frame is the only warm focal, the basin itself is flat; (3) far field is a grey bowl with little layering.
