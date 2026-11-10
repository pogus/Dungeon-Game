# Temple follow-up V4 — 2026-11-10

The centre closure, heads, towers and floating pillars now use the temple's exact Hub_StoneRuin material. A diagnostic comparison proved the former dark centre was caused by renderer property blocks written by the animation, including unused texture-offset properties. Disabling sun shadows did not fix it; clearing those blocks did. Plain stone now receives no unused offset block, and composite tower/pillar rune surfaces have separate renderers so their glow overrides cannot alter the stone's rendering. The previous V3 explanation attributing this to terrace shadows was incorrect.

Permanent recessed stone backing and a stepped enclosure cover the space/sky gap before, during and after the reveal. Roof surfaces are recessed from dormant caps to avoid coplanar surfaces. The furnished hall and its lights remain present after activation; the existing portal barrier still closes the ground entrance.

After the awakening finishes, E on the upper crown slides it sideways and down over 2.5 seconds. This uncovers a 2.4m square shaft into the hall. A rope appears only after awakening. A second latch at the foot of the rope can open the same access from below. The upper ceiling riser is opened above the new landing; the crown and permanent outer backing close this area. Original V3 hall mesh remains intact; V4 uses a fitted copy.

Basic rope traversal is integrated into the existing owner/server player simulation: automatic grab while falling near the rope or moving toward it, W/S to climb, Space to jump away, and floor landings. It uses the local Mixamo Rope Climb animation retargeted as Humanoid. Normal ledge traversal remains in charge when active. The hatch refuses a local close while a rope motor is using it.

Validation and limits are recorded in verification.txt and play_check.txt. The Play check uses a real spawned owner player with scripted input, including descent/ascent and jump-off. It is not a manual E-key feel test. Initial Play checks caught a missing movement hook, floor release tolerance and capsule interference with the stepped ceiling and its old solid box collider; these were corrected before the final checks.

The new hatch is a local interactable, following the current local door interaction pattern. Hatch/rope availability is not yet replicated between peers. Multiplayer consistency and animation hand placement still need review; this rope access is a tested single-player prototype, not a completed network feature. No Steam lobby or standalone build test was performed in this follow-up.

Review images: high_0.png, high_24.png and high_40.png compare dormant/transforming/awake material and gap coverage. shaft_top.png shows the open shaft. Older V2/V3 videos are obsolete for this updated front.

Rebuild order: existing A4/V3 rebuild first, then TempleCompletionV4.Build. Do not run legacy full P4/P6 builders. Preserve P4_Portal's root pose and the saved original ground/body meshes. New animation setup: RopeClimbSetupV4.Build. Play regression: TempleV4PlayChecks.Begin.
