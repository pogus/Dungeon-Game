using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class CavernRevisionPlay
{
    static readonly StringBuilder log=new StringBuilder();static int stage,failures,index,stalls;static double since,started,lastCheck,deadline;static Vector3 lastPosition;static List<Vector2> path;static SecretCaveDoor door;
    static double Now=>EditorApplication.timeSinceStartup;static PlayerController Me()=>LevelSession.LocalPlayer();
    static void Write(string s){log.AppendLine(s);File.WriteAllText(CavernRevisionAudit.Report+"/play.txt",log.ToString());}
    static void Check(bool ok,string s){Write((ok?"PASS ":"FAIL ")+s);if(!ok)failures++;}
    static void Next(int n){stage=n;since=Now;Write("stage="+n);}
    static void BeginWalk(List<Vector2> waypoints,double seconds){path=waypoints;index=stalls=0;lastCheck=Now;lastPosition=Me().transform.position;deadline=Now+seconds;PlayerController.TestRunOverride=true;}
    public static string Start()
    {
        if(!EditorApplication.isPlaying)return "Enter Play first";log.Clear();failures=0;stage=0;since=started=Now;EditorApplication.update-=Tick;EditorApplication.update+=Tick;Write("Full-depth original cavern actual-owner verification "+DateTime.Now);return "started";
    }
    public static string Status()=>"stage="+stage+" elapsed="+(Now-started).ToString("F1")+" failures="+failures+" waypoint="+index+"/"+(path==null?0:path.Count);
    static bool Walk()
    {
        var me=Me();var p=me.transform.position;while(index<path.Count&&Vector2.Distance(new Vector2(p.x,p.z),path[index])<.65f)index++;
        if(index>=path.Count){PlayerController.TestMoveOverride=null;Write("arrived "+p+" stalls="+stalls);return true;}
        if(Now>deadline){Check(false,"walk timeout at "+p+" waypoint="+index+"/"+path.Count);PlayerController.TestMoveOverride=null;return true;}
        var to=path[index]-new Vector2(p.x,p.z);LevelSession.SnapCamera(Quaternion.LookRotation(new Vector3(to.x,0,to.y)).eulerAngles.y);PlayerController.TestMoveOverride=Vector2.up;
        if(Now-lastCheck>1.5){float distance=Vector3.Distance(lastPosition,p);if(distance<.25f)stalls++;Write("walk "+p+" wp="+index+" stalls="+stalls);lastPosition=p;lastCheck=Now;}
        return false;
    }
    static void Stop(){PlayerController.TestMoveOverride=null;PlayerController.TestRunOverride=false;EditorApplication.update-=Tick;Write("FINISHED failures="+failures);stage=99;}
    static void Tick(){try{Run();}catch(Exception e){Check(false,e.ToString());Stop();}}
    static void Run()
    {
        if(!EditorApplication.isPlaying){Stop();return;}var me=Me();if(!me){if(Now-since>35){Check(false,"owner failed to spawn");Stop();}return;}
        switch(stage)
        {
            case 0:
                door=UnityEngine.Object.FindAnyObjectByType<SecretCaveDoor>();Check(door&&!door.IsOpen&&!SecretCaveDoor.AllHeadsAwake,"fresh session seal locked");
                var ground=GameObject.Find("ground").transform;float y=CavernSculptor.Floor(ground,192,499.5f);me.TestTeleport(new Vector3(192,y+.12f,499.5f),270);LevelSession.SnapCamera(270);
                var entrance=new List<Vector2>();for(float x=192;x>=125;x-=1)entrance.Add(new Vector2(x,499.5f));entrance.Add(new Vector2(125,503));BeginWalk(entrance,65);Next(1);break;
            case 1:
                if(!Walk())return;Check(index==path.Count&&stalls==0,"owner walks full stone entrance and sculpted tunnel without stalls");Write(SecretCavePlayTest.FaceDoor());Next(2);break;
            case 2:
                if(Now-since<.7)return;Write(SecretCavePlayTest.PressE());Next(3);break;
            case 3:
                if(Now-since<.3)return;Check(door.MessageShowing&&!door.IsOpen,"normal locked interaction retained");LevelSession.SnapCamera(0);PlayerController.TestMoveOverride=Vector2.up;Next(4);break;
            case 4:
                if(Now-since<2.2)return;PlayerController.TestMoveOverride=null;Check(me.transform.position.z<506.15f,"closed accepted stone seal stops owner "+me.transform.position);Write(SecretCavePlayTest.FaceDoor());SecretCaveDoor.ForceCompleteAllLevels();Next(5);break;
            case 5:
                if(Now-since<1)return;Check(SecretCaveDoor.AllHeadsAwake,"six-level gate retained");Write(SecretCavePlayTest.PressE());Next(6);break;
            case 6:
                if(Now-since<9)return;Check(door.IsOpen&&door.OpenProgress>.999f,"accepted slow stone opening completes");
                var descent=new List<Vector2>{new Vector2(123.5f,506),new Vector2(123.5f,518),new Vector2(123.5f,522),new Vector2(125,526)};
                for(float z=530;z<=640;z+=4)descent.Add(new Vector2(125,z));
                descent.AddRange(new[]{new Vector2(125,650),new Vector2(112,650),new Vector2(112,663),new Vector2(138,663),new Vector2(138,650),new Vector2(125,650),new Vector2(125,670),new Vector2(125,684)});
                BeginWalk(descent,160);Next(7);break;
            case 7:
                if(!Walk())return;Check(index==path.Count&&stalls==0,"owner reaches original deep room z684 and walks both sides of grand rune circle");
                Write(SecretCavePlayTest.Shoot(CavernRevisionAudit.Report+"/live-deep-room.png",1200,800));
                var back=new List<Vector2>();for(float z=684;z>=526;z-=4)back.Add(new Vector2(125,z));back.AddRange(new[]{new Vector2(123.5f,522),new Vector2(123.5f,517),new Vector2(123.5f,511),new Vector2(125,503),new Vector2(125,499.5f)});for(float x=127;x<=192;x+=2)back.Add(new Vector2(x,499.5f));BeginWalk(back,150);Next(8);break;
            case 8:
                if(!Walk())return;Check(index==path.Count&&stalls==0,"owner returns from full original room through seal and new entrance");Stop();break;
        }
    }
}
