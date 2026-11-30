# User video review 2026-11-29 (screenshots in user_review_1129/)

User's words: "rooms is meh ... only looking at the videos and finding obvious bugs". Rules (also in memory feedback-room-dressing-rules):
every door usable (room behind it), no mesh snapping / z-fighting / interpenetration, no floating objects, every interaction gives a
visible result immediately, props physically believable, stairs lead somewhere, story objects read as what they are.

## Keeper's Cache (v03)
- C1 `092015.png` rope coil under the ward plate on the wall: a pull-rope with no physical motion doesn't belong. Replace with a ward
  that visibly moves when used (e.g. a hanging bell-pull / chain that slides down and stays, or a lever that rotates) - no loose coil.
- C2 `092128.png` a door (behind the shelf/lantern area) leads nowhere, and door + shelf occupy the same place. Remove every
  decorative door; only socket doors may exist.
- C3 `092303.png` above the chest entrance: emblem medallion / arch meshes snap/z-fight. Separate them (offset/resize), no coplanar overlap.

## The Last Way Out (v3)
- L1 `092421.png` gate leaf does not align with the doorway we walk through; it's a two-leaf door that opens in the middle, so one slab
  standing out at 90 deg looks misplaced. Build two leaves hinged at the jambs, aligned to the opening, standing open naturally.
- L2 `092534.png` staircase leads to nothing. Give it a destination (see decision below).
- L3 `092608.png` flying objects (roots hanging in air, debris not on the floor).
- L4 `092639.png` player walks up, activates, nothing visibly happens (lantern / "Ro."). Must be an immediate, obvious result.

## Hall of Missing Faces (v2)
- H1 `092800.png` statues look odd, not interesting. Need real statue models (asset library D:\GameAssets catalog or a fitted model).
- H2 `092850.png` the urn lid opens and a white giant egg appears; unreadable. Replace with an object that reads instantly.

## Process fixes (Opus decision)
Overnight checks were route-only and reviews used stills. Add a DRESSING AUDIT that runs with the route check (floating renderers,
overlapping/coplanar meshes, door meshes not at a socket, stairs/climbs whose top reaches no socket/action/payoff, actions with no
visible state change), and the reviewer watches walkthrough frames (contact sheets) before a room is called done.

## User decision (11-29): L2 stairs -> a REAL door upstairs
Teach the generator multi-level connections first: a socket above floor level (the LWO stair landing, y 6) connects to a
neighbour room placed with a vertical offset so the floors meet; 3D overlap check; sealed if unused (then the stair must still
make sense: the sealed upper door needs a believable closed state, or the generator must prefer using it). Verify with
WorldGenAuditV9 over ~200 seeds + real-controller walk through the upper door. Then add the upper socket + door to LWO.
Order: Cache v04 (running) -> generator multi-level -> LWO fixes -> Hall fixes.
