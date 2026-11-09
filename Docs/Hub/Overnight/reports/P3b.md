# P3b - temple reliefs, braziers, vines (2026-11-10, Opus)

Scene `Lobby_scene`, under `TEMPLE_Expedition/P3_TempleDetail/{P3b_Reliefs, P3b_Braziers, P3b_Vines}`.
Builder `Assets/_Game/Scripts/Editor/Hub/TempleDetailP3b.cs` (seed 11092). Details and undo: `Assets/_Game/Art/Hub/Temple/README.md`.
Verification: compile + editor camera renders only, NOT a play-test. Console 0 errors after save.

## Vertex counts
| Feature | Verts |
|---|---|
| Relief panels (32) + rune columns (4), 4 meshes | 720 (20 per slab) |
| Frieze strips (8), 4 meshes | 160 |
| Extruded silhouettes (2 masks, sun, moon, 2 serpent heads), 1 mesh | 1990 |
| **Reliefs total** | **2870** |
| Braziers 2 x 265 (stone + embers) + 2 x 12 (flame cards) | 554 |
| Moss patches (46), 1 mesh | 368 |
| **Braziers + moss total** | **922** |
| Vines: 76 hanging + 10 corner climbers (Front 1058, Back 1866, West 1472, East 1468) | **5864** (budget 6000) |

Textures: panel atlas 3072x2560 (H + N), frieze atlas 2048x2048 (H + N). 2 point lights (1.6, range 7, no shadows).

## Reliefs
32 Flux Schnell grayscale reliefs (768x1024, seeds 31100-31131), one per panel, no repeats:
serpent, eagle, jaguar, fish, deer, sun, moon, priest, offering, monkey, turtle, frog, owl, tree, mask, dancer, farmer, hummingbird,
crocodile, star map, bat, scribe, butterfly, rain spirit, heron, spider, elder with children, fox, lizard, parrots, tapir, mother and child.
Front gets serpent, jaguar, eagle, mask (tier 2) and priest, dancer (tier 3). 8 friezes (seeds 31200-31207): procession, animals,
harvest, musicians, river, birds, builders, sky. Processing: grayscale, median + blur, percentile stretch, soft 5-level posterise,
Sobel normal. Sources + seeds.csv in `Assets/_Game/Art/Hub/Temple/Reliefs/Source~/flux/`.
Shader `Reliquary/Hub/StonePanel` = copy of the hub stone + `_PanelNormal`/`_PanelHeight` on UV0 (Hub_StoneCarved untouched).

## Renders (reports/)
Before: `P3b_before_{front,34,wide,back}.png`. After: `P3b_after_{front,34,relief_close,vines_close,wide,back}.png`.
What I saw: the panels read clearly at eye height (serpent, jaguar, eagle, mask, priest legible from the plaza); the friezes are
legible on tier 4 from the side. Vines now show on the plinth, the tier-1 corners and cornices; braziers with small warm flames flank
the stair. The temple keeps its shape; only detail was added.

## Imperfect
- Guardian masks sit over the tier-1 conduit line between two RuneSquares (line passes behind them).
- Sun, moon and masks get busy under the outline from 30 m+; the serpent heads are simple.
- Vines are static and still fairly sparse in the wide shot (budget ~85 vines); dark leaves on mossy stone.
- Back faces are in shade; back panels/frieze barely read in the current light. The back camera had to go high (trees).
- No play-test: walk past the braziers (collider) and look at the flames in motion (should be a calm sway, no flicker).