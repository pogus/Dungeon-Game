using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Simple tool to unify visual style across scene or selected objects.
/// Applies a consistent shader and color palette to all materials.
/// Access via Tools ? Reliquary ? Visual Style Manager.
/// 
/// Features:
/// - Processes ALL children (materials anywhere in hierarchy)
/// - Detects and preserves custom/animated shaders
/// - Backup system with restore functionality
/// - Clear failure reporting
/// </summary>
public class VisualStyleManager : EditorWindow
{
    private StyleMode styleMode = StyleMode.Toon;
    private ColorPalette colorPalette = ColorPalette.Neutral;
    private bool enableOutline = true;
    private float outlineThickness = 0.02f;
    private int celShadingBands = 3;
    
    // Custom palette editor
    private Color customTint = Color.white;
    private Color customOutlineColor = Color.black;
    private bool customUseEmission = false;
    private Color customEmissionColor = Color.black;

    private Vector2 scrollPos;
    private List<string> processLog = new List<string>();
    private int successCount = 0;
    private int failureCount = 0;
    private int skippedCount = 0;

    // Material backup system (persistent across sessions)
    private static Dictionary<EntityId, MaterialBackup> materialBackups = new Dictionary<EntityId, MaterialBackup>();

    [System.Serializable]
    private struct MaterialBackup
    {
        public string ShaderName;
        public string TexturePath;
        public Color BaseColor;
        public string MaterialPath;
    }

    private enum StyleMode
    {
        Realistic,
        Toon,
        Flat,
        Posterized,  // Anime/cartoon style with reduced colors
        Sketch       // High contrast, minimal shading
    }

    private enum ColorPalette
    {
        Neutral,
        Warm,
        Cool,
        Forest,
        Ice,
        Lava,
        Cyberpunk,
        Desert,
        Ocean,
        Sunset,
        Monochrome,
        Pastel,
        Neon,
        Custom  // User-defined palette
    }

    [MenuItem("Tools/Reliquary/Visual Style Manager")]
    private static void ShowWindow()
    {
        VisualStyleManager window = GetWindow<VisualStyleManager>("Visual Style");
        window.minSize = new Vector2(420, 580);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Visual Style Manager", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Unify visual style by applying a consistent shader and color palette.\n" +
            "Works on entire scene or selected objects (including all children).",
            MessageType.Info);
        EditorGUILayout.Space(4);

        DrawStyleSettings();
        DrawActionButtons();
        DrawResultsLog();
    }

    private void DrawStyleSettings()
    {
        EditorGUILayout.LabelField("Style Settings", EditorStyles.miniBoldLabel);

        styleMode = (StyleMode)EditorGUILayout.EnumPopup("Rendering Style", styleMode);
        
        // Show description for each style
        string styleDesc = styleMode switch
        {
            StyleMode.Realistic => "Smooth lighting with gradients",
            StyleMode.Toon => "Cel-shaded with color bands",
            StyleMode.Flat => "No shading, flat colors only",
            StyleMode.Posterized => "Anime-style with reduced color palette",
            StyleMode.Sketch => "High contrast, minimal detail",
            _ => ""
        };
        if (!string.IsNullOrEmpty(styleDesc))
        {
            EditorGUILayout.HelpBox(styleDesc, MessageType.None);
        }

        colorPalette = (ColorPalette)EditorGUILayout.EnumPopup("Color Palette", colorPalette);

        EditorGUILayout.Space(4);

        // Custom palette editor
        if (colorPalette == ColorPalette.Custom)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.LabelField("Custom Palette", EditorStyles.miniBoldLabel);
            customTint = EditorGUILayout.ColorField("Color Tint", customTint);
            customOutlineColor = EditorGUILayout.ColorField("Outline Color", customOutlineColor);
            customUseEmission = EditorGUILayout.Toggle("Use Emission", customUseEmission);
            if (customUseEmission)
            {
                customEmissionColor = EditorGUILayout.ColorField("Emission Color", customEmissionColor);
            }
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        enableOutline = EditorGUILayout.Toggle("Enable Outlines", enableOutline);
        if (enableOutline)
        {
            EditorGUI.indentLevel++;
            outlineThickness = EditorGUILayout.Slider("Outline Thickness", outlineThickness, 0.001f, 0.1f);
            EditorGUI.indentLevel--;
        }

        if (styleMode == StyleMode.Toon || styleMode == StyleMode.Posterized)
        {
            celShadingBands = EditorGUILayout.IntSlider("Cel Shading Bands", celShadingBands, 2, 8);
        }

        EditorGUILayout.Space(4);
    }

    private void DrawActionButtons()
    {
        EditorGUILayout.LabelField("Actions", EditorStyles.miniBoldLabel);

        if (GUILayout.Button("Apply to Entire Scene", GUILayout.Height(36)))
        {
            ApplyToScene();
        }

        EditorGUILayout.Space(2);

        EditorGUI.BeginDisabledGroup(Selection.gameObjects.Length == 0);
        if (GUILayout.Button($"Apply to Selection + Children ({CountRenderersInSelection()} renderers)", GUILayout.Height(32)))
        {
            ApplyToSelection();
        }
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.Space(6);

        EditorGUILayout.LabelField("Restore", EditorStyles.miniBoldLabel);
        
        EditorGUI.BeginDisabledGroup(materialBackups.Count == 0);
        if (GUILayout.Button($"Restore All Original Materials ({materialBackups.Count} backed up)", GUILayout.Height(32)))
        {
            RestoreAllMaterials();
        }
        EditorGUI.EndDisabledGroup();

        if (materialBackups.Count > 0)
        {
            EditorGUILayout.HelpBox($"{materialBackups.Count} materials have backups and can be restored.", MessageType.Info);
        }
        
        // Emergency reset if colors are corrupted
        if (GUILayout.Button("? Emergency Reset: Force All to URP/Lit", GUILayout.Height(28)))
        {
            ForceResetToURPLit();
        }

        EditorGUILayout.Space(2);

        if (GUILayout.Button("Clear Log"))
        {
            ClearLog();
        }

        EditorGUILayout.Space(8);
    }

    private void DrawResultsLog()
    {
        EditorGUILayout.LabelField("Results", EditorStyles.miniBoldLabel);

        if (processLog.Count > 0)
        {
            EditorGUILayout.LabelField($"? Success: {successCount}  ? Failed: {failureCount}  ? Skipped: {skippedCount}",
                EditorStyles.helpBox);
        }

        scrollPos = EditorGUILayout.BeginScrollView(scrollPos, GUILayout.Height(200));
        foreach (string log in processLog)
        {
            EditorGUILayout.LabelField(log, EditorStyles.wordWrappedLabel);
        }
        EditorGUILayout.EndScrollView();
    }

    private int CountRenderersInSelection()
    {
        int count = 0;
        foreach (GameObject obj in Selection.gameObjects)
        {
            count += obj.GetComponentsInChildren<MeshRenderer>(true).Length;
            count += obj.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
        }
        return count;
    }

    // ?????????????????????????????????????????????????????????????????????????
    // APPLY LOGIC
    // ?????????????????????????????????????????????????????????????????????????

    private void ApplyToScene()
    {
        ClearLog();
        
        // FIX: Restore all materials FIRST so we start from a clean state
        if (materialBackups.Count > 0)
        {
            processLog.Add($"[Restore] Restoring {materialBackups.Count} previously modified materials first...");
            RestoreAllMaterialsSilent();
        }
        
        // FIX 1: Get ALL renderers (both MeshRenderer and SkinnedMeshRenderer)
        List<Renderer> allRenderers = new List<Renderer>();
        allRenderers.AddRange(FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include));
        allRenderers.AddRange(FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include));
        processLog.Add($"[Scene] Found {allRenderers.Count} renderers (including children & skinned meshes).");

        Undo.RegisterCompleteObjectUndo(allRenderers.ToArray(), "Apply Visual Style to Scene");
        ProcessRenderers(allRenderers.ToArray());
        
        AssetDatabase.SaveAssets();
        processLog.Add($"[Done] ? {successCount} applied, ? {failureCount} failed, ? {skippedCount} skipped.");
        Debug.Log($"[VisualStyleManager] Scene styling complete: {successCount} success, {failureCount} failures, {skippedCount} skipped.");
    }

    private void ApplyToSelection()
    {
        ClearLog();
        
        // FIX: Restore materials in selection first
        if (materialBackups.Count > 0)
        {
            processLog.Add($"[Restore] Restoring {materialBackups.Count} previously modified materials first...");
            RestoreAllMaterialsSilent();
        }
        
        // FIX 1: Get ALL renderers from selection AND children (both types)
        List<Renderer> renderers = new List<Renderer>();
        foreach (GameObject obj in Selection.gameObjects)
        {
            renderers.AddRange(obj.GetComponentsInChildren<MeshRenderer>(true));
            renderers.AddRange(obj.GetComponentsInChildren<SkinnedMeshRenderer>(true));
        }

        if (renderers.Count == 0)
        {
            processLog.Add("[Selection] No renderers found in selection or children.");
            EditorUtility.DisplayDialog("No Renderers", 
                "No renderers found in selected objects or their children.", "OK");
            return;
        }

        Undo.RegisterCompleteObjectUndo(renderers.ToArray(), "Apply Visual Style to Selection");
        processLog.Add($"[Selection] Found {renderers.Count} renderers (including children & skinned meshes).");

        ProcessRenderers(renderers.ToArray());

        AssetDatabase.SaveAssets();
        processLog.Add($"[Done] ? {successCount} applied, ? {failureCount} failed, ? {skippedCount} skipped.");
        Debug.Log($"[VisualStyleManager] Selection styling complete: {successCount} success, {failureCount} failures, {skippedCount} skipped.");
    }

    private void ProcessRenderers(Renderer[] renderers)
    {
        Shader targetShader = Shader.Find("Reliquary/UnifiedToon");
        if (targetShader == null)
        {
            processLog.Add("[Error] Shader 'Reliquary/UnifiedToon' not found!");
            EditorUtility.DisplayDialog("Shader Missing",
                "The 'Reliquary/UnifiedToon' shader was not found.\n\n" +
                "Make sure UnifiedToonShader.shader exists in Assets/_Game/Art/Shaders/\n" +
                "and Unity has compiled it successfully.",
                "OK");
            return;
        }

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null) continue;

            Material[] materials = renderer.sharedMaterials;

            for (int i = 0; i < materials.Length; i++)
            {
                Material mat = materials[i];
                if (mat == null) continue;

                string objPath = GetGameObjectPath(renderer.gameObject);

                // Skip special system materials
                if (ShouldSkipMaterial(mat))
                {
                    skippedCount++;
                    processLog.Add($"  ? Skipped: {objPath} ? {mat.name} (system shader: {mat.shader.name})");
                    continue;
                }

                // FIX 2: Detect custom/animated shaders and skip them
                if (IsCustomAnimatedShader(mat))
                {
                    skippedCount++;
                    processLog.Add($"  ? Skipped: {objPath} ? {mat.name} (custom/animated: {mat.shader.name})");
                    continue;
                }

                // Check if material is locked (part of read-only package)
                string assetPath = AssetDatabase.GetAssetPath(mat);
                if (!string.IsNullOrEmpty(assetPath) && assetPath.StartsWith("Packages/"))
                {
                    failureCount++;
                    processLog.Add($"  ? Failed: {objPath} ? {mat.name} (read-only package)");
                    continue;
                }

                // Try to apply shader
                try
                {
                    // FIX 3: Backup material BEFORE modifying
                    BackupMaterial(mat);

                    Undo.RecordObject(mat, "Apply Visual Style");
                    
                    // Store original texture
                    Texture mainTex = mat.HasProperty("_MainTex") ? mat.mainTexture : null;
                    Texture baseTex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                    Color baseColor = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
                    if (!mat.HasProperty("_BaseColor") && mat.HasProperty("_Color"))
                        baseColor = mat.GetColor("_Color");

                    // Switch shader
                    mat.shader = targetShader;

                    // Restore texture
                    if (baseTex != null)
                        mat.SetTexture("_BaseMap", baseTex);
                    else if (mainTex != null)
                        mat.SetTexture("_BaseMap", mainTex);

                    // Apply style settings
                    ApplyStyleToMaterial(mat, baseColor);

                    EditorUtility.SetDirty(mat);
                    successCount++;
                    processLog.Add($"  ? Applied: {objPath} ? {mat.name}");
                }
                catch (System.Exception ex)
                {
                    failureCount++;
                    processLog.Add($"  ? Failed: {objPath} ? {mat.name} ({ex.Message})");
                }
            }
        }
    }

    private void ApplyStyleToMaterial(Material mat, Color originalColor)
    {
        // DEBUG: Log what we're starting with
        Debug.Log($"[COLOR DEBUG] Material: {mat.name}");
        Debug.Log($"[COLOR DEBUG]   Original color: {originalColor}");
        
        // Apply color palette as a tint/overlay
        Color paletteTint = GetPaletteTint();
        Debug.Log($"[COLOR DEBUG]   Palette tint ({colorPalette}): {paletteTint}");
        
        Color finalColor = originalColor * paletteTint;
        Debug.Log($"[COLOR DEBUG]   Final color (before quantize): {finalColor}");
        
        // For posterized mode, quantize colors (reduce color palette like anime)
        if (styleMode == StyleMode.Posterized)
        {
            // Reduce to fewer color levels (creates poster/anime effect)
            int colorLevels = celShadingBands + 2; // More levels for smoother look
            finalColor.r = Mathf.Floor(finalColor.r * colorLevels) / colorLevels;
            finalColor.g = Mathf.Floor(finalColor.g * colorLevels) / colorLevels;
            finalColor.b = Mathf.Floor(finalColor.b * colorLevels) / colorLevels;
            Debug.Log($"[COLOR DEBUG]   After quantize: {finalColor}");
        }
        
        mat.SetColor("_BaseColor", finalColor);
        Debug.Log($"[COLOR DEBUG]   SET _BaseColor to: {finalColor}");

        // Style-specific parameters
        switch (styleMode)
        {
            case StyleMode.Toon:
                mat.SetFloat("_CelBands", celShadingBands);
                mat.SetFloat("_ShadingMode", 1f);
                mat.SetFloat("_ShadowIntensity", 0.4f);
                mat.SetFloat("_ShadowSharpness", 0.02f); // Sharp edges
                mat.SetFloat("_RimPower", 4f); // Anime-style rim
                mat.SetFloat("_RimIntensity", 0.3f);
                mat.SetFloat("_ColorBoost", 1.8f); // Very vibrant!
                break;
            case StyleMode.Flat:
                mat.SetFloat("_CelBands", 1);
                mat.SetFloat("_ShadingMode", 2f);
                mat.SetFloat("_ShadowIntensity", 0.5f);
                mat.SetFloat("_ColorBoost", 1.5f);
                mat.SetFloat("_RimIntensity", 0f); // No rim for flat
                break;
            case StyleMode.Realistic:
                mat.SetFloat("_ShadingMode", 0f);
                mat.SetFloat("_ShadowIntensity", 0.3f);
                mat.SetFloat("_ColorBoost", 1.2f); // Mild boost
                mat.SetFloat("_RimPower", 3f);
                mat.SetFloat("_RimIntensity", 0.1f); // Subtle rim
                break;
            case StyleMode.Posterized:
                mat.SetFloat("_CelBands", celShadingBands);
                mat.SetFloat("_ShadingMode", 1f);
                mat.SetFloat("_ShadowIntensity", 0.6f); // Stronger shadows for anime look
                mat.SetFloat("_ShadowSharpness", 0.01f); // Very sharp
                mat.SetFloat("_RimPower", 5f);
                mat.SetFloat("_RimIntensity", 0.4f);
                mat.SetFloat("_ColorBoost", 2.2f); // MAXIMUM vibrance!
                break;
            case StyleMode.Sketch:
                mat.SetFloat("_CelBands", 2); // Only light/shadow
                mat.SetFloat("_ShadingMode", 1f);
                mat.SetFloat("_ShadowIntensity", 0.7f); // Very strong shadows
                mat.SetFloat("_ShadowSharpness", 0.001f); // Razor sharp!
                mat.SetFloat("_RimPower", 6f);
                mat.SetFloat("_RimIntensity", 0.5f); // Strong rim for sketch look
                mat.SetFloat("_ColorBoost", 1.3f);
                break;
        }

        // Outline - FIX: Properly enable/disable
        if (enableOutline)
        {
            mat.SetFloat("_OutlineWidth", outlineThickness);
            mat.SetColor("_OutlineColor", GetOutlineColor());
            mat.SetFloat("_OutlineEnabled", 1f); // Enable toggle
            mat.EnableKeyword("_OUTLINE_ON");
        }
        else
        {
            mat.SetFloat("_OutlineWidth", 0f);
            mat.SetFloat("_OutlineEnabled", 0f); // Disable toggle
            mat.DisableKeyword("_OUTLINE_ON");
        }

        // Palette-specific adjustments
        ApplyPaletteAdjustments(mat);
    }

    // ?????????????????????????????????????????????????????????????????????????
    // MATERIAL BACKUP & RESTORE SYSTEM
    // ?????????????????????????????????????????????????????????????????????????

    private void BackupMaterial(Material mat)
    {
        EntityId id = mat.GetEntityId();
        if (materialBackups.ContainsKey(id)) return; // Already backed up

        MaterialBackup backup = new MaterialBackup
        {
            ShaderName = mat.shader.name,
            MaterialPath = AssetDatabase.GetAssetPath(mat),
            BaseColor = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") :
                       mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white,
            TexturePath = ""
        };

        // Store texture path
        Texture tex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : 
                     mat.HasProperty("_MainTex") ? mat.mainTexture : null;
        if (tex != null)
        {
            backup.TexturePath = AssetDatabase.GetAssetPath(tex);
        }

        materialBackups[id] = backup;
    }

    private void RestoreAllMaterials()
    {
        if (!EditorUtility.DisplayDialog("Restore Materials",
            $"Restore {materialBackups.Count} materials to their original shaders?\n\n" +
            "This will undo all Visual Style Manager changes.",
            "Restore", "Cancel"))
        {
            return;
        }

        ClearLog();
        processLog.Add($"[Restore] Restoring {materialBackups.Count} materials...");

        int restored = 0;
        int failed = 0;

        // Collect all materials in scene (both MeshRenderer and SkinnedMeshRenderer)
        Dictionary<EntityId, Material> sceneMaterials = new Dictionary<EntityId, Material>();
        foreach (Renderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            if (renderer == null) continue;
            foreach (Material mat in renderer.sharedMaterials)
            {
                if (mat != null)
                    sceneMaterials[mat.GetEntityId()] = mat;
            }
        }
        foreach (Renderer renderer in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include))
        {
            if (renderer == null) continue;
            foreach (Material mat in renderer.sharedMaterials)
            {
                if (mat != null)
                    sceneMaterials[mat.GetEntityId()] = mat;
            }
        }

        // Restore each backed-up material
        foreach (var kvp in materialBackups.ToList())
        {
            EntityId id = kvp.Key;
            MaterialBackup backup = kvp.Value;

            if (!sceneMaterials.TryGetValue(id, out Material mat))
            {
                processLog.Add($"  ? Material ID {id} not found in scene (may have been deleted)");
                continue;
            }

            try
            {
                Undo.RecordObject(mat, "Restore Material");

                Shader originalShader = Shader.Find(backup.ShaderName);
                if (originalShader == null)
                {
                    failed++;
                    processLog.Add($"  ? Failed: {mat.name} (shader '{backup.ShaderName}' not found)");
                    continue;
                }

                mat.shader = originalShader;
                mat.SetColor(mat.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", backup.BaseColor);

                if (!string.IsNullOrEmpty(backup.TexturePath))
                {
                    Texture tex = AssetDatabase.LoadAssetAtPath<Texture>(backup.TexturePath);
                    if (tex != null)
                    {
                        if (mat.HasProperty("_BaseMap"))
                            mat.SetTexture("_BaseMap", tex);
                        else if (mat.HasProperty("_MainTex"))
                            mat.SetTexture("_MainTex", tex);
                    }
                }

                EditorUtility.SetDirty(mat);
                restored++;
                processLog.Add($"  ? Restored: {mat.name} ? {backup.ShaderName}");
            }
            catch (System.Exception ex)
            {
                failed++;
                processLog.Add($"  ? Failed: {mat.name} ({ex.Message})");
            }
        }

        materialBackups.Clear();
        AssetDatabase.SaveAssets();

        processLog.Add($"[Restore] ? {restored} restored, ? {failed} failed.");
        Debug.Log($"[VisualStyleManager] Restore complete: {restored} materials restored.");

        EditorUtility.DisplayDialog("Restore Complete",
            $"Restored {restored} materials to original state.\n\n" +
            (failed > 0 ? $"{failed} materials failed to restore (check Console)." : "All materials restored successfully!"),
            "OK");
    }

    /// <summary>
    /// Silent version of RestoreAllMaterials() for internal use (no dialog prompts).
    /// Used before applying new styles to reset to original state.
    /// </summary>
    private void RestoreAllMaterialsSilent()
    {
        int restored = 0;
        int failed = 0;

        // Collect all materials in scene (both MeshRenderer and SkinnedMeshRenderer)
        Dictionary<EntityId, Material> sceneMaterials = new Dictionary<EntityId, Material>();
        foreach (Renderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            if (renderer == null) continue;
            foreach (Material mat in renderer.sharedMaterials)
            {
                if (mat != null)
                    sceneMaterials[mat.GetEntityId()] = mat;
            }
        }
        foreach (Renderer renderer in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include))
        {
            if (renderer == null) continue;
            foreach (Material mat in renderer.sharedMaterials)
            {
                if (mat != null)
                    sceneMaterials[mat.GetEntityId()] = mat;
            }
        }

        // Restore each backed-up material
        foreach (var kvp in materialBackups.ToList())
        {
            EntityId id = kvp.Key;
            MaterialBackup backup = kvp.Value;

            if (!sceneMaterials.TryGetValue(id, out Material mat))
                continue;

            try
            {
                Undo.RecordObject(mat, "Restore Material");

                Shader originalShader = Shader.Find(backup.ShaderName);
                if (originalShader == null)
                {
                    failed++;
                    continue;
                }

                mat.shader = originalShader;
                mat.SetColor(mat.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", backup.BaseColor);

                if (!string.IsNullOrEmpty(backup.TexturePath))
                {
                    Texture tex = AssetDatabase.LoadAssetAtPath<Texture>(backup.TexturePath);
                    if (tex != null)
                    {
                        if (mat.HasProperty("_BaseMap"))
                            mat.SetTexture("_BaseMap", tex);
                        else if (mat.HasProperty("_MainTex"))
                            mat.SetTexture("_MainTex", tex);
                    }
                }

                EditorUtility.SetDirty(mat);
                restored++;
                processLog.Add($"  ? Restored: {mat.name} ? {backup.ShaderName}");
            }
            catch (System.Exception)
            {
                failed++;
            }
        }

        materialBackups.Clear();
        AssetDatabase.SaveAssets();

        processLog.Add($"[Restore] ? {restored} restored, ? {failed} failed.");
    }

    /// <summary>
    /// Emergency reset: Forces ALL materials back to URP/Lit with white color.
    /// Use this if materials have corrupted colors from previous shader changes.
    /// </summary>
    private void ForceResetToURPLit()
    {
        if (!EditorUtility.DisplayDialog("Emergency Reset",
            "This will FORCE all materials back to 'Universal Render Pipeline/Lit' shader with WHITE color.\n\n" +
            "? This will CLEAR all backups and reset everything!\n" +
            "? Use this if materials have corrupted/purple colors.\n\n" +
            "Are you sure?",
            "Reset Everything", "Cancel"))
        {
            return;
        }

        ClearLog();
        processLog.Add("[Emergency Reset] Forcing all materials to URP/Lit...");

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            processLog.Add("[Error] URP/Lit shader not found!");
            return;
        }

        int resetCount = 0;
        int failedCount = 0;

        // Get ALL renderers in scene
        List<Renderer> allRenderers = new List<Renderer>();
        allRenderers.AddRange(FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include));
        allRenderers.AddRange(FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include));

        foreach (Renderer renderer in allRenderers)
        {
            if (renderer == null) continue;

            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material mat = materials[i];
                if (mat == null) continue;

                // Skip system shaders
                if (ShouldSkipMaterial(mat))
                    continue;

                // Skip custom animated shaders
                if (IsCustomAnimatedShader(mat))
                    continue;

                try
                {
                    Undo.RecordObject(mat, "Emergency Reset Material");

                    // Get original texture if any
                    Texture originalTex = null;
                    if (mat.HasProperty("_BaseMap"))
                        originalTex = mat.GetTexture("_BaseMap");
                    else if (mat.HasProperty("_MainTex"))
                        originalTex = mat.mainTexture;

                    // Reset to URP/Lit
                    mat.shader = urpLit;
                    
                    // Set to WHITE to clear any tints
                    mat.SetColor("_BaseColor", Color.white);
                    
                    // Restore texture
                    if (originalTex != null)
                        mat.SetTexture("_BaseMap", originalTex);

                    // Clear emission
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.DisableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", Color.black);
                    }

                    EditorUtility.SetDirty(mat);
                    resetCount++;
                    processLog.Add($"  ? Reset: {mat.name}");
                }
                catch (System.Exception ex)
                {
                    failedCount++;
                    processLog.Add($"  ? Failed: {mat.name} ({ex.Message})");
                }
            }
        }

        // Clear all backups
        materialBackups.Clear();
        AssetDatabase.SaveAssets();

        processLog.Add($"[Emergency Reset] ? {resetCount} materials reset, ? {failedCount} failed.");
        processLog.Add($"[Emergency Reset] All backups cleared. Materials are now clean URP/Lit.");
        
        EditorUtility.DisplayDialog("Emergency Reset Complete",
            $"Reset {resetCount} materials to URP/Lit with white color.\n\n" +
            "All backups cleared. You can now apply styles fresh.",
            "OK");
    }

    // ?????????????????????????????????????????????????????????????????????????
    // DETECTION LOGIC
    // ?????????????????????????????????????????????????????????????????????????

    /// <summary>
    /// FIX 2: Detects custom/animated shaders that should NOT be replaced.
    /// These are special-purpose shaders with unique behaviors.
    /// </summary>
    private bool IsCustomAnimatedShader(Material mat)
    {
        string shaderName = mat.shader.name.ToLower();

        // NEVER skip standard Unity shaders - always allow them to be converted
        if (shaderName.Contains("universal render pipeline/lit") ||
            shaderName.Contains("urp/lit") ||
            shaderName.Contains("universal render pipeline/simple lit") ||
            shaderName.Contains("standard"))
        {
            return false; // Explicitly allow standard shaders
        }

        // Known animated/special shaders BY NAME FIRST (most reliable)
        if (shaderName.Contains("rinning_water") ||      // Your water shader
            shaderName.Contains("water") ||
            shaderName.Contains("flowing") ||
            shaderName.Contains("animated") ||
            shaderName.Contains("magic") ||
            shaderName.Contains("lava") ||
            shaderName.Contains("particle") ||
            shaderName.Contains("transparent") ||
            shaderName.Contains("alpha"))
        {
            return true;
        }

        // Detect shaders with animation-specific properties
        // This catches custom animated effects without hardcoding all names
        if (ShaderUsesTime(mat.shader))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Checks if a shader has properties that indicate animation/time-based effects.
    /// Uses Unity's shader introspection to detect UV animation properties.
    /// </summary>
    private bool ShaderUsesTime(Shader shader)
    {
        // Check if shader has properties commonly used in animated shaders
        // BUT be more specific to avoid false positives with standard shaders
        int propCount = shader.GetPropertyCount();
        
        int animationPropertyCount = 0;
        
        for (int i = 0; i < propCount; i++)
        {
            string propName = shader.GetPropertyName(i);
            
            // Properties that STRONGLY indicate animation
            // (standard shaders don't have these)
            if (propName.Contains("Speed") || 
                propName.Contains("Flow") || 
                propName.Contains("Scroll") ||
                propName.Contains("Wave") ||
                propName.Contains("UVSpeed") ||
                propName == "_Time")  // Exact match for _Time
            {
                animationPropertyCount++;
            }
        }

        // Only consider it animated if it has 2+ animation properties
        // This avoids false positives from single "Speed" properties
        return animationPropertyCount >= 2;
    }

    private bool ShouldSkipMaterial(Material mat)
    {
        string matName = mat.name.ToLower();
        string shaderName = mat.shader.name.ToLower();

        // Skip UI, TextMeshPro, Skybox, Particle shaders
        if (shaderName.Contains("textmeshpro") ||
            shaderName.Contains("ui/") ||
            shaderName.Contains("skybox") ||
            shaderName.Contains("particles") ||
            shaderName.Contains("sprite"))
        {
            return true;
        }

        // Skip door frame markers (created by RoomCreatorWindow)
        if (matName.Contains("doorframemarker"))
        {
            return true;
        }

        return false;
    }

    // ?????????????????????????????????????????????????????????????????????????
    // PALETTE & STYLE HELPERS
    // ?????????????????????????????????????????????????????????????????????????

    private Color GetPaletteTint()
    {
        return colorPalette switch
        {
            ColorPalette.Warm => new Color(1.1f, 0.95f, 0.85f, 1f),
            ColorPalette.Cool => new Color(0.85f, 0.95f, 1.1f, 1f),
            ColorPalette.Forest => new Color(0.9f, 1.0f, 0.85f, 1f),
            ColorPalette.Ice => new Color(0.9f, 0.95f, 1.15f, 1f),
            ColorPalette.Lava => new Color(1.2f, 0.85f, 0.7f, 1f),
            ColorPalette.Cyberpunk => new Color(1.0f, 0.9f, 1.1f, 1f),
            ColorPalette.Desert => new Color(1.15f, 1.05f, 0.8f, 1f),
            ColorPalette.Ocean => new Color(0.8f, 0.95f, 1.05f, 1f),
            ColorPalette.Sunset => new Color(1.2f, 0.9f, 0.75f, 1f),
            ColorPalette.Monochrome => new Color(0.95f, 0.95f, 0.95f, 1f),
            ColorPalette.Pastel => new Color(1.05f, 1.05f, 1.05f, 1f),
            ColorPalette.Neon => new Color(1.1f, 1.1f, 1.15f, 1f),
            ColorPalette.Custom => customTint,
            _ => Color.white
        };
    }

    private Color GetOutlineColor()
    {
        if (colorPalette == ColorPalette.Custom)
            return customOutlineColor;
            
        return colorPalette switch
        {
            ColorPalette.Ice => new Color(0.4f, 0.6f, 0.8f, 1f),
            ColorPalette.Lava => new Color(0.8f, 0.3f, 0.1f, 1f),
            ColorPalette.Forest => new Color(0.2f, 0.4f, 0.2f, 1f),
            ColorPalette.Cyberpunk => new Color(0.8f, 0.2f, 0.8f, 1f),
            ColorPalette.Desert => new Color(0.4f, 0.3f, 0.2f, 1f),
            ColorPalette.Ocean => new Color(0.1f, 0.3f, 0.5f, 1f),
            ColorPalette.Sunset => new Color(0.6f, 0.2f, 0.3f, 1f),
            ColorPalette.Monochrome => new Color(0.15f, 0.15f, 0.15f, 1f),
            ColorPalette.Pastel => new Color(0.5f, 0.5f, 0.6f, 1f),
            ColorPalette.Neon => new Color(1.0f, 0.0f, 1.0f, 1f),
            _ => new Color(0.1f, 0.1f, 0.1f, 1f)
        };
    }

    private void ApplyPaletteAdjustments(Material mat)
    {
        switch (colorPalette)
        {
            case ColorPalette.Ice:
                if (mat.HasProperty("_Smoothness"))
                    mat.SetFloat("_Smoothness", 0.7f);
                if (mat.HasProperty("_Metallic"))
                    mat.SetFloat("_Metallic", 0.3f);
                break;
            case ColorPalette.Lava:
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.3f, 0.1f, 0.0f, 1f));
                    mat.SetFloat("_EmissionEnabled", 1f);
                }
                break;
            case ColorPalette.Forest:
                if (mat.HasProperty("_Smoothness"))
                    mat.SetFloat("_Smoothness", 0.2f);
                break;
            case ColorPalette.Cyberpunk:
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.2f, 0.0f, 0.3f, 1f));
                    mat.SetFloat("_EmissionEnabled", 1f);
                }
                if (mat.HasProperty("_Smoothness"))
                    mat.SetFloat("_Smoothness", 0.8f);
                break;
            case ColorPalette.Desert:
                if (mat.HasProperty("_Smoothness"))
                    mat.SetFloat("_Smoothness", 0.1f);
                break;
            case ColorPalette.Ocean:
                if (mat.HasProperty("_Smoothness"))
                    mat.SetFloat("_Smoothness", 0.6f);
                break;
            case ColorPalette.Neon:
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.5f, 0.0f, 0.5f, 1f));
                    mat.SetFloat("_EmissionEnabled", 1f);
                }
                if (mat.HasProperty("_Smoothness"))
                    mat.SetFloat("_Smoothness", 0.9f);
                break;
            case ColorPalette.Custom:
                if (customUseEmission && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", customEmissionColor);
                    mat.SetFloat("_EmissionEnabled", 1f);
                }
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    mat.SetFloat("_EmissionEnabled", 0f);
                }
                break;
        }
    }

    // ?????????????????????????????????????????????????????????????????????????
    // UTILITY
    // ?????????????????????????????????????????????????????????????????????????

    private string GetGameObjectPath(GameObject obj)
    {
        string path = obj.name;
        Transform parent = obj.transform.parent;
        while (parent != null)
        {
            path = parent.name + "/" + path;
            parent = parent.parent;
        }
        return path;
    }

    private void ClearLog()
    {
        processLog.Clear();
        successCount = 0;
        failureCount = 0;
        skippedCount = 0;
        scrollPos = Vector2.zero;
    }

    // ?????????????????????????????????????????????????????????????????????????
    // QUICK STYLE SHORTCUTS
    // ?????????????????????????????????????????????????????????????????????????

#if UNITY_EDITOR
    [MenuItem("Tools/Reliquary/Quick Style/Apply Toon + Ice (Scene)")]
    private static void QuickStyleToonIce()
    {
        VisualStyleManager window = CreateInstance<VisualStyleManager>();
        window.styleMode = StyleMode.Toon;
        window.colorPalette = ColorPalette.Ice;
        window.enableOutline = true;
        window.ApplyToScene();
        Debug.Log("[QuickStyle] Applied Toon + Ice to scene.");
    }

    [MenuItem("Tools/Reliquary/Quick Style/Apply Toon + Forest (Scene)")]
    private static void QuickStyleToonForest()
    {
        VisualStyleManager window = CreateInstance<VisualStyleManager>();
        window.styleMode = StyleMode.Toon;
        window.colorPalette = ColorPalette.Forest;
        window.enableOutline = true;
        window.ApplyToScene();
        Debug.Log("[QuickStyle] Applied Toon + Forest to scene.");
    }

    [MenuItem("Tools/Reliquary/Quick Style/Apply Realistic + Neutral (Scene)")]
    private static void QuickStyleRealistic()
    {
        VisualStyleManager window = CreateInstance<VisualStyleManager>();
        window.styleMode = StyleMode.Realistic;
        window.colorPalette = ColorPalette.Neutral;
        window.enableOutline = false;
        window.ApplyToScene();
        Debug.Log("[QuickStyle] Applied Realistic + Neutral to scene.");
    }
#endif
}
