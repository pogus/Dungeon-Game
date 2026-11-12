#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Opt-in local UDP verification. Clone observation only runs with the explicit launch flag.</summary>
[InitializeOnLoad]
public static class LocalPeerCheckV7
{
    const string Key="Reliquary.V7LocalPeer",Report="Docs/Hub/Overnight/reports/V7/local_peer_host.txt";
    static bool observer;static PlayerController actor;static int phase;static double deadline,nextLog;
    static float began,remoteStart;static bool remoteSeen;static Vector3 start;
    static LocalPeerCheckV7()
    {
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredPlayMode)
            {
                observer=Application.dataPath.Contains("Dungeon-Game_clone_0")&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-v7peercheck")>=0;
                if(observer||SessionState.GetBool(Key,false)){phase=0;actor=null;remoteSeen=false;deadline=EditorApplication.timeSinceStartup+240;nextLog=0;EditorApplication.update+=Tick;}
            }
            if(state==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;PlayerController.TestMoveOverride=null;}
        };
    }
    public static void Begin(){File.WriteAllText(Report,"WAITING for rendered host owner and second peer");SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;}
    static void End(string message)
    {
        PlayerController.TestMoveOverride=null;File.WriteAllText(Report,message);SessionState.SetBool(Key,false);EditorApplication.update-=Tick;EditorApplication.isPlaying=false;
    }
    static void Tick()
    {
        int local=0,remote=0;PlayerController other=null;
        foreach(var p in Object.FindObjectsByType<PlayerController>())
        {
            if(p.GetComponentsInChildren<SkinnedMeshRenderer>().Length==0)continue;
            if(p.isOwner){local++;actor=p;}else{remote++;other=p;}
        }
        if(observer)
        {
            if(other&&Camera.main)
            {
                var follow=Camera.main.GetComponent<CameraFollow>();if(follow)follow.enabled=false;
                Camera.main.transform.position=other.transform.position+new Vector3(0,2,-5);
                Camera.main.transform.LookAt(other.transform.position+Vector3.up*.5f);
            }
            if(EditorApplication.timeSinceStartup>=nextLog)
            {
                nextLog=EditorApplication.timeSinceStartup+1;
                bool swimming=other&&other.GetComponent<Animator>().GetBool("IsSwimming");
                Debug.Log("[V7Peer] clone local="+local+" remote="+remote+" remoteSwimming="+swimming+(other?" position="+other.transform.position:""));
                if(swimming&&other.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Surface Swim"))
                {
                    float n=other.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).normalizedTime;
                    if(!remoteSeen){remoteSeen=true;remoteStart=n;}
                    else if(n-remoteStart>=2)Debug.Log("[V7Peer] PASS remote Surface Swim continuous cycles="+(n-remoteStart));
                }
            }
            if(Time.time>60||EditorApplication.timeSinceStartup>deadline)
            {Debug.Log("[V7Peer] observer exiting own flagged test clone; observed remote swim="+remoteSeen);EditorApplication.Exit(0);}
            return;
        }
        if(EditorApplication.timeSinceStartup>deadline){End("FAIL second rendered peer did not join within240s");return;}
        if(phase==0)
        {
            if(EditorApplication.timeSinceStartup>=nextLog){nextLog=EditorApplication.timeSinceStartup+1;File.WriteAllText(Report,"WAITING local="+local+" remote="+remote+" hostPort="+EditorPrefs.GetInt("Reliquary.DevHostPort",7777));}
            if(!actor||remote<1||Time.time<2)return;
            var point=new Vector3(79.67f,0,237.33f);if(!SurfaceWaterVolume.Find(point,out float h)){End("FAIL peer swim fixture has no water");return;}
            actor.TestTeleport(point+Vector3.up*(h-.9f),0);PlayerController.TestMoveOverride=Vector2.zero;began=Time.time;phase=1;
        }
        if(!actor||!actor.isOwner||remote<1){End("FAIL local/remote identity lost during swim test");return;}
        if(phase==1&&Time.time-began>9)
        {
            if(!actor.GetComponent<PlayerSwimMotor>().IsActive){End("FAIL host did not remain swimming with peer");return;}
            start=actor.transform.position;PlayerController.TestMoveOverride=Vector2.up;began=Time.time;phase=2;
        }
        else if(phase==2&&Time.time-began>1.1f)
        {
            float moved=Vector3.Distance(start,actor.transform.position);
            End((moved>1?"PASS":"FAIL")+" rendered host owner and remote peer remained connected; stationary9s, moving="+moved+"m. Clone log must independently establish remote animation. Steam not tested.");
        }
    }
}
#endif
