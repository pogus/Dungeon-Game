# Tickets

One list for every reported bug and task. Work one ticket at a time, top of the order first.

**Status:** OPEN, IN PROGRESS, FIXED (code done, not yet proven with two Steam accounts), DONE (confirmed by the user), PARKED.

Source of T01-T13: two-account Steam test, 2026-12-13, build `EchoRealms_20261208` (commit 94729e5).

| # | Ticket | Area | Priority | Status |
|---|--------|------|----------|--------|
| T01 | Password room lets a player in without asking for the password | Lobby | Blocker | FIXED |
| T02 | Player inside a room can't ready; host can start without them | Lobby | Blocker | FIXED |
| T03 | Kicked player can never rejoin | Lobby | High | FIXED |
| T04 | Typed code / password is remembered after leaving | Lobby | Medium | FIXED |
| T05 | Joining player starts on the host's character | Lobby | Medium | FIXED |
| T06 | Altar crystals not synced, so temple awakening and gate differ per player | Sync | Blocker | FIXED |
| T07 | Hidden temple entrance (top hatch + rope) not synced | Sync | High | FIXED |
| T08 | Camera jumps as if inside a wall when players stand close | Camera | High | FIXED |
| T09 | Second player's arms stuck raised (host view) after jumping during level entry | Animation / sync | Medium | FIXED |
| T10 | Reflection room: moons on the stone drums look twisted | Echo room art | Medium | FIXED |
| T11 | Level doors show "closed door, press E" which does nothing | Levels | Medium | FIXED |
| T12 | Redesign the settings page to match the menu UI | UI | Normal | FIXED |
| T13 | Settings reachable from the main menu | UI | Normal | FIXED |

---

## T01 Password gate is skipped
- **Report:** With a password set, the friend entered from Browse and by room code and never saw a password prompt. Also happened on a freshly recreated room.
- **Expected:** Nobody gets into a password room without typing the password. The prompt always appears.
- **Note:** The friend could then not ready (T02), so the game itself did treat them as not admitted.

## T02 Ready button dead inside the room
- **Report:** Friend was inside a password room but could not press Ready. Host pressed Ready and the run started without the friend.
- **Expected:** Anyone inside the room can ready and unready, always. The password gate (T01) is what decides who is inside. The run starts only when everyone in the room is ready.

## T03 Kick is permanent
- **Report:** A kicked player cannot rejoin until the host recreates the room.
- **Expected:** Can try again after a 10 second cooldown (covers host misclicks). The message says how long to wait.

## T04 Old input is kept
- **Report:** After leaving, the code the friend had typed is still filled in.
- **Expected:** Leaving a room clears the code and password fields; they must be typed again.

## T05 Character choice on join
- **Report:** The joining player starts on the same character as the host.
- **Expected:** Every player starts on the default character when entering a room and scrolls to the one they want. Must stay correct when not everyone owns every character.

## T06 Altar crystals and temple awakening
- **Report:** The host could not see the friend picking up and placing the diamonds in the outside altars. The temple animated for one player only; the friend saw the temple gate but could not enter until the host's gate was ready too.
- **Expected:** Pickup, carry, placement, temple awakening and gate are one shared state for all players, including late joiners.

## T07 Hidden temple entrance
- **Report:** The top opening (slides right, rope drops to the King's chamber) opened only for the player who triggered it; each had to do it themselves.
- **Expected:** One shared state.

## T08 Camera collides with players
- **Report:** Standing close together, the camera behaves as if it were inside a wall.
- **Expected:** Other players never affect camera distance. Only level geometry does.

## T09 Arms stuck up
- **Report:** The second player jumped while entering a level. From then on the host saw that player with arms raised; the friend's own view was fine.
- **Expected:** Remote animation returns to normal after landing and after level travel.

## T10 Twisted moons
- **Report:** In the room with the sun/moon reflection, the moons in the scene (not in the water) look warped and odd. The reflections in the water look right.
- **Expected:** The moons above the water are as clean as their reflections.

## T11 Door prompt in levels
- **Report:** After one player opened a level door, the other saw a "closed door, press E" prompt that never worked.
- **Expected:** Level doors can't be closed, so no prompt at all once open.

## T12 Settings page redesign
- **Report:** The in-game settings page is old and doesn't match the rest of the UI.
- **Expected:** Same visual design as the other menus (buttons, sliders, options); FPS, graphics, sound and display mode; choices are saved.

## T13 Settings in the main menu
- **Expected:** The same settings page opens from the main menu before starting a game.

---

## Work log
- 2026-12-13: T01-T05 changed and compiled (batch mode, 0 errors). Not committed, not in a build, not tested with two Steam accounts.
  - T01: the guest popup also required the cached lobby data to say "locked", while Ready used Steam's live value. Both now use the live admission check; lobby keys are case-insensitive. The exact cause of the mismatch is not proven, so T01 needs a real two-account retest.
  - T02: the run now starts only when every member is admitted and ready.
  - T03: kick stores an end time (Steam server clock, 10 s).
  - T04: join code and password fields clear on entering and leaving a room.
  - T05: entering a room selects the default character.
- 2026-12-13: T06-T13 changed and compiled in the open editor.
  - T06: the server now owns where each crystal is (LevelSession.Hub); every player gets the same pickups, placements and temple awakening.
  - T07: the hatch open state is shared the same way.
  - T08: the camera ignores players when it looks for walls.
  - T09: the host no longer simulates the other player's movement; each player runs their own and the animation is sent over.
  - T10: the moon symbol on the three drums was a broken mesh; rebuilt and rendered clean.
  - T11: an open level door has no prompt.
  - T12/T13: one new settings page in the menu style, used by the pause menu and a new Settings button in the main menu; choices are saved.
- 2026-12-13: two local editor players (host + ParrelSync clone, UDP): client crystal pickup and placement showed on the host and the reverse; temple unlocked on both; client hatch request reached the server, host opening showed on the client; client jump looked normal on the host; camera cast through both players was not shortened. Settings checked from main menu and pause menu.
  Not checked: Steam with two accounts (T01-T05 especially), T09 during real level travel, T11 in a level, T08 by feel.
