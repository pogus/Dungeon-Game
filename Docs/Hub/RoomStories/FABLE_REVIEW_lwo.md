# Fable review: The Last Way Out, v2 (PolishV2)

Fable, 2026-11-29. A read-only review. I judged the v2 Play-camera captures (`captures/lwo/v2_*.png`) against the first pass (`captures/lwo/*.png`), the concept `concepts/05_Last_Way_Out.png`, the quality bar `00_Veilroot_quality_reference.png` and my plan (`plans/LastWayOut_plan.json`, `plans/NOTES.md`). Room coordinates below come from the plan: the gate wall sits at z 0, the outer (Kiva?) face looks north (z +0.78) and the inner (Ro.) face looks south (z -0.78).

## Verdict

**The structure passes. The story does not read yet.** The routes, the audit and the real-controller traversal all pass, and the lantern beat works as a mechanic. Against the brief:

| Brief point | Status | Evidence |
|---|---|---|
| Entrance view pulls you in | Partly | `v2_entrance`: the beam through the opening and the torch pool give the eye a destination, which is a big step up from the black socket in the first pass. The door leaf, which should be the hero, reads as a dim slab, and the daylight stair (the actual way out) is not visible from this side. |
| Meaningful action | Yes | Taking the lantern from the floor and hanging it on the hook lights the answer, with a slow, steady fade and no flicker. |
| Visible payoff | Yes, but weakened | `v2_payoff`: a warm pool, the lantern on its hook, "Ro." lit. The reveal is undercut because "Ro." can already be read before the lantern is hung, even from the entrance 14 m away. |
| Gate seen from both sides | Yes | `v2_gate_outer` shows the wall of calls, `v2_gate_inner` the single answer, and `v2_landing` lets you read the calls from above. |
| "Kiva?" / "Ro." as scratched or carved story | **No** | Every word is one clean serif font at one weight, set in neat rows, pale grey on stone. It reads as labels or subtitles stuck on the wall, not as something people cut into it by hand. This was the one non-negotiable in the brief. |

Not captured: the outer side looking up the stair to the daylight arch. That is the concept's main composition and the room's name. Please add a `v3_stair` capture at about (-4, 1.7, 2.5), looking toward (-10, 7, 13).

## What improved vs the first pass

- **Light has value structure now.** The first pass was evenly orange everywhere. v2 has dark ambient, pools from the sconces, a torch on the outer face and a candle pool by the door, so the eye has somewhere to go.
- **The opening has a pull.** In the first pass the opening framed a flat black socket door. Now a light beam crosses it.
- **The payoff is real.** In the first pass the wall lit up while the lantern still lay on the floor. Now the lantern hangs on its hook, the light comes from it, and the fade is steady.
- **The outer face carries a crowd.** There are 14 calls instead of 2 faint ones, so from the landing the "many people called" idea lands at a glance.
- **The text is no longer unlit TMP glowing in the dark.** It is now baked to lit meshes. That was the right technical move. The problem left is the look of the letters, not how they render.
- **The rope is visible and sags** from the bollard to the leaf. The collision fixes are done, so no stray sconce blocks the player.

## Issues, ranked

### 1. FIX FIRST: the words read as a typeface, not as scratches (both faces)
- **View / feature:** `v2_gate_outer`, `v2_landing`, `v2_gate_inner`, `v2_payoff`. All 14 "Kiva?" and the "Ro." use the same crisp serif font, the same pale grey, a near-identical tilt, and sit in a tidy grid up to 3.6 m high.
- **Why it matters:** The whole room story is a conversation scratched into stone: many desperate calls on one side, one calm answer on the other. If it looks like a font, the player reads it as UI or a level label and the emotion is lost. Clean subtitles also make the two sides look equal, when the outer side should look frantic and the inner side deliberate.
- **Fix (about 30 min, editor script):** Only 7 glyphs are needed: K i v a ? R o .
  1. Build each glyph from 2 to 4 hand-defined strokes, a polyline table in the script. Render every stroke as a thin quad, 0.025 to 0.04 m wide, offset 0.004 m from the wall. Jitter the stroke end points by ±0.015 m and the per-letter rotation by ±8°.
  2. Use two materials. The groove is stone albedo × 0.45 (darker than the wall, not lighter), matte. Add a second quad 0.01 m below each stroke in stone × 1.25 as the lit lip. The darker groove is what makes it read as cut.
  3. On the outer face, crowd the calls around the opening (x -3.5 to 4.5) at hand height (y 0.9 to 2.3). Make 3 of them large and frantic (0.6 m, ±15° tilt), let 2 overlap, and leave one unfinished "Kiv" with a long slip stroke. Keep only 2 or 3 above 2.5 m, as if someone stood on the sacks. Thin the field out toward x -6.4 and x 5.
  4. On the inner face, make "Ro." even and careful: smaller tilt (±2°), a slightly wider groove (0.05 m), and the ring-branch mark under it at 0.55 m instead of 0.45 m, so it reads as her signature rather than a key icon.

### 2. "Ro." is readable before the lantern is hung, so the reveal is spoiled
- **View / feature:** `v2_entrance` (pale "Ro." at the right of the opening, from the spawn point) and `v2_gate_inner` (clearly legible in the dark).
- **Why it matters:** The action exists to make the answer appear. If players read it on entry, hanging the lantern only brightens something they have already seen.
- **Fix:** Once issue 1's dark-groove material is in, low light will hide it. On top of that:
  - Put the "Ro." and mark meshes on their own Rendering Layer, and set that layer only on the `Hung lantern glow` light at (2.4, 1.7, -1.3). The candle pool and the sconces then cannot reveal it.
  - Move the glow 0.25 m toward the wall, to z -1.05, for a grazing angle that pops the grooves.
  - In `v2_payoff` the lit "Ro." is near-white cream and looks emissive. Cap its lit lip at stone × 1.25.
  - Pre-lantern target: at most a faint mark from 2 m away, nothing from the entrance.

### 3. The gate leaf, the hero object, is a dark slab
- **View / feature:** `v2_entrance`. The open leaf at x -1.9 shows its +x face to the player. It reads as a grey-black panel with black filigree. The `root_branch` tree carving is not readable, and nothing warm lands on it.
- **Why it matters:** In the concept, the wedged and roped door with its carved tree is the first thing you see and the clue that people fled ("wedged open so it could not close behind them"). Without it, the rope and wedge read as clutter.
- **Fix:**
  - Add a warm spot light (colour 1, 0.7, 0.45, intensity 3, range 6, angle 40, no shadows or soft shadows) at (1.2, 3.4, -5.5), aimed at the leaf's +x face centre (-1.66, 2.5, -2.6).
  - Re-emit the tree emblem as raised geometry, about 0.04 m proud, in a lighter wood or `D_Hub_StoneCarved` tinted 1.3× so the spot catches its edges.
  - Make the oak wedge at (-1.62, 0.12, -4.45) 1.5× bigger in a pale fresh-cut wood, so it reads at 14 m.

### 4. The daylight beam is cold blue and too wide, and the outline post-effect draws on it
- **View / feature:** `v2_gate_outer`. A broad pale-blue column fills the left third and hides the arch and the inner side. Outline lines show on the shaft planes, and in `v2_entrance` and `v2_gate_inner` the beam reads as a blue glass prism.
- **Why it matters:** The beam is the promise of the way out, so it should feel like sun (warm and golden, as in the concept and the Veilroot reference). Right now it reads as a cold ghost wall that blocks the main view. Outlined light also breaks the illusion that it is light.
- **Fix:**
  - Tint the shaft and the daylight spot warm gold (1, 0.88, 0.62).
  - Cut the 6 planes to 3, each 0.5 m wide instead of the current width.
  - Move the shaft objects to a layer the outline renderer feature excludes. Check the outline feature's layer mask; that is a one-line change.
  - To keep the warm/cool contrast the plan wanted, move the cool to the canal side: canal lamps at (6.0, 3.0, z) up to intensity 3.5 with a teal colour (0.35, 0.75, 0.75).

### 5. The footprints, the second story layer, are invisible
- **View / feature:** the grey specks on the floor in `v2_entrance` (right side), `v2_gate_outer` (bottom left) and `v2_gate_inner` (in the beam). They read as pebbles or debris, not feet.
- **Why it matters:** The brief tells the rest of the story through the floor: a crowd of prints out through the gate and up the stair, and one set walking back in along the canal. That single returning set is Ro.'s story, the reason she was there to answer. Without it, the answer has no author.
- **Fix:**
  - Rebuild the prints as left/right pairs of foot-shaped quads, 0.27 × 0.10 m, with a 0.65 m stride and a ±0.12 m lateral offset, at y +0.006, yawed along the path, with no colliders.
  - Use a damp-dark material (albedo 0.06, smoothness 0.75) so they catch the sconce and torch speculars.
  - Crowd: 3 or 4 overlapping trails from (0, 0, -6) through the opening, then curving to the stair foot at (-8.8, 0, 3) and up the treads.
  - Single set: one clean trail along the kerb at x 5.6 from z 12 south to z -10, heading south (in), ending at the inner face by "Ro." (3.1, 0, -1.5).

### 6. Palette and dressing are far below the Veilroot bar
- **View / feature:** the whole room is one orange-brown value range. The hanging roots (entrance top, landing) are black zigzag sticks with outlines that read as cables or lightning. The gate-outer torch is a black blocky silhouette with no visible flame. The "sacks" by the grate read as cardboard boxes. There is no green anywhere. The canal in `v2_landing` is a flat pale slab.
- **Why it matters:** The Veilroot reference and the concept both depend on warm stone, green life and teal water. Without green and teal, the room reads as a generic orange dungeon corridor, and the player gets no sense that this was a living temple.
- **Fix:**
  - Re-material the root strands with the green-tinted ivy material, or swap in `ST_Env_Tree_Roots_01` and vine prefabs at 50% of the current count.
  - Add 5 or 6 fern or leaf prefabs at the base of the gate wall (x -5, -3, 3, 5 at z ±1.2) and on the kerb at x 6.0.
  - Give the torch a small steady emissive flame mesh (no flicker).
  - Swap the sack blocks for a catalog sack or bedroll prefab.
  - Darken the canal water albedo to the teal (0.05, 0.18, 0.2) with smoothness 0.9, so it reflects the canal lamps instead of reading as a lit floor.
