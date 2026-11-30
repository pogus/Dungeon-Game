# Fable review: Keeper's Cache candidate v01

Reviewer: Claude Fable, 2026-11-28. This is a read-only review based on:
- the six captures in `captures/cache/`;
- `PHASE2_BUILD.md`;
- `route_check_all.md`;
- `KeepersCacheCandidateBuilder.cs`.

I compared them against brief B4 (FABLE_DESIGNS.md), `concepts/04_Keepers_Cache.png` and `00_Veilroot_quality_reference.png`. I did not use Unity. Coordinates are room-local, the same as the builder's: X is east, Z is north, Y is up, origin at the floor centre.

## Verdict

**Not ready for the user yet. The mechanics are right, but the clue doesn't read yet.**

The mechanics follow the brief:
- The wards run as a chain: rope, then jar, then floor seal, then grille, then chest.
- There is no brute force (blind presses = 2, and both are on the correct route).
- The chest can't be reached unsolved.
- The jar foot height of 3.45 m is enforced.
- Only the shelf stack is Climbable.
- The emblem fades in slowly with no flicker.
- The Vault tag is gone.

The room now reads as a storeroom, which the old one never did.

What it doesn't do yet is the job B4 gave it: *"the emblem is a map of the room"*. The emblem sits on the back wall inside the alcove:
- From the aisle you can barely see it.
- From the ward locations you can't see it at all.
- Its three parts (root, leaf, seed) carry no rope, jar or seal motif.
- At the payoff, the opened chest lid covers its root.

A player who finds the rope ring does so by luck, not by reading. On top of that, several surfaces render as flat placeholder colour:
- the aisle flagstones;
- the dais and arch ring;
- the torches;
- the vine leaves;
- the big storage jar.

Together these pull the frame away from the concept's warm, mossy look.

## What improved compared with before

- **Entrance view.** Before: an empty brick box with a blue door, and nothing to look at. After: stores on both sides, the shelf stack on the left, barrels on the right, a grille and arch visible at the back right, and broken jars and shards in the aisle. The "stripped in a hurry" story now reads.
- **Interaction view.** Before: a bare corner. After: the climbable stack with its dust marks and clean rectangles on the shelves, the draped cloth, the rope coil at the lower left and the deck crate. The clean-rectangle dust detail is exactly what the brief asked for.
- **Payoff view.** Before: a bare pier and a grey slab. After: an arched alcove with torches on both jambs, a two-step dais, the chest and a glowing emblem. The composition is close to the concept's right half.
- **Mechanics.** The jar ward is out of reach from the counter top (flat distance 2.6 m). The grille collider covers its full height and the alcove is roofed. The reward hook is left empty for the user to decide. All of this is correct.
- The theme's wall surfaces were kept: carved glyph courses, warm stone.

## Issues, ranked

### 1. FIX FIRST. Payoff and entrance: the emblem is hidden inside the alcove and doesn't map to the wards

**What you see.**
- In `after_payoff` the emblem is a small dark disc on the vault back wall at (8.47, 2.45, 3.5), behind the chest.
- Its glow parts read as a stick figure.
- The open lid covers the root, the first ward's part.
- In `after_entrance` it isn't visible at all. It is 8.5 m away, behind the grille, and seen at a steep angle through a 2.2 m arch.

**Why it matters.** The whole room is built on "read the emblem, then search the room". Today the player:
- never sees the clue before solving;
- sees no link between the parts and places (root, leaf and seed carry no rope, jar or seal motif);
- gets a payoff whose first-filled part is hidden by the chest lid.

The wards are found by wandering, which is the "clue never seen" failure.

**Fix.**
1. **Move the `Vault emblem` group onto the outer face of the arch spandrel, above the keystone:** position (3.97, 4.7, 3.5), facing west (−X). Its 0.8 m radius then spans y 3.9 to 5.5, clear of the keystone top at 3.79 and below the 6 m ceiling.
   - From there it faces the aisle, the shelf stack and the floor seal, so every ward location can see its own part light up.
   - The chest lid can no longer cover it.
   - Move the three emblem point lights with it so they light the face from the west side.
2. **Scale the parts by about 1.6.** The leaf's current width of 0.34 m and the seed's 0.18 m are too small to read from the aisle. Give the leaf two side leaflets so the emblem reads as a sprouting seed, not a figure.
3. **Carve the map into it.** Beside each part, add a small carved motif in `Cache_M_EmblemCarve` that does not glow:
   - a little coil (Torus 0.08) beside the root;
   - a jar silhouette (a small extruded outline) beside the leaf;
   - a ringed disc beside the seed.
4. **Carve the reverse link at each ward:**
   - the root shape on the `Rope ring peg plate`;
   - the leaf shape on the jar's wax lid, facing the room;
   - the seed glyph already sits on the floor seal, so scale it to 0.25 m radius.
5. **Optional:** keep a plain carved copy on the back wall so the payoff frame still has its centre.

**Check.** Re-run the route check. Nothing moves that affects reach, but the emblem lights now sit outside the vault.

### 2. Payoff and entrance: the vine leaves have been stripped by the material override

**What you see.** Teal-grey bare stems in front of the right jamb in `after_payoff` and above the shelf in `after_interaction`. They look like dead coral, not the concept's leafy green.

**Why it matters.** Leafy vines are the single biggest difference between this frame and the Veilroot reference. Bare stems make the room look dead.

**Cause.** `KeepersCacheCandidateBuilder.cs` lines 66–69 replace *every* material on any renderer named "vine" with the flat `Cache_M_Vine`. That kills the leaf atlas and its alpha cutout.

**Fix.**
- Only remap renderers whose shader is the broken `S_Main` graph.
- Leave the Synty `ST_Prop_Vine_*` materials alone, or map them to `Assets/_Game/Art/Environment/Veilroot/Sanctuary/Veilroot live leaves.mat` / `Assets/_Game/Art/Hub/Materials/Hub_Vine.mat`.
- Move the `Vault jamb vine` from (3.97, 0, 2.35) up to hang from the impost at y 2.4, so it doesn't stand on the floor in front of the grille.

### 3. Entrance and payoff: the aisle flagstones are a flat grey placeholder strip

**What you see.** A blue-grey band down the middle of `after_entrance` and a pale slab across the bottom of `after_payoff`. It reads as a road or UI strip and clashes with the warm theme floor.

**Why it matters.** It is the most prominent surface in the entrance view, and it looks unfinished. The builder flagged it too.

**Fix.**
- Replace `Cache_M_Flag` (a flat RGB) with a textured material: `Assets/_Game/Art/Environment/Veilroot/Sanctuary/Sunken paving.mat`, or the theme floor material tinted 10 % darker.
- Shrink the slabs to about 0.8 × 0.6 with 4 cm gaps, so the theme floor shows between them as grout.
- Add a few moss strips at the edges to match the concept.

### 4. Payoff: the dais, arch ring and torches are untextured, and the torches are the wrong scale

**What you see.**
- The arch ring and both dais steps are flat white-grey.
- The two `ST_Prop_Torch_01` at (3.99, 2.1, z 2.25/4.75) are huge dark grey shapes at eye level, framing the chest like hammers.

**Why it matters.** This is the payoff frame. The eye goes to the torches, not the emblem or the chest. The flat stone looks like greybox next to the theme's carved walls.

**Fix.**
- Give the arch ring, keystone, imposts and dais the theme `Wall` material, or `Assets/_Game/Art/Hub/Kit/PropsD/D_Hub_StoneCarved.mat`. `Dressed stair and arch stone` is rendering nearly white under the capture lights.
- Torches: scale 0.9 → 0.6, move them up to y 2.6 and out to the jamb edges (z 2.0 / 5.0).
- Check their material. They look like the Synty atlas is missing; if they use `S_Main`, remap them to a warm wood/bronze material.
- The concept's lanterns (`Hub_LanternPost` head or `PA_Bamboolamp_Set1`) would match better than torches.

### 5. Interaction: the sealed jar can't be seen from the floor, so nothing tells the player to climb

**What you see.** In `after_interaction` the jar is a tiny pale vase at the back of the deck.
- From the aisle, the deck edge at (−5.34, 3.45) hides anything at x −8 below about y 4.35.
- The jar (Vase_03 × 0.6, lid at 4.37) shows only its lid rim.

**Why it matters.** Ward 2 is the room's one climb. A player who can't see a goal up there won't commit to the 1.75 m jump.

**Fix.**
- Keep the jar at x −8, because its action position must stay more than 2.5 m flat from the counter edge.
- Scale it 0.6 → 0.95 so its shoulder and red wax seal sit at about y 4.6–4.9.
- Turn the red wax and cord to face east.
- Add a small warm point light at (−7.4, 4.6, 1.0): intensity 0.8, range 2.5, steady.
- Raise the action to (−8, 4.2, 1). From the counter top that is still 2.6 m flat and dy 2.5, so it stays unreachable.

### 6. Payoff: the opened chest is empty

**What you see.** The lid is up and there is nothing inside.

**Why it matters.** The story says the keepers kept something back. An empty chest says the opposite, and makes the four-ward chain feel unrewarded. The user still owes a decision on the reward event.

**Fix (story only, no reward logic).** Add a "Kept seed" inside the chest:
- a small sphere or carved seed at (7.0, 0.95, 3.5) using `Assets/_Game/Art/Environment/Veilroot/Sanctuary/Little seed light.mat`;
- a point light (intensity 0.6, range 2) as the chest action's indicator, fading in over 2.5 s with `IndicatorFade`.

It completes the emblem: what they kept was the seed.

### 7. No view shows the banded door and floor seal

**What you see.** In no capture: the door (−8.34, 1.29, 6.5) and the seal (−6.9, 0, 5.7) are both behind the shelf stack in the entrance view.

**Why it matters.** This is the third ward and the concept's hero prop. It is also the brief's "cloth at the banded door's foot" beat, but the cloth is at z 4.75, not over the seal.

**Fix.**
- Add an `after_door` capture: eye (−3.0, 1.65, 2.5), target (−8.0, 1.0, 6.2).
- Move `Door hanging cloth` so it half-covers the seal rim: around (−7.3, 0.03, 5.9), flat.
- Give the seal stone a slightly darker tint than the floor so the ring reads.

### 8. Entrance: the big storage jar and the store props look flat

**What you see.** The left-foreground jar (`ST_Prop_Vase_05` × 0.72 at (−3.9, 0, −2.3)) renders as two flat colours, beige and mauve. The cupboard and shelf props read as plain wood.

**Why it matters.** It is the first prop the eye lands on, at the bottom left. Minor, but it pulls the frame toward greybox.

**Fix.** Check the material (it is probably the Synty atlas missing under capture lighting), or tint it with `Cache_M_Terracotta`. Add one draped cloth or rope coil to the south shelves so the "rope, cloth, lanterns" stores read.

## The counter-to-deck jump (1.75 m rise, failed 1 of 4 without a settle)

**Recommendation: keep the 1.75 m rise and the 3.45 m deck. Widen the counter top, and add no mid step.**

- **Why keep it.** It is the room's one commitment, and the jar's lowest press foot needs to be at least 3.0 m. Lowering the deck to 3.2 m still passes, but halves the margin. A mid step turns the climb into a staircase, which is exactly what the new STAIRCASE check flags on Keeper's Ascent.
- **Why the scripted run failed.** The counter top is only 1.08 m deep (x −5.42 to −4.34). Landing on it and jumping again straight away leaves no room to stop. A human naturally pauses. The cost of failing is low: a 1.7 m drop to the floor, then retry.
- **Fix.**
  - Widen the counter top east to about 1.6 m deep (x −5.42 to −3.8), and widen the counter collision to match. It stays 2.3 m clear of the aisle, and the jar reach doesn't change because the closest counter point to the jar is still x −5.42.
  - Give the deck front edge a contrasting timber lip (the `Cache_M_CleanBoard` colour) so the grab edge reads.
- **Test to run.** Make the jump using ledge grab specifically. If grab-up works on the deck edge from the counter, the rise is comfortable. If ledge grab does not trigger on that collider, check its tag or layer, not the height.

## Not reviewed

- Co-op.
- Network authority.
- The ledge-grab test on the alcove sides from the shelf (9 m away, untagged). The builder also listed this as untested.
