using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Explicitly flagged local UDP test only; never runs during normal gameplay.</summary>
[InitializeOnLoad]
public static class CaveEpicPeer
{
    static string Dir=>Path.GetFullPath(Path.Combine(Application.dataPath,"../../Dungeon-Game/Docs/Hub/Overnight/reports/CaveEpic/"))+Path.DirectorySeparatorChar;
    const string Key="CaveEpic.PeerHost";
    static int phase;static double since,deadline;static bool observer,late;
    static CaveEpicPeer()
    {
        EditorApplication.playModeStateChanged+=s=>
        {
            if(s==PlayModeStateChange.EnteredPlayMode)
            {
                var args=Environment.GetCommandLineArgs();observer=args.Contains("-cavepeer");late=args.Contains("-cavelate");
                if(observer||SessionState.GetBool(Key,false)){phase=0;since=EditorApplication.timeSinceStartup;deadline=since+300;EditorApplication.update-=Tick;EditorApplication.update+=Tick;}
            }
            if(s==PlayModeStateChange.ExitingPlayMode)EditorApplication.update-=Tick;
        };
    }
    public static string BeginHost()
    {
        foreach(var n in new[]{"peer-host.txt","peer-client.txt","peer-late.txt"})File.WriteAllText(Dir+n,"WAITING "+DateTime.Now);
        SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;return "host starting";
    }
    public static string FinishHost(){SessionState.SetBool(Key,false);EditorApplication.update-=Tick;EditorApplication.isPlaying=false;return "host stopped";}
    static void Write(string file,string text){File.WriteAllText(Dir+file,text);Debug.Log("[CavePeer] "+text);}
    static void Tick()
    {
        if(!EditorApplication.isPlaying)return;
        if(EditorApplication.timeSinceStartup>deadline){Write(observer?(late?"peer-late.txt":"peer-client.txt"):"peer-host.txt","FAIL local peer timeout phase="+phase);EditorApplication.update-=Tick;if(observer)EditorApplication.Exit(1);return;}
        var players=UnityEngine.Object.FindObjectsByType<PlayerController>();if((observer||phase==0)&&(players.Length<2||!players.Any(p=>p.isOwner)||!players.Any(p=>!p.isOwner)))return;
        var d=UnityEngine.Object.FindAnyObjectByType<SecretCaveDoor>();if(!d)return;
        double now=EditorApplication.timeSinceStartup;
        if(observer)
        {
            if(phase==0)
            {
                if(late)
                {
                    // Wait for the scene network object's spawn/SyncVar initial state.
                    if(!d.IsOpen||d.OpenProgress<.999f)return;
                    Write("peer-late.txt","PASS late-joining UDP client sees opened seal immediately; six sections="+d.transform.Find("FullStoneSeal").childCount+" progress="+d.OpenProgress+" owner/remote players="+players.Length);
                    EditorApplication.update-=Tick;EditorApplication.Exit(0);return;
                }
                if(SecretCaveDoor.AllHeadsAwake||d.IsOpen)return;
                Write("peer-client.txt","CLOSED_SEEN local/remote players="+players.Length);phase=1;
            }
            if(phase==1&&d.IsOpen&&d.OpenProgress>0&&d.OpenProgress<1){Write("peer-client.txt","OPENING_SEEN progress="+d.OpenProgress);phase=2;}
            if(phase==2&&d.OpenProgress>=.999f)
            {
                var so=new SerializedObject(d);var section=so.FindProperty("stoneSections");var origin=so.FindProperty("sectionClosed");var travel=so.FindProperty("sectionTravel");bool exact=true;
                for(int i=0;i<section.arraySize;i++){var t=(Transform)section.GetArrayElementAtIndex(i).objectReferenceValue;exact&=(t.localPosition-(origin.GetArrayElementAtIndex(i).vector3Value+travel.GetArrayElementAtIndex(i).vector3Value)).sqrMagnitude<.000001f;}
                Write("peer-client.txt",(exact&&SecretCaveDoor.AllHeadsAwake?"PASS":"FAIL")+" remote six-level progress and gradual opening replicated; final section transforms exact="+exact+" players="+players.Length);
                EditorApplication.update-=Tick;EditorApplication.Exit(0);
            }
            return;
        }
        if(phase==0&&File.ReadAllText(Dir+"peer-client.txt").StartsWith("CLOSED_SEEN"))
        {
            SecretCaveDoor.ForceCompleteAllLevels();phase=1;since=now;Write("peer-host.txt","CLIENT_JOINED; host completing six levels");
        }
        if(phase==1&&now-since>1&&SecretCaveDoor.AllHeadsAwake){d.Interact();phase=2;since=now;}
        if(phase==2&&now-since>9&&d.IsOpen&&d.OpenProgress>=.999f){Write("peer-host.txt","PASS host networked door completes with connected remote; waiting for late join");phase=3;}
    }
}
