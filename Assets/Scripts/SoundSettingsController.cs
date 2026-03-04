using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sound settings panel with Master, Music, and Ambient volume sliders.
/// Values are saved to PlayerPrefs. The static properties can be read by
/// an audio manager to drive AudioMixer group volumes when one is added.
/// </summary>
public class SoundSettingsController : MonoBehaviour
{
    private const string PrefMaster  = "Vol_Master";
    private const string PrefMusic   = "Vol_Music";
    private const string PrefAmbient = "Vol_Ambient";

    [Header("Master Volume")]
    [SerializeField] private Slider masterSlider;
    [SerializeField] private Text   masterValue;

    [Header("Music Volume")]
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Text   musicValue;

    [Header("Ambient / Environment Volume")]
    [SerializeField] private Slider ambientSlider;
    [SerializeField] private Text   ambientValue;

    // ── Public accessors for a future audio manager ───────────────────────────
    public static float MasterVolume  { get; private set; } = 1f;
    public static float MusicVolume   { get; private set; } = 1f;
    public static float AmbientVolume { get; private set; } = 1f;

    private void Awake()
    {
        masterSlider?.onValueChanged.AddListener(OnMasterChanged);
        musicSlider?.onValueChanged.AddListener(OnMusicChanged);
        ambientSlider?.onValueChanged.AddListener(OnAmbientChanged);
    }

    private void OnEnable()
    {
        float master  = PlayerPrefs.GetFloat(PrefMaster,  1f);
        float music   = PlayerPrefs.GetFloat(PrefMusic,   1f);
        float ambient = PlayerPrefs.GetFloat(PrefAmbient, 1f);

        SetSliderSilent(masterSlider,  master);
        SetSliderSilent(musicSlider,   music);
        SetSliderSilent(ambientSlider, ambient);

        ApplyMaster(master);
        ApplyMusic(music);
        ApplyAmbient(ambient);

        SetText(masterValue,  Pct(master));
        SetText(musicValue,   Pct(music));
        SetText(ambientValue, Pct(ambient));
    }

    // ── Callbacks ─────────────────────────────────────────────────────────────

    private void OnMasterChanged(float value)
    {
        ApplyMaster(value);
        PlayerPrefs.SetFloat(PrefMaster, value);
        SetText(masterValue, Pct(value));
    }

    private void OnMusicChanged(float value)
    {
        ApplyMusic(value);
        PlayerPrefs.SetFloat(PrefMusic, value);
        SetText(musicValue, Pct(value));
    }

    private void OnAmbientChanged(float value)
    {
        ApplyAmbient(value);
        PlayerPrefs.SetFloat(PrefAmbient, value);
        SetText(ambientValue, Pct(value));
    }

    // ── Apply ─────────────────────────────────────────────────────────────────

    private static void ApplyMaster(float value)
    {
        MasterVolume = value;
        AudioListener.volume = value;
    }

    private static void ApplyMusic(float value)
    {
        MusicVolume = value;
        // Wire to AudioMixer or music AudioSource when audio manager is added.
    }

    private static void ApplyAmbient(float value)
    {
        AmbientVolume = value;
        // Wire to AudioMixer or ambient AudioSource when audio manager is added.
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void SetSliderSilent(Slider slider, float value)
    {
        if (slider == null) return;
        slider.onValueChanged.RemoveAllListeners();
        slider.value = value;
        if (slider == masterSlider)  slider.onValueChanged.AddListener(OnMasterChanged);
        if (slider == musicSlider)   slider.onValueChanged.AddListener(OnMusicChanged);
        if (slider == ambientSlider) slider.onValueChanged.AddListener(OnAmbientChanged);
    }

    private static void SetText(Text label, string text) { if (label != null) label.text = text; }
    private static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";
}
