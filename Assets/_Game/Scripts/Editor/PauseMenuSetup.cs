using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.Events;

/// <summary>
/// Builds the full PauseMenu prefab including the Options panel with Graphics and Sound tabs.
/// Run via Tools → Setup Pause Menu Prefab.
/// </summary>
public class PauseMenuSetup : MonoBehaviour
{
    private const string PrefabPath = "Assets/_Game/Prefabs/UI/PauseMenu.prefab";

    private static readonly Vector2 ButtonSize   = new Vector2(280, 65);
    private static readonly float   ButtonSpacing = 85f;

    [MenuItem("Tools/Setup Pause Menu Prefab")]
    public static void SetupPauseMenuPrefab()
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (asset == null)
        {
            GameObject temp = new GameObject("PauseMenu");
            PrefabUtility.SaveAsPrefabAsset(temp, PrefabPath);
            DestroyImmediate(temp);
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);

        // ── Root canvas ───────────────────────────────────────────────────────
        Canvas canvas = GetOrAdd<Canvas>(root);
        canvas.renderMode  = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = GetOrAdd<CanvasScaler>(root);
        scaler.uiScaleMode        = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode     = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight  = 0.5f;

        GetOrAdd<GraphicRaycaster>(root);

        PauseMenuController controller = GetOrAdd<PauseMenuController>(root);

        // ── Pause Panel ───────────────────────────────────────────────────────
        GameObject pausePanel = BuildPausePanel(root.transform, controller);
        controller.pauseMenuUI = pausePanel;

        // ── Options Panel ─────────────────────────────────────────────────────
        OptionsMenuController optionsController = BuildOptionsPanel(root.transform);
        SetSerializedField(controller, "optionsMenu", optionsController);

        // Wire Options button to OpenOptions
        Button optionsBtn = pausePanel.transform.Find("OptionsButton")?.GetComponent<Button>();
        if (optionsBtn != null)
        {
            optionsBtn.onClick.RemoveAllListeners();
            WireButton(optionsBtn, controller, nameof(PauseMenuController.OpenOptions));
        }

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.Refresh();
        Debug.Log($"[PauseMenuSetup] Prefab saved → {PrefabPath}");
    }

    // ── Pause Panel ───────────────────────────────────────────────────────────

    private static GameObject BuildPausePanel(Transform root, PauseMenuController controller)
    {
        GameObject panel = GetOrCreateChild(root, "Panel");
        SetFullscreen(panel);
        Image bg = GetOrAdd<Image>(panel);
        bg.color = new Color(0.05f, 0.05f, 0.10f, 0.88f);

        float top = ButtonSpacing * 1.5f;
        Button resume  = CreateButton(panel.transform, "ResumeButton",   "Resume",    new Vector2(0, top),                   new Color(0.15f, 0.55f, 0.25f));
        Button options = CreateButton(panel.transform, "OptionsButton",  "Options",   new Vector2(0, top - ButtonSpacing),   new Color(0.15f, 0.35f, 0.60f));
        Button menu    = CreateButton(panel.transform, "MainMenuButton", "Main Menu", new Vector2(0, top - ButtonSpacing*2), new Color(0.40f, 0.30f, 0.10f));
        Button exit    = CreateButton(panel.transform, "ExitGameButton", "Exit Game", new Vector2(0, top - ButtonSpacing*3), new Color(0.55f, 0.10f, 0.10f));

        WireButton(resume,  controller, nameof(PauseMenuController.ResumeGame));
        WireButton(options, controller, nameof(PauseMenuController.OpenOptions));
        WireButton(menu,    controller, nameof(PauseMenuController.GoToMainMenu));
        WireButton(exit,    controller, nameof(PauseMenuController.ExitGame));

        return panel;
    }

    // ── Options Panel ─────────────────────────────────────────────────────────

    private static OptionsMenuController BuildOptionsPanel(Transform root)
    {
        GameObject optPanel = GetOrCreateChild(root, "OptionsPanel");
        SetFullscreen(optPanel);
        Image optBg = GetOrAdd<Image>(optPanel);
        optBg.color = new Color(0.04f, 0.04f, 0.08f, 0.95f);

        OptionsMenuController optCtrl = GetOrAdd<OptionsMenuController>(optPanel);

        // Title
        CreateLabel(optPanel.transform, "Title", "OPTIONS", 36, new Vector2(0, 400), new Vector2(400, 60));

        // Tab Bar
        GameObject tabBar = GetOrCreateChild(optPanel.transform, "TabBar");
        RectTransform tabRT = GetOrAdd<RectTransform>(tabBar);
        tabRT.anchorMin = new Vector2(0.5f, 0.5f);
        tabRT.anchorMax = new Vector2(0.5f, 0.5f);
        tabRT.pivot     = new Vector2(0.5f, 0.5f);
        tabRT.sizeDelta = new Vector2(500, 55);
        tabRT.anchoredPosition = new Vector2(0, 320);

        Button graphicsTab = CreateTabButton(tabBar.transform, "GraphicsTabButton", "Graphics", new Vector2(-125, 0));
        Button soundTab    = CreateTabButton(tabBar.transform, "SoundTabButton",    "Sound",    new Vector2( 125, 0));

        // Content area
        GameObject content = GetOrCreateChild(optPanel.transform, "Content");
        RectTransform contentRT = GetOrAdd<RectTransform>(content);
        contentRT.anchorMin = new Vector2(0.5f, 0.5f);
        contentRT.anchorMax = new Vector2(0.5f, 0.5f);
        contentRT.pivot     = new Vector2(0.5f, 0.5f);
        contentRT.sizeDelta = new Vector2(700, 660);
        contentRT.anchoredPosition = new Vector2(0, -30);

        // Graphics Panel
        GraphicsSettingsController gfxCtrl = BuildGraphicsPanel(content.transform);

        // Sound Panel
        SoundSettingsController sndCtrl = BuildSoundPanel(content.transform);
        sndCtrl.gameObject.SetActive(false);

        // Back Button
        Button backBtn = CreateButton(optPanel.transform, "BackButton", "← Back",
            new Vector2(0, -420), new Color(0.20f, 0.20f, 0.25f));
        WireButton(backBtn, optCtrl, nameof(OptionsMenuController.GoBack));

        // Wire references via SerializedObject
        SetSerializedField(optCtrl, "graphicsPanel",    gfxCtrl.gameObject);
        SetSerializedField(optCtrl, "soundPanel",       sndCtrl.gameObject);
        SetSerializedField(optCtrl, "graphicsTabButton", graphicsTab);
        SetSerializedField(optCtrl, "soundTabButton",    soundTab);
        SetSerializedField(optCtrl, "backButton",        backBtn);

        optPanel.SetActive(false);
        return optCtrl;
    }

    // ── Graphics Panel ────────────────────────────────────────────────────────

    private static GraphicsSettingsController BuildGraphicsPanel(Transform content)
    {
        GameObject gfxPanel = GetOrCreateChild(content, "GraphicsPanel");
        SetFullscreenInParent(gfxPanel);
        GraphicsSettingsController gfxCtrl = GetOrAdd<GraphicsSettingsController>(gfxPanel);

        float rowY = 272f;
        const float rowStep = 62f;

        // Preset row — 4 buttons spread across the row
        GameObject presetRow = CreateRowContainer(gfxPanel.transform, "PresetRow", new Vector2(0, rowY));
        CreateSmallLabel(presetRow.transform, "PresetLabel", "Quality:", new Vector2(-260, 0));
        Button ultraLowBtn = CreatePresetButton(presetRow.transform, "UltraLowButton", "Ultra Low", new Vector2(-130, 0), new Color(0.30f, 0.10f, 0.10f));
        Button lowBtn      = CreatePresetButton(presetRow.transform, "LowButton",      "Low",       new Vector2( -43, 0), new Color(0.50f, 0.15f, 0.15f));
        Button medBtn      = CreatePresetButton(presetRow.transform, "MediumButton",   "Medium",    new Vector2(  44, 0), new Color(0.50f, 0.35f, 0.10f));
        Button highBtn     = CreatePresetButton(presetRow.transform, "HighButton",     "High",      new Vector2( 131, 0), new Color(0.15f, 0.45f, 0.15f));

        // Render Scale — min 0.25 to allow Ultra Low
        rowY -= rowStep;
        var (rsSlider, rsText) = CreateSliderRow(gfxPanel.transform, "RenderScaleRow", "Render Scale", new Vector2(0, rowY), 0.25f, 1f, 1f);

        // Shadow Distance
        rowY -= rowStep;
        var (sdSlider, sdText) = CreateSliderRow(gfxPanel.transform, "ShadowDistRow", "Shadow Distance", new Vector2(0, rowY), 0f, 200f, 150f);

        // Shadow Cascades — button group
        rowY -= rowStep;
        Button[] cascBtns = CreateOptionGroupRow(gfxPanel.transform, "ShadowCascRow", "Shadow Cascades",
            new Vector2(0, rowY), new[] { "None", "2", "4" });

        // Anti-Aliasing — button group
        rowY -= rowStep;
        Button[] aaBtns = CreateOptionGroupRow(gfxPanel.transform, "AntiAliasingRow", "Anti-Aliasing",
            new Vector2(0, rowY), new[] { "Off", "2x", "4x" });

        // VSync
        rowY -= rowStep;
        Toggle vsync = CreateToggleRow(gfxPanel.transform, "VSyncRow", "VSync", new Vector2(0, rowY));

        // Post Processing
        rowY -= rowStep;
        Toggle postFx = CreateToggleRow(gfxPanel.transform, "PostProcessRow", "Post Processing", new Vector2(0, rowY));

        // FPS Limit — button group: 30 / 60 / 120 / Unlimited
        rowY -= rowStep;
        Button[] fpsBtns = CreateOptionGroupRow(gfxPanel.transform, "FPSLimitRow", "FPS Limit",
            new Vector2(0, rowY), new[] { "30", "60", "120", "∞" });

        // LOD Bias — slider: lower = simpler geometry at distance
        rowY -= rowStep;
        var (lodSlider, lodText) = CreateSliderRow(gfxPanel.transform, "LODBiasRow", "LOD Detail", new Vector2(0, rowY), 0.25f, 2f, 1f);

        // Wire serialized fields
        SetSerializedField(gfxCtrl, "ultraLowButton",         ultraLowBtn);
        SetSerializedField(gfxCtrl, "lowButton",              lowBtn);
        SetSerializedField(gfxCtrl, "mediumButton",           medBtn);
        SetSerializedField(gfxCtrl, "highButton",             highBtn);
        SetSerializedField(gfxCtrl, "renderScaleSlider",      rsSlider);
        SetSerializedField(gfxCtrl, "renderScaleValue",       rsText);
        SetSerializedField(gfxCtrl, "shadowDistanceSlider",   sdSlider);
        SetSerializedField(gfxCtrl, "shadowDistanceValue",    sdText);
        SetSerializedField(gfxCtrl, "cascadeNoneButton",      cascBtns[0]);
        SetSerializedField(gfxCtrl, "cascade2Button",         cascBtns[1]);
        SetSerializedField(gfxCtrl, "cascade4Button",         cascBtns[2]);
        SetSerializedField(gfxCtrl, "aaOffButton",            aaBtns[0]);
        SetSerializedField(gfxCtrl, "aa2xButton",             aaBtns[1]);
        SetSerializedField(gfxCtrl, "aa4xButton",             aaBtns[2]);
        SetSerializedField(gfxCtrl, "vSyncToggle",            vsync);
        SetSerializedField(gfxCtrl, "postProcessingToggle",   postFx);
        SetSerializedField(gfxCtrl, "fpsLimitUnlimitedButton", fpsBtns[3]);
        SetSerializedField(gfxCtrl, "fpsLimit30Button",       fpsBtns[0]);
        SetSerializedField(gfxCtrl, "fpsLimit60Button",       fpsBtns[1]);
        SetSerializedField(gfxCtrl, "fpsLimit120Button",      fpsBtns[2]);
        SetSerializedField(gfxCtrl, "lodBiasSlider",          lodSlider);
        SetSerializedField(gfxCtrl, "lodBiasValue",           lodText);

        return gfxCtrl;
    }

    // ── Sound Panel ───────────────────────────────────────────────────────────

    private static SoundSettingsController BuildSoundPanel(Transform content)
    {
        GameObject sndPanel = GetOrCreateChild(content, "SoundPanel");
        SetFullscreenInParent(sndPanel);
        SoundSettingsController sndCtrl = GetOrAdd<SoundSettingsController>(sndPanel);

        float rowY = 80f;
        const float step = 70f;

        var (masterSlider, masterText)   = CreateSliderRow(sndPanel.transform, "MasterVolumeRow",  "Master Volume",       new Vector2(0, rowY),         0f, 1f, 1f);
        var (musicSlider,  musicText)    = CreateSliderRow(sndPanel.transform, "MusicVolumeRow",   "Music",               new Vector2(0, rowY - step),  0f, 1f, 1f);
        var (ambientSlider, ambientText) = CreateSliderRow(sndPanel.transform, "AmbientVolumeRow", "Ambient / Environment", new Vector2(0, rowY - step*2), 0f, 1f, 1f);

        SetSerializedField(sndCtrl, "masterSlider",  masterSlider);
        SetSerializedField(sndCtrl, "masterValue",   masterText);
        SetSerializedField(sndCtrl, "musicSlider",   musicSlider);
        SetSerializedField(sndCtrl, "musicValue",    musicText);
        SetSerializedField(sndCtrl, "ambientSlider", ambientSlider);
        SetSerializedField(sndCtrl, "ambientValue",  ambientText);

        return sndCtrl;
    }

    // ── UI Factory Helpers ────────────────────────────────────────────────────

    private static Button CreateButton(Transform parent, string goName, string label, Vector2 pos, Color color)
    {
        GameObject go = GetOrCreateChild(parent, goName);
        RectTransform rt = GetOrAdd<RectTransform>(go);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta       = ButtonSize;
        rt.anchoredPosition = pos;

        Image img = GetOrAdd<Image>(go);
        img.color = color;

        Button btn = GetOrAdd<Button>(go);
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.normalColor = color; cb.highlightedColor = Brighten(color, 1.25f); cb.pressedColor = Brighten(color, 0.75f); cb.colorMultiplier = 1f;
        btn.colors = cb;

        GetOrAdd<ButtonHoverEffect>(go);
        SetButtonText(go.transform, label, 26);
        return btn;
    }

    private static Button CreateTabButton(Transform parent, string goName, string label, Vector2 pos)
    {
        GameObject go = GetOrCreateChild(parent, goName);
        RectTransform rt = GetOrAdd<RectTransform>(go);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta       = new Vector2(220, 50);
        rt.anchoredPosition = pos;

        Color tabColor = new Color(0.15f, 0.15f, 0.20f);
        Image img = GetOrAdd<Image>(go);
        img.color = tabColor;

        Button btn = GetOrAdd<Button>(go);
        btn.targetGraphic = img;
        SetButtonText(go.transform, label, 22);
        return btn;
    }

    private static Button CreatePresetButton(Transform parent, string goName, string label, Vector2 pos, Color color)
    {
        GameObject go = GetOrCreateChild(parent, goName);
        RectTransform rt = GetOrAdd<RectTransform>(go);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta       = new Vector2(90, 40);
        rt.anchoredPosition = pos;

        Image img = GetOrAdd<Image>(go);
        img.color = color;

        Button btn = GetOrAdd<Button>(go);
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.normalColor = color; cb.highlightedColor = Brighten(color, 1.3f); cb.pressedColor = Brighten(color, 0.7f); cb.colorMultiplier = 1f;
        btn.colors = cb;

        SetButtonText(go.transform, label, 18);
        return btn;
    }

    private static (Slider slider, Text valueText) CreateSliderRow(Transform parent, string goName, string labelText, Vector2 pos, float min, float max, float defaultVal)
    {
        GameObject row = CreateRowContainer(parent, goName, pos);
        CreateSmallLabel(row.transform, "Label", labelText, new Vector2(-190, 0));

        // Slider container
        GameObject sliderGO = GetOrCreateChild(row.transform, "Slider");
        RectTransform sliderRT = GetOrAdd<RectTransform>(sliderGO);
        sliderRT.anchorMin = sliderRT.anchorMax = sliderRT.pivot = new Vector2(0.5f, 0.5f);
        sliderRT.sizeDelta = new Vector2(220, 22);
        sliderRT.anchoredPosition = new Vector2(50, 0);

        // Background track
        GameObject bgGO = GetOrCreateChild(sliderGO.transform, "Background");
        RectTransform bgRT = GetOrAdd<RectTransform>(bgGO);
        bgRT.anchorMin = new Vector2(0f, 0.25f); bgRT.anchorMax = new Vector2(1f, 0.75f);
        bgRT.sizeDelta = Vector2.zero; bgRT.anchoredPosition = Vector2.zero;
        GetOrAdd<Image>(bgGO).color = new Color(0.12f, 0.12f, 0.16f);

        // Fill Area
        GameObject fillArea = GetOrCreateChild(sliderGO.transform, "Fill Area");
        RectTransform fillAreaRT = GetOrAdd<RectTransform>(fillArea);
        fillAreaRT.anchorMin = new Vector2(0f, 0.25f); fillAreaRT.anchorMax = new Vector2(1f, 0.75f);
        fillAreaRT.sizeDelta = new Vector2(-20f, 0f); fillAreaRT.anchoredPosition = new Vector2(-5f, 0f);

        // Fill
        GameObject fillGO = GetOrCreateChild(fillArea.transform, "Fill");
        RectTransform fillRT = GetOrAdd<RectTransform>(fillGO);
        fillRT.anchorMin = Vector2.zero; fillRT.anchorMax = new Vector2(0f, 1f);
        fillRT.sizeDelta = new Vector2(10f, 0f); fillRT.anchoredPosition = Vector2.zero;
        GetOrAdd<Image>(fillGO).color = new Color(0.25f, 0.55f, 1f);

        // Handle Slide Area
        GameObject handleArea = GetOrCreateChild(sliderGO.transform, "Handle Slide Area");
        RectTransform handleAreaRT = GetOrAdd<RectTransform>(handleArea);
        handleAreaRT.anchorMin = Vector2.zero; handleAreaRT.anchorMax = Vector2.one;
        handleAreaRT.sizeDelta = new Vector2(-20f, 0f); handleAreaRT.anchoredPosition = Vector2.zero;

        // Handle — wider+taller for easier grabbing
        GameObject handleGO = GetOrCreateChild(handleArea.transform, "Handle");
        RectTransform handleRT = GetOrAdd<RectTransform>(handleGO);
        handleRT.anchorMin = new Vector2(0f, 0f); handleRT.anchorMax = new Vector2(0f, 1f);
        handleRT.sizeDelta = new Vector2(28f, 8f); handleRT.anchoredPosition = Vector2.zero;
        Image handleImg = GetOrAdd<Image>(handleGO);
        handleImg.color = Color.white;

        // Wire Slider component
        Slider slider = GetOrAdd<Slider>(sliderGO);
        slider.fillRect      = fillRT;
        slider.handleRect    = handleRT;
        slider.targetGraphic = handleImg;
        slider.direction     = Slider.Direction.LeftToRight;
        slider.minValue      = min;
        slider.maxValue      = max;
        slider.value         = defaultVal;

        string initText = goName.Contains("Render") || goName.Contains("Volume")
            ? (defaultVal * 100f).ToString("F0") + "%" : Mathf.RoundToInt(defaultVal).ToString();
        Text valueText = CreateSmallLabel(row.transform, "Value", initText, new Vector2(195, 0));
        return (slider, valueText);
    }

    /// <summary>Creates a row with small option buttons instead of a Dropdown (no template required).</summary>
    private static Button[] CreateOptionGroupRow(Transform parent, string goName, string labelText, Vector2 pos, string[] options)
    {
        GameObject row = CreateRowContainer(parent, goName, pos);
        CreateSmallLabel(row.transform, "Label", labelText, new Vector2(-190, 0));

        Color inactive = new Color(0.15f, 0.15f, 0.22f);
        const float btnW = 64f, gap = 6f;
        float totalW = options.Length * btnW + (options.Length - 1) * gap;
        float startX = 55f - totalW / 2f + btnW / 2f;

        Button[] buttons = new Button[options.Length];
        for (int i = 0; i < options.Length; i++)
            buttons[i] = CreatePresetButton(row.transform, $"{goName}Btn{i}", options[i],
                new Vector2(startX + i * (btnW + gap), 0), inactive);
        return buttons;
    }

    private static Toggle CreateToggleRow(Transform parent, string goName, string labelText, Vector2 pos)
    {
        GameObject row = CreateRowContainer(parent, goName, pos);
        CreateSmallLabel(row.transform, "Label", labelText, new Vector2(-190, 0));

        // Toggle container
        GameObject togGO = GetOrCreateChild(row.transform, "Toggle");
        RectTransform togRT = GetOrAdd<RectTransform>(togGO);
        togRT.anchorMin = togRT.anchorMax = togRT.pivot = new Vector2(0.5f, 0.5f);
        togRT.sizeDelta = new Vector2(28, 28); togRT.anchoredPosition = new Vector2(80, 0);

        // Background box
        GameObject bgGO = GetOrCreateChild(togGO.transform, "Background");
        RectTransform bgRT = GetOrAdd<RectTransform>(bgGO);
        bgRT.anchorMin = Vector2.zero; bgRT.anchorMax = Vector2.one;
        bgRT.sizeDelta = Vector2.zero; bgRT.anchoredPosition = Vector2.zero;
        Image bgImg = GetOrAdd<Image>(bgGO);
        bgImg.color = new Color(0.12f, 0.12f, 0.18f);

        // Checkmark (shown when isOn = true)
        GameObject checkGO = GetOrCreateChild(bgGO.transform, "Checkmark");
        RectTransform checkRT = GetOrAdd<RectTransform>(checkGO);
        checkRT.anchorMin = new Vector2(0.1f, 0.1f); checkRT.anchorMax = new Vector2(0.9f, 0.9f);
        checkRT.sizeDelta = Vector2.zero; checkRT.anchoredPosition = Vector2.zero;
        Image checkImg = GetOrAdd<Image>(checkGO);
        checkImg.color = new Color(0.25f, 0.55f, 1f);

        Toggle toggle = GetOrAdd<Toggle>(togGO);
        toggle.targetGraphic = bgImg;
        toggle.graphic       = checkImg;
        return toggle;
    }

    private static GameObject CreateRowContainer(Transform parent, string name, Vector2 pos)
    {
        GameObject row = GetOrCreateChild(parent, name);
        RectTransform rt = GetOrAdd<RectTransform>(row);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta       = new Vector2(640, 55);
        rt.anchoredPosition = pos;
        return row;
    }

    private static void CreateLabel(Transform parent, string name, string text, int fontSize, Vector2 pos, Vector2 size)
    {
        GameObject go = GetOrCreateChild(parent, name);
        RectTransform rt = GetOrAdd<RectTransform>(go);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta       = size;
        rt.anchoredPosition = pos;

        Text t = GetOrAdd<Text>(go);
        t.text      = text;
        t.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize  = fontSize;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.color     = Color.white;
    }

    private static Text CreateSmallLabel(Transform parent, string name, string text, Vector2 pos)
    {
        GameObject go = GetOrCreateChild(parent, name);
        RectTransform rt = GetOrAdd<RectTransform>(go);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta       = new Vector2(180, 40);
        rt.anchoredPosition = pos;

        Text t = GetOrAdd<Text>(go);
        t.text      = text;
        t.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize  = 20;
        t.alignment = TextAnchor.MiddleLeft;
        t.color     = new Color(0.85f, 0.85f, 0.85f);
        return t;
    }

    private static void SetButtonText(Transform parent, string label, int fontSize)
    {
        GameObject textGO = GetOrCreateChild(parent, "Text");
        RectTransform rt = GetOrAdd<RectTransform>(textGO);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero; rt.anchoredPosition = Vector2.zero;

        Text t = GetOrAdd<Text>(textGO);
        t.text      = label;
        t.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize  = fontSize;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.color     = Color.white;
    }

    // ── Wiring ────────────────────────────────────────────────────────────────

    private static void WireButton(Button btn, Object target, string methodName)
    {
        btn.onClick.RemoveAllListeners();
        var method = target.GetType().GetMethod(methodName);
        if (method == null) { Debug.LogWarning($"[PauseMenuSetup] Method '{methodName}' not found."); return; }
        var action = System.Delegate.CreateDelegate(typeof(UnityEngine.Events.UnityAction), target, method) as UnityEngine.Events.UnityAction;
        UnityEventTools.AddPersistentListener(btn.onClick, action);
    }

    private static void SetSerializedField(Object target, string fieldName, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty prop = so.FindProperty(fieldName);
        if (prop != null) { prop.objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        else Debug.LogWarning($"[PauseMenuSetup] Field '{fieldName}' not found on {target.GetType().Name}.");
    }

    // ── Layout Helpers ────────────────────────────────────────────────────────

    private static void SetFullscreen(GameObject go)
    {
        RectTransform rt = GetOrAdd<RectTransform>(go);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero; rt.anchoredPosition = Vector2.zero;
    }

    private static void SetFullscreenInParent(GameObject go)
    {
        SetFullscreen(go);
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T comp = go.GetComponent<T>();
        // RectTransform cannot be added via AddComponent if a Transform already exists;
        // GetOrCreateChild guarantees it is present, so just return what's there.
        if (comp != null) return comp;
        if (typeof(T) == typeof(RectTransform))
        {
            Debug.LogWarning($"[PauseMenuSetup] RectTransform missing on '{go.name}' — skipping add.");
            return null;
        }
        return go.AddComponent<T>();
    }

    private static GameObject GetOrCreateChild(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing.gameObject;

        // typeof(RectTransform) ensures the GO is a UI object from creation —
        // avoids the "Cannot AddComponent<RectTransform>" failure in prefab context.
        GameObject child = new GameObject(name, typeof(RectTransform));
        child.transform.SetParent(parent, false);
        return child;
    }

    private static Color Brighten(Color c, float f) =>
        new Color(Mathf.Clamp01(c.r * f), Mathf.Clamp01(c.g * f), Mathf.Clamp01(c.b * f), c.a);
}
