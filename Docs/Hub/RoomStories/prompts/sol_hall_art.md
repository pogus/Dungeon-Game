You are Codex (GPT-6.2-Sol), Unity implementer for the user's co-op dungeon game. Repo: C:\Users\pontu\Desktop\GameDev_repo\Dungeon-Game, editor open, driven through the Unity MCP. Claude Opus coordinates and reviews your evidence. Every claim needs a file you wrote (png, md, csv, log).

## Unity write lock (mandatory)
Before any edit write `owner: codex-sol; Hall art candidate; since <ISO time>` to `Docs/Hub/UNITY_WRITE_OWNER.txt`; set `owner: none` when done.

## Goal: one substantial art pass on "Hall of Missing Faces" as a SEPARATE production candidate
- Fixed room (DO NOT MODIFY): Studio job `bc218f2025874358868c648f4d51414c`, `v01/Studio_Room.prefab` (= Hall v3) plus its backups. Builder `Assets/_Game/Scripts/Editor/Room/HallOfFacesCandidate.cs` + `HallOfFacesCandidate.V3.cs` (don't change their behaviour; add new code in a new file, e.g. `HallOfFacesArtCandidate.cs`).
- Candidate: a new version folder in the same job (`v02/Studio_Room.prefab`), created from a copy of v01 so the two can be compared. Not in any pool; never edit pools, FloorConfigs, lockDeadEndVaults, or the Keeper's Cache / Last Way Out drafts.
- Concept: `Docs/Hub/RoomStories/concepts/03_Hall_of_Missing_Faces.png` (LOOK at it). Also read `plans/` Hall plan, `HALL_BUILD.md` (v3 section), `FABLE_REVIEW_hall.md`, `USER_REVIEW_1129.md`, and the skill `C:\Users\pontu\.claude\skills\shifting-reliquary\SKILL.md` "Traps already hit" + DressingAudit + Room Studio notes (capture from a Play camera, preview renderer ignores point lights; hidden compile errors silently cancel Play; outline feature has no layer mask; wall-prop colliders block routes).
- Keep working exactly: the gold cuff clue + "Touch the gold band" action, the grille that opens, the preserved-face discovery (reliquary lid opens to the kept face). Same action/object names so route intents keep working; sockets unchanged.

What the concept has that the current room lacks (the user's priorities, in order):
1. Entrance shaped around a TALL MEMORIAL ARCADE: round arches on columns down both sides, high vaulted/ribbed ceiling, the arcade receding in perspective.
2. A CLEAR VIEW OF MULTIPLE STATUES from the entrance (keepers in arched niches between the columns, not hidden behind square piers).
3. ONE KEEPER SINGLED OUT BY LIGHT from a roof break: a visible opening in the vault, a sun shaft landing on that keeper (the gold-cuff keeper). No flicker: static lights, slow fades only.
4. The preserved face and its container read as a DELIBERATE MEMORIAL OBJECT: e.g. raised on a stepped plinth in a lit arched niche at the top of a short stair, carved/ornamented casket with the gold band, offering/memorial details; the open cover must not stand upright like a picture frame behind the face.
5. Materials: keep the current temple stone where it suits; try other project materials (e.g. paler limestone/sandstone, moss, the Veilroot / ShirelRoomThemes sets under `Assets/_Game/Art/Environment/`) where they help reach the concept's pale, warm, overgrown look. Use project assets only (no downloads, nothing paid).

## Required sequence (do not skip gates)
A. Before dressing: build the architecture (arcade, vault, niches, roof break) and capture the ENTRANCE at gameplay height (camera at the player's eye, ~1.6 m, at the entrance socket looking in; same pose as the existing `captures/hall/v3_entrance.png` capture) from a Play camera -> `Docs/Hub/RoomStories/captures/hall_art/A1_entrance_blockout.png`.
B. Inspect A1 against the concept. Write in `sol_pass/HALL_ART.md` the single biggest difference you can fix. If it still reads as a generic corridor, revise the architecture and rerender the SAME angle (`A2_...`, `A3_...`), repeat until it reads as a memorial arcade. Record each iteration's change.
C. Then finish materials and lighting, dress (greenery only where it rests on surfaces; nothing floating; no z-fighting), capture `B_entrance_final.png` at the same angle plus overview, keeper-in-light, cuff, grille, reliquary before/after.
D. Play through the clue and reveal with the real PLAYER_master (StudioRouteCheck route): touch the gold band, grille opens, reach the reliquary, reveal the face. Record the interaction frames (StudioWalkthroughRecorder -> `captures/hall_art/walkthrough.mp4`, 1280x720 H.264, <40 s, no flashing) and extract a 16-frame contact sheet of the actual interaction moments (`interaction_sheet.jpg`); LOOK at it; fix anything floating, overlapping, unreadable or without a visible result, and re-record.
E. Existing checks on the candidate, each reported separately: DressingAudit (PASS required), UnresolvedRouteCheck (PASS), isolated Level01 floor audit over 3 seeds (connections, overlaps, wall holes), real-controller traversal (StudioRouteCheck). Compile with 0 console errors.

## Deliver
`Docs/Hub/RoomStories/sol_pass/HALL_ART.md`: exact changes (every new/changed file, every object group added/removed/moved with sizes and materials used), the A1->A2.. iteration log with the biggest-difference notes, the check results separately, what still differs from the concept, and your honest verdict: ready as candidate, or "needs a layout redo" with what's missing. Append paths to `commit_paths.txt`. No commit/push. Play stopped, 0 console errors, lock released. End with a 12-line summary on stdout.
