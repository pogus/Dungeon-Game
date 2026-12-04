
# B6: Grove polish, then multiplayer and floor closeout
State: commit 2ec10f4. Validate 11/11. Play cost: 85 SetPass, 530k tris. Read PHASE_B_PACKAGES.md (the B6 section), ARCHITECTURE.md (network contract, isolation), evidence/B5b3/PROGRESS.md, and LEDGER ER-54..65. Before each Play step, check that no ConnectionApprovalDialog is open. If one is, do the Edit-mode work and report.

0. **Small polish, from Claude's review of the B5b-3 sheets:**
   - The survey stone reads dark and bin-like from the follow camera. Make it lighter, lower and wider, with moss on top, and keep the gauge marks.
   - The reveal is still faint at the ~9 m follow camera. Add one more contrast/width step. Keep the slow fades and no flashing.
   - Remove the thin dark slivers along the ShrineRock edges.
   - Rebuild, PostBuild, validate 11/11 and re-measure the Play cost.
1. **Two-peer test**, using the skill's "Multiplayer on one PC" recipe: host in the main editor, client in the ParrelSync clone via DevCloneAutoPlay. Load an isolated test floor that contains the Grove (a test FloorConfig under the Echo test area only, never a live pool or LevelCatalog). Prove each of these with logs and captures from both sides:
   - (a) Per-room sky and light do not change the other peer when that peer is in a different room.
   - (b) The survey-stone reveal is local to the peer who pressed it.
   - (c) The shrine opens once on the server and shows open on both peers.
   - (d) A late join after the shrine opened sees it open with no replayed sink.
   - (e) Both peers can walk through both doors.
2. **Placement rate.** The Grove places on only 7/64 stock Level01 floors. Find out why (footprint vs graph, socket count/orientation) and raise the rate in the Echo test pool without touching the live pools. Report the before and after rate across 64 seeds, and prove the legacy layout hashes are unchanged.
3. **Evidence:** both peers' logs, captures and a short 2-peer mp4 if feasible. Update PROGRESS (evidence/B6/), LEDGER and commit_paths.
