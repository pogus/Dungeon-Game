
# B5b-1e: Play evidence for the Grove v02 look pass
State: commit ed49c11, validate 11/11. The Unity editor was restarted at 00:17 on 12-04 and the MCP connection is approved, so Play should run normally now. Read the end of evidence/B5b1/PROGRESS.md and LEDGER ER-38..45. Do a 10-second Play smoke test first. If Play is still slow, stop and report.
1. Walks: run S->N and N->S through both doors (copy route-v02-sn/ns.json over route-v02.json; ER-43 frame clock). Both need an mp4 at >= 24 fps and a frame-to-frame luma check < 20/255.
2. Play cost on the fixed SW camera with `ArmFixedCamera("-1,1.65,-32,13,2,14")`: draws, SetPass, tris and a profiler CPU/GPU ms sample. Measure stock job 0010 the same way. Turn the Profiler OFF afterwards, because it filled 9 GB last time.
3. If tris > 600k or SetPass > 100: add LODs or impostors to the library trees (LODGroup with a crossfade, no pop flashing), merge the crest and canopy materials, and trim bed/understory density if needed. Re-measure, then rerun PostBuild and the full validate, which must stay 11/11.
4. West inlet: two dark rock pillars seem to hang without ground contact. Ground them or remove them, and show the before/after on the same camera.
5. Write the REPORT section for B5b-1 (as text in your final message if the file is blocked), plus PROGRESS and LEDGER.
