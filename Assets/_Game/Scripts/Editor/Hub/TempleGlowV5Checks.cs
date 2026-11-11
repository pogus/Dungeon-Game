#if UNITY_EDITOR
using System.IO;
using UnityEngine;
using UnityEditor;

/// <summary>Two separate editor ticks verify overrides survive P6 and inspector updates.</summary>
[InitializeOnLoad]
public static class TempleGlowV5Checks
{
    static int phase;
    static double until;
    static float oldT,oldIdle;
    static bool oldAwake;
    static bool[] oldProgress,oldManual;
    static float[] oldValues;
    static string mode;
    static TempleGlowV5Checks(){}
    public static void Begin()
    {
        var c=TempleAwakeningP6Build.Controller;var h=c.headStates;
        oldT=c.T;oldIdle=c.IdleSeconds;oldAwake=c.Awakened;oldProgress=(bool[])h.levelProgress.Clone();
        oldManual=new bool[h.heads.Length];oldValues=new float[h.heads.Length];
        for(int i=0;i<h.heads.Length;i++){oldManual[i]=h.heads[i].useManual;oldValues[i]=h.heads[i].manualGlow;h.heads[i].useManual=true;h.heads[i].manualGlow=1;h.levelProgress[i]=false;}
        mode=Application.isPlaying?"play":"edit";c.JumpTo(true);h.Evaluate(c.duration);phase=1;until=EditorApplication.timeSinceStartup+2;
        File.WriteAllText(TempleFixesV5.Report+"/glow_"+mode+".txt","RUNNING");EditorApplication.update-=Tick;EditorApplication.update+=Tick;
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<until)return;
        var c=TempleAwakeningP6Build.Controller;var h=c.headStates;var block=new MaterialPropertyBlock();
        c.Step(.02f);h.Evaluate(c.duration);float expected=phase==1?1:0;
        foreach(var head in h.heads)foreach(var r in new[]{head.eyes,head.rune})
        {
            r.GetPropertyBlock(block);
            if(Mathf.Abs(block.GetFloat("_Glow")-expected)>.0001f||r.forceRenderingOff){Finish("FAIL "+mode+" override "+expected+" renderer "+r.name);return;}
        }
        File.AppendAllText(TempleFixesV5.Report+"/glow_"+mode+".txt","\nPASS "+mode+" manual="+expected+" on eyes and runes for all six heads after two seconds and P6.Step");
        if(phase==1){foreach(var head in h.heads)head.manualGlow=0;h.Evaluate(c.duration);phase=2;until=EditorApplication.timeSinceStartup+2;return;}
        Finish("PASS manual 1/0 remain stable; progress and defaults restored");
    }
    static void Finish(string result)
    {
        EditorApplication.update-=Tick;File.AppendAllText(TempleFixesV5.Report+"/glow_"+mode+".txt","\n"+result);
        var c=TempleAwakeningP6Build.Controller;var h=c.headStates;
        for(int i=0;i<h.heads.Length;i++){h.heads[i].useManual=oldManual[i];h.heads[i].manualGlow=oldValues[i];}
        h.levelProgress=oldProgress;h.Advance(2);c.SetAwakened(oldAwake);c.SetState(oldT,oldIdle);
    }
}
#endif
