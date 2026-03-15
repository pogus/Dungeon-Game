using UnityEditor;
using UnityEngine;
using System.IO;
using System.Linq;

/// <summary>
/// Batch remaps all materials on FBX files in the Simple Temple FBX folder
/// to the specified "New Material" asset.
/// </summary>
public static class BatchMaterialRemapper
{
    private const string FBX_FOLDER_PATH =
        "Assets/From_earlier/bought assets/Simple_Temple_Source_Files/SourceFiles/Fbx";

    private const string MATERIAL_PATH =
        "Assets/From_earlier/bought assets/Simple_Temple_Source_Files/SourceFiles/Fbx/New Material.mat";

    [MenuItem("Tools/Batch Remap Temple FBX Materials")]
    public static void RemapAllFbxMaterials()
    {
        Material targetMaterial = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        if (targetMaterial == null)
        {
            Debug.LogError($"[BatchMaterialRemapper] Target material not found at: {MATERIAL_PATH}");
            return;
        }

        string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { FBX_FOLDER_PATH });
        int remappedCount = 0;
        int skippedCount = 0;

        try
        {
            AssetDatabase.StartAssetEditing();

            foreach (string guid in fbxGuids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!assetPath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                    continue;

                ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                if (importer == null)
                {
                    skippedCount++;
                    continue;
                }

                // Ensure material import is enabled
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

                // Get all embedded material sub-assets from this FBX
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
                    var sourceId = new AssetImporter.SourceAssetIdentifier(internalMat);
                    importer.AddRemap(sourceId, targetMaterial);
                    changed = true;
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                    remappedCount++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        Debug.Log($"[BatchMaterialRemapper] Done! Remapped {remappedCount} FBX files. Skipped {skippedCount}.");
    }
}
