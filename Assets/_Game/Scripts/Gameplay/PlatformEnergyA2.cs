using UnityEngine;

/// <summary>
/// A2 platform energy overlay. Every renderer uses the Reliquary/Hub/EnergyFlow shader, whose vertices carry their own
/// arrival second (uv1.x). This component only pushes the P6 clock into them, so the look is a pure function of
/// (seconds, idle): dormant (0) draws nothing at all, forward lights veins and border glyphs as the energy reaches them,
/// and running the clock backwards retracts them in exact reverse order. Driven by TempleAwakeningP6.Evaluate.
/// </summary>
[ExecuteAlways]
public sealed class PlatformEnergyA2 : MonoBehaviour
{
    public Renderer[] renderers = new Renderer[0];
    [Tooltip("Seconds of the P6 timeline when the last part of the overlay has fully arrived (for info and tests).")]
    public float fullyLitAt = 9.5f;

    static readonly int IdTime = Shader.PropertyToID("_EnergyTime"), IdIdle = Shader.PropertyToID("_Idle");
    MaterialPropertyBlock mpb;
    float lastS = -1f;

    public float Seconds => Mathf.Max(0f, lastS);

    public void Evaluate(float seconds, float idleSeconds)
    {
        if (mpb == null) mpb = new MaterialPropertyBlock();
        lastS = seconds;
        bool any = seconds > 0f;
        foreach (var r in renderers)
        {
            if (!r) continue;
            r.forceRenderingOff = !any;   // nothing to draw while dormant
            r.GetPropertyBlock(mpb);
            mpb.SetFloat(IdTime, seconds);
            mpb.SetFloat(IdIdle, idleSeconds);
            r.SetPropertyBlock(mpb);
        }
    }

    void OnEnable() { if (lastS < 0f) Evaluate(0f, 0f); }
}
