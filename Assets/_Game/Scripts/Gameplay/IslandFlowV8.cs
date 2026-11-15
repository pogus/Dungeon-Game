using UnityEngine;

/// <summary>
/// V8-08/09: the connected island rune-flow network and its release into the sky. Built by IslandFlowBuildV8, evaluated
/// from IslandRestorationV7.Evaluate. Everything is a pure function of (finale second, idle clock): the meshes carry
/// per-vertex arrival seconds and the shaders do the rest, so a scrub or a reverse is exact and nothing is simulated.
///   flowStart..flowEnd      the wave travels from the six beam hits along the links and lights each rune
///   releaseStart + span     runes charge, lift as glyph fragments, break into motes and rise (same travelling order)
///   bridges                 deck veins and the A6 bridge runes light when the wave reaches them and STAY lit
/// Scope: local presentation only, like the rest of the finale. Nothing here is saved or replicated.
/// </summary>
[ExecuteAlways]
public sealed class IslandFlowV8 : MonoBehaviour
{
    public Renderer groundFlow, bridgeFlow, motes;
    public Renderer[] bridgeRunes = new Renderer[0];
    public float[] bridgeArrival = new float[0];
    public int[] bridgeColour = new int[0];
    public float flowStart = 34f, flowEnd = 48f, releaseStart = 49.5f, releaseSpan = 6.5f, groundEnd = 60.5f;
    public float glyphGain = 2f, bridgeRuneGlow = 1f;
    [Tooltip("Material values of the A6 bridge runes while dormant (restored exactly when the finale is off).")]
    public float bridgeDormantGlow = .16f;
    public Color bridgeDormantColour = new Color(.23f, .55f, .46f);
    [Header("Retired V7 scatter (kept only so the build can be reverted)")]
    public Renderer[] archivedV7Runes = new Renderer[0];
    public Vector3[] archivedDustOrigins = new Vector3[0];
    public int[] archivedDustColours = new int[0];
    MaterialPropertyBlock block;
    readonly Vector4[] colours = new Vector4[6];
    static readonly int IdSeconds = Shader.PropertyToID("_Seconds"), IdClock = Shader.PropertyToID("_Clock"), IdIntensity = Shader.PropertyToID("_Intensity"),
        IdRelease = Shader.PropertyToID("_Release"), IdColours = Shader.PropertyToID("_HeadColours"), IdGlow = Shader.PropertyToID("_Glow"), IdColor = Shader.PropertyToID("_Color");
    static float W(float t, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

    /// <summary>Release second of a rune that the wave reached at the given arrival second.</summary>
    public float ReleaseSecond(float arrival) => releaseStart + (arrival - flowStart) * releaseSpan / Mathf.Max(.01f, flowEnd - flowStart);
    /// <summary>0..1 how lit bridge i is at finale second f (stays 1 to the end and in the completed state).</summary>
    public float BridgeLit(int i, float f) => W(f, bridgeArrival[i], bridgeArrival[i] + 2.5f);

    void OnEnable() { Off(); }
    void Off()
    {
        if (groundFlow) groundFlow.forceRenderingOff = true; if (bridgeFlow) bridgeFlow.forceRenderingOff = true; if (motes) motes.forceRenderingOff = true;
        foreach (var r in bridgeRunes) if (r) r.SetPropertyBlock(null);
    }
    void Push(Renderer r, float f, float clock, float strength, bool persist, bool on)
    {
        if (!r) return;
        r.forceRenderingOff = !on; if (!on) return;
        r.GetPropertyBlock(block); block.SetFloat(IdSeconds, f); block.SetFloat(IdClock, clock); block.SetFloat(IdIntensity, strength);
        block.SetVector(IdRelease, new Vector4(flowStart, releaseStart, releaseSpan / Mathf.Max(.01f, flowEnd - flowStart), persist ? 1 : 0));
        block.SetVectorArray(IdColours, colours); r.SetPropertyBlock(block);
    }
    public void Evaluate(IslandRestorationV7 v7, float f, float clock, float strength, bool active)
    {
        if (!active || strength <= .001f || f < flowStart - 2.5f) { Off(); return; }
        if (block == null) block = new MaterialPropertyBlock();
        var heads = v7.finale.controller.headStates.heads;
        for (int i = 0; i < 6; i++) { var c = heads[i].colour * glyphGain; colours[i] = new Vector4(c.r, c.g, c.b, 1); }
        Push(groundFlow, f, clock, strength, false, f < groundEnd);
        Push(bridgeFlow, f, clock, strength, true, true);
        Push(motes, f, clock, strength, false, true);
        for (int i = 0; i < bridgeRunes.Length; i++)
        {
            var r = bridgeRunes[i]; if (!r) continue;
            float lit = BridgeLit(i, f) * strength;
            if (lit <= .001f) { r.SetPropertyBlock(null); continue; }
            var target = heads[bridgeColour[i]].colour * .75f; target.a = 1;
            r.GetPropertyBlock(block); block.SetFloat(IdGlow, Mathf.Lerp(bridgeDormantGlow, bridgeRuneGlow, lit));
            block.SetColor(IdColor, Color.Lerp(bridgeDormantColour, target, lit)); r.SetPropertyBlock(block);
        }
    }
}
