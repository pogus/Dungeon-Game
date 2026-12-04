# The Crystal Grotto (Echo room 2)

An ordinary generated temple doorway opens onto a cave vault. The player should read it as a natural cave from either door: a turquoise pool, damp layered wall strata, glowing crystal clusters and rock ribs under a dark vault. The temple is there only for a player who goes looking: a squared-off masonry seam stands in a bay behind a crystal curtain on the west wall. No creatures, creature statues or placeholders.

Package split: B7a (this plan, built as candidate **v04**) is the foundation: envelope, ground, pool, routes, art, light rig and evidence. B7b adds the three stone-tuned resonance controls and the shared commit. B7a only reserves their spots.

**B7a2 art pass (2026-12-04, candidate v09, uncommitted).** Same routes, doors, seam, camera volume and water exits as v04. Added (Blender script `Art/Environment/EchoRealms/CrystalGrotto/Meshes/grotto_art_b7a2.py`, all placed by CrystalGrottoBuilder so a rebuild reproduces them): rock arch framing the south door (z 26.6 x scale), 2 rock columns off the door-to-hero line, stalactites A-C, stalagmites, an 8-12 m hero crystal on a plinth at (-15,7), three crystal-cluster sizes in groups (cool near the doors, brighter towards the hero, lilac and amber accents), submerged crystals in an organic-bank pool, tilted strata texture, painted ground (indigo slabs, cracks, wet stone at the bank, lichen and glow pools baked into `GroundGlow.png`), one amber shaft (Particles/Unlit, camera-faded, alpha .045) at (12.2,-1.5), and fx cards halo hero + haze pool. Every Lit material: GI flags RealtimeEmissive (never None, or URP strips _EMISSION), environment reflections off, keywords normalized in Materials() so the bake hash holds. Evidence `evidence/B7a2/REPORT.md`. v09: 146 draws / 28 SetPass / 275k tris.

Code: `Scripts/Editor/EchoRealms/Grotto/` (CrystalGrottoBuilder: `Prepare(ver)` writes sources + Studio request; CrystalGrottoPostBuild: `PostBuild(ver)` after every Studio build; CrystalGrottoEvidence: `SeamSweep`, `Begin(scene, out, "walk-sn"|"walk-ns"|"shots")`). Studio job `crystal_grotto`, candidate `Rooms/StudioDrafts/CrystalGrotto/<ver>/`.

## Composition and space

Coordinates: X east, Z north, y=0 at both socket planes. The room is 55 x 65 m with a 22 m shell. Placement footprint: x ±27.5, z ±32.5, y -3 to +22.3. Bake coords = grotto + (27.5, 0, 32.5).

| Region | Physical layout and concealment |
| --- | --- |
| South door z=-32.5 | An ordinary y=0 socket at x=0. Door rock blocks fill z -32.5..-31 either side of the generated 2.85 x 3.92 m opening, so the hull hole is hidden behind them; door boulders and strata cheeks flank the threshold. |
| North door z=+32.5 | Mirror of the south door. Walking in reverse lands the player on the north landing, with the pool to the south-west. |
| Envelope | A fitted hull: superellipse plan (a=26.4, b=31.4, n=3.2), strata walls from y=-2.9 to 9 m, then an elliptical vault rising 10.6 m more. Wall rings every 0.35 m plus 26 vault rings, door holes, 8 sectors (`Hull sector N`, MeshCollider) each with a shadow-only twin (`Hull shadow N`, Default layer) so an outside sun cannot light the cave. Outside the hull the ground rises steeply to a 21.8 m shelf, so no legal foot exists between hull and shell. |
| Floor | Cave floor near y=0.2 with low noise. A flat basin holds the pool (centre (-5.5, 2)). An east crystal shelf rises about 1.3 m (reserve A sits on it at y 1.24). Scree aprons at the wall foot, except at the doors. Max controller slope 19.3°. |
| Vault ribs | Three Blender rock ribs cross the vault E-W at z = -16, +5 and +26 (Rib_S, Rib_M, Rib_N), legs into the scree. |
| Pool | Turquoise pool on the water contract: surface y -0.9, depth 0.26 m (bed -1.16), fitted wet bank. Walk-out exits (-0.5,-0.15) and (-0.5,4.15) on the east shore, at the first dry ground: the water check walks a straight line at surface level from the pool centre, so exits up on the path fail. |

## Routes

| Route | Knots (x, z) | Notes |
| --- | --- | --- |
| Main S-N | (0,-30.5) (0,-28) (1.5,-23) (4,-17) (6,-10) (3.5,-3) (3.5,5) (4.5,11) (2.5,17) (1,23) (0,28) (0,30.5) | About 66 m, 2.0 m band. It passes about 3.5 m east of the pool shore. |
| Reveal spur | (4.5,11) (0,13.8) (-8,15.7) (-14,18.6) (-17.5,22.8) (-21.3,22.6) (-22.4,19.3) | Runs along the pool's north end, past reserve B, round the north end of the crystal curtain and into the seam bay. |
| Reserve spurs | A: (6,-10) (9,-11.3) (11.5,-12.5) on the east shelf. C: (2.5,17) (4.6,19.3) (6.5,21.2). B sits on the reveal spur at (-9,15.9). | Empty markers `Resonance reserves/Resonance reserve A/B/C`, raycast onto the baked terrain by PostBuild. No mechanism in B7a. |

## Sightlines and the reveal

- **From the south door:** eye (0, 1.65, -30) looks down a gentle slope; the pool glows ahead-left, the rib at z=-16 leads the eye north.
- **From the north door:** eye (0, 1.65, 30) looks across the north landing, pool to the south-west, crystal fans to the right.
- **The seam:** three courses of dressed ashlar (top 1.95 m, stepped) set into the west wall at x -25.95..-24.5, z 15.2–17.8. A strata cheek at (-22, 13.4) closes the bay's south side and the crystal curtain at x -19.4 (yaw 90, scale 1.12/1.25/1.5, about z 13.2–21.4) screens it. The way in is round the north end of the curtain.
- **Evidence:** `seam_hidden` sweep (first collider hit along each ray must be a seam block to count as seen), 64 targets on the ashlar face, from every main-route and spur station at eye height 1.6 m, the orbit camera height 3.2 m and both door eyes: 0 sightings. The reveal spur end sees it (positive control). A fourth course at 2.7 m was visible from the 3.2 m camera eye through crystal gaps, so it was dropped.

## Light plan

- Enclosed room: no camera sky, so nothing pops on entry. Profile `GrottoLook` overrides ambient only: dark teal trilight, sky (.07,.11,.12), equator (.05,.075,.08), ground (.03,.04,.04), fade 0.8 s. Every room material is URP Lit, so the per-camera ambient reaches it.
- All room renderers render on Light Layer 4 only, shadows off; the Lobby sun and neighbour RoomLights (Default layer) cannot light the cave.
- 14 point lights, no shadows, mask Default + Layer 4 (players are lit too): three spire lights (cyan, teal, lilac, +5 to +5.5 m), six fan lights (+3.8 to +4 m), the curtain (+3.6), the seam bay (+3), two hanging clusters (vault −7 m) and a pool glow (-5.5, 2.4, 2). PostBuild clamps each range so the whole light sphere stays inside the footprint (incl. the y −3 floor); after raising the lights only four are clamped, to 6.9–7.9 m.

## Assets

The art lives in `Art/Environment/EchoRealms/CrystalGrotto/`. `Meshes/grotto_art.py` builds every mesh in its own Blender scene and exports FBX with `apply_scale_options="FBX_SCALE_ALL"` and `bake_space_transform=True` (otherwise the Unity root carries rot 90 / scale 100).

| Asset | Use |
| --- | --- |
| Crystal_Spire, Crystal_Fan, Crystal_Small, Crystal_Curtain, Crystal_Hanging (FBX) | Floor clusters, the curtain, and clusters hanging from the vault. One material slot each (emissive crystal or violet crystal). |
| Strata_Boulder, Strata_Cheek, Strata_Shelf (FBX) | Layered rock for door flanks, the seam bay cheek and the scree. |
| Vault_Rib_S/M/N (FBX) | Real-size ribs fitted to the hull formula (Rib_M x ±26.2, up to 19.25 m). |
| Hull, door blocks, seam ashlar (C#) | Generated meshes / boxes saved next to the bake sources (`Rooms/StudioDrafts/CrystalGrotto/Greybox`). |
| Materials | URP Lit: GrottoStrata (procedural banded albedo), Floor, Path, Bank, Ashlar, Crystal, CrystalViolet (emissive), GrottoWater (transparent). |

## Budgets and evidence

Budgets as the Grove: SetPass ≤ 100, tris ≤ 600k, draws ≤ 250 at the fixed Play pose (south door). v04: 101 draws / 21 SetPass / 196k tris. All evidence is in `evidence/B7a/`; see its REPORT.md.
