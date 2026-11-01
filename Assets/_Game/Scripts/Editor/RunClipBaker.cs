using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Makes a tuned copy of a Humanoid run clip as a looping .anim, working on the muscle curves, so the
/// source FBX stays as it is and nothing extra runs in the game.
///   hipScale         how much of the hips' swing to keep (1 = all, 0 = none); the mean lean stays.
///   spineTwistScale  the same for the spine's twist, which has to follow or the chest overturns.
///   legShift         added to Upper Leg In-Out: negative brings the legs together.
///   legTwistShift    added to Upper Leg Twist In-Out: turns the knees in or out.
///   raiseMetres      lifts the body, for a clip whose feet go through the floor (the feet guard would
///                    otherwise push the body up in small steps).
///   smoothPasses     1-2-1 filter passes over the whole loop, to take out jitter.
/// The clip is resampled at 60 Hz and rotated so it starts with the left leg furthest forward. That
/// keeps all baked runs in step, so a blend between two of them doesn't cross the legs.
/// </summary>
public static class RunClipBaker
{
    private const string ControllerPath = "Assets/_Game/Player/PlayerAnimatorController.controller";
    private const string LeftLegSwing = "Left Upper Leg Front-Back";
    private const float SampleRate = 60f;
    private const float runPureFrom = 4.2f;  // where the walk has fully become the run
    private const float runPureUpTo = 4.9f;  // the prefab's runSpeed
    // RootT is in the avatar's own units: measured on the elves, 1 unit of RootT is 0.7257 m.
    private const float MetresPerRootUnit = 0.7257f;

    public static string Bake(string srcPath, string dstPath, float hipScale, float spineTwistScale,
                              float legShift, float legTwistShift, float raiseMetres, int smoothPasses)
    {
        // Keyframe reduction leaves uneven keys; read every frame the file really has.
        var importer = (ModelImporter)AssetImporter.GetAtPath(srcPath);
        if (importer.animationCompression != ModelImporterAnimationCompression.Off)
        {
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.SaveAndReimport();
        }
        var src = AssetDatabase.LoadAllAssetsAtPath(srcPath).OfType<AnimationClip>()
            .First(c => !c.name.StartsWith("__preview__"));

        var settings = AnimationUtility.GetAnimationClipSettings(src);
        float length = src.length;
        int n = Mathf.Max(8, Mathf.RoundToInt(length * SampleRate));
        var bindings = AnimationUtility.GetCurveBindings(src);

        float[][] data = new float[bindings.Length][];
        for (int b = 0; b < bindings.Length; b++)
        {
            var curve = AnimationUtility.GetEditorCurve(src, bindings[b]);
            data[b] = new float[n];
            // The file's last frame doesn't quite match its first. Share the gap across the whole
            // cycle, or the loop jumps at the seam once the importer's Loop Pose no longer hides it.
            float gap = curve.Evaluate(length) - curve.Evaluate(0f);
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                data[b][i] = curve.Evaluate(length * u) - gap * u;
            }
        }

        int Index(string property) => System.Array.FindIndex(bindings, x => x.propertyName == property);

        // Hips: pull every orientation towards the clip's mean, which keeps the lean.
        int qx = Index("RootQ.x"), qy = Index("RootQ.y"), qz = Index("RootQ.z"), qw = Index("RootQ.w");
        var mean = new Vector4();
        for (int i = 0; i < n; i++)
        {
            var v = new Vector4(data[qx][i], data[qy][i], data[qz][i], data[qw][i]);
            if (Vector4.Dot(v, mean) < 0f) v = -v;
            mean += v;
        }
        mean.Normalize();
        var meanQ = new Quaternion(mean.x, mean.y, mean.z, mean.w);
        for (int i = 0; i < n; i++)
        {
            var q = new Quaternion(data[qx][i], data[qy][i], data[qz][i], data[qw][i]);
            q = Quaternion.SlerpUnclamped(meanQ, q, hipScale);
            data[qx][i] = q.x; data[qy][i] = q.y; data[qz][i] = q.z; data[qw][i] = q.w;
        }

        // Spine twist follows, around its own mean.
        foreach (var name in new[] { "Spine Twist Left-Right", "Chest Twist Left-Right", "UpperChest Twist Left-Right" })
        {
            int b = Index(name);
            if (b < 0) continue;
            float avg = data[b].Average();
            for (int i = 0; i < n; i++) data[b][i] = avg + (data[b][i] - avg) * spineTwistScale;
        }

        foreach (var name in new[] { "Left Upper Leg In-Out", "Right Upper Leg In-Out" })
            for (int i = 0, b = Index(name); b >= 0 && i < n; i++) data[b][i] += legShift;
        foreach (var name in new[] { "Left Upper Leg Twist In-Out", "Right Upper Leg Twist In-Out" })
            for (int i = 0, b = Index(name); b >= 0 && i < n; i++) data[b][i] += legTwistShift;

        int ty = Index("RootT.y");
        for (int i = 0; ty >= 0 && i < n; i++) data[ty][i] += raiseMetres / MetresPerRootUnit;

        // Smooth round the loop.
        for (int pass = 0; pass < smoothPasses; pass++)
            for (int b = 0; b < data.Length; b++)
            {
                var old = (float[])data[b].Clone();
                for (int i = 0; i < n; i++)
                    data[b][i] = (old[(i + n - 1) % n] + 2f * old[i] + old[(i + 1) % n]) * 0.25f;
            }

        // Start on the left leg's furthest forward point.
        int swing = Index(LeftLegSwing);
        int start = 0;
        for (int i = 1; swing >= 0 && i < n; i++) if (data[swing][i] > data[swing][start]) start = i;

        var dst = AssetDatabase.LoadAssetAtPath<AnimationClip>(dstPath);
        if (dst == null)
        {
            dst = new AnimationClip();
            AssetDatabase.CreateAsset(dst, dstPath);
        }
        dst.ClearCurves();
        dst.frameRate = SampleRate;
        float dt = length / n;
        for (int b = 0; b < bindings.Length; b++)
        {
            var keys = new Keyframe[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float prev = data[b][(start + i + n - 1) % n], next = data[b][(start + i + 1) % n];
                float slope = (next - prev) / (2f * dt);
                keys[i] = new Keyframe(i * dt, data[b][(start + i) % n], slope, slope);
            }
            AnimationUtility.SetEditorCurve(dst, bindings[b], new AnimationCurve(keys));
        }

        settings.startTime = 0f;
        settings.stopTime = length;
        settings.loopTime = true;
        settings.loopBlend = false; // the loop is already closed above
        settings.cycleOffset = 0f;
        AnimationUtility.SetAnimationClipSettings(dst, settings);
        dst.EnsureQuaternionContinuity();
        EditorUtility.SetDirty(dst);
        AssetDatabase.SaveAssets();
        return $"{dstPath}: {length:F3} s, {n} samples, {bindings.Length} curves, starts at {start}";
    }

    /// <summary>
    /// Puts the run on RunSymmetric and adds the super sprint to the Locomotion tree at sprintThreshold,
    /// with its own 50/50 mirror tree. Safe to run again.
    /// </summary>
    public static string Install(string runPath, string sprintPath, float sprintThreshold)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        var trees = AssetDatabase.LoadAllAssetsAtPath(ControllerPath).OfType<BlendTree>().ToList();
        var loco = trees.First(t => t.name == "Locomotion");
        var runTree = trees.First(t => t.name == "RunSymmetric");
        var sprintTree = trees.FirstOrDefault(t => t.name == "SprintSymmetric");
        var run = AssetDatabase.LoadAssetAtPath<AnimationClip>(runPath);
        var sprint = AssetDatabase.LoadAssetAtPath<AnimationClip>(sprintPath);

        SetMirrored(runTree, run);

        if (sprintTree == null)
        {
            sprintTree = new BlendTree
            {
                name = "SprintSymmetric",
                blendType = BlendTreeType.Simple1D,
                blendParameter = runTree.blendParameter,
                useAutomaticThresholds = false,
                hideFlags = HideFlags.HideInHierarchy
            };
            AssetDatabase.AddObjectToAsset(sprintTree, controller);
        }
        SetMirrored(sprintTree, sprint);

        // The run sits on the tree twice, so it stays pure all the way up to the normal run speed.
        // With one entry the blend towards the sprint starts below that speed and the sprint leaks in.
        var children = loco.children.Where(c => c.motion != sprintTree && !(c.motion == runTree && c.threshold > runPureFrom)).ToList();
        children.Add(new ChildMotion { motion = runTree, threshold = runPureUpTo, timeScale = 1f, directBlendParameter = "Blend" });
        children.Add(new ChildMotion { motion = sprintTree, threshold = sprintThreshold, timeScale = 1f, directBlendParameter = "Blend" });
        loco.children = children.ToArray();

        EditorUtility.SetDirty(runTree);
        EditorUtility.SetDirty(sprintTree);
        EditorUtility.SetDirty(loco);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return "Locomotion: " + string.Join(", ", loco.children.Select(c => $"{c.motion.name}@{c.threshold}"));
    }

    private static void SetMirrored(BlendTree tree, AnimationClip clip)
    {
        tree.children = new[]
        {
            new ChildMotion { motion = clip, threshold = 0f, timeScale = 1f },
            new ChildMotion { motion = clip, threshold = 1f, timeScale = 1f, mirror = true, cycleOffset = 0.5f },
        };
    }
}
