# Full original cavern revision - 2026-11-17

Scope: user's five annotated review screenshots. Accepted stone opening retained. No commit/push/publication; existing uncommitted work preserved.

## Delivered

- Restored original rock MeshCollider components, reverted replacement overrides, and enabled triangle collision pre-bake in the five existing project rock ModelImporters. Entrance rocks now have exactly one collider and zero removed-component entries. Their FBX geometry is unchanged; the five .meta files include Unity's importer serialization upgrade as well as the intended pre-bake setting.
- Full360-degree stone passage fits a measured closed mouth cross-section, extends12.5m over the hard entrance seam, and has12 existing library rim outcrops. Lower sector is buried below the original ground to avoid an entry lip. Existing24 approach rocks retained.
- Actual original-island cave sculpt:373 original cave faces subdivided into95,488 shaped faces, rolling ground, irregular walls/ceiling and35 integrated floor/ceiling rock formations. All8,927 non-cave triangles and original exterior vertices remain exact. Imported island FBX and earlier copied meshes untouched. Main renderer/collider share Revision/Ground_SculptedFullCavern.asset.
- Removed the short rear wall at z532, its rubble barrier and floating inscription. Complete original rear hull remains to z711; no replacement inner tube or partition. Furnished through z691 with12 tall temple pillars,12 additional torches,20 library rock outcrops,7 broken columns, fitted descent markers and a26m rune circle. Existing near-room furnishings and small altar retained; altar circle refitted to the new floor.
- All16 torches use the existing scene P3b_FlameCards.asset/P3b_FlameCard.mat, replacing every sphere flame. Stable local lighting and the same slow flame sway/breath; no intensity flicker. Cave-only shader confines entrance moss to the mouth and reduces obvious repeated stone rows.
- Refitted48 existing wall-vine anchors. Seated65 ruin/torch/outcrop foundations to measured sloping-floor footprints; final large-column foundation gaps0. Rune bands maintain intended world scale independently of scaled pillar prefabs. Large extruded circle uses the existing solid rune material.
- Generic builder/audit entry points and the old Epic menu now route to CavernRevision/current checks. Legacy direct builder APIs are historical recovery paths, not current rebuilds.

## Verification

- Acceptance audit0fail (audit.txt).
-424 mouth-to-deep-room capsules:0missing floors,0prop blockers,0low headroom.1,680 original chamber surface rays:0misses. Chamber width114.61m at25m above its bowl floor (geometry.txt).
-4,121 closed seal probes including45cm outward margin:0leaks.4,121 open probes:0stone blockers. Exact stone reset unchanged (seal.txt).
- Actual local-owner Play: new full stone entrance -> sculpted tunnel -> locked prompted interaction/message and physical stop -> six-level unlock -> accepted slow opening -> original rear room at z684, including both sides of the broad rune circle -> entire return through seal and entrance. Post-fix run ends FINISHED failures=0, with0stalls (play.txt).
- First live run found a short63.88-degree bend face. Corrected the floor independently of wall/gate masks; maximum measured31.12degrees, followed by the complete successful repeat. Initial failed run and slope evidence retained; see failed_attempts.txt.
- Final foundation seating and ring-material correction were checked visually and with renewed full route/seal/coverage audits; no floor or seal geometry changes after the successful full-depth walk.
- Existing real flame effect inspected in Play. Full chamber, opposite-direction room, rune circle, tunnel and entrance renders reviewed locally. New shader support, missing-component/material and stopped/saved/console checks recorded in final-state.txt.

## Review / reproduce

Open review.html locally. This replaces the earlier CaveEpic review for the cave shape and room extent.

Builder: Tools > Reliquary > Secret Cave > Revise full cavern from original mesh. Audit: CavernRevisionAudit.Run/Geometry/Seal. Play: enter Lobby_scene, then CavernRevisionPlay.Start(). Source-preserving sculpt: CavernSculptor.cs. Generated assets: Assets/_Game/Art/Hub/SecretCave/Revision/.

Pre-revision scene: Docs/Hub/backups/Lobby_scene_20261117_CaveRevision_pre.unity. User feedback images are preserved as feedback-1..5.png.

No new network/progression code. Accepted door's prior two-editor/late-join evidence remains historical; those tests were not repeated in this visual/geometry revision. Actual two-PC Steam and standalone performance remain unverified. User aesthetic acceptance and the eventual secret-room purpose are still open. Broader V8 backlog is separate.