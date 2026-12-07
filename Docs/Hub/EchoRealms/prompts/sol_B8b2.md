# B8b2: Sanctuary of the Stag, two-peer run + art fixes
State: commit ffaabb8 (candidate v07). Load reliquary-room-builder (follow it) and shifting-reliquary (MP-on-one-PC recipe). Read evidence/B8b/PROGRESS.md and STAG_PLAN.md. The creature rule is absolute.

## 1. Art fixes (BEFORE captures first; at least 2 iterations on the 960 px sheet)
1. **Shore readability of the clue.** From the shore, the reflected symbols read mainly by colour, at about 10 px. They must read by shape as well:
   - make the reflected faces larger or bolder (thicker shapes, a strong silhouette);
   - and/or add a natural low reading spot, for example a flat shore stone or jetty stub that brings the eye closer and lower.

   Prove it with a 960 px shot from the reading spot and a grayscale version of it, so the shapes are distinguishable with no colour.
2. **The lake edge** is a hard pale ellipse. Make it an irregular shoreline:
   - a Blender bank with shore stones, wet darker margin, reeds (≥ 9 cm blades) and pebbles;
   - deeper, darker water toward the centre.
3. **Meadow dressing** is sparse. Add clustered wildflower and heather patches and a few boulders, in groups.
   - Use wide shapes, so the outline doesn't turn distant clumps into black dots.
   - Keep the route clear, and re-run route_camera_clipping.
4. **Stone faces in shade** (seen from the north) are dull. Add more emission share or a north-facing fill inside the footprint, so the carvings read.
5. **The south gate wall** looks like a plain grey block from inside. Give it masonry relief. Give the two door monolith pairs different carvings: a second mesh variant, with no animal shapes.

## 2. Two-peer run
Host in the main editor, client in clone_0, on a fixture floor containing the Stag room. Follow the EchoGrottoMp/EchoAutumnMp pattern. Cover:
- each peer turns a different drum, and both see all three;
- a wrong state does nothing;
- the correct state resolves once, even with a double press in the same tick;
- a late joiner sees the open seal, with no replay;
- look isolation (one peer inside, one in a neighbour room, then swap) and the sun check with the Lobby sun;
- door fades, luma < 20/255;
- wait about 1 s after a teleport before a client interacts.

## 3. Evidence
- validate 12/12 and the temple sweep;
- walks;
- Play cost;
- offline puzzle test;
- legacy hashes 600/600;
- a same-pose before/after sheet (door_S, door_N, hero, shore_read plus its grayscale, lake edge, meadow, a shaded stone from the north);
- two-peer films and state text files.

Write evidence/B8b2/PROGRESS.md after every step, and commit_paths.txt (bare paths, no BOM, no frame folders, step logs included or deleted). Delete superseded drafts. Add new traps to the skill's references/room-traps.md, and update its status table.
