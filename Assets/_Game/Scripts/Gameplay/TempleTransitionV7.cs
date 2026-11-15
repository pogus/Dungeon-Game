using UnityEngine;

/// <summary>A solid flat mask and recessed flank seals; no projecting hood/roof and no doorway notch.</summary>
[ExecuteAlways]
public sealed class TempleTransitionV7 : MonoBehaviour
{
    public TempleAwakeningP6 controller;
    public Transform[] solids = new Transform[0];
    public Renderer[] stone = new Renderer[0];
    public Collider[] collision = new Collider[0];
    public float start = 16f, ready = 20f;
    [Header("Optional V8 crown reveal: retain full cover until the decorative crown is visible")]
    public Transform crownRevealMask;
    public float crownRevealStart = 21f, crownRevealReady = 25f, crownSettledScale = 1f;
    public void Apply(float seconds)
    {
        float amount = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, ready, seconds));
        foreach (var tr in solids) if (tr)
        {
            tr.localScale = new Vector3(1, Mathf.Max(.001f, amount), 1);
            tr.localPosition = new Vector3(0, .1f * (1 - amount), 0);
        }
        if(crownRevealMask)
        {
            float reveal=Mathf.SmoothStep(0,1,Mathf.InverseLerp(crownRevealStart,crownRevealReady,seconds));
            crownRevealMask.localScale=new Vector3(1,Mathf.Max(.001f,amount)*Mathf.Lerp(1,crownSettledScale,reveal),1);
        }
        foreach (var r in stone) if (r) r.forceRenderingOff = amount <= .001f;
        foreach (var c in collision) if (c) c.enabled = amount >= .99f;
    }
    void OnEnable() { if (controller) Apply(controller.Seconds); }
}
