You are Codex (GPT-6.2-Sol), Unity implementer for the user's co-op dungeon game. Repo: C:\Users\pontu\Desktop\GameDev_repo\Dungeon-Game, editor open, driven through the Unity MCP. Claude Opus coordinates and reviews your evidence independently. Your own "ready" verdict will not be taken on trust, so every claim needs a file you wrote (png, md, csv, log).

Security: never print raw Unity Editor.log or command lines (they can contain sign-in tokens). Filter by tag and mask long tokens.

## Unity write lock (mandatory)
Before any edit, write `owner: codex-sol; Hall v03; since <ISO time>` to `Docs/Hub/UNITY_WRITE_OWNER.txt`. Set `owner: none` when done.

## Scope
- Studio job `bc218f2025874358868c648f4d51414c`. **Do not modify** v01 (the fixed room), its backups, or v02 (the previous art candidate), or any of their builders' behaviour.
- Build **v03** (`v03/Studio_Room.prefab` plus definition) as a copy of v02, using new code in a new file (e.g. `HallOfFacesArtCandidate.V03.cs`).
- Never touch pools, FloorConfigs, lockDeadEndVaults, the other two draft jobs (Keeper's Cache, Last Way Out), or the Level assets. v03 stays out of every pool.
- Sockets unchanged: same position, direction, side and upper-level flag as v02. Do not add sockets or use upper-level sockets. Uncommitted work by others is in the tree, so don't revert or reformat anything you didn't write.
- Read first:
  - your v02 report `Docs/Hub/RoomStories/sol_pass/HALL_ART.md` (especially its Verdict section);
  - the concept `Docs/Hub/RoomStories/concepts/03_Hall_of_Missing_Faces.png` (LOOK at it);
  - `USER_REVIEW_1129.md`;
  - the skill `C:\Users\pontu\.claude\skills\shifting-reliquary\SKILL.md`: "Traps already hit", DressingAudit, and the Room Studio notes.

## Keep
The arcades, the ribbed barrel vault, and the working sequence: gold cuff ("Touch the gold band") → grille lifts → casket lid opens → kept face. Keep the same action and object names so the route intents keep working.

## The reviewer found these gaps in v02 (fix in this order)
1. **Sightline (layout).** From the entrance camera, the player must see BOTH the gold-cuffed keeper AND a side stair rising to a lit memorial niche. In v02 the memorial is hidden behind the grille.
   - Add or rework a visible side stair whose top is a real, walkable destination inside this room: a landing in front of a lit arched memorial niche.
   - The niche must give a reason to investigate. For example, a warm-lit niche where the casket's silhouette or glow shows through the closed grille, with offerings and an empty face-shaped recess or plaque.
   - The grille still guards the actual reveal: the casket cannot be reached or opened until the cuff is touched.
   - The stair must be climbable by the real CharacterController (h 1.8, r 0.3, stepOffset 0.35): treads at most 0.30 m rise, and 2.4 m or more headroom along the whole run and on the landing.
   - The existing dungeon connections stay as they are.
2. **The singled-out keeper.** From the entrance, the gold-cuff keeper must read as the one keeper that matters.
   - Scale it, its niche and its plinth so it reads under the arches: at least ~25% of frame height at the entrance camera.
   - Light it through the roof opening so the light reads as natural daylight. The light and shaft must be visible from the entrance camera, not only from a side shot.
   - Show the roof break as broken masonry with depth, foliage, and a brighter sky or canopy, not a flat blue patch.
   - Static lights only, no flicker; any change is a slow fade.
   - Measure it and write the numbers: the keeper's bounding-box screen height %, and the mean luminance of the keeper region versus the other visible keepers (target at least 1.5×).
3. **The casket and the carved face.** Both must read clearly during the interaction:
   - a carved stone casket (ornament, lid moulding, the gold band) that is no longer a dark box;
   - the kept face must be a carved 3D face with depth (brow, nose, lips) that reads as a face at the walkthrough's camera distance, not a pale flat card. Use project assets only; you may reuse and crop the keeper statue head or build a sculpted relief mesh.
   - The face still rises when the lid opens.
4. **Warmth (only after 1 to 3).** Shift toward the concept's warm, pale and overgrown look where it helps: warmer limestone, moss, and greenery that rests on surfaces. Nothing may float or z-fight.

## Required sequence (do not skip the gates)
A. **Layout gate, before any dressing.** Build the stair, landing and niche as plain architecture and scale the keeper. Then capture from a Play camera at gameplay height, using the SAME entrance pose as v02 (camera (0, 1.70, -13.60), aim (2, 2.40, 0), 62° vertical FOV):
   - `captures/hall_v03/A1_entrance.png`;
   - one shot from the foot of the stair looking up at the niche, `A1_stair.png`.
B. Write the sightline check in `sol_pass/HALL_V03.md`: are the keeper AND the stair-to-niche both visible from the entrance? Give the screen % for each. If not, revise and rerender the same angles (A2, A3, ...). Record each change. Fix the sightline before anything else.
C. Then do the light, materials and dressing. Capture:
   - `B_entrance_final.png` (same pose);
   - the keeper under the roof light;
   - the stair and niche;
   - the casket closed and open, and a close-up of the face at the interaction distance.
   Also `compare_v02_v03_entrance.png`: v02's `captures/hall_art/B_entrance_final.png` and v03's final shot side by side, same camera.
D. **Full discovery in Play** with the real PLAYER_master (StudioRouteCheck route), from entrance to face. Record it with StudioWalkthroughRecorder to `captures/hall_v03/walkthrough.mp4`: 1280×720 H.264, under 45 s, no flashing. It must show:
   - entering;
   - the keeper in light;
   - climbing the side stair to the niche and finding it barred;
   - touching the gold band;
   - the grille lifting;
   - reaching the casket;
   - opening it;
   - the carved face.
   Make a 16-frame contact sheet of the actual interaction moments (`interaction_sheet.jpg`) and LOOK at it. Fix anything floating, overlapping, unreadable, without a visible result, or where the player blocks the face, then re-record.
E. **Checks**, each reported separately:
   - DressingAudit: PASS required;
   - UnresolvedRouteCheck: PASS. No route may reach the casket without the cuff, including via the new stair and landing; test this explicitly;
   - isolated Level01 floor audit over 3 seeds (connections, overlaps, wall holes), using an in-memory config copy as for v02;
   - real-controller traversal with StudioRouteCheck, including the stair and landing;
   - compile with 0 console errors.

## Deliver
Write `Docs/Hub/RoomStories/sol_pass/HALL_V03.md` with:
- the exact changes: every new or changed file, and every object group added, removed or moved, with sizes and materials;
- the A-gate iteration log with the screen-% numbers;
- the luminance numbers;
- the check results, each separate;
- what still differs from the concept;
- your verdict: "ready as candidate", or "needs a layout redo" with what is missing.

Also:
- Append your paths to `commit_paths.txt`.
- Isolation proof: hashes of v01, v02 and their builders before and after your run must be identical.
- No commit or push.
- At the end: Play stopped, 0 console errors, lock released.
- Finish with a 12-line summary on stdout.
