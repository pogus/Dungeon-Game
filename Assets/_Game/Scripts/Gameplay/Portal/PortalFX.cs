using UnityEngine;

/// <summary>
/// P4 temple portal. Everything is a pure function of <see cref="Activation"/> (0..1) plus two slowly advancing clocks,
/// so a timeline (P6 awakening, a deterministic video render) can scrub it both ways:
///   0.00-0.30  stone frame rises from below the threshold (texture stays put: Reliquary/Hub/StoneMoving _TexOffset)
///   0.22-0.55  frame runes light one by one (columns bottom-up, header from the centre out); gems 0.30-0.45
///   0.35-0.75  energy core opens from the centre outward; light 0.35-0.90
///   0.50-0.80  the three rune rings draw on; their spin speed eases in over 0.55-1.00 (0 at the start, so start/stop is eased)
///   0.60-0.95  light shafts; 0.65-1.00 motes
/// At Activation 0 the visuals root is inactive: nothing renders, no light. No colliders are owned or touched here.
/// Drive it with <see cref="SetActivation"/> (and <see cref="Advance"/> for a fixed-step render), or <see cref="AnimateTo"/>.
/// </summary>
[ExecuteAlways]
public sealed class PortalFX : MonoBehaviour
{
    [Range(0f, 1f)] [SerializeField] float activation;
    [Tooltip("Advance the swirl/spin clocks from Update (play mode, and edit mode while previewing). Off = the caller uses Advance(dt).")]
    public bool autoTick = true;

    [Header("Parts (filled by the P4 builder)")]
    public GameObject visuals;
    public Transform frame;
    public Vector3 frameHiddenOffset = new Vector3(0f, -17f, 0f);
    public Renderer[] frameStone = new Renderer[0];
    public Renderer frameRunes, gems, core, shafts, motes;
    public Transform[] rings = new Transform[0];
    public Renderer[] ringRenderers = new Renderer[0];
    public float[] ringSpeeds = { 10f, -7f, 4f };   // deg/s at full activation
    public Light glowLight;
    public float lightMax = 3f;

    [Header("Original portal (hidden while active, restored at 0; never modified otherwise)")]
    public bool hideOriginalWhenActive = true;
    public Renderer[] hideWhenActive = new Renderer[0];
    public Light[] lightsHideWhenActive = new Light[0];

    float spinClock, fxClock;      // seconds; spinClock advances by dt * spin ease, fxClock by dt while visible
    float animTarget = -1f, animSpeed;
    bool originalsHidden;
    bool[] savedForceOff; bool[] savedLightOn;
    MaterialPropertyBlock mpb;
#if UNITY_EDITOR
    double lastEditorTime;
    bool editorPreview;
#endif

    static readonly int IdGlow = Shader.PropertyToID("_Glow"), IdReveal = Shader.PropertyToID("_Reveal"), IdAlpha = Shader.PropertyToID("_Alpha"),
        IdPhase = Shader.PropertyToID("_Phase"), IdIntensity = Shader.PropertyToID("_Intensity"), IdTexOffset = Shader.PropertyToID("_TexOffset");

    public float Activation => activation;
    public float SpinClock => spinClock;
    public float FxClock => fxClock;

    /// <summary>Set the state directly (timeline scrub). Clocks are not changed.</summary>
    public void SetActivation(float t) { activation = Mathf.Clamp01(t); animTarget = -1f; Apply(); }

    /// <summary>Set state and both clocks at once: fully deterministic frame for renders / late joiners.</summary>
    public void SetState(float t, float spinSeconds, float fxSeconds) { activation = Mathf.Clamp01(t); spinClock = spinSeconds; fxClock = fxSeconds; animTarget = -1f; Apply(); }

    /// <summary>Advance the clocks by dt seconds (spin scaled by the eased spin factor) and re-apply.</summary>
    public void Advance(float dt)
    {
        if (animTarget >= 0f)
        {
            activation = Mathf.MoveTowards(activation, animTarget, animSpeed * dt);
            if (Mathf.Approximately(activation, animTarget)) animTarget = -1f;
        }
        if (activation > 0f) { spinClock += dt * SpinFactor(activation); fxClock += dt; }
        Apply();
    }

    /// <summary>Linear activation ramp to target over seconds (every part eases inside its own window).</summary>
    public void AnimateTo(float target, float seconds)
    {
        animTarget = Mathf.Clamp01(target);
        animSpeed = Mathf.Abs(animTarget - activation) / Mathf.Max(0.01f, seconds);
#if UNITY_EDITOR
        if (!Application.isPlaying) BeginEditorPreview();
#endif
    }

    static float Win(float t, float a, float b) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - a) / (b - a))); }
    public static float SpinFactor(float t) { return Win(t, 0.55f, 1f); }

    void OnEnable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update += EditorTick;
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaving += BeforeSave;
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaved += AfterSave;
        lastEditorTime = UnityEditor.EditorApplication.timeSinceStartup;
#endif
        Apply();
    }

    void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= EditorTick;
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaving -= BeforeSave;
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaved -= AfterSave;
#endif
        RestoreOriginals();
    }

#if UNITY_EDITOR
    // the original light's enabled flag is serialized: never save it switched off by a preview
    void BeforeSave(UnityEngine.SceneManagement.Scene s, string path) { if (!Application.isPlaying) RestoreOriginals(); }
    void AfterSave(UnityEngine.SceneManagement.Scene s) { if (!Application.isPlaying && this) Apply(); }
#endif

    void OnValidate() { if (isActiveAndEnabled) Apply(); }

    void Update() { if (Application.isPlaying && autoTick) Advance(Time.deltaTime); }

#if UNITY_EDITOR
    void BeginEditorPreview() { editorPreview = true; lastEditorTime = UnityEditor.EditorApplication.timeSinceStartup; }
    void EditorTick()
    {
        if (Application.isPlaying || !editorPreview || !autoTick) return;
        double now = UnityEditor.EditorApplication.timeSinceStartup;
        float dt = Mathf.Min(0.1f, (float)(now - lastEditorTime)); lastEditorTime = now;
        Advance(dt);
        UnityEditor.SceneView.RepaintAll();
    }

    [ContextMenu("Preview/Activation 0 (dormant, invisible)")] void P0() { editorPreview = false; SetState(0f, 0f, 0f); }
    [ContextMenu("Preview/Activation 0.5")] void P05() { SetActivation(0.5f); }
    [ContextMenu("Preview/Activation 1")] void P1() { SetActivation(1f); }
    [ContextMenu("Preview/Animate up (8 s)")] void PUp() { AnimateTo(1f, 8f); }
    [ContextMenu("Preview/Animate down (4 s)")] void PDown() { AnimateTo(0f, 4f); }
    [ContextMenu("Preview/Idle spin on-off")] void PIdle() { editorPreview = !editorPreview; lastEditorTime = UnityEditor.EditorApplication.timeSinceStartup; }
#endif

    void Apply()
    {
        if (mpb == null) mpb = new MaterialPropertyBlock();
        float t = activation;
        bool on = t > 0.0005f;
        if (visuals && visuals.activeSelf != on) visuals.SetActive(on);
        if (hideOriginalWhenActive && on) HideOriginals(); else RestoreOriginals();
        if (!on)
        {
            // keep the (hidden) rings on the clock too, so a scrub back to 0 lands on the exact same transforms (P6 reverse test)
            for (int i = 0; i < rings.Length; i++)
                if (rings[i]) rings[i].localRotation = Quaternion.Euler(0f, 0f, (i < ringSpeeds.Length ? ringSpeeds[i] : 5f) * spinClock);
            if (frame) frame.localPosition = frameHiddenOffset;
            return;
        }

        // frame rise (eased, with the texture pinned to the stone)
        float rise = Win(t, 0f, 0.30f);
        if (frame)
        {
            Vector3 off = frameHiddenOffset * (1f - rise);
            frame.localPosition = off;
            Vector3 worldOff = frame.parent ? frame.parent.TransformVector(off) : off;
            foreach (var r in frameStone) if (r) { r.GetPropertyBlock(mpb); mpb.SetVector(IdTexOffset, worldOff); r.SetPropertyBlock(mpb); }
        }
        if (frameRunes)
        {
            frameRunes.GetPropertyBlock(mpb);
            mpb.SetFloat(IdReveal, Mathf.Lerp(-0.15f, 1.15f, Win(t, 0.22f, 0.55f)));
            mpb.SetFloat(IdGlow, 0.25f + 0.75f * Win(t, 0.22f, 0.6f));
            frameRunes.SetPropertyBlock(mpb);
        }
        if (gems) { gems.GetPropertyBlock(mpb); mpb.SetFloat(IdGlow, Win(t, 0.30f, 0.45f)); mpb.SetFloat(IdReveal, 1.2f); gems.SetPropertyBlock(mpb); }

        if (core)
        {
            core.GetPropertyBlock(mpb);
            mpb.SetFloat(IdReveal, Win(t, 0.35f, 0.75f));
            mpb.SetFloat(IdIntensity, Win(t, 0.35f, 0.5f));
            mpb.SetFloat(IdPhase, fxClock);
            core.SetPropertyBlock(mpb);
        }

        float ringIn = Win(t, 0.50f, 0.80f);
        for (int i = 0; i < rings.Length; i++)
        {
            if (!rings[i]) continue;
            float speed = i < ringSpeeds.Length ? ringSpeeds[i] : 5f;
            rings[i].localRotation = Quaternion.Euler(0f, 0f, speed * spinClock);
            rings[i].localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, ringIn);
            var rr = i < ringRenderers.Length ? ringRenderers[i] : null;
            if (rr)
            {
                // stagger the rings: inner first
                float local = Win(t, 0.50f + 0.06f * i, 0.72f + 0.06f * i);
                rr.GetPropertyBlock(mpb);
                mpb.SetFloat(IdReveal, Mathf.Lerp(-0.15f, 1.15f, local));
                mpb.SetFloat(IdGlow, 1f);
                mpb.SetFloat(IdAlpha, 1f);
                rr.SetPropertyBlock(mpb);
            }
        }

        if (shafts) { shafts.GetPropertyBlock(mpb); mpb.SetFloat(IdAlpha, 0.6f * Win(t, 0.60f, 0.95f)); mpb.SetFloat(IdPhase, fxClock); shafts.SetPropertyBlock(mpb); }
        if (motes) { motes.GetPropertyBlock(mpb); mpb.SetFloat(IdAlpha, Win(t, 0.65f, 1f)); mpb.SetFloat(IdPhase, fxClock); motes.SetPropertyBlock(mpb); }
        if (glowLight) { float li = lightMax * Win(t, 0.35f, 0.9f); glowLight.intensity = li; glowLight.enabled = li > 0.001f; }
    }

    void HideOriginals()
    {
        if (originalsHidden) return;
        savedForceOff = new bool[hideWhenActive.Length];
        for (int i = 0; i < hideWhenActive.Length; i++) if (hideWhenActive[i]) { savedForceOff[i] = hideWhenActive[i].forceRenderingOff; hideWhenActive[i].forceRenderingOff = true; }
        savedLightOn = new bool[lightsHideWhenActive.Length];
        for (int i = 0; i < lightsHideWhenActive.Length; i++) if (lightsHideWhenActive[i]) { savedLightOn[i] = lightsHideWhenActive[i].enabled; lightsHideWhenActive[i].enabled = false; }
        originalsHidden = true;
    }

    void RestoreOriginals()
    {
        if (!originalsHidden) return;
        for (int i = 0; i < hideWhenActive.Length && i < savedForceOff.Length; i++) if (hideWhenActive[i]) hideWhenActive[i].forceRenderingOff = savedForceOff[i];
        for (int i = 0; i < lightsHideWhenActive.Length && i < savedLightOn.Length; i++) if (lightsHideWhenActive[i]) lightsHideWhenActive[i].enabled = savedLightOn[i];
        originalsHidden = false;
    }
}
