
# Package B5b-1: Forgotten Grove look pass (v02)
Scope: PHASE_B_PACKAGES.md row B5b (look half only) and GROVE_PLAN.md "Composition and space", "Asset shortlist and creation", checkpoint 3. Copy v01 to `Rooms/StudioDrafts/ForgottenGrove/v02/` (new Studio version of job `forgotten_grove`); v01 stays as the rejected/before version. Read evidence/B5a/REPORT.md first (incl. Claude review notes and Known issues).

Goal: a player at either collar, on the route and at the overlook must genuinely believe they are outdoors in a forgotten spring grove (refs 01, 02, 05 in references/). Concretely:
- Sky: replace the flat orange-brown gradient with a convincing warm daylight sky (gradient + soft clouds, sun high WSW, distance haze) on the camera-scoped Echo sky from B1. Must still pass B1/B3 two-room isolation.
- Turn the greybox fins and brown edge pieces into believable layered horizon: rock cliffs and bluffs with strata, two layers of overlapping wooded ridges fading into haze, canopy edges. No visible straight edges, repeated borders or box silhouettes from any legal eye point.
- Split Spillway: fitted stone piers, cross-span and falling water as a readable focal point from the south collar.
- Foliage: preview and pick ONE cohesive family (candidates in GROVE_PLAN asset table; check D:/GameAssets/catalog/ASSET_GUIDE.md); clustered trees framing the span, ferns/grass/flowers via the B2 scatter rules, kept out of path clear width/headroom. Record provenance/licence of every asset used.
- Water: stream with banks and flow from source to culvert, shallow walk-out-safe; culvert visibly blocked.
- Fix B5a known issues 1-5 (harness Skyline seal, deck lips ramped, MainNorth grade eased ~2°, spawn-camera view, and investigate placement rate 7/64 - report options, don't change live pools).
- Leave the survey stone, shrine mechanism and audio for B5b-2; keep their spots clear.

Evidence (evidence/B5b1/): matched before(v01)/after(v02) captures on the SAME cameras with Claude-visible labels (south collar first view, north collar first view, meadow fork, spillway base, overlook two angles, west inlet, raised max-jump); a reference comparison sheet (v02 next to refs 01/02/05); all B3 checks + ID sweep 0 shell px on route/overlook/collars; real PLAYER_master walks both ways as mp4 (focus the Game view or render at fixed timestep so the video is >=24 fps), luma jump <20/255; draws/SetPass/tris/colliders and a Play-mode profiler sample (CPU/GPU ms) vs a stock room in Play; LEDGER.md updated. Stay inside budgets in ARCHITECTURE.md or report the variance.
