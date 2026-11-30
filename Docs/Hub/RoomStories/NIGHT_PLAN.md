# Night plan 2026-11-28 -> 29 (Opus coordinating; user asleep, wants a morning report with images + video)

Order (one Unity writer at a time; lock `Docs/Hub/UNITY_WRITE_OWNER.txt`):
1. [running] Opus builder: Unresolved Route Check + Keeper's Cache candidate (spec prompts/astra_phase2.md -> PHASE2_BUILD.md).
2. Fable reviews the Cache captures -> FABLE_REVIEW_cache.md; builder fixes the top issue; recapture the same cameras (`*_v2.png`).
3. Build The Last Way Out, then Hall of Missing Faces from `plans/*.json` through Studio (candidates, NOT in pools);
   route check + real-controller traversal + captures; Fable review each, one fix pass each.
4. Opt-in `maxInstancesPerFloor` on RoomDefinition (default 0 = unchanged), verified over seeds (Astra's suggestion).
5. Morning report: published HTML page (phone-friendly) with before/after captures + a short walkthrough video (Play frames -> mp4),
   what Astra/Fable found, the decision, what was built/tested (idle launch / structural audit / real traversal separate),
   asset paths, top remaining improvement. Also replayability section.

Model fallback: Codex Astra hit its usage limit at 22:30 (reset 02:40). After 02:40 Astra may take implementer role back
for step 3 if quota allows; on any model failure, continue with Claude Opus. Fable = designer/reviewer (Claude agent model "fable").
Never commit/push. Never change active pools or lockDeadEndVaults. Chest reward stays empty.

## Progress log
- 23:17 phase 2 done (route check 13 PASS / 4 FAIL catches all known bypasses; Cache v01). Fable review -> FABLE_REVIEW_cache.md.
- 23:39 Cache v02 done (emblem moved, all checks PASS, v02_walkthrough.mp4).
- 23:40 Cache v03 composition/light pass started; Claude 5-h limit hit 00:xx, resumed 01:41. v03 captures exist; traversal/video pending.
- Claude 5-h window near 100%: per GPT_ROUTING, Last Way Out build goes to Codex Astra after 02:40 (Unity exception), Opus only coordinates/reviews.
- Remaining: Last Way Out -> Hall -> maxInstancesPerFloor -> morning report page (images + v02/v03 video).
- 02:05 morning report v1 published: https://claude.ai/artifact/Hp8SoqNn9wjKGtzBqAHvpC (source scratchpad/report + Docs/Hub/RoomStories/report). Update #lwo section when Astra's LWO_BUILD.md lands (launcher bdv2c2bmp waits for 02:42).
- 02:59 Astra hit Codex limit again (reset 07:42) after first LWO captures (job 96c6f18e52d94b049c1a2b381bee41ce); Opus builder took over LWO at 03:00.
- 03:25 LWO built (Opus over Astra's pass), all checks PASS, weak look vs concept; report v2 published; Fable review running -> FABLE_REVIEW_lwo.md, then one Opus fix pass.
- 03:42 LWO v3 done (Fable review + fix pass), report v3 published. Next: Hall of Missing Faces (Opus builder), then maxInstancesPerFloor.
- 04:47 Hall built (job bc218f2025874358868c648f4d51414c v01), all checks PASS, look gaps in HALL_BUILD.md. Claude 5h limit ~99%: maxInstancesPerFloor NOT done; Fable review of Hall NOT done. Report updated with Hall. Remaining for next session: Hall Fable review+fix, LWO art pass, maxInstancesPerFloor.
- 04:50 report v4 published with Hall: https://claude.ai/artifact/Hp8SoqNn9wjKGtzBqAHvpC . Session stopped at Claude usage limit.
- 06:46 maxInstancesPerFloor done (600/600 identical at cap 0; cap works, 0 audit failures). Fable Hall review done -> FABLE_REVIEW_hall.md. Hall fix pass started.
- 07:05 Hall v2 fix pass done, report v6 published. Night plan complete except: LWO art pass, Hall real statue models (user decisions pending: chest reward, pools, commit, vault key).
- 11-29 user video review (USER_REVIEW_1129.md): DressingAudit added; Cache v04, generator upper-level sockets, LWO v4 (real upper door), Hall v3 (library statues, carved face) all PASS. Report v7 published. Open: art direction (Hall reliquary boxy, LWO slit flat, outline on beams); user decisions unchanged.
- 11-29 vault key: Cache chest reward = team vault key (user's call); vaults lock only with a reachable key; all checks PASS except 2-player test (not run). Report v8.
- 11-29 pm Codex GPT-6.2-Sol: vault key 2-player 6/6 PASS (late-join fix LevelSession.cs:302 bufferLast); Hall art candidate v02 (job bc218f20 v02) all checks PASS, Opus verdict = draft (light not singling keeper from entrance, few/small statues, cool/grey, casket+face plain, missing side stair to visible niche). Report v9. Clone licence fails inside Codex sandbox: launch clone from Claude shell.
- 11-29 eve: commit 169fedd (late-join fix only, local). Hall v03 (Sol) layout OK: stair+barred lit niche visible, keeper 36%/3.25x. Draft: keeper overexposed, face = smooth skin-tone egg mask. Codex hit usage limit at closeout; Opus released lock. Report v10.
- 11-29 18:55 Opus: vault commit 4e6cc76 (clean-checkout compile 0 err, Structural/Audit pass, walk blocked: vault rooms uncommitted). Hall v04 polish by gpt-6.2-sol done, reviewed: face+plaque fixed, keeper/arch slight, nits: beam through arch, skin-tone block in casket. Out of pools; user to play once. Report v11.
- 11-29 19:10 Opus: vault two-editor walk on 4e6cc76 + temp L3 pool (seed 125377451): 45 PASS 0 FAIL incl late join after key. Test checkout DG_vaultcheck + DG_vaultcheck_clone_0 left on disk, uncommitted. Steam/physical E open.
