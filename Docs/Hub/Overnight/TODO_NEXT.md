# What is left (2026-11-08 22:40) - Dungeon-Game hub

Done and merged to main today: roof colliders, 21 networked doors (E key, Esc-gated), door leaves fitted/rotated, river cut at the waterfall foot, foam capped, shore flood, new waterfall particles, interiors, user's hand fixes (stairs, bridge colours, pavilion, props).
Verified by the user: doors work. Floating props mostly fixed by hand (user verifies new props himself, do not spend effort).
Dropped by the user: functional windows (too much now), floating-prop sweep, pavilion, bridge colours.

## A. ASTRA at night (design/judgement, small windows; chain: bash C:/Users/pontu/Tools/reliquary_night.sh 08:00)
1. N3 water shader (briefs/N3_water_shader.md): waves/ripples, clearness, fresnel, glint. Shader+material files only (PondWater2 copy). Safe first.
2. N1 centre platform (briefs/N1_platform.md): rebuild the mid platform: aligned stairs, nicer shape, magical runes that can light up, 3 pillars with orb/diamond sockets, beam through the floor to the temple when all 3 filled (OrbAltar.cs API, default OFF). Needs the platform identified; else NEEDS_USER_INPUT.
3. N2 temple bridge (briefs/N2_bridge.md): stone or stone+wood temple-style bridge replacing B1_timber_Crafted_F (kept disabled as backup).

## B. OPUS / Claude meanwhile (daytime, one writer rule: check Docs/Hub/UNITY_WRITE_OWNER.txt before any scene write)
1. REMAKE THE RIVER MESH (Opus, the hard one): new mesh from the waterfall foot (WaterSpline_new ends ~(-32.3,60.7,371.4)) down to the river's end only; no waterfall parts; full cover of every wet area incl. under bridges/jetty; smooth shoreline (cut at the real water/terrain contour at 0.25-0.5 m resolution + Chaikin smoothing, no 1 m staircase, no gaps); watertight; per-vertex data for the shader (shore distance in color.g as now, depth, flow). Generator Assets/_Game/Scripts/Editor/Hub/ValleyRiverV3.cs (rebuild-safe, run ApplySurfaceOnly twice -> identical hash). Fix the light checker squares seen inside the water. Before/after screenshots top-down + 1.7 m at 6+ spots incl. the user's problem spot near the north bridge. User judges.
2. Door variants (Sonnet): a split double-door (two leaves, one opens left one right) for houses using the carved double-door art, plus a second door prefab with single-leaf art for the other house types, so not every house has the same door. Keep HouseDoor networking (one HouseDoor per door or per pair), capsule test 21/21, Esc gating.
3. Window alignment (Sonnet): the window prefab sits in a square opening: either remove the window prefab and keep the plain square opening, or swap in a better-fitting window prefab, aligned. Not functional windows.

## C. Small checks for the user in Play mode
- Two clients: door opens for both, late joiner sees correct state (PurrNet scene objects: no PurrSceneInfo found, may need setup).
- Esc then E: no door interaction while paused; prompt hidden.
- Waterfall particles live (intensity/size), foam band thickness, black outline lines through water (outline feature event 550 vs 450: leave unless the user says).
- Dungeon doors (door.cs) are still not networked.

## D. Old leftovers (low priority)
Package F: eastern folded terrain; one Play UDP bind error; light checker squares on terrain beside the water.

## Rules that stay
One scene writer at a time. Archive, never delete. The user's waterfall (WaterSpline_new, SplineRiver/SplineWaterfall shaders, waterfoam* + *_USER_ORIGINAL) is his: never edit. No flashing/flicker. No military themes. Look at renders before saying done. Backups: Docs/Hub/backups (new ones are local only, not in git).
