# Opus decision (2026-11-28, after independent phase 1)

Inputs: `ASTRA_ASSESSMENT.md`, `FABLE_DESIGNS.md`.

## Where they agree
- Current tools can express most of the five concepts. Pilot = **revise the existing KeepersCache** (no duplicate room/chest system).
- The weak rooms pass because validation is structural: nothing tests whether the exit/payoff is reachable with the
  room UNSOLVED, how cheap blind enumeration is, or what Climbable surfaces sit next to a gate.
- Measured bypasses: OfferingBalance (26.5 m clear unresolved route), RootboundGate (14.1 m), KeepersAscent (27.3 m;
  rises 0.64 m against a 2.35 m jump = stairs). IntakeLedger: blind solve in <= 6 presses (wrong choice costs nothing).

## Where they differ
- Astra: workflow first, a version-bound room-experience report (~5 files) that blocks approval on FAIL/unknown/stale.
- Fable: designs first; adds missing capabilities (wrong choice should cost something, per-piece climbable flag,
  vault key source) and four validation rules.

## Decision: one focused workflow fix first, then the Cache pilot with it
The problem the user sees (bypasses, brute force) slipped through because nothing measures it, and it affects at least
four existing rooms, so a narrow automatic check pays off immediately. Astra's full report framework is larger than needed;
Fable's rules are the content of the check. Build the **Unresolved Route Check** only:
1. With every action unresolved, search for a walkable route (controller-sized capsule, step 0.35, measured jump reach)
   from each socket to every other socket and to each declared payoff/indicator point. A REQUIRED action whose gated
   target is reachable = FAIL. An optional action reports the unresolved distance vs the resolved one (its benefit).
2. Brute-force metric: count blind presses to solve (controls offered x choices, given `incorrectChoice` costs nothing).
3. List Climbable-tagged colliders within 3 m of any gate/grille/required crossing.
4. Flag jump routes where every rise is < 1.0 m (that's a staircase, not parkour).
5. Result written into the Studio job report with the prefab's dependency hash; FAIL blocks Studio's ReadyToApply.
   Run it on all Studio rooms + a few old rooms immediately and record the table (proves it catches the 3 known bypasses).

Keeper's Cache: Fable's B4 design (stripped evacuation stores, emblem = map of three wards in prerequisite order, one
deliberate climbable shelf unit, grille, chest) on the current 18 x 16 footprint and sockets. **The chest reward stays
undecided (user's call)**: no key grant. Remove its `Vault` tag so its own door is never key-locked.
Reported separately to the user: locked dead-end vault doors currently have no key source anywhere.

Then, if the Cache is reviewed and working: The Last Way Out and Hall of Missing Faces (highest story x buildability,
both expressible with current tools). Kivaro Threshold (needs sustained call/answer) and Oruva Cistern (flow) later.
Candidates stay out of the active pools until the user reviews them.
