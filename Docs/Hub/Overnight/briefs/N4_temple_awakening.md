# N4 - Temple awakening (Owner: Astra, 11-09) - EXPERIMENT, must be fully removable

READ FIRST: Docs/Hub/Overnight/N_PROGRESS.md and N_RULES.md, then reports/N1.md (the altar you can hook into).

## The idea (user's words, tidied)
Today the temple (Keepers Court temple, big cyan ring portal on its front, reached by the unified staircase; N1 conduit ends at the portal base (145.365, 65.081, 375.519)) shows the big portal all the time. The user wants a story: the temple first looks like an ORDINARY old temple, no big portal, only a SMALL DOOR standing open. When all 3 diamonds are put on the 3 pedestals of N1_OrbAltar (OrbAltar.OnAllFilled), this happens, slow and majestic, mythical-old-temple magic:
1. The platform glow runs (N1 already does this: 2.5 s) and the light travels along the conduit to the temple (reuse N1's conduit, extend if it stops short).
2. Rune lines light up ALL AROUND the temple, sweeping from the base upward (glyph bands on the walls, around the portal frame, along the cornices).
3. Temple pillars/obelisks RISE out of the ground around the temple front (eased, a few seconds, soft dust motes, no hard shake).
4. Stone fragments, glyph tablets and small crystals LIFT and float above the temple, slowly orbiting/bobbing.
5. The small door glows, dissolves/grows and TRANSFORMS into the big portal (the existing cyan ring portal object or a copy of it; scale/dissolve it in with eased motion, ring rotation, light shafts, soft particles).
6. A calm settled end state that can stay on forever (idle motion only: slow bob, slow rune breathing). Removing a diamond (OrbAltar completion reset) plays it gently in reverse back to the ordinary temple.

## HARD RULES (this is an experiment the user may delete)
- NEVER edit, move, disable or re-material anything that exists in the scene today, permanently. All new things live under ONE new root `N4_TempleAwakening` (plus new assets in Assets/_Game/Art/Hub/N4/ and scripts Assets/_Game/Scripts/Gameplay/TempleAwakening.cs + editor helper Assets/_Game/Scripts/Editor/Hub/TempleAwakeningN4.cs). Deleting that root and those folders must give exactly today's scene back.
- The "ordinary temple" state is achieved by the TempleAwakening component at runtime/preview only: it hides the existing big portal renderers/lights (remember their state, restore on awaken-complete or when the component is removed, and in edit mode outside preview the scene must look EXACTLY as today). Provide context menus 'Preview dormant', 'Preview awaken', 'Preview reset' that work in edit mode and always restore.
- Dormant state shows a NEW small open door (own prop under N4 root, placed where the portal base is, scaled to a person door, stone frame in the temple's material style, door leaf open) so the temple reads normal. Keep the existing temple staircase/collision walkable; the small door area must not block the player; the big portal must have no collider surprises (check what the original has and keep behaviour the same).
- Hook: subscribe to OrbAltar.OnAllFilled and the un-complete path (check Assets/_Game/Scripts/Gameplay/OrbAltar.cs; add a small public event for 'no longer all filled' ONLY if missing, additive change). Default scene state: sockets empty = dormant.
- No flashing, flicker, strobe or fast pulses, ever (user has epilepsy-grade rule): every light change is an eased fade >= 1.0 s, no frequency above 0.3 Hz. No military themes. Cartoon look with the scene's black outlines; reuse Reliquary/N1 Rune Inlay shader (Assets/_Game/Art/Hub/N1_Rune.shader, _RuneGlow 0..1) for runes; new materials for glow where needed. URP, mobile-ish cost: particle total under ~600 live, no per-frame allocations, MaterialPropertyBlocks.
- Total sequence about 12-16 s, driven by one timeline (coroutine or Update with eased curves), deterministic and reversible, cleanly interruptible.
- Networking: out of scope, but keep the state a single bool (awakened) so PurrNet sync can be added later; note it in the report.
- Do not touch house interiors, doors, roofs, user's waterfall, or N1/N2 geometry (reading and hooking is fine).

## Process (small steps, a window is ~15-20 min; log every step in N_PROGRESS.md, keep NEXT current)
1. Measure first: temple body bounds, front wall plane, the existing portal object(s) (names, bounds, renderers, lights, colliders), ground heights where pillars rise, free space around the front, conduit end. Write the numbers to N_PROGRESS.md.
2. Build in this order, each step verified by capture: (a) root + small door + dormant preview; (b) rune bands on the temple; (c) rising pillars; (d) floating objects; (e) portal transformation + particles; (f) timeline + OrbAltar hook + reverse; (g) timed captures at t = 0, 2, 4, 6, 8, 10, 12, 14 s from two cameras (front eye height 1.7 m from the platform, and wide aerial) saved as Docs/Hub/Overnight/reports/N4_t<sec>_<cam>.png, plus the dormant and end state.
3. Console must have 0 errors. Do not save the scene (Claude saves). Write reports/N4.md and 'DONE N4' in N_PROGRESS.md: what exists, how to preview, how to remove completely (delete root + folders), numbers, what is unverified (Play-mode feel, performance, multiplayer).
