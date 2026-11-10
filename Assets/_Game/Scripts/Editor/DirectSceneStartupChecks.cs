#if UNITY_EDITOR
using UnityEngine;
[UnityEditor.InitializeOnLoad]
public static class DirectSceneStartupChecks
{
    const string WatchKey="Reliquary.CheckDirectPlay";
    static double deadline;
    static DirectSceneStartupChecks()
    {
        UnityEditor.EditorApplication.playModeStateChanged+=state=>
        {
            if(state==UnityEditor.PlayModeStateChange.EnteredPlayMode&&UnityEditor.SessionState.GetBool(WatchKey,false))
            {deadline=UnityEditor.EditorApplication.timeSinceStartup+40;UnityEditor.EditorApplication.update+=Watch;}
        };
    }
    public static void BeginPlayCheck()
    {
        System.IO.File.WriteAllText("C:/Users/pontu/.claude/gpt-cwd/direct_play_check.txt","RUNNING");
        UnityEditor.SessionState.SetBool(WatchKey,true);
        UnityEditor.EditorApplication.isPlaying=true;
    }
    static void Watch()
    {
        string outcome=null;
        foreach(var b in Object.FindObjectsByType<MonoBehaviour>())if(b.GetType().Name=="PlayerCharacter")
        {
            string id=(string)b.GetType().GetProperty("CharacterId").GetValue(b);
            int meshes=b.GetComponentsInChildren<SkinnedMeshRenderer>().Length;
            if(!string.IsNullOrEmpty(id)&&meshes>0)outcome="PASS direct Play: character="+id+", rendered meshes="+meshes;
        }
        if(outcome==null&&UnityEditor.EditorApplication.timeSinceStartup>deadline)outcome="FAIL direct Play: no rendered character before timeout";
        if(outcome==null)return;
        if(outcome.StartsWith("PASS"))
        {
            var hall=System.Type.GetType("RoyalHallV3, Assembly-CSharp-Editor");
            var smoke=hall?.GetMethod("RuntimeSmokeCheck");if(smoke!=null)outcome+="\n"+(string)smoke.Invoke(null,null);
        }
        System.IO.File.WriteAllText("C:/Users/pontu/.claude/gpt-cwd/direct_play_check.txt",outcome);
        UnityEditor.EditorApplication.update-=Watch;UnityEditor.SessionState.SetBool(WatchKey,false);
        UnityEditor.EditorApplication.isPlaying=false;
    }
    public static string Run()
    {
        var type=System.Type.GetType("DirectSceneStartupPolicy, Assembly-CSharp");
        if(type==null)return "FAIL: no direct-scene policy or occupied-port recovery";
        var method=type.GetMethod("UseLocalSession");
        bool Run(bool lobby,bool editor,bool explicitDev)=>(bool)method.Invoke(null,new object[]{lobby,editor,explicitDev});
        if(Run(true,true,true))return "FAIL: local startup overrides valid lobby";
        if(!Run(false,true,false))return "FAIL: direct editor play unavailable";
        if(Run(false,false,false))return "FAIL: retail build implicitly hosts without lobby";
        if(!Run(false,false,true))return "FAIL: explicit development launch unavailable";
        using(var held=new System.Net.Sockets.UdpClient(0))
        {
            int occupied=((System.Net.IPEndPoint)held.Client.LocalEndPoint).Port;
            if(occupied<65516)
            {
                var port=(ushort)type.GetMethod("AvailablePort").Invoke(null,new object[]{(ushort)occupied});
                if(port==occupied)return "FAIL: occupied host port reused";
                using(var probe=new System.Net.Sockets.UdpClient(port)){}
            }
        }
        return "PASS: valid lobby wins; editor direct start allowed; retail requires lobby; explicit dev supported; occupied port recovered";
    }
}
#endif
