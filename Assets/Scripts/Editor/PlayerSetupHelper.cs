using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.Linq;

public class PlayerSetupHelper : EditorWindow
{
    [MenuItem("Tools/Setup Player Animator Controller")]
    private static void SetupPlayerAnimatorController()
    {
        string controllerPath = "Assets/Player/PlayerAnimatorController.controller";
        
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        bool isNew = false;
        
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            isNew = true;
        }
        
        controller.parameters = new AnimatorControllerParameter[0];
        
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsJumping", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsRunning", AnimatorControllerParameterType.Bool);
        controller.AddParameter("VelocityY", AnimatorControllerParameterType.Float);
        
        AnimatorStateMachine rootStateMachine = controller.layers[0].stateMachine;
        rootStateMachine.states = new ChildAnimatorState[0];
        rootStateMachine.anyStateTransitions = new AnimatorStateTransition[0];
        rootStateMachine.entryTransitions = new AnimatorTransition[0];
        
        AnimationClip idleClip = FindAnimationClip("Breathing Idle");
        AnimationClip walkClip = FindAnimationClip("Walking");
        AnimationClip runClip = FindAnimationClip("Running");
        AnimationClip jumpUpClip = FindAnimationClip("Jumping Up");
        AnimationClip fallingClip = FindAnimationClip("Falling Idle");
        AnimationClip landingClip = FindAnimationClip("Landing from falling");
        
        // Set loop settings for clips
        SetClipLoop(idleClip, true);
        SetClipLoop(walkClip, true);
        SetClipLoop(runClip, true);
        SetClipLoop(jumpUpClip, false);
        SetClipLoop(fallingClip, true);
        SetClipLoop(landingClip, false);
        
        // Ground states (looping animations)
        AnimatorState idleState = rootStateMachine.AddState("Idle", new Vector3(250, 100, 0));
        if (idleClip != null) idleState.motion = idleClip;
        
        AnimatorState walkState = rootStateMachine.AddState("Walk", new Vector3(250, 200, 0));
        if (walkClip != null) walkState.motion = walkClip;
        
        AnimatorState runState = rootStateMachine.AddState("Run", new Vector3(250, 300, 0));
        if (runClip != null) runState.motion = runClip;
        
        // Jump states - 3-state jump system
        AnimatorState jumpStartState = rootStateMachine.AddState("Jump Start", new Vector3(550, 100, 0));
        if (jumpUpClip != null) jumpStartState.motion = jumpUpClip;
        jumpStartState.writeDefaultValues = false;
        jumpStartState.speed = 1.5f; // Speed up the jump animation so it doesn't linger
        
        AnimatorState jumpFallingState = rootStateMachine.AddState("Jump Falling", new Vector3(550, 200, 0));
        if (fallingClip != null) jumpFallingState.motion = fallingClip;
        jumpFallingState.writeDefaultValues = false;
        
        AnimatorState jumpEndState = rootStateMachine.AddState("Jump End", new Vector3(550, 300, 0));
        if (landingClip != null) jumpEndState.motion = landingClip;
        jumpEndState.writeDefaultValues = false;
        jumpEndState.speed = 1.3f; // Speed up landing animation slightly
        
        rootStateMachine.defaultState = idleState;
        
        // Self-transitions for looping states (allows animations to repeat)
        AddSelfTransition(idleState);
        AddSelfTransition(walkState);
        AddSelfTransition(runState);
        AddSelfTransition(jumpFallingState);
        
        // Ground movement transitions
        AddTransition(idleState, walkState, "Speed", AnimatorConditionMode.Greater, 0.1f, 0.25f);
        AddTransition(walkState, idleState, "Speed", AnimatorConditionMode.Less, 0.1f, 0.25f);
        
        AddTransition(walkState, runState, "IsRunning", AnimatorConditionMode.If, 0, 0.15f);
        AddTransition(runState, walkState, "IsRunning", AnimatorConditionMode.IfNot, 0, 0.15f);
        
        // Jump transitions from each ground state (can jump from anywhere)
        AddTransition(idleState, jumpStartState, "IsJumping", AnimatorConditionMode.If, 0, 0.05f);
        AddTransition(walkState, jumpStartState, "IsJumping", AnimatorConditionMode.If, 0, 0.05f);
        AddTransition(runState, jumpStartState, "IsJumping", AnimatorConditionMode.If, 0, 0.05f);
        
        // 3-State Jump Sequence:
        // 1. Jump Start → Jump Falling (transition earlier - either by exit time OR when falling)
        AnimatorStateTransition startToFalling1 = jumpStartState.AddTransition(jumpFallingState);
        startToFalling1.hasExitTime = true;
        startToFalling1.exitTime = 0.6f; // Exit after 60% of jump animation
        startToFalling1.duration = 0.15f;
        
        AnimatorStateTransition startToFalling2 = jumpStartState.AddTransition(jumpFallingState);
        startToFalling2.hasExitTime = false;
        startToFalling2.duration = 0.15f;
        startToFalling2.AddCondition(AnimatorConditionMode.Less, 0f, "VelocityY"); // Or when velocity becomes negative
        
        // 2. Jump Falling → Jump End (when touching ground)
        AddTransition(jumpFallingState, jumpEndState, "IsGrounded", AnimatorConditionMode.If, 0, 0.15f);
        
        // 3. Jump End → Idle/Walk (after landing animation plays, and IsJumping is false)
        AnimatorStateTransition landingToIdle = jumpEndState.AddTransition(idleState);
        landingToIdle.hasExitTime = true;
        landingToIdle.exitTime = 0.7f; // Exit earlier at 70%
        landingToIdle.duration = 0.15f;
        landingToIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        landingToIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "IsJumping");
        
        AnimatorStateTransition landingToWalk = jumpEndState.AddTransition(walkState);
        landingToWalk.hasExitTime = true;
        landingToWalk.exitTime = 0.7f; // Exit earlier at 70%
        landingToWalk.duration = 0.15f;
        landingToWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        landingToWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "IsJumping");
        
        // 4. Jump End → Jump Start (if player jumps again immediately after landing)
        AddTransition(jumpEndState, jumpStartState, "IsJumping", AnimatorConditionMode.If, 0, 0.1f);
        
        AssetDatabase.SaveAssets();
        
        if (isNew)
            Debug.Log($"✅ NEW Animator Controller created with 3-state jump system");
        else
            Debug.Log($"✅ Animator Controller UPDATED with 3-state jump system");
        
        Debug.Log("Parameters: Speed, IsGrounded, IsJumping (BOOL), IsRunning, VelocityY");
        Debug.Log("Jump Sequence: Idle/Walk/Run → Jump Start (60% or falling) → Jump Falling → Jump End (70%) → Idle/Walk");
        Debug.Log("Jump End → Jump Start: Can jump again immediately after landing!");
        
        Selection.activeObject = controller;
        EditorGUIUtility.PingObject(controller);
    }
    
    private static AnimationClip FindAnimationClip(string clipName)
    {
        string[] guids = AssetDatabase.FindAssets($"{clipName} t:AnimationClip", new[] { "Assets/Player/Animation_player" });
        if (guids.Length > 0)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            Object[] objects = AssetDatabase.LoadAllAssetsAtPath(path);
            AnimationClip clip = objects.OfType<AnimationClip>().FirstOrDefault(c => c.name == clipName || c.name.Contains(clipName));
            if (clip != null)
            {
                Debug.Log($"✓ Found animation: {clipName} at {path}");
                return clip;
            }
        }
        Debug.LogWarning($"⚠ Animation not found: {clipName}");
        return null;
    }

    private static void SetClipLoop(AnimationClip clip, bool loop)
    {
        if (clip == null)
            return;

        string assetPath = AssetDatabase.GetAssetPath(clip);
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        
        if (importer != null)
        {
            ModelImporterClipAnimation[] clipAnimations = importer.clipAnimations;
            if (clipAnimations.Length == 0)
            {
                clipAnimations = importer.defaultClipAnimations;
            }

            bool changed = false;
            for (int i = 0; i < clipAnimations.Length; i++)
            {
                if (clipAnimations[i].name == clip.name)
                {
                    if (clipAnimations[i].loopTime != loop)
                    {
                        clipAnimations[i].loopTime = loop;
                        changed = true;
                        Debug.Log($"  → Set '{clip.name}' loop to {loop}");
                    }
                    break;
                }
            }

            if (changed)
            {
                importer.clipAnimations = clipAnimations;
                importer.SaveAndReimport();
            }
        }
        else
        {
            SerializedObject serializedClip = new SerializedObject(clip);
            SerializedProperty loopProp = serializedClip.FindProperty("m_AnimationClipSettings.m_LoopTime");
            if (loopProp != null && loopProp.boolValue != loop)
            {
                loopProp.boolValue = loop;
                serializedClip.ApplyModifiedProperties();
                Debug.Log($"  → Set '{clip.name}' loop to {loop}");
            }
        }
    }
    
    private static void AddTransition(AnimatorState from, AnimatorState to, string paramName, AnimatorConditionMode mode, float threshold, float duration)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.exitTime = 0;
        transition.duration = duration;
        transition.AddCondition(mode, threshold, paramName);
    }
    
    private static void AddSelfTransition(AnimatorState state)
    {
        AnimatorStateTransition selfTransition = state.AddTransition(state);
        selfTransition.hasExitTime = true;
        selfTransition.exitTime = 0.95f;
        selfTransition.duration = 0;
        selfTransition.hasFixedDuration = true;
    }
    
    private static void AddTransition(AnimatorState from, AnimatorState to, string param1, AnimatorConditionMode mode1, float threshold1, float duration, string param2, AnimatorConditionMode mode2, float threshold2)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.exitTime = 0;
        transition.duration = duration;
        transition.AddCondition(mode1, threshold1, param1);
        transition.AddCondition(mode2, threshold2, param2);
    }
    
    private static void AddAnyStateTransition(AnimatorStateMachine stateMachine, AnimatorState to, string triggerName, float duration)
    {
        AnimatorStateTransition transition = stateMachine.AddAnyStateTransition(to);
        transition.hasExitTime = false;
        transition.exitTime = 0;
        transition.duration = duration;
        transition.canTransitionToSelf = false;
        transition.AddCondition(AnimatorConditionMode.If, 0, triggerName);
    }
}
