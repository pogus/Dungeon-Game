using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
[InitializeOnLoad]
internal static class CacheOvernightCheck
{
    static CacheOvernightCheck()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("CacheOvernightPending",false)) return;
            SessionState.EraseBool("CacheOvernightPending");
            double time = EditorApplication.timeSinceStartup + 1.5;
            void StartCheck()
            {
                if (EditorApplication.timeSinceStartup < time) return;
                EditorApplication.update -= StartCheck;
                Execute();
            }
            EditorApplication.update += StartCheck;
        };
    }

    [MenuItem("Tools/Reliquary/Rooms/Check Overnight Cache")]
    private static void Begin()
    {
        SessionState.SetBool("CacheOvernightPending",true);
        RoomStudioPlayTest.Start(AssetDatabase.LoadAssetAtPath<RoomDefinition>("Assets/_Game/Rooms/StudioDrafts/20261121000000000000000000000001/v03/Definitions/Studio_Room_Def.asset"), "20261121000000000000000000000001", "v03");
    }

    private static void Execute()
    {
        bool previousBackground = Application.runInBackground;
        Application.runInBackground = true;
        var player = UnityEngine.Object.FindFirstObjectByType<RoomStudioWalker>().GetComponent<PlayerController>();
        var actions = UnityEngine.Object.FindObjectsByType<TempleRoomAction>(FindObjectsSortMode.None);
        var release = actions.Single(a=>a.name == "Cache Latch");
        var chest = actions.Single(a=>a.name == "Open chest");
        var camera = Camera.main;
        var follow = camera.GetComponent<CameraFollow>();
        var door = UnityEngine.Object.FindFirstObjectByType<DoorInteractor>();
        var log = new StringBuilder();
        var rewardHook = new UnityEngine.Events.UnityEvent();
        var rewards = 0;
        rewardHook.AddListener(()=>rewards++);
        typeof(TempleRoomAction).GetField("onAuthoritativeResolve",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(chest,rewardHook);
        const string output = "Library/RoomStudio/20261121000000000000000000000001";
        var steps = new Vector3[] {new(0,0,-4.9f),new(2.95f,0,-4.9f),new(2.95f,0,-2.68f),
            new(2.95f,0,-0.7f),new(5.4f,0,-0.7f),new(2.95f,0,-0.7f),
            new(2.95f,0,1.1f),new(0,0,1.1f),new(0,0,7.65f)};
        var index=0;
        var phase=0;
        var started=EditorApplication.timeSinceStartup;
        var wait=0.0;
        void Finish(string outcome)
        {
            Application.runInBackground = previousBackground;
            PlayerController.TestMoveOverride=null;
            log.AppendLine(outcome);
            File.WriteAllText(output+"/cache-play-check.txt",log.ToString());
            EditorApplication.update-=Tick;
        }
        chest.Interact();
        log.AppendLine("Chest interaction before release rejected: " + !chest.Resolved);
        Capture(camera,output+"/play-entrance.png");
        EditorApplication.update+=Tick;
        void Tick()
        {
            try
            {
                if (!EditorApplication.isPlaying || !player) { Finish("Playback stopped"); return; }
                var now=EditorApplication.timeSinceStartup;
                if (now-started>52) { Finish("Route timed out at waypoint "+index+" position "+player.transform.position); return; }
                var offset=steps[index]-player.transform.position;
                offset.y=0;
                if (offset.magnitude>0.14f && phase==0)
                {
                    var forward=Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    var right=Vector3.Cross(Vector3.up,forward);
                    var direction=offset.normalized;
                    PlayerController.TestMoveOverride=new Vector2(Vector3.Dot(direction,right),Vector3.Dot(direction,forward));
                    return;
                }
                PlayerController.TestMoveOverride=Vector2.zero;
                if (index==2 || index==4)
                {
                    var action=index==2?release:chest;
                    if (phase==0)
                    {
                        var delta=action.InteractPoint-player.transform.position;
                        follow.SnapBehind(Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg);
                        wait=now+.75;
                        phase=1;
                        return;
                    }
                    if (now<wait) return;
                    if (phase==1)
                    {
                        log.AppendLine("Prompt at "+player.transform.position+": "+door.Current?.Prompt);
                        if (!ReferenceEquals(door.Current,action)) { Finish("Expected current interactable "+action.name); return; }
                        Capture(camera,output+(index==2?"/play-release.png":"/play-chest-closed.png"));
                        door.Current.Interact();
                        if (!action.Resolved) { Finish("Action failed "+action.name); return; }
                        phase=2;
                        wait=now+1.2;
                        return;
                    }
                    action.Interact();
                    log.AppendLine(action.name+" stays resolved after repeated interaction: "+action.Resolved+" | prompt suppressed: "+(action.InteractRange<0));
                    Capture(camera,output+(index==2?"/play-grille-open.png":"/play-chest-open.png"));
                    phase=0;
                }
                log.AppendLine("Reached waypoint "+index+" at "+player.transform.position);
                index++;
                if(index==steps.Length) Finish((rewards==1?"PASS":"FAIL")+": South entrance to latch, across grille, chest open, back out and north threshold. Authority callback count with repeat: "+rewards);
            }
            catch(Exception e){Finish(e.ToString());}
        }
    }
    static void Capture(Camera camera,string path)
    {
        var previous=RenderTexture.active;
        var target=camera.targetTexture;
        var rt=RenderTexture.GetTemporary(960,540,24);
        var pixels=new Texture2D(960,540,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture=rt; camera.Render(); RenderTexture.active=rt;
            pixels.ReadPixels(new Rect(0,0,960,540),0,0); pixels.Apply();
            File.WriteAllBytes(path,pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture=target; RenderTexture.active=previous;
            RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.Destroy(pixels);
        }
    }
}
