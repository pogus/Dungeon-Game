using System;
using UnityEngine;

/// <summary>Six level-progress hooks. No persistence or network authority is implied.</summary>
[ExecuteAlways]
public sealed class TempleHeadStates : MonoBehaviour
{
    [Serializable]
    public sealed class Head
    {
        public Renderer eyes;
        public Renderer rune;
        [Tooltip("V6: soft additive halo quads around the eyes and the rune (Reliquary/Hub/EyeHalo); optional")]
        public Renderer halo;
        public int glyph;
        [ColorUsage(false, true)] public Color colour = Color.white;
        public float appearsAt;
        [Tooltip("Override level progress for this head in Edit or Play mode.")]
        public bool useManual;
        [Range(0f, 1f)] public float manualGlow;
    }

    public Head[] heads = new Head[0];
    public bool[] levelProgress = new bool[6];
    [Min(0.1f)] public float fadeSeconds = 1.2f;
    readonly float[] amounts = new float[6];
    MaterialPropertyBlock block;
    float seconds;

    // ExecuteAlways makes inspector overrides visible even when the P6 preview is stopped.
    void Update()
    {
        if (!Application.isPlaying) Evaluate(seconds);
    }

    public void Activate(int index, bool active)
    {
        if (index < 0 || index >= heads.Length || index >= levelProgress.Length) return;
        levelProgress[index] = active;
    }

    /// <summary>0..1 glow of head i as it is shown now (manual override or the eased level progress).</summary>
    public float Amount(int index)
    {
        if (index < 0 || index >= heads.Length || index >= amounts.Length || heads[index] == null) return 0f;
        return heads[index].useManual ? Mathf.Clamp01(heads[index].manualGlow) : amounts[index];
    }

    /// <summary>V6 finale condition: every head is fully lit (six heads, none missing).</summary>
    public bool AllLit
    {
        get
        {
            if (heads.Length < 6) return false;
            for (int i = 0; i < heads.Length; i++) if (Amount(i) < 0.999f) return false;
            return true;
        }
    }

    public void Advance(float deltaSeconds)
    {
        for (int i = 0; i < heads.Length && i < amounts.Length; i++)
            amounts[i] = Mathf.MoveTowards(amounts[i], i < levelProgress.Length && levelProgress[i] ? 1f : 0f,
                Mathf.Max(0f, deltaSeconds) / Mathf.Max(0.1f, fadeSeconds));
        Evaluate(seconds);
    }

    public void Evaluate(float timelineSeconds)
    {
        seconds = timelineSeconds;
        if (block == null) block = new MaterialPropertyBlock();
        for (int i = 0; i < heads.Length && i < amounts.Length; i++)
        {
            var h = heads[i];
            if (h == null) continue;
            bool visible = h.useManual || seconds > h.appearsAt;
            float amount = h.useManual ? Mathf.Clamp01(h.manualGlow) : amounts[i];
            Apply(h.eyes, h.colour, amount, visible);
            Apply(h.rune, h.colour, amount, visible);
            if (h.halo)
            {
                h.halo.GetPropertyBlock(block);
                block.SetColor("_Color", h.colour);
                block.SetFloat("_Glow", amount * amount * (3f - 2f * amount));
                h.halo.SetPropertyBlock(block);
                h.halo.forceRenderingOff = !visible || amount <= 0.001f;
            }
        }
    }

    void Apply(Renderer renderer, Color colour, float amount, bool visible)
    {
        if (!renderer) return;
        renderer.GetPropertyBlock(block);
        block.SetColor("_Color", colour);
        block.SetColor("_DormantColor", new Color(0.035f, 0.035f, 0.025f));
        block.SetFloat("_Reveal", 1.2f);
        block.SetFloat("_Glow", amount * amount * (3f - 2f * amount));
        renderer.SetPropertyBlock(block);
        renderer.forceRenderingOff = !visible;
    }
}
