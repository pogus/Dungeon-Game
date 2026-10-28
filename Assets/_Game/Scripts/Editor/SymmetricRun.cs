using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// The Mixamo run (run_loop) is lopsided: the right knee folds to -140 deg against -125 on the left,
/// and the left foot flexes 65 deg against 49 on the right. On the short elf legs that reads as
/// one heel kicking up and one foot flipping. This plays the run 50/50 with its own mirror, half a
/// cycle later, so each leg gets the average of both sides - same timing, symmetric legs.
///
/// Swaps the run in the "Locomotion" blend tree for a nested "RunSymmetric" tree (blend parameter
/// RunMirrorMix, default 0.5, never set by code). Runs once automatically and from
/// Tools > Reliquary > Animation > Use Symmetric Run. To undo, put run_loop back on the Locomotion
/// tree's run slot.
/// </summary>
[InitializeOnLoad]
public static class SymmetricRun
{
    private const string ControllerPath = "Assets/_Game/Player/PlayerAnimatorController.controller";
    private const string LocomotionTree = "Locomotion";
    private const string SymTreeName = "RunSymmetric";
    private const string RunClipName = "run_loop";
    private const string MixParam = "RunMirrorMix";

    static SymmetricRun()
    {
        EditorApplication.delayCall += () =>
        {
            if (FindTree(SymTreeName) == null && FindTree(LocomotionTree) != null) Apply();
        };
    }

    [MenuItem("Tools/Reliquary/Animation/Use Symmetric Run")]
    public static void Apply()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        var loco = FindTree(LocomotionTree);
        if (controller == null || loco == null) { Debug.LogError("[SymmetricRun] No Locomotion blend tree."); return; }
        if (FindTree(SymTreeName) != null) { Debug.Log("[SymmetricRun] Already applied."); return; }

        var children = loco.children;
        int runIndex = System.Array.FindIndex(children, c => c.motion is AnimationClip clip && clip.name == RunClipName);
        if (runIndex < 0) { Debug.LogError($"[SymmetricRun] No '{RunClipName}' in the Locomotion tree."); return; }
        var run = (AnimationClip)children[runIndex].motion;

        if (controller.parameters.All(p => p.name != MixParam))
            controller.AddParameter(new AnimatorControllerParameter
            { name = MixParam, type = AnimatorControllerParameterType.Float, defaultFloat = 0.5f });

        var sym = new BlendTree
        {
            name = SymTreeName,
            blendType = BlendTreeType.Simple1D,
            blendParameter = MixParam,
            useAutomaticThresholds = false,
            hideFlags = HideFlags.HideInHierarchy
        };
        AssetDatabase.AddObjectToAsset(sym, controller);
        sym.children = new[]
        {
            new ChildMotion { motion = run, threshold = 0f, timeScale = 1f },
            new ChildMotion { motion = run, threshold = 1f, timeScale = 1f, mirror = true, cycleOffset = 0.5f },
        };

        children[runIndex].motion = sym;
        loco.children = children;

        EditorUtility.SetDirty(sym);
        EditorUtility.SetDirty(loco);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[SymmetricRun] Run now plays 50/50 with its mirror (RunSymmetric) - both legs move the same.");
    }

    private static BlendTree FindTree(string name)
        => AssetDatabase.LoadAllAssetsAtPath(ControllerPath).OfType<BlendTree>().FirstOrDefault(t => t.name == name);
}
