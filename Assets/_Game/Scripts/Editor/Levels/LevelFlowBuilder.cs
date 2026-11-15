using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup of the level flow (2026-11-15). Each step is idempotent (safe to rerun: it finds and updates,
/// it does not duplicate). Menu: Tools/Reliquary/Levels/...
///  1. Assets: green/red room materials, Level_Start + Level_End rooms (made with RoomCreatorWindow), six level
///     FloorConfigs + LevelCatalog, swirl materials, door-frame material repair on every room prefab.
///  2. Level_Dungeon scene (FloorManager + entrance + LevelDirector far below the hub) + both build scene lists.
///  3. Hub wiring in the open Lobby_scene: LevelSession, temple-head hook, portal entrance, return point;
///     the old auto-generating hub FloorManager is switched off.
/// </summary>
public static class LevelFlowBuilder
{
    const string RoomsMat = "Assets/_Game/Rooms/Materials";
    const string LevelsDir = "Assets/_Game/Levels";
    const string PortalDir = "Assets/_Game/Art/Levels/Portal";
    const string ScenePath = "Assets/_Game/Scenes/Level_Dungeon.unity";
    const string BuildProfilePath = "Assets/Settings/Build Profiles/Windows.asset";
    public static readonly Vector3 LevelOrigin = new Vector3(0f, -1200f, 0f);

    [MenuItem("Tools/Reliquary/Levels/1 Build Level Assets")]
    public static void BuildAssets()
    {
        // Room paint (placeholders, always identical): green start, red end.
        var greenFloor = RoomMaterials.GetOrCreateAsset(RoomsMat + "/LevelStart_GreenFloor.mat", new Color(0.18f, 0.62f, 0.26f));
        var greenWall = RoomMaterials.GetOrCreateAsset(RoomsMat + "/LevelStart_GreenWall.mat", new Color(0.26f, 0.74f, 0.34f));
        var redFloor = RoomMaterials.GetOrCreateAsset(RoomsMat + "/LevelEnd_RedFloor.mat", new Color(0.62f, 0.13f, 0.11f));
        var redWall = RoomMaterials.GetOrCreateAsset(RoomsMat + "/LevelEnd_RedWall.mat", new Color(0.76f, 0.18f, 0.15f));

        var startDef = RoomCreatorWindow.CreateRoomAsset(new RoomCreatorWindow.RoomSpec
        {
            name = "Level_Start", width = 16f, depth = 16f, height = 6f, north = true,
            tag = RoomTag.Entrance, difficultyTier = 1, floorMaterial = greenFloor, wallMaterial = greenWall
        });
        var endDef = RoomCreatorWindow.CreateRoomAsset(new RoomCreatorWindow.RoomSpec
        {
            name = "Level_End", width = 16f, depth = 16f, height = 6f, south = true,
            tag = RoomTag.Altar, difficultyTier = 1, floorMaterial = redFloor, wallMaterial = redWall
        });
        foreach (var def in new[] { startDef, endDef })
        {
            var so = new SerializedObject(def);
            so.FindProperty("spawnWeight").floatValue = 0f; // never part of a random pool
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(def);
        }

        // Swirl materials.
        var swirlShader = Shader.Find("Reliquary/Portal/Swirl");
        if (swirlShader == null) { Debug.LogError("[LevelFlowBuilder] Shader Reliquary/Portal/Swirl missing."); return; }
        Swirl("ArrivalSwirl", swirlShader, new Color(0.02f, 0.06f, 0.05f), new Color(0.22f, 0.9f, 0.52f), new Color(0.6f, 1f, 0.75f), 3f, 5f, 1.4f, 0.28f);
        Swirl("ContinueSwirl", swirlShader, new Color(0.02f, 0.06f, 0.05f), new Color(0.22f, 0.85f, 0.5f), new Color(0.55f, 1f, 0.7f), 3f, 5f, 1.2f, 0.3f);
        Swirl("ReturnSwirl", swirlShader, new Color(0.08f, 0.04f, 0.02f), new Color(0.95f, 0.62f, 0.25f), new Color(1f, 0.85f, 0.55f), 3f, 5f, 1.2f, 0.3f);
        Swirl("TravelSwirl", swirlShader, new Color(0.015f, 0.025f, 0.05f), new Color(0.14f, 0.36f, 0.42f), new Color(0.3f, 0.55f, 0.6f), 4f, 6f, 1f, 0.3f);
        var mote = Swirl("PortalMote", swirlShader, new Color(0.3f, 0.9f, 0.6f), new Color(0.55f, 1f, 0.75f), new Color(0.7f, 1f, 0.85f), 0f, 0f, 1.3f, 0.6f);
        mote.SetFloat("_Open", 1f);
        RoomMaterials.GetOrCreateAsset(PortalDir + "/ChoicePedestal.mat", new Color(0.55f, 0.52f, 0.48f));

        // Six levels: one FloorConfig each, growing a little per level.
        var baseCfg = AssetDatabase.LoadAssetAtPath<FloorConfig>("Assets/_Game/Rooms/DefaultFloorConfig.asset");
        var pool = baseCfg != null ? baseCfg.RoomPool : new RoomDefinition[0];
        EnsureFolder(LevelsDir);
        var configs = new FloorConfig[LevelFlow.LevelCount];
        for (int i = 0; i < configs.Length; i++)
        {
            string p = $"{LevelsDir}/Level{i + 1:00}_FloorConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<FloorConfig>(p);
            if (cfg == null) { cfg = ScriptableObject.CreateInstance<FloorConfig>(); AssetDatabase.CreateAsset(cfg, p); }
            var so = new SerializedObject(cfg);
            var poolProp = so.FindProperty("roomPool");
            poolProp.arraySize = pool.Length;
            for (int k = 0; k < pool.Length; k++) poolProp.GetArrayElementAtIndex(k).objectReferenceValue = pool[k];
            so.FindProperty("startRoom").objectReferenceValue = startDef;
            so.FindProperty("endRoom").objectReferenceValue = endDef;
            so.FindProperty("mainPathLength").intValue = 3 + i;          // 3..8 rooms between green and red
            so.FindProperty("branchChance").floatValue = 0.15f + 0.05f * i;
            so.FindProperty("maxBranchLength").intValue = i < 3 ? 1 : 2;
            so.FindProperty("seed").intValue = 0;
            so.FindProperty("overlapMargin").floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cfg);
            configs[i] = cfg;
        }
        string catPath = LevelsDir + "/LevelCatalog.asset";
        var cat = AssetDatabase.LoadAssetAtPath<LevelCatalog>(catPath);
        if (cat == null) { cat = ScriptableObject.CreateInstance<LevelCatalog>(); AssetDatabase.CreateAsset(cat, catPath); }
        var cso = new SerializedObject(cat);
        var lv = cso.FindProperty("levels");
        lv.arraySize = configs.Length;
        for (int i = 0; i < configs.Length; i++) lv.GetArrayElementAtIndex(i).objectReferenceValue = configs[i];
        cso.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(cat);

        int repaired = RepairDoorFrameMaterials();
        AssetDatabase.SaveAssets();
        Debug.Log($"[LevelFlowBuilder] Assets ready: Level_Start/Level_End rooms, 6 level configs, catalog, swirl materials; {repaired} door-frame slot(s) repaired.");
    }

    static Material Swirl(string name, Shader sh, Color deep, Color arm, Color rim, float arms, float twist, float intensity, float soft)
    {
        string p = $"{PortalDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        m.SetColor("_ColorDeep", deep); m.SetColor("_ColorArm", arm); m.SetColor("_ColorRim", rim);
        m.SetFloat("_Arms", arms); m.SetFloat("_Twist", twist); m.SetFloat("_Intensity", intensity); m.SetFloat("_Softness", soft);
        m.SetFloat("_Open", 0.95f); m.SetFloat("_Dissolve", 0f); m.SetFloat("_Alpha", 1f);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Gives every DoorFrame_* renderer with an empty material slot the shared marker material.</summary>
    [MenuItem("Tools/Reliquary/Levels/Repair Room Door-Frame Materials")]
    public static int RepairDoorFrameMaterials()
    {
        var marker = RoomMaterials.DoorFrameMarker;
        int fixedSlots = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Rooms" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var root = PrefabUtility.LoadPrefabContents(path);
            bool missingScript = false;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0) { missingScript = true; break; }
            if (missingScript)
            {
                // Unity refuses to save a prefab with a missing script; leave it for a human to clean up.
                Debug.LogWarning($"[LevelFlowBuilder] Skipped {path}: it has a missing script (door frames not repaired).");
                PrefabUtility.UnloadPrefabContents(root);
                continue;
            }
            int before = fixedSlots;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.StartsWith("DoorFrame")) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++) if (mats[i] == null) { mats[i] = marker; changed = true; fixedSlots++; }
                if (changed) r.sharedMaterials = mats;
            }
            if (fixedSlots != before) PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }
        return fixedSlots;
    }

    [MenuItem("Tools/Reliquary/Levels/2 Build Level_Dungeon Scene")]
    public static void BuildScene()
    {
        var cat = AssetDatabase.LoadAssetAtPath<LevelCatalog>(LevelsDir + "/LevelCatalog.asset");
        if (cat == null) { Debug.LogError("[LevelFlowBuilder] Run step 1 first."); return; }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var root = new GameObject("Level");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.position = LevelOrigin;

        var entGo = new GameObject("ReliquaryEntrance");
        entGo.transform.SetParent(root.transform, false);
        var entrance = entGo.AddComponent<ReliquaryEntrance>();

        var fmGo = new GameObject("FloorManager");
        fmGo.transform.SetParent(root.transform, false);
        var fm = fmGo.AddComponent<FloorManager>();
        var fso = new SerializedObject(fm);
        fso.FindProperty("floorConfig").objectReferenceValue = cat.Get(0);
        fso.FindProperty("entrance").objectReferenceValue = entrance;
        fso.FindProperty("generateOnStart").boolValue = false;
        fso.ApplyModifiedPropertiesWithoutUndo();

        var dirGo = new GameObject("LevelDirector");
        dirGo.transform.SetParent(root.transform, false);
        var dir = dirGo.AddComponent<LevelDirector>();
        var dso = new SerializedObject(dir);
        dso.FindProperty("floorManager").objectReferenceValue = fm;
        dso.FindProperty("entrance").objectReferenceValue = entrance;
        dso.FindProperty("catalog").objectReferenceValue = cat;
        dso.FindProperty("arrivalPortalMaterial").objectReferenceValue = Mat(PortalDir + "/ArrivalSwirl.mat");
        dso.FindProperty("continuePortalMaterial").objectReferenceValue = Mat(PortalDir + "/ContinueSwirl.mat");
        dso.FindProperty("returnPortalMaterial").objectReferenceValue = Mat(PortalDir + "/ReturnSwirl.mat");
        dso.FindProperty("moteMaterial").objectReferenceValue = Mat(PortalDir + "/PortalMote.mat");
        dso.FindProperty("pedestalMaterial").objectReferenceValue = Mat(PortalDir + "/ChoicePedestal.mat");
        dso.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorSceneManager.CloseScene(scene, true);
        AddToBuildLists(ScenePath);
        Debug.Log($"[LevelFlowBuilder] Saved {ScenePath} and added it to the build scene lists.");
    }

    static Material Mat(string p) => AssetDatabase.LoadAssetAtPath<Material>(p);

    static void AddToBuildLists(string path)
    {
        string guid = AssetDatabase.AssetPathToGUID(path);
        var list = EditorBuildSettings.scenes.ToList();
        if (!list.Any(s => s.path == path)) { list.Add(new EditorBuildSettingsScene(path, true)); EditorBuildSettings.scenes = list.ToArray(); }

        var profile = AssetDatabase.LoadMainAssetAtPath(BuildProfilePath);
        if (profile == null) { Debug.LogWarning("[LevelFlowBuilder] Build profile not found: " + BuildProfilePath); return; }
        var so = new SerializedObject(profile);
        var scenes = so.FindProperty("m_Scenes");
        for (int i = 0; i < scenes.arraySize; i++)
            if (scenes.GetArrayElementAtIndex(i).FindPropertyRelative("m_path").stringValue == path) return;
        // m_guid is a GUID struct (SerializedProperty can't set it as a string) and arraySize++ copies the previous
        // entry, so the new entry would keep the previous scene's GUID. Add it, save, then patch the GUID in the YAML.
        scenes.arraySize++;
        var e = scenes.GetArrayElementAtIndex(scenes.arraySize - 1);
        e.FindPropertyRelative("m_enabled").boolValue = true;
        e.FindPropertyRelative("m_path").stringValue = path;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        string file = System.IO.File.ReadAllText(BuildProfilePath);
        var rx = new System.Text.RegularExpressions.Regex("(m_path: " + System.Text.RegularExpressions.Regex.Escape(path) + "\\r?\\n\\s*m_guid: )[0-9a-f]{32}");
        string patched = rx.Replace(file, "${1}" + guid);
        if (patched != file) { System.IO.File.WriteAllText(BuildProfilePath, patched); AssetDatabase.ImportAsset(BuildProfilePath, ImportAssetOptions.ForceUpdate); }
    }

    [MenuItem("Tools/Reliquary/Levels/3 Wire Hub (open Lobby_scene)")]
    public static void WireHub()
    {
        Scene hub = SceneManager.GetSceneByName("Lobby_scene");
        if (!hub.isLoaded) { Debug.LogError("[LevelFlowBuilder] Open Lobby_scene first."); return; }
        GameObject Find(string n) => hub.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == n)?.gameObject;

        // The old hub FloorManager generated 15+ unsynced random rooms inside the hub on every Play: switch it off.
        foreach (var fm in hub.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FloorManager>(true)))
        {
            var so = new SerializedObject(fm);
            so.FindProperty("generateOnStart").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            fm.gameObject.SetActive(false);
            if (!fm.name.StartsWith("_Archived")) fm.name = "_Archived_FloorManager (levels: Level_Dungeon)";
        }
        var oldEntrance = hub.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ReliquaryEntrance>(true)).FirstOrDefault();
        if (oldEntrance != null) { oldEntrance.gameObject.SetActive(false); if (!oldEntrance.name.StartsWith("_Archived")) oldEntrance.name = "_Archived_ReliquaryEntrance"; }

        var portal = Find("P4_Portal");
        if (portal == null) { Debug.LogError("[LevelFlowBuilder] P4_Portal not found."); return; }
        // P4_Portal's +Z points INTO the temple hall behind it; its rune rings/glow sit at local -Z, i.e. the portal
        // faces outward along -forward toward the court. The Frame_Stone collider closes the face ~1.1 m behind the
        // pivot, so the walk-in box sits on the outward side, from that face out to ~3 m.
        Vector3 fwd = -portal.transform.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 pp = portal.transform.position;

        var flow = Find("LevelFlow") ?? new GameObject("LevelFlow");
        if (flow.scene != hub) SceneManager.MoveGameObjectToScene(flow, hub);
        var session = flow.GetComponent<LevelSession>(); if (session == null) session = flow.AddComponent<LevelSession>();
        var hook = flow.GetComponent<TempleHeadLevelHook>(); if (hook == null) hook = flow.AddComponent<TempleHeadLevelHook>();

        var ret = flow.transform.Find("HubReturnPoint") ?? new GameObject("HubReturnPoint").transform;
        ret.SetParent(flow.transform, true);
        Vector3 rp = pp + fwd * 15f; // out in the court, clear of the walk-in box, facing away from the portal
        rp.y = GroundY(rp, pp.y + 3f, pp.y); // start low (under the clearance roof), above the plateau floor
        ret.SetPositionAndRotation(rp + Vector3.up * 0.05f, Quaternion.LookRotation(fwd));

        var sso = new SerializedObject(session);
        sso.FindProperty("hubReturnPoint").objectReferenceValue = ret;
        sso.FindProperty("overlayMaterial").objectReferenceValue = Mat(PortalDir + "/TravelSwirl.mat");
        sso.ApplyModifiedPropertiesWithoutUndo();
        var hso = new SerializedObject(hook);
        hso.FindProperty("heads").objectReferenceValue = Object.FindAnyObjectByType<TempleHeadStates>();
        hso.ApplyModifiedPropertiesWithoutUndo();

        var entGo = Find("HubPortalEntrance") ?? new GameObject("HubPortalEntrance");
        entGo.transform.SetParent(flow.transform, true);
        float floorY = GroundY(pp + fwd * 1.6f, pp.y + 3f, pp.y);
        entGo.transform.SetPositionAndRotation(new Vector3(pp.x, floorY, pp.z), Quaternion.LookRotation(fwd));
        var ent = entGo.GetComponent<HubPortalEntrance>(); if (ent == null) ent = entGo.AddComponent<HubPortalEntrance>();
        var eso = new SerializedObject(ent);
        eso.FindProperty("boxCenter").vector3Value = new Vector3(0f, 1.3f, 1.4f);
        eso.FindProperty("boxSize").vector3Value = new Vector3(5f, 2.8f, 3.6f);
        eso.FindProperty("temple").objectReferenceValue = Object.FindAnyObjectByType<TempleAwakeningP6>();
        eso.FindProperty("portalFx").objectReferenceValue = portal.GetComponentInChildren<PortalFX>(true);
        eso.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(hub);
        Debug.Log($"[LevelFlowBuilder] Hub wired: LevelSession + head hook on 'LevelFlow', entrance at {entGo.transform.position}, return point {ret.position}.");
    }

    /// <summary>Highest collider hit straight down at xz, starting at fromY (start far above the plateau).</summary>
    static float GroundY(Vector3 p, float fromY, float fallback)
    {
        if (Physics.Raycast(new Vector3(p.x, fromY, p.z), Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return fallback;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
