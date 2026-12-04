# B7a2 Crystal Grotto art pass: report

Candidate **v09** (`Assets/_Game/Rooms/StudioDrafts/CrystalGrotto/v09`), built from dddc6b5 (B7a v04). Iterations v05-v09, each judged on a 960 px quad (`v05_quad.png` ... `v09_quad.png`). Not committed.

| Check | Result | Evidence |
|---|---|---|
| Validate | PASS 12/12 | `validate_v09.json`, `validate_v09_checks.csv`, `validate_v09_floors.csv` (floors 3/3, overlap 0, unreachable 0) |
| SeamSweep | PASS: main 0/71 (1.65 m and 3.2 m cam), spurs 0/16, doors 0/2, reveal 8/37 | `seam_hidden_v09.csv` |
| Walk S->N | PASS, 88.0 s, luma max 12.70/255 (frame 1), in-walk 10.56 | `walk_sn/walk_sn.mp4`, `walk_sn/walk_sn_luma.csv` |
| Walk N->S | PASS, 49.2 s, luma max 14.34/255 (frame 1), in-walk 2.70 | `walk_ns/walk_ns.mp4`, `walk_ns/walk_ns_luma.csv` |
| Play cost (south door) | PASS: 146 draws, 28 SetPass, 275k tris | `playcost/grotto_v09_S_summary.txt` |
| Legacy hashes | PASS 600/600 | `placement/legacy_hash_comparison.txt` |
| Sun leak (fixture sun) | PASS 0 px at 3 poses | `sunleak/sunleak.csv` |
| Shots + hero door | 6 shots | `shots/`, `contact_sheet.png` |

## What changed
- New Blender pieces (`grotto_art_b7a2.py`): hero crystal + plinth, crystal clusters M/L, shards, submerged crystals, rock arch, rock column, stalactites A-C, stalagmites A-B, fx card and shaft meshes.
- CrystalGrottoBuilder: palette, painted ground (slabs, cracks, wet bank, lichen, 18 static glow pools), organic pool, shaft (camera-faded, alpha .045), point lights x1.4, room ambient, env reflections off, material keyword normalization, **GI flags RealtimeEmissive** (the reason the crystals were dim in B7a too).
- No shared code changed (RoomStudioTools untouched).

## Art verdict (honest)
From the south door it now reads as a cave with glowing crystals: rock arch in the foreground, stalactites, a turquoise pool and cyan clusters mid-ground, violet strata behind. Weak points: the hero crystal is small at 38 m and does not dominate the frame; the amber shaft reads as a solid orange column rather than light; the lichen reads as camouflage blotches; the strata are still fairly banded; the player model is dark. Phone-size read: "glowing crystal cave", but not yet "wow".

## Known issues for B7b
1. Hero formation: scale up or move nearer the door axis; give it a wall-wash.
2. Shaft: soften the edges (horizontal falloff) or drop it.
3. Lichen: smaller, sparser patches.
4. Strata: break the bands up further.
5. Shadow-twin hull is unproven as the protection: Light Layer 4 is what stops the sun.
6. The same GI-flags-None emission bug likely sits in HallOfFacesCandidate, LastWayOutCandidate, TempleDetailP3b, HubBuilder.
7. Re-point any RoomDefinition copy to the v09 prefab (new root fileID) when it is promoted.
