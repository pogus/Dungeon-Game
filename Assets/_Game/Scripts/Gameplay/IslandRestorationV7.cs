using UnityEngine;

/// <summary>Pure 54-second restoration choreography, evaluated after the normal P6 base poses.</summary>
public sealed class IslandRestorationV7 : MonoBehaviour
{
    public TempleFinale finale;
    public int[] headParts = new int[0], pillarParts = new int[0];
    public Vector3[] faceAxes = new Vector3[0], eyePoints = new Vector3[0], pillarScales = new Vector3[0];
    public Transform[] eyeBeams = new Transform[0], reflections = new Transform[0];
    public Renderer[] eyeRenderers = new Renderer[0], reflectionRenderers = new Renderer[0], islandRunes = new Renderer[0];
    public Renderer[] twinEyeRenderers = new Renderer[0];
    public Transform diamond;
    public Renderer diamondRenderer, focusGlow;
    public Vector3 focus = new Vector3(0, 112, 31.5f);
    public Vector3[] groundTargets = new Vector3[0], dustOrigins = new Vector3[0];
    public int[] dustColours = new int[0];
    public ParticleSystem dust;
    [Header("V8-06 tuning (defaults = the V7 values)")]
    public float spinPeak = 50f;          // extra pillar spin at full speed, deg/s
    public float glowPeak = .2f, glowHoldEnd = 24f, glowFadeEnd = 30f;
    public float reflectionWidth = .45f;  // V8-07: long outward reflections need more width to stay solid at distance
    public IslandRestorationV8 extra;
    [Header("V8-08/09 (defaults = the V7 values)")]
    public float beamFadeStart = 46f, beamFadeEnd = 50f;   // eye beams and outward reflections fade with the final release
    public IslandFlowV8 flow;
    MaterialPropertyBlock block;
    ParticleSystem.Particle[] particles;
    static float W(float t, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
    static float Integral(float t, float a, float b)
    {
        float u = Mathf.Clamp01((t - a) / (b - a));
        return (b - a) * (u * u * u - .5f * u * u * u * u) + Mathf.Max(0, t - b);
    }
    /// <summary>Fraction of the extra pillar spin at finale second f (0..1): the derivative of the spin integral.</summary>
    public static float SpinFraction(float f) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(8, 18, f)) - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(26, 32, f));
    public float ExtraSpin(float f) => spinPeak * (Integral(f, 8, 18) - Integral(f, 26, 32));
    public static float PillarShrink(float f) => Mathf.Lerp(Mathf.Lerp(1, .12f, W(f, 22, 26)), 1, W(f, 26, 32));
    /// <summary>Temple-local orbit of pillar i at finale second f on top of the controller's current ring angle.</summary>
    public void PillarPolar(int i, float f, out float theta, out float radius, out float y, out Vector3 centre)
    {
        var c = finale.controller; var p = c.parts[pillarParts[i]];
        float gather = W(f, 18, 26), release = W(f, 26, 32);
        theta = p.p2.x + c.RingAngle(c.Seconds, c.IdleSeconds) + ExtraSpin(f);
        radius = Mathf.Lerp(Mathf.Lerp(c.ringRadius, 3, gather), c.ringRadius + 12, release);
        y = Mathf.Lerp(Mathf.Lerp(c.ringCentre.y + p.p2.y, focus.y, gather), c.ringCentre.y + p.p2.y + 8, release);
        centre = Vector3.Lerp(c.ringCentre, focus, W(f, 0, 8));
    }
    void Set(Renderer renderer, Color colour, float alpha, float grow, float clock)
    {
        if (!renderer) return;
        renderer.GetPropertyBlock(block); block.SetColor("_Color", colour); block.SetFloat("_Alpha", alpha);
        block.SetFloat("_Glow", alpha); block.SetFloat("_Grow", grow); block.SetFloat("_Phase", clock);
        renderer.SetPropertyBlock(block); renderer.forceRenderingOff = alpha <= .001f;
    }
    void Beam(Transform tr, Renderer renderer, Vector3 a, Vector3 b, Color colour, float amount, float clock, float width = .45f)
    {
        if (!tr) return;
        if (amount <= .001f) { tr.localPosition = Vector3.zero; tr.localRotation = Quaternion.identity; tr.localScale = Vector3.one; }
        else { var delta = b - a; tr.SetPositionAndRotation(a, Quaternion.LookRotation(delta.normalized, Vector3.up)); tr.localScale = new Vector3(width, width, delta.magnitude); }
        Set(renderer, colour, amount, Mathf.Clamp01(amount * 1.4f), clock);
    }
    public void Evaluate(float seconds, float clock)
    {
        if (!finale || !finale.controller) return;
        if (block == null) block = new MaterialPropertyBlock();
        var c = finale.controller; var root = c.transform;
        float gate = W(c.T, .8f, 1), f = seconds;
        bool active = f > 0 && gate > .001f;
        float run = active ? 1 : 0;
        Vector3 focusWorld = root.TransformPoint(focus + Vector3.up * (active ? .35f * Mathf.Sin(clock * .55f) : 0));
        for (int i = 0; i < headParts.Length; i++)
        {
            var p = c.parts[headParts[i]];
            if (!p.tr || !active) continue;
            float e = W(f, i * .35f, 7 + i * .35f) * gate;
            var basePosition = p.p2 + Vector3.up * (c.bobAmplitude * Mathf.Sin(2 * Mathf.PI * c.bobHz * (c.Seconds + c.IdleSeconds) + p.c));
            var relative = basePosition - focus; float angle0 = Mathf.Atan2(relative.x, relative.z) * Mathf.Rad2Deg;
            // Preserve the original left/right tiers as they fan around the ring. Sequential index
            // slots made the two upper heads cross through each other on their way to the far side.
            float slot = i % 2 == 0 ? 210 + 30 * i : 180 - 30 * i;
            float theta = angle0 + Mathf.DeltaAngle(angle0, slot + clock * 4) * e + 15 * Mathf.Sin(Mathf.PI * e);
            float radius = Mathf.Lerp(new Vector2(relative.x, relative.z).magnitude, 27, e), rad = theta * Mathf.Deg2Rad;
            var position = new Vector3(focus.x + Mathf.Sin(rad) * radius,
                Mathf.Lerp(basePosition.y, focus.y - 5 + .6f * Mathf.Sin(clock * .65f + i), e) + (3 + (i / 2) * 8) * Mathf.Sin(Mathf.PI * e), focus.z + Mathf.Cos(rad) * radius);
            var world = root.TransformPoint(position);
            var inward = Quaternion.LookRotation((focusWorld - world).normalized, root.up) * Quaternion.Inverse(Quaternion.LookRotation(faceAxes[i], Vector3.up));
            p.tr.SetPositionAndRotation(world, Quaternion.Slerp(root.rotation * p.r1, inward, e));
        }
        for (int i = 0; i < pillarParts.Length; i++)
        {
            var p = c.parts[pillarParts[i]]; if (!p.tr) continue;
            if (!active) { p.tr.localScale = pillarScales[i]; continue; }
            float release = W(f, 26, 32), tilt = W(f, 8, 18);
            PillarPolar(i, f, out float theta, out float radius, out float y, out Vector3 centre);
            var position = new Vector3(centre.x + Mathf.Sin(theta * Mathf.Deg2Rad) * radius, y, centre.z + Mathf.Cos(theta * Mathf.Deg2Rad) * radius);
            var world = root.TransformPoint(position); var upright = root.rotation * Quaternion.Euler(0, theta, 0);
            var pointing = Quaternion.FromToRotation(root.up, (focusWorld - world).normalized) * upright;
            p.tr.SetPositionAndRotation(world, Quaternion.Slerp(upright, pointing, tilt * (1 - release)));
            p.tr.localScale = pillarScales[i] * PillarShrink(f);
        }
        for (int i = 0; i < eyeBeams.Length; i++)
        {
            int head = i / 2; var part = c.parts[headParts[head]];
            float amount = W(f, 8 + head * .3f, 10 + head * .3f) * (1 - W(f, beamFadeStart, beamFadeEnd)) * gate * run;
            Beam(eyeBeams[i], eyeRenderers[i], part.tr.TransformPoint(eyePoints[i]), focusWorld, c.headStates.heads[head].colour, amount, clock);
        }
        for (int i = 0; i < twinEyeRenderers.Length; i++)
        {
            var part = c.parts[headParts[i]]; var renderer = twinEyeRenderers[i];
            float amount = W(f, 8 + i * .3f, 10 + i * .3f) * (1 - W(f, beamFadeStart, beamFadeEnd)) * gate * run;
            renderer.GetPropertyBlock(block); block.SetVector("_EyeLeft", part.tr.TransformPoint(eyePoints[i * 2]));
            block.SetVector("_EyeRight", part.tr.TransformPoint(eyePoints[i * 2 + 1])); block.SetVector("_Target", focusWorld);
            block.SetColor("_Color", c.headStates.heads[i].colour); block.SetFloat("_Alpha", amount); block.SetFloat("_Phase", clock);
            renderer.SetPropertyBlock(block); renderer.forceRenderingOff = amount <= .001f;
        }
        for (int i = 0; i < reflections.Length; i++)
        {
            float amount = W(f, 32 + i * .2f, 34 + i * .2f) * (1 - W(f, beamFadeStart, beamFadeEnd)) * gate * run;
            Beam(reflections[i], reflectionRenderers[i], focusWorld, root.TransformPoint(groundTargets[i]), c.headStates.heads[i].colour, amount, clock, reflectionWidth);
        }
        float formed = W(f, 18, 26) * gate * run;
        if (diamond)
        {
            diamond.localPosition = root.InverseTransformPoint(focusWorld); diamond.localRotation = Quaternion.Euler(0, active ? clock * 7 : 0, 0);
            diamond.localScale = Vector3.one * Mathf.Max(.001f, formed);
        }
        if (diamondRenderer) diamondRenderer.forceRenderingOff = formed <= .001f;
        Set(focusGlow, new Color(.25f, 1, .7f), W(f, 8, 18) * (1 - W(f, glowHoldEnd, glowFadeEnd)) * glowPeak * gate * run, 1, clock);
        for (int i = 0; i < islandRunes.Length; i++)
        {
            var renderer = islandRunes[i]; renderer.GetPropertyBlock(block); block.SetFloat("_Seconds", f); block.SetFloat("_Intensity", gate * run);
            block.SetColor("_Color", c.headStates.heads[i].colour * 2); renderer.SetPropertyBlock(block);
            renderer.forceRenderingOff = !active || f < 32 || f >= 50;
        }
        if (dust)
        {
            if (particles == null || particles.Length != dustOrigins.Length) particles = new ParticleSystem.Particle[dustOrigins.Length];
            int count = 0;
            if (active) for (int i = 0; i < dustOrigins.Length; i++)
            {
                float age = f - (43 + (i % 23) * .12f); if (age <= 0 || age >= 5) continue;
                float alpha = W(age, 0, .7f) * (1 - W(age, 3.5f, 5)) * gate;
                var colour = c.headStates.heads[dustColours[i]].colour; colour.a = alpha;
                particles[count++] = new ParticleSystem.Particle
                {
                    position = root.TransformPoint(dustOrigins[i]) + new Vector3(Mathf.Sin(age + i) * .65f, age * 3.5f, Mathf.Cos(age + i) * .65f),
                    startSize = .26f + (i % 7) * .025f, startColor = colour, startLifetime = 1, remainingLifetime = 1
                };
            }
            // A stopped ParticleSystem discards SetParticles in this editor/runtime. Initialise once,
            // then pause its own simulation so the authored absolute-time positions stay deterministic.
            if(count>0)
            {
                if(!dust.isPaused){dust.Play(false);dust.Pause(false);}
                dust.SetParticles(particles,count);
            }
            else dust.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (flow) flow.Evaluate(this, f, clock, gate * run, active);
        if (extra) extra.Evaluate(this, f, clock, gate * run, active);
    }
}
