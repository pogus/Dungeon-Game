#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.Text;

[InitializeOnLoad]
public static class TempleV4PlayChecks
{
    const string Key="Reliquary.V4PlayCheck",Report="Docs/Hub/Overnight/reports/V6/rope_play.txt";
    static double deadline;static int phase;static PlayerController player;static TempleAwakeningP6 temple;static ClimbableRope rope;static StringBuilder log;
    static TempleV4PlayChecks(){EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false)){deadline=EditorApplication.timeSinceStartup+40;phase=0;log=new StringBuilder();EditorApplication.update+=Tick;}};}
    public static void Begin(string report=Report){SessionState.SetString(Key+".Report",report);System.IO.File.WriteAllText(report,"RUNNING");SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;}
    static void Next(int p,float timeout){phase=p;deadline=Time.time+timeout;}
    static void Finish(string message){log.AppendLine(message);PlayerController.TestMoveOverride=null;System.IO.File.WriteAllText(SessionState.GetString(Key+".Report",Report),log.ToString());EditorApplication.update-=Tick;SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;}
    static void Tick()
    {
        if((phase==0?EditorApplication.timeSinceStartup:Time.time)>deadline){Finish("FAIL timeout phase "+phase+(player?" position="+rope.Local(player.transform.position):" no player"));return;}
        if(phase==0)
        {
            foreach(var p in Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None))if(p.isOwner&&p.GetComponentsInChildren<SkinnedMeshRenderer>().Length>0){player=p;break;}
            if(!player)return;
            log.AppendLine("PASS direct Play default character spawned");temple=TempleAwakeningP6Build.Controller;temple.JumpTo(true);temple.upperAccess.Interact();temple.upperAccess.Advance(5);rope=temple.upperAccess.rope.GetComponent<ClimbableRope>();
            if(!rope.Available){Finish("FAIL unlocked E hatch did not expose usable rope");return;}
            player.TestTeleport(rope.Point(rope.top.y+.6f),rope.transform.eulerAngles.y);PlayerController.TestMoveOverride=Vector2.zero;Next(1,5);return;
        }
        if(phase==7&&Camera.main)
        {
            var forward=Camera.main.transform.forward;forward.y=0;forward.Normalize();var right=Vector3.Cross(Vector3.up,forward);
            var toward=rope.Point(rope.bottom.y)-player.transform.position;toward.y=0;toward.Normalize();
            PlayerController.TestMoveOverride=new Vector2(Vector3.Dot(toward,right),Vector3.Dot(toward,forward));
        }
        var motor=player.GetComponent<PlayerRopeMotor>();
        if(phase==1&&motor.IsActive){log.AppendLine("PASS falling into shaft auto-grabbed rope");PlayerController.TestMoveOverride=Vector2.down;Next(2,25);}
        else if(phase==2&&!motor.IsActive&&rope.Local(player.transform.position).y<rope.bottom.y+.25f)
        {
            log.AppendLine("PASS rope descent and lower landing "+rope.Local(player.transform.position));
            player.TestTeleport(rope.Grip(2),rope.transform.eulerAngles.y);PlayerController.TestMoveOverride=Vector2.zero;Next(3,5);
        }
        else if(phase==3&&motor.IsActive){PlayerController.TestMoveOverride=Vector2.up;Next(4,25);}
        else if(phase==4&&!motor.IsActive&&Vector3.Distance(rope.Local(player.transform.position),rope.upperLanding)<.4f)
        {
            log.AppendLine("PASS rope ascent and upper landing "+rope.Local(player.transform.position));
            player.TestTeleport(rope.Grip(8),rope.transform.eulerAngles.y);PlayerController.TestMoveOverride=Vector2.zero;Next(5,5);
        }
        else if(phase==5&&motor.IsActive){PlayerController.TestJumpPressed=true;Next(6,3);}
                else if(phase==6&&!motor.IsActive)
        {
            log.AppendLine("PASS jump releases rope");player.TestTeleport(rope.transform.TransformPoint(rope.lowerLanding),rope.transform.eulerAngles.y);
            if(Camera.main)Camera.main.transform.rotation=rope.transform.rotation;
            PlayerController.TestMoveOverride=Vector2.up;Next(7,5);
        }
        else if(phase==7&&motor.IsActive){log.AppendLine("PASS moving toward rope from lower hall auto-grabbed");Finish("PASS actual owner-player auto-grab, down/up landings and jump-off; multiplayer not tested");}
    }
}
#endif
