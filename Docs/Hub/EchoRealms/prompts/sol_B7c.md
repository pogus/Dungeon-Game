# B7c: Grotto art finish (small, focused)
State: commit 9965ff1 (Grotto v13; puzzle and two-peer PASS). Fix only the four art weaknesses B7b reported. Do not touch the puzzle logic, LevelSession, or the shared code.

1. **Strata.** The wall rock layers still read as horizontal stripes and rings. Break them with:
   - vertical fractures and slumped blocks;
   - layers that dip and pinch out (not concentric rings);
   - occasional crystal veins in the cracks;
   - darker undercuts, and wet streaks running down.

   Model in Blender MCP if needed. Judge at the pool and crystal_light poses.
2. **Door view.** At the real 1.75 m eye in the south doorway, the left arch pillar hides part of the hero crystal. Move or slim the pillar, or shift the hero, so the hero is fully visible from the doorway, with the arch still framing it.
3. **Solved look.** At the top, the solved hero goes near-white. Keep the colour: cap the emission so the brightest channel stays below ~0.9 with the hue kept (cyan, not white), and check it on the commit film frames.
4. **Resonator readability.** Make the resonators larger (or raise them on a plinth) so the tone shape reads from the follow camera at ~6 m, while still respecting the reach rules.

Then run:
- the full validate (12/12) and SeamSweep;
- the offline puzzle test, plus one two-peer smoke run (solve once, both peers see it);
- the Play cost;
- legacy hashes 600/600;
- before/after quad sheets at 960 px for: hero_door at the 1.75 m eye, pool, crystal_light, a resonator at 6 m, and the solved hero.

Write evidence/B7c/PROGRESS.md and commit_paths.txt (bare paths, no BOM). Do not commit raw frame folders. Encode them to mp4 or a contact sheet, then delete the frames.
