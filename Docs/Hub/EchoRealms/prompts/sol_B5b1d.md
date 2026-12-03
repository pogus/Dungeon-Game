
# B5b-1d: close the Grove look pass (v02, fourth agent)
State is committed as 446d15f. Read the end of evidence/B5b1/PROGRESS.md and LEDGER ER-38..41 first. Traps: delete `v02-built.json` before rebuilding (ER-34); run `ForgottenGrovePostBuild.PostBuild` after every rebuild; the "auto" camera pose lands outside the room, so use `ArmFixedCamera("-1,1.65,-32,13,2,14")` (ER-39); after a domain reload, make one trivial mesh read before the real one (ER-41). Unity MCP answers again. If Play stalls, the modal MCP dialog may be back (ER-38): stop and report rather than wait.

In order:
1. Walks: run the S->N and N->S play-routes through both doors (copy route-v02-sn/ns.json over route-v02.json). mp4 >= 24 fps; frame-to-frame luma jump < 20/255.
2. Play cost on the fixed SW camera: draws, SetPass, tris and a profiler CPU/GPU ms sample, plus the same for the stock job 0010. Budgets: draws <= 250, SetPass <= 100, tris <= 600k. Merge the crest and canopy materials, and use LODs or impostors on the library trees until the room is within budget.
3. Clear the last camera sample: crest hole near (3, -33), then rebuild, PostBuild and validate. Full validate must be 11/11.
4. Look, from Claude's review of f2-03-meadow_fork.png: the far-left cliff has a jagged, picket-like top and a tall straight slab. Make it eroded and rounded, with canopy over the edge. Add from refs 01/02/05: flower beds, denser understory along the paths and banks, and 1-2 restrained warm light shafts or glowing accents. The accents must not flash.
5. Re-make the contact sheet (v01 | v02 final) and the reference sheet, then update PROGRESS/LEDGER/REPORT.
