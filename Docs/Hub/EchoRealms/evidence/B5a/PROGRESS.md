# B5a progress (opus-B5a)
- 2026-12-02 start: read spec, lock taken. Unity idle on MainMenu, 0 compile failures.
- v01 built through the Studio (job forgotten_grove, Outdoor illusion). First validate failed 6 checks; fixed by: splitting the main band at the span deck (deck is a feature, not Ground), densifying route bands to the baked surface every 1 m, bake order (main north after the shrine track), a perched-stream bench + culvert cover stone, full fin colliders, portal reveal liners over the shell door frame, smoothing the loop bend.
- v01 validate: ALL PASS (continuity, slope 20.35 max, water, features, ID sweep 109 feet / 2180 views / 0 forbidden px, camera clipping, bake hash 79a7bf09...). Evidence in checks/.
- Seeds: forced 64/64 clean (192 B3 PASS); in-memory Level01+grove 64/64 clean, grove on 7/64 (21 PASS); legacy SHA-256 600/600 identical; Level01 never dirtied.
- Walks: S->N + overlook 34/34, N->S 25/25; luma max 10.29/255; tile normal max 23.37 deg; feet y -0.54..5.58.
- Doors + cost: closed/open/sealed views; Play fixed SW entry 64 draws / 20 SetPass / 106k tris; 95 solid colliders, 4 major mesh colliders, 52,292 collision tris.
- Studio window captured from its own back buffer (ER-28 fixed via ForgottenGroveWindowGrab). Skill patch add-only in agent_skill.patch. REPORT.md text handed to Claude in the handback (subagent file writes for reports are blocked).
