# RoomDefinition.maxInstancesPerFloor (2026-11-29)

## What changed
- `Assets/_Game/Scripts/WorldGen/Data/RoomDefinition.cs`: new `[SerializeField, Min(0)] int maxInstancesPerFloor = 0` (tooltip) +
  property `MaxInstancesPerFloor`. 0 = unlimited (default, every existing asset reads 0, no asset was re-saved).
- `Assets/_Game/Scripts/WorldGen/Graph/GraphGenerator.cs`: a per-floor `placementCounts` dictionary (cleared in `GenerateOnce`, so each
  end-room retry attempt counts from zero). Start room, end room and every pool placement are counted. In `TryPlaceAnyRoom` a candidate whose
  cap is reached is deferred without consuming the RNG; after the normal weighted order (same 30-pick window) the deferred candidates are tried
  in the same order, exactly as today's code would have tried them. So a cap never makes a placement fail that would have succeeded before.
  The candidate socket checks moved into `TryPlaceCandidate` (same order, same checks).
- With all caps 0 nothing is deferred, so the RNG call sequence is unchanged; with caps set it is still a pure function of config + seed.
- Test tool (editor, new): `Assets/_Game/Scripts/Editor/Levels/MaxInstancesTest.cs` (`Hashes`, `Compare`, `MostFrequent`, `CapTest`).
  Outputs in `Docs/Hub/RoomStories/max_instances/`.

## 1. Idle compile
Editor open, not playing. After the change: `isCompiling` false, `scriptCompilationFailed` false, console 0 errors / 0 warnings.

## 2. Byte-identical with caps at 0
Layout hash (FNV over room name, position and rotation float bits, edges) of `GraphGenerator.Generate(config, (0,-5000,0), forward, null, seed)`,
200 seeds each for Level01..03 (seeds 1000 + li*7919 + k*104729, same as WorldGenAuditV9), recorded on the old code (`hashes_before.csv`) and
on the new code (`hashes_after.csv`): **identical 600/600** (600 distinct hashes, so the hash does discriminate).

## 3. Temp in-memory cap test (Level01, 200 seeds)
Caps were set by reflection on the loaded definitions and restored in `finally`; definitions not dirty before or after, all 20 caps read 0 after.
- Most frequent pool room in Level01: `SunwalkObservatory_Room_Def` (42 placements, tie with FloodgateCourt 42; first found taken).
- Cap 1 on Sunwalk: max copies per floor **2 -> 1** (floors with >1: 1 -> 0). Level01 is short (main path 3, branch chance 0.15, pool 18),
  so duplicates of one room are rare to begin with.
- Structural audit (WorldGenAuditV9.RunConfigs, real FloorManager pipeline in a temp scene) with cap 1: 200 floors, overlap pairs 0,
  bad sockets 0, wall holes 0, no end 0, unreachable 0. Same as the cap-0 run (`summary_maxinst_cap0.csv`).
- Extra stress (not asked): cap 1 on EVERY pool room of Level01..03 at once. Max copies of any room per floor before 2/3/3, after 1/1/2;
  floors with a duplicate 209 -> 1 (that one is the fallback placing a capped room because nothing else fit). Audit over 600 floors:
  overlaps 0, bad sockets 0, wall holes 0, no end 0, unreachable 0 (`summary_maxinst_allcap1.csv`).

## Not done
- No FloorConfig, pool, lockDeadEndVaults or saved RoomDefinition value changed. No room has a cap yet; choosing caps is a design call.
- Determinism with a non-zero cap is by construction (no new RNG use, dictionary lookups only); not separately hashed twice.
- This is a compile + data/structural audit, not a play-test.
