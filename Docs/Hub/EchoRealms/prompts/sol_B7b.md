# B7b: Grotto polish, resonance controls, shared commit, two-peer
State: commit 10da25f (candidate v09). Read evidence/B7a2/REPORT.md (known issues), GROTTO_PLAN.md, LEDGER, evidence/B6/ and evidence/B6b/ (two-peer fixture EchoGroveMp + EchoB6bProbe), plus the GroveShrine TempleRoomAction/LevelSession latch.

## 0. Polish (judge it on the 960 px quad, same poses as B7a2)
- Green floor glow patches read as camouflage or toxic blotches. Make them fewer and smaller, and shift them to teal or cyan, so the floor is mostly dark wet stone with a few soft glow spots near crystals.
- The amber shaft reads as a solid orange pillar. Soften it to a faint, edge-faded beam with camera fading, or remove it.
- The hero crystal formation must dominate the first frame from the south door: make it bigger or move it nearer the door axis, and give it a stronger wash on the wall behind.
- Break up the strata bands further.
- The player model is near-black in the room. Give it a gentle fill so the player reads (per-room ambient through EchoCameraLook, or a room fill light kept inside the footprint).
- Run another emission check: every material meant to glow really emits in Play.

## 1. Three resonance controls at markers A, B and C
- **Each control is a stone-tuned crystal resonator** that a player touches to cycle it through 3 tones. Each tone has a distinct colour and shape, so it never depends on colour alone. The change shows within 0.4 s, with a slow glow fade and no flash. Each tone also plays a soft sound.
- **Symbols.** The target tone for each resonator is shown by carved symbols somewhere a player has to read, not at the resonator itself. Put them in the pool area or on the strata, legible at 960 px.
- **Shared commit.** A single commit stone, pressable by any player. If all three tones match, the server resolves it once: the hero formation and the pool brighten (no flash), and a reward hook (TempleRoomAction `onAuthoritativeResolve`) fires. If they don't match, the resonators gently reset; there is no punishment.
- **Rules:**
  - The server is authoritative.
  - Reach is 2.5 m flat from the feet.
  - Each resonator's state is synced.
  - A late joiner sees the current tones and the solved state, with no replay.
  - No creature dependency.
- **Built in PostBuild/builder** so a rebuild keeps it. Re-run validate (12/12) and SeamSweep after building.

## 2. Two-peer test (host in the main editor, client in clone_0), on a fixture floor that contains the Grotto
- Each peer changes a different resonator, and both see both changes.
- One wrong commit resets both peers.
- The correct commit resolves exactly once, even with a double press from both peers in the same tick.
- A late join sees the solved state.
- Per-room look isolation: one peer in the Grotto and one in a neighbour room, then swap. Include the sun check with the Lobby sun.
- Door fades, luma < 20/255.
- Wait about 1 s after a teleport before a client interacts.

## 3. Evidence
- Quad shots before and after polish.
- Shots of the controls and the symbols.
- A short film of the commit, seen from both peers.
- Play cost, validate, legacy hashes 600/600, LEDGER, skill traps.
- evidence/B7b/PROGRESS.md.
- commit_paths.txt: bare paths only, UTF-8 **without BOM**, no comments.
