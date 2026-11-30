# Fable: story room designs (independent phase, 2026-11-28)

Sources read: BRIEF, WORLD_LORE, ai-room-studio SKILL + room-design + tools, the six concepts, both progress docs, plans
`Library/RoomStudio/2026112100000000000000000000000{1,5,6,10,13,14}`, `TempleRoomAction.cs`, `FloorConfig.cs`,
`GraphGenerator.cs`, `FloorManager.cs`, `GeneratedRoomDoor.cs`, `Level01_FloorConfig.asset`, `KeepersCache_Room_Def.asset`.
No Unity, no Blender, no ASTRA_* files. Everything below the capture list is design, not verified play.

## 0. Engine facts that shape every design (verified in code unless marked)

1. **Wrong choices are free.** `TempleRoomAction.incorrectChoice` only sets a 2 s "Seal rejected" prompt. No reset, no
   cost, no shared state. Any N-button seal is solved by pressing all N in under 30 s.
2. **Prompts reveal controls.** Every unresolved action shows `E - prompt` within 2.5 m. Walking past controls finds them.
   But an action whose `prerequisite` is unresolved has `InteractRange = -1`: **no prompt at all**. This is our best
   anti-enumeration tool: hide *where* the next control is, not *which* of several visible buttons is right.
3. Actions are one-way, per floor, server-authoritative; no hold-together, no timers, no reset, no sound hook.
   Co-op extras must therefore be information (different sightlines, split errands), not simultaneous presses.
4. **Climbable was mass-applied** to "existing solid surfaces on 26 room prefabs" (FIVE_ROOM_PROGRESS). Any two
   Climbable faces within wall-jump distance, or any wall with a grabbable lip under ~4.5 m, is a potential gate bypass.
5. Movement budget (estimate, measure before locking): jump apex ~2.35 m; at ~4.2 m/s a flat running jump stays airborne
   ~1.35 s, so **~5.5 m flat gaps are clearable**. Challenge gaps: 2.5-4.5 m. Blocking gaps: >= 7 m or a sheer,
   non-Climbable rise >= 5 m with a rounded/overhung cap (no ledge lip).
6. **Vault keys have no source.** `FloorManager` locks generated doors into dead-end rooms tagged `Vault` with
   `"reliquary-vault-key"`; nothing in the codebase grants that key (only `GeneratedRoomDoor.TryUnlockWithKey` reads it).
   `KeepersCache_Room_Def` is tagged Vault (`roomTags: 6`). When the Cache lands as a branch end with start/end rooms set
   (Level 1 has both), its door is locked for good outside editor test-unlock.
7. Selection is a weighted shuffle over one flat pool (`SpawnWeight`, default 1); no rarity tiers, no guaranteed
   placement, no prerequisites between rooms, no per-floor dedupe that I found. Level01 pool = 18, mainPathLength 3,
   branchChance 0.15, so a floor shows ~4-5 pool rooms.

## A. Critique of the existing rooms

| Problem | Room | Evidence | What happens | Fix |
|---|---|---|---|---|
| Bleak up close | Keeper's Cache | `Library/RoomStudio/20261121000000000000000000000001/play-chest-open.png` | The "vault" is a 2 m box of flat brick with a hollow plain chest on a grey slab. No shelves, jars, rope or emblem in frame; one warm light; the reward hook is empty. Compare concept 04. | Revise this room (section B4): banded door, loaded/stripped shelves, emblem, lantern pair, dais steps. Rule: the payoff frame must hold 3+ story props tied to the former use. |
| Bleak up close | Watcher's Passage, Offering Balance, Keeper's Ascent, Split Archive | `...05/v02-play-03-closed-state-exit.png`, `...07/v02-play-01-counterweight-released.png`, `...06/v02-play-04-second-ledge.png`, `...10/v02-play-04-wrong-relief.png` | Untextured grey shell, flat ceiling, freestanding blocks. (Uncertain: these Level 1 jobs predate theme selection, so in-game theme may cover the shell; the props are still bare boxes.) | Re-capture with the Level theme; build walls with plinths, courses, recesses; replace box props with fitted pieces. Validation: reject a candidate whose entrance view is >50 % untextured shell. |
| Says little about the world | Kivaro Chapel | `...14/v02-play-02-facing-statues.png` | Two blocky "Traveler" statues face each other on plinths, one blue glyph each, empty aisle to the door. The call-and-response is captions, not an act. The lever reveals "earlier seats": nothing the player does is Kivaro. | Replace the meaning with the act: the player *calls* and something *answers* (B1). Keep the chapel as an ordinary pool room or fold its statues into B1. |
| Says little | Oruva's Listening Well | `...13/v03-play-04-sounding-plate.png` | Dark cavern, floating "ORUVA / I REMEMBER YOU" text and glyph, two lanterns. The best line in the lore is delivered as a HUD-like label with no cause. | Make the words a discovery at the end of an observation (B2). Never float the translation; carve it where the player arrives because they read something. |
| Brute-forceable puzzle | Split Archive, Sealwright's Workshop, Intake Ledger | `...10/v02-plan.json` actions `West/East archive seal` = `incorrectChoice`; `...10/v02-play-04-wrong-relief.png` | Three seals, two are free rejections. Press all three: done in ~10 s without reading the relief. Ledger: 3 choices x 2 gates. | Short term: hide the correct control behind a `prerequisite` that the clue location resolves, so wrong options do not exist as prompts. Capability: a multi-dial selector with one shared commit and a reset-on-wrong (Studio skill already asks for this; the component lacks it). |
| Walk-around obstacle | Watcher's Passage | `...05/v02-plan.json` gameplay: "The west gallery stays open throughout"; progress doc: reached the far threshold by the west bypass while closed | The shutter is mechanically fine and pointless. | Either delete the gallery or make it the reward route (one-way drop into the gallery from the far side only). Validation: Studio route check must include "exit reachable with all required actions unresolved = FAIL". |
| Walk-around obstacle | Floodgate Court, Offering Balance | progress doc (maintenance stair crossing while bridge raised; outer west lane at x = -6.6) | Same pattern. | Same fix. |
| Two-jump parkour | Keeper's Ascent | `...06/v02-play-04-second-ledge.png`; plan elevations `[0, 0.64, 1.28, 1.92]` | Three 0.64 m rises against a 2.35 m jump: these are stairs. The player is looking at a box corridor and a door. | Traversal rooms need at least one commitment (gap 3-4.5 m or a grab-up 2.0-2.6 m), a turn that hides the next landing, and a landmark at the top. Validation: flag any "jump" route whose every step is < 1.0 m rise and < 2 m gap. |
| Two-jump parkour | Broken Flume | `...11/v03-play-11-sill.png` | Better: catchment, recovery stairs, readable shell. But the recovery stair at right climbs to the same sill as the jumps, so the jump route is optional. | Turn the recovery stair to return to the *start* bank only (progress doc says it does for the catchment; check the right-hand flight in this capture). |

## B. The five rooms

Coordinates: room origin at floor centre, X width, Z depth, north +Z, Y up. Socket doors 3 m wide x 4 m high at wall
centres unless stated. Eye views at 1.6 m.

### B1. Kivaro Threshold (NEW; Kivaro Chapel stays a pool room or is retired)
- **Former use.** A crossing over a gorge. Nobody stepped onto the bridge in the dark until the keeper across
  answered. The traveller called *"Kiva?"* into a brass horn; the keeper's horn across answered *"Ro."*, and the bridge
  leaf was lowered.
- **What happened.** During the evacuation the far niche was manned to the end. The far horn is still aimed back across
  the gorge; the leaf was raised again after the last crossing, from the far side. Whoever raised it stayed on the far side.
- **Player does.** (A) at the warm near niche, E "Call across: Kiva?" -> a green lamp fades in at the far niche and a
  row of small green lamps fades in along a keeper's maintenance shelf on the east gorge wall (indicator / sequence lamps).
  The player crosses that shelf (two gaps + a grab-up), reaches the far niche, (B, prerequisite A) E "Answer: Ro." ->
  the 8 m bridge leaf swings down (turn X 0 -> -88).
- **Learns by doing.** Kivaro is not a place: it is a call and an answer, and crossing required someone on the other side.
- **Entrance view** (south, eye (0,1.6,-14), target (0,3,+8)): warm near niche with horn at right foreground, bridge stub
  running out to the empty gap, raised leaf as a dark slab against mist, small dark far niche left of it, carved north
  door top-centre, waterfall falling into the gorge at far left. The gap and the green-less far niche are the question.
- **Meaningful action / payoff.** Two halves of the ritual performed by the player; payoff = the leaf coming down, seen
  from the far niche looking back at the near horn, and from the near side for co-op partners.
- **Solo vs co-op.** Solo does both halves and gets the bridge as a return. Co-op: one player calls, the other must already
  be on the shelf/far side to answer; the waiting player sees the leaf come down for them. Each niche carves only its
  half ("KIVA?" near, "RO." far) facing its own player, so the word is assembled by talking.
- **Type.** Challenge (required) with a story payoff.
- **Bypasses and failure.** Gap stub->far bank 8 m (> 7 m). Gorge far wall 5.5 m sheer, non-Climbable, overhung coping.
  Gorge 10 m wide: no wall-jump pair. Shelf falls land in the gorge (y -5); recovery stair in the gorge's west end returns
  to the **near** terrace only. Pressing B before A is impossible (no prompt). Reaching the far niche without calling just
  shows a dark niche with an unlit horn: self-explaining, walk back 12 m.
- **Deliberate shortcut.** North -> south is a one-way drop into the gorge then the recovery stair; reverse travellers
  don't have to repeat the ritual. A skilled running jump from the near terrace edge can skip shelf S1 (allowed).
- **Layout W 24 x D 32 x H 12; doors south, north.**
  - Near terrace y 0, z -16..-5. Near niche (horn, action A) at (+7, 0, -6), horn axis aimed at the far niche.
  - Gorge z -5..+5, floor y -5 (hideShell Floor locally; fallback if audit dislikes sub-zero floors: raise both terraces
    to y +4 with entry stairs inside each socket, gorge floor y 0 walled off from both doors).
  - Bridge x -1.5..+1.5: stub z -5..-3; leaf hinged at (0, 0, +5), length 8 m, raised 88 deg.
  - Keeper's shelf on the east wall x +9..+11.5: S1 z -4..-1.5 at y -1.0 (drop from terrace), gap 2.8 m, S2 z +1.3..+3
    at y -1.4, grab-up 1.9 m face onto the far terrace at z +5. Lamps above each shelf.
  - Far terrace y 0, z +5..+16. Far niche (action B) at (-7, 0, +7). North socket (0, 0, +16).
  - Recovery stair: gorge west end x -10..-12, rising south to near terrace at z -5.
  - Waterfall: emissive scrolling-water plane at x -11, z +4 (slow scroll only).
- **Lore detail at the far niche** (visible only once there): a tally of crossings scratched beside the horn and a robed
  figure with no face carved holding the horn (sets up B3).

### B2. Oruva Cistern (NEW; Oruva's Listening Well should be revised later to point here, or retired)
- **Former use.** The founders' cistern under the broken aqueduct. Every household had a bowl on the rim; leaving,
  you emptied yours; coming back, someone had filled it. *Oruva* was said over a filled bowl.
- **What happened.** The aqueduct broke and every bowl went dry except one. Someone fitted a thin bronze pipe from the
  broken spout to that one bowl so it would always be full when its owner came back. Its overflow has run along the
  rim gutter ever since and drains through the old founders' culvert.
- **Player does.** Notices the single overflowing bowl from the entrance; traces the pipe up to the spout (where the
  water comes from) and the trickle along the rim gutter and down a cut in the rim course (where it goes) to a low culvert
  grate on the east side, 1.6 m below the rim on a splash ledge under the waterfall. E "Lift the float chain" at the
  culvert (only place it can be found by following water) -> grate rises.
- **Learns.** The keepers kept faith with someone who never returned. The words appear where the water leads: in the
  culvert chamber the founders' first carving, *ORUVA* with the gloss *"I remember you"*, and above it a fresh bowl-shaped
  niche with the same wrist-band mark as B3.
- **Entrance view** (south, eye (0,1.6,-12), target (+3,1,+4)): the curving rim walk left with dry bowls, the round
  pool centre, the waterfall at right pouring from the broken spout, and front-centre the one overflowing bowl with its
  wet streak down the rim face. Lit tunnel mouth visible at the far wall (reached later from below).
- **Meaningful action / payoff.** Reading the water; payoff = the grate lifting, the culvert lit blue through the pool's
  underwater grille, and the carving.
- **Solo vs co-op.** Solo follows the trickle. Co-op: the pipe is only visible from the west rim, the drain cut only
  from the east splash ledge; two players piece the path together faster.
- **Type.** Quiet story / discovery, optional action, main exit always open.
- **Bypasses and failure.** Nothing to brute force: one control, no prompt until 2.5 m from a low, out-of-the-way culvert;
  finding it by circling the room still means reading the room. Pool is a 1.0 m wading basin (basin floor y -1.8, water
  surface y -0.8) with step-outs on 3 sides, so falling in is recoverable and cannot strand anyone. The grate is the only
  way into the culvert (non-Climbable surround, no gap above).
- **Deliberate shortcut.** The culvert passage runs under the pool's north side and climbs to the north socket: ~12 m
  instead of the ~30 m rim walk. Reward for reading.
- **Layout W 26 x D 28 x H 11; doors south, north.**
  - Rim walk y 0, a 3.5 m ring around pool centre (0, 0, +1), pool radius 8.
  - Bowls on the rim course every 2 m; overflow bowl at (+2.5, 0.6, -7.2). Spout at (+8, 6, +4); bronze pipe along the
    east rim wall to the bowl.
  - Splash ledge y -1.6 at x +9..+12, z -3..+3, reached by a short stair from the east rim; culvert grate + float chain
    (action) at (+12, -1.6, 0).
  - Culvert z 0..+12 under the north rim, y -1.6, rises by stair to the north landing; underwater grille window into the
    pool at (+4, -1.0, +8). North socket (0, 0, +14).

### B3. Hall of Missing Faces (NEW)
- **Former use.** The keepers' hall of remembrance: one robed statue per keeper, each with a personal wrist band.
  Up the east stair, behind a bronze grille, an urn held each keeper's likeness.
- **What happened.** After the temple was sealed someone chiselled every face off (mason's mallet, chisel and a toppled
  statue used as a step are left on the floor). The bands were left because nobody read them as names. One band, gold,
  sits on a statue under a roof breach in permanent sunlight. Lore: this is the figure the town forgot.
- **Player does.** Sees through the grille the lit urn carved with a band pattern. Recognises the same pattern on the
  sunlit statue's wrist. Steps up onto that statue's 1.2 m plinth (all six plinths are reachable; only this one acts),
  E "Touch the gold band" (A) -> grille slides into the wall, alcove lamp fades up. Climbs, E "Lift the urn lid"
  (B, prereq A) -> the lid lifts and an indicator appears: a small carved head, the only intact face in the hall.
- **Learns.** Her mark (the band pattern), reused later on doors (B5, B2's culvert). The faces were erased, but someone
  kept hers.
- **Entrance view** (south, eye (0,1.6,-13), target (+1,2.5,0)): long arcade receding, faceless statues in niches
  either side, toppled statue across the aisle mid-left, sunbeam on the east #2 statue with its gold band, stair at right
  rising to the lit alcove with the urn visible through bars.
- **Payoff.** The grille and the face. Matched before/after cameras from the statue niche looking at the alcove.
- **Solo vs co-op.** Solo walks between (15 m). Co-op: the urn carving reads only from the stair head, the band only
  from the plinth; one describes, the other finds.
- **Type.** Quiet story / discovery, optional side alcove; aisle to the north socket always open.
- **Bypasses and failure.** Grille is ceiling-height bronze, non-Climbable, alcove has a roof (no over-the-top).
  Stair rail and alcove front non-Climbable; no wall-jump pair across the 3 m stair. Brute force = hopping onto six
  plinths, which is engagement, and no wrong presses exist. One-way actions: nothing to break. Toppled statue gives a
  2-jump detour onto the west niches' cornice for a better view of the sunbeam (optional).
- **Layout W 16 x D 30 x H 10; doors south, north.**
  - Aisle x -3..+3. Niches 3 per side at z -8, 0, +8, plinth top y 1.2, statue 2.6 m.
  - Sunlit statue east #2 (+6, 1.2, 0); roof breach above with a fixed spot light (no flicker).
  - Toppled statue (-2.5, 0, -2) at 20 deg off the aisle axis.
  - Stair along the east wall z +2..+9 to alcove landing y 3.6 at z +10..+13; grille at z +10.
  - North socket (0, 0, +15).

### B4. Keeper's Cache (REVISE the existing KeepersCache, job ...0001 v03 / `KeepersCache_Room.prefab`)
- **Former use.** The keepers' evacuation stores: rope, lanterns, cloth, water jars for leading people out. Behind it a
  small vault for what they kept back.
- **What happened.** The shelves were stripped in a hurry (clean rectangles in the dust where crates were dragged; two
  jars dropped and broken in the aisle); the rope rack has one coil left. The vault was never opened.
- **Player does.** Reads the leaf-and-seed emblem over the vault grille: three of its parts are cut deeper (root, leaf,
  seed), each drawn with a tiny shelf/rope/jar motif. Finds the three wards in that order; each one only exists after the
  previous (prerequisite chain), each lights its emblem part (indicator, slow fade):
  (1) E "Pull the rope ring" at the remaining rope coil on the wall (ground level, visible from the aisle);
  (2) E "Turn the sealed jar" on the top shelf at 3.4 m: reached by ledge-grabbing the 1.7 m middle shelf, then the top
      (the shelf unit is the one deliberate Climbable piece);
  (3) E "Lift the floor seal" under the cloth at the banded door's foot;
  then the grille rises and (4) E "Open the chest".
- **Learns.** The keepers protected something on their way out; the emblem is a map of the room.
- **Entrance view** (south, eye (0,1.6,-7), target (+2,1.5,+3)): banded door left foreground, stripped shelves left,
  aisle bending right, warm vault alcove right with chest on dais and the dark emblem above it.
- **Payoff.** Emblem filling in part by part, the grille, the chest. **Reward: grant `reliquary-vault-key`** from the chest's
  `onAuthoritativeResolve` (small new component). That makes the Cache the source for the locked dead-end vault doors that
  currently can't open, and the room should **lose its `Vault` tag** so its own door is never key-locked.
- **Solo vs co-op.** Solo: rope -> climb -> door seal, ~45 m. Co-op: one stands at the grille reading the emblem and calls
  "next is the jar, top shelf"; others act.
- **Type.** Optional challenge-lite (search + one climb) with reward; aisle to the north socket always open.
- **Bypasses and failure.** Wards can't be pressed out of order (no prompt). Grille full height into the alcove arch, alcove
  roofed, side walls non-Climbable (only the shelf unit is). Falling off the shelf = 1.7 m drop to the aisle, retry.
  The jar ward sits 3.4 m up: unreachable by a plain jump from the floor (needs the grabs).
- **Deliberate shortcut.** None.
- **Layout W 18 x D 16 x H 6 (keep current footprint and sockets south/north).** Aisle x -1.5..+1.5 unchanged. Shelf
  unit along the west wall x -8..-4, z -2..+5, shelves at y 1.7 and 3.4. Rope coil (-8.6, 1.5, -4). Banded door prop
  (-8.8, 0, +6.5) with floor seal at (-7.5, 0, +6). Alcove east x +4..+8, z +1..+6, dais y 0.4; grille at x +4.
  Emblem (+8.8, 3.2, +3.5) facing west.

### B5. The Last Way Out (NEW)
- **Former use.** The lower canal gate, the last exit from the inner temple to daylight. Tree-emblem doors, a lantern
  hook beside them.
- **What happened.** Someone wedged the gate open, tied it to a bollard so it couldn't swing shut, and stood inside
  answering while people climbed out. Many footprints lead out and up the stair to daylight. One set leads back in along
  the canal. The lantern lies dropped inside the door.
- **Player does.** Walks the route either way (generator chooses), reads the footprints, passes the gate seeing both
  faces. Optional: E "Hang the lantern" on the empty hook on the inside face (A) -> lantern lights (indicator + light,
  slow fade) and the inside face becomes readable: dozens of scratched *"Kiva?"* down the outside face (seen first or
  last), and on the inside one *"Ro."* with the B3 band mark. One action only: a second "look back" beat from the stair
  top would need a scripted camera, which the Studio cannot author.
- **Learns.** The town's founder stayed behind answering until everyone was out, and then went back in.
- **Entrance view** from south (inner side) eye (0,1.6,-13) target (0,2.5,0): canal walk with one set of prints coming
  toward you out of the dark, the great door ajar ahead with wedge, rope and dropped lantern, daylight spilling round the
  door edge. From north (outer side) eye (0,1.6,+13) target (-6,4,0): the stair climbing left to the bright arch with
  footprints climbing it, and the gate's outer face with its scratched calls.
- **Payoff.** The lit inside face; the one-set-back-in footprints read only once you know what the other side says.
- **Solo vs co-op.** Co-op: one player on each side of the half-open door reads their face aloud: "Kiva?" / "Ro." (the
  lore's two-sided reveal). Solo reads both in sequence.
- **Type.** Quiet story.
- **Bypasses and failure.** No gate to bypass by design. Daylight arch at the stair top is collapsed with vines/rubble and
  bright fill light: a vista, not an exit (non-walkable rubble collider, no hole). Canal 1.2 m deep wading with
  step-outs. Door must be a fixed prop with collider leaving a clear 3 m gap (not a generator door).
- **Layout W 22 x D 30 x H 12; doors south (inner), north (outer).**
  - Gate wall z -1..+1 full width, opening x -2..+2 with the door leaf swung to x -2..-5 on the south side; wedge
    (-2.3, 0, -0.8); rope from door ring to bollard (-6, 0, -4); lantern hook (+2.6, 2.2, -1.1); dropped lantern (+1.8, 0, -1.6).
  - Canal x +6..+10 full depth, arches over it, culvert grate where it passes the gate wall.
  - Grand stair west wall, z +3 rising north to landing y 6 at z +11..+14, collapsed daylight arch at (-10, 6, +12),
    sun spot + warm fill.
  - Footprint strips: many from the gate to the stair base and up; one set from the gate south along the canal edge to
    the south socket.

## C. Ranking (story value x buildability, 1-5 each)

| # | Room | Story | Build | Score | Notes |
|---|---|---|---|---|---|
| 1 | Last Way Out | 5 | 4 | 20 | Mostly static fitted geometry + one action; footprints and door are simple meshes. Weak interaction test. |
| 2 | Hall of Missing Faces | 5 | 3 | 15 | Needs 6 faceless robed statues + toppled one (Blender pass on the Kivaro Traveler) and one portrait head. |
| 3 | Keeper's Cache (revise) | 3 | 4 | 12 (+integration) | Existing room, prerequisite chain + indicators supported today; needs a 20-line key-grant component and a tag change. |
| 4 | Kivaro Threshold | 4 | 2 | 8 | Sub-floor gorge, leaf turn, shelf tuning, waterfall; highest interaction value, highest risk. |
| 5 | Oruva Cistern | 4 | 2 | 8 | Water surfaces, wading basin, waterfall, under-pool culvert. |

**Build first: Keeper's Cache revision.** It is the only one that tests all three things in one room:
composition (concept 04 is a dense prop room, the precise fix for "bleak up close", against an existing bleak capture we
can compare), interaction (a 4-step prerequisite chain, indicators, one deliberate Climbable climb, a chest) and dungeon
integration (revising a registered room through the pipeline, and making the generator's dead-end vault locks actually
openable by granting the key). Low risk: same footprint, sockets and audit history. Then Last Way Out as the first pure
story room, then Hall of Missing Faces (its band mark feeds B5 and B2).

## D. Replayability

Model: Isaac-style authored selection (rooms are hand-made; the generator chooses and arranges) with Spelunky-style
discovery (the surprise is in what turns up, in which order, and what you can do with something you learned earlier).

1. **Three tiers per FloorConfig instead of one flat pool** (small change to `FloorConfig` + `GraphGenerator`):
   - *Ordinary pool* (~70 of ~100 launch rooms; 12-16 per level). Weighted shuffle as today; add "no repeat within a
     floor" and a soft "not the same room as last floor" (session memory).
   - *Story rooms* (~15). At most one per floor, placed on a branch so it is discovered, not forced. Each carries a
     `storyId` and optional `requiresStoryIds`. Chain: Hall of Missing Faces (learn her mark) -> Last Way Out
     (mark on the gate) -> Oruva Cistern (mark on the bowl niche). Kivaro Threshold needs nothing and appears early. A
     room whose prerequisites are unseen stays out of the roll. Seen-story state must be per lobby (host's save), so
     co-op groups share it.
   - *Rare finds* (~10, weight 0.1-0.2, or 1-in-N floors): vaults, odd one-offs, alternate versions of story rooms.
   - *Guaranteed* stays as start/end; add one optional "guaranteed reward room per floor" slot (a `Vault` room behind a
     locked door, plus one key source room such as the Cache somewhere on the main path).
2. **Variants are cheaper than rooms.** Each authored room gets 2-3 variants from the same prefab via a
   `variantIndex` seeded per floor: mirror (X flip with door swap), which shelf/ward is first in the Cache, which niche of
   the Hall holds the gold band, which side the Kivaro shelf runs. Clue and answer move together, so memorising a seed
   does not solve the room, while the story stays fixed. Target: 100 rooms x ~2.5 variants x 6 themes.
3. **Route layout carries variety too**: mainPathLength 3 with branchChance 0.15 gives ~1 branch; raise to 0.3 and
   maxBranch 2 so story/rare rooms have somewhere to live off the main path.
4. **What genuinely needs more authored rooms**: traversal rooms with real commitment (currently none pass the A
   critique), and connector/corridor rooms that are short and beautiful (cheap to make, they set the pacing between
   feature rooms). Puzzle rooms need the shared-commit selector capability before more are built; otherwise each new
   seal room adds a brute force.
5. **Validation to add** (Studio route check): unresolved-state exit reachability must FAIL for required rooms;
   count visible `incorrectChoice` prompts (>0 = warn); list Climbable colliders within 3 m of any gate; flag jump
   routes with all rises < 1 m.

## Missing authoring capabilities surfaced by these designs
- Fade-in for indicator lights/meshes (SetActive pops; brief wants slow fades).
- Reward hook that grants `reliquary-vault-key` (or any item) from `onAuthoritativeResolve`.
- Selector-with-commit and reset-on-wrong for reasoning puzzles.
- Water: scrolling water material, fall/respawn volume for deep water and gorges.
- Per-piece `climbable: true|false` in the plan JSON (default false), instead of tagging every solid.
- Action sound cue (horn call/answer in B1 is better heard than seen).
