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

        // ── Parameters ────────────────────────────────────────────────────────
        controller.parameters = new AnimatorControllerParameter[0];

        // Locomotion
        controller.AddParameter("Speed",         AnimatorControllerParameterType.Float);
        controller.AddParameter("IsRunning",     AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsGrounded",    AnimatorControllerParameterType.Bool);
        // Airborne
        controller.AddParameter("IsJumping",     AnimatorControllerParameterType.Bool);
        controller.AddParameter("VelocityY",     AnimatorControllerParameterType.Float);
        controller.AddParameter("IsWallSliding", AnimatorControllerParameterType.Bool);
        // Traversal
        controller.AddParameter("IsLedgeHanging", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsShimmyLeft",   AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsShimmyRight",  AnimatorControllerParameterType.Bool);
        controller.AddParameter("ClimbLedge",     AnimatorControllerParameterType.Trigger);
        controller.AddParameter("HopLeft",        AnimatorControllerParameterType.Trigger);
        controller.AddParameter("HopRight",       AnimatorControllerParameterType.Trigger);
        controller.AddParameter("DropLedge",      AnimatorControllerParameterType.Trigger);
        controller.AddParameter("HangUp",         AnimatorControllerParameterType.Trigger);

        // ── Layer setup (IK pass required for hand IK) ────────────────────────
        AnimatorControllerLayer[] layers = controller.layers;
        layers[0].iKPass = true;
        controller.layers = layers;

        AnimatorStateMachine root = controller.layers[0].stateMachine;
        root.states              = new ChildAnimatorState[0];
        root.stateMachines       = new ChildAnimatorStateMachine[0];
        root.anyStateTransitions = new AnimatorStateTransition[0];
        root.entryTransitions    = new AnimatorTransition[0];

        // ── Animation clips ───────────────────────────────────────────────────
        AnimationClip idleClip    = FindClip("idle");
        AnimationClip walkClip    = FindClip("walking");
        AnimationClip runClip     = FindClip("running");
        AnimationClip jumpUpClip  = FindClip("Jump UP");
        AnimationClip fallingClip = FindClip("falling idle");
        AnimationClip landingClip = FindClip("Landing from falling");
        AnimationClip wallClip    = FindClip("hanging idle");
        AnimationClip climbClip   = FindClip("Braced to Crouch");
        AnimationClip hangUpClip  = FindClip("braced_hang_up");
        AnimationClip shimmyRClip = FindClip("braced_shimmy_right");
        AnimationClip shimmyLClip = FindClip("braced_shimmy_left");
        AnimationClip hopRClip    = FindClip("braced_hop_right");
        AnimationClip hopLClip    = FindClip("braced_hop_left");
        AnimationClip dropClip    = FindClip("braced drop");

        SetClipLoop(idleClip,    true);
        SetClipLoop(walkClip,    true);
        SetClipLoop(runClip,     true);
        SetClipLoop(fallingClip, true);
        SetClipLoop(wallClip,    true);
        SetClipLoop(shimmyRClip, true);
        SetClipLoop(shimmyLClip, true);
        SetClipLoop(jumpUpClip,  false);
        SetClipLoop(landingClip, false);
        SetClipLoop(climbClip,   false);
        SetClipLoop(hangUpClip,  false);
        SetClipLoop(hopRClip,    false);
        SetClipLoop(hopLClip,    false);
        SetClipLoop(dropClip,    false);

        // =====================================================================
        // SUB-STATE MACHINE: Locomotion
        // Idle → Walk → Run — all ground movement lives here.
        // =====================================================================
        AnimatorStateMachine locoSM = root.AddStateMachine("Locomotion", new Vector3(200, 0, 0));

        AnimatorState idle = locoSM.AddState("Idle", new Vector3(200, 100, 0));
        AnimatorState walk = locoSM.AddState("Walk", new Vector3(200, 220, 0));
        AnimatorState run  = locoSM.AddState("Run",  new Vector3(200, 340, 0));

        if (idleClip != null) idle.motion = idleClip;
        if (walkClip != null) walk.motion = walkClip;
        if (runClip  != null) run.motion  = runClip;

        locoSM.defaultState = idle;
        SelfLoop(idle); SelfLoop(walk); SelfLoop(run);

        Tr(idle, walk, "Speed",     AnimatorConditionMode.Greater, 0.1f, 0.2f);
        Tr(walk, idle, "Speed",     AnimatorConditionMode.Less,    0.1f, 0.2f);
        Tr(walk, run,  "IsRunning", AnimatorConditionMode.If,      0,    0.15f);
        Tr(run,  walk, "IsRunning", AnimatorConditionMode.IfNot,   0,    0.15f);

        // =====================================================================
        // SUB-STATE MACHINE: Airborne
        // Jump Start → Jump Falling → Jump End, plus Wall Slide.
        // =====================================================================
        AnimatorStateMachine airSM = root.AddStateMachine("Airborne", new Vector3(500, 0, 0));

        AnimatorState jumpStart   = airSM.AddState("Jump Start",   new Vector3(200, 100, 0));
        AnimatorState jumpFalling = airSM.AddState("Jump Falling", new Vector3(200, 220, 0));
        AnimatorState jumpEnd     = airSM.AddState("Jump End",     new Vector3(200, 340, 0));
        AnimatorState wallSlide   = airSM.AddState("Wall Slide",   new Vector3(500, 220, 0));

        if (jumpUpClip  != null) { jumpStart.motion   = jumpUpClip;   jumpStart.speed = 1.5f; }
        if (fallingClip != null)   jumpFalling.motion = fallingClip;
        if (landingClip != null) { jumpEnd.motion     = landingClip;  jumpEnd.speed   = 1.3f; }
        if (wallClip    != null)   wallSlide.motion   = wallClip;

        jumpStart.writeDefaultValues = jumpFalling.writeDefaultValues =
            jumpEnd.writeDefaultValues = wallSlide.writeDefaultValues = false;

        airSM.defaultState = jumpFalling;
        SelfLoop(jumpFalling); SelfLoop(wallSlide);

        // Jump Start → Falling (exit time OR velocity drops)
        var js2f1 = jumpStart.AddTransition(jumpFalling);
        js2f1.hasExitTime = true; js2f1.exitTime = 0.6f; js2f1.duration = 0.15f;

        var js2f2 = jumpStart.AddTransition(jumpFalling);
        js2f2.hasExitTime = false; js2f2.duration = 0.15f;
        js2f2.AddCondition(AnimatorConditionMode.Less, 0f, "VelocityY");

        // Falling → Landing
        Tr(jumpFalling, jumpEnd, "IsGrounded", AnimatorConditionMode.If, 0, 0.15f);

        // Landing → Idle / Walk
        var l2i = jumpEnd.AddTransition(idle);
        l2i.hasExitTime = true; l2i.exitTime = 0.7f; l2i.duration = 0.15f;
        l2i.AddCondition(AnimatorConditionMode.Less,  0.1f, "Speed");
        l2i.AddCondition(AnimatorConditionMode.IfNot, 0,    "IsJumping");

        var l2w = jumpEnd.AddTransition(walk);
        l2w.hasExitTime = true; l2w.exitTime = 0.7f; l2w.duration = 0.15f;
        l2w.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        l2w.AddCondition(AnimatorConditionMode.IfNot,   0,    "IsJumping");

        Tr(jumpEnd, jumpStart, "IsJumping", AnimatorConditionMode.If, 0, 0.1f);

        // Falling ↔ Wall Slide
        Tr(jumpFalling, wallSlide, "IsWallSliding", AnimatorConditionMode.If, 0, 0.1f);

        // Wall Slide → Falling: IsLedgeHanging guard is critical — prevents this transition
        // from firing on the same frame that GrabLedge sets IsLedgeHanging=true.
        var ws2fall = wallSlide.AddTransition(jumpFalling);
        ws2fall.hasExitTime = false; ws2fall.duration = 0.1f;
        ws2fall.AddCondition(AnimatorConditionMode.IfNot, 0, "IsWallSliding");
        ws2fall.AddCondition(AnimatorConditionMode.IfNot, 0, "IsLedgeHanging");

        Tr(wallSlide, jumpEnd, "IsGrounded", AnimatorConditionMode.If, 0, 0.15f);

        // =====================================================================
        // SUB-STATE MACHINE: Traversal
        // Ledge Hang is the hub. Arc states (hop/drop/hangup) return via root AnyState.
        // =====================================================================
        AnimatorStateMachine travSM = root.AddStateMachine("Traversal", new Vector3(800, 0, 0));

        AnimatorState ledgeHang  = travSM.AddState("Ledge Hang",  new Vector3(200, 220, 0));
        AnimatorState shimmyR    = travSM.AddState("Shimmy Right", new Vector3(500, 100, 0));
        AnimatorState shimmyL    = travSM.AddState("Shimmy Left",  new Vector3(500, 340, 0));
        AnimatorState ledgeClimb = travSM.AddState("Ledge Climb", new Vector3(500, 220, 0));
        AnimatorState hangUpSt   = travSM.AddState("Hang Up",     new Vector3(200, 460, 0));
        AnimatorState hopR       = travSM.AddState("Hop Right",   new Vector3(800, 100, 0));
        AnimatorState hopL       = travSM.AddState("Hop Left",    new Vector3(800, 340, 0));
        AnimatorState ledgeDrop  = travSM.AddState("Ledge Drop",  new Vector3(200, 600, 0));

        if (wallClip    != null) ledgeHang.motion  = wallClip;
        if (shimmyRClip != null) shimmyR.motion    = shimmyRClip;
        if (shimmyLClip != null) shimmyL.motion    = shimmyLClip;
        if (climbClip   != null) { ledgeClimb.motion = climbClip; ledgeClimb.tag = "LedgeClimb"; }
        if (hangUpClip  != null) hangUpSt.motion   = hangUpClip;
        if (hopRClip    != null) hopR.motion        = hopRClip;
        if (hopLClip    != null) hopL.motion        = hopLClip;
        if (dropClip    != null) ledgeDrop.motion   = dropClip;

        ledgeHang.writeDefaultValues = shimmyR.writeDefaultValues = shimmyL.writeDefaultValues =
            ledgeClimb.writeDefaultValues = hangUpSt.writeDefaultValues =
            hopR.writeDefaultValues = hopL.writeDefaultValues = ledgeDrop.writeDefaultValues = false;

        travSM.defaultState = ledgeHang;
        SelfLoop(ledgeHang); SelfLoop(shimmyR); SelfLoop(shimmyL);

        // Ledge Hang → action states
        Tr(ledgeHang, shimmyR,   "IsShimmyRight", AnimatorConditionMode.If, 0, 0.1f);
        Tr(ledgeHang, shimmyL,   "IsShimmyLeft",  AnimatorConditionMode.If, 0, 0.1f);
        TrTrig(ledgeHang, ledgeClimb, "ClimbLedge", 0.05f);
        TrTrig(ledgeHang, hangUpSt,   "HangUp",     0.05f);
        TrTrig(ledgeHang, hopR,       "HopRight",   0.05f);
        TrTrig(ledgeHang, hopL,       "HopLeft",    0.05f);
        TrTrig(ledgeHang, ledgeDrop,  "DropLedge",  0.05f);

        // Shimmy ↔ Ledge Hang
        Tr(shimmyR, ledgeHang, "IsShimmyRight", AnimatorConditionMode.IfNot, 0, 0.1f);
        Tr(shimmyL, ledgeHang, "IsShimmyLeft",  AnimatorConditionMode.IfNot, 0, 0.1f);

        // Shimmy direction flip
        Tr(shimmyR, shimmyL, "IsShimmyLeft",  AnimatorConditionMode.If, 0, 0.1f);
        Tr(shimmyL, shimmyR, "IsShimmyRight", AnimatorConditionMode.If, 0, 0.1f);

        // Shimmy hop/drop — triggers fire from shimmy states too
        TrTrig(shimmyR, hopR,      "HopRight",  0.05f);
        TrTrig(shimmyL, hopL,      "HopLeft",   0.05f);
        TrTrig(shimmyR, ledgeDrop, "DropLedge", 0.05f);
        TrTrig(shimmyL, ledgeDrop, "DropLedge", 0.05f);

        // Ledge Climb → Idle on animation completion (code sets State=None simultaneously)
        var climb2idle = ledgeClimb.AddTransition(idle);
        climb2idle.hasExitTime = true; climb2idle.exitTime = 0.95f; climb2idle.duration = 0.2f;

        // =====================================================================
        // ROOT-LEVEL CROSS-MACHINE TRANSITIONS  (kept minimal)
        // =====================================================================

        // → Jump Start  (not during traversal or wall slide)
        var any2jump = root.AddAnyStateTransition(jumpStart);
        any2jump.hasExitTime = false; any2jump.duration = 0.05f;
        any2jump.canTransitionToSelf = false;
        any2jump.AddCondition(AnimatorConditionMode.If,    0, "IsJumping");
        any2jump.AddCondition(AnimatorConditionMode.IfNot, 0, "IsLedgeHanging");
        any2jump.AddCondition(AnimatorConditionMode.IfNot, 0, "IsWallSliding");

        // → Jump Falling  (fell off something — not traversal, not jumping, not already sliding)
        var any2fall = root.AddAnyStateTransition(jumpFalling);
        any2fall.hasExitTime = false; any2fall.duration = 0.08f;
        any2fall.canTransitionToSelf = false;
        any2fall.AddCondition(AnimatorConditionMode.IfNot, 0,    "IsGrounded");
        any2fall.AddCondition(AnimatorConditionMode.Less,  -1f,  "VelocityY");
        any2fall.AddCondition(AnimatorConditionMode.IfNot, 0,    "IsJumping");
        any2fall.AddCondition(AnimatorConditionMode.IfNot, 0,    "IsLedgeHanging");
        any2fall.AddCondition(AnimatorConditionMode.IfNot, 0,    "IsWallSliding");

        // → Ledge Hang  (universal grab catcher; hop/drop/hang-up completions land here)
        //   shimmy guards prevent re-entry while shimmy bools are still true on the arrival frame
        var any2hang = root.AddAnyStateTransition(ledgeHang);
        any2hang.hasExitTime = false; any2hang.duration = 0.08f;
        any2hang.canTransitionToSelf = false;
        any2hang.AddCondition(AnimatorConditionMode.If,    0, "IsLedgeHanging");
        any2hang.AddCondition(AnimatorConditionMode.IfNot, 0, "IsShimmyLeft");
        any2hang.AddCondition(AnimatorConditionMode.IfNot, 0, "IsShimmyRight");

        // → Idle  (safe landing catch-all — grounded, stopped, not traversing)
        var any2idle = root.AddAnyStateTransition(idle);
        any2idle.hasExitTime = false; any2idle.duration = 0.15f;
        any2idle.canTransitionToSelf = false;
        any2idle.AddCondition(AnimatorConditionMode.If,    0,    "IsGrounded");
        any2idle.AddCondition(AnimatorConditionMode.IfNot, 0,    "IsJumping");
        any2idle.AddCondition(AnimatorConditionMode.IfNot, 0,    "IsLedgeHanging");
        any2idle.AddCondition(AnimatorConditionMode.IfNot, 0,    "IsWallSliding");
        any2idle.AddCondition(AnimatorConditionMode.Less,  0.1f, "Speed");

        AssetDatabase.SaveAssets();

        string label = isNew ? "Created" : "Updated";
        Debug.Log($"[PlayerSetup] ✅ {label} — sub-machines: Locomotion | Airborne | Traversal");
        Debug.Log("[PlayerSetup] Controls: A/D=Shimmy | Space=Climb | W+Space=HangUp | A/D+Space=Hop | Ctrl=Drop");
        Debug.Log("[PlayerSetup] Tag ledge geometry with 'Climbable' for grab detection to work.");

        Selection.activeObject = controller;
        EditorGUIUtility.PingObject(controller);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // HELPERS
    // ─────────────────────────────────────────────────────────────────────────

    private static AnimationClip FindClip(string clipName)
    {
        string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/Player/Animation_player" });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => string.Equals(c.name, clipName, System.StringComparison.OrdinalIgnoreCase));
            if (clip != null) { Debug.Log($"[PlayerSetup] ✓ '{clipName}'"); return clip; }
        }
        Debug.LogWarning($"[PlayerSetup] ⚠ Clip not found: '{clipName}'");
        return null;
    }

    private static void SetClipLoop(AnimationClip clip, bool loop)
    {
        if (clip == null) return;

        string assetPath = AssetDatabase.GetAssetPath(clip);
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;

        if (importer != null)
        {
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips.Length == 0) clips = importer.defaultClipAnimations;
            bool changed = false;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i].name != clip.name) continue;
                if (clips[i].loopTime == loop) break;
                clips[i].loopTime = loop;
                changed = true;
                break;
            }
            if (changed) { importer.clipAnimations = clips; importer.SaveAndReimport(); }
        }
        else
        {
            var so = new SerializedObject(clip);
            var lp = so.FindProperty("m_AnimationClipSettings.m_LoopTime");
            if (lp != null && lp.boolValue != loop) { lp.boolValue = loop; so.ApplyModifiedProperties(); }
        }
    }

    /// <summary>One-condition, no-exit-time transition between two states.</summary>
    private static void Tr(AnimatorState from, AnimatorState to,
        string param, AnimatorConditionMode mode, float threshold, float duration)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false; t.duration = duration;
        t.AddCondition(mode, threshold, param);
    }

    /// <summary>Trigger-based transition (no exit time).</summary>
    private static void TrTrig(AnimatorState from, AnimatorState to, string trigger, float duration)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false; t.duration = duration;
        t.AddCondition(AnimatorConditionMode.If, 0, trigger);
    }

    /// <summary>Self-loop to keep looping animation clips cycling continuously.</summary>
    private static void SelfLoop(AnimatorState state)
    {
        var t = state.AddTransition(state);
        t.hasExitTime = true; t.exitTime = 0.95f; t.duration = 0; t.hasFixedDuration = true;
    }
}