# Follow-up V3 â€” direct Play, stepped temple front and royal hall

Branch: refine/temple-awakening-v2. Startup checkpoint 1a5757f. No merge.

## Direct editor Play

The missing-lobby warning was not the actual blocker. Reproduction found Unity PID25784 retaining UDP7777; local hosting failed with AddressAlreadyInUse and no player spawned. DirectSceneStartupPolicy now selects a free host port from the configured port and the next20. Editor clone clients read the last selected host port; -devport overrides it. Direct editor Play uses the default Rebel Elf without changing the saved lobby selection. Valid lobby data always takes precedence, so its transport/character flow is unchanged. A retail build without lobby data does not silently host; explicit -devhost/-devclient remain available for development.

Tests: startup policy cases and occupied-port bind recovery passed. An asynchronous test waited across domain reload for a fully spawned character: rebelelf, one rendered mesh. Final Play also ran the new hall activation/reverse checks. An early immediate check had seen zero players before connection/spawn completed; final acceptance waits for the rendered model.

Steam lobby launching was preserved by code-path/policy checks, not tested live through Steam or in a standalone build. Existing physical E-key/multiplayer tests are still needed.

## Old portal removal

ExpeditionPortal is deleted from the scene. A prefab backup and any formerly scene-only meshes are preserved in Assets/_Game/Art/Hub/Temple/V3. Its blocker has been replaced with an independent P6-owned full-width Portal_InteriorBarrier. Old renderer/light references were removed from P6 and PortalFX arrays. Legacy full P4/P6 rebuild buttons now refuse safely when the obsolete portal is absent; they do not destroy the current setup before failing.

## Stepped exterior

Measured portal-local terrace faces: z=-8.69 below8.9m, z=-4.69 to16.9m, z=1.31 to23.9m. A4 now follows these depths, with moving terrace caps closing the previous open trenches. Upper caps reach the existing body at z5.5. The centre has additional eagle/serpent reliefs and procession/animal friezes from the existing temple atlases. Exterior stone renderers share the EXACT Hub_StoneRuin material object with Unified_Body. Lighting/probe settings match; centre faces still read darker under terrace shadows than the surrounding decorated panels. This is visible in the review images; no claim of identical pixel colour.

The door remains1.6x2.7m and now sits on the actual front plane. The large portal visuals and blocker move forward to that same entrance, so hidden vestibule objects cannot obstruct the outside approach. Slabs and door remain mechanical/reversible. Mesh colliders support the closing terrace caps. The door leaf now has a matching collider.

## Large furnished interior

About28x38m (over1000m2), stepped ceiling heights8.1/15.5/22.3m. Includes six tall I-pillars, eight existing Synty temple ancestor/animal statues, ten vessels, raised throne/dais, stone feast benches/treasury tables,24 simple combined decorative coins, carved wall panels, distinct library runes and four steady ember bowls. No new library imports or paid tooling. Six warm lights fade off with the hall; an interior-only stone copy has reduced moss and a small ambient lift for readability. Exterior Hub_StoneRuin is untouched.

The old slot back/side walls were internal obstructions:18 triangles removed on a COPY of the temple body. Its original mesh is retained. The terrain and ground-paint meshes also protruded through the floor. Copies were clipped only inside the room footprint (88 ground triangles,155 paint triangles intersected); original assets and the full ground-before snapshot remain available. Position/normal/UV/colour/tangent data outside the cut are retained. Interior colliders stay enabled when its renderers/lights hide at21s. The portal barrier prevents access in both directions; no automatic evacuation rule was added for a player who remains inside during activation.

## Verified

- Compile/console: zero errors after final Play.
- Direct-start policy/busy-port test: pass. Rendered default Rebel Elf: pass.
- Play: awakening hides/seals hall, safe colliders remain; reverse shows/reopens it: pass.
- Exact reverse: dormant651C2F780088D1C8 before/after,251 transforms.
- Existing P6 routes6/6; enlarged-hall entry, room traversal/exit/back-wall/side-wall/portal checks pass. The old flank walk started off the stair and fell, so it was replaced with a real body-height ray against the flank wall instead of accepting that false positive.
- Terrace roof closure36/36 samples.
- Interior envelope484 high structure vertices checked against the original adjacent tier profile (the original centre was an open slot); minimum clearance0.419m.
- Ground intrusion0/25 rays.
- Existing A2 routes9/9; A5 independent head checks pass.
- Asset audit caught a 3941-vertex coin model repeated24 times. Replaced those instances with ten-sided coins in the combined hall mesh; complete new facade/hall/furnishings total11212 vertices and5510 triangles. No missing materials.
- Eleven fresh V3 review views examined, including roof, entry, nave, throne, treasury, transformation and active portal. CPU spot checks around49â€“53C. Heavy work remained sequential.

## Files / rebuild caution

Tools: RoyalHallV3.cs; TempleFrontA4.cs; revised P6 walk checks; DirectSceneStartupPolicy/Checks. Scene saved dormant with sockets/head progress empty. V3 review sheet: temple_review.jpg. The earlier final_v2 video predates these follow-up changes; use the V3 stills and the actual scene for this revision.

Rebuild order for this authored state: RoyalHallV3.PrepareEnvelopeAndRemovePortal; TempleFrontA4.Build; RoyalHallV3.FitGroundPaint; checks/renders. These tools replay preserved source meshes: do not rerun them over later manual body/ground edits without refreshing their source checkpoints first. Backups: Docs/Hub/backups/Lobby_scene_20261110_followup_pre.unity and the previous Git commit.

Unrelated P3b_Embers.mat/spacecustom.mat changes and prior backups remain uncommitted. No Discord post, no Pi/service/job changes, no main merge. No Fable reset needed; Fable quota is not visible here.
