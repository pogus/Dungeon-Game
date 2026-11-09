using UnityEngine;

/// <summary>
/// One rotatable rune square on the temple's bottom floor (P3a, see Docs/Hub/Overnight/TEMPLE_VISION.md section 5).
/// The pivot is the square's centre; it turns about its local Z axis (local -Z faces the viewer, like a Unity Quad).
/// Built by Tools/Reliquary/Temple/Build P3a Temple Detail (TempleDetailP3a.cs). Each square carries its own rune grid
/// (RuneSequence, seeded) and 4 edge connectors. In <see cref="solvedRotation"/> every connector meets its neighbour's
/// connector or the static wall line, so the circuit around the bottom floor is closed. Dormant = <see cref="scrambledRotation"/>.
///
/// API for P6 (awakening): <see cref="SetT"/> (timeline, exact and reversible), <see cref="Rotate"/> (animated, eased),
/// <see cref="GlowAmount"/> (0..1, slow fades only, never pulse). No object is created or destroyed at runtime.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class RuneSquare : MonoBehaviour
{
    [Tooltip("Current orientation in quarter turns (0..3). 0 = as built, runes upright.")]
    [SerializeField] int rotation;
    [Tooltip("Orientation where every connector lines up with its neighbours (awakened).")]
    [SerializeField] int solvedRotation;
    [Tooltip("Orientation in the dormant temple (1-3 quarter turns away from solved).")]
    [SerializeField] int scrambledRotation;
    [Tooltip("Connector slot per edge in the square's own frame: 0 top, 1 right, 2 bottom, 3 left. Slot -1/0/+1 = offset along the edge.")]
    [SerializeField] int[] edgeCodes = new int[4];
    [Tooltip("Glyph ids of the rune grid, row-major (debug / P6 reference).")]
    [SerializeField] int[] glyphIds = new int[0];
    [Tooltip("Seconds per quarter turn for Rotate().")]
    [SerializeField] float quarterTurnSeconds = 1.2f;
    [Range(0f, 1f)]
    [SerializeField] float glowAmount = 0.3f;
    [Tooltip("Renderers whose _Glow follows GlowAmount (the rune grid and connector lines).")]
    [SerializeField] Renderer[] glowRenderers = new Renderer[0];
    [Tooltip("The child that actually turns (stone tile + runes + connectors). The root stays fixed at the pivot.")]
    [SerializeField] Transform turntable;

    float animFrom, animTo, animTime = -1f, animDuration;
    float currentAngle; // degrees about local +Z (counter-clockwise as seen by the viewer on the -Z side)
    MaterialPropertyBlock mpb;
    static readonly int GlowId = Shader.PropertyToID("_Glow");

    public int Rotation => rotation;
    public int SolvedRotation => solvedRotation;
    public int ScrambledRotation => scrambledRotation;
    public bool IsSolved => Mod4(rotation) == Mod4(solvedRotation) && animTime < 0f;
    public bool IsTurning => animTime >= 0f;
    public int[] EdgeCodes => edgeCodes;
    public int[] GlyphIds => glyphIds;

    /// <summary>
    /// Edge code facing world side s (0 top, 1 right, 2 bottom, 3 left) at the current rotation.
    /// Slots are measured clockwise around the square (top: left to right, right: top to bottom, ...), so a turn keeps the
    /// value; two touching edges line up when A.right == -B.left. One quarter turn is 90 deg counter-clockwise as seen from the front.
    /// </summary>
    public int WorldEdgeCode(int side) => edgeCodes[Mod4(side + rotation)];

    public float GlowAmount
    {
        get => glowAmount;
        set { glowAmount = Mathf.Clamp01(value); ApplyGlow(); }
    }

    /// <summary>Configure from the builder (editor only use).</summary>
    public void Setup(Transform table, Renderer[] glow, int[] codes, int[] glyphs, int solved, int scrambled)
    {
        turntable = table; glowRenderers = glow; edgeCodes = codes; glyphIds = glyphs;
        solvedRotation = Mod4(solved); scrambledRotation = Mod4(scrambled);
        SetRotationImmediate(scrambledRotation);
        ApplyGlow();
    }

    /// <summary>Turn by quarterTurns (+ counter-clockwise as seen from the front, - clockwise), eased in-out.</summary>
    public void Rotate(int quarterTurns)
    {
        if (quarterTurns == 0) return;
        animFrom = currentAngle;
        animTo = (IsTurning ? animTo : currentAngle) + 90f * quarterTurns;
        rotation = Mod4(rotation + quarterTurns);
        animDuration = Mathf.Max(0.05f, quarterTurnSeconds * Mathf.Abs(quarterTurns));
        animTime = 0f;
    }

    /// <summary>Animated turn the short way to the solved (true) or scrambled (false) orientation.</summary>
    public void TurnTo(bool solved) => Rotate(ShortestTurns(rotation, solved ? solvedRotation : scrambledRotation));

    public void SetRotationImmediate(int quarterTurns)
    {
        rotation = Mod4(quarterTurns);
        currentAngle = 90f * rotation;
        animTime = -1f;
        ApplyAngle();
    }

    /// <summary>
    /// Timeline control for the awakening: t = 0 dormant (scrambled), t = 1 solved; eased, exact and reversible.
    /// Uses the short way round, so a scramble of 1 or 3 quarter turns is one 90 degree turn.
    /// </summary>
    public void SetT(float t)
    {
        t = Mathf.Clamp01(t);
        float e = t * t * (3f - 2f * t);
        float from = 90f * scrambledRotation;
        float to = from + 90f * ShortestTurns(scrambledRotation, solvedRotation);
        currentAngle = Mathf.Lerp(from, to, e);
        animTime = -1f;
        rotation = t >= 1f ? solvedRotation : (t <= 0f ? scrambledRotation : rotation);
        ApplyAngle();
    }

    [ContextMenu("Preview solved (awakened)")] void PreviewSolved() { SetRotationImmediate(solvedRotation); GlowAmount = 1f; }
    [ContextMenu("Preview dormant (scrambled)")] void PreviewDormant() { SetRotationImmediate(scrambledRotation); GlowAmount = 0.3f; }

    void OnEnable() { currentAngle = 90f * rotation; ApplyAngle(); ApplyGlow(); }

    void OnValidate() { if (isActiveAndEnabled) { ApplyGlow(); } }

    void Update()
    {
        if (animTime < 0f) return;
        animTime += Application.isPlaying ? Time.deltaTime : 1f / 60f;
        float k = Mathf.Clamp01(animTime / animDuration);
        float e = k * k * (3f - 2f * k); // smoothstep: eased start and stop
        currentAngle = Mathf.LerpUnclamped(animFrom, animTo, e);
        if (k >= 1f) { animTime = -1f; currentAngle = 90f * rotation; }
        ApplyAngle();
    }

    void ApplyAngle()
    {
        if (turntable == null) return;
        turntable.localRotation = Quaternion.Euler(0f, 0f, currentAngle);
    }

    void ApplyGlow()
    {
        if (glowRenderers == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        foreach (var r in glowRenderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetFloat(GlowId, glowAmount);
            r.SetPropertyBlock(mpb);
        }
    }

    public static int Mod4(int x) => ((x % 4) + 4) % 4;

    /// <summary>Signed quarter turns (-1, +1 or +2) to go from a to b the short way.</summary>
    public static int ShortestTurns(int a, int b)
    {
        int d = Mod4(b - a);
        return d == 3 ? -1 : d;
    }
}
