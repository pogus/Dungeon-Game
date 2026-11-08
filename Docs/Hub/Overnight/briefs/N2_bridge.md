# N2 - A temple-style bridge (Owner: Astra, night 11-08/09)

READ FIRST: Docs/Hub/Overnight/N_PROGRESS.md and N_RULES.md.

## What the user wants
The current main bridge is the object 'B1_timber_Crafted_F' (scene Lobby_scene, around x=151, y=59.8, z=291; a long thin timber bridge on many posts across the river). It works but does not match the old-TEMPLE vibe of the valley. Make a nicer bridge that fits: made of stone, or stone combined with wood, with an old, ruined-temple, slightly magical feel (carved stone piers/arches, worn slabs, maybe a few carved glyph blocks or lantern posts on stone), cartoon style with black outlines like the rest of the scene. KEEP B1_timber_Crafted_F as a backup: do not delete it; disable it (SetActive false) and note its path in N_PROGRESS.md so the user can switch back.

## Requirements
- First MEASURE: B1's bounds, deck height, width, the two end positions and where the paths meet it, the water surface height at the crossing, and what the user changed by hand (he adjusted its colours so the two original bridges look like one bridge). The new bridge must connect to the same paths at the same heights, with the same walkable width or wider (>= 3 m), and a clear 2.5 m headroom for nothing: no blockers on the deck.
- Source: our library D:/GameAssets (catalog/ASSET_GUIDE.md, Docs/Hub/Overnight/assets_context.md) has stone bridge/arch/ruin/wall pieces: look for stone bridge parts first; otherwise build it from procedural parts (arched piers, deck slabs, parapet blocks) with the temple stone material from Assets/_Game/Art/Hub (see how the temple and forecourt are textured). Consider 1 to 2 supported arches and low parapet walls; keep triangle count modest (under 25k tris).
- Collision: walkable deck collider (box or mesh), parapet colliders so players cannot fall off easily, NO collider that snags the player on slab joins (flat top). Test with a CharacterController capsule (r0.3 h1.8 step 0.35 slope 55) walking the full length both ways in edit mode and report the result. Piers must stand in the water on the river bed (raycast down; no floating piers), not poke through the water surface oddly.
- No flashing/flicker; any glow is slow and subtle.
- Name the new object 'Bridge_Temple_N2' under the same parent as B1.

## Verify
Player-height and aerial views before/after (from both banks, from the water, from above), saved in Docs/Hub/Overnight/reports/N2_*.png; reports/N2.md. Leave the scene dirty; Claude saves. Do not report done unless you looked at the renders.
