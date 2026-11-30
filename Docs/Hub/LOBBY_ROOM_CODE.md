# Lobby room codes and password admission

## What the source showed

- The MainMenu scene uses the Steam provider on the root `LobbyManager` object. `JoinButton` passes the input to `LobbyManager.JoinLobby`, and the provider converts it to a numeric Steam lobby ID for `SteamMatchmaking.JoinLobby`. Steam lobby IDs remain the address for manual joins and Browse entries. `FriendEntry` uses `InviteFriendAsync` to send a Steam lobby invite. Accepting one invokes `OnGameLobbyJoinRequested`, which goes directly to the same provider join method.
- `BrowseView` refreshes the lobby list every five seconds. Steam search filters the existing `PurrNet=IsTheBest` and `Started=False` metadata. `LobbyEntry` reads search results and joins by ID. The original `LobbyView` put that ID in the top-left `CodeButton` and the button copied it.
- `ILobbyProvider` exposes lobby metadata, local member metadata, and joins. `LobbyManager` dispatches provider updates and passes the current `Lobby` to the persistent `LobbyDataHolder`. The previous all-ready check ran on each client using every member's `IsReady` flag. `SceneSwitcher` listens to `OnAllReady` and loads `Lobby_scene` using the existing loading transition.
- `CharacterSelectPanel` writes the `Character` Steam member field through `LobbyManager.SetLocalMemberData`. The Steam provider reads it into `LobbyUser.CharacterId`. `MemberEntry.ResolveCharacterIcon` is a delegate supplied by the game assembly. The room-code mapping sits in PurrLobby so both it and the game assembly can use it.
- `Lobby_scene` has a root `NetworkManager` object with SteamTransport and ConnectionStarter. ConnectionStarter starts the owner as server and starts a client on each admitted machine. The NetworkManager authenticator field was empty, and ConnectionStarter had no host admission check.
- As described in [LEVEL_FLOW.md](LEVEL_FLOW.md), the hub stays loaded and the additive `Level_Dungeon` scene is reused. `LevelSession.ServerStart` previously picked a new seed per travel, with a `SeedOverride` and `-reliquarySeed` exception on hub entry. `BeginTravelObserversRpc` delivers the floor seed and level index to clients. `LevelFlow` stores the current travel, and `LevelDirector` passes its seed to `FloorManager.GenerateFloor`. The Hall v04 harness previously searched raw seeds with the Level-1 config and entrance pose and copied its selected seed across the Play reload with SessionState.

## Room codes

The host sees a six-character code at creation. Click **Room Code** to open the editor. **Apply** publishes valid input and **Randomize** publishes a fresh code immediately. Guests see the host's published value. **Lobby ID** below the code copies the Steam ID that the manual join field accepts. Multiple sessions can share a dungeon code.

Validation trims whitespace, checks for 4–12 ASCII letters and digits, and stores capitals. Random codes use `ABCDEFGHJKLMNPQRSTUVWXYZ23456789`. `RoomCode.RunSeed` computes 32-bit FNV-1a over normalized ASCII. `RoomCode.FloorSeed` adds the golden-ratio constant multiplied by the one-based floor ordinal to the run seed, then uses the MurmurHash3 32-bit finalizer. Both results are masked to a positive, nonzero 31-bit integer. For `AB23`, the run seed is `2079092737`, Level 1 is `1220691297`, and Level 2 is `2142678155`.

The Steam owner checks the current admitted roster, closes Steam entry, and writes `RunCode` and `Started=True`. Confirmed clients transition when both keys arrive. The holder carries the confirmed snapshot into the hub. LevelSession derives the run seed once on dungeon entry and uses it for subsequent floors, including entering another floor after returning to the hub. The existing travel RPC still carries only the level index and its floor seed. Direct Play or a no-lobby UDP dev host generates and logs a random room code on first entry. The launch flag is retired.

For the Hall test, run `HallV04FloorTest.FindCodes(500, 3)` in the editor and choose an `OK` result. The search uses deterministic hexadecimal candidates, the shared mapping, and the real Level-1 graph. A result needs exactly one v04 Hall, both active sockets, and the configured end room. Run `HallV04FloorTest.BeginPlay("CODE")` with the chosen code, then `LevelFlowPlayTest.WalkIntoPortal()` and `HallV04FloorTest.Walk()` after generation. The route replay still relies on its existing Room Studio route file. The Level-1 FloorConfig and Hall definition were preserved.

## Steam metadata and password flow

| Key | Scope | Meaning |
|---|---|---|
| `RoomProtocol` | Owner-written lobby data | Version `1`. Browse filters by it and direct joins check it. |
| `RoomCode` / `RunCode` | Owner-written lobby data | Editable dungeon code / confirmed code after start. |
| `Locked` | Owner-written lobby data | `1` for password admission, `0` for public. |
| `Adm_<SteamId>` | Owner-written lobby data | `1` when the owner has admitted the member. The owner removes it on departure. |
| `IsReady`, `Character` | Local Steam member data | Existing ready flag and character selection. |

Creation uses a private Steam lobby until the metadata is set, then applies the configured lobby type. MainMenu defaults to Public. The **Password required** toggle adds a masked, case-sensitive 1–64 character field. A locked room remains discoverable and has a padlock in its Browse row.

Browse, manual joins, and accepted Steam invites share a join path. They enter the Steam lobby and the masked password dialog opens for a locked guest. The guest sends the password on reliable SteamNetworkingMessages channel 103 to the Steam identity that owned the lobby at entry. Requests include the lobby ID and an attempt ID. The owner verifies the sender's Steam identity and current lobby membership, limits checks to one attempt every two seconds per sender, and compares the password in memory. Retry responses are private. The client times out after ten seconds and can retry or cancel.

On success, the host writes the boolean admission marker and sends an opaque per-member ticket privately. The host uses its in-memory admissions for the ready check. Guests check the owner-written marker and their private ticket before readying or transitioning. Unadmitted members display **waiting for password**, do not count toward all ready, and stay at the password dialog if the host starts. The host snapshots eligible tickets into the persistent holder and discards the password on start. PurrNet's authenticator verifies the ticket before accepting a locked-room player. It permits one active connection per ticket. Public and no-lobby sessions are permitted without tickets after the authenticator is wired.

The password and tickets are held in process memory for the parts of the flow that need them. Steam lobby data, member data, and application logs carry no password or ticket. SteamNetworkingMessages supplies the private message transport, and PurrNet supplies the game connection gate. [Valve SteamNetworkingMessages](https://partner.steamgames.com/doc/api/ISteamNetworkingMessages?language=english) · [PurrNet authentication](https://purrservers.com/docs/systems-and-modules/network-manager/authentication)

## Unity editor wiring

1. Open `Assets/_Game/Scenes/Lobby_scene.unity`. Select the root **NetworkManager** GameObject that already has **Connection Starter** and **Steam Transport**.
2. Add **Lobby Admission Authenticator** to that same object. On its existing **Network Manager** component, set **Authenticator** to the new component, then save the scene. The serialized field is `_authenticator`; use Debug Inspector if the custom inspector hides it. A locked room's connection startup fails closed if this reference is missing.
3. In `Assets/_Game/Scenes/MainMenu.unity`, no manual wiring is required. The runtime controls use `Canvas/MainScreen/Create`, `Canvas/MainScreen/CodeInput` via the **Join** button reference, `Canvas/LobbyScreen/Code`, `Canvas/LobbyScreen/Ready`, and `Canvas/LoadingRoomOverlay/CreatingRoomOverlay`. They clone the existing button, label, and input styles. Confirm the **Room Code**, **Lobby ID**, and password dialog fit in Game view.

## Files changed

- PurrLobby lobby state and mapping under `Assets/PurrLobby/Runtime/Lobby/` — `RoomCode.cs`, `IRoomCodeLobbyProvider.cs`, `Lobby.cs`, `LobbyUser.cs`, `LobbyDataHolder.cs`, `LobbyManager.cs`.
- Steam provider under `Assets/PurrLobby/Runtime/Providers/` — `SteamLobbyProvider.cs`, `SteamLobbyProvider.Admission.cs`.
- Menu under `Assets/PurrLobby/Runtime/` — `Misc/UI/RoomOptionsUI.cs`, `CodeButton.cs`, `JoinButton.cs`, `LobbyEntry.cs`, `LobbyMemberList.cs`, `MemberEntry.cs`, `SceneSwitcher.cs`, and `ViewManagement/Views/LobbyView.cs`.
- Connection admission under `Assets/PurrLobby/Runtime/Misc/` — `ConnectionStarter.cs`, `LobbyAdmissionAuthenticator.cs`.
- Game and editor harness — `Assets/_Game/Scripts/Levels/LevelSession.cs` and `Assets/_Game/Scripts/Editor/Levels/HallV04FloorTest.cs`.

## Checks and remaining work

The standalone .NET check ran the shared C# mapping under Swedish culture, validated normalization and 200 generated codes, and matched reference seeds for six floors. Roslyn parsed all 20 changed C# files with and without the Steam/editor defines. Unity compilation, the inspector wiring, and Steam play tests remain for Claude. The configured lobby has a finite number of Steam seats, and a guest waiting at the password dialog occupies one until leaving. The run-scoped game ticket is a bearer credential. Steam owner migration before start closes the supported lobby flow. Cold launching an invite from outside the running game uses the existing Steam integration.

- [ ] Wire the authenticator and check the Unity compile. Verify regular UDP dev host/client and direct hub Play still connect and generate a floor.
- [ ] Create a public room. Verify the generated code, edit mixed case and whitespace, reject bad length and punctuation, randomize, and check both clients see the same code.
- [ ] Copy the Lobby ID, use it for manual join, and verify the dungeon code cannot substitute for it. Create two different lobbies with the same room code.
- [ ] Create a locked room. Verify the padlock, masked fields, Cancel, wrong-password retry, cooldown, correct-password admission, and ready availability from Browse, manual ID, and an accepted Steam invite. Observe the waiting state from the host.
- [ ] Start with a pending guest and verify the host can proceed, the pending guest stays out, and new joins are rejected. Separately verify a direct Steam network connection without a ticket gets no PurrNet PlayerID.
- [ ] In a locked room with an admitted guest, ready up on both accounts and check that both load the hub and receive matching Level-1 and Level-2 floor seeds. Compare two runs using the same code with unchanged generator settings, including Continue and Return/re-enter.
- [ ] Run the Hall v04 search, Play with one of its returned codes, and walk through both generated doors. Check the capture/report results.


## Fixes after the Codex pass (Claude, 2026-11-30)
- **Host player never spawned on Steam (every room).** Codex changed `SteamLobbyProvider.RunSteamCallbacks` to stop when the
  provider is destroyed. The provider dies with MainMenu, so nothing pumped `SteamAPI.RunCallbacks()` in Lobby_scene and
  SteamTransport's client stayed at "Connecting". It is now a single static loop that runs while `Application.isPlaying`.
- **Authenticator only for password rooms.** Lobby_scene's NetworkManager carries a `LobbyAdmissionAuthenticator` component
  but its `_authenticator` field is empty. `ConnectionStarter` assigns it before StartServer/StartClient only when the lobby
  is Locked (and clears it otherwise), so public rooms and the UDP dev host run exactly as before.
- `[Admission] connection N locked=X admitted=Y` is logged on the host per connection (never the ticket or password).
- Room-options dialog backdrop raised to >= 0.94 alpha so the menu buttons don't read through.
- Editor-only trap: after a Steam session hangs, the next Play in the same editor can log
  "[SteamServer] Failed to create listen socket" (Steam keeps the old P2P listener). Restart the editor or test in a build.

## Lobby UI v2 (Claude, 2026-11-30 night)

The pre-create dialog and the Lobby ID line are gone. The room code is the only identifier players see.

- **Create Lobby** makes a public room straight away (no public/private dialog).
- **ROOM CODE** plaque (carved heading `HeadingRoomCode.png`, Flux-generated, same style as FRIENDS): the host clicks the box and types a new code in place, Enter applies. An empty box gives a new random code. Invalid (not 4-12 letters/digits) or taken codes show a toast and revert. Guests see it read-only. Uniqueness is checked with a Steam lobby search (`FindLobbyByCodeAsync`).
- **PASSWORD** plaque under Friends (`HeadingPassword.png`): host only, masked with `*`, shown while the mouse is over it. Typing a password + Enter locks the room (current members are auto-admitted with a pushed `grant:` ticket over channel 103, so nobody gets kicked). Clearing it + Enter makes the room public again. Guests see "Private room"/"Public room", never the password.
- **Join** takes the room code (a 15+ digit Steam lobby ID still works as a hidden fallback). A wrong code shows a toast "No room found with code X." for about 3 s (slow fade, no flashing).
- **Browse** rows show the room code as the title with the lobby name small after it.
- Guests in a locked room get a framed stone popup (PASSWORD heading, Join/Cancel) after a 1 s grace so a pushed grant can arrive first.

Scene objects are built by **Tools/Reliquary/Lobby/Build Room Panels** (`_Game/Scripts/Editor/LobbyRoomPanelsBuilder.cs`), which also sets the heading PNGs to Sprite. Runtime logic: `PurrLobby/Runtime/Misc/UI/RoomOptionsUI.cs`. Provider API: `IRoomCodeLobbyProvider` (`SetRoomCodeAsync`, `FindLobbyByCodeAsync`, `TrySetPassword`, `HostPassword`).

Tested in the Windows build on one Steam account: create, inline code edit (HALL42), bad code toast, password set + masked + hover reveal, Leave, wrong-code join toast, Browse shows the code. Not tested (needs a second account): joining by code from another PC, locking while a guest is inside (grant push), wrong/right password from a guest, code collision with another live room.

## v3 (Claude, 2026-11-30 afternoon)
- **Editor hosting fixed.** The native Steam API outlived Play mode, so the host's P2P listen socket from the last session stayed open and the next host start failed ("[SteamServer] Failed to create listen socket", no player, temple reveal timeout = the "slow start"). `SteamLobbyProvider` (editor only) now calls `SteamAPI.Shutdown()` once per init when Play has fully ended (`EnteredEditMode`). Verified: two Play sessions in a row hosted with a 12-char code and spawned.
- **Headings** ROOM CODE / PASSWORD regenerated by Codex (image_gen) with the same prompt family as LOBBY/FRIENDS (Codex session 2026-11-17), cropped to 250 px high, replacing the Flux versions.
- **Kick.** Host-only cross on each member row (`MemberEntry.SetKick`, built at runtime, hidden on the host's own row, hidden for clients and after the run starts). `IRoomCodeLobbyProvider.TryKickMember` sets lobby data `Kick_<steamid>=1` and drops the ticket + `Adm_` key; the kicked game sees `IsLocallyKicked`, leaves and toasts "The host removed you from the room."; rejoining the same room bounces again. Not yet tested with a second account.
- Build timings (RTX 3090 PC): menu 4.4 s, Ready -> network start ~2-4 s + curtain.
- Zip: Desktop\ReliquaryBuilds\RoomCode_SteamTest_v3_20261130.zip
- **Names with symbols** (e.g. Steam name `༺Name༻`, U+0F3A) logged TMP "character not found" and drew boxes. `PurrLobby.DisplayText.Safe(text, name)` drops any character the label's font + fallbacks can't draw (empty result -> "Player"); used in FriendEntry, MemberEntry, LobbyEntry.
