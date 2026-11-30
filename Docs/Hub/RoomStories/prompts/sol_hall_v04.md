You are Codex (GPT-6.2-Sol), Unity implementer for the user's co-op dungeon game. Repo: C:\Users\pontu\Desktop\GameDev_repo\Dungeon-Game, editor open, driven through the Unity MCP. Claude Opus coordinates and reviews your evidence independently. Every claim needs a file you wrote (png, md, csv, mp4).

Security: never print raw Unity Editor.log or command lines (they can contain sign-in tokens). Filter by tag and mask long tokens.

## Unity write lock (mandatory)
Before any edit, write `owner: codex-sol; Hall v04 polish; since <ISO time>` to `Docs/Hub/UNITY_WRITE_OWNER.txt`. Set `owner: none` when done, also if you stop early.

## This is ONE SHORT POLISH PASS, not a redesign
Studio job `bc218f2025874358868c648f4d51414c`. Build **v04** as a copy of v03 (`v04/Studio_Room.prefab` plus definition), with new code in a new file (e.g. `HallOfFacesArtCandidate.V04.cs`).
- Do not modify v01, v02, v03, their prefabs or their builders' behaviour.
- Keep the layout exactly: walls, arcades, vault, side stair (14 treads, 0.257 m risers, landing y 3.6), niche, casket position, sockets, colliders of walkable surfaces.
- Keep the interaction sequence and the action/object names: gold cuff ("Touch the gold band") -> grille lifts -> casket lid opens -> kept face rises.
- Never touch pools, FloorConfigs, lockDeadEndVaults, Level assets or the other draft jobs. v04 stays out of every pool; the user wants to play it once before deciding.
- Uncommitted and committed work by others is in the tree: don't revert or reformat anything you didn't write.
- Read first: your v03 report `Docs/Hub/RoomStories/sol_pass/HALL_V03.md`, the reviewer note below, the captures `captures/hall_v03/B_entrance_final.png` and `interaction_sheet.jpg` (LOOK at them), and the skill `C:\Users\pontu\.claude\skills\shifting-reliquary\SKILL.md` ("Traps already hit", DressingAudit).

## What the reviewer found in v03, and what the user asks for
1. **Keeper.** It is overexposed and near-white: the carved stone folds of the robe are gone and the gold cuff is lost.
   - Bring the folds back: lower the shaft light or the keeper material's albedo/exposure until the folds read in shade-to-light steps. Keep the keeper visibly the brightest statue (target at least 1.3x the mean luminance of the other keepers) without clipping. Report the % of keeper pixels at 250+ luma (target under 3%).
   - Make the **gold cuff stand out at the entrance shot**: a warm metallic gold with a small static highlight is fine. It must be identifiable in the entrance capture at phone size (state its size in pixels there).
2. **Barred arch.** Give the arch at the top of the stair a **subtle, warm, static light** so the stair has a clear destination from the entrance. Soft and low; no flicker, no pulsing; any change is a slow fade.
3. **The kept face.** In v03 it reads as a smooth skin-tone oval, egg- or mannequin-like. Make it a **weathered stone carving**:
   - stone material (the same family as the keepers), not skin tone;
   - a stronger brow ridge and clear cheek planes, nose and lips with real depth;
   - a **chipped edge** (one broken corner or edge chip in the geometry, not only in a texture);
   - it must still read as a face at the walkthrough's interaction distance, and it still rises when the lid opens.
4. **Plaque.** Remove the duplicate face-shaped oval from the plaque. Keep the plaque itself (an empty recess or plain inscription is fine).

Nothing may float or z-fight. Static lights only.

## Captures (same poses as v03)
- `captures/hall_v04/entrance.png`: the SAME player-height entrance pose as v03's `B_entrance_final.png` (camera (0, 1.70, -13.60), aim (2, 2.40, 0), 62 deg vertical FOV).
- `captures/hall_v04/compare_v03_v04_entrance.png`: v03's and v04's entrance shots side by side.
- `captures/hall_v04/face_closeup.png` at the interaction distance, and `plaque.png`.
- **Casket reveal in Play with the real PLAYER_master at normal speed (1.0x, no speed-up)**: from touching the gold band through the grille lifting, the lid opening and the face rising, recorded with StudioWalkthroughRecorder to `captures/hall_v04/casket_reveal.mp4` (1280x720 H.264, under 40 s, no flashing). Make a 12-frame sheet `reveal_sheet.jpg` and LOOK at it; fix anything that blocks the face, floats or doesn't show a result, then re-record.

## Checks, each reported separately
- DressingAudit: PASS.
- UnresolvedRouteCheck: PASS (casket unreachable before the cuff, including from the stair and landing).
- StudioRouteCheck real-controller traversal of the route, including the stair.
- Compile with 0 console errors.
- Isolation proof: hashes of v01, v02, v03 and their builders before and after your run are identical.

## Deliver
Write `Docs/Hub/RoomStories/sol_pass/HALL_V04.md`: every changed file and object group (sizes, materials, light values), the luminance and clipping numbers, the cuff pixel size, the check results, what still differs from the concept, and your verdict. Append your paths to `commit_paths.txt`. No commit or push. At the end: Play stopped, 0 console errors, lock released. Finish with a 10-line summary on stdout.
