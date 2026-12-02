# B5a Forgotten Grove greybox: report

**Result: PASS (greybox, not production).** Built by an Opus agent on 2026-12-02. Reviewed by Claude Opus (orchestrator), who looked at `captures/top_down_plan.png`, `01-entry_SW_fixed.jpg` and `10-raised_max-jump_view__overlook_gallery_.jpg`.

Studio job `forgotten_grove`, kind 2 = Outdoor illusion (Echo), candidate `Rooms/StudioDrafts/ForgottenGrove/v01/`.

| Check | Result |
|---|---|
| Studio validate v01 | ALL PASS. Continuity 25,189 samples. Bake hash 79a7bf09… |
| Studio floor audit | 3/3 floors, 0 overlap, 0 bad sockets, 0 holes |
| Max path grade (validate) | 24.999° on MainNorth, at the 25° limit |
| ID sweep, sealed Studio | 109 feet, 2,180 views, 0 shell px on the route, the overlook and both collar turns |
| Camera clipping | 11,540 samples PASS |
| 64 seeds, forced pool (grove + stock start/end) | 64/64 clean; B3 checks 192/192 PASS |
| 64 seeds, in-memory Level01 copy + grove | 64/64 clean; grove placed on 7/64; B3 21/21 PASS; Level01 asset never dirtied |
| Legacy layout hashes | 600/600 identical to the B1 SHA-256 sweep |
| B3 check time, mean/max ms (forced) | collar flatness 0.7/4.1, footprint 25.9/62.9, capsule-jump containment 225.8/264.4 |
| Walk S→N + overlook detour | 34/34 stops, grounded 640/640, 79.7 s |
| Walk N→S across the deck | 25/25 stops, 64.1 s |
| Max luma jump | 7.89/255 (S→N), 10.29/255 (N→S); limit 20 |
| Slope actually walked | tile normal ≤20.92° (S→N) and ≤23.37° (N→S); path slope over 1 m ≤19.3° / ≤15.6° |
| Heights | ground −1.10..11.94 m; feet y −0.54..5.58 m |
| Draws / SetPass / tris, SW entry view, in Play | 64 (134 in the first loading frames) / 20 / 106k, all within 250 / 100 / 600k |
| Colliders | 95 solid (≤220), 4 major MeshColliders (≤20), 52,292 collision tris (≤120k); prefab has 69 renderers, 54,686 tris |
| Stock comparison (Edit-mode frustum estimate) | grove 52 renderers / 54k tris vs stock Level_Start 78 / 56k |
| Door views | connected closed, open and sealed renders in `doors_cost/` |
| Studio window screenshot | `studio/studio_window_grab.png`; shows Room kind = Outdoor illusion (Echo) |
| Editor state | Play stopped, 0 compile failures, 0 console errors; lock "owner: none" |

- **Stock cost:** only an Edit-mode frustum estimate, not a Play measurement.
- **Play-route "FAIL Echo presentation":** an artefact of the harness's unsealed Skyline. 683 of 2,180 views see void through the open doorways, and none of them show shell pixels. The sealed Studio sweep finds 0 forbidden pixels.

## Claude review notes
- Layout, relief and routes match GROVE_PLAN.
- Concealment works structurally, but the fins read as flat grey slabs and the sky is a flat orange-brown gradient. Neither reads as outdoors yet, and both are B5b's main job.
- The brown "Studio stone pieces" on the far edges are visible from the overlook. In B5b they must become cliffs, ruins or wooded ridges.

## Known issues for B5b
1. Play-route harness Skyline is unsealed. Seal it, or treat socket openings as neighbours.
2. The spawn camera starts outside the south door and sees the shell or brick. In game, a neighbour room fills that view.
3. Span deck has 0.14–0.2 m lips at both ends. They are walkable, but the ground check reads 57°/37° at the edges. Ramp them.
4. MainNorth grade is 24.999°. Ease it by about 2°.
5. The grove places on only 7/64 stock Level01 floors. Tune before it goes into a pool.
6. Greybox fins read as flat slabs; rock art, foliage and dressing are still to do.
7. The walk videos run at about 8 fps because the editor was unfocused. They show the route, not how it feels.
8. The csv `connected` flag reads False on the open-door view. The image does show the neighbour.
9. MainMenu.unity was dirtied in memory by the door/cost tool. Nothing changed on disk; don't save it.
10. The SW entry draw count comes from the Studio harness, which has no neighbour rooms.
