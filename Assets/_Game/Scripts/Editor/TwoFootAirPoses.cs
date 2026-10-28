using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Builds the air poses for the "Air" blend tree (Jump Start / Jump Falling) from the two-foot
/// standing jump, so the player no longer jumps with one knee up and kicks the legs in the fall:
///   rise (VelocityY  5) : Jump UP.anim  0.62 - 0.80 s  (legs extending after push-off)
///   apex (VelocityY  0) : Jump UP.anim  0.80 - 0.83 s  (top of the jump, held)
///   fall (VelocityY -6) : falling idle.anim            (calm fall, loops)
/// The new clips follow the import rules in Docs/ANIMATION_SYSTEM.md: Root Y baked, based on Feet.
///
/// Runs once automatically (when the clips don't exist yet) and from
/// Tools > Reliquary > Animation > Use Two-Foot Jump Poses. To go back, put air_rise, air_apex and
/// fall_loop_b back on the Air blend tree - those clips are untouched.
/// </summary>
[InitializeOnLoad]
public static class TwoFootAirPoses
{
    private const string ControllerPath = "Assets/_Game/Player/PlayerAnimatorController.controller";
    private const string AnimDir = "Assets/_Game/Player/Animations";
    private const string JumpSource = AnimDir + "/Jump UP.anim";
    private const string FallSource = AnimDir + "/falling idle.anim";
    private const string RisePath = AnimDir + "/air_rise_2foot.anim";
    private const string ApexPath = AnimDir + "/air_apex_2foot.anim";
    private const string FallPath = AnimDir + "/air_fall_2foot.anim";
    private const string AirTreeName = "Air";

    static TwoFootAirPoses()
    {
        if (!File.Exists(RisePath))
            EditorApplication.delayCall += () => { if (!File.Exists(RisePath)) Build(); };
    }

    [MenuItem("Tools/Reliquary/Animation/Use Two-Foot Jump Poses")]
    public static void Build()
    {
        var jump = AssetDatabase.LoadAssetAtPath<AnimationClip>(JumpSource);
        var fall = AssetDatabase.LoadAssetAtPath<AnimationClip>(FallSource);
        if (jump == null || fall == null) { Debug.LogError("[TwoFootAirPoses] Source clips missing."); return; }

        var rise = Trim(jump, 0.62f, 0.80f, RisePath, loop: false);
        var apex = Trim(jump, 0.80f, jump.length, ApexPath, loop: false);
        var fallLoop = Trim(fall, 0f, fall.length, FallPath, loop: true);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        var tree = AssetDatabase.LoadAllAssetsAtPath(ControllerPath).OfType<BlendTree>()
            .FirstOrDefault(t => t.name == AirTreeName);
        if (controller == null || tree == null) { Debug.LogError($"[TwoFootAirPoses] No '{AirTreeName}' blend tree."); return; }

        var children = tree.children;
        for (int i = 0; i < children.Length; i++)
        {
            float th = children[i].threshold;
            children[i].motion = th < -0.5f ? fallLoop : th > 0.5f ? rise : apex;
        }
        tree.children = children;
        EditorUtility.SetDirty(tree);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[TwoFootAirPoses] Air blend tree now uses the two-foot jump poses (air_rise_2foot, air_apex_2foot, air_fall_2foot).");
    }

    // Copies [from, to] of a humanoid clip into a new clip starting at 0, sampled at 30 fps.
    private static AnimationClip Trim(AnimationClip src, float from, float to, string path, bool loop)
    {
        var clip = new AnimationClip { frameRate = 30f };
        float len = Mathf.Max(to - from, 1f / 30f);
        int frames = Mathf.Max(1, Mathf.RoundToInt(len * 30f));

        foreach (var binding in AnimationUtility.GetCurveBindings(src))
        {
            var curve = AnimationUtility.GetEditorCurve(src, binding);
            var keys = new Keyframe[frames + 1];
            for (int f = 0; f <= frames; f++)
            {
                float t = f / (float)frames * len;
                keys[f] = new Keyframe(t, curve.Evaluate(from + t));
            }
            var trimmed = new AnimationCurve(keys);
            for (int k = 0; k < keys.Length; k++) trimmed.SmoothTangents(k, 0f);
            AnimationUtility.SetEditorCurve(clip, binding, trimmed);
        }

        var set = AnimationUtility.GetAnimationClipSettings(clip);
        set.loopTime = loop;
        set.loopBlend = false;
        set.loopBlendOrientation = true;  set.keepOriginalOrientation = true;
        set.loopBlendPositionY = true;    set.keepOriginalPositionY = false; set.heightFromFeet = true;
        set.loopBlendPositionXZ = true;   set.keepOriginalPositionXZ = false;
        AnimationUtility.SetAnimationClipSettings(clip, set);

        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }
}
