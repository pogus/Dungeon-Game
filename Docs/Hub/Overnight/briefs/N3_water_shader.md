# N3 - A nicer water shader for the river (Owner: Astra, night 11-08/09). SHADER AND MATERIAL FILES ONLY: no scene edits.

READ FIRST: Docs/Hub/Overnight/N_PROGRESS.md and N_RULES.md.

## Goal
The river (HUB_KeepersCourt/Water/RiverSurface, mesh Hub_RiverSurface_V3, material Assets/_Game/Art/Hub/Materials/Hub_PondWater.mat, shader Assets/_Game/Tools/Water/PondWater.shader) should look better than a flat blue sheet with a foam line: small waves/ripples and gentle movement, some CLEARNESS (see the river bed in shallow water near the shore, deeper and darker towards the middle), soft sky reflection (fresnel), a subtle sun glint. Keep the cartoon look (the scene has black outlines and soft colours), stay cheap enough for mid hardware (PC first; mobile is NOT a goal now).

## Keep (do not break)
- The depth-based shore foam, _FoamMax (cap 0.55), _FoamInterior and the vertex-colour.g 'shore proximity' input that ValleyRiverV3.cs writes. White foam all over the bridges was a bug: foam must stay a thin soft line at banks and posts.
- The vertex alpha fade (soft join with the waterfall pool) and _PoolColor.
- Do NOT edit SplineRiver.shader / SplineWaterfall.shader / SplineWaterfall.mat / WaterSpline_new: that is the user's own waterfall.
- NO flashing or flicker (slow movement only; wave speed low; no strobing specular).
- Work on a COPY first: create PondWater2.shader + Hub_PondWater2.mat, test them by assigning to RiverSurface, and keep the original shader and material untouched so the user can switch back (the user may also later remake the river mesh; the shader must only rely on the existing vertex data + depth + normals, nothing exotic).

## Suggested ingredients (use judgement)
- Two scrolling normal maps (Assets/_Game/Tools/Water/WaterNormal.png exists) at different scales/directions, low strength; flow direction can follow the river (+x to -z, check the mesh) or be generic.
- Colour by depth: shallow tint (turquoise, bed visible through transparency) -> deep tint, using scene depth (URP depth texture is on for the PC quality level).
- Fresnel edge brighten, tiny specular highlight from the main light, cartoon-quantised if it suits the scene.
- Small vertex-free wave motion is not needed (the mesh is 1 m cells): do it in normals only.

## Verify
Screenshots (Camera capture) at 1.7 m and from above at 6 spots: at the waterfall pool, under both bridges, a wide bend, a shallow bank and a deep centre, saved to Docs/Hub/Overnight/reports/N3_*.png with a before set; console 0 errors; report reports/N3.md. Use Sol later for a critique if wanted (Claude will do that). Leave the choice (copy vs original) clear in the report. No scene saving needed unless you changed the material assignment: say so.
