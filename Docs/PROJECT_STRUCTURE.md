# Project structure

Everything we made lives in `Assets/_Game`. Everything else in `Assets/` is third-party or Unity setup. Leave those folders where they are, because their code loads files by fixed paths.

```
Assets/
  _Game/
    Scenes/        MainMenu (Steam lobby, first in build) -> Lobby_scene (hub + generated dungeon)
    Scripts/
      Player/      PlayerController, TraversalMotor (ledges), CameraFollow
      UI/          pause/options/graphics/sound menus, button hover
      WorldGen/    FloorManager, GraphGenerator, RoomPlacer, RoomShell, data SOs
      ArtStyle/    ArtStyleManager, presets, screen-space outline feature
      Gameplay/    door, coin, bounce mushroom, skybox rotator
      Core/        FrameRateLimiter, OnScreenDebug (used by MainMenu)
      Editor/      Tools menu windows (Create Room, Visual/Art Style, Player/Pause setup)
    Player/        player model, animator controller, Animation_player clips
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

The cleanup on 2026-10-26 removed about 1,380 unused files (887 MB -> about 270 MB in Assets). The state before it is git tag `pre-cleanup-20261026`. To bring back one file: `git checkout pre-cleanup-20261026 -- "<old path>" "<old path>.meta"`.
