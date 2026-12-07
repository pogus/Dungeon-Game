# B8a2: Eternal Autumn art pass (from about 6/10 toward the Grove's level)
State: commit 9a415b7, candidate v10. Load the **reliquary-room-builder** skill first, and follow its 10 lessons and its Blender-or-code table. This package is its first real test: note anything in the skill that was wrong or missing.

**Weak points** (coordinator review of evidence/B8a/contact_sheet_v10.png):
1. **Pond:** a flat pale grey-pink sheet. It should read as still water reflecting the orange sky:
   - darker, deeper colour toward the centre;
   - a soft reflection of the sky and trees (room ReflectionProbe with the generated sky cubemap, or a planar fake);
   - a curved bank modelled in Blender with stones, reeds and fallen leaves floating on the edge.
2. **Leaf drifts:** they read as faceted red rugs. Remake them in Blender as soft mounded drifts with scattered individual leaf cards on top, in varied reds, ambers and browns, low and with irregular edges.
3. **Gate pillars at both doors:** blocky stacked slabs. Model them in Blender as weathered, tapered stone with moss, carvings and ivy, framing the view as a natural rock or ruin arch.
4. **Ruin:** a plain beige box. Model it in Blender as a broken temple ruin: uneven walls, collapsed corner, fallen columns, moss, autumn vines. The reveal niche, the cache and the temple sweep must still work (re-run the sweep).
5. **Ground and sky:**
   - The ground between the trees is bare brown. Add leaf litter decals or cards, grass tufts and small stones, in groups.
   - Add a soft sun disc low in the WSW, with a glow and no flicker, and a few soft clouds to the sky bowl.

**Rules:**
- Blender MCP live (load the blender skill). LOOK at every hero asset in Blender before export.
- Remember this export maps normals (x, y, z) to (x, z, y).
- Keep everything in autumn_art.py and PostBuild, so a rebuild reproduces it.
- URP Lit materials with RealtimeEmissive for anything that glows.
- Take BEFORE captures first: shared materials make old versions unrenderable later.
- At least 2 iterations, judged on the 960 px sheet.

**Checks (definition of done in the skill):**
- validate 12/12 and the temple sweep;
- both walks, luma < 20/255;
- Play cost;
- offline puzzle test, and legacy hashes 600/600;
- same-pose before/after sheet for door_S, door_N, hero, pond, ruin/reveal and valley_N.

No two-peer run is needed unless you change puzzle code; if you do, run the smoke.

Write evidence/B8a2/PROGRESS.md after every step, and commit_paths.txt (bare paths, no BOM, no frame folders). Delete superseded drafts v01–v09 from disk at the end. Append new traps to `C:\Users\pontu\.claude\skills\reliquary-room-builder\references\room-traps.md`, NOT the game skill. Update that skill's room status table.
