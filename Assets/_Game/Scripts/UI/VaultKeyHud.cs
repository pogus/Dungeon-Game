using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Small bottom-left badge while the team holds the vault key on this floor (TeamKeyring). Built in code at startup,
/// no scene edit. Fades in and out over 0.4 s (no flashing). Test captures can bind it to a camera with
/// <see cref="UseCamera"/> because a camera Render() does not draw overlay canvases.
/// </summary>
public sealed class VaultKeyHud : MonoBehaviour
{
    private const float FadeSeconds = .4f;
    private static VaultKeyHud instance;
    private Canvas canvas;
    private CanvasGroup group;
    private float shown;

    public static float Visibility => instance ? instance.shown : 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance) return;
        var go = new GameObject("VaultKeyHud");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<VaultKeyHud>();
        instance.Build();
    }

    /// <summary>Editor/test captures: draw into this camera (ScreenSpaceCamera); null = back to overlay.</summary>
    public static void UseCamera(Camera camera)
    {
        if (!instance) return;
        instance.canvas.renderMode = camera ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
        instance.canvas.worldCamera = camera;
        instance.canvas.planeDistance = .5f;
    }

    private void Build()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = group.blocksRaycasts = false;

        var panel = Box(transform, "Vault key badge", new Color(.06f, .05f, .04f, .72f));
        var rt = panel.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(36, 36);
        rt.sizeDelta = new Vector2(430, 96);
        var rim = Box(panel.transform, "Rim", new Color(.95f, .72f, .30f, .9f));
        Place(rim.rectTransform, new Vector2(0, 0), new Vector2(6, 96));

        // Key icon from bars: square bow, shaft, two teeth.
        var gold = new Color(1f, .78f, .34f);
        var icon = new GameObject("Key icon", typeof(RectTransform)).GetComponent<RectTransform>();
        icon.SetParent(panel.transform, false);
        icon.anchorMin = icon.anchorMax = icon.pivot = Vector2.zero;
        icon.anchoredPosition = new Vector2(22, 18);
        icon.sizeDelta = new Vector2(60, 60);
        Bar(icon, gold, 0, 20, 6, 22); Bar(icon, gold, 16, 20, 6, 22); Bar(icon, gold, 0, 20, 22, 6); Bar(icon, gold, 0, 36, 22, 6);
        Bar(icon, gold, 22, 28, 34, 6); Bar(icon, gold, 44, 16, 5, 12); Bar(icon, gold, 52, 18, 5, 10);

        var title = Label(panel.transform, "Vault key", 34, FontStyles.Bold, gold);
        Place(title.rectTransform, new Vector2(96, 44), new Vector2(320, 44));
        var sub = Label(panel.transform, "Team key - opens locked vaults on this floor", 19, FontStyles.Normal, new Color(.92f, .88f, .80f));
        Place(sub.rectTransform, new Vector2(96, 14), new Vector2(330, 30));
    }

    private void Update()
    {
        // Appears once the key has reached the player (no key in flight on this machine).
        float target = TeamKeyring.Has(TeamKeyring.VaultKey) && VaultKeyReward.InFlight == 0 ? 1f : 0f;
        if (shown == target) return;
        shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime / FadeSeconds);
        group.alpha = Mathf.SmoothStep(0f, 1f, shown);
    }

    private static Image Box(Transform parent, string name, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Bar(RectTransform parent, Color color, float x, float y, float w, float h)
    {
        var bar = Box(parent, "Bar", color);
        Place(bar.rectTransform, new Vector2(x, y), new Vector2(w, h));
    }

    private static void Place(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private static TextMeshProUGUI Label(Transform parent, string text, float size, FontStyles style, Color color)
    {
        var label = new GameObject(text, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.text = text;
        label.fontSize = size;
        label.fontStyle = style;
        label.color = color;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        return label;
    }
}
