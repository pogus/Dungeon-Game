#if UNITY_EDITOR
using UnityEngine;
public static class A5Checks
{
    public static string Run()
    {
        var root = GameObject.Find("P6_TempleAwakening");
        var states = root.GetComponent("TempleHeadStates");
        if (!states) return "FAIL A5: independent head activation component missing";
        var c = root.GetComponent<TempleAwakeningP6>();
        var h = (TempleHeadStates)states;
        var previous = (bool[])h.levelProgress.Clone();
        float oldT = c.T, oldIdle = c.IdleSeconds;
        var text = new System.Text.StringBuilder();
        try
        {
            if (h.heads.Length != 6) return "FAIL A5: expected six heads";
            for (int i=0;i<6;i++) h.Activate(i,false);
            h.Advance(2f); c.SetState(1f,0f);
            var block = new MaterialPropertyBlock();
            for (int i=0;i<6;i++)
            {
                h.heads[i].eyes.GetPropertyBlock(block);
                if (block.GetFloat("_Glow") != 0f) return "FAIL A5: awake head lit without level progress";
                for(int j=0;j<i;j++) if(h.heads[i].glyph==h.heads[j].glyph) return "FAIL A5: duplicate master rune";
            }
            for(int i=0;i<6;i++)
            {
                h.Activate(i,true); h.Advance(2f); c.SetState(1f,0f);
                for(int j=0;j<6;j++)
                {
                    h.heads[j].eyes.GetPropertyBlock(block);
                    if(Mathf.Abs(block.GetFloat("_Glow")-(i==j?1f:0f))>.001f) return "FAIL A5: head activation leaked to neighbour";
                    h.heads[j].rune.GetPropertyBlock(block);
                    if(Mathf.Abs(block.GetFloat("_Glow")-(i==j?1f:0f))>.001f) return "FAIL A5: master rune and eyes disagree";
                }
                h.Activate(i,false); h.Advance(2f);
            }
            h.Activate(0,true); c.Step(2f);
            h.heads[0].eyes.GetPropertyBlock(block);
            if(block.GetFloat("_Glow")<.999f) return "FAIL A5: P6 runtime Step does not advance head activation";
            h.Activate(0,false); h.Advance(2f);
            h.Activate(0,true); h.Advance(.3f);
            h.heads[0].eyes.GetPropertyBlock(block);
            if(block.GetFloat("_Glow")<=0f||block.GetFloat("_Glow")>=1f) return "FAIL A5: fade jumps";
            c.SetState(0f,0f);
            foreach(var head in h.heads) if(!head.rune.forceRenderingOff||!head.eyes.forceRenderingOff) return "FAIL A5: dormant effects visible";
            text.AppendLine("PASS A5: six distinct runes; all dark at awakening; each activation/deactivation isolated; rune/eyes agree; eased fade; dormant hidden.");
            return text.ToString();
        }
        finally
        {
            h.levelProgress=previous; h.Advance(2f); c.SetState(oldT,oldIdle);
        }
    }
}
#endif
