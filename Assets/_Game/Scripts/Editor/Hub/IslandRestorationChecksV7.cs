#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Contract checks, plus an uninterrupted live-owner gate/completion/reversal run.</summary>
[InitializeOnLoad]
public static class IslandRestorationChecksV7
{
    const string Folder="Docs/Hub/Overnight/reports/V7/",Key="Reliquary.RestorationV7.Play";
    static TempleAwakeningP6 c;static PlayerController owner;static int phase,started,completed,samples,peakDust;static float began,maxFrame;
    static double deadline;static StringBuilder live;static Vector3 ownerStart;
    static IslandRestorationChecksV7()
    {
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false))
            {phase=0;owner=null;deadline=EditorApplication.timeSinceStartup+70;live=new StringBuilder();EditorApplication.update+=Tick;}
            if(state==PlayModeStateChange.ExitingPlayMode)EditorApplication.update-=Tick;
        };
    }
    static void Heads(int n){for(int i=0;i<6;i++){c.headStates.heads[i].useManual=true;c.headStates.heads[i].manualGlow=i<n?1:0;}}
    public static string Check()
    {
        c=TempleAwakeningP6Build.Controller;var fin=c.finale;var e=fin.restoration;var report=new StringBuilder();int failures=0,checks=0;
        void Assert(bool ok,string message){checks++;if(!ok){failures++;report.AppendLine("FAIL "+message);}}
        fin.SetState(0,0);Heads(0);c.JumpTo(false);int count;string baseline=TempleAwakeningP6Build.StateHash(out count);
        try
        {
            Assert(fin.duration>=c.duration,"finale at least as long as awakening");
            c.JumpTo(true);Heads(5);fin.Step(3);Assert(fin.Seconds==0&&!fin.ShouldRun,"five-head gate");
            Heads(6);c.SetState(.5f,0);fin.Step(1);Assert(fin.Seconds==0,"incomplete temple gate");
            c.JumpTo(true);fin.Step(.05f);Assert(fin.Seconds>0&&fin.ShouldRun,"six heads awake starts");
            for(float f=0;f<=fin.duration;f+=.25f)
            {
                fin.SetState(f,f);c.SetState(1,f);
                for(int a=0;a<6;a++)for(int b=a+1;b<6;b++)
                    Assert(Vector3.Distance(c.parts[e.headParts[a]].tr.position,c.parts[e.headParts[b]].tr.position)>8,"head separation "+a+","+b+" f="+f);
                Assert(e.dust.particleCount<=128,"dust cap f="+f);
                if(!e.flow&&f>44&&f<47)Assert(e.dust.particleCount>0,"rising dust present f="+f);
                if(f>=10)for(int i=0;i<6;i++)
                {
                    var tr=c.parts[e.headParts[i]].tr;Vector3 target=c.transform.TransformPoint(e.focus+Vector3.up*(.35f*Mathf.Sin(f*.55f)));
                    Assert(Vector3.Dot(tr.TransformDirection(e.faceAxes[i]),(target-tr.position).normalized)>.999f,"head facing focus i="+i+" f="+f);
                    if(f<e.beamFadeStart){var block=new MaterialPropertyBlock();e.twinEyeRenderers[i].GetPropertyBlock(block);
                        Assert(Vector3.Distance(block.GetVector("_EyeLeft"),tr.TransformPoint(e.eyePoints[i*2]))<.0001f,"actual left eye i="+i);
                        Assert(Vector3.Distance(block.GetVector("_EyeRight"),tr.TransformPoint(e.eyePoints[i*2+1]))<.0001f,"actual right eye i="+i);}
                }
                if(f>=e.beamFadeEnd){Assert(!e.diamondRenderer.forceRenderingOff,"diamond retained");foreach(var r in e.twinEyeRenderers)Assert(r.forceRenderingOff,"eye beam cleared");foreach(var r in e.reflectionRenderers)Assert(r.forceRenderingOff,"reflection cleared");}
            }
            var ground=GameObject.Find("ground").GetComponent<Collider>();
            foreach(var point in e.groundTargets){var world=c.transform.TransformPoint(point);Assert(ground.Raycast(new Ray(world+Vector3.up*5,Vector3.down),out var hit,10)&&Vector3.Distance(world,hit.point)<.3f,"reflected target terrain contact");}
            int corners=0;float worstOffset=0;
            foreach(var r in e.islandRunes)
            {
                var mesh=r.GetComponent<MeshFilter>().sharedMesh;var positions=mesh.vertices;var normals=mesh.normals;
                for(int i=0;i<positions.Length;i++)
                {
                    var world=r.transform.TransformPoint(positions[i]);var normal=r.transform.TransformDirection(normals[i]);
                    bool hitSurface=ground.Raycast(new Ray(world+normal,-normal),out var contact,2);
                    float offset=hitSurface?Vector3.Distance(world,contact.point):999;
                    Assert(hitSurface&&offset<.08f,"terrain rune corner "+r.name+"/"+i+" offset="+offset);corners++;worstOffset=Mathf.Max(worstOffset,offset);
                }
            }
            report.AppendLine("Terrain rune corners="+corners+" maximum surface lift="+worstOffset+"m.");
            int vertices=0,draws=0;foreach(var r in e.GetComponentsInChildren<MeshRenderer>()){vertices+=r.GetComponent<MeshFilter>().sharedMesh.vertexCount;draws+=r.sharedMaterials.Length;}
            Assert(vertices<=(e.flow?100000:12000),"visible vertex budget "+vertices);Assert(draws+1<=24,"draw budget "+(draws+1));
            report.AppendLine("Geometry="+vertices+" vertices, "+(draws+1)+" main colour draws including dust (depth/normal passes additional).");
            // Repeated arbitrary scrubs and interrupted reverse must restore every transform, scale and visibility bit.
            for(int cycle=0;cycle<3;cycle++)
            {
                foreach(float f in new[]{fin.duration,7f,31f,43.4f,18f}){fin.SetState(f,f);c.SetState(1,f);}
                Heads(0);for(int i=0;i<600;i++)c.Step(.05f);c.JumpTo(false);fin.SetState(0,0);
                string after=TempleAwakeningP6Build.StateHash(out count);Assert(after==baseline,"exact reverse cycle "+cycle+" "+after+" vs "+baseline);
                c.JumpTo(true);Heads(6);
            }
            report.AppendLine("Checks="+checks+", failures="+failures+", dormant hash="+baseline+".");
        }
        finally{Heads(0);foreach(var h in c.headStates.heads)h.useManual=false;fin.SetState(0,0);c.JumpTo(false);}
        File.WriteAllText(Folder+"restoration_contract.txt",report.ToString());
        if(failures>0)throw new Exception(report.ToString());
        return report.ToString();
    }
    public static void Begin()
    {File.WriteAllText(Folder+"restoration_play.txt","RUNNING");SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;}
    static void End(string message)
    {
        live.AppendLine(message);if(c){Heads(0);foreach(var h in c.headStates.heads)h.useManual=false;c.finale.SetState(0,0);c.JumpTo(false);}
        File.WriteAllText(Folder+"restoration_play.txt",live.ToString());EditorApplication.update-=Tick;SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;
    }
    static void Tick()
    {
        if(phase==0)
        {
            foreach(var p in UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None))if(p.isOwner&&p.GetComponentsInChildren<SkinnedMeshRenderer>().Length>0){owner=p;break;}
            if(!owner){if(EditorApplication.timeSinceStartup>deadline)End("FAIL owner did not spawn");return;}
            c=TempleAwakeningP6Build.Controller;c.JumpTo(true);c.finale.SetState(0,0);Heads(5);started=completed=samples=peakDust=0;maxFrame=0;ownerStart=owner.transform.position;
            c.finale.onFinaleStarted.AddListener(()=>started++);c.finale.onFinaleComplete.AddListener(()=>completed++);
            began=Time.time;phase=1;live.AppendLine("PASS rendered owner spawned; uninterrupted realtime check begun");
        }
        if(!owner||!owner.isOwner){End("FAIL owner lost during phase "+phase);return;}
        samples++;maxFrame=Mathf.Max(maxFrame,Time.unscaledDeltaTime);peakDust=Mathf.Max(peakDust,c.finale.restoration.dust.particleCount);
        if(phase==1&&Time.time-began>3)
        {if(c.finale.Active||started!=0){End("FAIL five-head gate");return;}live.AppendLine("PASS five heads remained off for 3 seconds");Heads(6);began=Time.time;phase=2;}
        else if(phase==2&&Time.time-began>c.finale.duration+3)
        {
            if(!c.finale.Complete||started!=1||completed!=1||(!c.finale.restoration.flow&&peakDust==0)||peakDust>128){End("FAIL completion/events/dust: "+c.finale.Seconds+" starts="+started+" completes="+completed+" peakDust="+peakDust);return;}
            live.AppendLine("PASS configured-duration completion, event once; stable owner through duration + 3 seconds; peak legacy dust="+peakDust+"; samples="+samples+", worst editor frame="+maxFrame+"s (not standalone benchmark)");
            Heads(5);began=Time.time;phase=3;
        }
        else if(phase==3&&Time.time-began>c.finale.duration/Mathf.Max(.1f,c.finale.reverseSpeed)+2)
        {
            if(c.finale.Active||c.finale.restoration.dust.particleCount!=0){End("FAIL interrupted reversal did not clear");return;}
            live.AppendLine("PASS losing sixth head reversed and cleared restoration");Heads(6);began=Time.time;phase=4;
        }
        else if(phase==4&&Time.time-began>3)
        {End(started==2&&completed==1?"PASS activation repeated; completion remained once; total owner displacement="+Vector3.Distance(ownerStart,owner.transform.position):"FAIL repeated event counts");}
        File.WriteAllText(Folder+"restoration_play_current.txt","phase="+phase+" elapsed="+(Time.time-began)+" finale="+c.finale.Seconds+" owner="+owner.name);
    }
}
#endif
