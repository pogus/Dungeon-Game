
# B5b-2: Grove survey-stone reveal, shrine and audio (v02)
State: commit 7d8205b. Validate 11/11. Play cost is within budget (SetPass 98, tris 582k). Read GROVE_PLAN.md, the "Routes, water and shrine" and "Reveal and payoff" sections, plus the evidence rows "Shrine before / open / reverse" and the acceptance list. Also read the end of evidence/B5b1/PROGRESS.md and LEDGER ER-46..53. Before each Play step, check that no ConnectionApprovalDialog is open. If one is, finish the Edit-mode work and report.

0. **Quick wins first.**
   - (a) Atlas or merge the tree materials for SetPass margin (about -28 measured).
   - (b) Make one joined Blender piece for each door surround (cliff + bridge + cliff), so the far skyline no longer reads as a row of separate stones. Use the existing grove_rock_lib.py pattern.
1. **Survey stone at (-29,+11)**, at the end of the dry maintenance track from the bridge approach:
   - E-press gives a visibly grounded response within 0.4 s (press or displacement >= 0.25 m, or an instant cut-line).
   - Then one slow ripple runs over a bounded section of the rock face. It exposes dressed temple joints and a directional engraving aimed at the shrine recess.
   - The lines hold long enough to read, then fade slowly. There must be NO flashing: frame-to-frame luma < 20/255 and fades >= 1.5 s.
   - The reveal is cosmetic and local to each peer, and can be repeated.
   - Physical geometry stays solid.
   - Fit the view cone so the rune is visible from the control.
2. **Shrine at about (-24,+15)**, in an interior stone recess:
   - The E draw-latch goes through `TempleRoomAction` (the existing authoritative path; read how existing rooms use it).
   - A press is visible by 0.4 s, then the slab opens slowly and settles.
   - The reward is a lit inspection niche with a carved survey record and an illuminated water gauge. No inventory and no creatures.
   - The state persists for a late join on the same floor (follow the existing LevelSession pattern).
3. **Audio:**
   - Ambient bed: wind, leaves, stream near the water, birds-free or very sparse birdsong.
   - Use existing project audio or CC0 sources, with the provenance recorded.
   - Keep it room-local, so it does not leak into neighbouring rooms.
   - Stone and slab SFX.
4. **Evidence:**
   - Shrine before/open/reverse captures.
   - One continuous walk with the survey-stone and shrine detours (mp4 >= 24 fps plus luma CSV).
   - Reveal timing CSV showing the 0.4 s response.
   - Full validate 11/11.
   - Play cost re-measured.
   - Update PROGRESS, LEDGER and commit_paths.
