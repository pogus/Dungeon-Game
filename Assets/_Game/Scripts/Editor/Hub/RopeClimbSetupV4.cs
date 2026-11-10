#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;

public static class RopeClimbSetupV4
{
    public static string Build()
    {
        const string path="Assets/_Game/Player/Animations/RopeClimb.fbx";
        var importer=(ModelImporter)AssetImporter.GetAtPath(path);
        importer.animationType=ModelImporterAnimationType.Human;importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation=true;importer.materialImportMode=ModelImporterMaterialImportMode.None;
        var clips=importer.defaultClipAnimations;
        for(int i=0;i<clips.Length;i++){clips[i].loopTime=true;clips[i].lockRootRotation=true;clips[i].lockRootHeightY=true;clips[i].lockRootPositionXZ=true;clips[i].keepOriginalPositionY=true;}
        importer.clipAnimations=clips;importer.SaveAndReimport();
        AnimationClip clip=null;foreach(var a in AssetDatabase.LoadAllAssetsAtPath(path))if(a is AnimationClip candidate&&!candidate.name.StartsWith("__")){clip=candidate;break;}
        if(!clip)throw new System.Exception("No rope animation imported");
        var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Game/Player/PlayerAnimatorController.controller");
        bool has=false;foreach(var p in controller.parameters)if(p.name=="IsRopeClimbing")has=true;
        if(!has){controller.AddParameter("IsRopeClimbing",AnimatorControllerParameterType.Bool);controller.AddParameter("RopeSpeed",AnimatorControllerParameterType.Float);}
        var sm=controller.layers[0].stateMachine;AnimatorState state=null,walk=null;
        foreach(var s in sm.states){if(s.state.name=="Rope Climb")state=s.state;if(s.state.name=="Walk")walk=s.state;}
        if(!state)state=sm.AddState("Rope Climb");state.motion=clip;state.writeDefaultValues=false;state.speedParameter="RopeSpeed";state.speedParameterActive=true;
        bool entry=false;
        foreach(var t in sm.anyStateTransitions)
        {
            if(t.destinationState==state){entry=true;continue;}
            bool guarded=false;foreach(var condition in t.conditions)if(condition.parameter=="IsRopeClimbing")guarded=true;
            if(!guarded)t.AddCondition(AnimatorConditionMode.IfNot,0,"IsRopeClimbing");
        }
        if(!entry){var t=sm.AddAnyStateTransition(state);t.hasExitTime=false;t.duration=.15f;t.canTransitionToSelf=false;t.AddCondition(AnimatorConditionMode.If,0,"IsRopeClimbing");}
        if(state.transitions.Length==0){var t=state.AddTransition(walk?walk:sm.defaultState);t.hasExitTime=false;t.duration=.15f;t.AddCondition(AnimatorConditionMode.IfNot,0,"IsRopeClimbing");}
        EditorUtility.SetDirty(controller);AssetDatabase.SaveAssets();return "PASS humanoid Mixamo rope climb imported; guarded rope state installed in shared player animator.";
    }
}
#endif
