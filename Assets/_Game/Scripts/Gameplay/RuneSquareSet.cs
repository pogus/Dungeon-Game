using UnityEngine;

/// <summary>
/// The set of RuneSquares on the temple's bottom floor plus their static wall conduits (P3a).
/// One call drives them all for the awakening (P6): <see cref="SetT"/> turns every square into its solved orientation,
/// staggered outward from the door, and fades the glow. Exact and reversible (t back to 0 = dormant).
/// </summary>
[ExecuteAlways]
public class RuneSquareSet : MonoBehaviour
{
    [SerializeField] RuneSquare[] squares = new RuneSquare[0];
    [Tooltip("Static conduit lines between and around the squares; their _Glow follows the set.")]
    [SerializeField] Renderer[] conduits = new Renderer[0];
    [Tooltip("Temple-local point the turning wave starts from (the door).")]
    [SerializeField] Vector3 waveOrigin = new Vector3(0f, 69f, 0f);
    [Tooltip("Fraction of the set's time window each square uses for its own turn (the rest is stagger).")]
    [Range(0.1f, 1f)] [SerializeField] float turnFraction = 0.35f;
    [SerializeField, Range(0f, 1f)] float dormantGlow = 0.3f;
    [SerializeField, Range(0f, 1f)] float awakeGlow = 1f;

    [Header("A3: per-square arrival (travelling energy)")]
    [Tooltip("P6 second at which the travelling wall energy reaches each square (same order as squares). Empty = old window mode.")]
    [SerializeField] float[] arrivalSeconds = new float[0];
    [SerializeField, Min(0.2f)] float turnSeconds = 2.2f;

    MaterialPropertyBlock mpb;
    static readonly int GlowId = Shader.PropertyToID("_Glow");

    public RuneSquare[] Squares => squares;
    public bool HasArrival => arrivalSeconds != null && squares != null && arrivalSeconds.Length == squares.Length && squares.Length > 0;
    public float[] ArrivalSeconds => arrivalSeconds;

    public void SetArrival(float[] seconds, float turn) { arrivalSeconds = seconds; turnSeconds = Mathf.Max(0.2f, turn); }

    /// <summary>A3: each square turns over [arrival, arrival + turnSeconds] of the P6 clock (pure, exact at s = 0).</summary>
    public void SetSeconds(float s)
    {
        if (!HasArrival) return;
        float first = float.MaxValue, last = 0f;
        for (int i = 0; i < squares.Length; i++)
        {
            float a = arrivalSeconds[i];
            first = Mathf.Min(first, a); last = Mathf.Max(last, a + turnSeconds);
            if (squares[i] == null) continue;
            float local = Mathf.Clamp01((s - a) / turnSeconds);
            squares[i].SetT(local);
            squares[i].GlowAmount = Mathf.Lerp(dormantGlow, awakeGlow, local);
        }
        float k = last > first ? Mathf.Clamp01((s - first) / (last - first)) : (s >= first ? 1f : 0f);
        SetConduitGlow(Mathf.Lerp(dormantGlow, awakeGlow, Mathf.SmoothStep(0f, 1f, k)));
    }

    public void Setup(RuneSquare[] sq, Renderer[] cond, Vector3 origin)
    {
        squares = sq; conduits = cond; waveOrigin = origin;
    }

    /// <summary>0 = dormant (scrambled, dim), 1 = awakened (solved, lit). Squares turn in a wave from the door.</summary>
    public void SetT(float t)
    {
        t = Mathf.Clamp01(t);
        float maxD = 0.01f;
        foreach (var s in squares) if (s) maxD = Mathf.Max(maxD, Dist(s));
        foreach (var s in squares)
        {
            if (s == null) continue;
            float start = (1f - turnFraction) * Dist(s) / maxD;
            float local = Mathf.Clamp01((t - start) / turnFraction);
            s.SetT(local);
            s.GlowAmount = Mathf.Lerp(dormantGlow, awakeGlow, local);
        }
        SetConduitGlow(Mathf.Lerp(dormantGlow, awakeGlow, Mathf.SmoothStep(0f, 1f, t)));
    }

    public void SetConduitGlow(float g)
    {
        if (mpb == null) mpb = new MaterialPropertyBlock();
        foreach (var r in conduits)
        {
            if (r == null) continue;
            r.GetPropertyBlock(mpb); mpb.SetFloat(GlowId, g); r.SetPropertyBlock(mpb);
        }
    }

    float Dist(RuneSquare s)
    {
        var p = transform.parent != null ? transform.parent.InverseTransformPoint(s.transform.position) : s.transform.position;
        return Vector3.Distance(p, waveOrigin);
    }

    [ContextMenu("Preview dormant (t=0)")] void PreviewDormant() => SetT(0f);
    [ContextMenu("Preview half (t=0.5)")] void PreviewHalf() => SetT(0.5f);
    [ContextMenu("Preview awakened (t=1)")] void PreviewAwake() => SetT(1f);
}
