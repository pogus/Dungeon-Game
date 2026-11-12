#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>Preserves the original take and derives its measured active stroke without the long rest tail.</summary>
public static class SwimCycleV7
{
    public const string Path = "Assets/_Game/Player/Animations/SurfaceSwimCycleV7.anim";
    public static string Build()
    {
        AnimationClip source = null;
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Player/Animations/SurfaceSwim.fbx"))
            if (asset is AnimationClip candidate && !candidate.name.StartsWith("__")) source = candidate;
        if (!source) throw new Exception("Source swimming take missing");
        const float start = 6f / 30f, end = 72f / 30f;
        float length = end - start;
        var loop = UnityEngine.Object.Instantiate(source); loop.name = "Surface Swim Cycle V7";
        foreach (var binding in AnimationUtility.GetCurveBindings(source))
        {
            var original = AnimationUtility.GetEditorCurve(source, binding);
            float first = original.Evaluate(start), drift = original.Evaluate(end) - first;
            const int intervals = 66;
            var keys = new Keyframe[intervals + 1];
            for (int i = 0; i <= intervals; i++)
            {
                float time = length * i / intervals;
                keys[i] = new Keyframe(time, original.Evaluate(start + time) - drift * i / intervals);
            }
            for (int i = 0; i <= intervals; i++)
            {
                int before = i == 0 ? intervals - 1 : i - 1, after = i == intervals ? 1 : i + 1;
                float tangent = (keys[after].value - keys[before].value) / (2f / 30f);
                keys[i].inTangent = keys[i].outTangent = tangent;
            }
            AnimationUtility.SetEditorCurve(loop, binding, new AnimationCurve(keys));
        }
        var settings = AnimationUtility.GetAnimationClipSettings(source);
        settings.startTime = 0; settings.stopTime = length; settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(loop, settings); loop.frameRate = 30;
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(Path);
        if (existing) { EditorUtility.CopySerialized(loop, existing); UnityEngine.Object.DestroyImmediate(loop); loop = existing; }
        else AssetDatabase.CreateAsset(loop, Path);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Game/Player/PlayerAnimatorController.controller");
        bool assigned = false;
        foreach (var state in controller.layers[0].stateMachine.states) if (state.state.name == "Surface Swim")
        { state.state.motion = loop; EditorUtility.SetDirty(state.state); assigned = true; }
        if (!assigned) throw new Exception("Shared Surface Swim state missing");
        EditorUtility.SetDirty(loop); EditorUtility.SetDirty(controller); AssetDatabase.SaveAssets();
        return "Source frames 6..72 (0.2..2.4s) -> 2.2s continuously moving, value/velocity-matched Humanoid loop; original FBX unchanged.";
    }
    public static string Check()
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Path);
        if (!clip || !clip.humanMotion || !clip.isLooping) throw new Exception("Humanoid looping cycle missing");
        var curves = AnimationUtility.GetCurveBindings(clip);
        var report = new StringBuilder(); float min = float.MaxValue, max = 0, seam = 0;
        for (int i = 0; i < 110; i++)
        {
            float t0 = Mathf.Repeat(i * .1f, clip.length), t1 = Mathf.Repeat(i * .1f + .1f, clip.length), motion = 0;
            foreach (var binding in curves)
            {
                if (binding.propertyName.StartsWith("Root") || binding.propertyName.StartsWith("Motion")) continue;
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                motion += Mathf.Abs(curve.Evaluate(t1) - curve.Evaluate(t0));
                seam = Mathf.Max(seam, Mathf.Abs(curve.Evaluate(0) - curve.Evaluate(clip.length)));
            }
            min = Mathf.Min(min, motion); max = Mathf.Max(max, motion);
        }
        report.AppendLine("5 loops / 110 windows: min motion=" + min + " max=" + max + " seam=" + seam);
        if (min < max * .03f || seam > .001f) throw new Exception("Stroke still pauses or jumps at repeat boundary: " + report);
        report.AppendLine("PASS sustained motion and exact curve-value seam over five loops; visible pose/Play check still required.");
        File.WriteAllText("Docs/Hub/Overnight/reports/V7/swim_cycle_check.txt", report.ToString());
        return report.ToString();
    }
}
#endif
