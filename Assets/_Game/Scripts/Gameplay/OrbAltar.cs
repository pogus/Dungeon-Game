using UnityEngine;
using UnityEngine.Events;

/// <summary>Local altar state. Replace this state boundary with PurrNet sync later.</summary>
[ExecuteAlways]
public sealed class OrbAltar : MonoBehaviour
{
    [SerializeField] private bool[] filled = new bool[3];
    public GameObject[] diamonds = new GameObject[3];
    public Renderer[] runes = new Renderer[0];
    public Renderer[] beams = new Renderer[0];
    [Range(1.5f, 3f)] public float fadeSeconds = 2.5f;
    public UnityEvent OnAllFilled = new UnityEvent();
    public UnityEvent OnNoLongerFilled = new UnityEvent();
    public bool AllFilled => filled != null && filled.Length == 3 && filled[0] && filled[1] && filled[2];
    private float progress;
    private double lastTime;
    private MaterialPropertyBlock properties;
    private static readonly int Glow = Shader.PropertyToID("_RuneGlow");
    private static readonly int AtlasGlow = Shader.PropertyToID("_Glow"); // Reliquary/RuneAtlasGlow glyphs (P1 platform)

    public void SetFilled(int index, bool value)
    {
        if (index < 0 || index >= 3) throw new System.ArgumentOutOfRangeException(nameof(index));
        if (filled == null || filled.Length != 3) filled = new bool[3];
        bool wasComplete = AllFilled;
        filled[index] = value;
        ApplyDiamonds();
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
        float next = Mathf.MoveTowards(progress, AllFilled ? 1f : 0f, dt / Mathf.Clamp(fadeSeconds, 1.5f, 3f));
        if (next == progress) return;
        progress = next; ApplyGlow();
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
    private void ApplyGlow()
    {
        if (properties == null) properties = new MaterialPropertyBlock();
        float glow = Mathf.SmoothStep(0, 1, progress);
        Apply(runes, glow); Apply(beams, glow);
    }
    private void Apply(Renderer[] targets, float glow)
    {
        if (targets == null) return;
        foreach (var target in targets)
        {
            if (!target) continue;
            target.GetPropertyBlock(properties); properties.SetFloat(Glow, glow); properties.SetFloat(AtlasGlow, glow); target.SetPropertyBlock(properties);
        }
    }
}
