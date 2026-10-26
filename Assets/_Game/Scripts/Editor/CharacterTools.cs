using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Turns every folder under Assets/_Game/Characters into a playable character.
///
/// To add a character: make a folder (e.g. Characters/MossElf) holding a Mixamo-rigged FBX
/// (mixamorig:* bones) and its colour texture (png/jpg/tga), optionally a character.json sidecar
/// { "id", "displayName", "order", "armSpreadDegrees" }, then run
/// Tools/Reliquary/Characters/Rebuild Characters. It sets the FBX up as Humanoid, makes the
/// material, scales the model to the shared height, renders the lobby icon and adds the
/// character to the roster - the lobby and the game pick it up from there.
/// </summary>
public static class CharacterTools
{
    public const string Root = "Assets/_Game/Characters";
    private const string ResourcesDir = Root + "/Resources";
    private const string SharedDir = Root + "/_Shared";
    private const string RosterPath = ResourcesDir + "/CharacterRoster.asset";
    private const string PreviewControllerPath = SharedDir + "/CharacterPreview.controller";
    private const string IdleClipPath = "Assets/_Game/Player/Animations/idle.anim";

    /// <summary>Every character is scaled to this height (metres, rest pose) - the player capsule is 1.8 m.</summary>
    public const float TargetHeight = 1.75f;

    private const int IconSize = 256;

    [Serializable]
    private class Sidecar
    {
        public string id;
        public string displayName;
        public int order = 1000;
        public float armSpreadDegrees = 20f;
    }

    [MenuItem("Tools/Reliquary/Characters/Rebuild Characters")]
    public static void RebuildAll()
    {
        EnsureFolder(ResourcesDir);
        EnsureFolder(SharedDir);
        var roster = LoadOrCreate<CharacterRoster>(RosterPath);
        roster.previewController = EnsurePreviewController();

        var built = new List<(CharacterDefinition def, int order)>();
        foreach (var folder in AssetDatabase.GetSubFolders(Root))
        {
            var name = Path.GetFileName(folder);
            if (name == "Resources" || name.StartsWith("_")) continue;
            try
            {
                var result = BuildCharacter(folder);
                if (result.def != null) built.Add(result);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Characters] {folder}: {e}");
            }
        }

        roster.characters = built.OrderBy(b => b.order).ThenBy(b => b.def.displayName).Select(b => b.def).ToList();
        EditorUtility.SetDirty(roster);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Characters] Roster: {string.Join(", ", roster.characters.Select(c => c.displayName))}");
    }

    private static (CharacterDefinition def, int order) BuildCharacter(string folder)
    {
        var name = Path.GetFileName(folder);
        var files = Directory.GetFiles(folder).Select(f => f.Replace('\\', '/')).ToArray();
        var fbx = files.FirstOrDefault(f => f.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase));
        if (fbx == null)
        {
            Debug.LogWarning($"[Characters] {folder}: no FBX, skipped.");
            return (null, 0);
        }

        var sidecar = new Sidecar { id = name.ToLowerInvariant(), displayName = name };
        var sidecarPath = folder + "/character.json";
        if (File.Exists(sidecarPath))
            JsonUtility.FromJsonOverwrite(File.ReadAllText(sidecarPath), sidecar);

        var texPath = files.FirstOrDefault(f => !f.EndsWith("_Icon.png") &&
            (f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".tga", StringComparison.OrdinalIgnoreCase)));
        Texture2D texture = null;
        if (texPath != null)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            if (ti.maxTextureSize != 2048 || !ti.sRGBTexture || ti.textureType != TextureImporterType.Default)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
            texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        var material = BuildMaterial(folder + "/" + name + "_Mat.mat", texture);
        var avatar = ImportModel(fbx, material, sidecar.armSpreadDegrees);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);

        var defPath = folder + "/" + name + "_Character.asset";
        var def = LoadOrCreate<CharacterDefinition>(defPath);
        if (string.IsNullOrEmpty(def.id)) def.id = sidecar.id;
        def.displayName = sidecar.displayName;
        def.modelPrefab = model;
        def.avatar = avatar;
        def.modelScale = TargetHeight / Mathf.Max(0.01f, MeasureHeight(model));
        def.icon = RenderIcon(def, folder + "/" + name + "_Icon.png");
        EditorUtility.SetDirty(def);

        if (avatar == null || !avatar.isHuman || !avatar.isValid)
            Debug.LogError($"[Characters] {name}: avatar is not a valid Humanoid - check the rig uses mixamorig:* bones.", def);

        return (def, sidecar.order);
    }

    private static Material BuildMaterial(string path, Texture2D texture)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", texture);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Humanoid import, our material on every slot, upper arms rotated out by the spread.</summary>
    private static Avatar ImportModel(string fbx, Material material, float armSpreadDegrees)
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
        imp.animationType = ModelImporterAnimationType.Human;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        imp.importAnimation = false;
        imp.importCameras = false;
        imp.importLights = false;
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        imp.SaveAndReimport();

        // Point every source material at ours.
        foreach (var m in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>())
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), material);

        // Chibi torsos are wider than the body these clips were made on; without this the hands sink
        // into the hips. Widening the low end of "Arm Down-Up" holds a relaxed arm further out.
        var hd = imp.humanDescription;
        var human = hd.human;
        for (int i = 0; i < human.Length; i++)
        {
            if (human[i].humanName != HumanTrait.BoneName[(int)HumanBodyBones.LeftUpperArm] &&
                human[i].humanName != HumanTrait.BoneName[(int)HumanBodyBones.RightUpperArm])
                continue;
            int bone = Array.IndexOf(HumanTrait.BoneName, human[i].humanName);
            var limit = human[i].limit;
            limit.useDefaultValues = false;
            var min = Vector3.zero; var max = Vector3.zero;
            for (int dof = 0; dof < 3; dof++)
            {
                int muscle = HumanTrait.MuscleFromBone(bone, dof);
                if (muscle < 0) continue;
                min[dof] = HumanTrait.GetMuscleDefaultMin(muscle);
                max[dof] = HumanTrait.GetMuscleDefaultMax(muscle);
                if (HumanTrait.MuscleName[muscle].Contains("Down-Up"))
                    min[dof] += armSpreadDegrees;
            }
            limit.min = min;
            limit.max = max;
            human[i].limit = limit;
        }
        hd.human = human;
        imp.humanDescription = hd;
        imp.SaveAndReimport();

        return AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
    }

    private static float MeasureHeight(GameObject model)
    {
        var go = UnityEngine.Object.Instantiate(model);
        go.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            // Rest pose: an un-animated instance's renderer bounds are the bind-pose bounds in world space.
            var renderers = go.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (renderers.Length == 0) return 1f;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds.size.y;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    /// <summary>Head-and-shoulders portrait in the idle pose, transparent background.</summary>
    private static Sprite RenderIcon(CharacterDefinition def, string path)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            var go = preview.InstantiatePrefabInScene(def.modelPrefab);
            go.transform.localScale = Vector3.one * def.modelScale;
            var animator = go.GetComponent<Animator>();
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
            if (animator != null && idle != null)
            {
                animator.avatar = def.avatar;
                idle.SampleAnimation(go, 1f);
            }

            var head = animator != null ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            var neck = animator != null ? animator.GetBoneTransform(HumanBodyBones.Neck) : null;
            float top = go.GetComponentsInChildren<Renderer>().Select(r => r.bounds.max.y).DefaultIfEmpty(TargetHeight).Max();
            var headPos = head != null ? head.position : new Vector3(0, TargetHeight * 0.8f, 0);
            float bottom = (neck != null ? neck.position.y : headPos.y) - (top - headPos.y) * 0.35f;
            var center = new Vector3(headPos.x, (top + bottom) * 0.5f, headPos.z);
            float span = (top - bottom) * 1.15f;

            var cam = preview.camera;
            cam.fieldOfView = 25f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            float dist = span * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var dir = Quaternion.Euler(0, 20f, 0) * go.transform.forward;
            cam.transform.position = center + dir * dist + Vector3.up * span * 0.05f;
            cam.transform.LookAt(center);

            preview.lights[0].intensity = 1.6f;
            preview.lights[0].transform.rotation = Quaternion.LookRotation(-dir + Vector3.down * 0.6f + go.transform.right * 0.4f);
            preview.lights[1].intensity = 0.9f;
            preview.ambientColor = new Color(0.6f, 0.6f, 0.65f);

            // The preview target has no usable alpha, so render on black and on white:
            // alpha = 1 - (white - black), colour = black / alpha.
            var onBlack = RenderPixels(preview, Color.black);
            var onWhite = RenderPixels(preview, Color.white);
            var outPixels = new Color[onBlack.Length];
            for (int i = 0; i < outPixels.Length; i++)
            {
                float a = Mathf.Clamp01(1f - (onWhite[i].r - onBlack[i].r + onWhite[i].g - onBlack[i].g + onWhite[i].b - onBlack[i].b) / 3f);
                outPixels[i] = a > 0.001f ? new Color(onBlack[i].r / a, onBlack[i].g / a, onBlack[i].b / a, a) : Color.clear;
            }
            var tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            tex.SetPixels(outPixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
        finally
        {
            preview.Cleanup();
        }

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Color[] RenderPixels(PreviewRenderUtility preview, Color background)
    {
        preview.camera.backgroundColor = background;
        preview.BeginStaticPreview(new Rect(0, 0, IconSize, IconSize));
        preview.Render(true);
        var tex = preview.EndStaticPreview();
        var pixels = tex.GetPixels();
        UnityEngine.Object.DestroyImmediate(tex);
        return pixels;
    }

    private static RuntimeAnimatorController EnsurePreviewController()
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(PreviewControllerPath);
        if (ctrl != null) return ctrl;
        ctrl = AnimatorController.CreateAnimatorControllerAtPath(PreviewControllerPath);
        var state = ctrl.layers[0].stateMachine.AddState("Idle");
        state.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
        return ctrl;
    }

    private static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
    }
}
