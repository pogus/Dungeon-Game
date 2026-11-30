You are Codex Astra, the Unity implementation lead for Shirel (repo: current directory). Opus 5.5 coordinates; Claude Fable is the room designer and reviewer. You are working INDEPENDENTLY in this phase: do not read Fable's files.

Read `Docs/Hub/RoomStories/BRIEF.md` first (it is the shared brief), then `.agents/skills/ai-room-studio/SKILL.md` and its references. The six concept images are attached and are in `Docs/Hub/RoomStories/concepts/`.

PHASE 1 = DIAGNOSIS, READ-ONLY. The user's Unity editor is open (Lobby_scene, idle). You may use Unity MCP Unity_RunCommand to inspect assets, open room prefabs in memory, run the existing WorldGenAuditV9/route checks if they do not save anything, and render temp-camera PNGs into `Docs/Hub/RoomStories/captures/astra_p1/`. Do NOT save prefabs/scenes/pools/definitions, do NOT enter Play mode, do not edit .cs files. Leave the editor exactly as found (not dirty).

Deliver `Docs/Hub/RoomStories/ASTRA_ASSESSMENT.md` with:
1. What Room Creator + AI Room Studio can build today (shell, themes, pieces, prefabs, Blender fit, runes, `actions` = one-way E mechanisms with moves/indicator/prerequisite/incorrectChoice, views, play test, floor audit). Cite files/functions.
2. What they struggle to express, with evidence: e.g. sustained/reversible state, multi-input puzzles, co-op signals, water/flow, sound cues, light reveals, chests/loot, one-way gates seen from both sides, collision of fitted meshes, verticality.
3. Validation gaps: what lets a weak room through (no bypass test? no brute-force metric? no "close-up bleakness" check? floor audit only structural?).
4. Concrete examples from EXISTING rooms (inspect at least 5 representative rooms, including some old pool rooms and some Studio rooms: e.g. BrokenFlume, IntakeLedger, KivaroChapel, KeepersCache, RootboundGate, OfferingBalance, plus 1-2 non-Studio rooms). For each: the problem the user describes (bleak up close / brute-forceable / walk-around obstacle / two-jump parkour), the evidence (measurement or capture path), and the fix and whether it is a design fix, tool capability, or validation.
5. Existing cache/treasure/chest implementations (KeepersCache etc.) and whether the Keeper's Cache concept should revise it instead of duplicating.
6. Generator support for replayability: guaranteed rooms, pools, weights/rarity, story prerequisites, variants. What exists in FloorConfig/GraphGenerator vs. what is missing; the smallest useful change.
7. YOUR RECOMMENDATION: build the story rooms directly with current tools, or make ONE focused workflow/capability improvement first (name it, which of the five concept rooms it serves, estimated scope in files, how you would verify it). Pick the one concept room that best tests composition + interaction + dungeon integration together.

Be concrete and short. Cite paths. Separate "measured" from "inferred". End by printing a 10-line summary.
