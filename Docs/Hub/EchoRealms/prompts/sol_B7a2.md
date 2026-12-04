# B7a2: Crystal Grotto art pass ("make it read as a magical crystal cave in one glance")
State: commit dddc6b5 (B7a v04). Every B7a check passes, but the coordinator's review of evidence/B7a/contact_sheet.png found that the room reads as a big, dark, empty grey hall:
- the strata read as horizontal wallpaper stripes;
- the crystals are few, small and dim;
- the floor is a flat grey plane;
- the pool is a pale oval with a rectangular wet bank.

Quality matters more than speed. Keep everything that passes: route, doors, seam reveal and its sightline sweep, camera volume, water exits, budgets.

**Art direction** (from the coordinator; follow its intent, and adjust if your captures show a better result):
- **Palette.** Shadows are deep indigo/violet (#1b1636, #2c2350) rather than neutral grey. The main light is turquoise/cyan crystal light (#3fe0d0, #8ff6ff). Add one warm counter-accent (#ffb35c): a few amber crystals and/or a single soft daylight shaft from a high crack in the vault. A shaft plane must use camera fading (skill trap) and must never wash the screen.
- **Focal point from the south door.** A hero crystal formation 8–12 m tall, behind or beside the pool, that lights the far wall. Frame the view with hanging stalactites and 2–3 stalagmite columns. Make the entrance mouth a rough rock arch so the first frame has foreground, middle and back.
- **Strata.** Break the uniform bands into chunky, tilted ledges that undulate. Vary their thickness and shift the hue (violet to blue-grey to a faint teal where they're wet). The ledges should catch the crystal light on their top faces.
- **Ground.** Uneven, with low terraces (travertine-style rim steps) leading down to the pool, wet darker stone near the water, scattered small crystal shards, and patches of softly glowing lichen or moss. Plants and lichen are fine; no creatures.
- **Pool.** A curved, organic bank instead of the rectangle. Light it from below (submerged crystals) so it glows turquoise. You can add a caustic shimmer on nearby rock, but only very slow and low-amplitude (no-flashing rule: no flicker, period ≥ 4 s).
- **Crystals.** Many clusters in 3 sizes, gathered into groups rather than evenly sprinkled. Emissive with bloom, a cooler emission near the door and brighter towards the hero formation. Lights stay inside the footprint, and the count stays reasonable.
- **Atmosphere.** A faint haze, using fading planes or the per-room fog if it works now. Check the B6b note that fog may be stripped.

**Tools.**
- Model in Blender through MCP (it is live; load the blender skill first): hero crystal formation, stalactites, stalagmites, rock arch, terrace rims, and the re-shaped strata.
- Stylized low-poly, matching the Grove's toon look.
- Use URP Lit-compatible materials.
- Keep everything in PostBuild / CrystalGrottoBuilder so a rebuild reproduces it.

**Evidence.**
- Same-pose BEFORE/AFTER pairs at ≤ 960 px for all five B7a shots, plus a new "first frame through the south door" hero shot.
- A contact sheet.
- Validate 12/12 and SeamSweep (0/71 main route at both eye heights, reveal spur > 0).
- Both walks, with luma < 20/255.
- Play cost within budget.
- Legacy hashes 600/600.

Judge each iteration critically: does it read as a magical crystal cave from the door, at phone size? At least 2 iterations.

Also close B7a issue 1 if cheap: add a directional light to the play-test fixture only, and show that no sun leaks in.

Write evidence/B7a2/PROGRESS.md and commit_paths.txt (bare paths). Update the LEDGER and the skill traps.
