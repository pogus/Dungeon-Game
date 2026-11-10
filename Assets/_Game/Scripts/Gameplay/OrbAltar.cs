using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Local altar state. Replace this state boundary with PurrNet sync later.
/// A3: every pedestal has its own eased light. A renderer in <see cref="beams"/> or <see cref="pedestalGlows"/> (and a light in
/// <see cref="pedestalLights"/>) that sits under the socket of diamonds[i] follows pedestal i only: it fades in over
/// <see cref="pedestalFadeSeconds"/> when a crystal is placed there and out again when it is taken. Renderers that belong to no
/// socket, and <see cref="runes"/>, still follow the all-filled state (fadeSeconds). OnAllFilled / OnNoLongerFilled are unchanged;
/// <see cref="OnPedestalChanged"/> fires for every single change.
/// </summary>
[ExecuteAlways]
public sealed class OrbAltar : MonoBehaviour
{
    [System.Serializable] public class PedestalEvent : UnityEvent<int, bool> { }

    [SerializeField] private bool[] filled = new bool[3];
    public GameObject[] diamonds = new GameObject[3];
    public Renderer[] runes = new Renderer[0];
    public Renderer[] beams = new Renderer[0];
    [Tooltip("A3: soft glow shells on each pedestal (socket child = owned by that pedestal)")]
    public Renderer[] pedestalGlows = new Renderer[0];
    [Tooltip("A3: one small light per pedestal (socket child = owned by that pedestal)")]
    public Light[] pedestalLights = new Light[0];
    public float pedestalLightIntensity = 2.2f;
    [Range(1.5f, 3f)] public float fadeSeconds = 2.5f;
    [Range(0.5f, 3f)] public float pedestalFadeSeconds = 1.2f;
    public UnityEvent OnAllFilled = new UnityEvent();
    public UnityEvent OnNoLongerFilled = new UnityEvent();
    public PedestalEvent OnPedestalChanged = new PedestalEvent();
    /// <summary>Code hook for the same per-pedestal change (index, filled).</summary>
    public event System.Action<int, bool> PedestalChanged;
    public bool AllFilled => filled != null && filled.Length == 3 && filled[0] && filled[1] && filled[2];
    public bool IsFilled(int index) => filled != null && index >= 0 && index < filled.Length && filled[index];
    /// <summary>Eased 0..1 light of one pedestal (what is shown now).</summary>
    public float PedestalGlow(int index) => index >= 0 && index < 3 ? Mathf.SmoothStep(0f, 1f, pedestal[index]) : 0f;

    private float progress;
    private readonly float[] pedestal = new float[3];
    private double lastTime;
    private MaterialPropertyBlock properties;
    private static readonly int Glow = Shader.PropertyToID("_RuneGlow");
    private static readonly int AtlasGlow = Shader.PropertyToID("_Glow"); // Reliquary/RuneAtlasGlow glyphs (P1 platform)

    public void SetFilled(int index, bool value)
    {
        if (index < 0 || index >= 3) throw new System.ArgumentOutOfRangeException(nameof(index));
        if (filled == null || filled.Length != 3) filled = new bool[3];
        bool wasComplete = AllFilled;
        bool changed = filled[index] != value;
        filled[index] = value;
        ApplyDiamonds();
        if (changed) { OnPedestalChanged.Invoke(index, value); PedestalChanged?.Invoke(index, value); }
        if (!wasComplete && AllFilled) OnAllFilled.Invoke();
        if (wasComplete && !AllFilled) OnNoLongerFilled.Invoke();
#if UNITY_EDITOR
        if (!Application.isPlaying) { UnityEditor.EditorUtility.SetDirty(this); UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); }
#endif
    }

    [ContextMenu("Fill all")]
    public void FillAll() { for (int i = 0; i < 3; i++) SetFilled(i, true); }
    [ContextMenu("Empty all")]
    public void EmptyAll() { for (int i = 0; i < 3; i++) SetFilled(i, false); }

    private void OnEnable()
    {
        lastTime = Time.realtimeSinceStartupAsDouble;
        // start at the current state (no fade on load / domain reload)
        progress = AllFilled ? 1f : 0f;
        for (int i = 0; i < 3; i++) pedestal[i] = IsFilled(i) ? 1f : 0f;
        ApplyDiamonds(); ApplyGlow();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update += EditorTick;
#endif
    }
    private void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= EditorTick;
#endif
    }
#if UNITY_EDITOR
    private void EditorTick() { if (!Application.isPlaying && this != null) Tick(); }
#endif
    private void Update() { if (Application.isPlaying) Tick(); }
    private void Tick()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        float dt = Mathf.Min((float)(now - lastTime), .1f); lastTime = now;
        bool moved = false;
        float next = Mathf.MoveTowards(progress, AllFilled ? 1f : 0f, dt / Mathf.Clamp(fadeSeconds, 1.5f, 3f));
        if (next != progress) { progress = next; moved = true; }
        float step = dt / Mathf.Clamp(pedestalFadeSeconds, 0.5f, 3f);
        for (int i = 0; i < 3; i++)
        {
            float p = Mathf.MoveTowards(pedestal[i], IsFilled(i) ? 1f : 0f, step);
            if (p != pedestal[i]) { pedestal[i] = p; moved = true; }
        }
        if (!moved) return;
        ApplyGlow();
#if UNITY_EDITOR
        if (!Application.isPlaying) UnityEditor.SceneView.RepaintAll();
#endif
    }
    private void ApplyDiamonds()
    {
        for (int i = 0; i < 3; i++)
            if (diamonds != null && i < diamonds.Length && diamonds[i])
                diamonds[i].SetActive(filled != null && i < filled.Length && filled[i]);
    }

    /// <summary>Which pedestal (0..2) owns this transform: a child of the socket that holds diamonds[i]; -1 = none.</summary>
    public int OwnerOf(Transform t)
    {
        if (t == null || diamonds == null) return -1;
        for (int i = 0; i < 3 && i < diamonds.Length; i++)
            if (diamonds[i] && diamonds[i].transform.parent && t.IsChildOf(diamonds[i].transform.parent)) return i;
        return -1;
    }

    private void ApplyGlow()
    {
        float all = Mathf.SmoothStep(0, 1, progress);
        ApplyVisual(all, PedestalGlow(0), PedestalGlow(1), PedestalGlow(2));
    }

    /// <summary>Push glow values to every renderer and light without touching the state (also used by offline renders).
    /// p0..p2 are the already eased pedestal values, all = the all-filled glow.</summary>
    public void ApplyVisual(float all, float p0, float p1, float p2)
    {
        if (properties == null) properties = new MaterialPropertyBlock();
        Apply(runes, all, all, p0, p1, p2, false);
        Apply(beams, all, all, p0, p1, p2, false);
        Apply(pedestalGlows, 0f, all, p0, p1, p2, true);
        if (pedestalLights != null)
            foreach (var l in pedestalLights)
            {
                if (!l) continue;
                int o = OwnerOf(l.transform);
                float g = o == 0 ? p0 : o == 1 ? p1 : o == 2 ? p2 : all;
                l.intensity = pedestalLightIntensity * g;
                l.enabled = g > 0.001f;
            }
    }
    private void Apply(Renderer[] targets, float unowned, float all, float p0, float p1, float p2, bool hideWhenOff)
    {
        if (targets == null) return;
        foreach (var target in targets)
        {
            if (!target) continue;
            int o = OwnerOf(target.transform);
            float glow = o == 0 ? p0 : o == 1 ? p1 : o == 2 ? p2 : unowned;
            target.GetPropertyBlock(properties); properties.SetFloat(Glow, glow); properties.SetFloat(AtlasGlow, glow); target.SetPropertyBlock(properties);
            if (hideWhenOff) target.forceRenderingOff = glow <= 0.0001f;
        }
    }
}
