using UnityEngine;

/// <summary>
/// P6 THE AWAKENING. Replaces the N4 experiment (TempleAwakening, archived disabled) as the temple's awakening driver.
///
/// One normalised timeline t (0..1 over <see cref="duration"/> seconds, default 36). <see cref="SetT"/> / <see cref="SetState"/>
/// are PURE: every transform, glow, collider flag, particle and the P4 portal are computed from (t, idleSeconds) only,
/// so a reverse run lands exactly on the dormant state, a late joiner can jump anywhere and a video render is deterministic.
/// Nothing is created or destroyed at runtime. The only state that needs network sync later is <see cref="Awakened"/>.
///
/// Trigger: OrbAltar.OnAllFilled -> Awaken() (plays forward 1x). OrbAltar.OnNoLongerFilled -> Sleep() (plays back at 2x).
/// In edit mode the altar only drives it while an editor preview is running (context menu / Tools menu).
///
/// Dormant (t=0): ordinary stone temple, the original portal's magic parts hidden, a stone wall with ONE small open door
/// (P6 facade) in the doorway and a walkable interior room behind it; DoorWall collider off.
/// Active (t=1): towers, spikes, floating heads and the ring of I-pillars up, runes lit, facade parted into the pillars,
/// interior hidden, DoorWall collider on, P4 portal (PortalFX) fully active.
/// Original objects are only hidden with forceRenderingOff / Light.enabled / Collider.enabled and are restored on disable
/// and before every scene save, so the saved scene is untouched and removing this component restores the old look.
/// </summary>
[ExecuteAlways]
public sealed class TempleAwakeningP6 : MonoBehaviour
{
    public enum Kind { Slab, Rise, RingPillar, Head, Glow, Visible }
    public enum GlowProp { Glow, RuneGlow, Reveal, Alpha }

    [System.Serializable]
    public class Part
    {
        public string name;
        public Kind kind;
        public Transform tr;
        [Tooltip("Stone renderers that get _TexOffset (StoneMoving) and are hidden while sunk / after hideAt")]
        public Renderer[] renderers = new Renderer[0];
        public Collider[] colliders = new Collider[0];
        [Tooltip("Positions in the controller's local space (= temple local). Meaning depends on kind.")]
        public Vector3 p0, p1, p2;
        public Quaternion r0 = Quaternion.identity, r1 = Quaternion.identity;
        [Tooltip("Seconds. Meaning depends on kind (start, length, ...).")]
        public float a, b, c, d;
        [Tooltip("Second renderer (eyes / glyph strip / glow card) with its own window [ga, ga+gb]")]
        public Renderer glow;
        public GlowProp prop;
        public float glowMax = 1f, ga, gb;
        public Light light;
        public float lightMax;
        public Color lightFrom = Color.white, lightTo = Color.white;
    }

    [Header("Timeline")]
    [Min(5f)] public float duration = 36f;
    [Min(0.1f)] public float reverseSpeed = 2f;
    [Tooltip("Play: if the altar is already full when the scene starts, play the awakening from the start.")]
    public bool playOnStartIfFilled = true;
    [SerializeField] bool awakened;
    [SerializeField, Range(0f, 1f)] float t;

    [Header("Links")]
    public OrbAltar altar;
    public RuneSquareSet runeSquares;
    public Vector2 runeSquareWindow = new Vector2(8.5f, 15f);
    public PortalFX portal;
    public float portalStart = 25f, portalLength = 10f;

    [Header("Ring of floating pillars")]
    public Vector3 ringCentre = new Vector3(0f, 112f, 31f);
    public float ringRadius = 25f;
    public float ringSpin = 5f;                      // deg/s at full speed (also the idle speed)
    public Vector2 ringSpinRamp = new Vector2(22f, 30f);

    [Header("Heads")]
    public float bobAmplitude = 0.3f, bobHz = 0.15f;

    [Header("P6b stone look")]
    [Tooltip("Seconds: the global _P6Awake (cyan rim on the Reliquary/Hub/StoneAwaken parts) ramps 0..1 over this window")]
    public Vector2 awakeRimWindow = new Vector2(14f, 24f);

    [Header("Parts (filled by the P6 builder)")]
    public Part[] parts = new Part[0];
    public TempleHeadStates headStates;
    public TempleUpperAccess upperAccess;
    [Tooltip("V6: finale (all six heads lit -> ribbons, sky beam, crown). Stepped and evaluated from here.")]
    public TempleFinale finale;
    public TempleTransitionV7 transitionV7;
    public Renderer[] transitionHood = new Renderer[0];
    public Collider[] transitionHoodColliders = new Collider[0];
    [Tooltip("A4: the P6 facade/interior parts taken out of 'parts' by the temple front rebuild (Tools/Reliquary/Temple/A4 Restore puts them back)")]
    public Part[] archivedPartsA4 = new Part[0];

    [Header("Original portal (hidden / switched by state, restored on disable and before saving)")]
    public Renderer[] originalsAlwaysHidden = new Renderer[0];
    public Light[] originalLightsOff = new Light[0];
    public Renderer[] originalStone = new Renderer[0];
    public float originalStoneHideAt = 28f;
    public Collider doorWall;
    public float doorWallOnAt = 25f;

    [Header("Particles (one system, capped, positions are a pure function of time)")]
    public ParticleSystem particles;
    public Vector4[] dustSources = new Vector4[0];   // xyz = local point, w = start second (4 s puff)
    public Vector2 moteWindow = new Vector2(25f, 32f);

    [Header("A2 platform energy (veins + border glyphs, pure function of the P6 seconds)")]
    public PlatformEnergyA2 platformEnergy;

    [Header("A3: travelling temple-wall energy + spinning centre circle (same clock)")]
    public PlatformEnergyA2 templeEnergy;
    public PlatformCircleA3 platformCircle;

    // ---- runtime ----
    float idle;
    bool originalsCaptured;
    bool[] savedForceOff, savedStoneForceOff, savedLight; bool savedDoorWall;
    ParticleSystem.Particle[] buffer;
    MaterialPropertyBlock mpb;
#if UNITY_EDITOR
    bool editorPreview; double lastEditor;
#endif
    const int MaxParticles = 128;

    static readonly int IdGlow = Shader.PropertyToID("_Glow"), IdRuneGlow = Shader.PropertyToID("_RuneGlow"),
        IdReveal = Shader.PropertyToID("_Reveal"), IdAlpha = Shader.PropertyToID("_Alpha"),
        IdTexOffset = Shader.PropertyToID("_TexOffset"), IdPhase = Shader.PropertyToID("_Phase"),
        IdP6Awake = Shader.PropertyToID("_P6Awake");

    public bool Awakened => awakened;
    public float T => t;
    public float Seconds => t * duration;
    public float IdleSeconds => idle;

    // ------------------------------------------------------------------ lifecycle
    void OnEnable()
    {
        if (altar) { altar.OnAllFilled.AddListener(Awaken); altar.OnNoLongerFilled.AddListener(Sleep); }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update += EditorTick;
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaving += BeforeSave;
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaved += AfterSave;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
#endif
        if (Application.isPlaying)
        {
            t = 0f; idle = 0f;
            awakened = playOnStartIfFilled && altar && altar.AllFilled;
        }
        Apply();
    }

    void OnDisable()
    {
        if (altar) { altar.OnAllFilled.RemoveListener(Awaken); altar.OnNoLongerFilled.RemoveListener(Sleep); }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= EditorTick;
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaving -= BeforeSave;
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaved -= AfterSave;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= BeforeReload;
        editorPreview = false;
#endif
        // back to the authored dormant pose, then give the originals back untouched
        if (!Application.isPlaying) { t = 0f; idle = 0f; awakened = false; }
        Evaluate(0f, 0f);
        RestoreOriginals();
    }

#if UNITY_EDITOR
    float savedT, savedIdle; bool savedAwake;
    // the scene is always saved dormant (t = 0) with the originals as they were authored
    void BeforeSave(UnityEngine.SceneManagement.Scene s, string path)
    {
        if (Application.isPlaying) return;
        savedT = t; savedIdle = idle; savedAwake = awakened;
        t = 0f; idle = 0f; awakened = false;
        Evaluate(0f, 0f); RestoreOriginals();
    }
    void AfterSave(UnityEngine.SceneManagement.Scene s)
    {
        if (Application.isPlaying || !this) return;
        t = savedT; idle = savedIdle; awakened = savedAwake; Apply();
    }
    void BeforeReload() { if (!Application.isPlaying) { editorPreview = false; t = 0f; idle = 0f; awakened = false; Evaluate(0f, 0f); RestoreOriginals(); } }
    void EditorTick()
    {
        if (Application.isPlaying || !editorPreview) return;
        double now = UnityEditor.EditorApplication.timeSinceStartup;
        float dt = Mathf.Min(0.1f, (float)(now - lastEditor)); lastEditor = now;
        Step(dt);
        UnityEditor.SceneView.RepaintAll();
    }
    void StartPreview() { editorPreview = true; lastEditor = UnityEditor.EditorApplication.timeSinceStartup; }

    [ContextMenu("P6 Preview/Dormant (t=0)")] public void PreviewDormant() { editorPreview = false; awakened = false; SetT(0f); }
    [ContextMenu("P6 Preview/Play awakening")] public void PreviewAwaken() { awakened = true; StartPreview(); }
    [ContextMenu("P6 Preview/Reverse (2x)")] public void PreviewReverse() { awakened = false; StartPreview(); }
    [ContextMenu("P6 Preview/Jump to awakened (t=1)")] public void PreviewAwake() { editorPreview = false; awakened = true; SetT(1f); }
    [ContextMenu("P6 Preview/Stop preview, back to dormant")] public void PreviewReset() { editorPreview = false; awakened = false; idle = 0f; SetT(0f); }
#endif

    void Update() { if (Application.isPlaying) Step(Time.deltaTime); }

    // ------------------------------------------------------------------ public API
    /// <summary>Start (or continue) the forward run. Altar OnAllFilled.</summary>
    public void Awaken()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying) { if (!editorPreview) return; }
#endif
        awakened = true;
    }

    /// <summary>Play back to dormant at reverseSpeed. Altar OnNoLongerFilled.</summary>
    public void Sleep()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying) { if (!editorPreview) return; }
#endif
        awakened = false;
    }

    /// <summary>Network / late joiner: set the bool and snap to its end state.</summary>
    public void JumpTo(bool isAwake) { awakened = isAwake; idle = 0f; SetT(isAwake ? 1f : 0f); }

    /// <summary>Set the bool (the server-owned state) and let the timeline run there.</summary>
    public void SetAwakened(bool isAwake) { awakened = isAwake; }

    /// <summary>Advance the run by dt seconds (forward 1x when awakened, back at reverseSpeed when not).</summary>
    public void Step(float dt)
    {
        if (headStates) headStates.Advance(dt);
        if (finale) finale.Step(dt);
        if (!awakened && t <= 0f && idle <= 0f && restingApplied) return; // dormant and already applied: nothing to do
        float s = t * duration;
        if (awakened)
        {
            if (s >= duration) idle += dt;
            s = Mathf.Min(duration, s + dt);
        }
        else
        {
            if (s > 0f) idle += dt;        // idle motion keeps running while it winds down (continuous, vanishes at t=0)
            s = Mathf.Max(0f, s - dt * reverseSpeed);
            if (s <= 0f) idle = 0f;
        }
        t = s / duration;
        Apply();
    }

    /// <summary>Pure: everything from t (idle clock unchanged).</summary>
    public void SetT(float value) { t = Mathf.Clamp01(value); Apply(); }

    /// <summary>Pure and fully deterministic: t and the idle clock (seconds after/around the end).</summary>
    public void SetState(float value, float idleSeconds) { t = Mathf.Clamp01(value); idle = Mathf.Max(0f, idleSeconds); Apply(); }

    bool restingApplied;
    void Apply() { Evaluate(t * duration, idle); restingApplied = t <= 0f && idle <= 0f; }

    // ------------------------------------------------------------------ evaluation (pure)
    static float W(float s, float a, float b) { return b <= a ? (s >= a ? 1f : 0f) : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((s - a) / (b - a))); }
    static Vector3 L(Vector3 a, Vector3 b, float e) { return e <= 0f ? a : (e >= 1f ? b : Vector3.LerpUnclamped(a, b, e)); }
    static Quaternion Q(Quaternion a, Quaternion b, float e) { return e <= 0f ? a : (e >= 1f ? b : Quaternion.Slerp(a, b, e)); }

    /// <summary>Integral over time of a speed that eases in with smoothstep over [a,b] (units: seconds at full speed).</summary>
    static float EaseIntegral(float s, float a, float b)
    {
        if (s <= a) return 0f;
        float w = b - a;
        if (s >= b) return w * 0.5f + (s - b);
        float x = (s - a) / w;
        return w * (x * x * x - 0.5f * x * x * x * x);
    }

    public float RingAngle(float s, float idleSeconds) { return ringSpin * (EaseIntegral(s, ringSpinRamp.x, ringSpinRamp.y) + idleSeconds); }

    /// <summary>P4 spin clock: integral of PortalFX.SpinFactor over the portal's activation ramp (fixed 48-step midpoint sum).</summary>
    float PortalSpin(float s)
    {
        float s1 = Mathf.Min(s, portalStart + portalLength);
        if (s1 <= portalStart) return 0f;
        const int N = 48; float h = (s1 - portalStart) / N, sum = 0f;
        for (int i = 0; i < N; i++) { float m = portalStart + (i + 0.5f) * h; sum += PortalFX.SpinFactor((m - portalStart) / portalLength); }
        return sum * h + Mathf.Max(0f, s - (portalStart + portalLength));
    }

    void Evaluate(float s, float idleSeconds)
    {
        if (mpb == null) mpb = new MaterialPropertyBlock();
        CaptureOriginals();
        Transform root = transform;

        for (int i = 0; i < parts.Length; i++)
        {
            var p = parts[i];
            if (p == null) continue;
            Vector3 pos = p.p0; Quaternion rot = p.r0; bool visible = true; float glowE = W(s, p.ga, p.ga + p.gb);
            switch (p.kind)
            {
                case Kind.Slab:
                {
                    // pull back out of the wall plane (p2), then slide sideways behind the pillar (p1); hidden from c
                    float e = W(s, p.a + 0.5f, p.a + p.b);
                    pos = L(p.p0, p.p1, e) + p.p2 * W(s, p.a, p.a + 0.6f);
                    visible = s < p.c;
                    break;
                }
                case Kind.Rise:
                {
                    float e = W(s, p.a, p.a + p.b);
                    pos = L(p.p0, p.p1, e) + p.p2 * W(s, p.c, p.c + p.d);
                    rot = Q(p.r0, p.r1, e);
                    // p2 = optional second move (e.g. sink back); once it is done the part is hidden again
                    visible = s > p.a && (p.p2 == Vector3.zero || s < p.c + p.d);
                    break;
                }
                case Kind.RingPillar:
                {
                    float e1 = W(s, p.a, p.a + p.b);
                    Vector3 stand = L(p.p0, p.p1, e1);
                    float e2 = W(s, p.c, p.c + p.d);
                    if (e2 > 0f)
                    {
                        // spiral from the standing spot into the ring slot; polar interpolation around the ring axis
                        Vector3 rel = stand - ringCentre;
                        float r0 = new Vector2(rel.x, rel.z).magnitude, th0 = Mathf.Atan2(rel.x, rel.z) * Mathf.Rad2Deg;
                        float th1 = p.p2.x + RingAngle(s, idleSeconds);
                        float th = th0 + Mathf.DeltaAngle(th0, th1) * e2 + 40f * e2 * (1f - e2);
                        float r = Mathf.Lerp(r0, ringRadius, e2);
                        float y = Mathf.Lerp(stand.y, ringCentre.y + p.p2.y, e2) + 6f * Mathf.Sin(Mathf.PI * e2) * (1f - e2);
                        float rad = th * Mathf.Deg2Rad;
                        Vector3 ringPos = new Vector3(ringCentre.x + Mathf.Sin(rad) * r, y, ringCentre.z + Mathf.Cos(rad) * r);
                        pos = ringPos;
                        rot = Q(p.r0, Quaternion.Euler(0f, th, 0f), e2);
                    }
                    else pos = stand;
                    visible = s > p.a;
                    break;
                }
                case Kind.Head:
                {
                    float e1 = W(s, p.a, p.a + 2.4f);
                    float e2 = W(s, p.a + 1.8f, p.a + p.b);
                    float bob = bobAmplitude * Mathf.Sin(2f * Mathf.PI * bobHz * (s + idleSeconds) + p.c) * e2;
                    pos = L(L(p.p0, p.p1, e1), p.p2, e2) + Vector3.up * bob;
                    rot = Q(p.r0, p.r1, e2);
                    visible = s > p.a;
                    break;
                }
                case Kind.Glow:
                    glowE = W(s, p.a, p.a + p.b);
                    break;
                case Kind.Visible:
                    visible = s < p.a;
                    break;
            }

            if (p.tr && p.kind != Kind.Glow && p.kind != Kind.Visible)
            {
                Vector3 world = root.TransformPoint(pos);
                p.tr.SetPositionAndRotation(world, root.rotation * rot);
                Vector3 off = world - root.TransformPoint(p.p0);
                foreach (var r in p.renderers) if (r)
                {
                    bool followsTexture=false; foreach(var material in r.sharedMaterials) if(material && material.HasProperty(IdTexOffset)) followsTexture=true;
                    if(followsTexture) { r.GetPropertyBlock(mpb); mpb.SetVector(IdTexOffset, off); r.SetPropertyBlock(mpb); }
                }
            }
            foreach (var r in p.renderers) if (r) r.forceRenderingOff = !visible;
            foreach (var c in p.colliders) if (c) c.enabled = visible;
            if (p.glow)
            {
                p.glow.forceRenderingOff = !visible;
                p.glow.GetPropertyBlock(mpb);
                float g = glowE * p.glowMax;
                switch (p.prop)
                {
                    case GlowProp.Glow: mpb.SetFloat(IdGlow, g); break;
                    case GlowProp.RuneGlow: mpb.SetFloat(IdRuneGlow, g); break;
                    case GlowProp.Reveal: mpb.SetFloat(IdReveal, Mathf.Lerp(-0.15f, 1.2f, glowE)); mpb.SetFloat(IdGlow, p.glowMax); break;
                    case GlowProp.Alpha: mpb.SetFloat(IdAlpha, g); mpb.SetFloat(IdPhase, s + idleSeconds); break;
                }
                p.glow.SetPropertyBlock(mpb);
            }
            if (p.light)
            {
                // a: off time (Visible kind) ; colour shift over the glow window
                float li = p.kind == Kind.Visible ? p.lightMax * (1f - W(s, p.a - 1.5f, p.a)) : p.lightMax * glowE;
                p.light.intensity = li;
                p.light.color = Color.Lerp(p.lightFrom, p.lightTo, glowE);
                p.light.enabled = li > 0.001f;
            }
        }

        Shader.SetGlobalFloat(IdP6Awake, W(s, awakeRimWindow.x, awakeRimWindow.y));

        if (platformEnergy) platformEnergy.Evaluate(s, idleSeconds);   // A2: platform veins/border glow arrive on the same clock

        if (templeEnergy) templeEnergy.Evaluate(s, idleSeconds);       // A3: wall energy travels from the forecourt vein
        if (platformCircle) platformCircle.Evaluate(s, idleSeconds);   // A3: centre circle turns, eases out, stops

        if (runeSquares && runeSquares.HasArrival) runeSquares.SetSeconds(s);   // A3: each square turns when the energy reaches it
        else if (runeSquares) runeSquares.SetT(Mathf.Clamp01((s - runeSquareWindow.x) / Mathf.Max(0.01f, runeSquareWindow.y - runeSquareWindow.x)));

        if (portal)
        {
            float act = Mathf.Clamp01((s - portalStart) / portalLength);
            float spin = act > 0f ? PortalSpin(s) + idleSeconds : 0f;
            float fx = act > 0f ? Mathf.Max(0f, s - portalStart) + idleSeconds : 0f;
            portal.SetState(act, spin, fx);
        }

        // originals
        foreach (var r in originalsAlwaysHidden) if (r) r.forceRenderingOff = true;
        foreach (var l in originalLightsOff) if (l) l.enabled = false;
        foreach (var r in originalStone) if (r) r.forceRenderingOff = s >= originalStoneHideAt;
        if (doorWall) doorWall.enabled = s >= doorWallOnAt;
        if (headStates) headStates.Evaluate(s);
        foreach (var hood in transitionHood) if (hood) hood.forceRenderingOff = s >= portalStart + portalLength;
        foreach (var hood in transitionHoodColliders) if (hood) hood.enabled = s < portalStart + portalLength;
        if (upperAccess) upperAccess.Evaluate();
        if (transitionV7) transitionV7.Apply(s);
        if (finale) finale.Evaluate();   // after the heads are placed: the ribbons start at their runes

        EvaluateParticles(s, idleSeconds);
    }

    void EvaluateParticles(float s, float idleSeconds)
    {
        if (!particles) return;
        if (buffer == null || buffer.Length != MaxParticles) buffer = new ParticleSystem.Particle[MaxParticles];
        Transform root = transform;
        int n = 0;
        // dust puffs: 4 per source, 4 s each, soft rise
        for (int k = 0; k < dustSources.Length && n < 64; k++)
        {
            Vector4 src = dustSources[k];
            float local = (s - src.w) / 4f;
            for (int j = 0; j < 4 && n < 64; j++, n++)
            {
                float seed = Hash(k * 7 + j);
                float ang = seed * 6.2832f, rad = 0.8f + 1.6f * Hash(k * 13 + j + 5);
                float a = local > 0f && local < 1f ? Mathf.Sin(local * Mathf.PI) : 0f;
                Vector3 lp = (Vector3)src + new Vector3(Mathf.Cos(ang) * rad * (0.6f + 0.6f * local), 0.4f + 2.2f * local * (0.6f + seed), Mathf.Sin(ang) * rad * (0.6f + 0.6f * local));
                Set(n, root.TransformPoint(lp), 1.1f + 1.4f * local, new Color(0.72f, 0.66f, 0.52f, 0.28f * a));
            }
        }
        // magic motes: slow spiral around the portal / up to the ring, each fades at both ends of its cycle (no pops)
        float on = W(s, moteWindow.x, moteWindow.y);
        float clock = s + idleSeconds;
        for (int m = 0; n < MaxParticles; m++, n++)
        {
            float h1 = Hash(1000 + m), h2 = Hash(2000 + m), h3 = Hash(3000 + m);
            float cyc = Frac(h1 + clock * (0.012f + 0.01f * h2));
            float ang = h2 * 6.2832f + clock * 0.05f * (h3 > 0.5f ? 1f : -1f);
            float rad = Mathf.Lerp(3f, ringRadius * 0.9f, h3) * Mathf.Lerp(0.35f, 1f, cyc);
            Vector3 c = Vector3.Lerp(new Vector3(-0.1f, 68f, 2f), ringCentre, cyc);
            Vector3 lp = c + new Vector3(Mathf.Sin(ang) * rad, 0f, Mathf.Cos(ang) * rad * 0.6f);
            Set(n, root.TransformPoint(lp), 0.35f + 0.3f * h1, new Color(0.45f, 1f, 0.95f, 0.55f * on * Mathf.Sin(cyc * Mathf.PI)));
        }
        particles.SetParticles(buffer, MaxParticles);
    }

    void Set(int i, Vector3 world, float size, Color col)
    {
        buffer[i].position = world; buffer[i].startSize = size; buffer[i].startColor = col;
        buffer[i].startLifetime = 100000f; buffer[i].remainingLifetime = 100000f; buffer[i].velocity = Vector3.zero;
        buffer[i].rotation = 0f;
    }

    static float Frac(float x) { return x - Mathf.Floor(x); }
    static float Hash(int i) { uint h = (uint)i * 2654435761u; h ^= h >> 16; h *= 2246822519u; h ^= h >> 13; return (h & 0xFFFFFF) / 16777216f; }

    // ------------------------------------------------------------------ originals
    void CaptureOriginals()
    {
        if (originalsCaptured) return;
        savedForceOff = new bool[originalsAlwaysHidden.Length];
        for (int i = 0; i < originalsAlwaysHidden.Length; i++) if (originalsAlwaysHidden[i]) savedForceOff[i] = originalsAlwaysHidden[i].forceRenderingOff;
        savedStoneForceOff = new bool[originalStone.Length];
        for (int i = 0; i < originalStone.Length; i++) if (originalStone[i]) savedStoneForceOff[i] = originalStone[i].forceRenderingOff;
        savedLight = new bool[originalLightsOff.Length];
        for (int i = 0; i < originalLightsOff.Length; i++) if (originalLightsOff[i]) savedLight[i] = originalLightsOff[i].enabled;
        savedDoorWall = doorWall ? doorWall.enabled : true;
        originalsCaptured = true;
    }

    void RestoreOriginals()
    {
        if (!originalsCaptured) return;
        for (int i = 0; i < originalsAlwaysHidden.Length && i < savedForceOff.Length; i++) if (originalsAlwaysHidden[i]) originalsAlwaysHidden[i].forceRenderingOff = savedForceOff[i];
        for (int i = 0; i < originalStone.Length && i < savedStoneForceOff.Length; i++) if (originalStone[i]) originalStone[i].forceRenderingOff = savedStoneForceOff[i];
        for (int i = 0; i < originalLightsOff.Length && i < savedLight.Length; i++) if (originalLightsOff[i]) originalLightsOff[i].enabled = savedLight[i];
        if (doorWall) doorWall.enabled = savedDoorWall;
        originalsCaptured = false;
    }
}
