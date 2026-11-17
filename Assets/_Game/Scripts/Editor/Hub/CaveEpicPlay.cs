using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Actual-owner, keyboard-path tests; runs without recompiling during Play.</summary>
public static class CaveEpicPlay
{
    static readonly StringBuilder log=new StringBuilder();
    static int stage,failures,waypoint;
    static double since,started;
    static Vector3[] tour;
    static SecretCaveDoor door;
    static double Now=>EditorApplication.timeSinceStartup;
    static PlayerController Me()=>LevelSession.LocalPlayer();
    static void Write(string text){log.AppendLine(text);File.WriteAllText(CaveEpicAudit.Report+"/play.txt",log.ToString());}
    static void Check(bool ok,string text){Write((ok?"PASS ":"FAIL ")+text);if(!ok)failures++;}
    static void Next(int value){stage=value;since=Now;Write("stage="+value);}
    public static string Start()
    {
        if(!EditorApplication.isPlaying)return "Enter Play first";
        log.Clear();stage=0;failures=0;since=started=Now;
        EditorApplication.update-=Tick;EditorApplication.update+=Tick;Write("Actual-owner cave verification started "+DateTime.Now);return "started";
    }
    public static string Status()=>"stage="+stage+" elapsed="+(Now-started).ToString("F1")+" failures="+failures+"\n"+log;
    static void Tick()
    {
        try{Run();}catch(Exception e){Check(false,e.ToString());Stop();}
    }
    static void Stop(){PlayerController.TestMoveOverride=null;EditorApplication.update-=Tick;Write("FINISHED failures="+failures);stage=99;}
    static void Run()
    {
        if(!EditorApplication.isPlaying){Write("Play stopped before completion");Stop();return;}
        var me=Me();if(!me){if(Now-since>40){Check(false,"local owner did not spawn");Stop();}return;}
        switch(stage)
        {
            case 0:
                door=UnityEngine.Object.FindAnyObjectByType<SecretCaveDoor>();
                Check(door && !door.IsOpen && !SecretCaveDoor.AllHeadsAwake,"fresh session starts sealed");
                Write(LevelFlowPlayTest.Status());Write(SecretCavePlayTest.TeleportOutside());Write(SecretCavePlayTest.Walk("in",65));Next(1);break;
            case 1:
                if(Now-since<.6||SecretCavePlayTest.Walking())return;
                Write(SecretCavePlayTest.Result());Check(SecretCavePlayTest.Result().Contains("arrived"),"owner walks natural entrance to door");
                Write(SecretCavePlayTest.FaceDoor());Next(2);break;
            case 2:
                if(Now-since<.8)return;Write(SecretCavePlayTest.DoorState());Write(SecretCavePlayTest.PressE());Next(3);break;
            case 3:
                if(Now-since<.3)return;
                Check(door.MessageShowing&&!door.IsOpen,"locked E interaction shows message and leaves seal closed");
                Write(SecretCavePlayTest.Shoot(CaveEpicAudit.Report+"/live-locked.png",1100,720));
                LevelSession.SnapCamera(0);PlayerController.TestMoveOverride=new Vector2(0,1);Next(4);break;
            case 4:
                if(Now-since<2.8)return;PlayerController.TestMoveOverride=null;
                Check(me.transform.position.z<506.15f,"closed seal physically stops actual owner at "+me.transform.position);
                Write(SecretCavePlayTest.FaceDoor());Write(SecretCavePlayTest.ForceComplete());Next(5);break;
            case 5:
                if(Now-since<1)return;Check(SecretCaveDoor.AllHeadsAwake,"all six level-completion gates acknowledged");Write(SecretCavePlayTest.PressE());Next(6);break;
            case 6:
                if(Now-since<1)return;Check(door.IsOpen&&door.OpenProgress>0&&door.OpenProgress<1,"opening starts gradually through normal interaction");Next(7);break;
            case 7:
                if(Now-since<8.5)return;Check(door.IsOpen&&door.OpenProgress>=.999f,"live full-size stone opening reaches completion");
                Write(SecretCavePlayTest.Walk("room",18));Next(8);break;
            case 8:
                if(Now-since<.6||SecretCavePlayTest.Walking())return;Write(SecretCavePlayTest.Result());Check(SecretCavePlayTest.Result().Contains("arrived"),"owner walks through full opening into sanctuary");
                Write(SecretCavePlayTest.Shoot(CaveEpicAudit.Report+"/live-room.png",1100,720));
                tour=new[]{new Vector3(123.5f,0,519),new Vector3(123.5f,0,527),new Vector3(126.5f,0,527),new Vector3(126.5f,0,516)};waypoint=0;Next(9);break;
            case 9:
                if(Now-since>35){Check(false,"sanctuary tour timed out at "+me.transform.position);PlayerController.TestMoveOverride=null;Next(10);break;}
                var delta=tour[waypoint]-me.transform.position;delta.y=0;
                if(delta.magnitude<.7f){waypoint++;if(waypoint==tour.Length){PlayerController.TestMoveOverride=null;Check(true,"owner walks both altar sides and rear pillar aisle");Next(10);break;}delta=tour[waypoint]-me.transform.position;delta.y=0;}
                LevelSession.SnapCamera(Quaternion.LookRotation(delta.normalized).eulerAngles.y);PlayerController.TestMoveOverride=new Vector2(0,1);break;
            case 10:
                Write(SecretCavePlayTest.Walk("out",65));Next(11);break;
            case 11:
                if(Now-since<.6||SecretCavePlayTest.Walking())return;Write(SecretCavePlayTest.Result());Check(SecretCavePlayTest.Result().Contains("arrived"),"owner returns through open seal and natural entrance");
                Write(LevelFlowPlayTest.WalkIntoPortal());Next(12);break;
            case 12:
                if(Now-since<18)return;Write(LevelFlowPlayTest.Status());Check(LevelFlow.ActiveLevel>=0,"hub portal still enters a dungeon level");
                LevelSession.Instance.RequestReturn();Next(13);break;
            case 13:
                if(Now-since<10)return;Write(LevelFlowPlayTest.Status());Check(LevelFlow.ActiveLevel<0&&!LevelFlow.IsTravelling,"dungeon return restores hub");Stop();break;
        }
    }
}
