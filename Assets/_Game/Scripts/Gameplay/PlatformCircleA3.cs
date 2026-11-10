using UnityEngine;

/// <summary>
/// A3: the centre rune circle of the forecourt (carved rings + glyphs + their energy overlay, split off the floor meshes by the
/// A3 builder) turns slowly once the awakening starts, then eases out and stops. Pure function of the P6 seconds:
/// angle(s) = degPerSecond * (EaseIntegral(s, spinIn) - EaseIntegral(s, spinOut)), so the speed eases in over spinIn, holds,
/// eases out over spinOut and is 0 afterwards; at s = 0 the pivot is exactly at its rest rotation. Running the P6 clock
/// backwards (2x) turns it back the same way and lands exactly on rest. Driven by TempleAwakeningP6.Evaluate; creates nothing.
/// </summary>
[ExecuteAlways]
public sealed class PlatformCircleA3 : MonoBehaviour
{
    [Tooltip("The transform that turns (its parent space = the platform root, so the turn is about the root's up axis).")]
    public Transform pivot;
    [Tooltip("Rest rotation of the pivot (local). Captured by the builder.")]
    public Quaternion restRotation = Quaternion.identity;
    [Tooltip("Full speed in degrees per second (slow).")]
    public float degPerSecond = 8.5f;
    [Tooltip("P6 seconds: speed eases in over this window")]
    public Vector2 spinIn = new Vector2(2f, 5f);
    [Tooltip("P6 seconds: speed eases out over this window and is 0 after it")]
    public Vector2 spinOut = new Vector2(18f, 24f);
    [Tooltip("Energy overlay of the circle (its own clock push; same EnergyFlow shader as A2)")]
    public PlatformEnergyA2 energy;

    float lastS = -1f;
    public float Seconds => Mathf.Max(0f, lastS);

    static float EaseIntegral(float s, float a, float b)
    {
        if (s <= a) return 0f;
        float w = b - a;
        if (w <= 0f) return s - a;
        if (s >= b) return w * 0.5f + (s - b);
        float x = (s - a) / w;
        return w * (x * x * x - 0.5f * x * x * x * x);
    }

    /// <summary>Angle in degrees at P6 second s (0 at s &lt;= spinIn.x, constant after spinOut.y).</summary>
    public float Angle(float s) { return degPerSecond * (EaseIntegral(s, spinIn.x, spinIn.y) - EaseIntegral(s, spinOut.x, spinOut.y)); }

    /// <summary>Current turning speed in deg/s (for tests).</summary>
    public float Speed(float s)
    {
        float a = s <= spinIn.x ? 0f : s >= spinIn.y ? 1f : Mathf.SmoothStep(0f, 1f, (s - spinIn.x) / (spinIn.y - spinIn.x));
        float b = s <= spinOut.x ? 0f : s >= spinOut.y ? 1f : Mathf.SmoothStep(0f, 1f, (s - spinOut.x) / (spinOut.y - spinOut.x));
        return degPerSecond * (a - b);
    }

    public void Evaluate(float seconds, float idleSeconds)
    {
        lastS = seconds;
        if (pivot)
        {
            float ang = Angle(seconds);
            pivot.localRotation = ang == 0f ? restRotation : restRotation * Quaternion.Euler(0f, ang, 0f);
        }
        if (energy) energy.Evaluate(seconds, idleSeconds);
    }

    void OnEnable() { if (lastS < 0f) Evaluate(0f, 0f); }
}
