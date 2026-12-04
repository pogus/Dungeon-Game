
# B5b-3: Grove art pass on the B5b-2 pieces (v02)
State: commit 0c001fe. Validate 11/11. SetPass 82, tris 597,628 of 600k: ONLY 2.4k spare, so cut before you add. Read evidence/B5b2/PROGRESS.md and LEDGER ER-54..59. Before each Play step, check that no ConnectionApprovalDialog is open. If one is, do the Edit-mode work and report.

Claude's review of the B5b-2 frames: the mechanics are good, but the art is greybox.

1. **Tri budget first.** Free about 40k tris: plant density (beds/understory/grass), LODs on clumps, or crest woods. Re-measure.
2. **Survey stone.** It is a plain textured cube. Make a Blender model: a weathered low survey stone or bollard with chipped gauge marks, a worn press plate and a mossy base, grounded with scree. Keep the same collider and interaction.
3. **Shrine.** The housing is a box with a hole. Make a carved recess set INTO the rock face: an arched or rough-cut opening, dressed temple stone inside, a latch that reads at a glance, and a niche reward that is visible from the follow camera (not hidden behind the player). The camera framing at the latch must show the slab and the niche.
4. **Reveal.** It reads at 6 m but is faint at the ~9 m follow camera. Make the lines bolder and larger and add a little more contrast. Keep the slow fades and no flashing (luma < 20/255).
5. **West inlet pillars (ER-49).** They still clearly hang in the B5b-2 frames. Replace them with rock that rises from a wide grounded base and has no rounded bottom tip, or move or remove them. Prove it at player height in Play.
6. **Re-check.** Delete v02-built.json, then rebuild, PostBuild, full validate (11/11) and Play cost (budgets). Capture before/after from the same cameras for the stone, the shrine (closed and open), the reveal and the inlet. Record one short walk past the stone and the shrine (mp4 plus luma). Update PROGRESS (evidence/B5b3/), LEDGER and commit_paths.
