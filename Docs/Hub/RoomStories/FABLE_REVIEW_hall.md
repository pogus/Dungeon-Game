# Fable review: Hall of Missing Faces (job bc218f20..., v01)

Fable, 2026-11-29. Read-only review of the Opus build against my brief (FABLE_DESIGNS.md B3, plans/NOTES.md).
Sources: HALL_BUILD.md, `captures/hall/final_*.png`, `route_07-before-gold-band.png`, `HallOfFacesCandidate.cs`, the plan JSON, the concept and quality reference.

## Verdict: PARTIAL. The logic ships; the story does not show yet.

| Brief item | Result | Why |
|---|---|---|
| Entrance view | **FAIL** | `final_entrance` is an empty warm corridor of piers and torches. No statue, no face, no sunbeam, no stair, no lit urn is in frame. The bay dividers (x 3.8..8 and -8..-3.8, 6.2 m tall at z -13/-7/-1/5/11) hide every bay from the aisle axis. A player walking socket to socket never learns the room has a story. |
| Meaningful action | PASS (logic), WEAK (felt) | Two controls, no wrong presses, prereq gating, audits and the real-controller route all PASS. But the band is now at E -4 (my plan had it at E +2, next to the stair), and **divider 2 at z -1 is a solid wall between the band and the grille**. You touch the band and nothing visible happens. |
| Visible payoff | PARTIAL | The grille opening and the lid/face exist and work (`final_grille_open`, `final_payoff`). The matched "from the statue niche looking at the alcove" before/after pair was not made, and cannot be made today because of the divider. The kept face reads as an egg with box eyebrows popping out of a jar, not as the face that was cut from these statues. |
| Wrist ornament links statue to carving, readable from where the player stands | HALF | The **colour** link works: the gold cuff in the sunbeam (`final_clue_gold_band`, `final_interaction`) plus the gilded glyph over the grille (`final_clue_carving_aisle`) plus the gold urn band. The **shape** link does not: the cuff glyph is 0.12 scale, dark on gold and mostly behind the crossed forearm. From the balustrade (where the player stands to press E) you see a gold crescent, not `ring_branch`. The balustrade glyphs sit at y 0.52, knee height, in the same dark incised material for every statue. |
| Missing faces read as deliberately removed | **FAIL** | The scar is a smooth, slightly raised pale ellipse (ScarMesh, z .137..149, `Hall_FreshChisel` cream). Lit, it reads as a blank mask or an unfinished model (`final_clue_gold_band`). Dark, it reads as a flat brown patch (`final_clue_wrong_statue`). There are no gouges, no broken edge and no stub of a nose or brow. Nothing says "someone did this". The chips on the plinths are the only hint, and they read as rubble. |

## What works

- **Puzzle integrity is excellent.** Correct 2 / incorrect 0, brute force 2, lid hidden until the band is touched, no Climbable colliders, grille bypasses checked, the floor audit passes on 3 seeds, the 23-stop real-controller route passes, and the "no prompt on the wrong statue" check (`expectNoPrompt`) is a good new tool. Keep all of it.
- **The sunlit keeper is the best image in the room.** `final_clue_gold_band` has a warm statue in a pale column, a gold cuff catching light and the dark carved walls around it. This is the room's poster shot. It should be visible from the aisle (issue 1).
- **The gilded glyph over the grille** reads from the aisle floor (`final_clue_carving_aisle`), in gold, lit, with a clear silhouette. It does the clue work that the barred window can't, so it was the right call.
- **Lighting discipline:** steady lights only, IndicatorFade on the face, and an honest flash analysis of the walkthrough. Good.
- **The toppled keeper as a stump plus a body in the aisle** is right for the story (even though it doesn't read at entrance distance yet).
- **The build doc is honest.** Its "Look gaps" list matches what I see, which made this review fast.

## Issues (ranked)

### 1. FIX FIRST: the bay dividers hide the statues from the aisle and hide the grille from the band
- **View:** `final_entrance` (eye 0,1.7,-13.6) shows no keeper. From the E -4 plinth, the grille at (5.5..7.5, 3.6..7, 9.7) is behind `Theme Wall E bay divider 2` (centre 5.9,3.1,-1, size 4.2 x 6.2 x 0.6).
- **Visible feature:** solid 4.2 m deep bay walls. From the entrance, the ray to the sunlit keeper (6.5,1.2,-4) crosses divider 1 at about x 4.5, z -7.
- **Why it matters:** the player gets no entrance hook (faceless row, sunbeam, lit stair) and no consequence at the moment of action. Touching the band feels broken until they walk 14 m and look. This one change repairs two of the three brief pillars.
- **Fix (about 20 min):** in `Polish()`, after the plan pieces load, shrink every `Theme Wall [EW] bay divider N` to a pilaster. Set the scale x to 1.0 and the centre x to ±4.3 (so it spans 3.8..4.8, behind the 3.4 pier). Keep the height at 6.2. The bay vault boxes stay as they are (they rest on the outer wall). The plinths then form a continuous 1.2 m terrace per side, which is harmless: only E -4 has a control, and the E2 steps already give stair access. Then:
  - Add a capture `band_before` / `band_after` with eye (6.0, 2.9, -4.6), target (6.5, 5.3, 9.7), FOV 50, before and after "Touch the gold band". This is the matched pair from the brief.
  - Re-shoot `final_entrance`, and nudge the target to (2.0, 2.4, 0) so the east run and the sun column sit right of centre.
  - Re-run the UnresolvedRouteCheck and StudioRouteCheck (the plinth tops are now connected, so confirm no new reach onto the alcove west face at x 3.2, sill 3.75).

### 2. The faces read as blank, not as chiselled off
- **View:** `final_clue_gold_band`, `final_interaction` (smooth cream oval), `final_clue_wrong_statue` (flat brown oval).
- **Visible feature:** ScarMesh is a smooth 2-ring ellipse fan that sits slightly proud of the hood.
- **Why it matters:** the room's premise is that someone erased the keepers. If the player reads "unfinished statue", the kept face in the urn means nothing.
- **Fix (about 30 min), all in `ScarMesh` and `Polish()`:**
  - Push the centre vertex back to z .118 and keep the rim at about .14, so the oval is a **dish recessed into the face**, not a plate on top of it.
  - Raise the jitter from .22 to .45 and use 9 outer points, so the outline is a **jagged, broken** edge.
  - Add 5 to 7 thin `incised` boxes (0.012 x 0.10 x 0.01) inside the dish at random angles ±35° from vertical. These are chisel strokes.
  - Leave one **stub of the old face** on the top edge: a 0.07 x 0.025 x 0.03 brow fragment at (0, 2.19, .14) in the statue stone material, on 3 of the 6 keepers, so the player sees "there was a face here".
  - Darken `Hall_FreshChisel` slightly toward (.78,.70,.58) so it still reads as fresh-cut stone without glowing like a mask.
  - Move the existing chip pile to directly under the face, on the plinth at (k.x ±0.35, 1.2, k.z), so face and debris read together.

### 3. The cuff glyph is unreadable from the balustrade, and the balustrade glyph sits at knee height
- **View:** `final_interaction` (eye 4.3,2.65,-5.6) and `final_clue_gold_band`. You see a gold crescent on the wrist, half behind the forearm. `route_07-before-gold-band`: the balustrade glyph is a faint dark mark near the floor.
- **Visible feature:** the `Band glyph` is at scale .12, outward vector (.25,.55,1) in statue space, with dark `incised` material on gold. The `Balustrade glyph` is at y .52, scale .4, in dark `incised` for all six statues.
- **Why it matters:** the brief's link is a **matched mark**, not just "the gold one". Players who compare shapes (and co-op players describing what they see) need the shape legible from where they press E.
- **Fix (about 20 min):**
  - In `Cuff()`, raise the glyph scale to .2. Change the outward vector to (0, .35, 1) so the glyph faces the statue's front, which looks down the aisle at yaw -90. Move it to `at + outward * .115`.
  - For the gold cuff only, put a 0.16 x 0.16 x 0.005 dark bronze plate behind the glyph, so it reads as a dark inlay on gold.
  - In `BalustradeGlyph()`, raise y from .52 to .72 (the top band of the 0.95 balustrade, in view while walking). Use `gold` for `GoldKey`, so the aisle face of E -4 echoes the gilded header over the grille.

### 4. The kept face looks comic and does not match the statues
- **View:** `final_payoff` (eye 5.9,5.25,10.4), `final_payoff_wide`.
- **Visible feature:** a bald egg with box brows angled -12° (it reads as a frown) and slit eyes. It sits on top of the urn rim at urnBase + (0, 1.1, -.02), like a head popping out of a jar.
- **Why it matters:** this is the emotional payoff, "they erased the faces, but someone kept hers". The player has to recognise it as **one of the keepers' faces**. A hoodless egg breaks that link, and the jack-in-the-box pose undercuts the moment.
- **Fix (about 30 min):**
  - Build the face from the keeper itself. Make a mesh from `KeeperMesh(0, 2.55, true)` keeping only vertices with y > 1.75 (hood and head). Scale it 0.55 and put the existing features inside the hood opening at local z about .13.
  - Seat it **in** the urn mouth at urnBase + (0, .78, -.04), tilted -15° x, so the hood rim and face rise just above the lip. Leave the yaw at 180 (toward the stair).
  - Flatten the brow tilt from -12° to -4° and lift the brow 0.006 to give her a calm, closed-eyed expression.
  - Keep the IndicatorFade glow.
  - Re-shoot `final_payoff` from the stair head (6.6, 5.25, 8.6), so the face is seen as the player first sees it, through the open grille.

### 5. Everything is orange, so gold doesn't stand out
- **View:** every capture, most clearly `final_entrance` and `final_overview`.
- **Visible feature:** pier torches retinted to (1,.68,.42) at 2.2 / 5.5 m on orange temple stone. The cool fills (1.8 and 1.4) do not register.
- **Why it matters:** the whole clue chain is "find the gold". On orange stone under orange light, gold is just a brighter orange. The sunlit statue should be the only warm-gold pool in a cooler hall, as in the concept.
- **Fix (about 10 min):**
  - Set pier torches to intensity 1.3, range 4.5.
  - Set `Aisle high cool fill` and `... north` to 3.2 / 3.0, colour (.55,.66,.9).
  - Add one more cool fill at (0, 8.8, -11) for the entrance run.
  - Leave the sun spot, the gilded glyph glow and the alcove lamp as they are.
  - Re-check the walkthrough luma: the change is static, so it cannot cause flicker.

### 6. The roof breach reads as a white light-box, and the shaft is invisible from the aisle
- **View:** `final_overview` (the top edge is a flat overexposed white rectangle); `final_entrance` (no beam visible).
- **Visible feature:** `Breach daylight` is an unlit quad at (1,.93,.78) at y 9.93. `Sunbeam shaft planes` alpha is .04.
- **Why it matters:** the sunbeam is the in-world pointer to the one statue that matters. From the aisle the player should see a beam falling into one bay, not a lamp in the ceiling.
- **Fix (about 15 min):**
  - Tint the sky quad to (.72,.82,.92) (sky, not a bulb) and drop it to y 10.6, so the breach lips frame it.
  - Scatter 2 or 3 `ST_Env_Tree_Roots_01` or vine clutter over its north and west edges.
  - Raise the shaft alpha to .08, keeping the camera-distance fade so it doesn't fog the close-up.
  - Add a 1.2 m warm floor pool where the beam lands: a spot at (5.6, 6, -4) aimed down at (5.6, 1.2, -4.2), intensity 8, angle 30, steady.

## Not reviewed
- No human play-test, and no multiplayer. Fix 1 changes reachability on the plinth terraces, so re-run both route checks after it.
