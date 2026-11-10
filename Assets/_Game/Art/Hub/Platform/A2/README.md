# A2 - the platform becomes the temple forecourt (2026-11-10)

Builder: `Assets/_Game/Scripts/Editor/Hub/PlatformA2.cs`
- **Tools/Reliquary/Hub/A2 Build forecourt + energy** (idempotent: rebuilds only `A2_Forecourt`, `A2_Colliders`, `A2_Energy`)
- **A2 Walk tests** (9 CharacterController routes)
- **A2 Render layout options** (side-by-side of the three options, run it with the archive restored for a clean picture)

**Do NOT run the old "P1 Build Platform" menu any more.** It destroys `P1_Platform`: the sockets and P7 wiring, the A2 shift and this layout.

## What was wrong
- The square dais sat 2 m off the temple axis and was narrower than the 14 m temple stair. A 5 m path squeezed through a gap in the wall to reach that stair.
- The round plaza and the square dais almost touched, so they read as two separate platforms.
- On the east, two 2 m flights were copies of the House_18 steps with a wall between them.

## Chosen: option 1, a single forecourt
- **Root shift.** `P1_Platform` root moved by local (-2, 0, 0). The altar, pedestals, sockets and rune floor now sit on the temple axis.
- **Forecourt.** `A2_Forecourt/Forecourt_Top` is x +-7.1, which equals the temple stair width. It runs from z -7.1 to z 9.9, where it meets the first temple tread. The north side has no wall, so the forecourt flows straight into the temple stair.
- **West stair.** One wide natural-stone stair, z -5..3, with 7 treads and a rise of 0.156 down to plaza level. Where the plaza rim is further away, a flagstone apron (`Plaza_Apron`) fills the gap.
- **East stair.** One wide stair from the same generator, z -5..3, rise 0.17, run 0.45. It is adaptive: 15 treads, running on until the lowest ground across its width is reached. There is no wall in the middle. Each tread is 2-4 slabs with seeded height (+-1.5 cm), nosing (+-4 cm) and 3 cm joints. Cheeks are carved stone.
- **Walls.** Low mossy walls run on the south side and on the east and west sides (except at the stair openings), with posts at the corners and openings.

**Archived (disabled, nothing deleted):**
- `P1_Platform/_Archive_A2`: the old `Shell`, `Colliders`, `Stair_Glyphs` and `Radial_Beams`.
- The House_18 step copies: `VALLEY_Reclaimed/Buildings/hut_17/House_18_Village_HerbalistHut_Clay/H_StoneSteps/GameObject` and `GameObject (1)`.
- `P6_TempleAwakening/Conduit_wave`: the black line.

## Energy (no blue while dormant)
`A2_Energy` (`PlatformEnergyA2`) has three renderers, about 1.8k verts in total, on shader `Reliquary/Hub/EnergyFlow`. It is additive, and every vertex carries its own arrival second in uv1.x.

`TempleAwakeningP6.Evaluate` calls `platformEnergy.Evaluate(s, idle)`. The look is a pure function of the P6 clock:
- dormant draws nothing;
- reverse (2x) retracts the energy in exact reverse order;
- the only periodic term is a 0.11 Hz shimmer (+-12 %).

Timing (P6 seconds):

| Part | Arrives at |
|---|---|
| Pedestal veins, pedestal to centre (organic, with branches) | 0 to 1.8 s |
| Centre disc, rings and diamond glyphs, growing outward | 1.8 to 2.9 s |
| Border lines and glyphs | from 1.6 s |
| Temple vein, centre to door (follows the forecourt, treads and risers) | 2.0 to 8.4 s |

The border enters next to each pedestal and travels both ways round the 6.2 m square and its corners at about 2.6 m/s. A seeded per-cell lag of up to 0.35 s breaks up the front. The north side lights last, at about 5.4 s.

Other changes:
- `OrbAltar.runes` is empty now, because the altar lit the whole floor at once. `beams` keeps the 3 pedestal glyph rings. OnAllFilled and OnNoLongerFilled are unchanged.
- `RuneSquareSet.dormantGlow` is 0.3 -> 0 on the scene instance, so the temple wall conduits are no longer cyan while dormant. They still fade in together at 8.5-15 s, not as a travelling front.

## Options not chosen, and how to switch
Render: `Docs/Hub/Overnight/reports/A2/layout_options.png`. Columns are options 1, 2 and 3 (white tally top left). The top row is the top view, the bottom row a 3/4 view. The green line is the player route.

**Option 2: a raised round dais inside the plaza, with pedestals on its edge.**
- Rejected: the plaza centre has the fountain and the stalls.
- Its altar is about 40 m from the temple door, so the conduit becomes long and runs over open grass.
- It still needs a long causeway to the temple stair.

**Option 3: keep the square and add causeways to the plaza and the temple.**
- Rejected: the plaza centre is not on the temple axis, so the route needs an L-bend.
- The "two platforms" problem stays.

**Back to the pre-A2 layout:**
1. Delete or disable `A2_Forecourt`, `A2_Colliders` and `A2_Energy`.
2. Move `Shell`, `Colliders`, `Stair_Glyphs` and `Radial_Beams` from `_Archive_A2` back to their old parents (`Stair_Glyphs` and `Radial_Beams` go under `RuneFloor`).
3. Move the root by local (+2, 0, 0).
4. Re-enable the two House_18 step copies and `P6_TempleAwakening/Conduit_wave`.
5. Put `Rune_Lines`, `Rune_Glyphs`, `Stair_Glyphs` back in `OrbAltar.runes` and `Radial_Beams` in `beams`.
6. Set `RuneSquareSet.dormantGlow` back to 0.3.

The scene backup from before A2 is `Docs/Hub/backups/Lobby_scene_20261110_A2_pre.unity`. It is not committed, and you should never load it over newer hand work.

To try option 2 or 3 for real, build on this layout with a new builder. The blockouts in `RenderOptions()` give the dimensions.

## Checks done (editor, not Play)
- Walk tests: 9/9. They cover plaza to west stair to forecourt and back, both stair edges, forecourt to temple stair top and back, forecourt to east stair to road and back, and the full plaza-to-temple procession.
- P6 reverse hash: equal.
- P6 walk tests: 6/6.
- Console: 0 errors.
- Renders: `reports/A2/before_*.png`, `after_*.png`, and `lit_<s>_*.png` at s = 1.0, 2.6, 4.5 and 9.5.
