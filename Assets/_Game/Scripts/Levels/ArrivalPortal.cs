using UnityEngine;

/// <summary>
/// The Rick-and-Morty-style arrival swirl: a borderless round swirl hanging in the air (no frame), which opens,
/// holds while the player is thrown out of it, then slowly dissolves into small drifting motes so it is clear there
/// is no way back. All motion is slow and monotonic (no flashing): opening 1.2 s, dissolving 3.5 s.
/// </summary>
public class ArrivalPortal : MonoBehaviour
{
    [SerializeField] private float openSeconds = 1.2f;
    [SerializeField] private float holdSeconds = 3.2f;
    [SerializeField] private float dissolveSeconds = 3.5f;
    [SerializeField] private float spinRadPerSec = 0.9f;

    Material mat;
    ParticleSystem motes;
    float t, phase;
    bool stopped;

    /// <summary>Time since spawn, and the open/dissolve amounts (editor checks).</summary>
    public float Age => t;
    public float Dissolve { get; private set; }

    public static ArrivalPortal Spawn(Transform parent, Vector3 pos, Quaternion rot, float size, Material swirl, Material moteMat)
    {
        var go = new GameObject("ArrivalPortal");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        var p = go.AddComponent<ArrivalPortal>();
        var disk = MakeDisk("Swirl", go.transform, swirl, size);
        p.mat = disk.GetComponent<Renderer>().material; // own instance: drives _Open/_Dissolve
        p.motes = MakeMotes(go.transform, moteMat, size * 0.42f);
        p.Apply();
        return p;
    }

    /// <summary>A double-sided quad without collider showing a swirl material.</summary>
    public static GameObject MakeDisk(string name, Transform parent, Material swirl, float size)
    {
        var disk = GameObject.CreatePrimitive(PrimitiveType.Quad);
        disk.name = name;
        DestroySafe(disk.GetComponent<Collider>()); // edit-mode floor preview builds it too
        disk.transform.SetParent(parent, false);
        disk.transform.localScale = Vector3.one * size;
        var r = disk.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (swirl != null) r.sharedMaterial = swirl;
        return disk;
    }

    static ParticleSystem MakeMotes(Transform parent, Material moteMat, float radius)
    {
        var go = new GameObject("Motes");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.95f, 0.65f, 0.9f), new Color(0.75f, 1f, 0.85f, 0.9f));
        main.gravityModifier = -0.015f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 500;
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = radius;
        sh.scale = new Vector3(1f, 1f, 0.12f);   // a flat disc in the portal plane
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (moteMat != null) rend.sharedMaterial = moteMat;
        ps.Play();
        return ps;
    }

    void Update()
    {
        t += Time.deltaTime;
        phase += spinRadPerSec * Time.deltaTime;
        Apply();
    }

    void Apply()
    {
        float open = Mathf.SmoothStep(0f, 1f, t / openSeconds);
        float d = Mathf.Clamp01((t - openSeconds - holdSeconds) / dissolveSeconds);
        Dissolve = Mathf.SmoothStep(0f, 1f, d);
        if (mat != null)
        {
            mat.SetFloat("_Phase", phase);
            mat.SetFloat("_Open", 0.95f * open);
            mat.SetFloat("_Dissolve", Dissolve);
            mat.SetFloat("_Alpha", 1f - Mathf.SmoothStep(0.75f, 1f, d));
        }
        if (motes != null)
        {
            var em = motes.emission;
            // A few motes while open, a steady stream while dissolving, none after.
            em.rateOverTime = d <= 0f ? 6f * open : (d < 1f ? 90f * (1f - d * 0.6f) : 0f);
        }
        if (d >= 1f && !stopped)
        {
            stopped = true;
            Destroy(gameObject, 3.5f); // let the last motes fade out
        }
    }

    void OnDestroy() { if (mat != null) DestroySafe(mat); }
    static void DestroySafe(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
}
