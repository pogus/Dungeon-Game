using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Editor window for the Art Style Manager.
/// Allows applying ArtStylePreset assets to the scene in edit mode,
/// previewing styles, and batch-updating materials to use the UnifiedToon shader.
/// Access via Tools > Art Style Manager.
/// </summary>
public class ArtStyleManagerEditor : EditorWindow
{
    private const string UNIFIED_TOON_SHADER = "Reliquary/UnifiedToon";
    private const string LOG_PREFIX = "[ArtStyleEditor]";

    // ── Preset Selection ──────────────────────────────────────────────────────
    private ArtStylePreset selectedPreset;
    private ArtStylePreset[] availablePresets;
    private string[] presetNames;
    private int presetIndex = -1;

    // ── Batch Conversion Settings ─────────────────────────────────────────────
    private bool convertToUnifiedToon = true;
    private bool applyToEntireScene = true;

    // ── Preview State ─────────────────────────────────────────────────────────
    private bool isPreviewing = false;
    private Volume previewVolume;
    private VolumeProfile previewProfile;

    // ── Log ───────────────────────────────────────────────────────────────────
    private Vector2 logScrollPos;
    private readonly List<string> log = new List<string>();
    private int successCount, failCount, skipCount;

    // ── Material Backup ───────────────────────────────────────────────────────
    private static readonly Dictionary<int, MaterialBackupData> backups = new Dictionary<int, MaterialBackupData>();

    [System.Serializable]
    private struct MaterialBackupData
    {
        public string OriginalShaderName;
        public string MaterialAssetPath;
        public Color BaseColor;
        public string BaseTexturePath;
    }

    [MenuItem("Tools/Art Style Manager")]
    private static void ShowWindow()
    {
        ArtStyleManagerEditor window = GetWindow<ArtStyleManagerEditor>("Art Style Manager");
        window.minSize = new Vector2(440, 620);
        window.Show();
    }

    private void OnEnable()
    {
        RefreshPresetList();
    }

    private void OnDisable()
    {
        StopPreview();
    }

    // ── GUI ───────────────────────────────────────────────────────────────────

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Art Style Manager", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Apply art style presets to unify your scene's look.\n" +
            "Uses URP Volume for global color grading (including LUT) and\n" +
            "the UnifiedToon shader for per-material stylization.",
            MessageType.Info);
        EditorGUILayout.Space(4);

        DrawPresetSelector();
        EditorGUILayout.Space(4);
        DrawPresetPreview();
        EditorGUILayout.Space(4);
        DrawApplySection();
        EditorGUILayout.Space(4);
        DrawBatchConversion();
        EditorGUILayout.Space(4);
        DrawRestoreSection();
        EditorGUILayout.Space(4);
        DrawLog();
    }

    // ── Preset Selector ───────────────────────────────────────────────────────

    private void DrawPresetSelector()
    {
        EditorGUILayout.LabelField("Preset", EditorStyles.miniBoldLabel);

        EditorGUILayout.BeginHorizontal();
        selectedPreset = (ArtStylePreset)EditorGUILayout.ObjectField(
            "Active Preset", selectedPreset, typeof(ArtStylePreset), false);

        if (GUILayout.Button("Refresh", GUILayout.Width(60)))
        {
            RefreshPresetList();
        }
        EditorGUILayout.EndHorizontal();

        if (availablePresets != null && availablePresets.Length > 0)
        {
            int newIndex = EditorGUILayout.Popup("Quick Select", presetIndex, presetNames);
            if (newIndex != presetIndex && newIndex >= 0 && newIndex < availablePresets.Length)
            {
                presetIndex = newIndex;
                selectedPreset = availablePresets[presetIndex];
            }
        }

        if (selectedPreset != null)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.LabelField("Name", selectedPreset.displayName);
            if (!string.IsNullOrEmpty(selectedPreset.description))
            {
                EditorGUILayout.HelpBox(selectedPreset.description, MessageType.None);
            }
            EditorGUILayout.LabelField("LUT",
                selectedPreset.lutTexture != null ? selectedPreset.lutTexture.name : "None");
            EditorGUILayout.LabelField("Tonemapping", selectedPreset.tonemapping.ToString());
            EditorGUI.indentLevel--;
        }
    }

    // ── Preview ───────────────────────────────────────────────────────────────

    private void DrawPresetPreview()
    {
        EditorGUILayout.LabelField("Preview", EditorStyles.miniBoldLabel);

        EditorGUI.BeginDisabledGroup(selectedPreset == null);
        if (!isPreviewing)
        {
            if (GUILayout.Button("Start Preview (Edit Mode)", GUILayout.Height(28)))
            {
                StartPreview();
            }
        }
        else
        {
            EditorGUILayout.HelpBox("Preview active. Changes are temporary and will be removed when you stop.", MessageType.Warning);
            if (GUILayout.Button("Stop Preview", GUILayout.Height(28)))
            {
                StopPreview();
            }
        }
        EditorGUI.EndDisabledGroup();
    }

    private void StartPreview()
    {
        if (selectedPreset == null) return;

        StopPreview();

        // Create a temporary Volume for preview
        GameObject previewObj = new GameObject("__ArtStylePreview_Temp__")
        {
            hideFlags = HideFlags.HideAndDontSave
        };

        previewVolume = previewObj.AddComponent<Volume>();
        previewVolume.isGlobal = true;
        previewVolume.priority = 999f;

        previewProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        previewProfile.hideFlags = HideFlags.HideAndDontSave;
        previewVolume.profile = previewProfile;

        ApplyVolumeFromPreset(previewProfile, selectedPreset);

        isPreviewing = true;
        SceneView.RepaintAll();
    }

    private void StopPreview()
    {
        if (previewVolume != null)
        {
            DestroyImmediate(previewVolume.gameObject);
            previewVolume = null;
        }

        if (previewProfile != null)
        {
            DestroyImmediate(previewProfile);
            previewProfile = null;
        }

        isPreviewing = false;
        SceneView.RepaintAll();
    }

    // ── Apply ─────────────────────────────────────────────────────────────────

    private void DrawApplySection()
    {
        EditorGUILayout.LabelField("Color Grading & Shader Style", EditorStyles.miniBoldLabel);
        EditorGUILayout.HelpBox(
            "Applies Volume color grading (saturation, contrast, LUT, etc.) and\n" +
            "updates shader parameters on materials already using UnifiedToon.\n" +
            "Does NOT change which shader materials use. Use 'Convert Materials' below for that.",
            MessageType.None);

        applyToEntireScene = EditorGUILayout.Toggle("Apply to Entire Scene", applyToEntireScene);

        EditorGUI.BeginDisabledGroup(selectedPreset == null);

        if (applyToEntireScene)
        {
            if (GUILayout.Button("Apply Color Grading & Shader Style", GUILayout.Height(34)))
            {
                ApplyPresetToScene();
            }
        }
        else
        {
            int selCount = CountRenderersInSelection();
            EditorGUI.BeginDisabledGroup(Selection.gameObjects.Length == 0);
            if (GUILayout.Button($"Apply Shader Style to Selection ({selCount} renderers)", GUILayout.Height(34)))
            {
                ApplyPresetToSelection();
            }
            EditorGUI.EndDisabledGroup();
        }

        EditorGUI.EndDisabledGroup();
    }

    // ── Batch Conversion ──────────────────────────────────────────────────────

    private void DrawBatchConversion()
    {
        EditorGUILayout.LabelField("Material Shader Conversion", EditorStyles.miniBoldLabel);
        EditorGUILayout.HelpBox(
            "Converts standard URP/Lit materials to the Reliquary/UnifiedToon shader.\n" +
            "Preserves textures and base colors. Skips animated/special shaders.\n" +
            "Run this first, then use 'Apply Color Grading' above to tune the look.",
            MessageType.None);

        convertToUnifiedToon = EditorGUILayout.Toggle("Convert to UnifiedToon", convertToUnifiedToon);

        if (GUILayout.Button("Convert All Materials to UnifiedToon", GUILayout.Height(30)))
        {
            BatchConvertMaterials();
        }
    }

    // ── Restore ───────────────────────────────────────────────────────────────

    private void DrawRestoreSection()
    {
        EditorGUILayout.LabelField("Restore / Reset", EditorStyles.miniBoldLabel);

        // Full reset — clears ALL style state (Volume, outlines, materials)
        GUI.backgroundColor = new Color(1f, 0.6f, 0.6f);
        if (GUILayout.Button("Reset All Styles (Volume + Outlines + Materials)", GUILayout.Height(34)))
        {
            ResetAllStyles();
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.Space(2);

        EditorGUI.BeginDisabledGroup(backups.Count == 0);
        if (GUILayout.Button($"Restore Original Materials Only ({backups.Count} backed up)", GUILayout.Height(28)))
        {
            RestoreAllMaterials();
        }
        EditorGUI.EndDisabledGroup();

        if (GUILayout.Button("Clear Log", GUILayout.Height(22)))
        {
            ClearLog();
        }
    }

    // ── Reset All Logic ──────────────────────────────────────────────────────

    /// <summary>
    /// Completely resets ALL art style state: Volume overrides, outline overrides,
    /// material property blocks, and optionally restores backed-up materials.
    /// </summary>
    private void ResetAllStyles()
    {
        if (!EditorUtility.DisplayDialog("Reset All Styles",
            "This will:\n" +
            "- Remove all Volume color grading overrides\n" +
            "- Clear screen-space outline overrides\n" +
            "- Clear all MaterialPropertyBlocks\n" +
            "- Remove the ArtStyleManager from the scene\n" +
            (backups.Count > 0 ? $"- Restore {backups.Count} backed-up materials\n" : "") +
            "\nThis cannot be fully undone. Continue?",
            "Reset Everything", "Cancel"))
        {
            return;
        }

        ClearLog();
        StopPreview();

        // 1. Clear screen-space outline runtime override
        ScreenSpaceOutlineFeature.RuntimeOverride = null;
        log.Add("[Reset] Cleared screen-space outline runtime override.");

        // 2. Find and clean up ArtStyleManager in scene
        ArtStyleManager manager = FindAnyObjectByType<ArtStyleManager>();
        if (manager != null)
        {
            Volume vol = manager.GetComponent<Volume>();
            if (vol != null && vol.profile != null)
            {
                ClearVolumeProfile(vol.profile);
            }

            Undo.DestroyObjectImmediate(manager.gameObject);
            log.Add("[Reset] Removed ArtStyleManager GameObject from scene.");
        }

        // 3. Find any lingering global Volumes with art style profiles and clean them
        Volume[] allVolumes = FindObjectsByType<Volume>(FindObjectsSortMode.None);
        foreach (Volume v in allVolumes)
        {
            if (v == null || v.profile == null) continue;
            if (v.gameObject.name.Contains("ArtStyle") || v.gameObject.name.Contains("__"))
            {
                ClearVolumeProfile(v.profile);
                Undo.DestroyObjectImmediate(v.gameObject);
                log.Add($"[Reset] Removed stale Volume: {v.gameObject.name}");
            }
        }

        // 4. Clear all MaterialPropertyBlocks on scene renderers
        int clearedBlocks = 0;
        MaterialPropertyBlock emptyBlock = new MaterialPropertyBlock();
        List<Renderer> renderers = GatherAllRenderers();
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            r.SetPropertyBlock(emptyBlock);
            clearedBlocks++;
        }
        log.Add($"[Reset] Cleared MaterialPropertyBlocks on {clearedBlocks} renderers.");

        // 5. Restore backed-up materials if any
        if (backups.Count > 0)
        {
            RestoreAllMaterials();
        }

        successCount = clearedBlocks;
        log.Add("[Reset] Complete. Scene should now show default rendering.");
        Debug.Log($"{LOG_PREFIX} Full style reset complete.");

        SceneView.RepaintAll();
    }

    /// <summary>
    /// Disables all color grading overrides on a VolumeProfile.
    /// </summary>
    private static void ClearVolumeProfile(VolumeProfile profile)
    {
        if (profile == null) return;

        if (profile.TryGet(out ColorAdjustments ca))
            ca.active = false;

        if (profile.TryGet(out WhiteBalance wb))
            wb.active = false;

        if (profile.TryGet(out Tonemapping tm))
            tm.active = false;

        if (profile.TryGet(out ColorLookup cl))
            cl.active = false;
    }

    // ── Log Output ────────────────────────────────────────────────────────────

    private void DrawLog()
    {
        EditorGUILayout.LabelField("Results", EditorStyles.miniBoldLabel);

        if (log.Count > 0)
        {
            EditorGUILayout.LabelField(
                $"Success: {successCount}  |  Failed: {failCount}  |  Skipped: {skipCount}",
                EditorStyles.helpBox);
        }

        logScrollPos = EditorGUILayout.BeginScrollView(logScrollPos, GUILayout.Height(180));
        foreach (string entry in log)
        {
            EditorGUILayout.LabelField(entry, EditorStyles.wordWrappedLabel);
        }
        EditorGUILayout.EndScrollView();
    }

    // ── Apply Logic ───────────────────────────────────────────────────────────

    private void ApplyPresetToScene()
    {
        if (selectedPreset == null) return;

        ClearLog();
        StopPreview();

        // Find or create the runtime ArtStyleManager
        ArtStyleManager manager = FindAnyObjectByType<ArtStyleManager>();
        if (manager == null)
        {
            GameObject managerObj = new GameObject("ArtStyleManager");
            manager = managerObj.AddComponent<ArtStyleManager>();
            Undo.RegisterCreatedObjectUndo(managerObj, "Create ArtStyleManager");
            log.Add("[Scene] Created ArtStyleManager GameObject.");
        }

        // Set preset on the manager component via SerializedObject for undo support
        SerializedObject so = new SerializedObject(manager);
        so.FindProperty("activePreset").objectReferenceValue = selectedPreset;
        so.ApplyModifiedProperties();

        // Ensure the Volume has a profile (Awake doesn't run in edit mode)
        Volume vol = manager.GetComponent<Volume>();
        if (vol == null)
        {
            vol = manager.gameObject.AddComponent<Volume>();
        }
        vol.isGlobal = true;
        vol.priority = 100f;

        if (vol.profile == null)
        {
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "ArtStyleManager_EditorProfile";
            vol.profile = profile;
        }

        ApplyVolumeFromPreset(vol.profile, selectedPreset);

        // NOTE: We intentionally do NOT override ScreenSpaceOutlineFeature settings here.
        // The outline feature on the URP Renderer asset controls outlines independently.
        // This avoids preset outline values overriding tuned renderer settings and breaking outlines.
        // For runtime outline control per-preset, use the ArtStyleManager component instead.

        // Apply shader params to renderers
        List<Renderer> renderers = GatherAllRenderers();
        ApplyShaderParamsToRenderers(renderers);

        log.Add($"[Done] Applied '{selectedPreset.displayName}' to {renderers.Count} renderers.");
        Debug.Log($"{LOG_PREFIX} Applied '{selectedPreset.displayName}' to scene.");
    }

    private void ApplyPresetToSelection()
    {
        if (selectedPreset == null) return;

        ClearLog();

        List<Renderer> renderers = GatherSelectedRenderers();
        if (renderers.Count == 0)
        {
            log.Add("[Selection] No renderers found.");
            return;
        }

        Undo.RegisterCompleteObjectUndo(renderers.ToArray(), "Apply Art Style to Selection");
        ApplyShaderParamsToRenderers(renderers);

        log.Add($"[Done] Applied '{selectedPreset.displayName}' to {renderers.Count} renderers.");
    }

    private void ApplyShaderParamsToRenderers(List<Renderer> renderers)
    {
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null) continue;

            Material[] mats = renderer.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material mat = mats[i];
                if (mat == null) continue;

                string path = GetHierarchyPath(renderer.gameObject);

                if (ShouldSkipMaterial(mat))
                {
                    skipCount++;
                    log.Add($"  Skipped: {path} - {mat.name} ({mat.shader.name})");
                    continue;
                }

                // Only apply shader params to materials already using UnifiedToon
                if (mat.shader.name.Contains("UnifiedToon"))
                {
                    try
                    {
                        Undo.RecordObject(mat, "Apply Art Style Params");
                        selectedPreset.ApplyShaderParams(mat);
                        EditorUtility.SetDirty(mat);
                        successCount++;
                        log.Add($"  Applied: {path} - {mat.name}");
                    }
                    catch (System.Exception ex)
                    {
                        failCount++;
                        log.Add($"  Failed: {path} - {mat.name} ({ex.Message})");
                    }
                }
                else
                {
                    skipCount++;
                    log.Add($"  Skipped: {path} - {mat.name} (not UnifiedToon, use Batch Convert first)");
                }
            }
        }
    }

    // ── Batch Conversion Logic ────────────────────────────────────────────────

    private void BatchConvertMaterials()
    {
        ClearLog();

        Shader targetShader = Shader.Find(UNIFIED_TOON_SHADER);
        if (targetShader == null)
        {
            log.Add("[Error] Shader 'Reliquary/UnifiedToon' not found.");
            EditorUtility.DisplayDialog("Shader Missing",
                "Reliquary/UnifiedToon shader not found.\nEnsure the shader file exists and compiles.",
                "OK");
            return;
        }

        List<Renderer> renderers = GatherAllRenderers();
        log.Add($"[Scene] Found {renderers.Count} renderers.");

        // Track unique materials to avoid converting the same shared material twice
        HashSet<int> processedMaterials = new HashSet<int>();

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null) continue;

            Material[] mats = renderer.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material mat = mats[i];
                if (mat == null) continue;

                int matId = mat.GetInstanceID();
                if (processedMaterials.Contains(matId)) continue;
                processedMaterials.Add(matId);

                string path = GetHierarchyPath(renderer.gameObject);

                if (ShouldSkipMaterial(mat))
                {
                    skipCount++;
                    log.Add($"  Skipped: {mat.name} (system shader)");
                    continue;
                }

                if (IsCustomAnimatedShader(mat))
                {
                    skipCount++;
                    log.Add($"  Skipped: {mat.name} (animated/custom: {mat.shader.name})");
                    continue;
                }

                // Already on UnifiedToon
                if (mat.shader.name == UNIFIED_TOON_SHADER)
                {
                    skipCount++;
                    continue;
                }

                // Check for read-only
                string assetPath = AssetDatabase.GetAssetPath(mat);
                if (!string.IsNullOrEmpty(assetPath) && assetPath.StartsWith("Packages/"))
                {
                    failCount++;
                    log.Add($"  Failed: {mat.name} (read-only package)");
                    continue;
                }

                try
                {
                    BackupMaterial(mat);
                    Undo.RecordObject(mat, "Convert to UnifiedToon");

                    // Preserve textures and colors
                    Texture baseTex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") :
                                     mat.HasProperty("_MainTex") ? mat.mainTexture : null;
                    Texture normalTex = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                    Color baseColor = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") :
                                     mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;

                    mat.shader = targetShader;

                    // Restore preserved data
                    if (baseTex != null) mat.SetTexture("_BaseMap", baseTex);
                    if (normalTex != null) mat.SetTexture("_BumpMap", normalTex);
                    mat.SetColor("_BaseColor", baseColor);

                    // Apply preset params if one is selected
                    if (selectedPreset != null)
                    {
                        selectedPreset.ApplyShaderParams(mat);
                    }

                    EditorUtility.SetDirty(mat);
                    successCount++;
                    log.Add($"  Converted: {mat.name}");
                }
                catch (System.Exception ex)
                {
                    failCount++;
                    log.Add($"  Failed: {mat.name} ({ex.Message})");
                }
            }
        }

        AssetDatabase.SaveAssets();
        log.Add($"[Done] Converted: {successCount}, Failed: {failCount}, Skipped: {skipCount}");
        Debug.Log($"{LOG_PREFIX} Batch conversion complete: {successCount} converted, {failCount} failed, {skipCount} skipped.");
    }

    // ── Restore Logic ─────────────────────────────────────────────────────────

    private void RestoreAllMaterials()
    {
        if (!EditorUtility.DisplayDialog("Restore Materials",
            $"Restore {backups.Count} materials to their original shaders?",
            "Restore", "Cancel"))
        {
            return;
        }

        ClearLog();

        Dictionary<int, Material> sceneMats = CollectSceneMaterials();
        int restored = 0;
        int failed = 0;

        foreach (var kvp in backups.ToList())
        {
            if (!sceneMats.TryGetValue(kvp.Key, out Material mat)) continue;

            try
            {
                Undo.RecordObject(mat, "Restore Material");

                Shader original = Shader.Find(kvp.Value.OriginalShaderName);
                if (original == null)
                {
                    failed++;
                    log.Add($"  Failed: {mat.name} (shader '{kvp.Value.OriginalShaderName}' not found)");
                    continue;
                }

                mat.shader = original;

                string colorProp = mat.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                mat.SetColor(colorProp, kvp.Value.BaseColor);

                if (!string.IsNullOrEmpty(kvp.Value.BaseTexturePath))
                {
                    Texture tex = AssetDatabase.LoadAssetAtPath<Texture>(kvp.Value.BaseTexturePath);
                    if (tex != null)
                    {
                        string texProp = mat.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                        mat.SetTexture(texProp, tex);
                    }
                }

                EditorUtility.SetDirty(mat);
                restored++;
                log.Add($"  Restored: {mat.name}");
            }
            catch (System.Exception ex)
            {
                failed++;
                log.Add($"  Failed: {mat.name} ({ex.Message})");
            }
        }

        backups.Clear();
        AssetDatabase.SaveAssets();

        log.Add($"[Restore] {restored} restored, {failed} failed.");
    }

    // ── Volume Helper ─────────────────────────────────────────────────────────

    private static void ApplyVolumeFromPreset(VolumeProfile profile, ArtStylePreset preset)
    {
        // Color Adjustments
        if (!profile.TryGet(out ColorAdjustments ca))
            ca = profile.Add<ColorAdjustments>(overrides: false);

        ca.active = true;
        ca.saturation.overrideState = true;
        ca.saturation.value = preset.saturation;
        ca.contrast.overrideState = true;
        ca.contrast.value = preset.contrast;
        ca.postExposure.overrideState = true;
        ca.postExposure.value = preset.postExposure;
        ca.hueShift.overrideState = true;
        ca.hueShift.value = preset.hueShift;
        ca.colorFilter.overrideState = true;
        ca.colorFilter.value = preset.colorFilter;

        // White Balance
        if (!profile.TryGet(out WhiteBalance wb))
            wb = profile.Add<WhiteBalance>(overrides: false);

        wb.active = true;
        wb.temperature.overrideState = true;
        wb.temperature.value = preset.temperature;
        wb.tint.overrideState = true;
        wb.tint.value = preset.tint;

        // Tonemapping
        if (!profile.TryGet(out Tonemapping tm))
            tm = profile.Add<Tonemapping>(overrides: false);

        tm.active = true;
        tm.mode.overrideState = true;
        tm.mode.value = (TonemappingMode)(int)preset.tonemapping;

        // Color Lookup (LUT)
        if (!profile.TryGet(out ColorLookup cl))
            cl = profile.Add<ColorLookup>(overrides: false);

        if (preset.lutTexture != null)
        {
            cl.active = true;
            cl.texture.overrideState = true;
            cl.texture.value = preset.lutTexture;
            cl.contribution.overrideState = true;
            cl.contribution.value = preset.lutContribution;
        }
        else
        {
            cl.active = false;
        }
    }

    // ── Renderer Gathering ────────────────────────────────────────────────────

    private List<Renderer> GatherAllRenderers()
    {
        List<Renderer> result = new List<Renderer>();
        result.AddRange(FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None));
        result.AddRange(FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None));
        return result;
    }

    private List<Renderer> GatherSelectedRenderers()
    {
        List<Renderer> result = new List<Renderer>();
        foreach (GameObject obj in Selection.gameObjects)
        {
            result.AddRange(obj.GetComponentsInChildren<MeshRenderer>(true));
            result.AddRange(obj.GetComponentsInChildren<SkinnedMeshRenderer>(true));
        }
        return result;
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

    private Dictionary<int, Material> CollectSceneMaterials()
    {
        Dictionary<int, Material> result = new Dictionary<int, Material>();
        foreach (Renderer r in GatherAllRenderers())
        {
            if (r == null) continue;
            foreach (Material m in r.sharedMaterials)
            {
                if (m != null) result[m.GetInstanceID()] = m;
            }
        }
        return result;
    }

    // ── Material Detection ────────────────────────────────────────────────────

    private static bool ShouldSkipMaterial(Material mat)
    {
        string shaderName = mat.shader.name.ToLower();
        string matName = mat.name.ToLower();

        if (shaderName.Contains("textmeshpro") ||
            shaderName.Contains("ui/") ||
            shaderName.Contains("skybox") ||
            shaderName.Contains("particles") ||
            shaderName.Contains("sprite"))
        {
            return true;
        }

        if (matName.Contains("doorframemarker"))
        {
            return true;
        }

        return false;
    }

    private static bool IsCustomAnimatedShader(Material mat)
    {
        string shaderName = mat.shader.name.ToLower();

        // Allow standard shaders to be converted
        if (shaderName.Contains("universal render pipeline/lit") ||
            shaderName.Contains("urp/lit") ||
            shaderName.Contains("universal render pipeline/simple lit") ||
            shaderName.Contains("standard"))
        {
            return false;
        }

        // Known animated/special shader patterns
        if (shaderName.Contains("water") ||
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

        // Detect time-based shaders by property inspection
        int propCount = mat.shader.GetPropertyCount();
        int animProps = 0;
        for (int i = 0; i < propCount; i++)
        {
            string propName = mat.shader.GetPropertyName(i);
            if (propName.Contains("Speed") ||
                propName.Contains("Flow") ||
                propName.Contains("Scroll") ||
                propName.Contains("Wave") ||
                propName.Contains("UVSpeed") ||
                propName == "_Time")
            {
                animProps++;
            }
        }

        return animProps >= 2;
    }

    // ── Backup ────────────────────────────────────────────────────────────────

    private static void BackupMaterial(Material mat)
    {
        int id = mat.GetInstanceID();
        if (backups.ContainsKey(id)) return;

        MaterialBackupData backup = new MaterialBackupData
        {
            OriginalShaderName = mat.shader.name,
            MaterialAssetPath = AssetDatabase.GetAssetPath(mat),
            BaseColor = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") :
                        mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white,
            BaseTexturePath = ""
        };

        Texture tex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") :
                     mat.HasProperty("_MainTex") ? mat.mainTexture : null;
        if (tex != null)
        {
            backup.BaseTexturePath = AssetDatabase.GetAssetPath(tex);
        }

        backups[id] = backup;
    }

    // ── Utility ───────────────────────────────────────────────────────────────

    private static string GetHierarchyPath(GameObject obj)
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
        log.Clear();
        successCount = 0;
        failCount = 0;
        skipCount = 0;
        logScrollPos = Vector2.zero;
    }

    private void RefreshPresetList()
    {
        string[] guids = AssetDatabase.FindAssets("t:ArtStylePreset");
        availablePresets = new ArtStylePreset[guids.Length];
        presetNames = new string[guids.Length];

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            availablePresets[i] = AssetDatabase.LoadAssetAtPath<ArtStylePreset>(path);
            presetNames[i] = availablePresets[i] != null ? availablePresets[i].displayName : path;
        }

        // Update index to match current selection
        presetIndex = -1;
        if (selectedPreset != null)
        {
            for (int i = 0; i < availablePresets.Length; i++)
            {
                if (availablePresets[i] == selectedPreset)
                {
                    presetIndex = i;
                    break;
                }
            }
        }
    }
}
