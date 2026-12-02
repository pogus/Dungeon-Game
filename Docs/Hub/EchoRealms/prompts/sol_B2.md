
# Package B2: ground, paths, water and scatter baker
Run B2 as scoped in PHASE_B_PACKAGES.md. Build it as a REUSABLE, biome-agnostic capability (later used for forest, cave, autumn, meadow, desert dunes, snow, mushroom forest, underwater floors): inputs are data (height sources/masks, path splines, water declarations, scatter rule sets referencing any prefab set), not hardcoded forest logic.
Must prove on the BakeFixture at 80 m scale:
- deterministic: two bakes -> identical manifest hash; seam-sharing chunks, continuous collision (capsule casts across every chunk seam, 0 gaps);
- paths: graded to <= the CharacterController's walkable slope, flat collars at sockets, no scatter on path margins;
- scatter grounding: every instance's base sampled against the collision surface (report max gap/penetration per rule), slope/height/mask filters, GPU-instanced or LODGroup-ready output, density budget per m2 reported;
- water: a stream with banks via the existing WaterSpline/fitted-shore technique (copies of shaders/materials, never edit the hub ones), shallow walk-out-safe;
- at least one fitted cave section (overhang/ceiling) to show non-heightfield geometry plugs in;
- a real PLAYER_master walk along the fixture path both ways (no stalls), and screenshots of the fixture from 3 angles with Claude-visible labels.
Report bake times, tri counts, collider counts and memory.
