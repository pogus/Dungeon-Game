# B7a2 progress (opus-B7a2)

- 2026-12-04T21:58:12Z lock taken at dddc6b5. Read header, sol_B7a2, B7a PROGRESS/REPORT, GROTTO_PLAN, skills.
- 2026-12-04T22:05:33Z Blender (live, own scene GrottoArtB7a2; user scene 'Scene' untouched): grotto_art_b7a2.py exported 15 FBX (Crystal_Hero 10.3 m, Hero_Plinth, Cluster_M/L, Shards, Submerged, Stalactite_A/B/C, Stalagmite_A/B, Rock_Column, Rock_Arch, Fx_Shaft, Fx_Card). Evidence: added hero_door view + sunleak mode to CrystalGrottoEvidence.

## v05 (iteration 1), 2026-12-04 ~22:16 UTC
- Prepare v05 OK, build OK, PostBuild: 143 renderers on L4, 18 lights clamped inside the footprint (`postbuild_v05.txt`).
- Validate 11/12: FAIL route_camera_clipping 15/7360, the eye/near plane intersected "Fx haze vault" (a 30x9 card at y 7..16 over the route).
- Shots `shots_v05/` (6, incl. hero_door). Critique at 960 px (`v05_quad.png`): the hero is invisible from the south door (the amber shaft at (-9.5,-10.5) and the west column (-8.2,-18) sit exactly on the door-to-hero line); the pool and wet floor read milky white (skybox environment reflections); the floor is still one grey plane; the shaft reads as a solid orange pillar; the arch at z 29.55 hangs overhead, out of frame.
- v06 fixes: environment reflections off on all grotto Lit materials; water darker teal; shaft moved east (12.2,-1.5), alpha .3 -> .15; haze vault removed; west column to (-17,-9); arch to z +-26.6; ground slabs + cracks + wider lichen + more sparkles; two cool clusters inside the arch.

## v06 (iteration 2), 2026-12-04 ~22:30 UTC
- Validate 10/12: FAIL route_camera_clipping 3/7360 (reveal spur camera vs "Fx halo hero"), then 1/7360 (vs "Fx haze north") after the halo was narrowed; FAIL deterministic_bake_hash (saved != rebuilt, rebuilt stable).
- Bake hash root cause, proven by file hashes before/after: Prepare writes GrottoGround/GrottoWater.mat raw; the Studio build hashes those files, its Refresh reimports them, URP import validation normalizes them in memory (_EMISSION keyword order, _SrcBlend) and PostBuild's SaveAssets writes the normalized file. Fix: Materials() force-imports every grotto material synchronously and saves again before returning.
- Shots `shots_v06a/` + `v06a_quad.png`: the arch now frames the first view (foreground/middle/back), the pool glows teal, the hero reads in shot_pool. Still too dark (mean luma 23-31), shaft reads as a solid orange pillar, floor cracks too strong.
- v07 fixes: ambient raised to indigo (.17,.17,.32)/(.13,.11,.24)/(.08,.07,.14); all point lights x1.4; shaft alpha .07; crack contrast .3; haze north removed; halo hero narrowed (9x12) behind the hero.

## v07 (iteration 3), 2026-12-04 ~22:50 UTC
- First v07 build: 11/12 (bake hash). A forced ImportAsset did not normalize; `BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords)` matches the normalized file byte for byte, so Materials() now calls it for every URP/Lit grotto material. Rebuilt v07: **validate 12/12** (`validate_v07.json`, bake hash a38589ad... saved = first = second), floors 3/3, overlap 0, unreachable 0.
- v07 SeamSweep PASS (`seam_hidden_v07.csv`): main 0/71, main cam 3.2 m 0/71, doors 0/2, spurs 0/16, reveal 8/37.
- v07 shots `shots/` (6), `v07_quad.png`: luma barely moved (22.6-28.8) despite ambient + lights x1.4. Forward+ (no per-object limit), so the cause is reach: 6-9 m lights in a 55 x 65 m room leave most floor unlit. The orange "pillar" right of centre is the shaft cylinder seen end-on through its whole height.
- v08 plan: paint static crystal-light pools into the ground emission map (18 Gaussian spots at the crystal groups, cyan/teal/lilac/cool/amber); shaft alpha .045.

## v08, 2026-12-04 ~22:45 UTC
- Validate 12/12 first try (`validate_v08.json`). Shots `shots_v08/`, `v08_quad.png`: luma identical to v07 (22.5-28.8), no ground glow pools visible.
- ROOT CAUSE of "crystals few and dim" (B7a too): every grotto Lit material had `_EMISSION` OFF in the saved file. Lit() set GI flags None; URP's BaseShaderGUI.SetMaterialKeywords (run on reimport, and now by our normalization) disables _EMISSION when flags are None (tested: None -> off, RealtimeEmissive/BakedEmissive -> on). Fix: RealtimeEmissive. Same `MaterialGlobalIlluminationFlags.None` pattern exists in HallOfFacesCandidate, LastWayOutCandidate, TempleDetailP3b, HubBuilder (not touched: open thread).
- Next: v09 with emission restored.

## v09, 2026-12-04 ~22:48-23:00 UTC (selected candidate)
- Emission fixed (GI flags RealtimeEmissive). Validate 12/12 (`validate_v09.json`, floors 3/3, overlap 0). Shots `shots/` (luma 25.6-47.4), `v09_quad.png`.
- Trap: the first shots run after the emission change showed a flat grey floor and a white character in entry_S (luma 31.2): async shader compilation placeholder for the new _EMISSION variants. Re-run (`shots/`, entry_S 25.6, other 5 identical) is clean; first run kept as `shots_v09_firstcapture/`.
- SeamSweep PASS `seam_hidden_v09.csv`: main 0/71, main cam 0/71, spurs 0/8+0/8, doors 0/1+0/1, reveal 8/37.
- Walks: walk_sn 88.0 s luma max 12.70/255 (frame 1, pre-teleport; in-walk 10.56 at f1623); walk_ns 49.2 s max 14.34 (frame 1; in-walk 2.70). PASS.
- Sunleak (`sunleak/`): fixture sun with Lobby values; 0.000 mean diff, 0 px > 8 at 3 poses, also with the shadow twins removed: room renderers are on Light Layer 4, the sun is masked Default, so it cannot light the room at all.
- Play cost `playcost/grotto_v09_S_summary.txt`: draws 146, SetPass 28, tris 275,302. PASS.
- Legacy `placement/legacy_hash_comparison.txt`: 600/600 identical.
- Contact sheet `contact_sheet.png` (5 BEFORE/AFTER pairs + hero door). Console 0 errors, Play stopped, Profiler off, Lobby_scene open.
- Raw walk frame folders deleted after encoding (as B7a; luma is measured on the mp4). Lock set to owner: none. commit_paths.txt written. DONE.
