# A3: per-pedestal light, spinning centre circle, travelling temple-wall energy (2026-11-10)

Builder: `Assets/_Game/Scripts/Editor/Hub/PlatformA3.cs`, menu `Tools/Reliquary/Hub/A3 Build pedestals + circle + temple energy`
(idempotent, rerun after moving things), `A3 Tests`, `A3 Render checks` (writes `Docs/Hub/Overnight/reports/A3/`).

## 1. Pedestals light one by one
- Each `P1_Platform/OrbSocket_i` got `A3_PedestalGlow` (mesh `Meshes/A3_PedestalGlow_i`, 112 v, material `A3_PedestalGlow`,
  shader `Reliquary/Hub/PedestalGlow`: additive wash on the 4 shaft faces, seam bands on the cap and the top socket, a pool
  on the steps and floor; 0.09 Hz breath, no flicker) and `A3_PedestalLight` (point light, range 3.6, off while empty).
- `OrbAltar` keeps a per-pedestal eased value (`pedestalFadeSeconds` 1.2 s, smoothstep). A crystal placed on socket i lights
  that pedestal's glyph ring, glow and light; taking it off fades them out. Independent of the full awakening.
  New API: `IsFilled(i)`, `PedestalGlow(i)`, `OwnerOf(t)`, `ApplyVisual(all, p0, p1, p2)`, `OnPedestalChanged(int, bool)`
  (UnityEvent) and the C# event `PedestalChanged`. A beam belongs to pedestal i when it sits under `diamonds[i].parent`;
  beams under no socket still follow the all-filled progress.

## 2. Centre circle spins
- `Rune_Lines`, `Rune_Glyphs` (carved) and A2 `Energy_RuneLines`, `Energy_RuneGlyphs` were split at r = 4.5 m.
  The outer part stays on the original objects (MeshFilter now `Meshes/A3_*_Outer`); the centre part lives under
  `RuneFloor/A3_CentreCircle` (`Centre_*`, same materials).
- `PlatformCircleA3` on that pivot turns it on the P6 clock: eases in 2-5 s, 10.3 deg/s, eases out 18-24 s, 180 deg in all
  (the square frame lines up again), angle 0 at s = 0 exactly. Reverse plays back through the same function (2x).
  Its own `PlatformEnergyA2` drives the centre energy copies.

## 3. Temple-wall energy travels
- Old P3a straight conduits (6 renderers named `Conduits` under
  `TEMPLE_Expedition/P3_TempleDetail/RuneSquares/Floor1_{Front,East,Back,West}/Chain*/Conduits`) are ARCHIVED: disabled,
  meshes and the `RuneSquareSet.conduits` array untouched.
- New scene root `A3_TempleEnergy` (pose = `P6_TempleAwakening`) with `Energy_TempleWalls` (mesh
  `Meshes/A3_TempleWallEnergy`, 2886 v, material `A3_TempleEnergy`, shader A2 `Reliquary/Hub/EnergyFlow`).
  Starts on the forecourt vein at the top of the temple stair (6.1 s), runs along the terrace to both wall feet, climbs,
  passes every RuneSquare, rounds the front and back corners, ends curling up at the back (20.8 s). Seeded wobble
  (`RuneSequence.SeedFrom("A3/temple/east|west")`), varying width, 67 twigs/forks/climbers. Dormant: renderer off.
- `RuneSquareSet` arrival mode: each square turns over 2.2 s from when the energy reaches it (8.6-22.2 s).
  `TempleAwakeningP6` drives `templeEnergy` and `platformCircle` from Evaluate.

## Switch back
- Pedestals: clear `OrbAltar.pedestalGlows` / `pedestalLights` (or disable the A3_ children).
- Circle: put `P1_Rune_Lines` / `P1_Rune_Glyphs` back on `RuneFloor/Rune_Lines` / `Rune_Glyphs`, rerun A2 Build for the
  energy overlay, disable `RuneFloor/A3_CentreCircle`, clear `P6.platformCircle`.
- Temple: disable `A3_TempleEnergy`, clear `P6.templeEnergy`, re-enable the 6 `Conduits`, and empty
  `RuneSquareSet.arrivalSeconds` (Inspector) to go back to the old window mode.
