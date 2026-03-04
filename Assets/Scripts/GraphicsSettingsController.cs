using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Manages graphics presets and individual settings, writing directly to the active
/// UniversalRenderPipelineAsset and QualitySettings. Sliders are individually adjustable.
/// Shadow Cascades and Anti-Aliasing use button groups instead of dropdowns.
/// </summary>
public class GraphicsSettingsController : MonoBehaviour
{
    // ── Preset buttons ────────────────────────────────────────────────────────
    [Header("Presets")]
    [SerializeField] private Button ultraLowButton;
    [SerializeField] private Button lowButton;
    [SerializeField] private Button mediumButton;
    [SerializeField] private Button highButton;

    // ── Individual controls ───────────────────────────────────────────────────
    [Header("Render Scale  (0.25 – 1.0)")]
    [SerializeField] private Slider renderScaleSlider;
    [SerializeField] private Text   renderScaleValue;

    [Header("Shadow Distance  (0 – 200)")]
    [SerializeField] private Slider shadowDistanceSlider;
    [SerializeField] private Text   shadowDistanceValue;

    [Header("Shadow Cascades  — buttons: None / 2 / 4")]
    [SerializeField] private Button cascadeNoneButton;
    [SerializeField] private Button cascade2Button;
    [SerializeField] private Button cascade4Button;

    [Header("Anti-Aliasing  — buttons: Off / 2x / 4x")]
    [SerializeField] private Button aaOffButton;
    [SerializeField] private Button aa2xButton;
    [SerializeField] private Button aa4xButton;

    [Header("VSync")]
    [SerializeField] private Toggle vSyncToggle;

    [Header("Post Processing")]
    [SerializeField] private Toggle postProcessingToggle;

    [Header("FPS Limit  — buttons: 30 / 60 / 120 / Unlimited")]
    [SerializeField] private Button fpsLimit30Button;
    [SerializeField] private Button fpsLimit60Button;
    [SerializeField] private Button fpsLimit120Button;
    [SerializeField] private Button fpsLimitUnlimitedButton;

    [Header("LOD Detail  (0.25 – 2.0)")]
    [SerializeField] private Slider lodBiasSlider;
    [SerializeField] private Text   lodBiasValue;

    // ── Preset definitions ────────────────────────────────────────────────────
    private struct Preset
    {
        public float renderScale;
        public float shadowDistance;
        public int   cascadeIndex;  // 0=1 cascade, 1=2, 2=4
        public int   aaIndex;       // 0=Off, 1=2x, 2=4x
        public bool  vSync;
        public bool  postProcess;
        public int   fpsIndex;      // 0=30, 1=60, 2=120, 3=Unlimited
        public float lodBias;
    }

    private static readonly Preset PresetUltraLow = new Preset
    { renderScale = 0.25f, shadowDistance = 0f,   cascadeIndex = 0, aaIndex = 0, vSync = false, postProcess = false, fpsIndex = 0, lodBias = 0.25f };
    private static readonly Preset PresetLow = new Preset
    { renderScale = 0.5f,  shadowDistance = 20f,  cascadeIndex = 0, aaIndex = 0, vSync = false, postProcess = false, fpsIndex = 1, lodBias = 0.5f  };
    private static readonly Preset PresetMedium = new Preset
    { renderScale = 0.75f, shadowDistance = 60f,  cascadeIndex = 1, aaIndex = 1, vSync = true,  postProcess = true,  fpsIndex = 2, lodBias = 1f    };
    private static readonly Preset PresetHigh = new Preset
    { renderScale = 1.0f,  shadowDistance = 150f, cascadeIndex = 2, aaIndex = 2, vSync = true,  postProcess = true,  fpsIndex = 3, lodBias = 2f    };

    private static readonly int[] CascadeCounts = { 1, 2, 4 };
    private static readonly int[] MSAACounts    = { 1, 2, 4 };
    private static readonly int[] FPSLimits     = { 30, 60, 120, -1 }; // -1 = unlimited

    private static readonly Color ButtonActive   = new Color(0.25f, 0.55f, 1.00f);
    private static readonly Color ButtonInactive = new Color(0.15f, 0.15f, 0.22f);

    private UniversalRenderPipelineAsset urpAsset;

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    private void Awake()
    {
        urpAsset = (QualitySettings.renderPipeline as UniversalRenderPipelineAsset)
                ?? (GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset);

        if (urpAsset == null)
            Debug.LogWarning("[Graphics] No UniversalRenderPipelineAsset found.");

        ultraLowButton?.onClick.AddListener(() => ApplyPreset(PresetUltraLow));
        lowButton?.onClick.AddListener(()      => ApplyPreset(PresetLow));
        mediumButton?.onClick.AddListener(()   => ApplyPreset(PresetMedium));
        highButton?.onClick.AddListener(()     => ApplyPreset(PresetHigh));

        cascadeNoneButton?.onClick.AddListener(() => ApplyCascade(0));
        cascade2Button?.onClick.AddListener(()    => ApplyCascade(1));
        cascade4Button?.onClick.AddListener(()    => ApplyCascade(2));

        aaOffButton?.onClick.AddListener(() => ApplyAA(0));
        aa2xButton?.onClick.AddListener(()  => ApplyAA(1));
        aa4xButton?.onClick.AddListener(()  => ApplyAA(2));

        fpsLimit30Button?.onClick.AddListener(()        => ApplyFPS(0));
        fpsLimit60Button?.onClick.AddListener(()        => ApplyFPS(1));
        fpsLimit120Button?.onClick.AddListener(()       => ApplyFPS(2));
        fpsLimitUnlimitedButton?.onClick.AddListener(() => ApplyFPS(3));

        renderScaleSlider?.onValueChanged.AddListener(OnRenderScaleChanged);
        shadowDistanceSlider?.onValueChanged.AddListener(OnShadowDistanceChanged);
        lodBiasSlider?.onValueChanged.AddListener(OnLODBiasChanged);
        vSyncToggle?.onValueChanged.AddListener(OnVSyncChanged);
        postProcessingToggle?.onValueChanged.AddListener(OnPostProcessingChanged);
    }

    private void OnEnable() => LoadCurrentSettings();

    // ── Load ─────────────────────────────────────────────────────────────────

    private void LoadCurrentSettings()
    {
        if (urpAsset == null) return;

        SuppressSliderCallbacks(true);

        if (renderScaleSlider != null)
        {
            renderScaleSlider.value = urpAsset.renderScale;
            SetText(renderScaleValue, FormatPct(urpAsset.renderScale));
        }
        if (shadowDistanceSlider != null)
        {
            shadowDistanceSlider.value = urpAsset.shadowDistance;
            SetText(shadowDistanceValue, Mathf.RoundToInt(urpAsset.shadowDistance).ToString());
        }

        ApplyCascadeVisual(CascadeToIndex(urpAsset.shadowCascadeCount));
        ApplyAAVisual(MSAAToIndex(urpAsset.msaaSampleCount));

        if (lodBiasSlider != null)
        {
            lodBiasSlider.value = QualitySettings.lodBias;
            SetText(lodBiasValue, QualitySettings.lodBias.ToString("F2"));
        }

        ApplyFPSVisual(FPSToIndex(Application.targetFrameRate));

        if (vSyncToggle != null) vSyncToggle.isOn = QualitySettings.vSyncCount > 0;
        if (postProcessingToggle != null) postProcessingToggle.isOn = GetPostFXState();

        SuppressSliderCallbacks(false);
    }

    // ── Preset ────────────────────────────────────────────────────────────────

    private void ApplyPreset(Preset p)
    {
        if (renderScaleSlider != null)    renderScaleSlider.value    = p.renderScale;
        if (shadowDistanceSlider != null) shadowDistanceSlider.value = p.shadowDistance;
        ApplyCascade(p.cascadeIndex);
        ApplyAA(p.aaIndex);
        ApplyFPS(p.fpsIndex);
        if (lodBiasSlider != null)      lodBiasSlider.value      = p.lodBias;
        if (vSyncToggle != null)          vSyncToggle.isOn          = p.vSync;
        if (postProcessingToggle != null) postProcessingToggle.isOn = p.postProcess;
    }

    // ── Button group handlers ─────────────────────────────────────────────────

    private void ApplyCascade(int index)
    {
        if (urpAsset != null && index < CascadeCounts.Length)
            urpAsset.shadowCascadeCount = CascadeCounts[index];
        ApplyCascadeVisual(index);
    }

    private void ApplyAA(int index)
    {
        if (urpAsset != null && index < MSAACounts.Length)
            urpAsset.msaaSampleCount = MSAACounts[index];
        ApplyAAVisual(index);
    }

    private void ApplyCascadeVisual(int index) =>
        HighlightGroup(index, cascadeNoneButton, cascade2Button, cascade4Button);

    private void ApplyAAVisual(int index) =>
        HighlightGroup(index, aaOffButton, aa2xButton, aa4xButton);

    private static void HighlightGroup(int selectedIndex, params Button[] buttons)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null) continue;
            Image img = buttons[i].GetComponent<Image>();
            if (img != null) img.color = i == selectedIndex ? ButtonActive : ButtonInactive;
        }
    }

    // ── Slider callbacks ──────────────────────────────────────────────────────

    private void ApplyFPS(int index)
    {
        int limit = index < FPSLimits.Length ? FPSLimits[index] : -1;
        Application.targetFrameRate = limit;
        ApplyFPSVisual(index);
    }

    private void ApplyFPSVisual(int index) =>
        HighlightGroup(index, fpsLimit30Button, fpsLimit60Button, fpsLimit120Button, fpsLimitUnlimitedButton);

    private void OnLODBiasChanged(float value)
    {
        QualitySettings.lodBias = value;
        SetText(lodBiasValue, value.ToString("F2"));
    }

    private void OnRenderScaleChanged(float value)
    {
        if (urpAsset != null) urpAsset.renderScale = value;
        SetText(renderScaleValue, FormatPct(value));
    }

    private void OnShadowDistanceChanged(float value)
    {
        if (urpAsset != null) urpAsset.shadowDistance = value;
        SetText(shadowDistanceValue, Mathf.RoundToInt(value).ToString());
    }

    private void OnVSyncChanged(bool value) => QualitySettings.vSyncCount = value ? 1 : 0;

    private void OnPostProcessingChanged(bool value)
    {
        var cam = Camera.main;
        if (cam == null) return;
        var data = cam.GetComponent<UniversalAdditionalCameraData>();
        if (data != null) data.renderPostProcessing = value;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string FormatPct(float v) => (v * 100f).ToString("F0") + "%";
    private static void   SetText(Text t, string s) { if (t != null) t.text = s; }
    private static int    CascadeToIndex(int c) => c switch { 2 => 1, 4 => 2, _ => 0 };
    private static int    MSAAToIndex(int m)    => m switch { 2 => 1, 4 => 2, _ => 0 };

    private static int FPSToIndex(int fps)
    {
        if (fps == 30)  return 0;
        if (fps == 60)  return 1;
        if (fps == 120) return 2;
        return 3; // unlimited or anything else
    }

    private static bool GetPostFXState()
    {
        var cam = Camera.main;
        if (cam == null) return true;
        var d = cam.GetComponent<UniversalAdditionalCameraData>();
        return d == null || d.renderPostProcessing;
    }

    private void SuppressSliderCallbacks(bool suppress)
    {
        if (suppress)
        {
            renderScaleSlider?.onValueChanged.RemoveListener(OnRenderScaleChanged);
            shadowDistanceSlider?.onValueChanged.RemoveListener(OnShadowDistanceChanged);
            lodBiasSlider?.onValueChanged.RemoveListener(OnLODBiasChanged);
            vSyncToggle?.onValueChanged.RemoveListener(OnVSyncChanged);
            postProcessingToggle?.onValueChanged.RemoveListener(OnPostProcessingChanged);
        }
        else
        {
            renderScaleSlider?.onValueChanged.AddListener(OnRenderScaleChanged);
            shadowDistanceSlider?.onValueChanged.AddListener(OnShadowDistanceChanged);
            lodBiasSlider?.onValueChanged.AddListener(OnLODBiasChanged);
            vSyncToggle?.onValueChanged.AddListener(OnVSyncChanged);
            postProcessingToggle?.onValueChanged.AddListener(OnPostProcessingChanged);
        }
    }
}
