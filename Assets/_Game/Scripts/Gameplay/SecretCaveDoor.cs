using PurrNet;
using UnityEngine;

/// <summary>
/// The rune door at the back of the island's secret cave. Sealed until all six dungeon levels are completed
/// (<see cref="LevelFlow.IsCompleted"/> 0..5, which also lights the six temple heads through TempleHeadLevelHook).
///
/// Locked: E shows "Sealed. Six heads must awaken." on the pressing player's screen, nothing moves.
/// Unlocked: E asks the server (ServerRpc, requireOwnership: false; nobody owns a scene door). The server checks the
/// six levels itself and flips the SyncVar; every machine then plays the configured opening from the change callback:
/// the runes and emerald inlays fade up (no pulsing), then the two stone leaves slide apart into the wall pockets
/// with dust drifting out. The door stays open. A late joiner snaps straight to open.
/// No network running (plain editor test): it opens locally.
/// Progress is session-only, like LevelFlow: after a restart the door is sealed again.
/// Full-size six-section variant built by SecretCaveEpic uses an 8.2s staggered opening.
/// </summary>
public class SecretCaveDoor : NetworkBehaviour, IInteractable
{
    public const string SealedMessage = "Sealed. Six heads must awaken.";

    [SerializeField] private Transform leafLeft;
    [SerializeField] private Transform leafRight;
    [Tooltip("How far each leaf slides sideways (local X of this object) when fully open.")]
    [SerializeField] private float slideDistance = 1.45f;
    [Tooltip("Rune renderers whose _Glow fades 0 -> 1 (Reliquary/RuneAtlasGlow).")]
    [SerializeField] private Renderer[] runeRenderers = new Renderer[0];
    [Tooltip("Emerald inlay renderers whose emission fades from dim to full.")]
    [SerializeField] private Renderer[] inlayRenderers = new Renderer[0];
    [SerializeField] private Color inlayEmission = new Color(0.10f, 1.10f, 0.45f);
    [SerializeField, Range(0f, 1f)] private float inlayDormant = 0.12f;
    [SerializeField] private Light[] glowLights = new Light[0];
    [SerializeField] private float glowLightIntensity = 2.2f;
    [SerializeField] private ParticleSystem dust;
    [SerializeField] private float dustRate = 26f;
    [Tooltip("Interaction point in this object's local space (tunnel side of the door).")]
    [SerializeField] private Vector3 interactLocalPoint = new Vector3(0f, 1.2f, -0.9f);
    [SerializeField] private float interactRange = 3f;
    [SerializeField] private float messageSeconds = 3.5f;

    [Header("Timeline (seconds)")]
    [SerializeField] private float glowSeconds = 1.6f;
    [SerializeField] private float slideStart = 1.0f;
    [SerializeField] private float slideSeconds = 2.6f;

    [Header("Optional full-size stone sections")]
    [SerializeField] private Transform[] stoneSections = new Transform[0];
    [SerializeField] private Vector3[] sectionClosed = new Vector3[0];
    [SerializeField] private Vector3[] sectionTravel = new Vector3[0];

    [SerializeField] private SyncVar<bool> opened = new SyncVar<bool>(false);

    [SerializeField, HideInInspector] private Vector3 leftClosed, rightClosed; // set by Configure (edit mode has no Awake)

    bool localOpen;          // what this machine shows (follows the SyncVar; the only state offline)
    float t = -1f;           // seconds into the opening, -1 = closed and idle
    float messageUntil = -1f;
    MaterialPropertyBlock mpb;
    static readonly int GlowId = Shader.PropertyToID("_Glow");
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    float TotalSeconds => Mathf.Max(glowSeconds, slideStart + slideSeconds);
    public bool IsOpen => localOpen;
    /// <summary>0 closed .. 1 fully open (end of the timeline).</summary>
    public float OpenProgress => localOpen ? (t < 0f ? 1f : Mathf.Clamp01(t / TotalSeconds)) : 0f;
    public static bool AllHeadsAwake
    {
        get { for (int i = 0; i < LevelFlow.LevelCount; i++) if (!LevelFlow.IsCompleted(i)) return false; return true; }
    }

    public string Prompt => AllHeadsAwake ? "E - Open the rune door" : "E - Examine the sealed door";
    public Vector3 InteractPoint => transform.TransformPoint(interactLocalPoint);
    public float InteractRange => localOpen ? -1f : interactRange;
    public bool MessageShowing => messageUntil > Time.unscaledTime;

    void Awake()
    {
        opened.onChanged += OnOpenedChanged;
        Snap(opened.value);
    }

    void OnEnable() { DoorInteractor.Register(this); }
    void OnDisable() { DoorInteractor.Unregister(this); }

    protected override void OnDestroy()
    {
        opened.onChanged -= OnOpenedChanged;
        base.OnDestroy();
    }

    protected override void OnSpawned()
    {
        base.OnSpawned();
        Snap(opened.value);
    }

    public void Interact()
    {
        if (localOpen) return;
        if (!AllHeadsAwake) { messageUntil = Time.unscaledTime + messageSeconds; return; }
        if (isSpawned) OpenServerRpc();
        else BeginOpen();
    }

    [ServerRpc(requireOwnership: false)]
    private void OpenServerRpc()
    {
        if (opened.value || !AllHeadsAwake) return; // the server's own LevelFlow decides
        opened.value = true;
    }

    void OnOpenedChanged(bool value)
    {
        if (value && !localOpen) BeginOpen();
        else if (!value) Snap(false);
    }

    void BeginOpen()
    {
        localOpen = true;
        t = 0f;
        Apply(0f);
    }

    /// <summary>Jump to closed or fully open with no animation (spawn, late join, editor build).</summary>
    public void Snap(bool open)
    {
        localOpen = open;
        t = -1f;
        if (dust) { var em = dust.emission; em.rateOverTime = 0f; }
        Apply(open ? TotalSeconds : 0f);
    }

    /// <summary>Editor/test hook: show the opening at a given second (0..~3.6) without running Update.</summary>
    public void SampleAt(float seconds) { Apply(Mathf.Max(0f, seconds)); }

    void Update()
    {
        if (t < 0f) return;
        t += Time.deltaTime;
        Apply(t);
        if (dust)
        {
            var em = dust.emission;
            em.rateOverTime = (t > slideStart && t < slideStart + slideSeconds * 0.9f) ? dustRate : 0f;
        }
        if (t >= TotalSeconds) { t = -1f; Apply(TotalSeconds); }
    }

    void Apply(float seconds)
    {
        float glow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(seconds / Mathf.Max(0.01f, glowSeconds)));
        float slide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((seconds - slideStart) / Mathf.Max(0.01f, slideSeconds)));
        if (leafLeft) leafLeft.localPosition = leftClosed + Vector3.left * (slideDistance * slide);
        if (leafRight) leafRight.localPosition = rightClosed + Vector3.right * (slideDistance * slide);
        // Each row disengages slowly before withdrawing into the rock. Absolute sampling
        // keeps closed/open, editor previews and late-join snaps identical to live playback.
        for (int i = 0; i < stoneSections.Length; i++)
        {
            if (!stoneSections[i] || i >= sectionClosed.Length || i >= sectionTravel.Length) continue;
            float delay = (i % 3) * 0.38f;
            float move = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((seconds - slideStart - delay) / Mathf.Max(0.01f, slideSeconds - 0.76f)));
            stoneSections[i].localPosition = sectionClosed[i] + sectionTravel[i] * move;
        }

        if (mpb == null) mpb = new MaterialPropertyBlock();
        foreach (var r in runeRenderers)
        {
            if (!r) continue;
            r.GetPropertyBlock(mpb); mpb.SetFloat(GlowId, glow); r.SetPropertyBlock(mpb);
        }
        Color e = inlayEmission * Mathf.Lerp(inlayDormant, 1f, glow);
        foreach (var r in inlayRenderers)
        {
            if (!r) continue;
            r.GetPropertyBlock(mpb); mpb.SetColor(EmissionId, e); r.SetPropertyBlock(mpb);
        }
        foreach (var l in glowLights) if (l) l.intensity = glowLightIntensity * glow;
    }

    void OnGUI()
    {
        if (!MessageShowing) return;
        float left = messageUntil - Time.unscaledTime;
        float shown = messageSeconds - left;
        float a = Mathf.Clamp01(Mathf.Min(shown / 0.4f, left / 0.6f)); // slow fade in/out, never blinks
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(Screen.height * 0.034f), fontStyle = FontStyle.Bold };
        var r = new Rect(0f, Screen.height * 0.62f, Screen.width, Screen.height * 0.08f);
        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.6f * a);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), SealedMessage, style);
        GUI.color = new Color(0.72f, 1f, 0.82f, a);
        GUI.Label(r, SealedMessage, style);
        GUI.color = old;
    }

    /// <summary>Debug: complete all six levels the same way finishing them does (host-authoritative when networked).</summary>
    [ContextMenu("Debug: Force-complete all six levels")]
    public void DebugForceCompleteAll() { ForceCompleteAllLevels(); }

    public static void ForceCompleteAllLevels()
    {
        for (int i = 0; i < LevelFlow.LevelCount; i++)
        {
            if (LevelFlow.IsCompleted(i)) continue;
            if (LevelSession.Instance != null) LevelSession.Instance.RequestComplete(i);
            else LevelFlow.MarkCompleted(i);
        }
    }

    /// <summary>Used by the editor builder.</summary>
    public void Configure(Transform left, Transform right, float slide, Renderer[] runes, Renderer[] inlays, Light[] lights,
        ParticleSystem dustSystem, Vector3 localInteractPoint)
    {
        leafLeft = left; leafRight = right; slideDistance = slide;
        leftClosed = left ? left.localPosition : Vector3.zero;
        rightClosed = right ? right.localPosition : Vector3.zero;
        runeRenderers = runes; inlayRenderers = inlays; glowLights = lights; dust = dustSystem;
        interactLocalPoint = localInteractPoint;
    }

    public void ConfigureStoneSections(Transform[] sections, Vector3[] travel)
    {
        if (sections == null || travel == null || sections.Length != travel.Length)
            throw new System.ArgumentException("Each stone section needs one travel vector.");
        stoneSections = sections; sectionTravel = travel; sectionClosed = new Vector3[sections.Length];
        for (int i = 0; i < sections.Length; i++) sectionClosed[i] = sections[i].localPosition;
    }
}
