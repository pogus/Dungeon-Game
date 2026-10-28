# Project structure

Everything we made lives in `Assets/_Game`. Everything else in `Assets/` is third-party or Unity setup. Leave those folders where they are, because their code loads files by fixed paths.

```
Assets/
  _Game/
    Scenes/        MainMenu (Steam lobby + character select, first in build) -> Lobby_scene (hub + generated dungeon)
    Characters/    one folder per playable elf (FBX, texture, material, icon, *_Character definition)
      Resources/   CharacterRoster (every character, in lobby order)
      _Shared/     CharacterPreview controller (idle, for the lobby preview)
    Scripts/
      Characters/  CharacterDefinition, CharacterRoster, CharacterSelection, CharacterModel
      Player/      PlayerController, TraversalMotor (ledges), CameraFollow, PlayerCharacter (synced character) - see Docs/ANIMATION_SYSTEM.md
      UI/          pause/options/graphics/sound menus, CharacterSelectPanel, CharacterPreviewStage/Drag
      WorldGen/    FloorManager, GraphGenerator, RoomPlacer, RoomShell, data SOs
      ArtStyle/    ArtStyleManager, presets, screen-space outline feature
      Gameplay/    door, coin, bounce mushroom, skybox rotator
      Core/        FrameRateLimiter, OnScreenDebug, DevNetworkStarter
      Editor/      Tools menu: Create Room, Visual/Art Style, Pause setup, Characters/Rebuild Characters
    Player/        PLAYER_master prefab (no model of its own), animator controller, Animations/ (Humanoid clips)
    Rooms/         room prefabs, Definitions/, DefaultFloorConfig (the room pool)
    Prefabs/UI     PauseMenu        Prefabs/Network  PurrNet NetworkPrefabs/NetworkAssets
    Art/
      Props/       Doors, Coins, JumpMushroom, Misc
      Environment/ Temple, SimpleTemple, Meadow, Forest, Ground, Planets, Plants
      Materials/   Forest, Lava, MagicGround, Handmade
      Shaders/     UnifiedToon, ScreenSpaceOutline
      Skybox/      Space
      UI/          menu textures
    ArtStyles/     ArtStylePreset assets
    Tools/Grass    compute grass + Grass Tool window
    Tools/Water    spline water + Water Painter window
    Input/         Player_controls.inputactions, InputSystem settings
  Editor/AssetLibrary  bridge to the D:\GameAssets library (machine-only, gitignored)
  IL3DN/           wind + grass shader used by the grass (rest of the pack removed)
  PurrLobby/       lobby UI code + prefabs (edited by us)
  ParrelSync/, Plugins/ParrelSync   multiplayer clone testing
  TextMesh Pro/    TMP resources
  Settings/        URP pipeline assets, volume profiles, Build Profiles/Windows
Docs/              notes that used to sit inside Assets
```

New assets from the library (`D:\GameAssets`) go under `_Game/Art/...` by kind, not in a "bought assets" dump.

## Characters

Every player clip is **Humanoid**, so any Humanoid character plays the same animation set (walk, run, jump, ledge hang/shimmy/hop/climb). The player prefab has no model of its own: `PlayerCharacter` puts the chosen character's model under the player's Animator at spawn, and PurrNet syncs the character id to every machine.

**Add a character:**
1. Make a folder `Assets/_Game/Characters/<Name>/` with a Mixamo-rigged FBX (`mixamorig:*` bones, no embedded texture) and its colour texture.
2. Optional `character.json`: `{ "id": "mosselfe", "displayName": "Moss Elf", "order": 7, "armSpreadDegrees": 20 }`. `armSpreadDegrees` holds relaxed arms away from a wide chibi torso.
3. Run **Tools > Reliquary > Characters > Rebuild Characters**. It sets up the Humanoid import, material, shared height (1.75 m), lobby icon and roster entry. The lobby and the game pick it up from there.

Never change a character's `id` once people play with it; the lobby and the network use it.

**Lobby:** each member's pick is Steam lobby member data `Character`. The icon next to every name updates live. The big preview (drag to spin, plays idle) is local only. Picking is locked while you are Ready.

## Testing multiplayer on one PC

Steam can't run two accounts on one machine, so local tests skip the lobby:
1. In the main editor, open `Lobby_scene` and press Play. `DevNetworkStarter` sees no lobby and starts a local UDP host on port 7777.
2. Open the ParrelSync clone (`Dungeon-Game_clone_0`, via ParrelSync > Clones Manager) and press Play in `Lobby_scene`. A clone always starts as a client. Its character comes from the clone's Argument field, e.g. `-character guardian`.
3. To start the clone straight into Play from a shell: `Unity.exe -projectPath <clone> -executeMethod DevCloneAutoPlay.PlayGameScene -character guardian`.

The real Steam flow (MainMenu -> Create -> pick -> Ready) needs a second Steam account on another PC.

## History

The cleanup on 2026-10-26 removed about 1,380 unused files (887 MB -> about 270 MB in Assets). The state before it is git tag `pre-cleanup-20261026`. To bring back one file: `git checkout pre-cleanup-20261026 -- "<old path>" "<old path>.meta"`.
