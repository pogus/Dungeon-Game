# The Shifting Reliquary — notes for Claude Code

Unity 6000.6.5f1, URP, PurrNet multiplayer (Steam), chibi elf characters on Mixamo Humanoid clips.
Everything we made lives in `Assets/_Game` — see `Docs/PROJECT_STRUCTURE.md`.

## Before touching player movement or animation

Read `Docs/ANIMATION_SYSTEM.md` (the rules) and `Docs/ANIMATION_HANDOFF.md` (current state, open problems, what to try next).

The rules, short:
- The CharacterController capsule decides where the player is; clips only supply the pose. `applyRootMotion` is off.
- Every Humanoid clip: Root Transform Position (Y) **Bake Into Pose on**, Based Upon **Feet** (locomotion/air/landing) or **Original** (ledge `.anim` clips). Never "Center of Mass" — it draws the body ~1 m low.
- Clips in one blend tree play **time-synced** (at the weighted average of their lengths). Held poses must be as long as the loops beside them, or the loops race.
- A ledge is defined in one place: `TraversalMotor.TryResolveLedge`. Don't add a second definition.
- Moving the player onto a ledge or along a ledge arc is placement (`PlacePlayerAt`), never a swept `controller.Move` — sweeps catch on overhangs.

## Work loop: measure, don't guess

The user can't describe a 50 ms glitch precisely and Claude can't see the game unless given eyes. So:
1. Prefer driving the editor directly (Unity MCP / Unity CLI, see the handoff doc): enter play mode, read the Console, take Game view screenshots.
2. Otherwise ask for a short screen recording **with the F2 HUD on**. Extract frames with ffmpeg (`fps=2,tile=6x4` contact sheets, then 30 fps crops of the moment) and read the HUD lines.
3. Read clip data instead of guessing about it: `Tools > Reliquary > Animation > Audit Player Clips`, or parse the FBX/`.anim` curves.
4. Change one thing, say what number should change on the HUD, and check it.

## Git

The user commits from the Unity machine and pushes. Pull before editing; never rewrite their commits.
