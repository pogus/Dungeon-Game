# Temple polish 3 — Codex/Astra handoff, 2026-11-02
Lobby_scene remains OPEN, DIRTY and UNSAVED. Do not save or rebuild the hub without user direction.
TEMPLE_Expedition remains a root-level object. Portal components/materials and Pyramid B transforms were not changed.

## Decision
Keep Pyramid B orientation (option b). Ten survey renders plus ten closer study renders show the upper entrance and original central stair already face the portal axis (30.7 degrees). Plane.041 is one non-readable mesh with one submesh, not a separate upper building. Rotation would destroy the existing alignment. Added architecture makes the connection instead.

## Changes
- TEMPLE_Expedition/Connection_Polish3: wide front cross landing, paired outer stairs, side turns, upper stairs, raised upper entrance court, short link from surviving original central stair, descending threshold to upper entrance, paired stairs between court and hood roof, matching side/rear foundations, copings and buttresses.
- Upper court clears original stair parapets at y=84.61. Court top is 84.70.
- Two short upper flights use CLOSED outward-facing mesh walk colliders (47.3 degree slope, below player slope limit 55). Their visual tread BoxColliders are disabled. New mesh assets are in Assets/_Game/Art/Hub/TemplePolish3Meshes.
- TEMPLE_Expedition/Magic: three shadowless point lights, three small carved panels with emissive teal inlays using NEW Temple_Polish3_Rune.mat, one slow-upward ParticleSystem capped at 32 using URP default ParticlesUnlit, eight existing Synty temple vine placements.
- TEMPLE_Expedition/GrassMask marks a temple-local rectangle x=(-7,7), z=(-15,4). Removed exactly 130 WORLD-SPACE painted grass points via SetGrassPaintedDataList and Reset(). 38,881 -> 38,751. Grass system remains enabled/intact.
- GrassComputeScript.cs has NO diff. No runtime or animation scripts added.

## Undo
Only pre-session scene data changed: Grass System - Holder's painted point list.
Full original component/data and original world transform are retained on inactive:
TEMPLE_Expedition/_Undo/Grass_original_active_True_full_data_38881
Its name records original active state true. Do NOT enable the backup grass system.
RestoreGrass.cs.txt copies its original list back through the public property and calls Reset; run through Unity_RunCommand if restoration is wanted.
Removed point records, including original indexes, are also in grass_removed.jsonl.
Disable Connection_Polish3 and Magic to remove this pass's architecture/effects. Disable GrassMask after restoring data.
The first connection iteration is retained inactive under _Undo/Connection_Polish3_iteration1_original_active_True; it is NOT the pre-session temple. Leave it inactive.
Original portal/gateway/Polish2 undo records were preserved. A marker records the new upper tread colliders' original enabled state.

## Verification
- capsule_sweep.txt: 3,690 geometric samples, zero missing floor hits, zero capsule blockers, zero >0.35m steps. Radius 0.30m, height 1.8m, step clearance 0.35m. Both side routes and roof links checked uphill/downhill; plaza -> portal and original central stair -> court included.
- Closed upper support meshes ray-hit from above AND below with outward normals.
- final_validation.txt: 30-second particle simulation, 22 live particles <=32; no new errors during validation. Three shadowless lights; rune emission keyword enabled.
- Original grass list filtered against retained list: zero mismatches across all retained points; exactly 130 excluded.
- Ten final after_*.png captures reviewed, plus explicit grass_before.png/grass_after.png showing removal through stair treads.
- Review shots temporarily disable the known outline-rendering artifact and restore it in finally. survey_*.png retains the ordinary outline appearance.
- No scene save. Disk scene LastWriteTime remained 2026-11-02 19:48:55. No commit/push.
- This is editor rendering, physics queries and particle simulation; NOT a Play-mode character walkthrough or multiplayer test.

## Errors / limits
Six older SlavicHut ShaderGraph import errors were already in the console (20:32:35). They remain outside this task.
During setup, particle velocity axes had mismatched curve modes and logged errors at 22:33:07. Corrected all three axes to TwoConstants; subsequent 8-second and 30-second simulations produced zero new errors. Historical console messages were retained.
No full-project compile was needed: no production C# source changed. RunCommand scripts compiled and executed (one temporary script initially needed UnityEngine.Mesh qualification).
The standard cross-session handoff path C:/Users/pontu/.claude/handoffs/from-codex.md is outside this session's writable roots; this repository-local handoff is the available copy.

