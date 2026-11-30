using UnityEngine;

public sealed class VeilrootWaterMotion : MonoBehaviour
{
    private static readonly int BaseMapTransform = Shader.PropertyToID("_BaseMap_ST");
    private static readonly int EmissionMapTransform = Shader.PropertyToID("_EmissionMap_ST");
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    [SerializeField] private Renderer water;
    [SerializeField] private Transform drop;
    [SerializeField] private Renderer rune;
    [SerializeField] private Vector3 source;
    [SerializeField] private Vector3 impact;
    private MaterialPropertyBlock surfaceProperties;
    private MaterialPropertyBlock runeProperties;
    private Color restingRune;

    public void Configure(Renderer basin, Transform bead, Vector3 dripSource, Vector3 dripImpact, Renderer responsiveRune)
    {
        water = basin;
        drop = bead;
        source = dripSource;
        impact = dripImpact;
        rune = responsiveRune;
        drop.localPosition = source;
    }

    private void Start()
    {
        surfaceProperties = new MaterialPropertyBlock();
        runeProperties = new MaterialPropertyBlock();
        if (rune) restingRune = rune.sharedMaterial.GetColor(EmissionColor);
    }

    private void Update()
    {
        float time = Time.timeSinceLevelLoad;
        float u = Mathf.Repeat(time * .009f, 1f);
        float v = Mathf.Sin(time * .24f) * .035f;
        if (water)
        {
            water.GetPropertyBlock(surfaceProperties);
            var scroll = new Vector4(1f, 1f, u, v);
            surfaceProperties.SetVector(BaseMapTransform, scroll);
            surfaceProperties.SetVector(EmissionMapTransform, scroll);
            water.SetPropertyBlock(surfaceProperties);
        }
        if (drop)
        {
            float fall = Mathf.Clamp01((Mathf.Repeat(time, 4.4f) - 1.35f) / .78f);
            drop.localPosition = Vector3.Lerp(source, impact, fall * fall);
            drop.gameObject.SetActive(fall > 0f && fall < 1f);
        }
        if (rune)
        {
            float phase = Mathf.Clamp01((Mathf.Repeat(time, 17.6f) - 10.95f) / 3.4f);
            float glow = Mathf.Sin(phase * Mathf.PI);
            rune.GetPropertyBlock(runeProperties);
            runeProperties.SetColor(EmissionColor, restingRune + new Color(.19f,.11f,.038f) * glow);
            rune.SetPropertyBlock(runeProperties);
        }
    }
}
