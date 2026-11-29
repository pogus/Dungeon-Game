using UnityEngine;

/// <summary>
/// Fades a resolved-state indicator in slowly when it is switched on (TempleRoomAction activates it).
/// Emission and child lights ramp from zero with a smoothstep; nothing pulses or flickers.
/// </summary>
public sealed class IndicatorFade : MonoBehaviour
{
    [SerializeField] private float duration = 2.5f;
    [SerializeField, ColorUsage(false, true)] private Color emission = new(1.6f, .95f, .38f);
    [SerializeField] private Renderer[] renderers;
    [SerializeField] private Light[] lights;

    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private MaterialPropertyBlock block;
    private float[] lightTargets;
    private float startedAt;
    private bool done;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        lightTargets = new float[lights?.Length ?? 0];
        for (int i = 0; i < lightTargets.Length; i++) if (lights[i]) lightTargets[i] = lights[i].intensity;
    }

    private void OnEnable()
    {
        startedAt = Time.time;
        done = false;
        Apply(0);
    }

    private void Update()
    {
        if (done) return;
        float t = duration <= 0 ? 1 : Mathf.Clamp01((Time.time - startedAt) / duration);
        Apply(t * t * (3 - 2 * t));
        done = t >= 1;
    }

    private void Apply(float amount)
    {
        if (renderers != null)
            foreach (var renderer in renderers)
            {
                if (!renderer) continue;
                renderer.GetPropertyBlock(block);
                block.SetColor(EmissionColor, emission * amount);
                renderer.SetPropertyBlock(block);
            }
        for (int i = 0; i < lightTargets.Length; i++)
            if (lights[i]) lights[i].intensity = lightTargets[i] * amount;
    }
}
