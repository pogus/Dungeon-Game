using System.Collections.Generic;
using PurrLobby;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lobby character picker: one icon button per roster character, the big preview of your pick,
/// and your pick published as lobby member data so everyone's member list shows your icon.
/// Locked while you are ready, so the character you start with is the one everybody saw.
/// </summary>
public class CharacterSelectPanel : MonoBehaviour
{
    [SerializeField] private LobbyManager lobbyManager;
    [SerializeField] private CharacterPreviewStage previewStage;
    [SerializeField] private RectTransform iconGrid;
    [Tooltip("Inactive template: a Button with a child Image named \"Icon\".")]
    [SerializeField] private Button iconButtonTemplate;
    [SerializeField] private TMP_Text nameLabel;
    [SerializeField] private Color normalTint = new Color(1f, 1f, 1f, 0.25f);
    [SerializeField] private Color selectedTint = new Color(1f, 0.85f, 0.35f, 1f);

    private readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>();
    private string selectedId;
    private string publishedLobbyId;
    private string publishedId;
    private bool locked;

    private void Awake()
    {
        MemberEntry.ResolveCharacterIcon = id =>
        {
            var def = CharacterRoster.Instance != null ? CharacterRoster.Instance.Get(id) : null;
            return def != null ? def.icon : null;
        };

        BuildButtons();
    }

    private void OnEnable()
    {
        lobbyManager.OnRoomJoined.AddListener(OnLobby);
        lobbyManager.OnRoomUpdated.AddListener(OnLobby);
        lobbyManager.OnRoomLeft.AddListener(OnLeft);
    }

    private void OnDisable()
    {
        lobbyManager.OnRoomJoined.RemoveListener(OnLobby);
        lobbyManager.OnRoomUpdated.RemoveListener(OnLobby);
        lobbyManager.OnRoomLeft.RemoveListener(OnLeft);
    }

    private void Start() => Select(CharacterSelection.LocalCharacterId);

    private void BuildButtons()
    {
        var roster = CharacterRoster.Instance;
        if (roster == null) return;

        iconButtonTemplate.gameObject.SetActive(false);
        foreach (var def in roster.characters)
        {
            if (def == null) continue;
            var button = Instantiate(iconButtonTemplate, iconGrid);
            button.name = def.id;
            button.gameObject.SetActive(true);
            var icon = button.transform.Find("Icon")?.GetComponent<Image>();
            if (icon != null) icon.sprite = def.icon;
            var id = def.id;
            button.onClick.AddListener(() => Select(id));
            buttons[id] = button;
        }
    }

    public void Select(string id)
    {
        if (locked) return;
        var def = CharacterRoster.Instance != null ? CharacterRoster.Instance.Get(id) : null;
        if (def == null) return;

        selectedId = def.id;
        CharacterSelection.LocalCharacterId = def.id;
        if (nameLabel != null) nameLabel.text = def.displayName;
        foreach (var pair in buttons)
            pair.Value.image.color = pair.Key == selectedId ? selectedTint : normalTint;
        previewStage.Show(def);
        Publish();
    }

    private void Publish()
    {
        var lobby = lobbyManager.CurrentLobby;
        if (!lobby.IsValid || string.IsNullOrEmpty(selectedId)) return;
        if (publishedLobbyId == lobby.LobbyId && publishedId == selectedId) return;

        lobbyManager.SetLocalMemberData(CharacterSelection.MemberDataKey, selectedId);
        publishedLobbyId = lobby.LobbyId;
        publishedId = selectedId;
    }

    private void OnLobby(Lobby lobby)
    {
        if (!lobby.IsValid) return;
        // A fresh lobby has no member data for us yet: publish the current pick on join.
        if (publishedLobbyId != lobby.LobbyId) publishedId = null;
        Publish();

        var local = FindLocalMember(lobby);
        SetLocked(local.HasValue && local.Value.IsReady);
    }

    private void OnLeft()
    {
        publishedLobbyId = null;
        publishedId = null;
        SetLocked(false);
    }

    private void SetLocked(bool value)
    {
        locked = value;
        foreach (var b in buttons.Values) b.interactable = !value;
    }

    private LobbyUser? FindLocalMember(Lobby lobby)
    {
        var provider = lobbyManager.CurrentProvider;
        if (provider == null || lobby.Members == null) return null;
        var localId = provider.GetLocalUserIdAsync().Result;
        foreach (var m in lobby.Members)
            if (m.Id == localId) return m;
        return null;
    }
}
