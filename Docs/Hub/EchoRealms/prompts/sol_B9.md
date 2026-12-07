# B9: Echo Realms into the real level pools (tunable), then release prep
State: commit 8b4bf10. All 6 rooms are done: Grove, Grotto, Autumn (v14), Stag (v12), Guardian (v14), Painted Sky (v04). Load shifting-reliquary (generator, room-graph, pools, MP rules) and reliquary-room-builder. Read ARCHITECTURE.md, B1 and B6 placement evidence (the test pool, weight 6, legacy hash tooling) and the Integration test Defs for every room.

## The user's rules (exact)
- The Echo rooms go into the REAL level pools that normal runs use, not test pools.
- They spawn "quite often".
- **Each Echo room at most once per game run.** A run must never contain the same big room twice, across all floors of the run.
- **At least 1 Echo room per run, at most 6.**
- **Easy to tune later.** More Echo rooms will be added, so:
  - a per-room weight and an enabled flag;
  - a run-level min/max;
  - adding a room = adding one entry.

  Do this with one settings asset (e.g. a ScriptableObject `EchoRealmPoolSettings` with a list of {room Def, enabled, weight} plus minPerRun/maxPerRun), editable in the Inspector, with a short header tooltip on each field.

## Find out first (write it in evidence/B9/PROGRESS.md)
- What a "run" is in code: floors per run, where the run seed lives, how floors are generated (all at start or per floor), and what the host sends to clients.
- How the existing pools pick rooms, and how B6/B8 test pools injected Echo rooms.

## Implement
- **Run-level Echo planning, deterministic from the run seed, host-authoritative.** Use the same path the generator already uses, so clients get identical floors and there is no new network path unless unavoidable.
  - Before or at run start, pick K Echo rooms (K between min and max, weighted toward "quite often": default about 2-3 per run of a typical length, tunable).
  - Choose distinct rooms by weight without replacement.
  - Assign each to a floor, at most one Echo per floor unless the floor count is smaller than min.
  - If a floor can't fit its assigned room (envelope/placement fails), move it to another floor. Never drop below min.
- **Guarantee min 1.** Prove it over 1000 run seeds: count per run, distinct rooms, no repeats, distribution per room vs weight, and floors where placement fell back.
- **Disabled or weight-0 rooms** never appear.
- **Legacy safety.**
  - Runs with the setting disabled (a master toggle) must give the old layouts. Prove 600/600 legacy hashes with it off.
  - With it on, the layout changes are intentional. Record new baselines and explain the diff.
- **Promote the final versions into the real Defs.** Re-point the Autumn test Def from v10 to v14 and delete the v10 draft if nothing else references it. Remove or retire the per-room Integration test pools that are now redundant, keeping the MP fixture tools working.
- **ProjectSettings.asset:** keep `runInBackground: 1` (needed for two instances on one PC, normal for online games). Revert only the stray 'i' change in m_StackTraceTypes back to HEAD's value. Show the final diff.

## Prove
- An EditMode or editor-command test of the planner: 1000 seeds, plus edge cases (1 floor, all rooms disabled except one, min > available rooms gives a clamp and a warning, not a crash).
- One real two-peer run on a normal (non-fixture) run seed that contains at least 2 Echo rooms on different floors: both peers get identical floors and reach both Echo rooms; one puzzle is solved and the late join is correct.
- Walk into one Echo room on a real generated floor: door fade luma < 20/255.
- Validate still 12/12 for all 6 rooms (run each).
- Console 0 errors; existing tests green.

Write evidence/B9/PROGRESS.md after every step, and commit_paths.txt (bare paths, no BOM, no '#' lines, no frame folders; include ProjectSettings.asset only if its final diff is the runInBackground line alone). Do not commit or push. Update the shifting-reliquary skill: how to add a new Echo room to the pools (3-5 lines).

Hand back:
- the PASS/FAIL line;
- the planner stats table (count per run histogram, per-room frequency vs weight);
- the defaults you chose;
- the MP result;
- the legacy result;
- what the user should know to tune it.
