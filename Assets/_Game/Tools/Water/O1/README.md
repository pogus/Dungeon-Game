# O1 water join (2026-11-09)

COPIES of the user's water shaders and materials, used only where the waterfall meets the hub river.
The originals in `Assets/_Game/Tools/Water/` and `Assets/_Game/Art/Hub/Materials/` are unchanged.

| Copy | Original | Used by |
|---|---|---|
| `SplineWaterfall_O1.shader` (`Custom/URP/SplineWaterfall_O1`) | `../SplineWaterfall.shader` | `SplineWaterfall_O1.mat`, `SplineFoam_O1.mat` |
| `SplineRiver_O1.shader` (`Custom/URP/SplineRiver_O1`) | `../SplineRiver.shader` | `SplineWater_O1.mat` |
| `PondWater_O1.shader` (`Custom/URP/PondWater_O1`) | `../PondWater.shader` | `Hub_PondWater_O1.mat` |
| `SplineWaterfall_O1.mat` / `SplineWater_O1.mat` / `SplineFoam_O1.mat` | `../SplineWaterfall.mat` / `../SplineWater.mat` / `../SplineFoam.mat` | `WaterSpline_new` MeshRenderer slots 0 / 1 / 2 |
| `Hub_PondWater_O1.mat` | `Assets/_Game/Art/Hub/Materials/Hub_PondWater.mat` | `HUB_KeepersCourt/Water/RiverSurface` |

## Switch back (2 minutes, no code)
1. Select `WaterSpline_new` -> MeshRenderer -> Materials: slot 0 `SplineWaterfall`, slot 1 `SplineWater`, slot 2 `SplineFoam` (from `Assets/_Game/Tools/Water/`).
2. Select `HUB_KeepersCourt/Water/RiverSurface` -> MeshRenderer -> Material: `Hub_PondWater` (`Assets/_Game/Art/Hub/Materials/`).
3. Save the scene. The O1 folder can stay (unused) or be archived.
No mesh, spline point or `ValleyRiverB1` value was changed by O1, so nothing else needs restoring.

## What the copies do
- Spline shaders draw in queue Transparent+1, so they always draw after the river (the originals share one queue and sort by bounds, which made the tail pop over or under the river).
- `WaterFootO1.hlsl` (shared): `s` = metres from the river cap line `_FootLine` (positive = upstream).
  - `_PoolLevel`: the dipping tail's top vertices are lifted to the river level (no height step).
  - `_FootZone.xy`: s range where the foot effect fades in (full at x, off at y). Upstream of it the fall looks exactly as before.
  - `_TailFade`: x/y = s where the tail starts fading / is gone (the river shows there), z = tint toward `_PoolTint`, w = flatten normals.
  - `_FoamLine`: plunge foam band: x = s of the line, y/z = width upstream/downstream, w = max alpha.
  - `_FoamNoise`: x = noise scale, y = slow downstream drift (m/s, steady, no flicker), z = line wobble (m) so nothing is straight.
- `PondWater_O1`: `_RiverFade` x/y = side where the river alpha is 0 / full, z = wobble (m). Hides the river mesh's straight cut end under the plunge foam.

## Trap
Sampling `_CameraDepthTexture` (SampleSceneDepth) in these transparent spline shaders turned the whole fall and river BLACK in renders with post-processing
(Bloom/Tonemapping) on, fine with post off. Cause not found; the depth soft-edge was removed. Don't add it back without testing a post-processed render.
