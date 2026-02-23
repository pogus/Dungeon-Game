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
        controller.AddParameter("IsWallSliding", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsLedgeHanging", AnimatorControllerParameterType.Bool);
        controller.AddParameter("ClimbLedge", AnimatorControllerParameterType.Trigger);
        
        AnimatorStateMachine rootStateMachine = controller.layers[0].stateMachine;
        rootStateMachine.states = new ChildAnimatorState[0];
        rootStateMachine.anyStateTransitions = new AnimatorStateTransition[0];
        rootStateMachine.entryTransitions = new AnimatorTransition[0];
        
        AnimationClip idleClip = FindAnimationClip("idle");
        AnimationClip walkClip = FindAnimationClip("walking");
        AnimationClip runClip = FindAnimationClip("running");
        AnimationClip jumpUpClip = FindAnimationClip("Jump UP");
        AnimationClip fallingClip = FindAnimationClip("falling idle");
        AnimationClip landingClip = FindAnimationClip("Landing from falling");
        AnimationClip wallHangClip = FindAnimationClip("Braced Hang");
        AnimationClip wallIdleClip = FindAnimationClip("hanging idle");
        AnimationClip wallDropClip = FindAnimationClip("Braced Hang Drop");
        AnimationClip ledgeClimbClip = FindAnimationClip("Braced to Crouch");
        
        // Set loop settings for clips
        SetClipLoop(idleClip, true);
        SetClipLoop(walkClip, true);
        SetClipLoop(runClip, true);
        SetClipLoop(jumpUpClip, false);
        SetClipLoop(fallingClip, true);
        SetClipLoop(landingClip, false);
        SetClipLoop(wallHangClip, false);
        SetClipLoop(wallIdleClip, true);
        SetClipLoop(wallDropClip, false);
        SetClipLoop(ledgeClimbClip, false);
        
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
        jumpStartState.speed = 1.5f;
        
        AnimatorState jumpFallingState = rootStateMachine.AddState("Jump Falling", new Vector3(550, 200, 0));
        if (fallingClip != null) jumpFallingState.motion = fallingClip;
        jumpFallingState.writeDefaultValues = false;
        
        AnimatorState jumpEndState = rootStateMachine.AddState("Jump End", new Vector3(550, 300, 0));
        if (landingClip != null) jumpEndState.motion = landingClip;
        jumpEndState.writeDefaultValues = false;
        jumpEndState.speed = 1.3f;
        
        // Wall slide state (only one - no Wall Hang, no Wall Drop)
        AnimatorState wallSlideState = rootStateMachine.AddState("Wall Slide", new Vector3(800, 200, 0));
        if (wallIdleClip != null) wallSlideState.motion = wallIdleClip;
        wallSlideState.writeDefaultValues = false;
        
        // Ledge hang state (uses same animation as wall slide but with IsLedgeHanging = true)
        AnimatorState ledgeHangState = rootStateMachine.AddState("Ledge Hang", new Vector3(800, 300, 0));
        if (wallIdleClip != null) ledgeHangState.motion = wallIdleClip;
        ledgeHangState.writeDefaultValues = false;
        
        // Ledge climb state (climbing up animation)
        AnimatorState ledgeClimbState = rootStateMachine.AddState("Ledge Climb", new Vector3(800, 400, 0));
        if (ledgeClimbClip != null) ledgeClimbState.motion = ledgeClimbClip;
        ledgeClimbState.writeDefaultValues = false;
        
        rootStateMachine.defaultState = idleState;
        
        // Self-transitions for looping states
        AddSelfTransition(idleState);
        AddSelfTransition(walkState);
        AddSelfTransition(runState);
        AddSelfTransition(jumpFallingState);
        
        // Ground movement transitions
        AddTransition(idleState, walkState, "Speed", AnimatorConditionMode.Greater, 0.1f, 0.25f);
        AddTransition(walkState, idleState, "Speed", AnimatorConditionMode.Less, 0.1f, 0.25f);
        
        AddTransition(walkState, runState, "IsRunning", AnimatorConditionMode.If, 0, 0.15f);
        AddTransition(runState, walkState, "IsRunning", AnimatorConditionMode.IfNot, 0, 0.15f);
        
        // Jump transitions from ground states
        AddTransition(idleState, jumpStartState, "IsJumping", AnimatorConditionMode.If, 0, 0.05f);
        AddTransition(walkState, jumpStartState, "IsJumping", AnimatorConditionMode.If, 0, 0.05f);
        AddTransition(runState, jumpStartState, "IsJumping", AnimatorConditionMode.If, 0, 0.05f);
        
        // CRITICAL: Fall off ledge transitions (instant when not grounded!)
        AnimatorStateTransition idleToFalling = idleState.AddTransition(jumpFallingState);
        idleToFalling.hasExitTime = false; // Instant!
        idleToFalling.duration = 0.05f;
        idleToFalling.AddCondition(AnimatorConditionMode.IfNot, 0, "IsGrounded");
        idleToFalling.AddCondition(AnimatorConditionMode.Less, -1f, "VelocityY"); // Falling fast
        
        AnimatorStateTransition walkToFalling = walkState.AddTransition(jumpFallingState);
        walkToFalling.hasExitTime = false; // Instant!
        walkToFalling.duration = 0.05f;
        walkToFalling.AddCondition(AnimatorConditionMode.IfNot, 0, "IsGrounded");
        walkToFalling.AddCondition(AnimatorConditionMode.Less, -1f, "VelocityY"); // Falling fast
        
        AnimatorStateTransition runToFalling = runState.AddTransition(jumpFallingState);
        runToFalling.hasExitTime = false; // Instant!
        runToFalling.duration = 0.05f;
        runToFalling.AddCondition(AnimatorConditionMode.IfNot, 0, "IsGrounded");
        runToFalling.AddCondition(AnimatorConditionMode.Less, -1f, "VelocityY"); // Falling fast
        
        // Jump sequence
        AnimatorStateTransition startToFalling1 = jumpStartState.AddTransition(jumpFallingState);
        startToFalling1.hasExitTime = true;
        startToFalling1.exitTime = 0.6f;
        startToFalling1.duration = 0.15f;
        
        AnimatorStateTransition startToFalling2 = jumpStartState.AddTransition(jumpFallingState);
        startToFalling2.hasExitTime = false;
        startToFalling2.duration = 0.15f;
        startToFalling2.AddCondition(AnimatorConditionMode.Less, 0f, "VelocityY");
        
        // Jump Falling → Jump End (landing)
        AddTransition(jumpFallingState, jumpEndState, "IsGrounded", AnimatorConditionMode.If, 0, 0.15f);
        
        // Jump End → Idle/Walk transitions
        AnimatorStateTransition landingToIdle = jumpEndState.AddTransition(idleState);
        landingToIdle.hasExitTime = true;
        landingToIdle.exitTime = 0.7f;
        landingToIdle.duration = 0.15f;
        landingToIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        landingToIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "IsJumping");
        
        AnimatorStateTransition landingToWalk = jumpEndState.AddTransition(walkState);
        landingToWalk.hasExitTime = true;
        landingToWalk.exitTime = 0.7f;
        landingToWalk.duration = 0.15f;
        landingToWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        landingToWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "IsJumping");
        
        // Jump End → Jump Start (consecutive jumps)
        AddTransition(jumpEndState, jumpStartState, "IsJumping", AnimatorConditionMode.If, 0, 0.1f);
        
        // Wall Slide System - SIMPLE & INSTANT:
        
        // Jump Falling → Wall Slide (instant when touching wall)
        AnimatorStateTransition fallingToSlide = jumpFallingState.AddTransition(wallSlideState);
        fallingToSlide.hasExitTime = false; // Instant, no waiting!
        fallingToSlide.duration = 0.1f;
        fallingToSlide.AddCondition(AnimatorConditionMode.If, 0, "IsWallSliding");
        
        // Wall Slide → Jump Falling (instant when leaving wall)
        AnimatorStateTransition slideToFalling = wallSlideState.AddTransition(jumpFallingState);
        slideToFalling.hasExitTime = false; // Instant!
        slideToFalling.duration = 0.1f;
        slideToFalling.AddCondition(AnimatorConditionMode.IfNot, 0, "IsWallSliding");
        
        // Wall Slide → Jump End (instant when landing while on wall)
        AnimatorStateTransition slideToLanding = wallSlideState.AddTransition(jumpEndState);
        slideToLanding.hasExitTime = false; // Instant!
        slideToLanding.duration = 0.15f;
        slideToLanding.AddCondition(AnimatorConditionMode.If, 0, "IsGrounded");
        
        // Wall Slide → Ledge Hang (instant when reaching ledge)
        AnimatorStateTransition slideToLedgeHang = wallSlideState.AddTransition(ledgeHangState);
        slideToLedgeHang.hasExitTime = false; // Instant!
        slideToLedgeHang.duration = 0.1f;
        slideToLedgeHang.AddCondition(AnimatorConditionMode.If, 0, "IsLedgeHanging");
        
        // Wall Slide self-loop (continuous sliding)
        AddSelfTransition(wallSlideState);
        
        // Ledge Hang System:
        
        // Ledge Hang → Ledge Climb (when pressing forward or jump)
        AnimatorStateTransition hangToClimb = ledgeHangState.AddTransition(ledgeClimbState);
        hangToClimb.hasExitTime = false; // Instant!
        hangToClimb.duration = 0.05f;
        hangToClimb.AddCondition(AnimatorConditionMode.If, 0, "ClimbLedge");
        
        // Ledge Climb → Idle (ONLY exit time - no conditions to get stuck on!)
        AnimatorStateTransition climbToIdle = ledgeClimbState.AddTransition(idleState);
        climbToIdle.hasExitTime = true; // Wait for animation to finish
        climbToIdle.exitTime = 0.95f; // Play almost full animation
        climbToIdle.duration = 0.2f;
        // NO CONDITIONS - just let it exit automatically!
        
        AssetDatabase.SaveAssets();
        
        if (isNew)
            Debug.Log($"✅ NEW Animator Controller created with FALL OFF LEDGE support!");
        else
            Debug.Log($"✅ Animator Controller UPDATED with FALL OFF LEDGE support!");
        
        Debug.Log("Idle/Walk/Run → Jump Falling (instant when falling off ledge!)");
        Debug.Log("Wall detection uses SphereCast (0.7 distance) for forgiving grab!");
        Debug.Log("Ledge Climb → Idle uses ONLY exit time (no conditions)!");
        Debug.Log("Remember to tag walls with 'Climbable' tag!");
        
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
