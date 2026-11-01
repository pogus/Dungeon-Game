using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Builds the air poses for the "Air" blend tree (Jump Start / Jump Falling) from the two-foot
/// standing jump, so the player no longer jumps with one knee up and kicks the legs in the fall:
///   rise (VelocityY  5) : Jump UP.anim pose at 0.72 s, held (legs extending after push-off)
///   apex (VelocityY  0) : Jump UP.anim pose at 0.83 s, held (top of the jump)
///   fall (VelocityY -6) : falling idle.anim            (calm fall, loops)
/// The held poses are as long as the fall loop. A blend tree plays its clips time-synced at the
/// weighted average of their lengths, so a 0.03 s pose next to the 0.7 s loop made the whole tree -
/// and the fall loop's legs - run many times too fast near the top of every jump.
/// Root Y is baked on Original with a set root height, close to the idle pose (RootT.y 0.96). "Based Upon
/// Feet" computes nothing useful on these hand-built clips: it drew the hips at the capsule base, about
/// 0.75 m low, and the feet guard then popped the whole body up 0.6 m at every takeoff.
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
    private const float RiseRootY = 1.0f;
    private const float ApexRootY = 1.0f;

    static TwoFootAirPoses()
    {
        EditorApplication.delayCall += () => { if (NeedsBuild()) Build(); };
    }

    // Missing, or built by the first version (short clips that sped the tree up).
    private static bool NeedsBuild()
    {
        var rise = AssetDatabase.LoadAssetAtPath<AnimationClip>(RisePath);
        return rise == null || rise.length < 0.5f
            || AnimationUtility.GetAnimationClipSettings(rise).heightFromFeet;
    }

    [MenuItem("Tools/Reliquary/Animation/Use Two-Foot Jump Poses")]
    public static void Build()
    {
        var jump = AssetDatabase.LoadAssetAtPath<AnimationClip>(JumpSource);
        var fall = AssetDatabase.LoadAssetAtPath<AnimationClip>(FallSource);
        if (jump == null || fall == null) { Debug.LogError("[TwoFootAirPoses] Source clips missing."); return; }

        var fallLoop = Trim(fall, 0f, fall.length, FallPath, loop: true);
        var rise = Hold(jump, 0.72f, fall.length, RisePath, RiseRootY);
        var apex = Hold(jump, jump.length - 0.001f, fall.length, ApexPath, ApexRootY);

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

    // One pose of a clip held for `length` seconds (a looping still).
    private static AnimationClip Hold(AnimationClip src, float time, float length, string path, float rootY)
    {
        var clip = new AnimationClip { frameRate = 30f };
        foreach (var binding in AnimationUtility.GetCurveBindings(src))
        {
            float v = binding.propertyName == "RootT.y" ? rootY : AnimationUtility.GetEditorCurve(src, binding).Evaluate(time);
            AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, length, v));
        }
        return Save(clip, path, loop: true);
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
        return Save(clip, path, loop);
    }

    private static AnimationClip Save(AnimationClip clip, string path, bool loop)
    {
        var set = AnimationUtility.GetAnimationClipSettings(clip);
        set.loopTime = loop;
        set.loopBlend = false;
        set.loopBlendOrientation = true;  set.keepOriginalOrientation = true;
        set.loopBlendPositionY = true;    set.keepOriginalPositionY = true; set.heightFromFeet = false;
        set.loopBlendPositionXZ = true;   set.keepOriginalPositionXZ = false;
        AnimationUtility.SetAnimationClipSettings(clip, set);

        // Overwrite in place so the asset keeps its GUID.
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing == null) { AssetDatabase.CreateAsset(clip, path); return clip; }
        EditorUtility.CopySerialized(clip, existing);
        existing.name = Path.GetFileNameWithoutExtension(path);
        EditorUtility.SetDirty(existing);
        return existing;
    }
}
