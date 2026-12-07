# B8c2: Sleeping Guardian art pass (v11+), max 4 versions
State: commit 35d1013 (v10). Load reliquary-room-builder (follow it). Read evidence/B8c/PROGRESS.md, scorecard.md, GUARDIAN_PLAN.md. Creature rule absolute. Own the same paths as B8c plus `evidence/B8c2/`. Puzzle, network and validators already pass: do not change their behaviour, only re-prove them at the end.

## Coordinator verdict on v10: ~5.5/10, not 6.6
Looking at sheet_v10_same_pose.png at 960 px:
1. **The cliffs are the room, and they look like stacked cardboard boxes.** Hundreds of axis-aligned slabs with black outlines read as Minecraft, not a wet gorge. Band tweaks will not fix this. The skill's table says cliffs belong in Blender.
2. **The ground is flat green paint** and the basin is a plain tile grid. No puddles, wet sheen, stones, moss edges or debris.
3. **The sky is flat grey.** There are no layered far ridges or mist depth, and the waterfall is a thin strip.
4. **The gate, channels and levers are raw boxes** with no bevel, wear, edge highlight or moss in the cracks.
5. **The basin clue panels** read as grey rectangles from the hero view.

## Do this, in this order
1. **Blender gorge cliff kit (most of the effort).**
   - Make 5-6 large pieces (8-20 m tall): rounded, eroded wet rock. Use subdivided blockout + voronoi/musgrave displacement + bevel + decimate to budget.
   - Give them a few big shelves (not hundreds of small slabs), vertex-colour moss on top faces, darker wet streaks running down, and a lighter lichen band.
   - Reuse the Grove eroded-cliff and pillar recipe as the starting point.
   - Look at each piece in Blender before export.
   - Replace all slab-stack cliffs with rotated and scaled instances, and keep the outline off or thin on them.
2. **Ground and basin.**
   - Ground: a blended texture (moss / wet dark soil / gravel), puddle decals with a sheen, scattered stones and fern/moss clumps in groups.
   - Basin paving: irregular worn flagstones with moss joints.
3. **Far field.**
   - 2-3 misty ridge silhouettes fading into fog colour, a brighter sky gap above the gorge, and soft light shafts (static, no flicker).
   - A wider waterfall with a mist pool at its base.
4. **Hero pieces.**
   - Bevelled, chipped gate pillars and lintel with moss in the cracks.
   - Wooden gate planks with iron straps and wear.
   - Channel walls with broken lips.
   - Lever posts with carved notch marks.
5. **Clue.** Make the water-stain lines thick, dark, wide bands on lighter wet stone, readable from the hero pose at 960 px and in grayscale.

## Rules
- Use the scorecard on every version (same 8 columns). Score honestly against the 5 points above: a cardboard cliff caps "materials" and "outdoor" at 5. Fix the 3 worst issues each version.
- Max 4 versions (v11-v14). Debug captures are `scratch_*`.
- Budget: within 250 draws / 100 SetPass / 600k tris.
- At the end, re-run validate 12/12, temple sweep, walks (also get the N-S teleport frame below 20/255), offline puzzle, Play cost, legacy 600/600 and a quick two-peer smoke (solve once + late join). Then a same-pose before/after sheet (v10 vs final) with the same 20 panels.
- Write evidence/B8c2/PROGRESS.md after every step, plus commit_paths.txt (bare paths, no BOM, no '#' lines, no frame folders). Delete superseded drafts (keep v10 until the final passes). Add traps to room-traps.md.
- Hand back: the PASS/FAIL line, the scorecard table, cost and what is still weak.
