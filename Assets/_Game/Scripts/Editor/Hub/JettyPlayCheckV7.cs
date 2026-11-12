#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class JettyPlayCheckV7
{
    const string Key="Reliquary.JettyV7",Report="Docs/Hub/Overnight/reports/V7/jetty_play.txt";
    static PlayerController player;static Collider deck;static int phase;static double deadline;static float began;static string log;
    static JettyPlayCheckV7()
    {
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false))
            {phase=0;player=null;deadline=EditorApplication.timeSinceStartup+70;log="";EditorApplication.update+=Tick;}
            if(state==PlayModeStateChange.ExitingPlayMode)EditorApplication.update-=Tick;
        };
    }
    public static void Begin(){File.WriteAllText(Report,"RUNNING");SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;}
    static void Finish(string message)
    {
        PlayerController.TestMoveOverride=null;PlayerController.TestJumpPressed=false;
        File.WriteAllText(Report,log+message);EditorApplication.update-=Tick;SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;
    }
    static void Tick()
    {
        if(phase==0)
        {
            foreach(var p in Object.FindObjectsByType<PlayerController>())if(p.isOwner&&p.GetComponentsInChildren<SkinnedMeshRenderer>().Length>0){player=p;break;}
            if(!player||Time.time<2){if(EditorApplication.timeSinceStartup>deadline)Finish("FAIL owner spawn");return;}
            foreach(var col in Object.FindObjectsByType<Collider>())if(col.name=="Main_Deck")deck=col;
            if(!deck){Finish("FAIL no jetty deck");return;}
            var point=deck.bounds.center;point.x=deck.bounds.min.x-.7f;point.z+=2;
            if(!SurfaceWaterVolume.Find(point,out float h)){Finish("FAIL no jetty water fixture");return;}
            point.y=h-.9f;player.TestTeleport(point,90);began=Time.time;phase=1;
            log="Owner jetty fixture="+point+" deck bounds="+deck.bounds+"\n";
        }
        if(!player||!player.isOwner){Finish("FAIL owner lost");return;}
        if(Camera.main)Camera.main.transform.rotation=Quaternion.Euler(0,90,0);
        PlayerController.TestMoveOverride=Vector2.up;
        var traversal=player.GetComponent<TraversalMotor>();
        if(phase==1&&traversal.IsActive)
        {log+="PASS water approach grabbed "+traversal.State+" at "+player.transform.position+"\n";PlayerController.TestMoveOverride=Vector2.zero;PlayerController.TestJumpPressed=true;phase=2;began=Time.time;}
        else if(phase==2&&!traversal.IsActive)
        {log+="PASS climb released onto top at "+player.transform.position+"\n";phase=3;began=Time.time;}
        else if(phase==3&&Time.time-began>3)
        {
            var point=player.transform.position;point.y=deck.bounds.center.y;
            bool onDeck=deck.bounds.Contains(point)&&player.transform.position.y>deck.bounds.max.y-.2f;
            Finish((onDeck?"PASS":"FAIL")+" real-time held-forward landing on deck at "+player.transform.position+" traversal="+traversal.State);return;
        }
        if(Time.time-began>20)Finish("FAIL timeout phase="+phase+" position="+player.transform.position+" traversal="+traversal.State+" rejection="+traversal.LastLedgeRejection);
    }
}
#endif
