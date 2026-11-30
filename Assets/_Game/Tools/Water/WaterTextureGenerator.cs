#if UNITY_EDITOR // editor-only tool: keep it out of player builds
using UnityEngine;
using UnityEditor;
using System.IO;

/// <summary>
/// Editor utility for generating procedural water textures (foam noise, water normals).
/// Accessible via Tools/Water menu or the Water Painter window.
/// </summary>
public static class WaterTextureGenerator
{
    private const int DEFAULT_SIZE = 256;
    private const string WATER_FOLDER = "Assets/_Game/Tools/Water";

    /// <summary>
    /// Generates a tileable foam noise texture and saves it as PNG.
    /// </summary>
    [MenuItem("Tools/Water/Generate Foam Texture")]
    public static void GenerateFoamTextureMenu()
    {
        GenerateAndSaveFoamTexture($"{WATER_FOLDER}/FoamNoise.png");
    }

    /// <summary>
    /// Generates a tileable water normal map and saves it as PNG.
    /// </summary>
    [MenuItem("Tools/Water/Generate Water Normal Texture")]
    public static void GenerateWaterNormalMenu()
    {
        GenerateAndSaveNormalTexture($"{WATER_FOLDER}/WaterNormal.png");
    }

    /// <summary>
    /// Creates a layered Perlin noise foam texture with alpha transparency.
    /// Multiple octaves produce natural-looking foam patterns.
    /// </summary>
    public static void GenerateAndSaveFoamTexture(string assetPath, int size = DEFAULT_SIZE)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Layer multiple noise octaves for natural foam look
                float n1 = Mathf.PerlinNoise(x * 0.03f, y * 0.03f);
                float n2 = Mathf.PerlinNoise(x * 0.08f + 50f, y * 0.08f + 50f);
                float n3 = Mathf.PerlinNoise(x * 0.15f + 150f, y * 0.15f + 150f);
                float n4 = Mathf.PerlinNoise(x * 0.25f + 300f, y * 0.25f + 300f);

                float combined = n1 * 0.4f + n2 * 0.3f + n3 * 0.2f + n4 * 0.1f;
                combined = Mathf.Pow(combined, 0.5f); // brighten highlights

                // Foam: white/cyan tones with noise-based alpha
                float alpha = Mathf.Clamp01(combined * 1.8f - 0.2f);
                float tint = 0.95f + combined * 0.05f;
                tex.SetPixel(x, y, new Color(tint, tint, 1f, alpha));
            }
        }

        tex.Apply();
        SaveTextureAsPNG(tex, assetPath);
        Object.DestroyImmediate(tex);

        // Configure import settings for transparency
        ConfigureTextureImport(assetPath, isNormalMap: false);

        Debug.Log($"[WaterTextureGenerator] Generated foam texture at {assetPath}");
    }

    /// <summary>
    /// Creates a tileable water normal map from layered Perlin noise.
    /// Uses finite differences on a height field to compute normals.
    /// </summary>
    public static void GenerateAndSaveNormalTexture(string assetPath, int size = DEFAULT_SIZE, float scale = 8f)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);

        // Generate a tileable height field
        float[,] heights = new float[size, size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float n1 = Mathf.PerlinNoise(x * scale / size, y * scale / size);
                float n2 = Mathf.PerlinNoise(x * scale * 2f / size + 100f, y * scale * 2f / size + 100f);
                float n3 = Mathf.PerlinNoise(x * scale * 4f / size + 200f, y * scale * 4f / size + 200f);
                heights[x, y] = n1 * 0.6f + n2 * 0.3f + n3 * 0.1f;
            }
        }

        // Compute normals from height differences (wrapping for tileability)
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float hL = heights[(x - 1 + size) % size, y];
                float hR = heights[(x + 1) % size, y];
                float hD = heights[x, (y - 1 + size) % size];
                float hU = heights[x, (y + 1) % size];

                Vector3 normal = new Vector3(hL - hR, hD - hU, 0.5f).normalized;

                // Encode normal to color space (0-1 range)
                tex.SetPixel(x, y, new Color(
                    normal.x * 0.5f + 0.5f,
                    normal.y * 0.5f + 0.5f,
                    normal.z * 0.5f + 0.5f,
                    1f));
            }
        }

        tex.Apply();
        SaveTextureAsPNG(tex, assetPath);
        Object.DestroyImmediate(tex);

        // Configure import settings as normal map
        ConfigureTextureImport(assetPath, isNormalMap: true);

        Debug.Log($"[WaterTextureGenerator] Generated normal texture at {assetPath}");
    }

    private static void SaveTextureAsPNG(Texture2D tex, string assetPath)
    {
        byte[] pngData = tex.EncodeToPNG();
        string fullPath = Path.Combine(Application.dataPath, assetPath.Replace("Assets/", ""));

        string directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllBytes(fullPath, pngData);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
    }

    private static void ConfigureTextureImport(string assetPath, bool isNormalMap)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null) return;

        importer.textureType = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Bilinear;

        if (!isNormalMap)
        {
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
        }

        importer.SaveAndReimport();
    }
}
#endif
