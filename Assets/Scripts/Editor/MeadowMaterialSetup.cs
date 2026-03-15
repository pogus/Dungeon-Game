using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// Creates URP Lit materials for all Polygon Nature Biomes Meadow FBX files
/// and batch-remaps them so the correct textures are visible.
/// </summary>
public static class MeadowMaterialSetup
{
    private const string BASE_PATH =
        "Assets/From_earlier/bought assets/Polygon_NatureBiomes_MeadowForest_SourceFiles_v2/Meadow_Source_Files";

    private const string FBX_FOLDER = BASE_PATH + "/FBX";
    private const string TEXTURES_FOLDER = BASE_PATH + "/Textures";
    private const string MATERIALS_FOLDER = BASE_PATH + "/Materials";

    private const string URP_LIT_SHADER = "Universal Render Pipeline/Lit";

    // Shader property IDs
    private static readonly int BaseMapProp = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
    private static readonly int BumpMapProp = Shader.PropertyToID("_BumpMap");
    private static readonly int SurfaceProp = Shader.PropertyToID("_Surface");
    private static readonly int AlphaClipProp = Shader.PropertyToID("_AlphaClip");
    private static readonly int CutoffProp = Shader.PropertyToID("_Cutoff");
    private static readonly int CullProp = Shader.PropertyToID("_Cull");
    private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
    private static readonly int BlendProp = Shader.PropertyToID("_Blend");
    private static readonly int SrcBlendProp = Shader.PropertyToID("_SrcBlend");
    private static readonly int DstBlendProp = Shader.PropertyToID("_DstBlend");
    private static readonly int ZWriteProp = Shader.PropertyToID("_ZWrite");

    /// <summary>
    /// Material definition describing how to create a URP Lit material.
    /// </summary>
    private struct MaterialDef
    {
        public string Name;
        public string TexturePath;
        public string NormalPath;
        public bool AlphaCutout;
        public bool DoubleSided;
        public bool Transparent;
        public float Smoothness;
    }

    [MenuItem("Tools/Meadow - Create Materials and Remap FBX")]
    public static void CreateMaterialsAndRemap()
    {
        var defs = BuildMaterialDefinitions();

        // Phase 0: Fix normal map import settings
        FixNormalMapImportSettings(defs);

        if (!AssetDatabase.IsValidFolder(MATERIALS_FOLDER))
        {
            AssetDatabase.CreateFolder(BASE_PATH, "Materials");
        }

        // Phase 1: Create all URP Lit materials
        var createdMaterials = new Dictionary<string, Material>();
        int createdCount = 0;

        foreach (MaterialDef def in defs)
        {
            string matPath = $"{MATERIALS_FOLDER}/{def.Name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

            if (mat == null)
            {
                mat = CreateURPLitMaterial(def);
                AssetDatabase.CreateAsset(mat, matPath);
                createdCount++;
            }

            createdMaterials[def.Name] = mat;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[MeadowMaterialSetup] Created {createdCount} new materials in {MATERIALS_FOLDER}");

        // Phase 2: Remap all FBX files
        RemapAllFbx(createdMaterials);
    }

    /// <summary>
    /// Ensures all referenced normal map textures are imported with textureType = NormalMap.
    /// </summary>
    private static void FixNormalMapImportSettings(List<MaterialDef> defs)
    {
        var normalPaths = defs
            .Where(d => !string.IsNullOrEmpty(d.NormalPath))
            .Select(d => d.NormalPath)
            .Distinct()
            .ToList();

        int fixedCount = 0;

        foreach (string path in normalPaths)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;

            if (importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
                fixedCount++;
            }
        }

        if (fixedCount > 0)
        {
            Debug.Log($"[MeadowMaterialSetup] Fixed {fixedCount} normal map import settings.");
        }
    }

    /// <summary>
    /// Builds the full list of material definitions with texture and render mode mappings.
    /// </summary>
    private static List<MaterialDef> BuildMaterialDefinitions()
    {
        string tex = TEXTURES_FOLDER;
        var defs = new List<MaterialDef>();

        // --- Main atlas material (opaque props, buildings, small rocks, etc.) ---
        defs.Add(new MaterialDef
        {
            Name = "PolygonNatureBiomesMeadow_Mat_01",
            TexturePath = $"{tex}/PolygonNatureBiomes_Meadow_Texture_01.png",
            NormalPath = $"{tex}/Normals/PolygonNatureBiomes_Normal_01.png",
            Smoothness = 0.15f
        });

        // --- NoWind variant (same texture, opaque, used for gates, stonewalls, lillies) ---
        defs.Add(new MaterialDef
        {
            Name = "NoWind_Mat_01",
            TexturePath = $"{tex}/PolygonNatureBiomes_Meadow_Texture_01.png",
            NormalPath = $"{tex}/Normals/PolygonNatureBiomes_Normal_01.png",
            Smoothness = 0.15f
        });

        // --- Saturated base material (wildflowers LOD0/1) ---
        defs.Add(new MaterialDef
        {
            Name = "BASEMat_02_Saturated",
            TexturePath = $"{tex}/PolygonNatureBiomes_Meadow_Texture_01_Saturated.png",
            NormalPath = $"{tex}/Normals/PolygonNatureBiomes_Normal_01.png",
            Smoothness = 0.15f
        });

        // --- Tree materials (alpha cutout, double-sided for leaves) ---
        defs.Add(new MaterialDef
        {
            Name = "Tree_Mat_01",
            TexturePath = $"{tex}/PolygonNatureBiomes_Meadow_Texture_01.png",
            NormalPath = $"{tex}/Normals/PolygonNatureBiomes_Normal_01.png",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.1f
        });

        defs.Add(new MaterialDef
        {
            Name = "Tree_Mat_01_Small",
            TexturePath = $"{tex}/PolygonNatureBiomes_Meadow_Texture_01.png",
            NormalPath = $"{tex}/Normals/PolygonNatureBiomes_Normal_01.png",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.1f
        });

        defs.Add(new MaterialDef
        {
            Name = "Tree_Mat_03",
            TexturePath = $"{tex}/PolygonNatureBiomes_Meadow_Texture_01.png",
            NormalPath = $"{tex}/Normals/PolygonNatureBiomes_Normal_01.png",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.1f
        });

        defs.Add(new MaterialDef
        {
            Name = "Tree_Birch_Mat_01",
            TexturePath = $"{tex}/Plants/Birch_Trunk_Texture.png",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.1f
        });

        // --- Branch materials (alpha cutout, double-sided) ---
        defs.Add(new MaterialDef
        {
            Name = "Branches_01",
            TexturePath = $"{tex}/Plants/Branches_01.tga",
            NormalPath = $"{tex}/Normals/CreeperMat_01_Normals.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.1f
        });

        defs.Add(new MaterialDef
        {
            Name = "Branches_02",
            TexturePath = $"{tex}/Plants/Branches_02.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.1f
        });

        // --- Grass materials (alpha cutout, double-sided) ---
        defs.Add(new MaterialDef
        {
            Name = "Grass_Tall_Mat_01",
            TexturePath = $"{tex}/Plants/Grass_01.tga",
            NormalPath = $"{tex}/Normals/Grass_01_Normals.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        defs.Add(new MaterialDef
        {
            Name = "Grass_Med_Mat_01",
            TexturePath = $"{tex}/Plants/Grass_Mid_01.tga",
            NormalPath = $"{tex}/Normals/Grass_Mid_01_Normals.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        defs.Add(new MaterialDef
        {
            Name = "Grass_Short_Mat_01",
            TexturePath = $"{tex}/Plants/Grass_Short_01.tga",
            NormalPath = $"{tex}/Normals/Grass_Short_01_Normals.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        defs.Add(new MaterialDef
        {
            Name = "Grass_Mat_01",
            TexturePath = $"{tex}/Plants/Grass_01.tga",
            NormalPath = $"{tex}/Normals/Grass_01_Normals.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        // --- Ground cover (alpha cutout, double-sided) ---
        defs.Add(new MaterialDef
        {
            Name = "Ground_Cover_Mat_01",
            TexturePath = $"{tex}/Plants/GroundCover_01.tga",
            NormalPath = $"{tex}/Normals/GroundCover_01_Normals.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        // --- Rock / terrain (opaque) ---
        defs.Add(new MaterialDef
        {
            Name = "Rock_Grass_Triplanar_Meadow_01",
            TexturePath = $"{tex}/PolygonNatureBiomes_Meadow_Texture_01.png",
            NormalPath = $"{tex}/Normals/PolygonNatureBiomes_Normal_01.png",
            Smoothness = 0.2f
        });

        // --- Crop field (alpha cutout, double-sided) ---
        defs.Add(new MaterialDef
        {
            Name = "CropField_01",
            TexturePath = $"{tex}/Plants/CropField_01.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        // --- Flowers ---
        defs.Add(new MaterialDef
        {
            Name = "Flowers_Flat_Mat_01",
            TexturePath = $"{tex}/Plants/FlowersFlat_01.tga",
            NormalPath = $"{tex}/Normals/FlowersFlat_01_Normals.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        defs.Add(new MaterialDef
        {
            Name = "Flowers_Field_Variation",
            TexturePath = $"{tex}/Plants/Flowers_01.tga",
            NormalPath = $"{tex}/Normals/Flowers_01_Normals.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        // --- Wildflowers (alpha cutout, double-sided) ---
        defs.Add(new MaterialDef
        {
            Name = "WildFlowers_01",
            TexturePath = $"{tex}/Plants/WildFlowers_01.tga",
            NormalPath = $"{tex}/Normals/WildFlowers_01_Normals.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        defs.Add(new MaterialDef
        {
            Name = "WildFlowers_02",
            TexturePath = $"{tex}/Plants/WildFlowers_02.tga",
            NormalPath = $"{tex}/Normals/WildFlowers_02_Normals.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        defs.Add(new MaterialDef
        {
            Name = "WildFlowers_03",
            TexturePath = $"{tex}/Plants/WildFlowers_03.tga",
            NormalPath = $"{tex}/Normals/WildFlowers_03_Normal.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        // --- Sunflowers (alpha cutout, double-sided) ---
        defs.Add(new MaterialDef
        {
            Name = "Sunflowers_Mat_01",
            TexturePath = $"{tex}/PolygonNatureBiomes_Meadow_Texture_01.png",
            NormalPath = $"{tex}/Normals/PolygonNatureBiomes_Normal_01.png",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        // --- Lilypads ---
        defs.Add(new MaterialDef
        {
            Name = "Mat_Lillies_01",
            TexturePath = $"{tex}/Plants/LillyPads_Medows_01.tga",
            NormalPath = $"{tex}/Normals/LillyPads_Meadows_Normals_01.png",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.3f
        });

        // --- Kite (uses main texture) ---
        defs.Add(new MaterialDef
        {
            Name = "Kite_Mat_01",
            TexturePath = $"{tex}/PolygonNatureBiomes_Meadow_Texture_01.png",
            Smoothness = 0.1f
        });

        // --- Rapeseed / Wheat / Reeds (alpha cutout, double-sided) ---
        defs.Add(new MaterialDef
        {
            Name = "Rapeseed_Mat_01",
            TexturePath = $"{tex}/Plants/Wheat_01.tga",
            NormalPath = $"{tex}/Normals/Wheat_01_Normals.tga",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        // --- LOD Card materials (alpha cutout, double-sided) ---
        AddCardMaterial(defs, "Card_Sunflower_01", "LOD_Cards/Sunflower_01.tga", "LOD_Cards/Sunflower_01_Normals.tga");
        AddCardMaterial(defs, "Card_Tree_Birch_01", "LOD_Cards/treeBirch_01.tga", "LOD_Cards/treeBirch_01_Normals.tga");
        AddCardMaterial(defs, "Card_Tree_Birch_02", "LOD_Cards/treeBirch_02.tga", "LOD_Cards/treeBirch_02_Normals.tga");
        AddCardMaterial(defs, "Card_Tree_Birch_03", "LOD_Cards/treeBirch_03.tga", "LOD_Cards/treeBirch_03_Normals.tga");
        AddCardMaterial(defs, "Card_Tree_Fruit_01", "LOD_Cards/treeFruit_01.tga", "LOD_Cards/treeFruit_01_Normals.tga");
        AddCardMaterial(defs, "Card_Tree_Fruit_02", "LOD_Cards/treeFruit_02.tga", "LOD_Cards/treeFruit_02_Normals.tga");
        AddCardMaterial(defs, "Card_Tree_Fruit_03", "LOD_Cards/treeFruit_03.tga", "LOD_Cards/treeFruit_03_Normals.tga");
        AddCardMaterial(defs, "Card_Tree_Meadow_01", "LOD_Cards/treeMeadow_01.tga", "LOD_Cards/treeMeadow_01_Normals.tga");
        AddCardMaterial(defs, "Card_Tree_Meadow_02", "LOD_Cards/treeMeadow_02.tga", "LOD_Cards/treeMeadow_02_Normals.tga");

        // --- Cloud / Fog (transparent) ---
        defs.Add(new MaterialDef
        {
            Name = "Cloud_Mat_01",
            TexturePath = $"{tex}/Core/White.png",
            Transparent = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        defs.Add(new MaterialDef
        {
            Name = "Fog_01",
            TexturePath = $"{tex}/Core/White.png",
            Transparent = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        // --- Skybox ---
        defs.Add(new MaterialDef
        {
            Name = "Skybox_Mat_01",
            TexturePath = $"{tex}/Core/Gradient 1.png",
            DoubleSided = true,
            Smoothness = 0.0f
        });

        // --- Water (transparent, double-sided) ---
        defs.Add(new MaterialDef
        {
            Name = "Water_River_01",
            TexturePath = $"{tex}/Core/White.png",
            NormalPath = $"{tex}/Core/WaterNormals_01.png",
            Transparent = true,
            DoubleSided = true,
            Smoothness = 0.9f
        });

        defs.Add(new MaterialDef
        {
            Name = "Water_Mat_01",
            TexturePath = $"{tex}/Core/White.png",
            NormalPath = $"{tex}/Core/WaterNormals_01.png",
            Transparent = true,
            DoubleSided = true,
            Smoothness = 0.9f
        });

        // --- FX materials (transparent) ---
        defs.Add(new MaterialDef
        {
            Name = "Circle_Transparent_Mat_01",
            TexturePath = $"{tex}/Core/White.png",
            Transparent = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        defs.Add(new MaterialDef
        {
            Name = "Circle_Cutout_Mat",
            TexturePath = $"{tex}/Core/White.png",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });

        return defs;
    }

    private static void AddCardMaterial(List<MaterialDef> defs, string name, string texSubPath, string normalSubPath)
    {
        defs.Add(new MaterialDef
        {
            Name = name,
            TexturePath = $"{TEXTURES_FOLDER}/{texSubPath}",
            NormalPath = $"{TEXTURES_FOLDER}/{normalSubPath}",
            AlphaCutout = true,
            DoubleSided = true,
            Smoothness = 0.0f
        });
    }

    /// <summary>
    /// Creates a URP Lit material from the given definition.
    /// </summary>
    private static Material CreateURPLitMaterial(MaterialDef def)
    {
        Shader shader = Shader.Find(URP_LIT_SHADER);
        if (shader == null)
        {
            Debug.LogError("[MeadowMaterialSetup] URP Lit shader not found.");
            return new Material(Shader.Find("Standard"));
        }

        var mat = new Material(shader);
        mat.name = def.Name;

        // Base texture
        if (!string.IsNullOrEmpty(def.TexturePath))
        {
            var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(def.TexturePath);
            if (baseTex != null)
            {
                mat.SetTexture(BaseMapProp, baseTex);
            }
            else
            {
                Debug.LogWarning($"[MeadowMaterialSetup] Texture not found: {def.TexturePath}");
            }
        }

        // Normal map
        if (!string.IsNullOrEmpty(def.NormalPath))
        {
            var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(def.NormalPath);
            if (normalTex != null)
            {
                mat.SetTexture(BumpMapProp, normalTex);
                mat.EnableKeyword("_NORMALMAP");
            }
        }

        mat.SetColor(BaseColorProp, Color.white);
        mat.SetFloat(SmoothnessProp, def.Smoothness);

        // Rendering mode
        if (def.Transparent)
        {
            mat.SetFloat(SurfaceProp, 1); // Transparent
            mat.SetFloat(BlendProp, 0);   // Alpha blend
            mat.SetFloat(SrcBlendProp, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat(DstBlendProp, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat(ZWriteProp, 0);
            mat.SetFloat(AlphaClipProp, 0);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        else if (def.AlphaCutout)
        {
            mat.SetFloat(SurfaceProp, 0); // Opaque
            mat.SetFloat(AlphaClipProp, 1);
            mat.SetFloat(CutoffProp, 0.5f);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.EnableKeyword("_ALPHATEST_ON");
        }
        else
        {
            mat.SetFloat(SurfaceProp, 0); // Opaque
            mat.SetFloat(AlphaClipProp, 0);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            mat.SetOverrideTag("RenderType", "Opaque");
        }

        // Culling
        if (def.DoubleSided)
        {
            mat.SetFloat(CullProp, (float)UnityEngine.Rendering.CullMode.Off);
        }
        else
        {
            mat.SetFloat(CullProp, (float)UnityEngine.Rendering.CullMode.Back);
        }

        return mat;
    }

    /// <summary>
    /// Resolves an internal FBX material name to the correct URP material
    /// by checking both exact match and texture-based detection, then pattern matching.
    /// </summary>
    private static Material ResolveMaterial(
        Material internalMat,
        string fbxFileName,
        Dictionary<string, Material> materialLookup)
    {
        string matName = internalMat.name;

        // 1. Exact match against our created materials
        if (materialLookup.TryGetValue(matName, out Material exactMatch))
            return exactMatch;

        // 2. Texture-based detection: check what texture the embedded material references
        Material texMatch = ResolveByTexture(internalMat, materialLookup);
        if (texMatch != null)
            return texMatch;

        // 3. Pattern matching based on the internal material name
        Material patternMatch = ResolveByNamePattern(matName, fbxFileName, materialLookup);
        if (patternMatch != null)
            return patternMatch;

        // 4. Context matching based on the FBX file name
        Material contextMatch = ResolveByFbxName(fbxFileName, materialLookup);
        return contextMatch;
    }

    /// <summary>
    /// Checks the embedded material's texture references to determine the correct URP material.
    /// </summary>
    private static Material ResolveByTexture(Material internalMat, Dictionary<string, Material> materialLookup)
    {
        // Check common texture property names used by the standard shader during FBX import
        string[] texProps = { "_MainTex", "_BaseMap", "_BaseColorMap" };

        foreach (string prop in texProps)
        {
            if (!internalMat.HasProperty(prop)) continue;

            Texture tex = internalMat.GetTexture(prop);
            if (tex == null) continue;

            string texName = tex.name.ToLowerInvariant();

            // Match texture name to our materials
            if (texName.Contains("meadow_texture_01_saturated"))
                return GetMat(materialLookup, "BASEMat_02_Saturated");
            if (texName.Contains("meadow_texture_01") || texName.Contains("meadow_texture"))
                return GetMat(materialLookup, "PolygonNatureBiomesMeadow_Mat_01");
            if (texName.Contains("grass_01") && !texName.Contains("mid") && !texName.Contains("short"))
                return GetMat(materialLookup, "Grass_Tall_Mat_01");
            if (texName.Contains("grass_mid"))
                return GetMat(materialLookup, "Grass_Mid_01");
            if (texName.Contains("grass_short"))
                return GetMat(materialLookup, "Grass_Short_Mat_01");
            if (texName.Contains("branches_02"))
                return GetMat(materialLookup, "Branches_02");
            if (texName.Contains("branches_01"))
                return GetMat(materialLookup, "Branches_01");
            if (texName.Contains("groundcover"))
                return GetMat(materialLookup, "Ground_Cover_Mat_01");
            if (texName.Contains("cropfield"))
                return GetMat(materialLookup, "CropField_01");
            if (texName.Contains("flowersflat"))
                return GetMat(materialLookup, "Flowers_Flat_Mat_01");
            if (texName.Contains("flowers_01") || texName.Contains("flowers_field"))
                return GetMat(materialLookup, "Flowers_Field_Variation");
            if (texName.Contains("wildflowers_03"))
                return GetMat(materialLookup, "WildFlowers_03");
            if (texName.Contains("wildflowers_02"))
                return GetMat(materialLookup, "WildFlowers_02");
            if (texName.Contains("wildflowers_01"))
                return GetMat(materialLookup, "WildFlowers_01");
            if (texName.Contains("lillypads") || texName.Contains("lillypad"))
                return GetMat(materialLookup, "Mat_Lillies_01");
            if (texName.Contains("birch"))
                return GetMat(materialLookup, "Tree_Birch_Mat_01");
            if (texName.Contains("sunflower"))
                return GetMat(materialLookup, "Sunflowers_Mat_01");
            if (texName.Contains("wheat"))
                return GetMat(materialLookup, "Rapeseed_Mat_01");
        }

        return null;
    }

    /// <summary>
    /// Matches internal material names by pattern to the correct URP material.
    /// These are raw names from the 3D modeling software (Maya, etc.).
    /// </summary>
    private static Material ResolveByNamePattern(string matName, string fbxFileName, Dictionary<string, Material> materialLookup)
    {
        string lower = matName.ToLowerInvariant();

        // Grass shaders
        if (lower.StartsWith("grassshd") || lower.StartsWith("pasted__grassshd"))
            return GetMat(materialLookup, "Grass_Tall_Mat_01");

        // Ground cover shaders
        if (lower.StartsWith("pasted__groundcovershd"))
            return GetMat(materialLookup, "Ground_Cover_Mat_01");

        // Flower shaders
        if (lower.StartsWith("flowershd"))
            return GetMat(materialLookup, "Flowers_Field_Variation");

        // Sunflower shader
        if (lower.StartsWith("pasted__sunflowershd") || lower == "sunflowershd")
            return GetMat(materialLookup, "Sunflowers_Mat_01");

        // Tree branch materials
        if (lower.StartsWith("tomtreegeneric"))
            return GetMat(materialLookup, "Branches_01");

        // Nature/NatureSHD patterns (main atlas material)
        if (lower.StartsWith("natureshd") || lower == "nature" ||
            (lower.StartsWith("nature") && !lower.StartsWith("nature_base")))
            return GetMat(materialLookup, "PolygonNatureBiomesMeadow_Mat_01");

        // Nature_Base_Mat patterns (main atlas material)
        if (lower.StartsWith("nature_base_mat"))
            return GetMat(materialLookup, "PolygonNatureBiomesMeadow_Mat_01");

        // Explorer_MAT patterns (main atlas material)
        if (lower.StartsWith("explorer_mat"))
            return GetMat(materialLookup, "PolygonNatureBiomesMeadow_Mat_01");

        // Lambert patterns (generic Maya defaults - map to main atlas)
        if (lower.StartsWith("lambert"))
            return GetMat(materialLookup, "PolygonNatureBiomesMeadow_Mat_01");

        // Blinn patterns (generic Maya defaults)
        if (lower.StartsWith("blinn"))
            return GetMat(materialLookup, "PolygonNatureBiomesMeadow_Mat_01");

        // Castle shader
        if (lower.StartsWith("castleshd"))
            return GetMat(materialLookup, "PolygonNatureBiomesMeadow_Mat_01");

        // Butterfly
        if (lower == "butterfly")
            return GetMat(materialLookup, "PolygonNatureBiomesMeadow_Mat_01");

        return null;
    }

    /// <summary>
    /// Fallback: uses the FBX file name to guess the best material.
    /// </summary>
    private static Material ResolveByFbxName(string fbxFileName, Dictionary<string, Material> materialLookup)
    {
        string lower = fbxFileName.ToLowerInvariant();

        if (lower.Contains("grass_tall") || lower.Contains("grass_bush") || lower.Contains("grass_large"))
            return GetMat(materialLookup, "Grass_Tall_Mat_01");
        if (lower.Contains("grass_med"))
            return GetMat(materialLookup, "Grass_Med_Mat_01");
        if (lower.Contains("grass_short"))
            return GetMat(materialLookup, "Grass_Short_Mat_01");
        if (lower.Contains("grass"))
            return GetMat(materialLookup, "Grass_Mat_01");
        if (lower.Contains("tree_birch"))
            return GetMat(materialLookup, "Tree_Birch_Mat_01");
        if (lower.Contains("tree_meadow"))
            return GetMat(materialLookup, "Tree_Mat_03");
        if (lower.Contains("tree_fruit"))
            return GetMat(materialLookup, "Tree_Mat_01");
        if (lower.Contains("tree"))
            return GetMat(materialLookup, "Tree_Mat_01");
        if (lower.Contains("wildflower"))
            return GetMat(materialLookup, "WildFlowers_01");
        if (lower.Contains("sunflower"))
            return GetMat(materialLookup, "Sunflowers_Mat_01");
        if (lower.Contains("flower"))
            return GetMat(materialLookup, "Flowers_Flat_Mat_01");
        if (lower.Contains("ground_cover"))
            return GetMat(materialLookup, "Ground_Cover_Mat_01");
        if (lower.Contains("crop") || lower.Contains("wheat") || lower.Contains("rapeseed"))
            return GetMat(materialLookup, "CropField_01");
        if (lower.Contains("rock") || lower.Contains("cliff") || lower.Contains("mound"))
            return GetMat(materialLookup, "Rock_Grass_Triplanar_Meadow_01");
        if (lower.Contains("lillies") || lower.Contains("lily") || lower.Contains("lilly"))
            return GetMat(materialLookup, "Mat_Lillies_01");
        if (lower.Contains("cloud"))
            return GetMat(materialLookup, "Cloud_Mat_01");
        if (lower.Contains("fog"))
            return GetMat(materialLookup, "Fog_01");
        if (lower.Contains("water"))
            return GetMat(materialLookup, "Water_Mat_01");
        if (lower.Contains("skydome"))
            return GetMat(materialLookup, "Skybox_Mat_01");
        if (lower.Contains("rain") || lower.Contains("snow"))
            return GetMat(materialLookup, "Circle_Transparent_Mat_01");
        if (lower.Contains("stonewall") || lower.Contains("gate"))
            return GetMat(materialLookup, "NoWind_Mat_01");

        // Default fallback: main atlas material
        return GetMat(materialLookup, "PolygonNatureBiomesMeadow_Mat_01");
    }

    private static Material GetMat(Dictionary<string, Material> lookup, string name)
    {
        lookup.TryGetValue(name, out Material mat);
        return mat;
    }

    /// <summary>
    /// Remaps all FBX files in the FBX folder (and subfolders) to use the created materials.
    /// </summary>
    private static void RemapAllFbx(Dictionary<string, Material> materialLookup)
    {
        string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { FBX_FOLDER });
        int remappedCount = 0;
        int skippedCount = 0;
        var unmatchedMaterials = new HashSet<string>();

        foreach (string guid in fbxGuids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (!assetPath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                continue;

            string fbxFileName = Path.GetFileNameWithoutExtension(assetPath);

            ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (importer == null)
            {
                skippedCount++;
                continue;
            }

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            var internalMaterials = subAssets
                .Where(a => a is Material)
                .Cast<Material>()
                .ToArray();

            if (internalMaterials.Length == 0)
            {
                skippedCount++;
                continue;
            }

            bool changed = false;
            foreach (Material internalMat in internalMaterials)
            {
                Material targetMat = ResolveMaterial(internalMat, fbxFileName, materialLookup);

                if (targetMat != null)
                {
                    var sourceId = new AssetImporter.SourceAssetIdentifier(internalMat);
                    importer.AddRemap(sourceId, targetMat);
                    changed = true;
                }
                else
                {
                    unmatchedMaterials.Add($"{internalMat.name} (in {fbxFileName})");
                }
            }

            if (changed)
            {
                importer.SaveAndReimport();
                remappedCount++;
            }
        }

        Debug.Log($"[MeadowMaterialSetup] Remapped {remappedCount} FBX files. Skipped {skippedCount}.");

        if (unmatchedMaterials.Count > 0)
        {
            Debug.LogWarning(
                $"[MeadowMaterialSetup] {unmatchedMaterials.Count} material(s) could not be resolved:\n  " +
                string.Join("\n  ", unmatchedMaterials.OrderBy(n => n)));
        }
    }
}
