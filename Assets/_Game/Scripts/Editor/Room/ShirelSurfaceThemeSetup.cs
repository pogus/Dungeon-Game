using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class ShirelSurfaceThemeSetup
{
    private const string Root = "Assets/_Game/Art/Environment/ShirelRoomThemes";
    private const string Output = "Library/RoomStudio/ShirelThemes";
    private static readonly string[] ThemeNames = { "Temple", "Castle", "RedCave", "DarkCavern", "Mystic", "Divine" };
    private static readonly string[] SurfaceNames = { "Wall", "Floor", "Ceiling" };
    private static readonly string[] Rooms = { "KeepersCache", "SunwalkObservatory", "FloodgateCourt", "SealwrightsWorkshop",
        "WatchersPassage", "KeepersAscent", "OfferingBalance", "RootboundGate", "EchoAlcove", "SplitArchive" };

    [MenuItem("Tools/Reliquary/Rooms/Install Shirel Surface Themes")]
    private static void Install()
    {
        Directory.CreateDirectory(Output);
        var shader = Shader.Find("Reliquary/Room Surface");
        if (!shader || ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("The room surface shader failed to import.");
        var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/_Game/Levels/LevelCatalog.asset");
        var configs = ThemeNames.Select((_, i) => catalog.Get(i)).ToArray();
        var rooms = Rooms.Select(slug => Load<RoomDefinition>($"Assets/_Game/Rooms/Definitions/{slug}_Room_Def.asset")).ToArray();
        var themes = ThemeNames.Select((name, i) => CreateTheme(shader, name, i)).ToArray();
        var drafts = configs.Select(UnityEngine.Object.Instantiate).ToArray();
        bool includeVeilroot = false;
        var veilroot = AssetDatabase.LoadAssetAtPath<RoomDefinition>("Assets/_Game/Rooms/Archive/Veilroot_Room_Def.asset");
        try
        {
            for (int i = 0; i < drafts.Length; i++) Configure(drafts[i], themes[i], rooms);
            if (veilroot && veilroot.RoomPrefab && veilroot.RoomPrefab.GetComponentsInChildren<ConnectionSocket>().Length >= 2)
            {
                Configure(drafts[5], themes[5], new[] { veilroot });
                WorldGenAuditV9.RunConfigs(new[] { drafts[5] }, "divine_with_veilroot", 16, Output);
                includeVeilroot = Passed("divine_with_veilroot");
                if (!includeVeilroot) Configure(drafts[5], themes[5], configs[5].RoomPool.Concat(rooms), replace: true);
            }
            WorldGenAuditV9.RunConfigs(drafts, "themed", 12, Output);
            if (!Passed("themed"))
                throw new InvalidOperationException("The proposed themed floor pools failed validation. See " + Output);
            for (int i = 0; i < configs.Length; i++)
            {
                Configure(configs[i], themes[i], drafts[i].RoomPool, replace: true);
                AssetDatabase.SaveAssetIfDirty(configs[i]);
            }
            foreach (var room in rooms)
            {
                string path = AssetDatabase.GetAssetPath(room.RoomPrefab);
                var prefab = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    themes[0].Apply(prefab);
                    PrefabUtility.SaveAsPrefabAsset(prefab, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(prefab); }
            }
            File.WriteAllText(Output + "/installed.txt",
                $"Imported 18 surfaces, 6 themed active pools, 10 rooms per pool. Veilroot included: {includeVeilroot}.\n");
        }
        finally
        {
            foreach (var draft in drafts) UnityEngine.Object.DestroyImmediate(draft);
        }
    }

    [MenuItem("Tools/Reliquary/Rooms/Capture Shirel Theme Comparison")]
    private static void Capture()
    {
        Directory.CreateDirectory(Output);
        var cache = Load<RoomDefinition>("Assets/_Game/Rooms/Definitions/KeepersCache_Room_Def.asset");
        for (int i = 1; i <= ThemeNames.Length; i++)
        {
            var theme = RoomStudioTools.ThemeForLevel(i);
            if (!theme) throw new InvalidOperationException($"Level {i} has no surface theme.");
            RoomStudioTools.Capture(cache.RoomPrefab, new[] {
                new RoomStudioTools.View { name = ThemeNames[i - 1], eye = new Vector3(-.8f, 1.6f, -5.5f),
                    target = new Vector3(3.2f, 1.62f, 2.4f), fov = 67 }
            }, Output, $"Level{i}", false, theme);
        }
    }

    private static RoomSurfaceTheme CreateTheme(Shader shader, string name, int index)
    {
        string directory = $"{Root}/{name}";
        var materials = SurfaceNames.Select(surface =>
        {
            string path = $"{directory}/{surface}";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path + ".png");
            if (importer.wrapMode != TextureWrapMode.Repeat || importer.npotScale != TextureImporterNPOTScale.ToNearest)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.npotScale = TextureImporterNPOTScale.ToNearest;
                importer.SaveAndReimport();
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(path + ".mat");
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path + ".mat");
            }
            material.SetTexture("_BaseMap", Load<Texture2D>(path + ".png"));
            material.SetFloat("_MetersPerTile", surface == "Wall" ? 4.2f : 3.4f);
            material.SetColor("_BaseColor", index == 0 ? new Color(.79f,.68f,.56f) : Color.white);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }).ToArray();
        var theme = AssetDatabase.LoadAssetAtPath<RoomSurfaceTheme>($"{directory}/{name}.asset");
        if (!theme)
        {
            theme = ScriptableObject.CreateInstance<RoomSurfaceTheme>();
            AssetDatabase.CreateAsset(theme, $"{directory}/{name}.asset");
        }
        theme.wall = materials[0];
        theme.floor = materials[1];
        theme.ceiling = materials[2];
        EditorUtility.SetDirty(theme);
        AssetDatabase.SaveAssetIfDirty(theme);
        return theme;
    }

    private static void Configure(FloorConfig config, RoomSurfaceTheme theme,
        System.Collections.Generic.IEnumerable<RoomDefinition> rooms, bool replace = false)
    {
        var entries = (replace ? rooms : config.RoomPool.Concat(rooms)).Distinct().ToArray();
        var fields = new SerializedObject(config);
        fields.FindProperty("surfaceTheme").objectReferenceValue = theme;
        var pool = fields.FindProperty("roomPool");
        pool.arraySize = entries.Length;
        for (int i = 0; i < entries.Length; i++) pool.GetArrayElementAtIndex(i).objectReferenceValue = entries[i];
        fields.ApplyModifiedPropertiesWithoutUndo();
    }

    private static bool Passed(string tag) => File.ReadLines($"{Output}/floors_{tag}.csv").Skip(1)
        .Select(line => line.Split(','))
        .All(row => row[4] == "True" && row[5] == "True" && row[6] == "0" && row[7] == "0" && row[11] == "0" && row[12] == "0");

    private static T Load<T>(string path) where T : UnityEngine.Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!asset) throw new IOException("Missing " + path);
        return asset;
    }
}
