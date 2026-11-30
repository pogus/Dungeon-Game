using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the Keeper's Cache phase 2 Studio CANDIDATE (Fable B4) as a copy of the active room.
/// The active KeepersCache_Room prefab and definition are only read, never saved.
/// Story: stripped evacuation stores; three wards in prerequisite order (rope ring, sealed jar on the
/// climbable shelf stack, floor seal by the banded door) fill the root, leaf and seed of the vault emblem
/// and raise the full-height grille; then the reused chest opens. The chest reward event stays empty.
/// </summary>
internal static class KeepersCacheCandidateBuilder
{
    internal const string Job = "20261128000000000000000000000002";
    internal static string Version = "v01";
    // v02 = Fable review fixes (FABLE_REVIEW_cache.md); every v02 change is gated so v01 rebuilds unchanged.
    static bool V2 => Version != "v01";
    // v03 = composition + light pass (darker room, lantern pools, daylight shaft, warm buried path, vault window, storeroom density); no mechanic changes.
    static bool V3 => Version is not ("v01" or "v02");
    // v04 = user review 11-29 + Dressing Audit: root lever replaces the rope coil, no decorative door, emblem clear of the arch,
    // shelf goods on the real board heights, fast payoff lights.
    static bool V4 => Version is not ("v01" or "v02" or "v03");
    // Nordic SM_Shelf board tops measured on the mesh: 0.73, 1.12, 1.52 (no board at 1.8).
    static float Shelf(float y) => !V4 ? y : y < .9f ? .735f : y < 1.3f ? 1.125f : 1.525f;
    const string ActivePrefab = "Assets/_Game/Rooms/KeepersCache_Room.prefab";
    const string ActiveDefinition = "Assets/_Game/Rooms/Definitions/KeepersCache_Room_Def.asset";
    const string Temples = "Assets/_Game/Art/Hub/Kit/SyntyTemples/Prefabs/Props/";
    const string Nordic = "Assets/_Game/Art/Hub/Kit/NordicH2/NordicVillage/Art/Prefabs/";
    const string Market = "Assets/_Game/Art/Hub/Kit/MarketGoodsC/Environments/Town/Prefabs/";
    internal static string Folder => $"Assets/_Game/Rooms/StudioDrafts/{Job}/{Version}";
    internal static string PrefabPath => Folder + "/Studio_Room.prefab";
    internal static string DefinitionPath => Folder + "/Definitions/Studio_Room_Def.asset";
    static string Generated => Folder + "/Generated";

    static Transform design;
    static Material HubVine => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_Vine.mat");
    const string Veilroot = "Assets/_Game/Art/Environment/Veilroot/Sanctuary/";
    static readonly Dictionary<string, Material> materials = new();
    static readonly List<UnityEngine.Mesh> meshes = new();

    [MenuItem("Tools/Reliquary/Rooms/Build Keepers Cache Candidate v01")]
    static void Menu() => Debug.Log(Build("v01"));
    [MenuItem("Tools/Reliquary/Rooms/Build Keepers Cache Candidate v02")]
    static void MenuV02() => Debug.Log(Build("v02"));
    [MenuItem("Tools/Reliquary/Rooms/Build Keepers Cache Candidate v03")]
    static void MenuV03() => Debug.Log(Build("v03"));
    [MenuItem("Tools/Reliquary/Rooms/Build Keepers Cache Candidate v04")]
    static void MenuV04() => Debug.Log(Build("v04"));

    internal static string Build(string version = "v01")
    {
        Version = version;
        Ensure(Folder); Ensure(Folder + "/Definitions"); Ensure(Generated);
        materials.Clear(); meshes.Clear();
        var root = PrefabUtility.LoadPrefabContents(ActivePrefab);
        try
        {
            design = root.transform.Find("Studio Design");
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials) if (m && !materials.ContainsKey(m.name)) materials[m.name] = m;
            CreateMaterials();
            Strip();
            BuildAisle();
            BuildShelfStack();
            BuildRopeRing();
            BuildDoorAndSeal();
            BuildVault();
            BuildStores();
            if (V3) { BuildDaylightV3(); BuildDensityV3(); }
            BuildLights();
            var wards = WireActions();
            // Only the shelf stack is climbable: the mass-applied tag on floor, walls and ceiling would open
            // wall jumps beside the vault and the shelf.
            var stack = design.Find("Keepers shelf stack");
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
            {
                bool climb = c.transform.parent == stack && c.name.EndsWith("collision");
                if (climb) c.gameObject.tag = "Climbable";
                else if (c.CompareTag("Climbable")) c.gameObject.tag = "Untagged";
            }
            // Nordic props use the hub's S_Main shader graph, which renders magenta in Studio captures:
            // give those meshes plain URP Lit materials from this room.
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                bool vine = r.name.IndexOf("vine", System.StringComparison.OrdinalIgnoreCase) >= 0 && r.GetComponentInParent<IndicatorFade>(true) == null;
                if (vine && !V2)
                    r.sharedMaterials = Enumerable.Repeat(materials["Cache_M_Vine"], r.sharedMaterials.Length).ToArray();
                // v02: keep the Synty leaf atlas; only tint it green with the hub vine material (same atlas texture).
                if (vine && V2 && r.sharedMaterial && r.sharedMaterial.name == "SimpleTempleMaterial")
                    r.sharedMaterials = Enumerable.Repeat(HubVine, r.sharedMaterials.Length).ToArray();
                if (!r.sharedMaterial || r.sharedMaterial.shader.name != "Shader Graphs/S_Main") continue;
                string n = r.name;
                var m = n.Contains("Rope") || n.Contains("Sack") ? materials["Cache_M_Rope"]
                    : n.Contains("Bowl") || n.Contains("Carafe") ? materials["Cache_M_Terracotta"] : materials["Astra_M_WoodSurface"];
                r.sharedMaterials = Enumerable.Repeat(m, r.sharedMaterials.Length).ToArray();
            }
            var theme = RoomStudioTools.ThemeForLevel(1);
            if (theme) theme.Apply(root);
            if (V2)
            {
                // Arch ring, keystone, imposts, dais and the seed stand take the theme's carved wall surface (world-space, no UVs needed).
                var wallSurface = theme && theme.wall ? theme.wall : materials["Wall"];
                foreach (var t in design.GetComponentsInChildren<Transform>(true))
                    if (t.name is "Vault arch ring" or "Vault arch keystone" or "Vault arch impost" or "Vault dais lower step" or "Vault dais upper step" or "Kept seed stand")
                        t.GetComponent<Renderer>().sharedMaterial = wallSurface;
            }
            SaveMeshes();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool ok);
            if (!ok) return "FAIL prefab save";
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        var source = AssetDatabase.LoadAssetAtPath<RoomDefinition>(ActiveDefinition);
        var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>(DefinitionPath);
        if (!definition)
        {
            definition = ScriptableObject.CreateInstance<RoomDefinition>();
            EditorUtility.CopySerialized(source, definition);
            AssetDatabase.CreateAsset(definition, DefinitionPath);
        }
        else EditorUtility.CopySerialized(source, definition);
        definition.name = "Studio_Room_Def";
        var so = new SerializedObject(definition);
        so.FindProperty("roomName").stringValue = $"Keeper's Cache (candidate {Version})";
        so.FindProperty("roomPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var tags = so.FindProperty("roomTags");
        tags.arraySize = 1;
        tags.GetArrayElementAtIndex(0).enumValueIndex = (int)RoomTag.Puzzle; // Vault tag removed (both sockets stay connected)
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(definition);
        AssetDatabase.SaveAssets();
        return "OK " + PrefabPath + " | " + DefinitionPath;
    }

    // ---------------------------------------------------------------- shell

    static void Strip()
    {
        string[] keep = { "Wet sandstone floor", "West perimeter wall", "East perimeter wall", "South west return",
            "South east return", "South socket lintel", "North west return", "North east return", "North socket lintel",
            "Chest base", "Chest front", "Chest back", "Chest north end", "Chest south end", "Chest lid hinge", "Open chest" };
        foreach (var child in design.Cast<Transform>().ToArray())
            if (!keep.Contains(child.name)) Object.DestroyImmediate(child.gameObject);
        // Chest moves from the old plinth (bottom y .5, z -.7) onto the vault dais (bottom y .4, z 3.5), same west-facing front.
        var delta = new Vector3(0, -.1f, 4.2f);
        foreach (var name in new[] { "Chest base", "Chest front", "Chest back", "Chest north end", "Chest south end", "Chest lid hinge" })
            design.Find(name).localPosition += delta;
        design.Find("Open chest").localPosition = new Vector3(7.0f, 1.0f, 3.5f);
        // Iron bands on the chest body and lid (lid bands ride the hinge).
        var iron = materials["Blackened bracket bronze"];
        foreach (float z in new[] { 2.95f, 4.05f })
        {
            Box("Chest iron band front", new Vector3(6.52f, .76f, z), new Vector3(.03f, .5f, .09f), iron, false);
            var lidBand = Box("Chest lid iron band", Vector3.zero, new Vector3(1.02f, .03f, .09f), iron, false);
            lidBand.transform.SetParent(design.Find("Chest lid hinge"), false);
            lidBand.transform.localPosition = new Vector3(-.47f, .14f, z - 3.5f);
        }
        Box("Chest lock plate", new Vector3(6.515f, .88f, 3.5f), new Vector3(.03f, .16f, .14f), iron, false);
    }

    static void BuildAisle()
    {
        // Curved run of dressed flagstones from socket to socket, bowing toward the vault, plus a spur to the grille.
        var stone = materials["Dressed stair and arch stone"];
        var parent = Group("Aisle flagstones");
        if (V3) { BuildPathV3(parent); return; }
        if (V2) { BuildAisleV2(parent); return; }
        int i = 0;
        for (float z = -7.3f; z <= 7.31f; z += .92f)
        {
            float x = .55f * Mathf.Sin(Mathf.PI * (z + 7.5f) / 15f);
            float dx = .55f * Mathf.PI / 15f * Mathf.Cos(Mathf.PI * (z + 7.5f) / 15f);
            var slab = Box($"Aisle flagstone {i++:D2}", new Vector3(x, .012f, z), new Vector3(1.7f, .024f, .86f), materials["Cache_M_Flag"], false, parent);
            slab.transform.localRotation = Quaternion.Euler(0, Mathf.Atan(dx) * Mathf.Rad2Deg + (i % 2 == 0 ? 1.5f : -1.5f), 0);
        }
        for (int k = 0; k < 4; k++)
        {
            var p = Vector3.Lerp(new Vector3(1.75f, .012f, 2.6f), new Vector3(3.55f, .012f, 3.45f), k / 3f);
            var slab = Box($"Vault spur flagstone {k}", p, new Vector3(.8f, .024f, 1.5f), materials["Cache_M_Flag"], false, parent);
            slab.transform.localRotation = Quaternion.Euler(0, -25 + k * 8, 0);
        }
    }

    static void BuildShelfStack()
    {
        var stack = Group("Keepers shelf stack");
        var wood = materials["Astra_M_WoodSurface"];
        var stone = materials["Dressed stair and arch stone"];
        // Collision: a 3.45 m upper tier against the west wall and a 1.7 m counter step in front (both Climbable).
        Collision("Shelf stack upper tier collision", new Vector3(-6.95f, 1.725f, 1f), new Vector3(3.1f, 3.45f, 5f), stack);
        if (V2)
        {
            // v02: counter top 1.6 m deep (x -5.42..-3.8) so a player can land and jump again without stopping.
            Collision("Shelf stack counter collision", new Vector3(-4.61f, .85f, 1f), new Vector3(1.62f, 1.7f, 5f), stack);
            Box("Shelf stack counter stone", new Vector3(-4.63f, .775f, 1f), new Vector3(1.56f, 1.55f, 4.96f), materials["Astra_M_WoodSurface"], false, stack);
            Box("Shelf stack counter top", new Vector3(-4.61f, 1.625f, 1f), new Vector3(1.66f, .15f, 5.04f), wood, false, stack);
            // Contrasting timber lip on the deck front edge (visual only) so the grab edge reads.
            Box("Shelf stack deck lip", new Vector3(-5.36f, 3.385f, 1f), new Vector3(.09f, .135f, 5.08f), materials["Cache_M_CleanBoard"], false, stack);
        }
        else
        {
            Collision("Shelf stack counter collision", new Vector3(-4.9f, .85f, 1f), new Vector3(1f, 1.7f, 5f), stack);
            // Counter: stone body, timber top.
            Box("Shelf stack counter stone", new Vector3(-4.92f, .775f, 1f), new Vector3(.96f, 1.55f, 4.96f), materials["Astra_M_WoodSurface"], false, stack);
            Box("Shelf stack counter top", new Vector3(-4.88f, 1.625f, 1f), new Vector3(1.08f, .15f, 5.04f), wood, false, stack);
        }
        // Upper tier: back board, three stone uprights, two open shelves and the top deck.
        Box("Shelf stack back board", new Vector3(-8.44f, 1.725f, 1f), new Vector3(.12f, 3.45f, 5f), wood, false, stack);
        foreach (float z in new[] { -1.35f, 1f, 3.35f })
            Box("Shelf stack stone upright", new Vector3(-6.95f, 1.725f, z), new Vector3(3.1f, 3.45f, .3f), materials["Astra_M_WoodSurface"], false, stack);
        foreach (float y in new[] { 1.7f, 2.56f })
            Box("Shelf stack timber board", new Vector3(-6.95f, y, 1f), new Vector3(3.1f, .08f, 5f), wood, false, stack);
        Box("Shelf stack top deck", new Vector3(-6.92f, 3.39f, 1f), new Vector3(3.16f, .12f, 5.06f), wood, false, stack);
        // Stripped stores: a few leftovers, clean rectangles where the rest stood in the dust.
        var dust = materials["Cache_M_Dust"];
        var clean = materials["Cache_M_CleanBoard"];
        foreach (var (y, z) in new[] { (1.745f, -.6f), (1.745f, 2.2f), (2.605f, .2f), (2.605f, 2.7f), (2.605f, -.7f) })
        {
            Box("Shelf dust", new Vector3(-5.75f, y, z), new Vector3(.55f, .006f, .9f), dust, false, stack);
            Box("Shelf dust clean mark", new Vector3(-5.75f, y + .004f, z + .08f), new Vector3(.38f, .006f, .34f), clean, false, stack);
        }
        Prop(Temples + "ST_Prop_Vase_01.prefab", "Shelf leftover jar", new Vector3(-5.85f, 1.74f, .25f), 20, .55f, stack, false);
        Prop(Temples + "ST_Prop_Vase_01.prefab", "Shelf leftover jar", new Vector3(-5.9f, 2.6f, 1.55f), 70, .5f, stack, false);
        Prop(Nordic + "SM_Bowl01.prefab", "Shelf leftover bowl", new Vector3(-5.8f, 1.74f, 2.85f), 0, 1.2f, stack, false);
        Prop(Nordic + "SM_Carafe.prefab", "Shelf leftover carafe", new Vector3(-5.8f, 2.6f, -.15f), 40, 1.3f, stack, false);
        Prop(Market + "Furniture_scrolls.prefab", "Shelf leftover scrolls", new Vector3(-5.85f, 1.74f, -1.0f), 90, .9f, stack, false);
        var cloth = Prop(Temples + "ST_Prop_Banner_01.prefab", "Shelf draped cloth", new Vector3(-5.36f, 2.42f, -.35f), 90, .16f, stack, false);
        cloth.transform.localScale = new Vector3(.22f, .16f, .3f);
        // Top deck: the sealed jar (ward 2) and a crate left behind.
        var jar = Group("Sealed jar", stack);
        if (V2)
        {
            // v02: jar 0.95 (lid at 4.91, shoulder ~4.4) so it shows over the deck edge from the floor; body 12 cm off the back board.
            Prop(Temples + "ST_Prop_Vase_03.prefab", "Sealed jar body", new Vector3(-7.88f, 3.45f, 1f), 15, .95f, jar, true);
            var lid2 = Group("Sealed jar wax lid", jar);
            lid2.localPosition = new Vector3(-7.88f, 4.91f, 1f);
            Primitive(PrimitiveType.Cylinder, "Sealed jar lid disc", Vector3.zero, new Vector3(.41f, .03f, .41f), materials["Blackened bracket bronze"], lid2);
            Primitive(PrimitiveType.Cylinder, "Sealed jar wax", new Vector3(0, .035f, 0), new Vector3(.19f, .025f, .19f), materials["Cache_M_Wax"], lid2);
            var cord2 = MeshObject("Sealed jar cord", Torus(.25f, .018f, 24, 6), materials["Cache_M_Rope"], lid2);
            cord2.transform.localPosition = new Vector3(0, -.08f, 0);
            // Wax tag hanging over the east lip, facing the room, marked with the emblem's leaf (ward 2 = leaf).
            var tag = MeshObject("Sealed jar wax tag", Disc(.11f, 20, .025f), materials["Cache_M_Wax"], lid2);
            tag.transform.localPosition = new Vector3(.34f, -.14f, 0);
            tag.transform.localRotation = Quaternion.LookRotation(Vector3.right);
            var leafMark = MeshObject("Sealed jar leaf mark", EmblemPart("leaf", .012f, .36f), materials["Cache_M_Inlay"], tag.transform);
            leafMark.transform.localPosition = new Vector3(0, -.055f, .025f);
        }
        else
        {
        Prop(Temples + "ST_Prop_Vase_03.prefab", "Sealed jar body", new Vector3(-8f, 3.45f, 1f), 15, .6f, jar, true);
        var lid = Group("Sealed jar wax lid", jar);
        lid.localPosition = new Vector3(-8f, 4.37f, 1f);
        Primitive(PrimitiveType.Cylinder, "Sealed jar lid disc", Vector3.zero, new Vector3(.26f, .025f, .26f), materials["Blackened bracket bronze"], lid);
        Primitive(PrimitiveType.Cylinder, "Sealed jar wax", new Vector3(0, .03f, 0), new Vector3(.12f, .02f, .12f), materials["Cache_M_Wax"], lid);
        var cord = MeshObject("Sealed jar cord", Torus(.16f, .014f, 20, 6), materials["Cache_M_Rope"], lid);
        cord.transform.localPosition = new Vector3(0, -.06f, 0);
        }
        Prop(Nordic + "SM_WoodenCrate.prefab", "Deck crate", new Vector3(-7.9f, 3.45f, 3.0f), 10, 1f, stack, false);
        Prop(Temples + "ST_Prop_Vine_01.prefab", "Shelf stack vine", new Vector3(-7.6f, 3.45f, 3.3f), 200, .42f, stack, false);
    }

    static void BuildRopeRing()
    {
        if (V4) { BuildRootLeverV4(); return; }
        var parent = Group("Rope ring peg");
        var wood = materials["Astra_M_WoodSurface"];
        var peg = Primitive(PrimitiveType.Cylinder, "Rope ring peg dowel", new Vector3(-8.36f, 1.72f, -4f), new Vector3(.07f, .13f, .07f), wood, parent);
        peg.transform.localRotation = Quaternion.Euler(0, 0, 90);
        if (V2)
        {
            // v02: taller plate carrying the emblem's root in brass above the peg (ward 1 = root).
            Box("Rope ring peg plate", new Vector3(-8.48f, 1.78f, -4f), new Vector3(.04f, .58f, .42f), materials["Blackened bracket bronze"], false, parent);
            var rootMark = MeshObject("Rope ring root mark", EmblemPart("root", .015f, .45f), materials["Cache_M_Inlay"], parent);
            rootMark.transform.localPosition = new Vector3(-8.46f, 2.09f, -4f);
            rootMark.transform.localRotation = Quaternion.LookRotation(Vector3.right);
        }
        else
        Box("Rope ring peg plate", new Vector3(-8.48f, 1.72f, -4f), new Vector3(.04f, .3f, .22f), materials["Blackened bracket bronze"], false, parent);
        var ring = Group("Rope ring", parent);
        ring.localPosition = new Vector3(-8.3f, 1.55f, -4f);
        var torus = MeshObject("Rope ring bronze", Torus(.13f, .022f, 24, 8), materials["Blackened bracket bronze"], ring);
        torus.transform.localRotation = Quaternion.Euler(0, 0, 90);
        var coil = Prop(Nordic + "SM_Rope01.prefab", "Rope coil", new Vector3(-8.3f, 1.2f, -4f), 0, 1.3f, ring, false);
        coil.transform.localRotation = Quaternion.Euler(0, 0, 80);
        coil.transform.localPosition = new Vector3(0, -.38f, 0);
    }

    // v04: a wall lever that swings 100 degrees in the wall plane and stays down (the arm tip travels ~0.9 m).
    // Group names stay ("Rope ring peg/Rope ring") so route intents and captures keep working.
    static void BuildRootLeverV4()
    {
        var parent = Group("Rope ring peg");
        var bronze = materials["Blackened bracket bronze"];
        var wood = materials["Astra_M_WoodSurface"];
        Box("Root ward wall plate", new Vector3(-8.48f, 1.62f, -4f), new Vector3(.04f, .9f, .5f), bronze, false, parent);
        var rootMark = MeshObject("Root ward root mark", EmblemPart("root", .015f, .45f), materials["Cache_M_Inlay"], parent);
        rootMark.transform.localPosition = new Vector3(-8.455f, 1.9f, -3.82f);
        rootMark.transform.localRotation = Quaternion.LookRotation(Vector3.right);
        // Stop notch the arm comes to rest against (south side), so the moved state reads as "done".
        Box("Root ward rest stop", new Vector3(-8.43f, 1.3f, -3.5f), new Vector3(.06f, .08f, .08f), bronze, false, parent);
        var pivot = Group("Rope ring", parent);
        pivot.localPosition = new Vector3(-8.4f, 1.3f, -4f);
        var boss = Primitive(PrimitiveType.Cylinder, "Root ward pivot boss", Vector3.zero, new Vector3(.12f, .045f, .12f), bronze, pivot);
        boss.transform.localPosition = new Vector3(-.015f, 0, 0);
        boss.transform.localRotation = Quaternion.Euler(0, 0, 90);
        Box("Root ward lever arm", new Vector3(0, .3f, 0), new Vector3(.05f, .6f, .06f), wood, false, pivot).transform.localPosition = new Vector3(.03f, .3f, 0);
        var grip = Primitive(PrimitiveType.Cylinder, "Root ward lever grip", Vector3.zero, new Vector3(.07f, .08f, .07f), bronze, pivot);
        grip.transform.localPosition = new Vector3(.03f, .62f, 0);
    }

    static void BuildDoorAndSeal()
    {
        if (V4) { BuildFloorSeal(materials["Dressed stair and arch stone"], materials["Blackened bracket bronze"]); return; }
        var parent = Group("Banded door");
        var stone = materials["Dressed stair and arch stone"];
        var iron = materials["Blackened bracket bronze"];
        Prop("Assets/_Game/Art/Hub/Doors/Door_SinglePlank.prefab", "Banded door leaf", new Vector3(-8.34f, 1.29f, 6.5f), 0, 1f, parent, false);
        Box("Banded door post south", new Vector3(-8.33f, 1.3f, 5.2f), new Vector3(.34f, 2.6f, .2f), stone, true, parent);
        Box("Banded door post north", new Vector3(-8.33f, 1.3f, 6.84f), new Vector3(.34f, 2.6f, .2f), stone, true, parent);
        Box("Banded door head", new Vector3(-8.33f, 2.7f, 6.02f), new Vector3(.36f, .3f, 1.9f), stone, true, parent);
        foreach (float y in new[] { .55f, 1.85f })
            Box("Banded door iron strap", new Vector3(-8.17f, y, 6.0f), new Vector3(.025f, .09f, 1.36f), iron, false, parent);
        foreach (float z in new[] { 5.55f, 5.95f })
        {
            var ring = MeshObject("Banded door iron ring", Torus(.085f, .014f, 20, 6), iron, parent);
            ring.transform.localPosition = new Vector3(-8.15f, 1.12f, z);
            ring.transform.localRotation = Quaternion.Euler(0, 0, 90);
        }
        if (V2)
        {
            // v02: the cloth lies at the door's foot and half-covers the seal rim (the brief's beat).
            var fallen = Prop(Temples + "ST_Prop_Banner_01.prefab", "Door fallen cloth", new Vector3(-8.15f, .05f, 6.35f), 0, .2f, parent, false);
            fallen.transform.localRotation = Quaternion.Euler(0, 122, 0) * Quaternion.Euler(90, 0, 0);
            fallen.transform.localScale = new Vector3(.26f, .18f, .2f);
        }
        else
        {
        var cloth = Prop(Temples + "ST_Prop_Banner_01.prefab", "Door hanging cloth", new Vector3(-8.4f, .12f, 4.75f), 90, .3f, parent, false);
        cloth.transform.localScale = new Vector3(.32f, .3f, .32f);
        }
        Prop(Temples + "ST_Prop_Vine_Wall_01.prefab", "Door wall vine", new Vector3(-8.29f, 2.85f, 7.3f), -90, .55f, parent, false);
        BuildFloorSeal(stone, iron);
    }

    static void BuildFloorSeal(Material stone, Material iron)
    {
        // Floor seal (ward 3) in front of the door.
        var seal = Group("Floor seal");
        Primitive(PrimitiveType.Cylinder, "Floor seal stone", new Vector3(-6.9f, .02f, 5.7f), new Vector3(1.3f, .02f, 1.3f), V2 ? materials["Cache_M_SealStone"] : stone, seal);
        var rim = MeshObject("Floor seal bronze rim", Torus(.62f, .03f, 40, 6), iron, seal);
        rim.transform.localPosition = new Vector3(-6.9f, .045f, 5.7f);
        if (V2)
        {
            // v02: the emblem's seed shape, 0.25 m tall, in brass (ward 3 = seed). The seed outline centre sits at local y 0.5 * scale.
            var seedMark = MeshObject("Floor seal seed glyph", EmblemPart("seed", .02f, 2.3f), materials["Cache_M_Inlay"], seal);
            seedMark.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            seedMark.transform.localPosition = new Vector3(-6.9f, .04f, 5.7f + .5f * 2.3f);
            return;
        }
        var glyph = MeshObject("Floor seal seed glyph", Disc(.13f, 20, .02f), iron, seal);
        glyph.transform.localPosition = new Vector3(-6.9f, .045f, 5.7f);
        glyph.transform.localRotation = Quaternion.Euler(-90, 0, 0);
    }

    static void BuildVault()
    {
        var vault = Group("Vault alcove");
        var stone = materials["Dressed stair and arch stone"];
        var wall = materials.TryGetValue("Wall", out var w) ? w : stone;
        // Enclosure: full-height front wall with an arched opening z 2.4..4.6 (springline 2.4, crown 3.5),
        // full-height side walls, a roof at 3.9: the only way in is through the grille.
        if (V3) BuildVaultWindowV3(vault, wall);
        else Box("Vault south side wall", new Vector3(6.25f, 3f, 1f), new Vector3(4.5f, 6f, .5f), wall, true, vault);
        Box("Vault north side wall", new Vector3(6.25f, 3f, 6f), new Vector3(4.5f, 6f, .5f), wall, true, vault);
        Box("Vault arch south jamb", new Vector3(4.25f, 3f, 1.825f), new Vector3(.5f, 6f, 1.15f), wall, true, vault);
        Box("Vault arch north jamb", new Vector3(4.25f, 3f, 5.175f), new Vector3(.5f, 6f, 1.15f), wall, true, vault);
        Box("Vault arch spandrel wall", new Vector3(4.25f, 4.75f, 3.5f), new Vector3(.5f, 2.5f, 2.2f), wall, true, vault);
        Box("Vault ceiling slab", new Vector3(6.5f, 4f, 3.5f), new Vector3(4f, .2f, 4.5f), materials.TryGetValue("Ceiling", out var c) ? c : stone, true, vault);
        foreach (int side in new[] { -1, 1 })
        {
            var infill = MeshObject("Vault arch infill wall", ArchInfill(side), wall, vault);
            infill.transform.localPosition = new Vector3(4.25f, 2.4f, 3.5f);
            infill.AddComponent<MeshCollider>();
        }
        var ring = MeshObject("Vault arch ring", ArchRing(1.1f, 1.38f, .14f, 18), stone, vault);
        ring.transform.localPosition = new Vector3(4.0f, 2.4f, 3.5f);
        Box("Vault arch keystone", new Vector3(3.95f, 3.62f, 3.5f), new Vector3(.18f, .34f, .26f), stone, false, vault);
        foreach (float z in new[] { 2.25f, 4.75f })
            Box("Vault arch impost", new Vector3(3.97f, 2.38f, z), new Vector3(.14f, .12f, .45f), stone, false, vault);
        // Stepped dais.
        Box("Vault dais lower step", new Vector3(6.95f, .1f, 3.5f), new Vector3(3.1f, .2f, 4.5f), stone, true, vault);
        Box("Vault dais upper step", new Vector3(7.3f, .3f, 3.5f), new Vector3(2.4f, .2f, 3.0f), stone, true, vault);
        // Grille: bars to the arch line, sliding up into the masonry (full height, one collider).
        var grille = Group("Vault grille", vault);
        grille.localPosition = new Vector3(4.25f, 0, 3.5f);
        var iron = materials["Blackened bracket bronze"];
        for (int i = 0; i <= 10; i++)
        {
            float z = -1f + i * .2f;
            float h = 2.4f + Mathf.Sqrt(Mathf.Max(0, 1.21f - z * z)) + .12f;
            Box("Vault grille bar", new Vector3(0, h / 2, z), new Vector3(.05f, h, .05f), iron, false, grille, true);
        }
        foreach (float y in new[] { .35f, 1.25f, 2.15f })
            Box("Vault grille band", new Vector3(0, y, 0), new Vector3(.07f, .06f, V4 ? 2.22f : 2.16f), iron, false, grille, true);
        var col = grille.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0, 1.76f, 0); col.size = new Vector3(.14f, 3.52f, 2.2f);
        if (V2) { BuildVaultV2Dressing(vault, stone); BuildKeptSeed(); return; }
        // Emblem on the vault back wall: carved root, leaf and seed; glow copies fade in per ward.
        var emblem = Group("Vault emblem", vault);
        emblem.localPosition = new Vector3(8.47f, 2.45f, 3.5f);
        emblem.localRotation = Quaternion.LookRotation(Vector3.left);
        var carve = materials["Cache_M_EmblemCarve"];
        MeshObject("Emblem medallion", Ring(.66f, .8f, 40, .06f), stone, emblem);
        MeshObject("Emblem field", Disc(.66f, 40, .025f), carve, emblem);
        foreach (var part in new[] { "root", "leaf", "seed" })
        {
            var carved = MeshObject("Emblem " + part + " carving", EmblemPart(part, .055f), stone, emblem);
            var glow = MeshObject("Emblem " + part + " glow", EmblemPart(part, .07f), materials["Cache_M_EmblemGlow"], emblem);
            var light = new GameObject("Emblem " + part + " light").AddComponent<Light>();
            light.transform.SetParent(glow.transform, false);
            light.transform.localPosition = new Vector3(0, part == "root" ? -.4f : part == "leaf" ? .15f : .5f, .45f);
            light.type = LightType.Point; light.color = new Color(1f, .7f, .36f); light.intensity = .7f; light.range = 2.4f;
            light.shadows = LightShadows.None;
            var fade = glow.AddComponent<IndicatorFade>();
            var fso = new SerializedObject(fade);
            var rs = fso.FindProperty("renderers"); rs.arraySize = 1; rs.GetArrayElementAtIndex(0).objectReferenceValue = glow.GetComponent<Renderer>();
            var ls = fso.FindProperty("lights"); ls.arraySize = 1; ls.GetArrayElementAtIndex(0).objectReferenceValue = light;
            fso.ApplyModifiedPropertiesWithoutUndo();
            glow.SetActive(false);
            _ = carved;
        }
        // Warm light sources: two wall torches on the jambs, candles on the dais.
        foreach (float z in new[] { 1.75f, 5.25f })
            Prop(Temples + "ST_Prop_Torch_01.prefab", "Vault torch", new Vector3(3.99f, 2.1f, z), -90, .9f, vault, false);
        foreach (float z in new[] { 1.75f, 5.25f })
            Prop(Temples + "ST_Prop_Candles_01.prefab", "Vault dais candles", new Vector3(5.85f, .2f, z), 90, .8f, vault, true);
        Prop(Temples + "ST_Prop_Vine_Wall_01.prefab", "Vault arch vine", new Vector3(3.96f, 3.2f, 5.3f), -90, .55f, vault, false);
        Prop(Temples + "ST_Prop_Vine_Wall_01.prefab", "Vault jamb vine", new Vector3(3.97f, 0f, 2.35f), -90, .45f, vault, false);
    }

    static void BuildStores()
    {
        var stores = Group("Stripped stores");
        // South wall, west half.
        Prop(Nordic + "SM_Shelf.prefab", "Store shelf", new Vector3(-7.0f, 0, -7.2f), 0, 1f, stores, false);
        Prop(Nordic + "SM_Shelf.prefab", "Store shelf", new Vector3(-5.4f, 0, -7.2f), 0, 1f, stores, false);
        Prop(Market + "Furniture_cupboard3.prefab", "Store cupboard", new Vector3(-3.7f, 0, -7.1f), 0, 1f, stores, false);
        Prop(Nordic + "SM_Shelf.prefab", "Store shelf", new Vector3(-8.2f, 0, -6.0f), 90, 1f, stores, false);
        Prop(Nordic + "SM_Bucket.prefab", "Store bucket", new Vector3(-7.6f, 0, -2.4f), 0, 1f, stores, false);
        Prop(Temples + "ST_Prop_Vase_05.prefab", "Big storage jar", new Vector3(-3.9f, 0, -2.3f), 30, .72f, stores, true);
        // Free-standing crate stack and sacks west of the aisle.
        Prop(Nordic + "SM_WoodenCrate.prefab", "Store crate", new Vector3(-3.1f, 0, -4.4f), 5, 1f, stores, false);
        Prop(Nordic + "SM_WoodenCrate.prefab", "Store crate", new Vector3(-3.05f, .55f, -4.4f), -12, 1f, stores, false);
        Prop(Nordic + "SM_Sack03.prefab", "Store sack", new Vector3(-3.9f, 0, -4.6f), 40, 1f, stores, false);
        // West wall between stack and door.
        Prop(Market + "storage_basket.prefab", "Store basket", new Vector3(-7.9f, 0, 4.25f), 0, 1f, stores, false);
        Prop(Nordic + "SM_Sack03.prefab", "Store sack", new Vector3(-7.2f, 0, 4.0f), 120, 1f, stores, false);
        // North wall.
        Prop(Market + "Furniture_cupboard1.prefab", "Store cupboard", new Vector3(-5.3f, 0, 7.05f), 180, 1f, stores, false);
        Prop(Nordic + "SM_Shelf.prefab", "Store shelf", new Vector3(-3.4f, 0, 7.2f), 180, 1f, stores, false);
        Prop(Nordic + "SM_WoodenCrate.prefab", "Store crate", new Vector3(-2.3f, 0, 7.05f), 8, 1f, stores, false);
        Prop(Market + "storage_barrel.prefab", "Store barrel", new Vector3(2.7f, 0, 6.95f), 0, 1f, stores, false);
        // North-east corner beside the vault.
        Prop(Nordic + "SM_WoodenCrate.prefab", "Store crate", new Vector3(4.9f, 0, 6.95f), -6, 1f, stores, false);
        Prop(Nordic + "SM_WoodenCrate.prefab", "Store crate", new Vector3(5.6f, 0, 6.95f), 4, 1f, stores, false);
        Prop(Nordic + "SM_WoodenCrate.prefab", "Store crate", new Vector3(5.25f, .55f, 6.95f), 20, 1f, stores, false);
        Prop(Market + "storage_basket_small.prefab", "Store basket", new Vector3(7.0f, 0, 6.95f), 0, 1f, stores, false);
        Prop(Nordic + "SM_Sack03.prefab", "Store sack", new Vector3(7.9f, 0, 6.8f), 70, 1f, stores, false);
        // East wall, south of the vault.
        foreach (float z in new[] { -5.2f, -3.6f, -2.0f })
            Prop(Nordic + "SM_Shelf.prefab", "Store shelf", new Vector3(8.22f, 0, z), 90, 1f, stores, false);
        // v03: both barrels move to the wall so the vault window (x 5.3..7.5 on z 0.75) stays in view from the entrance.
        Prop(Market + "storage_barrel.prefab", "Store barrel", V3 ? new Vector3(7.9f, 0, -.95f) : new Vector3(7.6f, 0, -.2f), 0, 1f, stores, false);
        Prop(Market + "storage_barrel_small.prefab", "Store barrel", V3 ? new Vector3(7.95f, 0, .2f) : new Vector3(6.7f, 0, .15f), 0, 1f, stores, false);
        // South wall, east half.
        Prop(Market + "Furniture_cupboard2.prefab", "Store cupboard", new Vector3(3.1f, 0, -7.1f), 0, 1f, stores, false);
        Prop(Market + "Furniture_cupboard1.prefab", "Store cupboard", new Vector3(5.0f, 0, -7.0f), 0, 1f, stores, false);
        Prop(Nordic + "SM_Shelf.prefab", "Store shelf", new Vector3(7.1f, 0, -7.2f), 0, 1f, stores, false);
        Prop(Market + "storage_barrel.prefab", "Store barrel", new Vector3(2.6f, 0, -4.6f), 0, 1f, stores, false);
        Prop(Market + "storage_barrel_small.prefab", "Store barrel", new Vector3(3.4f, 0, -5.1f), 0, 1f, stores, false);
        Prop(Market + "storage_basket.prefab", "Store basket", new Vector3(6.6f, 0, -5.8f), 15, 1f, stores, false);
        // Two broken jars in the aisle (low, no collision) and shards.
        var terracotta = materials["Cache_M_Terracotta"];
        // v03: the first jar moves off the bent path.
        foreach (var (p, yaw) in new[] { (V3 ? new Vector3(2.35f, .15f, -3.3f) : new Vector3(.95f, .15f, -3.6f), 30f), (new Vector3(-.75f, .15f, 2.4f), 200f) })
        {
            var broken = Prop(Temples + "ST_Prop_Vase_01.prefab", "Broken jar", p, yaw, .7f, stores, false);
            broken.transform.localRotation = Quaternion.Euler(0, yaw, 96);
            for (int s = 0; s < 5; s++)
            {
                var a = (yaw + s * 71) * Mathf.Deg2Rad;
                var shard = Box("Broken jar shard", p + new Vector3(Mathf.Cos(a) * (.35f + s * .07f), -.13f, Mathf.Sin(a) * (.3f + s * .06f)),
                    new Vector3(.12f + s * .02f, .018f, .08f + s * .015f), terracotta, false, stores);
                shard.transform.localRotation = Quaternion.Euler(s * 7 - 10, yaw + s * 47, s * 5);
            }
        }
        Prop(Temples + "ST_Prop_Vine_Wall_01.prefab", "South wall vine", new Vector3(-1.75f, 0, -7.46f), 0, .7f, stores, false);
        Prop(Temples + "ST_Prop_Vine_Wall_01.prefab", "East wall vine", new Vector3(8.46f, .3f, -3.0f), -90, .7f, stores, false);
        Prop(Temples + "ST_Prop_Vine_01.prefab", "Cupboard top vine", new Vector3(-5.3f, 2.23f, 7.05f), 0, .35f, stores, false);
    }

    static void BuildLights()
    {
        var parent = Group("Cache lights");
        if (V3) { BuildLightsV3(parent); return; }
        AddLight("Aisle south light", new Vector3(0, 4.6f, -4.4f), new Color(1f, .86f, .68f), 2.4f, 9.5f, true, parent);
        AddLight("Aisle north light", new Vector3(-1f, 4.6f, 4.2f), new Color(.95f, .85f, .72f), 2.1f, 9f, true, parent);
        AddLight("Shelf stack light", new Vector3(-4.6f, 4.9f, 1f), new Color(1f, .84f, .62f), 1.8f, 6.5f, false, parent);
        AddLight("Door light", new Vector3(-6.4f, 3.1f, 6f), new Color(1f, .78f, .52f), 1.3f, 4.8f, false, parent);
        AddLight("Vault inner light", new Vector3(6.6f, 3.3f, 3.5f), new Color(1f, .69f, .37f), 3.2f, 5.5f, true, parent);
        foreach (float z in V2 ? new[] { 2.0f, 5.0f } : new[] { 1.75f, 5.25f })
            AddLight("Vault torch light", V2 ? new Vector3(3.55f, 3.15f, z) : new Vector3(3.5f, 2.75f, z), new Color(1f, .66f, .34f), 1.7f, 4.5f, false, parent);
        // v02: steady warm light on the sealed jar so the climb goal reads from the floor.
        if (V2) AddLight("Sealed jar light", new Vector3(-7.4f, 4.6f, 1f), new Color(1f, .78f, .5f), .8f, 2.5f, false, parent);
    }

    // ---------------------------------------------------------------- v02 additions (Fable review)

    static void BuildAisleV2(Transform parent)
    {
        // Two columns of ~0.8 x 0.6 flags with 4 cm gaps (the theme floor shows as grout) along the same curve, plus moss in the edges.
        var flag = materials["Cache_M_Flagstone"];
        var rng = new System.Random(4);
        float R(float a) => (float)(rng.NextDouble() * 2 - 1) * a;
        int i = 0;
        for (int row = 0; row < 23; row++)
        {
            float z = -7.04f + row * .64f;
            float x = .55f * Mathf.Sin(Mathf.PI * (z + 7.5f) / 15f);
            float dx = .55f * Mathf.PI / 15f * Mathf.Cos(Mathf.PI * (z + 7.5f) / 15f);
            var yaw = Quaternion.Euler(0, Mathf.Atan(dx) * Mathf.Rad2Deg, 0);
            float joint = row % 2 == 0 ? .12f : -.12f; // staggered long joint; the aisle spans x -0.84..0.84 of the curve
            foreach (int side in new[] { -1, 1 })
            {
                float a = side < 0 ? -.84f : joint + .02f, b = side < 0 ? joint - .02f : .84f;
                var p = new Vector3(x, .012f + R(.004f), z) + yaw * new Vector3((a + b) / 2, 0, 0);
                var slab = Box($"Aisle flagstone {i++:D2}", p, new Vector3(b - a + R(.015f), .024f, .6f + R(.02f)), flag, false, parent);
                slab.transform.localRotation = yaw * Quaternion.Euler(0, R(2f), 0);
            }
        }
        for (int k = 0; k < 5; k++)
        {
            var p = Vector3.Lerp(new Vector3(1.75f, .012f, 2.6f), new Vector3(3.55f, .012f, 3.45f), k / 4f);
            foreach (float dz in new[] { -.36f, .36f })
            {
                var slab = Box($"Vault spur flagstone {k}", p + new Vector3(0, 0, dz), new Vector3(.42f, .024f, .68f + R(.03f)), flag, false, parent);
                slab.transform.localRotation = Quaternion.Euler(0, R(3f), 0);
            }
        }
        var moss = materials["Cache_M_Moss"];
        foreach (var (z, side) in new[] { (-6.3f, -1), (-4.4f, 1), (-2.1f, -1), (.4f, 1), (2.9f, -1), (5.0f, 1), (6.5f, -1), (-.9f, -1) })
        {
            float x = .55f * Mathf.Sin(Mathf.PI * (z + 7.5f) / 15f) + side * .84f;
            var strip = Box("Aisle moss strip", new Vector3(x, .016f, z), new Vector3(.12f + R(.03f), .02f, .45f + R(.12f)), moss, false, parent);
            strip.transform.localRotation = Quaternion.Euler(0, R(10f), 0);
        }
    }

    static void BuildVaultV2Dressing(Transform vault, Material stone)
    {
        var carve = materials["Cache_M_EmblemCarve"];
        var inlay = materials["Cache_M_Inlay"];
        // Plain carved copy on the back wall keeps the payoff frame's centre (no glow).
        var back = Group("Vault back emblem", vault);
        back.localPosition = new Vector3(8.47f, 2.45f, 3.5f);
        back.localRotation = Quaternion.LookRotation(Vector3.left);
        MeshObject("Back emblem medallion", Ring(.66f, .8f, 40, .06f), stone, back);
        MeshObject("Back emblem field", Disc(.66f, 40, .025f), carve, back);
        foreach (var part in new[] { "root", "leaf", "seed" })
            MeshObject("Back emblem " + part + " carving", EmblemPart(part, .055f), stone, back);

        // The map: on the OUTER (west) face of the arch spandrel (x 4.0), above the keystone (top 3.79), facing the aisle and every ward.
        const float s = 1.35f; // part scale (v01 = 1.0)
        var emblem = Group("Vault emblem", vault);
        emblem.localPosition = new Vector3(3.985f, V4 ? 5.0f : 4.86f, 3.5f);
        emblem.localRotation = Quaternion.LookRotation(Vector3.left);
        // v04: the medallion (r 1.0) ended 7 cm above the arch ring/keystone and read as snapping into it; 0.85 scale and
        // 0.14 m higher leaves 0.36 m of clear wall under it.
        if (V4) emblem.localScale = new Vector3(.85f, .85f, 1f);
        MeshObject("Emblem medallion", Ring(.92f, 1.0f, 48, .07f), stone, emblem);
        MeshObject("Emblem field", Disc(.92f, 48, .03f), carve, emblem);
        foreach (var part in new[] { "root", "leaf", "seed" })
        {
            var carved = MeshObject("Emblem " + part + " carving", EmblemPart(part, .055f, s), stone, emblem);
            var glow = MeshObject("Emblem " + part + " glow", EmblemPart(part, .075f, s), materials["Cache_M_EmblemGlow"], emblem);
            var fadeRenderers = new List<Renderer> { glow.GetComponent<Renderer>() };
            if (part == "leaf")
                foreach (int side in new[] { -1, 1 })
                {
                    // Two side leaflets so the emblem reads as a sprouting seed, not a figure.
                    var c = MeshObject("Emblem leaflet carving", EmblemPart("leaf", .055f, s * .55f), stone, carved.transform);
                    var g = MeshObject("Emblem leaflet glow", EmblemPart("leaf", .075f, s * .55f), materials["Cache_M_EmblemGlow"], glow.transform);
                    foreach (var t in new[] { c.transform, g.transform })
                    {
                        t.localPosition = new Vector3(side * .07f * s, .02f * s, 0);
                        t.localRotation = Quaternion.Euler(0, 0, -side * 55f);
                    }
                    fadeRenderers.Add(g.GetComponent<Renderer>());
                }
            var light = new GameObject("Emblem " + part + " light").AddComponent<Light>();
            light.transform.SetParent(glow.transform, false);
            light.transform.localPosition = new Vector3(0, (part == "root" ? -.45f : part == "leaf" ? .15f : .66f) * s, .5f);
            light.type = LightType.Point; light.color = new Color(1f, .7f, .36f); light.intensity = .8f; light.range = 2.6f;
            light.shadows = LightShadows.None;
            var fade = glow.AddComponent<IndicatorFade>();
            var fso = new SerializedObject(fade);
            if (V4) fso.FindProperty("duration").floatValue = .4f; // the payoff must read within 0.5 s
            var rs = fso.FindProperty("renderers"); rs.arraySize = fadeRenderers.Count;
            for (int k = 0; k < fadeRenderers.Count; k++) rs.GetArrayElementAtIndex(k).objectReferenceValue = fadeRenderers[k];
            var ls = fso.FindProperty("lights"); ls.arraySize = 1; ls.GetArrayElementAtIndex(0).objectReferenceValue = light;
            fso.ApplyModifiedPropertiesWithoutUndo();
            glow.SetActive(false);
        }
        // Non-glowing brass motifs beside each part: what to look for at each ward (coil = rope, jar, ringed seal).
        foreach (var (radius, tube) in new[] { (.085f, .022f), (.045f, .018f) })
        {
            var coil = MeshObject("Emblem rope coil motif", Torus(radius, tube, 24, 6), inlay, emblem);
            coil.transform.localPosition = new Vector3(-.46f, -.26f, .04f);
            coil.transform.localRotation = Quaternion.Euler(90, 0, 0);
        }
        var jarMotif = MeshObject("Emblem jar motif", Extrude(new List<Vector2> {
                new(-.06f, 0), new(.06f, 0), new(.1f, .07f), new(.115f, .16f), new(.08f, .24f), new(.05f, .27f), new(.075f, .31f),
                new(-.075f, .31f), new(-.05f, .27f), new(-.08f, .24f), new(-.115f, .16f), new(-.1f, .07f) }, .03f, new Vector2(0, .15f), "EmblemJar"),
            inlay, emblem);
        jarMotif.transform.localPosition = new Vector3(.56f, .06f, .02f);
        MeshObject("Emblem seal motif ring", Ring(.075f, .11f, 28, .03f), inlay, emblem).transform.localPosition = new Vector3(-.42f, .6f, .02f);
        MeshObject("Emblem seal motif centre", Disc(.04f, 16, .03f), inlay, emblem).transform.localPosition = new Vector3(-.42f, .6f, .02f);

        // Torches smaller, higher and out at the jamb edges, so they frame the chest instead of blocking it.
        // v03: iron lanterns on the jambs replace the torches (concept); lights are added in BuildLightsV3.
        if (V3)
            foreach (float z in new[] { 1.95f, 5.05f })
                Lantern("Vault arch lantern", new Vector3(3.72f, 2.62f, z), Vector3.left, .28f, vault, true, 2.2f);
        else
        foreach (float z in new[] { 2.0f, 5.0f })
            Prop(Temples + "ST_Prop_Torch_01.prefab", "Vault torch", new Vector3(3.99f, 2.6f, z), -90, .6f, vault, false);
        foreach (float z in new[] { 1.75f, 5.25f })
            Prop(Temples + "ST_Prop_Candles_01.prefab", "Vault dais candles", new Vector3(5.85f, .2f, z), 90, .8f, vault, true);
        // Vines kept clear of the emblem: the mesh spans 0.57..3.91 x scale toward -Z of its pivot at yaw -90.
        Prop(Temples + "ST_Prop_Vine_Wall_01.prefab", "Vault arch vine", new Vector3(3.96f, 3.2f, 6.5f), -90, .5f, vault, false);
        if (!V4) Prop(Temples + "ST_Prop_Vine_Wall_01.prefab", "Vault side vine", new Vector3(3.97f, 1.0f, 2.2f), -90, .45f, vault, false);
    }

    static void BuildKeptSeed()
    {
        // Story only: what the keepers kept back was the seed. A small stand lifts it over the chest front so it shows from the aisle.
        var group = Group("Kept seed");
        Primitive(PrimitiveType.Cylinder, "Kept seed stand", new Vector3(7.15f, V4 ? .62f : .7f, 3.5f), new Vector3(.18f, V4 ? .1f : .18f, .18f), materials["Dressed stair and arch stone"], group);
        var seed = Primitive(PrimitiveType.Sphere, "Kept seed body", new Vector3(7.15f, V4 ? .85f : .99f, 3.5f), new Vector3(.2f, .26f, .2f), materials["Cache_M_KeptSeed"], group);
        var glow = new GameObject("Kept seed glow");
        glow.transform.SetParent(group, false);
        var light = new GameObject("Kept seed light").AddComponent<Light>();
        light.transform.SetParent(glow.transform, false);
        light.transform.localPosition = new Vector3(7.0f, 1.3f, 3.5f);
        light.type = LightType.Point; light.color = new Color(1f, .75f, .4f); light.intensity = .6f; light.range = 2f;
        light.shadows = LightShadows.None;
        var fade = glow.AddComponent<IndicatorFade>();
        var fso = new SerializedObject(fade);
        fso.FindProperty("duration").floatValue = V4 ? .4f : 3f;
        fso.FindProperty("emission").colorValue = new Color(1.3f, .8f, .3f);
        var rs = fso.FindProperty("renderers"); rs.arraySize = 1; rs.GetArrayElementAtIndex(0).objectReferenceValue = seed.GetComponent<Renderer>();
        var ls = fso.FindProperty("lights"); ls.arraySize = 1; ls.GetArrayElementAtIndex(0).objectReferenceValue = light;
        fso.ApplyModifiedPropertiesWithoutUndo();
        glow.SetActive(false);
    }

    // ---------------------------------------------------------------- v03 composition + light pass

    // Path centre line: leaves the south socket, bends east toward the vault arch (peak x 1.55 at z 2.5), then returns to the north socket.
    static float PathX(float z)
    {
        static float S(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        return z < 2.5f ? 1.55f * S((z + 7.5f) / 10f) : 1.55f * (1 - S((z - 2.5f) / 5f));
    }

    sealed class MeshAcc
    {
        public readonly List<Vector3> v = new(); public readonly List<int> t = new(); public readonly List<Color> c = new();
        public void Tri(int a, int b, int d, Vector3 want)
        {
            var n = Vector3.Cross(v[b] - v[a], v[d] - v[a]);
            if (Vector3.Dot(n, want) < 0) t.AddRange(new[] { a, d, b }); else t.AddRange(new[] { a, b, d });
        }
        public int Add(Vector3 p, Color? col = null) { v.Add(p); c.Add(col ?? Color.white); return v.Count - 1; }
        // Flat polygon facing up (outline in XZ, star-shaped around its centroid).
        public void Flat(IList<Vector3> outline, float y)
        {
            var centre = Vector3.zero; foreach (var p in outline) centre += p; centre /= outline.Count;
            int ci = Add(new Vector3(centre.x, y, centre.z)), s = v.Count;
            foreach (var p in outline) Add(new Vector3(p.x, y, p.z));
            for (int i = 0; i < outline.Count; i++) Tri(ci, s + i, s + (i + 1) % outline.Count, Vector3.up);
        }
        public UnityEngine.Mesh Build(string name, bool colors = false)
        {
            var m = new UnityEngine.Mesh { name = name + " " + meshes.Count, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetTriangles(t, 0); if (colors) m.SetColors(c);
            m.RecalculateNormals(); m.RecalculateBounds();
            meshes.Add(m);
            return m;
        }
    }

    static List<Vector3> Blob(Vector3 centre, float rx, float rz, float yaw, int n, System.Random rng, float rough = .18f)
    {
        var o = new List<Vector3>();
        var q = Quaternion.Euler(0, yaw, 0);
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2 / n, k = 1 + ((float)rng.NextDouble() * 2 - 1) * rough;
            o.Add(centre + q * new Vector3(Mathf.Cos(a) * rx * k, 0, Mathf.Sin(a) * rz * k));
        }
        return o;
    }

    // One bevelled, irregular flagstone: chamfered rectangle with jittered corners, its foot sunk 1 cm into the floor.
    static void Cobble(MeshAcc m, Vector3 centre, float w, float d, float yaw, float top, System.Random rng)
    {
        float R(float a) => ((float)rng.NextDouble() * 2 - 1) * a;
        float hw = w / 2, hd = d / 2, ch = Mathf.Min(hw, hd) * (.25f + (float)rng.NextDouble() * .25f);
        var local = new[] { new Vector2(-hw + ch, -hd), new Vector2(hw - ch, -hd), new Vector2(hw, -hd + ch), new Vector2(hw, hd - ch),
            new Vector2(hw - ch, hd), new Vector2(-hw + ch, hd), new Vector2(-hw, hd - ch), new Vector2(-hw, -hd + ch) };
        var q = Quaternion.Euler(0, yaw, 0);
        var outer = local.Select(p => centre + q * new Vector3(p.x + R(.035f), 0, p.y + R(.035f))).ToList();
        float bevel = Mathf.Min(hw, hd) * .22f, inset = 1 - bevel / Mathf.Min(hw, hd);
        int ci = m.Add(new Vector3(centre.x, top + .006f, centre.z));
        int s = m.v.Count;
        foreach (var p in outer)
        {
            var dir = p - centre;
            m.Add(new Vector3(centre.x + dir.x * inset, top, centre.z + dir.z * inset)); // inner top
            m.Add(new Vector3(p.x, top - bevel * .55f, p.z));                              // outer top (bevel)
            m.Add(new Vector3(p.x, -.01f, p.z));                                           // buried foot
        }
        int n = outer.Count;
        for (int i = 0; i < n; i++)
        {
            int a = s + i * 3, b = s + (i + 1) % n * 3;
            m.Tri(ci, a, b, Vector3.up);
            var outward = (outer[i] + outer[(i + 1) % n]) / 2 - centre; outward.y = 0;
            m.Tri(a, b, b + 1, Vector3.up + outward); m.Tri(a, b + 1, a + 1, Vector3.up + outward);
            m.Tri(a + 1, b + 1, b + 2, outward); m.Tri(a + 1, b + 2, a + 2, outward);
        }
    }

    static void BuildPathV3(Transform parent)
    {
        // Warm, irregular, partly buried flagstones on a dark mossy bed along the bent aisle; edge stones sink and go missing,
        // dirt drifts over their edges and dry leaves collect along them (concept 04). Visual only: no colliders.
        var rng = new System.Random(31);
        float R(float a) => ((float)rng.NextDouble() * 2 - 1) * a;
        var stones = new[] { new MeshAcc(), new MeshAcc(), new MeshAcc() };
        var bed = new MeshAcc(); var dirt = new MeshAcc();
        var leaves = new[] { new MeshAcc(), new MeshAcc(), new MeshAcc() };

        void Lay(Vector3 origin, Vector3 forward, float u0, float u1, int row)
        {
            var right = new Vector3(forward.z, 0, -forward.x);
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            int count = row % 2 == 0 ? 2 : 3;
            float span = u1 - u0, at = u0;
            for (int k = 0; k < count; k++)
            {
                float w = k == count - 1 ? u1 - at : span / count * (1 + R(.18f));
                float uc = at + w / 2; at += w;
                bool edge = k == 0 || k == count - 1;
                if (edge && rng.NextDouble() < .14) continue; // missing edge stone: bed and dirt show
                float top = edge ? .006f + (float)rng.NextDouble() * .01f : .028f + R(.006f);
                float shrink = edge ? .9f : 1f;
                Cobble(stones[rng.Next(3)], origin + right * uc, (w - .05f) * shrink, (.58f + R(.04f)) * shrink, yaw + R(4f), top, rng);
            }
        }
        int r = 0;
        for (float z = -7.15f; z <= 7.2f; z += .62f, r++)
        {
            var forward = new Vector3(PathX(z + .05f) - PathX(z - .05f), 0, .1f).normalized;
            Lay(new Vector3(PathX(z), 0, z), forward, -.85f, .85f, r);
        }
        // Spur to the vault arch (x 3.95, z 3.5).
        var s0 = new Vector3(PathX(2.6f) + .4f, 0, 2.6f); var s1 = new Vector3(3.9f, 0, 3.5f);
        var sd = (s1 - s0).normalized; float sl = (s1 - s0).magnitude;
        for (float d = .3f; d <= sl - .25f; d += .62f, r++) Lay(s0 + sd * d, sd, -.78f, .78f, r);

        // Bed: ragged dark strip under the stones (mossy joints, and where edge stones are missing).
        void Strip(List<Vector3> a, List<Vector3> b, float y)
        {
            for (int i = 0; i + 1 < a.Count; i++)
            {
                int p0 = bed.Add(a[i] + Vector3.up * y), p1 = bed.Add(b[i] + Vector3.up * y), p2 = bed.Add(a[i + 1] + Vector3.up * y), p3 = bed.Add(b[i + 1] + Vector3.up * y);
                bed.Tri(p0, p1, p2, Vector3.up); bed.Tri(p1, p3, p2, Vector3.up);
            }
        }
        var left = new List<Vector3>(); var rightEdge = new List<Vector3>();
        for (float z = -7.45f; z <= 7.46f; z += .3f)
        {
            var fwd = new Vector3(PathX(z + .05f) - PathX(z - .05f), 0, .1f).normalized;
            var side = new Vector3(fwd.z, 0, -fwd.x);
            var c = new Vector3(PathX(z), 0, z);
            left.Add(c - side * (.93f + R(.08f))); rightEdge.Add(c + side * (.93f + R(.08f)));
        }
        Strip(left, rightEdge, .003f);
        var sl0 = new List<Vector3>(); var sr0 = new List<Vector3>();
        var sside = new Vector3(sd.z, 0, -sd.x);
        for (float d = 0; d <= sl - .45f; d += .3f) { sl0.Add(s0 + sd * d - sside * (.86f + R(.06f))); sr0.Add(s0 + sd * d + sside * (.86f + R(.06f))); }
        Strip(sl0, sr0, .0035f);

        // Dirt drifts over the stone edges (partly buried) and in the corners.
        for (int i = 0; i < 26; i++)
        {
            float z = -7.0f + i * .56f + R(.15f);
            int side = i % 2 == 0 ? -1 : 1;
            var fwd = new Vector3(PathX(z + .05f) - PathX(z - .05f), 0, .1f).normalized;
            var c = new Vector3(PathX(z), 0, z) + new Vector3(fwd.z, 0, -fwd.x) * side * (.88f + R(.12f));
            dirt.Flat(Blob(c, .2f + R(.06f), .38f + R(.12f), Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg, 11, rng, .22f), .02f);
        }
        foreach (var c in new[] { new Vector3(-4.9f, 0, -1.9f), new Vector3(-5.0f, 0, 3.9f), new Vector3(2.0f, 0, -6.6f), new Vector3(4.9f, 0, .25f),
                     new Vector3(-6.2f, 0, -6.5f), new Vector3(3.5f, 0, 6.4f), new Vector3(-1.4f, 0, 6.6f) })
            dirt.Flat(Blob(c, .5f + R(.15f), .35f + R(.1f), R(90f), 12, rng, .25f), .006f);

        // Dry leaves along the path edges, in the spur, under the daylight opening and blown in at the south door.
        void Leaf(Vector3 p)
        {
            var m = leaves[rng.Next(3)];
            var q = Quaternion.Euler(R(14f), (float)rng.NextDouble() * 360, R(14f));
            float l = .09f + (float)rng.NextDouble() * .05f, w = l * .5f;
            float y = .036f + (float)rng.NextDouble() * .01f;
            int a = m.Add(p + q * new Vector3(0, 0, -l) + Vector3.up * y), b = m.Add(p + q * new Vector3(w, 0, 0) + Vector3.up * y),
                c = m.Add(p + q * new Vector3(0, 0, l) + Vector3.up * y), d = m.Add(p + q * new Vector3(-w, 0, 0) + Vector3.up * y);
            m.Tri(a, b, c, Vector3.up); m.Tri(a, c, d, Vector3.up);
        }
        for (int i = 0; i < 70; i++)
        {
            float z = -7.2f + (float)rng.NextDouble() * 14.4f;
            float u = (rng.NextDouble() < .5 ? -1 : 1) * (.55f + (float)rng.NextDouble() * .55f);
            var fwd = new Vector3(PathX(z + .05f) - PathX(z - .05f), 0, .1f).normalized;
            Leaf(new Vector3(PathX(z), 0, z) + new Vector3(fwd.z, 0, -fwd.x) * u);
        }
        for (int i = 0; i < 34; i++) Leaf(new Vector3(.75f, 0, -.35f) + new Vector3(R(1.4f), 0, R(1.1f)));
        for (int i = 0; i < 16; i++) Leaf(Vector3.Lerp(s0, s1, (float)rng.NextDouble()) + sside * R(.8f));
        for (int i = 0; i < 18; i++) Leaf(new Vector3(R(1.2f), 0, -7.1f + (float)rng.NextDouble() * .9f));

        string[] stoneMats = { "Cache_M_PathStoneA", "Cache_M_PathStoneB", "Cache_M_PathStoneC" };
        for (int k = 0; k < 3; k++) MeshObject("Path flagstones " + (char)('A' + k), stones[k].Build("PathStones"), materials[stoneMats[k]], parent);
        MeshObject("Path mossy bed", bed.Build("PathBed"), materials["Cache_M_PathBed"], parent);
        MeshObject("Path dirt drifts", dirt.Build("PathDirt"), materials["Cache_M_Dirt"], parent);
        string[] leafMats = { "Cache_M_LeafA", "Cache_M_LeafB", "Cache_M_LeafC" };
        for (int k = 0; k < 3; k++) MeshObject("Path dry leaves " + (char)('A' + k), leaves[k].Build("Leaves"), materials[leafMats[k]], parent);
        const string Meadow = "Assets/_Game/Art/Hub/Kit/MeadowForest/PNB_Meadow_Forest/Prefabs/";
        Prop(Meadow + "SM_Prop_Leaves_Pile_02.prefab", "Leaf drift", new Vector3(1.7f, 0, -6.85f), 20, .45f, parent, false);
        Prop(Meadow + "SM_Prop_Leaves_Pile_02.prefab", "Leaf drift", new Vector3(2.2f, 0, 6.7f), 200, .4f, parent, false);
    }

    // Iron lantern on a bracket. centre = glass centre (design space; every group sits at the design origin);
    // outDir = direction from the mounting face toward the lantern.
    static Transform Lantern(string name, Vector3 centre, Vector3 outDir, float arm, Transform parent, bool light = true, float intensity = 1.6f)
    {
        var g = Group(name, parent);
        var iron = materials["Blackened bracket bronze"];
        Box(name + " glass", centre, new Vector3(.16f, .22f, .16f), materials["Cache_M_LanternGlass"], false, g);
        Box(name + " cap", centre + Vector3.up * .14f, new Vector3(.24f, .05f, .24f), iron, false, g);
        Box(name + " knob", centre + Vector3.up * .19f, new Vector3(.08f, .06f, .08f), iron, false, g);
        Box(name + " base", centre - Vector3.up * .13f, new Vector3(.22f, .04f, .22f), iron, false, g);
        foreach (var (x, z) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
            Box(name + " post", centre + new Vector3(x * .09f, 0, z * .09f), new Vector3(.025f, .26f, .025f), iron, false, g);
        Box(name + " hanger", centre + Vector3.up * .265f, new Vector3(.02f, .09f, .02f), iron, false, g);
        var armSize = Mathf.Abs(outDir.x) > .5f ? new Vector3(arm + .03f, .04f, .04f) : new Vector3(.04f, .04f, arm + .03f);
        Box(name + " arm", centre + Vector3.up * .32f - outDir * (arm / 2), armSize, iron, false, g);
        var plateSize = Mathf.Abs(outDir.x) > .5f ? new Vector3(.03f, .2f, .12f) : new Vector3(.12f, .2f, .03f);
        Box(name + " plate", centre + Vector3.up * .3f - outDir * arm, plateSize, iron, false, g);
        Collision(name + " lantern box", centre + Vector3.up * .06f, new Vector3(.26f, .44f, .26f), g);
        if (light) AddLight(name + " light", centre + outDir * .06f, new Color(1f, .68f, .36f), intensity, 4.2f, false, g);
        return g;
    }

    static void BuildVaultWindowV3(Transform vault, Material wall)
    {
        // South side wall of the vault with a barred window (x 5.3..7.5, y 0.85..2.15): the chest and the warm vault show from the
        // entrance. The grate collider fills the opening; the chest action stays >= 2.5 m flat from any foot outside (z <= 0.45).
        Box("Vault south side wall west", new Vector3(4.65f, 3f, 1f), new Vector3(1.3f, 6f, .5f), wall, true, vault);
        Box("Vault south side wall east", new Vector3(8.0f, 3f, 1f), new Vector3(1.0f, 6f, .5f), wall, true, vault);
        Box("Vault south side wall sill course", new Vector3(6.4f, .425f, 1f), new Vector3(2.2f, .85f, .5f), wall, true, vault);
        Box("Vault south side wall head course", new Vector3(6.4f, 4.075f, 1f), new Vector3(2.2f, 3.85f, .5f), wall, true, vault);
        var stone = materials["Dressed stair and arch stone"];
        Box("Vault window sill stone", new Vector3(6.4f, .8f, .66f), new Vector3(2.5f, .1f, .24f), stone, true, vault);
        Box("Vault window head stone", new Vector3(6.4f, 2.27f, .68f), new Vector3(2.6f, .24f, .2f), stone, false, vault);
        var iron = materials["Blackened bracket bronze"];
        for (int i = 0; i < 7; i++)
            Box("Vault window grate bar", new Vector3(5.45f + i * .317f, 1.5f, 1f), new Vector3(.045f, 1.32f, .045f), iron, false, vault);
        foreach (float y in new[] { 1.18f, 1.82f })
            Box("Vault window grate band", new Vector3(6.4f, y, 1f), new Vector3(2.22f, .04f, .05f), iron, false, vault);
        Collision("Vault window grate collision", new Vector3(6.4f, 1.5f, 1f), new Vector3(2.2f, 1.3f, .5f), vault);
    }

    static void BuildDaylightV3()
    {
        // A broken patch of ceiling over the aisle: cool daylight falls through it onto the path (steady spot light + soft static shaft).
        var g = Group("Daylight opening");
        var rng = new System.Random(77);
        var centre = new Vector3(.9f, 5.985f, -1.3f);
        var hole = new MeshAcc();
        hole.Flat(Blob(centre, .78f, .52f, 25, 14, rng, .2f), centre.y);
        MeshObject("Daylight opening sky", hole.Build("Opening"), materials["Cache_M_Daylight"], g);
        var stone = materials["Dressed stair and arch stone"];
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI * 2 / 12 + (float)rng.NextDouble() * .3f;
            var p = centre + Quaternion.Euler(0, 25, 0) * new Vector3(Mathf.Cos(a) * .86f, -.07f - (float)rng.NextDouble() * .08f, Mathf.Sin(a) * .6f);
            // "ceiling" in the name: the theme paints these broken edge blocks with the ceiling surface.
            var b = Box("Broken ceiling edge block", p, new Vector3(.22f + (float)rng.NextDouble() * .18f, .14f + (float)rng.NextDouble() * .1f, .18f + (float)rng.NextDouble() * .14f), stone, false, g);
            b.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 30 - 15, (float)rng.NextDouble() * 360, (float)rng.NextDouble() * 30 - 15);
        }
        Prop(Temples + "ST_Prop_Vine_Wall_01.prefab", "Opening hanging vine", new Vector3(1.55f, 4.4f, -1.05f), 160, .38f, g, false);

        // Shaft: 6 crossed planes, additive, vertex alpha fades to the edges and toward the floor. Static (no motion, no flicker).
        var land = new Vector3(.62f, .02f, -.05f);
        var axis = (land - centre).normalized;
        var shaft = new MeshAcc();
        float[] us = { -1, -.45f, 0, .45f, 1 }; float[] ua = { 0, .7f, 1, .7f, 0 };
        float[] ts = { 0, .15f, .55f, 1 }; float[] ta = { .55f, 1, .7f, .12f };
        for (int k = 0; k < 6; k++)
        {
            var side = Quaternion.AngleAxis(k * 30f, axis) * Vector3.Cross(axis, Vector3.forward).normalized;
            int s = shaft.v.Count;
            for (int ti = 0; ti < ts.Length; ti++)
                for (int j = 0; j < us.Length; j++)
                {
                    float halfW = Mathf.Lerp(.62f, 1.05f, ts[ti]);
                    shaft.Add(Vector3.Lerp(centre, land, ts[ti]) + side * us[j] * halfW, new Color(1, 1, 1, ua[j] * ta[ti]));
                }
            for (int row = 0; row < ts.Length - 1; row++)
                for (int j = 0; j < us.Length - 1; j++)
                {
                    int a = s + row * us.Length + j, b = a + 1, c = a + us.Length, d = c + 1;
                    shaft.t.AddRange(new[] { a, b, c, b, d, c, a, c, b, b, c, d }); // both sides
                }
        }
        var beam = MeshObject("Daylight shaft", shaft.Build("Shaft", true), materials["Cache_M_Shaft"], g);
        beam.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var spot = new GameObject("Daylight spot").AddComponent<Light>();
        spot.transform.SetParent(g, false);
        spot.transform.localPosition = centre - Vector3.up * .05f;
        spot.transform.localRotation = Quaternion.LookRotation(axis);
        spot.type = LightType.Spot; spot.color = new Color(.72f, .84f, 1f); spot.intensity = 6f; spot.range = 9f;
        spot.spotAngle = 44; spot.innerSpotAngle = 22; spot.shadows = LightShadows.Soft;
    }

    static void MakeShaftMaterial()
    {
        string path = $"{Generated}/Cache_M_Shaft.mat";
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        m.SetColor("_BaseColor", new Color(.55f, .68f, .9f, .035f));
        m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); // transparent, additive
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        m.SetOverrideTag("RenderType", "Transparent");
        EditorUtility.SetDirty(m);
        materials["Cache_M_Shaft"] = m;
    }

    static void BuildDensityV3()
    {
        var rng = new System.Random(12);
        float R(float a) => ((float)rng.NextDouble() * 2 - 1) * a;
        var wood = materials["Astra_M_WoodSurface"];
        var iron = materials["Blackened bracket bronze"];
        const string Jug = "Assets/_Game/Art/Hub/Kit/MarketGoodsC/Environments/Town/Prefabs/storage_jug_small.prefab";
        var store = Group("Storeroom clutter");

        void Cloth(Vector3 p, float yaw, Transform parent)
        {
            int n = 2 + rng.Next(2); float y = p.y;
            for (int i = 0; i < n; i++)
            {
                float h = .045f + R(.01f);
                var b = Box("Folded cloth", new Vector3(p.x, y + h / 2, p.z), new Vector3(.4f + R(.04f), h, .3f + R(.03f)),
                    materials[i % 2 == 0 ? "Cache_M_ClothA" : "Cache_M_ClothB"], false, parent);
                b.transform.localRotation = Quaternion.Euler(0, yaw + R(6f), 0);
                y += h;
            }
        }
        void Shards(Vector3 c, int n)
        {
            var terracotta = materials["Cache_M_Terracotta"];
            for (int s = 0; s < n; s++)
            {
                var a = (float)rng.NextDouble() * Mathf.PI * 2; float d = .1f + (float)rng.NextDouble() * .5f;
                var shard = Box("Pot shard", c + new Vector3(Mathf.Cos(a) * d, .012f, Mathf.Sin(a) * d),
                    new Vector3(.08f + (float)rng.NextDouble() * .1f, .016f, .06f + (float)rng.NextDouble() * .07f), terracotta, false, store);
                shard.transform.localRotation = Quaternion.Euler(R(12f), (float)rng.NextDouble() * 360, R(12f));
            }
        }

        // Shelf stack: purposeful leftovers deeper on both shelves (inside the upper-tier collision volume, x -8.3..-6.2).
        var stack = design.Find("Keepers shelf stack");
        Prop(Nordic + "SM_Rope02.prefab", "Shelf coiled rope", new Vector3(-6.75f, 1.74f, -.15f), 30, 1.15f, stack, false);
        Cloth(new Vector3(-6.6f, 1.74f, 1.75f), 8, stack);
        Prop(Nordic + "SM_WoodenCrate.prefab", "Shelf small crate", new Vector3(-7.35f, 1.74f, 2.65f), -6, .55f, stack, false);
        Prop(Jug, "Shelf jug", new Vector3(-7.2f, 1.74f, -.95f), 0, .9f, stack, false);
        Prop(Temples + "ST_Prop_Vase_02.prefab", "Shelf jar", new Vector3(-6.55f, 2.6f, -.95f), 50, .55f, stack, false);
        Prop(Temples + "ST_Prop_Vase_04.prefab", "Shelf tall jar", new Vector3(-7.25f, 2.6f, .45f), 10, .4f, stack, false);
        Cloth(new Vector3(-6.45f, 2.6f, 2.25f), -5, stack);
        Prop(Jug, "Shelf jug", new Vector3(-7.15f, 2.6f, 3.0f), 0, .85f, stack, false);

        // Upper works over the deck, against the west face (concept's beam and bracket shelf): posts, a beam, braces and a
        // high shelf with jars; z 0.15..1.95 stays open above the jar ward. Nothing here is Climbable.
        var upper = Group("Shelf stack upper works");
        foreach (float z in new[] { -1.42f, 3.42f })
            Box("Upper works post", new Vector3(-8.36f, 4.65f, z), new Vector3(.16f, 2.4f, .16f), wood, true, upper);
        Box("Upper works beam", new Vector3(-8.34f, 5.86f, 1f), new Vector3(.22f, .22f, 5.2f), wood, true, upper);
        foreach (var (z, dir) in new[] { (-1.42f, 1), (3.42f, -1) })
        {
            var brace = Box("Upper works brace", new Vector3(-8.36f, 5.42f, z + dir * .42f), new Vector3(.12f, .12f, 1.05f), wood, false, upper);
            brace.transform.localRotation = Quaternion.Euler(dir * 45f, 0, 0);
        }
        foreach (var (z0, z1) in new[] { (-1.3f, .15f), (1.95f, 3.3f) })
        {
            Box("Upper works high shelf", new Vector3(-8.29f, 5.0f, (z0 + z1) / 2), new Vector3(.42f, .06f, z1 - z0), wood, true, upper);
            foreach (float z in new[] { z0 + .12f, z1 - .12f })
            {
                Box("Upper works shelf bracket", new Vector3(-8.42f, 4.86f, z), new Vector3(.12f, .22f, .06f), iron, false, upper);
                var strut = Box("Upper works shelf strut", new Vector3(-8.33f, 4.84f, z), new Vector3(.04f, .3f, .05f), iron, false, upper);
                strut.transform.localRotation = Quaternion.Euler(0, 0, 40);
            }
        }
        if (!V4) Prop(Temples + "ST_Prop_Vase_01.prefab", "High shelf jar", new Vector3(-8.27f, 5.03f, -.95f), 20, .42f, upper, false);
        Prop(Temples + "ST_Prop_Vase_02.prefab", "High shelf jar", new Vector3(-8.27f, 5.03f, -.35f), 70, .42f, upper, false);
        Prop(Jug, "High shelf jug", new Vector3(-8.27f, 5.03f, 2.3f), 0, .8f, upper, false);
        if (!V4) Prop(Temples + "ST_Prop_Vase_01.prefab", "High shelf jar", new Vector3(-8.27f, 5.03f, 2.95f), 140, .36f, upper, false);
        Prop(Nordic + "SM_Rope01.prefab", "High shelf rope", new Vector3(-8.25f, 5.03f, -.1f), 0, .9f, upper, false);

        // Lanterns: on the two end uprights of the stack (clear of the z 1 jump lane), by the rope ward, by the banded door.
        foreach (float z in new[] { -1.35f, 3.35f })
            Lantern("Shelf post lantern", new Vector3(-5.16f, 2.82f, z), Vector3.right, .24f, store, true, 1.5f);
        Lantern("Rope ward lantern", new Vector3(-8.2f, 2.75f, -3.2f), Vector3.right, .28f, store, true, 1.5f);
        Lantern("Door lantern", new Vector3(-8.2f, 2.75f, 4.5f), Vector3.right, .28f, store, true, 1.4f);

        // Store shelf leftovers (Nordic SM_Shelf levels: 0.25, 0.65, 1.05, 1.45, top 1.8).
        Prop(Jug, "Store shelf jug", new Vector3(-7.3f, Shelf(1.05f), -7.2f), 0, V4 ? .85f * .55f : .55f, store, false);
        Cloth(new Vector3(-6.7f, Shelf(1.45f), -7.2f), 0, store);
        if (!V4) Prop(Nordic + "SM_Rope02.prefab", "Store shelf rope", new Vector3(-7.0f, Shelf(1.8f), -7.2f), 15, 1f, store, false);
        Prop(Nordic + "SM_WoodenCrate.prefab", "Store shelf crate", new Vector3(-5.6f, Shelf(1.8f), -7.2f), 4, .45f, store, false);
        Prop(Temples + "ST_Prop_Vase_02.prefab", "Store shelf jar", new Vector3(-5.15f, Shelf(.65f), -7.2f), 0, V4 ? .85f * .45f : .45f, store, false);
        Prop(Temples + "ST_Prop_Vase_01.prefab", "Store shelf jar", new Vector3(-8.2f, Shelf(1.45f), -6.35f), 0, V4 ? .85f * .42f : .42f, store, false);
        Cloth(new Vector3(-8.2f, Shelf(1.05f), -5.75f), 90, store);
        Prop(Jug, "Store shelf jug", new Vector3(8.22f, Shelf(1.45f), -5.5f), 0, V4 ? .85f * .55f : .55f, store, false);
        Cloth(new Vector3(8.22f, Shelf(1.05f), -4.95f), 90, store);
        Prop(Nordic + "SM_WoodenCrate.prefab", "Store shelf crate", new Vector3(8.22f, Shelf(1.8f), -3.6f), 85, .45f, store, false);
        Prop(Temples + "ST_Prop_Vase_02.prefab", "Store shelf jar", new Vector3(8.22f, Shelf(.65f), -3.95f), 0, V4 ? .85f * .45f : .45f, store, false);
        Prop(Nordic + "SM_Rope02.prefab", "Store shelf rope", new Vector3(8.22f, Shelf(1.8f), -1.9f), 70, 1f, store, false);
        Prop(Temples + "ST_Prop_Vase_01.prefab", "Store shelf jar", new Vector3(8.22f, Shelf(1.05f), -1.7f), 0, V4 ? .85f * .42f : .42f, store, false);
        Cloth(new Vector3(-3.4f, Shelf(1.45f), 7.2f), 0, store);
        Prop(Temples + "ST_Prop_Vase_02.prefab", "Store shelf jar", new Vector3(-3.0f, Shelf(1.05f), 7.2f), 0, V4 ? .85f * .45f : .45f, store, false);

        // Rope hanging in loops from an iron hook on the east face (south end), out of every route.
        var hookAt = new Vector3(8.42f, 2.42f, -6.55f);
        Box("Rope hook plate", hookAt + new Vector3(.02f, 0, 0), new Vector3(.03f, .14f, .1f), iron, false, store);
        Box("Rope hook peg", hookAt + new Vector3(-.05f, .02f, 0), new Vector3(.14f, .035f, .035f), iron, false, store);
        var loops = new MeshAcc();
        foreach (var (len, w, x) in new[] { (.78f, .15f, 8.36f), (.9f, .18f, 8.33f), (1.02f, .2f, 8.30f) })
        {
            var path = new List<Vector3>();
            for (int i = 0; i <= 28; i++)
            {
                float a = i * Mathf.PI * 2 / 28;
                path.Add(new Vector3(x, hookAt.y - len * (1 - Mathf.Cos(a)) / 2, hookAt.z + w * Mathf.Sin(a) * (.6f + .4f * (1 - Mathf.Cos(a)) / 2)));
            }
            Tube(loops, path, .024f);
        }
        Tube(loops, new List<Vector3> { new(8.3f, hookAt.y - 1.0f, -6.5f), new(8.29f, hookAt.y - 1.18f, -6.42f), new(8.3f, hookAt.y - 1.36f, -6.46f) }, .022f);
        MeshObject("Hanging rope loops", loops.Build("RopeLoops"), materials["Cache_M_Rope"], store);
        Collision("Hanging rope box", new Vector3(8.33f, hookAt.y - .6f, -6.55f), new Vector3(.2f, 1.3f, .5f), store);

        // Broken pot shards: by the south shelves, under the vault window, by the north cupboard, by the south-east cupboard.
        Shards(new Vector3(-4.7f, 0, -5.9f), 8);
        Shards(new Vector3(5.1f, 0, .1f), 6);
        Shards(new Vector3(-2.1f, 0, 5.4f), 6);
        Shards(new Vector3(3.9f, 0, -6.2f), 5);
        Shards(new Vector3(-3.4f, 0, -1.9f), 6);
    }

    static void Tube(MeshAcc m, IList<Vector3> path, float radius, int sides = 6)
    {
        int start = m.v.Count;
        for (int i = 0; i < path.Count; i++)
        {
            var f = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            var a = Vector3.Cross(f, Mathf.Abs(f.y) < .9f ? Vector3.up : Vector3.right).normalized; var b = Vector3.Cross(f, a);
            for (int j = 0; j < sides; j++) { float t = j * Mathf.PI * 2 / sides; m.Add(path[i] + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * radius); }
        }
        for (int i = 0; i + 1 < path.Count; i++)
            for (int j = 0; j < sides; j++)
            {
                int p = start + i * sides + j, q = start + i * sides + (j + 1) % sides, r = p + sides, s = q + sides;
                var outward = m.v[p] - path[i];
                m.Tri(p, q, r, outward); m.Tri(q, s, r, outward);
            }
    }

    static void BuildLightsV3(Transform parent)
    {
        // Darker room: one low warm fill; the pools come from the lanterns (built with them), the jar, the vault and the daylight spot.
        AddLight("Room low fill", new Vector3(.5f, 5.3f, .5f), new Color(1f, .86f, .7f), 2.2f, 16f, false, parent);
        // The focal pool: warm light washing the arch face, its jambs and the spur in front of it.
        AddLight("Vault arch glow", new Vector3(2.9f, 2.4f, 3.5f), new Color(1f, .66f, .34f), 5.5f, 5.5f, false, parent);
        AddLight("Shelf stack light", new Vector3(-4.6f, 4.9f, 1f), new Color(1f, .84f, .62f), .9f, 5.5f, false, parent);
        AddLight("Vault inner light", new Vector3(6.9f, 3.2f, 3.5f), new Color(1f, .64f, .32f), 6f, 6.5f, true, parent);
        AddLight("Vault window light", new Vector3(6.4f, 1.75f, 2.2f), new Color(1f, .7f, .4f), 2.4f, 4f, true, parent);
        AddLight("Sealed jar light", new Vector3(-7.4f, 4.6f, 1f), new Color(1f, .78f, .5f), .8f, 2.5f, false, parent);
    }

    // ---------------------------------------------------------------- v03 look for captures and the Play walkthrough

    internal static Color V3Ambient = new(.27f, .245f, .22f);

    // Studio-only backdrop behind each socket: a dim 3 m stub in the theme surfaces standing in for the neighbour room or the
    // generator's seal (the bare camera background read as a "blue door"). Never saved into the room prefab; no colliders.
    static void SocketBackdrops(GameObject room, RoomSurfaceTheme theme, bool dontSave)
    {
        foreach (var s in room.GetComponentsInChildren<ConnectionSocket>())
        {
            var f = s.WorldDirection; f.y = 0; f.Normalize();
            var r = new Vector3(f.z, 0, -f.x);
            var o = s.transform.position;
            var stub = new GameObject("Studio socket backdrop " + s.name);
            stub.transform.SetParent(room.transform, true);
            if (dontSave) stub.hideFlags = HideFlags.DontSave;
            void Part(string n, Vector3 c, Vector3 size, Material m)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(p.GetComponent<Collider>());
                p.name = n; p.transform.SetParent(stub.transform, false);
                p.transform.SetPositionAndRotation(c, Quaternion.LookRotation(f));
                p.transform.localScale = size;
                p.GetComponent<Renderer>().sharedMaterial = m;
                if (dontSave) p.hideFlags = HideFlags.DontSave;
            }
            Part("stub floor", o + f * 1.6f - Vector3.up * .15f, new Vector3(4.6f, .3f, 3.2f), theme.floor);
            Part("stub left", o + f * 1.6f - r * 2.3f + Vector3.up * 2.2f, new Vector3(.3f, 4.4f, 3.2f), theme.wall);
            Part("stub right", o + f * 1.6f + r * 2.3f + Vector3.up * 2.2f, new Vector3(.3f, 4.4f, 3.2f), theme.wall);
            Part("stub top", o + f * 1.6f + Vector3.up * 4.35f, new Vector3(4.6f, .3f, 3.2f), theme.ceiling);
            Part("stub end", o + f * 3.2f + Vector3.up * 2.2f, new Vector3(4.6f, 4.4f, .3f), theme.wall);
        }
    }

    internal static bool V3Backdrops = true;

    static void V3CaptureLook(PreviewRenderUtility utility, GameObject instance)
    {
        utility.ambientColor = V3Ambient;
        utility.lights[0].intensity = 0; utility.lights[1].intensity = 0;
        if (V3Backdrops) SocketBackdrops(instance, RoomStudioTools.ThemeForLevel(1), true);
    }

    // Play walkthrough: the same darker look in the isolated test scene (studio key/fill off, low ambient, socket backdrops).
    internal static void ArmV3PlayLook()
    {
        RoomStudioPlayTest.SceneSetup = room =>
        {
            RoomStudioPlayTest.SceneSetup = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = V3Ambient;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
                if (l.type == LightType.Directional && l.gameObject.scene == room.scene) l.intensity = 0;
            SocketBackdrops(room, RoomStudioTools.ThemeForLevel(1), false);
        };
    }

    internal static string CapturesV03(string version = "v03", string prefix = null, Color? background = null)
    {
        const string output = "Docs/Hub/RoomStories/captures/cache";
        Directory.CreateDirectory(output);
        var theme = RoomStudioTools.ThemeForLevel(1);
        RoomStudioTools.View V(string n, Vector3 e, Vector3 t, float fov, params string[] solved) =>
            new RoomStudioTools.View { name = n, eye = e, target = t, fov = fov, resolvedActions = solved };
        var views = new[]
        {
            V("entrance", new(0, 1.65f, -7f), new(.8f, 1.7f, 3f), 72),
            V("interaction", new(-2.2f, 3.9f, -2.6f), new(-7.6f, 3.4f, 1.0f), 64, "Rope ring ward", "Sealed jar ward"),
            V("payoff", new(.4f, 1.8f, 3.1f), new(7.3f, 1.0f, 3.5f), 64, "Rope ring ward", "Sealed jar ward", "Floor seal ward", "Open chest"),
            V("door", new(-2.6f, 1.65f, 6.0f), new(-8.0f, .9f, 5.9f), 64, "Rope ring ward", "Sealed jar ward", "Floor seal ward"),
            V("emblem", new(.2f, 1.6f, 3.0f), new(3.99f, 4.6f, 3.5f), 55, "Rope ring ward", "Sealed jar ward"),
            V("entrance_focal", new(0, 1.6f, -7f), new(2f, 1.5f, 3f), 68),
        };
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Rooms/StudioDrafts/" + Job + "/" + version + "/Studio_Room.prefab");
        prefix ??= version;
        var files = RoomStudioTools.Capture(asset, views, output, "raw-" + prefix, false, theme, (u, i) =>
        {
            V3CaptureLook(u, i);
            if (background.HasValue) u.camera.backgroundColor = background.Value;
        });
        var log = new System.Text.StringBuilder();
        for (int k = 0; k < files.Length; k++)
        {
            var target = Path.Combine(output, $"{prefix}_{views[k].name}.png");
            File.Copy(files[k], target, true); File.Delete(files[k]);
            log.AppendLine(Path.GetFullPath(target));
        }
        return log.ToString();
    }

    static TempleRoomAction[] WireActions()
    {
        var emblem = design.Find("Vault alcove/Vault emblem");
        GameObject Glow(string part) => emblem.Find("Emblem " + part + " glow").gameObject;
        var rope = V4
            ? MakeAction("Rope ring ward", "Pull down the root lever", new Vector3(-8.2f, 1.45f, -4f),
                design.Find("Rope ring peg/Rope ring"), Vector3.zero, new Vector3(100, 0, 0), null, Glow("root"))
            : MakeAction("Rope ring ward", "Pull the rope ring", new Vector3(-8.2f, 1.45f, -4f),
                design.Find("Rope ring peg/Rope ring"), new Vector3(0, -.16f, 0), Vector3.zero, null, Glow("root"));
        var jar = MakeAction("Sealed jar ward", "Break the jar seal", new Vector3(-8f, V2 ? 4.2f : 3.95f, 1f),
            design.Find("Keepers shelf stack/Sealed jar/Sealed jar wax lid"), new Vector3(0, .1f, .05f), new Vector3(28, 0, 0), rope, Glow("leaf"));
        var seal = MakeAction("Floor seal ward", "Press the floor seal", new Vector3(-6.9f, .3f, 5.7f),
            design.Find("Vault alcove/Vault grille"), new Vector3(0, 3.72f, 0), Vector3.zero, jar, Glow("seed"));
        var chest = design.Find("Open chest").GetComponent<TempleRoomAction>();
        var so = new SerializedObject(chest);
        so.FindProperty("prerequisite").objectReferenceValue = seal;
        // v02: the kept seed inside the chest glows in slowly when it opens (story only; the reward event stays empty).
        if (V2) so.FindProperty("resolvedIndicator").objectReferenceValue = design.Find("Kept seed/Kept seed glow").gameObject;
        so.ApplyModifiedPropertiesWithoutUndo(); // onAuthoritativeResolve untouched: stays empty
        return new[] { rope, jar, seal, chest };
    }

    static TempleRoomAction MakeAction(string name, string prompt, Vector3 position, Transform moving, Vector3 travel, Vector3 turn,
        TempleRoomAction prerequisite, GameObject indicator)
    {
        var go = new GameObject(name);
        go.transform.SetParent(design, false);
        go.transform.localPosition = position;
        var action = go.AddComponent<TempleRoomAction>();
        var so = new SerializedObject(action);
        so.FindProperty("prompt").stringValue = prompt;
        so.FindProperty("movingPart").objectReferenceValue = moving;
        so.FindProperty("travel").vector3Value = travel;
        so.FindProperty("turn").vector3Value = turn;
        so.FindProperty("prerequisite").objectReferenceValue = prerequisite;
        so.FindProperty("resolvedIndicator").objectReferenceValue = indicator;
        so.ApplyModifiedPropertiesWithoutUndo();
        return action;
    }

    // ---------------------------------------------------------------- helpers

    static void CreateMaterials()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        Material Make(string name, Color color, float smooth = .2f, Color? emission = null)
        {
            string path = $"{Generated}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = lit;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(m);
            materials[name] = m;
            return m;
        }
        Make("Cache_M_Terracotta", new Color(.62f, .33f, .2f), .15f);
        Make("Cache_M_Vine", new Color(.25f, .36f, .15f), .15f);
        Make("Cache_M_Flag", new Color(.47f, .38f, .29f), .2f);
        Make("Cache_M_Dust", new Color(.55f, .5f, .43f), .05f);
        Make("Cache_M_CleanBoard", new Color(.3f, .2f, .13f), .3f);
        Make("Cache_M_Wax", new Color(.55f, .1f, .08f), .45f);
        Make("Cache_M_Rope", new Color(.6f, .48f, .3f), .1f);
        Make("Cache_M_EmblemCarve", new Color(.24f, .21f, .19f), .1f);
        Make("Cache_M_EmblemGlow", new Color(.95f, .7f, .35f), .4f, new Color(1.6f, .95f, .38f));
        if (!V2) return;
        Make("Cache_M_Inlay", new Color(.72f, .55f, .28f), .55f);
        Make("Cache_M_SealStone", new Color(.36f, .31f, .26f), .15f);
        Make("Cache_M_Moss", new Color(.2f, .3f, .11f), .05f);
        Make("Cache_M_KeptSeed", new Color(.95f, .6f, .21f), .5f, new Color(1.3f, .8f, .3f));
        if (V3)
        {
            Make("Cache_M_PathStoneA", new Color(.72f, .6f, .46f), .12f);
            Make("Cache_M_PathStoneB", new Color(.64f, .53f, .41f), .1f);
            Make("Cache_M_PathStoneC", new Color(.78f, .66f, .5f), .12f);
            Make("Cache_M_PathBed", new Color(.33f, .3f, .19f), .05f);
            Make("Cache_M_Dirt", new Color(.56f, .44f, .31f), .03f);
            Make("Cache_M_LeafA", new Color(.66f, .44f, .15f), .2f);
            Make("Cache_M_LeafB", new Color(.52f, .27f, .11f), .2f);
            Make("Cache_M_LeafC", new Color(.45f, .47f, .17f), .2f);
            Make("Cache_M_ClothA", new Color(.74f, .66f, .52f), .05f);
            Make("Cache_M_ClothB", new Color(.50f, .24f, .18f), .05f);
            Make("Cache_M_LanternGlass", new Color(1f, .78f, .45f), .6f, new Color(2.2f, 1.35f, .55f));
            Make("Cache_M_Daylight", new Color(.75f, .86f, 1f), 0f, new Color(1.5f, 1.75f, 2.1f));
            MakeShaftMaterial();
        }
        var paving = AssetDatabase.LoadAssetAtPath<Material>(Veilroot + "Sunken paving.mat");
        string flagPath = $"{Generated}/Cache_M_Flagstone.mat";
        var flag = AssetDatabase.LoadAssetAtPath<Material>(flagPath);
        if (!flag) { flag = new Material(paving); AssetDatabase.CreateAsset(flag, flagPath); }
        flag.CopyPropertiesFromMaterial(paving);
        flag.SetColor("_BaseColor", paving.GetColor("_BaseColor") * .9f); // 10 % darker than the source paving
        EditorUtility.SetDirty(flag);
        materials["Cache_M_Flagstone"] = flag;
    }

    static void Ensure(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        Ensure(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    static Transform Group(string name, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent ? parent : design, false);
        return go.transform;
    }

    static GameObject Box(string name, Vector3 position, Vector3 size, Material material, bool collider, Transform parent = null, bool local = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent ? parent : design, false);
        go.transform.localPosition = local || !parent ? position : parent.InverseTransformPoint(design.TransformPoint(position));
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }

    static GameObject Primitive(PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material, Transform parent)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position; // parent-local
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }

    static void Collision(string name, Vector3 center, Vector3 size, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.AddComponent<BoxCollider>().size = size;
    }

    static GameObject Prop(string path, string name, Vector3 position, float yaw, float scale, Transform parent, bool addCollider)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!prefab) throw new FileNotFoundException(path);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.transform.position = design.TransformPoint(position);
        go.transform.rotation = design.rotation * Quaternion.Euler(0, yaw, 0);
        go.transform.localScale = Vector3.one * scale;
        if (addCollider) FitBox(go);
        return go;
    }

    static void FitBox(GameObject go)
    {
        bool any = false; var b = new Bounds();
        foreach (var f in go.GetComponentsInChildren<MeshFilter>())
        {
            if (!f.sharedMesh) continue;
            var mb = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = go.transform.InverseTransformPoint(f.transform.TransformPoint(corner));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        if (!any) return;
        var box = go.AddComponent<BoxCollider>();
        box.center = b.center; box.size = Vector3.Scale(b.size, new Vector3(.85f, 1f, .85f));
    }

    static GameObject MeshObject(string name, UnityEngine.Mesh mesh, Material material, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    static void AddLight(string name, Vector3 position, Color color, float intensity, float range, bool shadows, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = color; l.intensity = intensity; l.range = range;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
    }

    static void SaveMeshes()
    {
        string path = Generated + "/Cache_Meshes.asset";
        var holder = AssetDatabase.LoadAssetAtPath<Object>(path);
        if (holder) AssetDatabase.DeleteAsset(path);
        var first = meshes[0];
        AssetDatabase.CreateAsset(first, path);
        foreach (var m in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(m, first);
        AssetDatabase.SaveAssets();
    }

    static UnityEngine.Mesh Register(UnityEngine.Mesh mesh, string name)
    {
        // Double-sided with duplicated vertices (separate normals), so winding never hides a face.
        var v = mesh.vertices; var t = mesh.triangles;
        var v2 = v.Concat(v).ToArray();
        var t2 = t.Concat(Enumerable.Range(0, t.Length / 3).SelectMany(k => new[] { t[k * 3] + v.Length, t[k * 3 + 2] + v.Length, t[k * 3 + 1] + v.Length })).ToArray();
        mesh.Clear(); mesh.vertices = v2; mesh.triangles = t2; mesh.RecalculateNormals();
        mesh.name = name + " " + meshes.Count;
        mesh.RecalculateBounds();
        meshes.Add(mesh);
        return mesh;
    }

    static UnityEngine.Mesh Torus(float radius, float tube, int segments, int sides)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2 / segments;
            var center = new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius);
            for (int j = 0; j <= sides; j++)
            {
                float b = j * Mathf.PI * 2 / sides;
                var normal = Mathf.Cos(b) * center.normalized + Mathf.Sin(b) * Vector3.up;
                v.Add(center + normal * tube); n.Add(normal);
            }
        }
        for (int i = 0; i < segments; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * (sides + 1) + j, b = a + sides + 1;
                t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }
        var mesh = new UnityEngine.Mesh();
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(t, 0);
        return Register(mesh, "Torus");
    }

    // Extrudes a 2D outline (XY plane) toward +Z by depth; the cap is a fan from fanOrigin (outline must be star-shaped around it).
    static UnityEngine.Mesh Extrude(IList<Vector2> outline, float depth, Vector2 fanOrigin, string name)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        int c = v.Count; v.Add(new Vector3(fanOrigin.x, fanOrigin.y, depth));
        int start = v.Count;
        foreach (var p in outline) v.Add(new Vector3(p.x, p.y, depth));
        float area = 0;
        for (int i = 0; i < outline.Count; i++) { var a = outline[i]; var b = outline[(i + 1) % outline.Count]; area += a.x * b.y - b.x * a.y; }
        bool ccw = area > 0;
        for (int i = 0; i < outline.Count; i++)
        {
            int a = start + i, b = start + (i + 1) % outline.Count;
            // Front cap faces +Z toward the viewer.
            if (ccw) t.AddRange(new[] { c, a, b }); else t.AddRange(new[] { c, b, a });
        }
        for (int i = 0; i < outline.Count; i++)
        {
            var a = outline[i]; var b = outline[(i + 1) % outline.Count];
            int s = v.Count;
            v.Add(new Vector3(a.x, a.y, 0)); v.Add(new Vector3(b.x, b.y, 0)); v.Add(new Vector3(b.x, b.y, depth)); v.Add(new Vector3(a.x, a.y, depth));
            if (ccw) t.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 }); else t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
        }
        var mesh = new UnityEngine.Mesh();
        mesh.SetVertices(v); mesh.SetTriangles(t, 0);
        // Flat-shaded look: split normals by recalculating on unshared side quads; cap shares only its own vertices.
        mesh.RecalculateNormals();
        return Register(mesh, name);
    }

    static UnityEngine.Mesh Disc(float radius, int segments, float depth)
    {
        var o = new List<Vector2>();
        for (int i = 0; i < segments; i++) { float a = i * Mathf.PI * 2 / segments; o.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius); }
        return Extrude(o, depth, Vector2.zero, "Disc");
    }

    static UnityEngine.Mesh Ring(float inner, float outer, int segments, float depth)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2 / segments; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
            v.Add(d * inner + Vector3.forward * depth); v.Add(d * outer + Vector3.forward * depth);
            v.Add(d * outer); v.Add(d * outer + Vector3.forward * depth);
        }
        for (int i = 0; i < segments; i++)
        {
            int a = i * 4, b = a + 4;
            t.AddRange(new[] { a, b + 1, b, a, a + 1, b + 1 });       // front face (+Z)
            t.AddRange(new[] { a + 2, b + 2, b + 3, a + 2, b + 3, a + 3 }); // outer rim
        }
        var mesh = new UnityEngine.Mesh();
        mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals();
        return Register(mesh, "Ring");
    }

    // Half annulus in the ZY plane of the room (arch ring on the west face of the vault front wall), thickness along -X.
    static UnityEngine.Mesh ArchRing(float inner, float outer, float thickness, int segments)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI / segments; float z = Mathf.Cos(a), y = Mathf.Sin(a);
            v.Add(new Vector3(-thickness, y * inner, z * inner)); v.Add(new Vector3(-thickness, y * outer, z * outer));
            v.Add(new Vector3(0, y * inner, z * inner)); v.Add(new Vector3(0, y * outer, z * outer));
        }
        for (int i = 0; i < segments; i++)
        {
            int a = i * 4, b = a + 4;
            t.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });             // west face
            t.AddRange(new[] { a, b, b + 2, a, b + 2, a + 2 });             // intrados
            t.AddRange(new[] { a + 1, a + 3, b + 3, a + 1, b + 3, b + 1 }); // extrados
        }
        var mesh = new UnityEngine.Mesh();
        mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals();
        return Register(mesh, "ArchRing");
    }

    // Corner piece between the springline (y 0) and the crown (y 1.1) outside the semicircle, wall thickness .5 along X.
    static UnityEngine.Mesh ArchInfill(int side)
    {
        // Built in the YZ plane as an outline (u = z, v = y), extruded along X by .5 and centred on the wall.
        var outline = new List<Vector2> { new Vector2(side * 1.1f, 1.1f), new Vector2(side * 1.1f, 0) };
        for (int i = 0; i <= 12; i++) { float a = i * Mathf.PI / 2 / 12; outline.Add(new Vector2(side * Mathf.Cos(a) * 1.1f, Mathf.Sin(a) * 1.1f)); }
        var flat = Extrude(outline, .5f, new Vector2(side * 1.1f, 1.1f), "ArchInfill");
        flat.vertices = flat.vertices.Select(p => new Vector3(p.z - .25f, p.y, p.x)).ToArray(); // already double-sided
        flat.RecalculateNormals(); flat.RecalculateBounds();
        return flat;
    }

    static UnityEngine.Mesh EmblemPart(string part, float depth, float scale = 1f)
    {
        var o = new List<Vector2>();
        if (scale != 1f)
        {
            var m = EmblemPart(part, depth);
            m.vertices = m.vertices.Select(p => new Vector3(p.x * scale, p.y * scale, p.z)).ToArray();
            m.RecalculateBounds();
            return m;
        }
        switch (part)
        {
            case "seed":
                for (int i = 0; i < 18; i++) { float a = i * Mathf.PI * 2 / 18; o.Add(new Vector2(Mathf.Cos(a) * .09f, .5f + Mathf.Sin(a) * .11f)); }
                return Extrude(o, depth, new Vector2(0, .5f), "EmblemSeed");
            case "leaf":
                // Pointed leaf from (0,-.08) to (0,.38): two arcs.
                for (int i = 0; i <= 10; i++) { float s = i / 10f; o.Add(new Vector2(Mathf.Sin(s * Mathf.PI) * .17f, Mathf.Lerp(-.08f, .38f, s))); }
                for (int i = 9; i >= 1; i--) { float s = i / 10f; o.Add(new Vector2(-Mathf.Sin(s * Mathf.PI) * .17f, Mathf.Lerp(-.08f, .38f, s))); }
                return Extrude(o, depth, new Vector2(0, .15f), "EmblemLeaf");
            default:
                // Root: a stem dropping into three tapering roots, as one star-shaped outline around (0,-.2).
                o.AddRange(new[] { new Vector2(.035f, -.1f), new Vector2(.05f, -.22f), new Vector2(.4f, -.52f), new Vector2(.36f, -.56f),
                    new Vector2(.03f, -.3f), new Vector2(.03f, -.62f), new Vector2(-.03f, -.62f), new Vector2(-.03f, -.3f),
                    new Vector2(-.36f, -.56f), new Vector2(-.4f, -.52f), new Vector2(-.05f, -.22f), new Vector2(-.035f, -.1f) });
                return Extrude(o, depth, new Vector2(0, -.22f), "EmblemRoot");
        }
    }

    // v02 captures: the v01 cameras plus the door view (Fable 7) and an emblem view from the aisle at 1.6 m eye height.
    internal static string CapturesV02()
    {
        const string output = "Docs/Hub/RoomStories/captures/cache";
        Directory.CreateDirectory(output);
        var theme = RoomStudioTools.ThemeForLevel(1);
        RoomStudioTools.View V(string n, Vector3 e, Vector3 t, float fov, params string[] solved) =>
            new RoomStudioTools.View { name = n, eye = e, target = t, fov = fov, resolvedActions = solved };
        var views = new[]
        {
            V("entrance", new(0, 1.65f, -7f), new(.8f, 1.7f, 3f), 72),
            V("interaction", new(-2.2f, 3.9f, -2.6f), new(-7.6f, 3.4f, 1.0f), 64, "Rope ring ward", "Sealed jar ward"),
            V("payoff", new(.4f, 1.8f, 3.1f), new(7.3f, 1.0f, 3.5f), 64, "Rope ring ward", "Sealed jar ward", "Floor seal ward", "Open chest"),
            V("door", new(-2.6f, 1.65f, 6.0f), new(-8.0f, .9f, 5.9f), 64, "Rope ring ward", "Sealed jar ward", "Floor seal ward"),
            V("emblem", new(.2f, 1.6f, 3.0f), new(3.99f, 4.6f, 3.5f), 55, "Rope ring ward", "Sealed jar ward"),
        };
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Rooms/StudioDrafts/" + Job + "/v02/Studio_Room.prefab");
        var files = RoomStudioTools.Capture(asset, views, output, "raw-v02", false, theme);
        var log = new System.Text.StringBuilder();
        for (int k = 0; k < files.Length; k++)
        {
            var target = Path.Combine(output, $"v02_{views[k].name}.png");
            File.Copy(files[k], target, true); File.Delete(files[k]);
            log.AppendLine(Path.GetFullPath(target));
        }
        return log.ToString();
    }

    // Same cameras before (active room) and after (candidate), Temple theme, Studio capture lighting.
    internal static string Captures(string only = null)
    {
        const string output = "Docs/Hub/RoomStories/captures/cache";
        Directory.CreateDirectory(output);
        var theme = RoomStudioTools.ThemeForLevel(1);
        RoomStudioTools.View V(string n, Vector3 e, Vector3 t, float fov, params string[] solved) =>
            new RoomStudioTools.View { name = n, eye = e, target = t, fov = fov, resolvedActions = solved };
        Vector3 entranceEye = new(0, 1.65f, -7f), entranceTarget = new(.8f, 1.7f, 3f);
        Vector3 interactionEye = new(-2.2f, 3.9f, -2.6f), interactionTarget = new(-7.6f, 3.4f, 1.0f);
        Vector3 payoffEye = new(.4f, 1.8f, 3.1f), payoffTarget = new(7.3f, 1.0f, 3.5f);
        var sets = new (string prefix, string asset, RoomStudioTools.View[] views)[]
        {
            ("before", ActivePrefab, new[] { V("entrance", entranceEye, entranceTarget, 72), V("interaction", interactionEye, interactionTarget, 64),
                V("payoff", payoffEye, payoffTarget, 64, "Cache Latch", "Open chest") }),
            ("after", PrefabPath, new[] { V("entrance", entranceEye, entranceTarget, 72),
                V("interaction", interactionEye, interactionTarget, 64, "Rope ring ward", "Sealed jar ward"),
                V("payoff", payoffEye, payoffTarget, 64, "Rope ring ward", "Sealed jar ward", "Floor seal ward", "Open chest") }),
        };
        var log = new System.Text.StringBuilder();
        foreach (var set in sets)
        {
            if (only != null && only != set.prefix) continue;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(set.asset);
            var files = RoomStudioTools.Capture(asset, set.views, output, "raw-" + set.prefix, false, theme);
            for (int k = 0; k < files.Length; k++)
            {
                var target = Path.Combine(output, $"{set.prefix}_{set.views[k].name}.png");
                File.Copy(files[k], target, true); File.Delete(files[k]);
                log.AppendLine(Path.GetFullPath(target));
            }
        }
        return log.ToString();
    }
}
