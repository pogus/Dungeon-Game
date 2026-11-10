# MASTER PLAN v2 (2026-11-10): refinement round on the temple awakening
Branch: `refine/temple-awakening-v2` (from ac37291). Safety net: tag `baseline-awakening-v1` and branch `baseline/awakening-v1` are pushed. Final result goes to a pushed branch; the user merges to master.
RULES: unchanged (N_RULES.md, one scene writer via UNITY_WRITE_OWNER.txt, never load a backup over the open scene, save the scene first if dirty, no flashing, no military, archive never delete, low poly). ONE heavy job at a time, 2 min pause between heavy jobs. Each package: backup scene, build, render check, console 0 errors, commit on the branch, append to N_PROGRESS.md.

User refs: Docs/Hub/Overnight/user_feedback/1110/ (img12..21, copy from Screenshots).

## Order (serial)
A0  Done: baseline tag/branch pushed, work branch created.
A1  Cleanup + doors (Sonnet code-agent). (a) Remove the OLD temple animation (N4 TempleAwakening / TempleAwakeningN4, old portal copy, disabled archive objects that P6 replaced). Archive to D:\GameAssets\Archive as unitypackage first, then delete from scene/repo. Also delete old scene backups in Docs/Hub/backups that are untracked (keep the 3 newest + baseline tag). (b) Door gaps: measure each Door_SinglePlank leaf against its frame/opening (img12) and fit width/height so no gap shows, hinge kept, capsule test stays 21/21.
A2  Platform + stairs (Opus). Replace the copy-pasted House stairs with one wide natural stone stair, remove the fence between, matching the plaza stair. Rethink layout (see "Layout options" below) and show 2-3 options as renders BEFORE building; build the chosen one. Hide the black line when dormant (img18). Break up straight lines (path from pillars to centre and out to the temple): slightly curved/wobbling, varying width, small branches, via a seeded noise offset. Lines and border runes are OFF when dormant and light up only when the energy arrives (img17: border glow travels around corners, no blue when dormant).
A3  Pillars + platform circle (Opus). Each pedestal lights up when it holds a crystal and goes dark when removed (own glow value, eased). Centre rune circle spins slowly when activated, for a while then eases out (no flicker).
A4  Temple front rebuild (Opus, the main task, img13/14). Dormant: a normal temple, wall front aligned with the first wall line, ONE small door, walls covering the red areas, and a real decorated INTERIOR room behind it (carved walls, runes from the library, vines, floor, light). No portal visible inside the door while dormant. On awakening: a mechanical transformation (slabs slide, plates turn, door frame grows) turns the wall area into the big portal; the interior closes off (collider disabled, wall slabs fill). Portal bigger, plus a lintel/crown on top so the upper red area is not empty (rune frieze or a tall arch). Reversible exactly as now.
A5  Heads (Opus). Each of the 6 heads gets a master rune on the forehead and its own colour (yellow, red, blue, green, violet, orange; colours in one config array to change later). Per-head state: Activate(i, bool) lights rune + eyes, default all dark after the awakening finishes except as set by the level-progress bool array (hook only, no saving yet).
A6  Rune library everywhere (Sonnet code-agent). Replace the repeating runes on the 3 bridges and the jetty posts (img19..21) with glyphs from Runes library (seeded, no repeats beside each other). Verify the rune library files are committed in the repo (Assets/_Game/Art/Hub/Runes).
A7  Known imperfections: (a) pale stone on heads/towers/pillars: match temple material tint, (b) bluer band on the fall above the foam, (c) spline right edge 1-2 m short of the NE bank, (d) video: camera moves, crystals larger in first frames, (e) scene size 65 MB: see Git LFS note (needs user decision, do not enable without asking), (f) PurrNet sync of crystals and the awakened bool: only if time, as a separate package after the visuals.
A8  Final: re-render the full-cycle video, before/after collages, REPORT, Discord post (discord_report.py), push the branch, no merge.

## Layout options for the platform (A2, to show the user)
1. Single terrace: round plaza flows into ONE wide stair that is exactly as wide as the platform entrance; the temple stair is the same width. No second platform.
2. Merge: the square platform sits inside the circle plaza as a raised inner dais, with 4 pedestals on the dais edge.
3. Keep the square, but add a stone causeway of the same width to the plaza and to the temple stair (all three share one axis).

## Who does what, and Fable 5.2
- Sonnet code-agent: A1, A6 (routine, measurable).
- Opus (shifting-reliquary-agent): A2-A5, A7 (visual judgement).
- Astra: measurable sub-jobs only (collider tests, vertex counts, walk routes) if ChatGPT is idle.
- Fable 5.2 recommendation: use it on A4 only (the temple front: hardest geometry and mechanical animation, where the last round got everything right except this one point). Everything else runs on Opus/Sonnet. Use the reset only if Fable has finished the A4 geometry and is below ~15% budget while the remaining work is the render check; I will tell you before that point. If Fable's first A4 attempt is not clearly better than Opus on the render check, switch back to Opus and do not spend the reset.

## Update 2026-11-10 (user decisions)
- Git LFS: YES. After A1 commits, `git lfs track Lobby_scene.unity` on the work branch, no history rewrite. Commit the scene only at package milestones (free LFS quota ~1 GB).
- Astra (ChatGPT) is used for measurable work: A6 (bridge/jetty rune swap), the measurable parts of A7 (spline edge, stone tint values), and walk/collider tests after A2, A4. It cannot see images, so Opus/Claude judge renders. Serial only, behind UNITY_WRITE_OWNER.
