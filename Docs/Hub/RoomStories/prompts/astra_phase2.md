You are Codex Astra, Unity implementation lead for Shirel. You are now the ONLY Unity writer. Opus decided; read
`Docs/Hub/RoomStories/DECISION.md`, then `FABLE_DESIGNS.md` section B4 (+ section 0 engine facts and the
"Missing authoring capabilities" list), your own `ASTRA_ASSESSMENT.md`, and `.agents/skills/ai-room-studio/` again.

Before any write: put `owner: astra; room stories phase 2; started <time>` in `Docs/Hub/UNITY_WRITE_OWNER.txt`.
Stop Play before editing scripts; wait for compile; console must end with 0 new errors. Never leave the editor in Play.
Do not change the active level pools or `lockDeadEndVaults`. Do not revert existing uncommitted work. No flashing effects.
The repo's .git may be read-only for you: do not commit; list changed paths in `Docs/Hub/RoomStories/commit_paths.txt`.

PART 1, the Unresolved Route Check (keep it narrow, reuse your phase-1 ground-route probe and StudioRouteCheck):
1. Room-local search with every action unresolved: from each socket threshold to each other socket and to each declared
   payoff point (action indicator / moved piece / chest), using the PLAYER_master capsule (h 1.8, r 0.3, step 0.35) on
   enabled non-trigger colliders, plus jump edges using the controller's real numbers (measure the actual run-jump reach
   once with PLAYER_master in Play and store it; don't guess). REQUIRED action target reachable unsolved = FAIL.
   Optional action: report unresolved vs resolved route length.
2. Blind-enumeration count (presses to solve blind) per room from TempleRoomAction wiring.
3. Climbable-tagged colliders within 3 m of a gate/grille/required crossing.
4. Jump routes where every rise < 1.0 m flagged as "staircase".
5. Writes a report (JSON + short md) with the prefab dependency hash into the Studio job; FAIL or stale hash blocks
   `RoomStudioWindow.ReadyToApply`. Expose it as a menu item + a static method callable via reflection + a runner command.
6. Run it on every Studio room + First + third and save a table to `Docs/Hub/RoomStories/route_check_all.md`. It must
   flag the known OfferingBalance / RootboundGate / KeepersAscent cases (unless they are classified optional, then show the
   distance comparison). If it doesn't catch them, fix the check, not the table.

PART 2, Keeper's Cache revision as a Studio CANDIDATE (copy; active `KeepersCache_Room.prefab` stays untouched):
- Fable's B4 design on the current 18 x 16 x 6 footprint and sockets: stripped evacuation stores (dust rectangles where
  crates were dragged, two broken jars in the aisle, one rope coil left), dense shelving, banded door with cloth and floor
  seal, warm vault alcove with arch, leaf-and-seed emblem whose three parts (root, leaf, seed) fill in slowly as wards
  (1) rope ring, (2) sealed jar on the top shelf at ~3.4 m via the one deliberately Climbable shelf unit, (3) floor seal,
  resolve in prerequisite order; then grille rises; then "Open the chest" (reuse the existing chest/hinge mechanism; the
  reward event stays EMPTY, the user decides the reward later). Remove the candidate definition's Vault tag.
- Keep the Temple surface theme textures; character comes from geometry, props, light. Use catalog prefabs (ai-room-studio
  search) or fitted Blender meshes. Match the concept `concepts/04_Keepers_Cache.png` and the Veilroot quality bar.
- Collision on every solid prop; only the shelf unit Climbable; grille full height; alcove roofed.
- Run your Unresolved Route Check on it: chest must be unreachable unsolved, both sockets connected unsolved.

CAPTURES (into `Docs/Hub/RoomStories/captures/cache/`), same cameras before (current active prefab) and after (candidate):
`before_entrance.png`, `after_entrance.png`, `before_interaction.png`, `after_interaction.png` (the climb/jar ward),
`before_payoff.png`, `after_payoff.png` (grille up, chest open). Use the actual floor theme and gameplay-like lighting.

PLAYTEST with the real controller (RoomStudioPlayTest / StudioRouteCheck, PLAYER_master + CameraFollow): intended route
rope -> climb -> jar -> seal -> grille -> chest -> backtrack to both sockets; bypass attempts (jump at the grille, climb the
alcove sides, press wards out of order); falling off the shelf and retrying. Then a floor audit of the candidate in
Level 1 (Temple) over >= 3 seeds via the Studio's isolated floor check (NOT the live pools). Report three things
separately: idle launch (editor/compile/console), structural audit, real traversal.

Deliver `Docs/Hub/RoomStories/ASTRA_PHASE2.md` (what changed, file paths, candidate prefab + definition paths, route-check
table summary, playtest results with log paths, what failed). Release the write lock (owner: none) at the end. Print a
12-line summary.
