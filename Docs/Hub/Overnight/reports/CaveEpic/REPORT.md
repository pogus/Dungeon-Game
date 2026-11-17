# Cave full-scale seal and sanctuary - final report

Completed 2026-11-17. Project Dungeon-Game, branch refine/temple-awakening-v2, HEAD 0f951ef unchanged. No commit, push, publication or Pi/night-job changes.

## Delivered

- Removed the miniature doorway/frame/jambs. The original imported cave_door silhouette now forms six bevelled stone sections covering roughly 31.37 x 25.23 m including embedded borders. The copied cutout slab is disabled (renderer AND collider), retained for recovery.
- Slow 8.2-second rune fade and staggered section opening, 22m lateral retreat into the rock; existing six-level ServerRpc/SyncVar authority remains. Exact closed reversal and late-join open endpoint verified.
- Recovered cave reshaping survived the crash: it still replaces 266 original interior faces with 17,024 rounded triangles. This pass retains EVERY recovered island/cave vertex position and triangle. 28 original rear facets change material assignment; all eight UV channels match the recovered source. No FBX or previous ground asset modified.
- Cave-only two-sided triplanar rock, gradual moss fade across the entrance and 24 existing Meadow Forest rocks. Stable local indirect/brazier shader contributions address the island renderer's four-light limit without changing the global pipeline.
- Small altar preserved. Six existing temple pillars, four existing temple torch prefabs with steady stylized flames/lights, fitted floor/pillar/wall runes, rear rubble, and a broad rock closure at the rear junction z532. That new rear wall defines the sanctuary; original terrain behind it is retained. No quest/reward/story purpose assigned.
- Existing public builder redirects to SecretCaveEpic, preventing accidental recreation of the miniature door. The earlier SecretCaveReshape menu is recovery history, not the current builder.

## Verification

- Structural audit: 0 failures (audit.txt).
- Exact recovered vertex and triangle retention; 4,121 independent original-slab-footprint closure rays including 0.45m outward edge margin: 0 leaks. Same 4,121 open probes: 0 stone blockers. 480 sanctuary surface rays: 0 misses. 182 capsules on two altar approach routes: 0 blockers/missing floors (geometry.txt).
- Actual local-owner Play: natural mouth -> door (0 stalls), normal prompted locked interaction/message, physical closed-door stop, all-six-level gate, gradual live opening, door -> room (0 stalls), both altar sides and rear aisle, room -> mouth (0 stalls), walking into hub portal, dungeon generated, return to hub. Complete run ends FINISHED failures=0 (play.txt).
- Local UDP two-editor test: client saw sealed initial state, received six-level progress and gradual opening, then exact final six-section transforms (peer-client.txt). Host completed with connected peer (peer-host.txt). A separately launched late client immediately saw open progress 1 with six sections (peer-late.txt). Test clones exited themselves; Steam with two PCs/accounts is not tested.
- All source UV channels match; cave shader supported with no shader diagnostics (attributes.txt).
- Movie: 252 frames, 960x640, 24fps, 10.5s (1s closed lead, 8.2s opening, final hold), no audio or cuts. This is an editor timeline render; live gameplay is separately tested above. Contact sheet and final stills inspected.
- Final console/save state recorded in final-state.txt and console-final.json. Corrected fixture/build attempts are retained in failed_attempts.txt; they are not counted as passing tests.

## Review and reproduction

Open review.html locally. opening.mp4 is the normal-speed opening preview; before/after images and live-room.png show the room and entrance.

Builder: Tools > Reliquary > Secret Cave > Build full stone seal and sanctuary. Audits: CaveEpicAudit.Run(), CaveEpicAudit.Geometry(). Actual-owner fixture: enter Lobby_scene Play, then CaveEpicPlay.Start(). Peer fixture is explicitly opt-in; flags/code in CaveEpicPeer.cs. Close test clone before rebuilding assets. Do not run older global temple/hub builders over this scene.

Backup: Docs/Hub/backups/Lobby_scene_20261116_CaveEpic_pre.unity. This is the recovered state before tonight's changes. Generated source-preserving assets: Assets/_Game/Art/Hub/SecretCave/Epic/.

## Remaining scope

No known failed cave/door/traversal checks. User visual acceptance and the eventual room purpose remain open. Real two-PC Steam and standalone/device performance were not verified. Broader V8 collision/finale backlog is separate; this pass does not mark it complete. Existing uncommitted recovery files, the skybox material change and earlier work remain in the working tree.