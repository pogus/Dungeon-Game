using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Finale clock. V7 restoration replaces the archived V6 demonstration when restoration is assigned.
/// Runs when the temple is fully awake AND all six heads are lit (TempleHeadStates.AllLit:
/// levelProgress faded in, or the manual glow at 1). One clock, 0..duration seconds; everything is a pure function of
/// (seconds, idle clock), so it scrubs, reverses (2x when a head goes dark or the temple sleeps) and renders
/// deterministically. Nothing is created at runtime.
///   0.0 - 4.0 s  six coloured ribbons grow from the forehead runes to the focus above the altar (0.3 s apart)
///   1.5 - 4.0 s  the focus brightens
///   3.5 - 7.0 s  the sky beam rises from the altar through the pillar ring
///   6.5 - 10.5 s the crown (a ring of light at the pillar ring) spreads out
///   12 s         end phase reached: onFinaleComplete (Play only), Complete stays true
/// Stepped by TempleAwakeningP6.Step and evaluated at the end of its Evaluate (the ribbons follow the bobbing heads).
/// Network: no sync of its own. It follows TempleHeadStates.levelProgress and the P6 state on each machine, so it is
/// only as synchronised as those two are (levelProgress is local today).
/// </summary>
[ExecuteAlways]
public sealed class TempleFinale : MonoBehaviour
{
    public TempleAwakeningP6 controller;
    public TempleHeadStates headStates;
    public IslandRestorationV7 restoration;
    [Min(1f)] public float duration = 12f;
    [Min(0.1f)] public float reverseSpeed = 2f;

    [Header("Built by TempleFixesV6 (positions are temple-local = controller space)")]
    public Transform[] ribbons = new Transform[0];
    public Renderer[] ribbonRenderers = new Renderer[0];
    public Vector3 focus = new Vector3(0f, 112f, 33f);
    public Renderer focusGlow, skyBeam, crown;
    public Transform crownTransform;
    public float crownRadius = 29f;
    [ColorUsage(false, true)] public Color beamColour = new Color(0.45f, 1f, 0.95f);

    [Header("Hooks (Play mode only)")]
    public UnityEvent onFinaleStarted = new UnityEvent();
    public UnityEvent onFinaleComplete = new UnityEvent();

    [System.NonSerialized] float seconds;
    [System.NonSerialized] float clock;
    MaterialPropertyBlock block;

    static readonly int IdColor = Shader.PropertyToID("_Color"), IdAlpha = Shader.PropertyToID("_Alpha"),
        IdGrow = Shader.PropertyToID("_Grow"), IdPhase = Shader.PropertyToID("_Phase"), IdGlow = Shader.PropertyToID("_Glow");

    public float Seconds => seconds;
    public bool Active => seconds > 0f;
    /// <summary>The restoration has completed and the saved-island orbit continues.</summary>
    public bool Complete => seconds >= duration;
    /// <summary>All six heads lit and the awakening finished.</summary>
    public bool ShouldRun => controller && controller.T >= 0.9999f && headStates && headStates.AllLit;

    void OnEnable() { Evaluate(); }

    /// <summary>Advance: forward 1x while ShouldRun, back at reverseSpeed otherwise.</summary>
    public void Step(float dt)
    {
        dt = Mathf.Max(0f, dt);
        float before = seconds;
        bool run = ShouldRun;
        if (run) { seconds = Mathf.Min(duration, seconds + dt); clock += dt; }
        else
        {
            seconds = Mathf.Max(0f, seconds - dt * reverseSpeed);
            if (seconds <= 0f) clock = 0f; else clock += dt;
        }
        if (seconds <= 0f && before <= 0f) return;   // resting dark: nothing to do
        Evaluate();
        if (!Application.isPlaying) return;
        if (before <= 0f && seconds > 0f) onFinaleStarted.Invoke();
        if (before < duration && seconds >= duration) onFinaleComplete.Invoke();
    }

    /// <summary>Pure: jump to a finale second and idle clock (renders, tests, late joiners).</summary>
    public void SetState(float finaleSeconds, float clockSeconds)
    {
        seconds = Mathf.Clamp(finaleSeconds, 0f, duration); clock = Mathf.Max(0f, clockSeconds);
        Evaluate();
        if (restoration && seconds <= 0 && controller) controller.SetState(controller.T, controller.IdleSeconds);
    }

    static float W(float s, float a, float b) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((s - a) / (b - a))); }

    public void Evaluate()
    {
        if (restoration) { restoration.Evaluate(seconds, clock); return; }
        if (block == null) block = new MaterialPropertyBlock();
        Transform root = controller ? controller.transform : transform;
        Vector3 focusW = root.TransformPoint(focus);
        float f = seconds;

        for (int i = 0; i < ribbons.Length; i++)
        {
            var tr = ribbons[i]; if (!tr) continue;
            var head = headStates && i < headStates.heads.Length ? headStates.heads[i] : null;
            Vector3 src = head != null && head.rune ? head.rune.bounds.center : (head != null && head.eyes ? head.eyes.bounds.center : root.position);
            if (f <= 0f) { src = root.position; }   // dark: park at a fixed pose so a scrub back to 0 is exact
            Vector3 d = focusW - src; float len = Mathf.Max(0.01f, d.magnitude);
            tr.SetPositionAndRotation(src, Quaternion.LookRotation(d / len, Vector3.up));
            tr.localScale = new Vector3(1f, 1f, len);
            float a = 0.3f * i;
            Set(i < ribbonRenderers.Length ? ribbonRenderers[i] : null, head != null ? head.colour : beamColour, W(f, a, a + 0.7f), Mathf.Clamp01((f - a) / 2.2f));
        }
        if (focusGlow)
        {
            float g = W(f, 1.5f, 4f);
            focusGlow.GetPropertyBlock(block); block.SetColor(IdColor, beamColour); block.SetFloat(IdGlow, g); focusGlow.SetPropertyBlock(block);
            focusGlow.forceRenderingOff = g <= 0.001f;
        }
        Set(skyBeam, beamColour, W(f, 3.5f, 4.6f), Mathf.Clamp01((f - 3.5f) / 3.5f));
        if (crownTransform)
        {
            float r = Mathf.Lerp(3f, crownRadius, W(f, 6.5f, 10.5f));
            crownTransform.localScale = new Vector3(r, 1f, r);
        }
        Set(crown, beamColour, W(f, 6.5f, 8.2f), 1f);
    }

    void Set(Renderer r, Color colour, float alpha, float grow)
    {
        if (!r) return;
        r.GetPropertyBlock(block);
        block.SetColor(IdColor, colour); block.SetFloat(IdAlpha, alpha); block.SetFloat(IdGrow, grow); block.SetFloat(IdPhase, clock);
        r.SetPropertyBlock(block);
        r.forceRenderingOff = alpha <= 0.001f;
    }
}
