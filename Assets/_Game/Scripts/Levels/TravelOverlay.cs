using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The full-screen "travelling" transition of the level flow: a slow swirl that grows from the centre of the screen
/// over a dark backdrop, keeps turning while the next place loads, then fades away.
///
/// Photosensitivity rules (hard): no flashes, no strobing, no fast cuts. Every value here changes slowly and in one
/// direction per phase (smoothstep over >= 1.5 s), the spin is ~0.1 turn per second, the colours are dim and the
/// brightest moment is the plain swirl, never a white frame.
/// One per machine, created on demand (DontDestroyOnLoad), local only.
/// </summary>
public class TravelOverlay : MonoBehaviour
{
    static TravelOverlay instance;

    RawImage backdrop, swirl;
    Material mat;
    float phase;
    float coverage;          // 0 = clear, 1 = covered
    const float SpinRadPerSec = 0.65f;

    public float Coverage => coverage;

    public static TravelOverlay Get(Material swirlMaterial)
    {
        if (instance != null) return instance;
        var go = new GameObject("TravelOverlay");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<TravelOverlay>();
        instance.Build(swirlMaterial);
        return instance;
    }

    void Build(Material swirlMaterial)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900; // above HUD and pause menu
        gameObject.AddComponent<CanvasScaler>();

        backdrop = MakeImage("Backdrop");
        backdrop.color = new Color(0.015f, 0.02f, 0.04f, 0f);

        swirl = MakeImage("Swirl");
        if (swirlMaterial != null)
        {
            mat = new Material(swirlMaterial) { name = "TravelSwirl (instance)" };
            mat.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
            swirl.material = mat;
        }
        swirl.color = Color.white;
        Apply();
    }

    RawImage MakeImage(string n)
    {
        var go = new GameObject(n, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<RawImage>();
        img.raycastTarget = false;
        return img;
    }

    void Update()
    {
        phase += SpinRadPerSec * Time.unscaledDeltaTime;
        if (phase > 1000f) phase -= 1000f;
        Apply();
    }

    void Apply()
    {
        bool visible = coverage > 0.001f;
        if (backdrop.enabled != visible) { backdrop.enabled = visible; swirl.enabled = visible && mat != null; }
        // Backdrop lags the swirl: the swirl opens first, the dark fills in behind it.
        var c = backdrop.color; c.a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, coverage)); backdrop.color = c;
        if (mat == null) return;
        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.7778f;
        mat.SetFloat("_Aspect", aspect);
        mat.SetFloat("_Phase", phase);
        // Radius needed to cover the corners: sqrt(aspect^2 + 1) in the shader's units, plus the soft edge.
        float full = Mathf.Sqrt(aspect * aspect + 1f) / (1f - 0.3f);
        mat.SetFloat("_Open", Mathf.Lerp(0.02f, full, coverage));
        mat.SetFloat("_Alpha", Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(coverage * 1.6f)));
    }

    /// <summary>Swirl in until the screen is covered. Slow: never shorter than 1 s.</summary>
    public IEnumerator Cover(float seconds) { yield return Animate(1f, Mathf.Max(1f, seconds)); }

    /// <summary>Swirl out until the view is clear. Slow: never shorter than 1 s.</summary>
    public IEnumerator Uncover(float seconds) { yield return Animate(0f, Mathf.Max(1f, seconds)); }

    /// <summary>Editor/test: set the coverage directly (0..1).</summary>
    public void SetCoverage(float c) { coverage = Mathf.Clamp01(c); Apply(); }

    IEnumerator Animate(float to, float seconds)
    {
        float from = coverage, t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / seconds);
            coverage = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            Apply();
            yield return null;
        }
    }
}
