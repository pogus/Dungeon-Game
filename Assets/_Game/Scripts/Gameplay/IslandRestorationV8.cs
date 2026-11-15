using UnityEngine;

/// <summary>
/// V8-06 additions to the restoration finale, evaluated at the end of IslandRestorationV7.Evaluate. Pure function of the
/// finale second: speed trails behind the 24 pillars, motes spiralling into the forming emerald, a slow radial mote
/// release and a gentle swell of the crystal. Everything fades in and out over at least 0.7 s (no flashes).
/// Built by FinaleBuildV8; nothing is created at runtime.
/// </summary>
[ExecuteAlways]
public sealed class IslandRestorationV8 : MonoBehaviour
{
    public Renderer trailRenderer;
    public ParticleSystem motes;
    public Color emerald = new Color(.25f, 1f, .62f);
    public float trailSeconds = .22f, trailAlpha = .28f, pillarHalfLength = 2.2f;
    public int gatherCount = 120, releaseCount = 180;
    public float swell = .1f;
    MaterialPropertyBlock block; ParticleSystem.Particle[] particles;
    readonly Vector4[] head = new Vector4[24], tail = new Vector4[24];
    static float W(float t, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

    void OnEnable() { if (trailRenderer) trailRenderer.forceRenderingOff = true; }

    public void Evaluate(IslandRestorationV7 v7, float f, float clock, float strength, bool active)
    {
        var c = v7.finale.controller; var root = c.transform;
        if (block == null) block = new MaterialPropertyBlock();
        float speed = active ? Mathf.Clamp01(IslandRestorationV7.SpinFraction(f)) : 0;
        float alpha = speed * speed * trailAlpha * strength;
        if (trailRenderer)
        {
            trailRenderer.forceRenderingOff = alpha <= .001f;
            if (alpha > .001f)
            {
                int n = Mathf.Min(24, v7.pillarParts.Length); Vector3 centre = v7.focus; float half = pillarHalfLength * IslandRestorationV7.PillarShrink(f);
                for (int i = 0; i < n; i++)
                {
                    v7.PillarPolar(i, f, out float th, out float r, out float y, out centre);
                    head[i] = new Vector4(th * Mathf.Deg2Rad, r, y, half);
                    v7.PillarPolar(i, f - trailSeconds, out th, out r, out y, out _);
                    tail[i] = new Vector4(th * Mathf.Deg2Rad, r, y, pillarHalfLength * IslandRestorationV7.PillarShrink(f - trailSeconds));
                }
                trailRenderer.GetPropertyBlock(block);
                block.SetVectorArray("_Head", head); block.SetVectorArray("_Tail", tail); block.SetMatrix("_Temple", root.localToWorldMatrix);
                block.SetVector("_Centre", centre); block.SetVector("_Focus", v7.focus);
                block.SetFloat("_Tilt", W(f, 8, 18) * (1 - W(f, 26, 32))); block.SetFloat("_Alpha", alpha);
                trailRenderer.SetPropertyBlock(block);
            }
        }
        if (v7.diamond && active)
            v7.diamond.localScale *= 1 + swell * W(f, 25.5f, 27.5f) * (1 - W(f, 27.5f, 30.5f));
        if (!motes) return;
        int total = gatherCount + releaseCount;
        if (particles == null || particles.Length != total) particles = new ParticleSystem.Particle[total];
        int count = 0;
        if (active && f > 18.5f && f < 34)
        {
            var heads = c.headStates.heads;
            for (int i = 0; i < gatherCount; i++)
            {
                // drawn in on a tightening spiral while the pillars gather (19..26 s)
                float age = f - (19 + (i % 40) * .1f); if (age <= 0 || age >= 3.2f) continue;
                float u = W(age, 0, 3.2f), a = W(age, 0, .8f) * (1 - W(age, 2.3f, 3.2f)) * .75f * strength;
                float angle = i * 2.39996f + 3.4f * u, radius = Mathf.Lerp(30 + (i % 5) * 2, 6, u);
                var local = v7.focus + new Vector3(Mathf.Sin(angle) * radius, ((i % 9) - 4) * 1.6f * (1 - u), Mathf.Cos(angle) * radius);
                var colour = Color.Lerp(heads[i % 6].colour, emerald, .35f + .65f * u); colour.a = a;
                particles[count++] = new ParticleSystem.Particle { position = root.TransformPoint(local), startSize = .9f + (i % 4) * .25f, startColor = colour, startLifetime = 1, remainingLifetime = 1 };
            }
            for (int i = 0; i < releaseCount; i++)
            {
                // released outward from the crystal's surface, slowing down and drifting up (25.6..33 s)
                float age = f - (25.6f + (i % 30) * .08f); if (age <= 0 || age >= 4.6f) continue;
                float a = W(age, 0, .9f) * (1 - W(age, 2.6f, 4.6f)) * .8f * strength;
                float yDir = 1 - 2 * (i + .5f) / releaseCount, ring = Mathf.Sqrt(1 - yDir * yDir), angle = i * 2.39996f + .25f * age;
                float distance = 7 + (20 + (i % 5) * 3) * (1 - Mathf.Exp(-age * .9f));
                var local = v7.focus + new Vector3(Mathf.Sin(angle) * ring * distance, yDir * .55f * distance + .6f * age, Mathf.Cos(angle) * ring * distance);
                var colour = Color.Lerp(emerald, heads[i % 6].colour, .25f + .5f * W(age, 0, 3)); colour.a = a;
                particles[count++] = new ParticleSystem.Particle { position = root.TransformPoint(local), startSize = 1.3f + (i % 4) * .3f, startColor = colour, startLifetime = 1, remainingLifetime = 1 };
            }
        }
        if (count > 0)
        {
            if (!motes.isPaused) { motes.Play(false); motes.Pause(false); }
            motes.SetParticles(particles, count);
        }
        else motes.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
