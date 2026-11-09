# TEMPLE VISION (T0, 2026-11-10)

Source of truth for P3 (squares, pillars, reliefs), P4 (square portal, glyph rings) and P6 (awakening).
Pictures are in `temple_vision/`. Each one is described in words here, so you don't need to open them.
Coordinates are temple-local unless marked world.

- Temple local extent: x ±34, y 57-94, z -14..90.4. The sanctuary top is at y 104.
- Portal base (world): (145.365, 65.081, 375.519), yaw 30.7.
- Portal disc centre (world): (145.54, 72.78, 375.82).

## 1. The user's Blender draft (`video_ref/closed_temple.blend`, `user_temple_draft.mp4`)

**Facts**
- 0-120 frames at 24 fps, so 5.0 s. The video is 8.7 s and includes holds.
- 9569 verts / 11909 tris in total.
- 7680 of those tris are 8 rivet UV spheres (960 tris each) on the interior portal frame.
- All motion is sequential absolute shape keys on one stretched body: SPIKE, then PELARE*, plus object transforms for the frieze pieces.
- The user's live Blender has `C:\Users\pontu\Downloads\closed_temple.blend` open with UNSAVED changes. I inspected a copy in background Blender only. His session and file are untouched.

**Second by second** (draft time; see `temple_vision/T0_draft_sequence.png` and `T0_draft_video_0.5s.png`)
1. **0.0-1.0 s** Closed temple: a stepped body, a small porch door, and a ring of pilasters standing on the upper terrace.
2. **1.0-2.0 s** Two spikes grow out of the door surround (SPIKE key, vertex drag). The porch tilts forward.
3. **2.0-3.0 s** Corner towers rise out of the body corners and slide outward (PELARE keys stretch body verts).
4. **2.5-3.5 s** The 8 slabs beside the door slide apart sideways, brick by brick, opening the doorway wide.
5. **3.0-5.0 s** About 50 upper-frieze pilasters lift about 25.4 m and orbit into a floating ring of upright I-shaped pillars above the temple.
6. **Interior** (`T0_draft_front_and_interior.png`): a boxy room holding a square portal frame studded with 8 rivets. The visitor walks in through the small door.

**Keep**
- The pilasters peeling off the terrace into a floating ring. This is the signature beat.
- Towers rising at the corners.
- Slabs parting beside the door.
- The two door spikes.
- A square portal frame, not round.
- A walkable interior while dormant.

**Change**
- Build every moving part as its own low-poly object driven by transforms. Do not stretch one body with shape keys: that shears the triplanar stone and costs a skinned or blendshape mesh.
- Replace the rivet spheres with 8-sided studs of 16 tris each.
- Give each beat 4-6 s. At 1 s per beat the draft reads as a glitch, not a ritual.

## 2. Awakening storyboard (Unity, 36 s, one `awakened` bool)

**Trigger and reversal**
- Trigger: `OrbAltar` gets filled, then `TempleAwakening.Play()`.
- Reverse: `OrbAltar.OnNoLongerFilled` starts `TempleAwakening.Rewind()`. It plays the same timeline backwards at 2x (18 s).
- Every tween is a function of one normalised time `t`, so reversal is exact and late joiners can jump to `t = 1` or `t = 0`.
- Reuse N4 `TempleAwakening.cs` / `TempleAwakeningN4.cs` as the driver. Network: the server owns the bool, and clients play locally from the same `t`.
- Light rule: slow fades only, under 0.3 Hz, no strobe. Particles: at most 3 systems live, at most 400 particles total, mobile-safe.

| # | Time | Shot / beat | Objects | Motion |
|---|---|---|---|---|
| 1 | 0-3 | Orb seats; altar runes ignite | `N1_OrbAltar/Rune_*`, orb socket | Rune `_Glow` 0 to 1 over 2.5 s, altar to temple stair one at a time |
| 2 | 3-8 | Conduit light runs up the stair to the door | Conduit strip (quad band on the stair centreline, atlas runes) | Glow front travels 4 m/s; band glyphs light in sequence |
| 3 | 8-14 | Rune waves cross the base; floor RuneSquares rotate 90 deg into alignment | 16-24 RuneSquares on floor 1, bands on all 4 faces | Each square turns 90 deg in 1.2 s (ease in-out), 0.25 s stagger outward from the door; band glow follows the wave |
| 4 | 14-18 | Corner towers rise | 4 tower objects, hidden in the body until now | +9 m Y over 3.5 s, then slide 2 m outward on the diagonal (draft PELARE beat) |
| 5 | 16-22 | Pilasters peel off and form the ring | 24 I-pillars, one per terrace slot, staggered | Each lifts 1.5 s, then spirals to ring slot r = 30 m, y +26 m; ring spins 6 deg/s afterwards |
| 6 | 18-22 | Floating heads/tablets rise from the terrace corners; eyes open | 4-8 heads (sec. 7) | Rise 6 m in 3 s with a slow bob; eye `_Glow` fades in over 2 s |
| 7 | 22-27 | Door spikes extend; side slabs part | 2 spikes, 8 slabs | Spikes scale Z 0 to 1 over 2 s; slabs slide 2.4 m apart in pairs, 0.3 s stagger |
| 8 | 24-30 | The small door gives way to the big square portal filling the doorway; interior blocked | `DoorWall` collider ON, portal frame, 3 rune rings, light shafts (2 additive quads) | Portal frame rises from below the threshold in 3 s; extruded rune rings fade in and spin at 10/-7/4 deg/s; shafts fade to 0.6 alpha |
| 9 | 30-36 | Settle | All | Ring, rune rings and heads keep slow idle motion; glow levels settle to 0.85 |

**States**
- **Dormant (default, `t = 0`)**
  - The small door is open and the interior is walkable. The interior comes from the user's Blender room, rebuilt low-poly.
  - Bands show carved runes (`_Glow` 0, dormant colour). Pillars stand on the terrace. No ring, no portal, heads lie flat in the terrace corners.
- **Active (`t = 1`)**
  - The square portal fills the doorway. A `DoorWall` box collider blocks entry; the portal trigger is the only way in, and leads to the expedition.
  - Ring overhead, towers up, spikes out.
- **Reversible: everything.** No object is created or destroyed during the sequence. All parts exist in both states and only their transforms, glow values and collider enabled flags change. Rewinding restores colliders when `t` drops below 0.75. The interior lights turn back on when `t` drops below 0.2.

## 3. Mesh audit

**Unity temple (`TEMPLE_Expedition`, before)**: 11684 verts / 5842 tris, 7 meshes. Full table: `temple_vision/T0_unity_temple_mesh_audit.txt`.

| Mesh | Verts | Tris | Verdict |
|---|---|---|---|
| Unified_Body_R2 | 6716 | 3358 | Over-split. 1938 unique positions on 255 planes |
| Carved_Upper_Frieze | 2112 | 1056 | OK. These become the ring pillars |
| Ancient_Glyph_Inlays | 1440 | 720 | Replace with RuneLibrary bands (4 verts per glyph) |
| Carved_Recess_Panels | 672 | 336 | OK |
| Terrace_Cornices | 552 | 276 | OK |
| Sanctuary_Stone / Altar | 168 / 24 | 84 / 12 | OK |

**Portal:**
- Gem1-8 are default Unity spheres, 515 v / 768 t each, so 4120 v / 6144 t. Replace them with 8-sided bipyramid gems of 16 tris each.
- The rings total 2016 tris.

**Safe clean-up of Unified_Body_R2** (tested on an exported copy in Blender: merge by distance 1 mm, then limited dissolve at 1 deg):
- Result: 3358 to about 1146 tris and 6716 to about 2152 Unity verts. The silhouette is identical; see `T0_unified_body_wire_before_after.png`.
- It is safe because `Reliquary/Hub/Stone` is world-space triplanar with no vertex colours or UV dependence.
- Rules:
  1. Archive the old asset (`_Archive/`), never delete it.
  2. Write the new mesh as `Unified_Body_R3.asset`.
  3. Swap the MeshFilter, keeping the MeshCollider on the R2 mesh until a walk test passes.

**Targets:**
- Whole temple static, at most 6000 verts. Animated parts, at most 4000 verts.
- Portal at most 1500 verts, excluding the rune rings. 3 rune rings at most 6000 verts. The measured 16-glyph ring is 1980 v / 996 t.

**User's draft:** 9569 v / 11909 tris. Without the rivet spheres it is 4229 tris, and with 16-tri studs about 4360 tris. The body is fine once its moving parts are split off.

## 4. Blender vs procedural, with budgets

| Part | Where | Budget (verts) | Note |
|---|---|---|---|
| Interior room (dormant) | Blender to FBX, `Assets/_Game/Art/Hub/Temple/Temple_Interior.fbx` | 800 | From his draft room; boxy walls, 1 material, triplanar stone |
| Square portal frame + 8 studs | Blender FBX `Temple_PortalFrame.fbx` | 600 | Studs as 8-sided caps |
| Door spikes x2 | Blender FBX `Temple_Spike.fbx` | 40 each | One mesh, mirrored instance |
| Corner tower | Blender FBX `Temple_Tower.fbx` | 250 | One mesh, 4 instances |
| Door slabs x8 | Procedural boxes | 24 each | `HubBuilder`-style cubes |
| I-pillar | Blender FBX `Temple_IPillar.fbx` | 72 | Shaft + 2 flared caps (sec. 5); 24 instances |
| Floating head / tablet | Blender FBX, 3 variants | 150-300 each | Sec. 7 |
| RuneSquare tile | Procedural (`RuneMeshBuilder.BuildGrid` + 1 stone slab) | 24 + 4 per glyph | Rotates in place |
| Rune bands / conduit | Procedural `BuildBand` | 4 per glyph | Atlas material |
| Spinning rune rings | Procedural `BuildRing` (extruded) | about 2000 per ring of 16 | Solid glow material |
| Wall reliefs | Texture (sec. 6) on existing panels | 0 extra | Normal + height maps only |
| Light shafts | Procedural quads | 8 | Additive, fade only |

Export rules:
- Use Y-up, scale 1, `apply_transform`, and no embedded textures.
- One FBX per part. Pivots go where the motion pivots: the tower base, the spike root, the pillar centre.

## 5. RuneSquare system and the T to I pillar

**RuneSquare**
- A square floor tile, 3.0 m by default, on floor 1 of the temple base.
- Each square has a 4x4 rune grid (`RuneSequence.Grid`) and **4 edge connectors**, one at the midpoint of each side.
- Each connector is a glowing line stub that leaves the edge at a fixed offset, so the line pattern changes when the square turns.
- Store a `rotation` of 0-3 quarter turns and a `solvedRotation`.
- A square's edge code is `side[(i + rotation) % 4]`. Neighbours align when the touching edge codes match, and the line then runs on.
- The generator (seeded by `RuneSequence.SeedFrom("Temple/Floor1/Squares")`) first builds a solved layout where every shared edge matches. Dormant then scrambles each square by 1-3 quarter turns.
- At awakening, beat 3 turns each square to `solvedRotation` along the shortest way. Rewind returns them to the scrambled rotation.
- Rules:
  - Neighbouring grids must not share a glyph on the touching row/column. `Grid` checks within a square; a cross-square check is P3 work, using the same `Registry`.
  - The connector line uses the band material, and its glow follows the wave.
- Script outline (P3): `RuneSquare : MonoBehaviour` with `[SerializeField] int rotation, solvedRotation; int[] edgeCodes;` and `SetT(float t)`, which lerps the yaw from the scrambled to the solved rotation for `t` in this square's own window.

**T-pillar to I-pillar**
- The current upper pilasters read as T (a cap only).
- Make them I:
  - A square shaft 0.9 x 0.9 m.
  - A flared foot AND a flared cap, each 1.4 x 1.4 x 0.35 m.
  - One vertical rune band on the front (`BuildBand` vertical, 5 glyphs).
- About 72 verts including the band, so 24 pillars is about 1700 verts.
- The same mesh serves both standing on the terrace (dormant) and floating in the ring (active), so the peel-off reads as the same object.

## 6. Carved reliefs: the test

Pictures: `temple_vision/T0_relief_test_a.png` and `T0_relief_test_b.png` (Flux seeds 315770169 and 1224737776), plus `T0_relief_test_B_silhouette.png`.

- **Option A: Flux grayscale relief turned into normal + height maps.**
  - Flux Schnell on the 3090, about 12 s per image, Apache-2.0. It gives a guardian face with vines inside a meander border.
  - Converted with a Sobel normal (strength 18) and lit with one directional light, it reads as real carved stone at wall distance: crisp border, legible face.
  - Caveats:
    - Flux paints shaded relief, not a true height map, so baked light leaks into the "height". This is acceptable for a normal map on a flat panel; not usable for displacement.
    - The meander borders look Greek. Ask for rune borders instead, or overlay a `BuildBand` strip.
  - Cost: 0 extra verts, plus 1 normal map (1024) per panel design. Maps are saved as `T0_relief_{a,b}_{height,normal}.png`.
- **Option B: extruded low-poly silhouettes.**
  - Thresholding the Flux image into steps is useless: it gives noise, as the third column of the A/B sheets shows.
  - A *designed* silhouette works: polygons in 3 extrusion layers, about 170 verts for a full mask panel. It reads at any distance, casts real shadows and can carry glowing cut-outs (eyes). It does not carry fine detail.
- **Verdict: hybrid.**
  - A for the many flat wall panels: cheap, rich, static.
  - B for anything that moves, floats, or needs glowing parts or a strong silhouette (heads, tablets, door surround).
  - P3 task: the `HubStone` shader needs an optional tangent-space normal-map slot for panels. It is triplanar now, so add a `_PanelNormal` sampled in panel UV on a separate material.

## 7. Floating carved heads / tablets with glowing eyes (ref `extra_222545`)

- **3 variants**, all Blender FBX with one stone material plus an eye submesh using `RuneSolidGlow`:
  1. **Guardian mask**: the B-silhouette above as a 3-layer extruded slab, 1.8 m tall. The leaf-ear wings are separate tris. About 220 verts.
  2. **Rune tablet**: a 1.2 x 2.0 x 0.3 m slab with bevelled edges (8-vert profile), a vertical band of 6 glyphs, and 2 eye slots at the top. About 150 verts.
  3. **Crowned head**: a chunky low-poly head (cube-based, 6 planes per side, no smoothing), a crown gem and deep eye sockets. About 300 verts.
- Eyes are separate quads or prisms with `_Glow` 0 to 1. They are not emissive textures, so they can fade with the timeline.
- Placement: 4 at the terrace corners for the dormant state (lying back, eyes dark). They rise in beat 6 to hover at 4-6 m with a bob of 0.3 m at 0.15 Hz, facing the plaza.
- Optional 4 more on the ring at 90 deg spacing.
- Budget: 8 heads at most 2000 verts.

## Rune library (built in T0)

- **Atlas:** `Assets/_Game/Art/Hub/Runes/RuneAtlas.png`, 2048 px, 8x8 cells of 256 px. 64 designed glyphs, white on transparent, stroke 15 px on a 4x6 grid.
- **Index:** `RuneAtlas_index.json`.
- **Generator:** `Source~/make_runes.py`. Run `py -I make_runes.py <sheet.png>`.
- **Distinctness:** the worst glyph pair overlaps 0.745 IoU at 24 px. The sheets are `temple_vision/T0_rune_contact_sheet.png` and `_32px.png`.
- **Code:**
  - `Assets/_Game/Scripts/Gameplay/Runes/`:
    - `RuneLibrary.cs`, the ScriptableObject.
    - `RuneSequence.cs`, seeded and deterministic, with no identical neighbours in a 6-glyph window, no repeated pairs inside a band, no reused pairs across bands with a shared Registry, and square grids that never match 4 neighbours.
    - `RuneMeshBuilder.cs`, which builds bands, grids, extruded glyphs and rings.
  - `Assets/_Game/Scripts/Editor/Hub/RuneLibraryTools.cs`, menu `Tools/Reliquary/Runes`.
- **Shader:** `Reliquary/RuneAtlasGlow`, with a `_Glow` fade.
- **Self-test:** 42 bands and 30 squares, 0 failures, 0 cross-band pair reuse.
- **Extruded glyph size:** 60-320 verts, mean 140. The Unity render is `T0_rune_meshes_unity.png`.

## Open questions for the user

1. Should the active state block the interior completely (portal only), or should the portal sit deeper inside so the room stays visible behind it?
2. Is the 36 s length right, or is a skippable 20 s cut wanted for repeat visits? Plan: the first awakening per session runs in full, and later ones run at 2x.
3. Should the reliefs be faces, or scenes (keepers, vines, stars)? Flux can do both; I tested faces.
