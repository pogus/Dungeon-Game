using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the lobby's ROOM CODE heading + in-place code input and the PASSWORD heading + plaque in MainMenu.
/// RoomOptionsUI (PurrLobby) finds these by name at runtime. Safe to run again: it replaces what it built.
/// </summary>
public static class LobbyRoomPanelsBuilder
{
    private const string Art = "Assets/_Game/Art/UI/TempleMenus/";
    private static readonly Color Cream = new(1f, 0.937f, 0.788f, 1f);

    [MenuItem("Tools/Reliquary/Lobby/Build Room Panels")]
    public static void Build()
    {
        ImportHeading("HeadingRoomCode.png");
        ImportHeading("HeadingPassword.png");

        var canvas = GameObject.Find("Canvas");
        var screen = canvas != null ? canvas.transform.Find("LobbyScreen") : null;
        var code = screen != null ? screen.Find("Code") : null;
        var template = canvas != null ? canvas.transform.Find("MainScreen/CodeInput")?.GetComponent<TMP_InputField>() : null;
        var marcellus = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Art + "Fonts/Marcellus SDF.asset");
        if (screen == null || code == null || template == null || marcellus == null)
        {
            Debug.LogError("[LobbyRoomPanels] Open MainMenu.unity first (Canvas/LobbyScreen/Code and MainScreen/CodeInput needed).");
            return;
        }

        foreach (var old in new[] { "RoomCode Heading", "Password Heading", "Password" })
            if (screen.Find(old) != null) Object.DestroyImmediate(screen.Find(old).gameObject);
        if (code.Find("Code Input") != null) Object.DestroyImmediate(code.Find("Code Input").gameObject);

        var codeRect = (RectTransform)code;
        var plaque = code.GetComponent<Image>();

        // ROOM CODE heading right above the existing code plaque.
        var codeTop = codeRect.anchoredPosition.y + codeRect.sizeDelta.y * 0.5f;
        Heading(screen, "RoomCode Heading", "HeadingRoomCode.png", codeRect.anchorMin,
            new Vector2(codeRect.anchoredPosition.x, codeTop + 44f), new Vector2(420f, 78f));
        var codeInput = Input(template, code, "Code Input", marcellus, 46f, "new random code");
        codeInput.characterLimit = 12;
        codeInput.textComponent.characterSpacing = 6f;
        codeInput.gameObject.SetActive(false);

        // PASSWORD heading + plaque under the Friends panel.
        var invite = (RectTransform)screen.Find("Invite");
        float inviteBottom = invite.anchoredPosition.y - invite.sizeDelta.y * 0.5f;
        var heading = Heading(screen, "Password Heading", "HeadingPassword.png", invite.anchorMin,
            new Vector2(invite.anchoredPosition.x, inviteBottom - 50f), new Vector2(380f, 76f));
        heading.SetActive(false);

        var box = new GameObject("Password", typeof(RectTransform), typeof(Image));
        GameObjectUtility.SetParentAndAlign(box, screen.gameObject);
        var boxRect = (RectTransform)box.transform;
        boxRect.anchorMin = boxRect.anchorMax = invite.anchorMin;
        boxRect.pivot = new Vector2(0.5f, 0.5f);
        boxRect.anchoredPosition = new Vector2(invite.anchoredPosition.x, inviteBottom - 136f);
        boxRect.sizeDelta = new Vector2(invite.sizeDelta.x, codeRect.sizeDelta.y);
        var boxImage = box.GetComponent<Image>();
        boxImage.sprite = plaque.sprite;
        boxImage.type = plaque.type;
        boxImage.color = plaque.color;
        var pw = Input(template, box.transform, "Password Input", marcellus, 36f, "none - public room");
        pw.contentType = TMP_InputField.ContentType.Password;
        pw.asteriskChar = '*';
        pw.characterLimit = 64;
        box.SetActive(false);

        EditorSceneManager.MarkSceneDirty(screen.gameObject.scene);
        EditorSceneManager.SaveScene(screen.gameObject.scene);
        Debug.Log("[LobbyRoomPanels] Built room code + password panels and saved " + screen.gameObject.scene.path);
    }

    private static void ImportHeading(string file)
    {
        var path = Art + file;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        var reference = AssetImporter.GetAtPath(Art + "HeadingFriends.png") as TextureImporter;
        if (importer == null || reference == null || importer.textureType == TextureImporterType.Sprite) return;
        var settings = new TextureImporterSettings();
        reference.ReadTextureSettings(settings);
        importer.SetTextureSettings(settings);
        importer.maxTextureSize = 2048;
        importer.textureCompression = reference.textureCompression;
        importer.SaveAndReimport();
    }

    private static GameObject Heading(Transform parent, string name, string file, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        GameObjectUtility.SetParentAndAlign(go, parent.gameObject);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        var image = go.GetComponent<Image>();
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + file);
        image.preserveAspect = true;
        image.raycastTarget = false;
        return go;
    }

    private static TMP_InputField Input(TMP_InputField template, Transform parent, string name, TMP_FontAsset font,
        float size, string placeholder)
    {
        var input = Object.Instantiate(template, parent);
        input.name = name;
        var rect = (RectTransform)input.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(22f, 8f);
        rect.offsetMax = new Vector2(-22f, -8f);
        rect.localScale = Vector3.one;

        // Invisible background: the stone plaque behind is the field. It still catches clicks.
        var bg = input.GetComponent<Image>();
        if (bg != null) { bg.color = new Color(1f, 1f, 1f, 0f); bg.raycastTarget = true; }

        Style(input.textComponent, font, size, Cream);
        if (input.placeholder is TMP_Text ph)
        {
            Style(ph, font, size * 0.62f, new Color(Cream.r, Cream.g, Cream.b, 0.45f));
            ph.text = placeholder;
            ph.fontStyle = FontStyles.Italic;
        }
        input.caretColor = Cream;
        input.customCaretColor = true;
        input.selectionColor = new Color(0.86f, 0.6f, 0.25f, 0.45f);
        input.onValueChanged = new TMP_InputField.OnChangeEvent();
        input.onEndEdit = new TMP_InputField.SubmitEvent();
        input.onSubmit = new TMP_InputField.SubmitEvent();
        input.text = string.Empty;
        return input;
    }

    private static void Style(TMP_Text text, TMP_FontAsset font, float size, Color color)
    {
        text.font = font;
        text.fontSize = size;
        text.enableAutoSizing = false;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.fontStyle = FontStyles.Normal;
        text.textWrappingMode = TextWrappingModes.NoWrap;
    }
}
