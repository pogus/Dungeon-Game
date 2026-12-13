using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The one settings page, shared by the main menu and the in-game pause menu. Built in code from the menu art so
/// both places always look and behave the same. Changes apply at once and are saved.
/// </summary>
public sealed class SettingsScreen : MonoBehaviour
{
    private static SettingsScreen instance;
    private static int closedFrame = -1;

    /// <summary>True while the page is up, and for the frame it closed (so one Esc press does only one thing).</summary>
    public static bool IsOpen => instance || closedFrame == Time.frameCount;

    private static readonly Color Cream = new(1f, 0.937f, 0.788f, 1f);
    private static readonly Color Gold = new(0.95f, 0.78f, 0.42f, 1f);
    private static readonly Color Jade = new(0.42f, 0.78f, 0.60f, 1f);
    private static readonly Color Dark = new(0.04f, 0.05f, 0.04f, 0.85f);

    private SettingsSkin skin;
    private Action closed;
    private readonly List<Action> refresh = new();

    public static void Open(Action onClose = null)
    {
        if (instance) return;
        var go = new GameObject("Settings Screen", typeof(RectTransform));
        instance = go.AddComponent<SettingsScreen>();
        instance.closed = onClose;
        instance.Build();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
    }

    private void Close()
    {
        PlayerPrefs.Save();
        closedFrame = Time.frameCount;
        instance = null;
        Destroy(gameObject);
        closed?.Invoke();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ── Layout ─────────────────────────────────────────────────────────────

    private void Build()
    {
        skin = Resources.Load<SettingsSkin>("SettingsSkin");
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        gameObject.AddComponent<GraphicRaycaster>();

        var shade = Box(transform, "Shade", null, new Color(0.02f, 0.03f, 0.02f, 0.95f), Vector2.zero, Vector2.zero);
        shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one;
        var panel = Box(transform, "Panel", skin ? skin.frame : null, Color.white, Vector2.zero, new Vector2(1640, 940));

        Text(panel, "SETTINGS", new Vector2(0, 285), new Vector2(700, 70), 56, Gold, TextAlignmentOptions.Center);
        Display(panel, -385);
        Graphics(panel, 385);
        Button(panel, "Back", skin ? skin.back : null, new Vector2(0, -388), new Vector2(300, 82), 32, Close);
        Refresh();
    }

    private void Display(RectTransform panel, float x)
    {
        Heading(panel, "DISPLAY", x, 222);
        Choice(panel, x, 160, "Screen", () => Screen.fullScreen ? "Fullscreen" : "Windowed", _ => ToggleFullscreen());
        Choice(panel, x, 94, "Resolution", () => $"{Screen.width} x {Screen.height}", StepResolution);
        Toggle(panel, x, 28, "VSync", GameSettings.VSync);
        Choice(panel, x, -38, "FPS limit",
            () => (int)GameSettings.Get(GameSettings.FpsLimit) is var f && f > 0 ? f.ToString() : "Unlimited",
            d => Cycle(GameSettings.FpsLimit, GameSettings.FpsLimits.Select(v => (float)v).ToArray(), d));
        Toggle(panel, x, -104, "Show FPS", GameSettings.ShowFps);

        Heading(panel, "SOUND", x, -170);
        Slide(panel, x, -234, "Volume", GameSettings.Volume, 0f, 1f, v => Mathf.RoundToInt(v * 100) + "%");
    }

    private void Graphics(RectTransform panel, float x)
    {
        Heading(panel, "GRAPHICS", x, 222);
        Choice(panel, x, 160, "Quality", PresetName, StepPreset);
        Slide(panel, x, 94, "Render scale", GameSettings.RenderScale, 0.25f, 1f, v => Mathf.RoundToInt(v * 100) + "%");
        Slide(panel, x, 28, "Shadow distance", GameSettings.ShadowDistance, 0f, 200f, v => Mathf.RoundToInt(v).ToString());
        Choice(panel, x, -38, "Shadow detail",
            () => (int)GameSettings.Get(GameSettings.Cascades) switch { 4 => "High", 2 => "Medium", _ => "Low" },
            d => Cycle(GameSettings.Cascades, new float[] { 1, 2, 4 }, d));
        Choice(panel, x, -104, "Anti-aliasing",
            () => (int)GameSettings.Get(GameSettings.AntiAliasing) is var m && m > 1 ? m + "x" : "Off",
            d => Cycle(GameSettings.AntiAliasing, new float[] { 1, 2, 4 }, d));
        Toggle(panel, x, -170, "Effects", GameSettings.PostEffects);
        Slide(panel, x, -236, "Detail distance", GameSettings.LodBias, 0.25f, 2f, v => Mathf.RoundToInt(v * 100) + "%");
    }

    // ── Values ─────────────────────────────────────────────────────────────

    private static void ToggleFullscreen()
    {
        if (Screen.fullScreen) Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
        else
        {
            var native = Screen.currentResolution;
            Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
        }
    }

    private static void StepResolution(int direction)
    {
        var sizes = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height))
            .Where(s => s.x >= 1024).Distinct().OrderBy(s => s.x).ThenBy(s => s.y).ToList();
        if (sizes.Count == 0) return;
        int at = sizes.FindIndex(s => s.x >= Screen.width && s.y >= Screen.height);
        var next = sizes[Mathf.Clamp((at < 0 ? sizes.Count - 1 : at) + direction, 0, sizes.Count - 1)];
        Screen.SetResolution(next.x, next.y, Screen.fullScreenMode);
    }

    private static void Cycle(string key, float[] values, int direction)
    {
        float now = GameSettings.Get(key);
        int at = Array.FindIndex(values, v => Mathf.Approximately(v, now));
        GameSettings.Set(key, values[((at < 0 ? 0 : at + direction) + values.Length) % values.Length]);
    }

    // Order: render scale, shadow distance, cascades, anti-aliasing, effects, detail distance.
    private static readonly string[] PresetKeys = { GameSettings.RenderScale, GameSettings.ShadowDistance,
        GameSettings.Cascades, GameSettings.AntiAliasing, GameSettings.PostEffects, GameSettings.LodBias };
    private static readonly string[] PresetNames = { "Very low", "Low", "Medium", "High" };
    private static readonly float[][] Presets =
    {
        new[] { 0.5f, 0f, 1f, 1f, 0f, 0.5f },
        new[] { 0.75f, 40f, 1f, 1f, 1f, 0.75f },
        new[] { 1f, 80f, 2f, 2f, 1f, 1f },
        new[] { 1f, 150f, 4f, 4f, 1f, 2f }
    };

    private static int PresetIndex() => Array.FindIndex(Presets,
        p => p.Select((v, i) => Mathf.Abs(GameSettings.Get(PresetKeys[i]) - v) < 0.01f).All(same => same));

    private static string PresetName() => PresetIndex() is var i && i >= 0 ? PresetNames[i] : "Custom";

    private static void StepPreset(int direction)
    {
        int at = PresetIndex();
        int next = at < 0 ? 2 : Mathf.Clamp(at + direction, 0, Presets.Length - 1);
        for (int i = 0; i < PresetKeys.Length; i++) GameSettings.Set(PresetKeys[i], Presets[next][i]);
    }

    private void Refresh()
    {
        foreach (var update in refresh) update();
    }

    private void LateUpdate() => Refresh(); // resolution changes land a frame later

    // ── Pieces ─────────────────────────────────────────────────────────────

    private void Heading(RectTransform panel, string title, float x, float y) =>
        Text(panel, title, new Vector2(x, y), new Vector2(600, 56), 36, Gold, TextAlignmentOptions.Center);

    private RectTransform Row(RectTransform panel, float x, float y, string label)
    {
        var row = Box(panel, label, skin ? skin.plaque : null, Color.white, new Vector2(x, y), new Vector2(700, 64));
        Text(row, label, new Vector2(-165, 0), new Vector2(240, 50), 27, Cream, TextAlignmentOptions.Left);
        return row;
    }

    private void Choice(RectTransform panel, float x, float y, string label, Func<string> value, Action<int> step)
    {
        var row = Row(panel, x, y, label);
        var text = Text(row, "", new Vector2(150, 0), new Vector2(220, 50), 27, Cream, TextAlignmentOptions.Center);
        Button(row, "<", skin ? skin.step : null, new Vector2(12, 0), new Vector2(52, 48), 28, () => { step(-1); Refresh(); });
        Button(row, ">", skin ? skin.step : null, new Vector2(294, 0), new Vector2(52, 48), 28, () => { step(1); Refresh(); });
        refresh.Add(() => text.text = value());
    }

    private void Toggle(RectTransform panel, float x, float y, string label, string key) =>
        Choice(panel, x, y, label, () => GameSettings.Get(key) > 0 ? "On" : "Off",
            _ => GameSettings.Set(key, GameSettings.Get(key) > 0 ? 0 : 1));

    private void Slide(RectTransform panel, float x, float y, string label, string key, float min, float max,
        Func<float, string> format)
    {
        var row = Row(panel, x, y, label);
        var text = Text(row, "", new Vector2(272, 0), new Vector2(100, 50), 25, Cream, TextAlignmentOptions.Center);

        var root = Box(row, "Slider", null, Color.clear, new Vector2(90, 0), new Vector2(250, 40));
        var track = Box(root, "Track", null, Dark, Vector2.zero, new Vector2(250, 12));
        track.GetComponent<Image>().raycastTarget = false;
        var fillArea = Area(root, "Fill Area", new Vector2(0, 14), new Vector2(0, -14));
        var fill = Box(fillArea, "Fill", null, Jade, Vector2.zero, Vector2.zero);
        var handleArea = Area(root, "Handle Area", new Vector2(10, 0), new Vector2(-10, 0));
        var handle = Box(handleArea, "Handle", skin ? skin.step : null, Color.white, Vector2.zero, new Vector2(30, 0));

        var slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.minValue = min;
        slider.maxValue = max;
        fill.sizeDelta = Vector2.zero;
        handle.sizeDelta = new Vector2(30, 0);
        slider.SetValueWithoutNotify(GameSettings.Get(key));
        slider.onValueChanged.AddListener(v => { GameSettings.Set(key, v); Refresh(); });

        refresh.Add(() =>
        {
            slider.SetValueWithoutNotify(GameSettings.Get(key));
            text.text = format(GameSettings.Get(key));
        });
    }

    private static RectTransform Area(RectTransform parent, string name, Vector2 offsetMin, Vector2 offsetMax)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = offsetMin; rect.offsetMax = offsetMax;
        return rect;
    }

    private static RectTransform Box(Transform parent, string name, Sprite sprite, Color color, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.type = sprite && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        return rect;
    }

    private TMP_Text Text(RectTransform parent, string content, Vector2 position, Vector2 size, float fontSize,
        Color color, TextAlignmentOptions align)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var text = go.GetComponent<TextMeshProUGUI>();
        if (skin && skin.font) text.font = skin.font;
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = align;
        text.raycastTarget = false;
        return text;
    }

    private void Button(RectTransform parent, string label, Sprite sprite, Vector2 position, Vector2 size,
        float fontSize, Action action)
    {
        var rect = Box(parent, label, sprite, Color.white, position, size);
        var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        var colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.88f, 0.62f, 1f);
        colors.pressedColor = new Color(0.75f, 0.66f, 0.46f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.12f;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => action());
        Text(rect, label, Vector2.zero, size, fontSize, Cream, TextAlignmentOptions.Center);
    }

    // ── Main menu entry ────────────────────────────────────────────────────

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= AddMainMenuButton;
        SceneManager.sceneLoaded += AddMainMenuButton;
    }

    private static void AddMainMenuButton(Scene scene, LoadSceneMode mode)
    {
        var menu = FindAnyObjectByType<PurrLobby.MainMenuView>(FindObjectsInactive.Include);
        if (!menu || menu.transform.Find("Settings")) return;
        var template = menu.transform.Find("Browse") as RectTransform;
        if (!template) return;

        var copy = Instantiate(template, menu.transform);
        copy.name = "Settings";
        var button = copy.GetComponent<UnityEngine.UI.Button>();
        button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
        button.onClick.AddListener(() => Open());
        var label = copy.GetComponentInChildren<TMP_Text>();
        if (label) label.text = "Settings";
        // Bottom-right corner, clear of the centred play buttons.
        copy.anchorMin = copy.anchorMax = copy.pivot = new Vector2(1f, 0f);
        copy.anchoredPosition = new Vector2(-60f, 50f);
        copy.sizeDelta = template.rect.size * 0.8f;
    }
}
