# Shared context (read first) - The Shifting Reliquary overnight build
You are GPT-6 Astra, the implementer, running UNATTENDED through Unity MCP (project C:/Users/pontu/Desktop/GameDev_repo/Dungeon-Game, scene Lobby_scene, branch claude/jungle-hub, Unity 6 URP).
Nobody can answer questions: decide, act, verify, write a short result file. Do not ask for approval.

## Hard rules
- No git commit/merge/push. Never modify D:/GameAssets (read-only; licences apply; paid packs stay in this private repo).
- You hold the single scene-write lock (the launcher set Docs/Hub/UNITY_WRITE_OWNER.txt). Do not start other writers.
- Everything reversible: archive objects (SetActive(false) under an `_Archive_*` root) instead of deleting; new meshes go to NEW assets, never overwrite source assets.
- After your changes: save the scene (EditorSceneManager.SaveOpenScenes), check the Unity console for new errors, then write your result.
- Do not change gameplay systems (spawns, portal animation, scene loading, networking components).
- Blender only through C:/Users/pontu/Tools/Guard-Blender.ps1 (thermal guard).

## Scene facts
- Generator: Assets/_Game/Scripts/Editor/Hub/ValleyBuilder*.cs (+ValleyHouses, ValleyKeep, ValleyRiverFix, ValleyB3, ValleyWater, RingStone). A full rebuild destroys VALLEY_Reclaimed. Anything you add must live at SCENE ROOT (e.g. TEMPLE_Expedition, VILLAGE_Astra, MARKET_Astra, RIVER_Astra, PROPS_Astra, LIFE_Astra) outside VALLEY_Reclaimed, or be registered in ValleyKeep (Docs/Hub/keepers.json). ValleyKeep.Apply() clears generated vegetation/rocks/ruins inside the roots in its Roots list (TEMPLE_Expedition, VILLAGE_Astra, +5 m); extend the list if you add a root.
- River: scene objects `WaterSpline` (mesh ribbon, shader Custom/URP/SplineWater) and `HUB_KeepersCourt/Water/RiverSurface` (mesh Assets/_Game/Art/Hub/Valley/Hub_RiverSurface_V2.asset, rebuilt by ValleyRiverFix.Fix()/BuildRiverSurface() from the water mask; source Hub_RiverSurface.asset untouched).
- Temple: root `TEMPLE_Expedition` (Foundation, Stair, Wings, Returns, Hood, Details, Forecourt_Polish2, Threshold_Cyan_Polish2, Magic, `Connection_Polish3` DISABLED, `_Undo`). Old Pyramid B = scene-root `temple_scene (1)` (mesh Plane.041 from Assets/_Game/Art/Environment/Temple/temple_scene.fbx). Pyramid A = `temple_scene`. Animated portal = HUB_KeepersCourt/Layout/Portal and must keep working. Temple axis origin (141,368), yaw 30.7.
- Houses: 27 real house prefabs from Assets/_Game/Art/Hub/Village/Prefabs (manifest Docs/Hub/Village/prefab_manifest.json); village root VILLAGE_Astra. House front = -Z.
- Grass: `Grass System - Holder` (GrassComputeScript, SetGrassPaintedDataList, Reset()); backup of original data at TEMPLE_Expedition/_Undo/Grass_original_*; restore script Docs/Hub/Polish3/RestoreGrass.cs.txt. Grey spiky blades are grass points.
- Recompile rule: "Unity not detected" appears while Unity recompiles; wait and retry. After editing .cs run AssetDatabase.Refresh() and wait for Library/ScriptAssemblies/Assembly-CSharp-Editor.dll mtime to change.
- Backups: Docs/Hub/backups/*.unity (the runner also makes a fresh pre-package backup).

## Assets
- Library D:/GameAssets (guide D:/GameAssets/catalog/ASSET_GUIDE.md). Search: `py -I -X utf8 D:/GameAssets/_tools/find_assets.py "<query>" --clean --max 8`. Pre-searched hits: Docs/Hub/Overnight/assets_context.md.
- Import into the project (no dialog): `py -X utf8 C:/Users/pontu/Tools/extract_library_assets.py <Pack> _Game/Art/Hub/Kit/<Name> "<name-regex>" ...`, then AssetDatabase.Refresh, then convert materials to URP (shader Universal Render Pipeline/Lit, copy _MainTex to _BaseMap). Already imported kits: Assets/_Game/Art/Hub/Kit/* (SlavicHut, SyntyKids, PolyArtVillage, Synty temples, ...). Look there first.
- If the sandbox blocks the extractor, append lines `Pack|DestUnderAssets|name-regex` to Docs/Hub/Overnight/import_requests.txt (the runner runs them between packages) and continue with what exists.
- Build new geometry only when nothing suitable exists.

## Style
Ancient Mayan stone + Balinese tropical wood + stylised elven settlement; mossy stone, natural wood, restrained cyan magic accents. Shared materials, GPU instancing, simple colliders on props, no overlapping props, nothing floating.

## Verification
Capture real views with Unity_Camera_Capture or a RunCommand that renders a temp camera to PNG into Docs/Hub/Overnight/shots/<PKG>_<view>_<before|after>.png (1280x720). Look at them yourself where you can; list remaining defects honestly. Never claim finished if defects remain.

## Result file
Write Docs/Hub/Overnight/reports/<PKG>.md (max 25 lines): done / not done / objects and files changed / how to undo / screenshots / known defects. Also append one line to Docs/Hub/Overnight/PROGRESS.md.
