using UnityEngine;
using UnityEngine.UI;
using UnityEditor;

public class PauseMenuSetup : MonoBehaviour
{
    [MenuItem("Tools/Setup Pause Menu Prefab")]
    public static void SetupPauseMenuPrefab()
    {
        string prefabPath = "Assets/Prefabs/PauseMenu.prefab";
        
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            GameObject root = new GameObject("PauseMenu");
            prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            DestroyImmediate(root);
        }
        
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        
        Canvas canvas = contents.GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = contents.AddComponent<Canvas>();
        }
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        
        CanvasScaler scaler = contents.GetComponent<CanvasScaler>();
        if (scaler == null)
        {
            scaler = contents.AddComponent<CanvasScaler>();
        }
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        
        GraphicRaycaster raycaster = contents.GetComponent<GraphicRaycaster>();
        if (raycaster == null)
        {
            raycaster = contents.AddComponent<GraphicRaycaster>();
        }
        
        Transform panel = contents.transform.Find("Panel");
        GameObject panelGO;
        if (panel == null)
        {
            panelGO = new GameObject("Panel");
            panelGO.transform.SetParent(contents.transform, false);
        }
        else
        {
            panelGO = panel.gameObject;
        }
        
        RectTransform panelRect = panelGO.GetComponent<RectTransform>();
        if (panelRect == null)
        {
            panelRect = panelGO.AddComponent<RectTransform>();
        }
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.sizeDelta = Vector2.zero;
        panelRect.anchoredPosition = Vector2.zero;
        
        Image panelImage = panelGO.GetComponent<Image>();
        if (panelImage == null)
        {
            panelImage = panelGO.AddComponent<Image>();
        }
        panelImage.color = new Color(0f, 0f, 0f, 0.8f);
        
        CreateButton(panelGO.transform, "ExitMenuButton", "Resume", new Vector2(200, 60), new Vector2(120, -50), TextAnchor.MiddleLeft, new Color(0.2f, 0.2f, 0.2f));
        CreateButton(panelGO.transform, "ExitGameButton", "Exit Game", new Vector2(250, 70), new Vector2(0, 0), TextAnchor.MiddleCenter, new Color(0.6f, 0.1f, 0.1f));
        CreateButton(panelGO.transform, "OptionsButton", "Options", new Vector2(220, 60), new Vector2(0, 100), TextAnchor.MiddleCenter, new Color(0.2f, 0.4f, 0.6f));
        CreateButton(panelGO.transform, "MainMenuButton", "Main Menu", new Vector2(220, 60), new Vector2(0, -100), TextAnchor.MiddleCenter, new Color(0.3f, 0.3f, 0.3f));
        
        PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        PrefabUtility.UnloadPrefabContents(contents);
        
        Debug.Log("Pause Menu Prefab setup complete at " + prefabPath);
    }
    
    private static void CreateButton(Transform parent, string name, string text, Vector2 size, Vector2 position, TextAnchor anchor, Color color)
    {
        Transform existing = parent.Find(name);
        GameObject buttonGO;
        if (existing != null)
        {
            buttonGO = existing.gameObject;
        }
        else
        {
            buttonGO = new GameObject(name);
            buttonGO.transform.SetParent(parent, false);
        }
        
        RectTransform buttonRect = buttonGO.GetComponent<RectTransform>();
        if (buttonRect == null)
        {
            buttonRect = buttonGO.AddComponent<RectTransform>();
        }
        
        if (anchor == TextAnchor.MiddleLeft)
        {
            buttonRect.anchorMin = new Vector2(0, 1);
            buttonRect.anchorMax = new Vector2(0, 1);
            buttonRect.pivot = new Vector2(0, 1);
        }
        else
        {
            buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
            buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
            buttonRect.pivot = new Vector2(0.5f, 0.5f);
        }
        buttonRect.sizeDelta = size;
        buttonRect.anchoredPosition = position;
        
        Image buttonImage = buttonGO.GetComponent<Image>();
        if (buttonImage == null)
        {
            buttonImage = buttonGO.AddComponent<Image>();
        }
        buttonImage.color = color;
        
        Button button = buttonGO.GetComponent<Button>();
        if (button == null)
        {
            button = buttonGO.AddComponent<Button>();
        }
        button.targetGraphic = buttonImage;
        
        ColorBlock colors = button.colors;
        colors.normalColor = color;
        colors.highlightedColor = color * 1.2f;
        colors.pressedColor = color * 0.8f;
        colors.selectedColor = color;
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        button.colors = colors;
        
        Transform textTransform = buttonGO.transform.Find("Text");
        GameObject textGO;
        if (textTransform != null)
        {
            textGO = textTransform.gameObject;
        }
        else
        {
            textGO = new GameObject("Text");
            textGO.transform.SetParent(buttonGO.transform, false);
        }
        
        RectTransform textRect = textGO.GetComponent<RectTransform>();
        if (textRect == null)
        {
            textRect = textGO.AddComponent<RectTransform>();
        }
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.sizeDelta = Vector2.zero;
        textRect.anchoredPosition = Vector2.zero;
        
        Text textComponent = textGO.GetComponent<Text>();
        if (textComponent == null)
        {
            textComponent = textGO.AddComponent<Text>();
        }
        textComponent.text = text;
        textComponent.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        textComponent.fontSize = text == "Exit Game" ? 28 : 24;
        textComponent.alignment = TextAnchor.MiddleCenter;
        textComponent.color = Color.white;
    }
}
