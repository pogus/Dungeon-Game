using System.Collections.Generic;
using PurrLobby;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lobby character picker: cycles the roster, previews your pick,
/// and your pick published as lobby member data so everyone's member list shows your icon.
/// Locked while you are ready, so the character you start with is the one everybody saw.
/// </summary>
public class CharacterSelectPanel : MonoBehaviour
{
    [SerializeField] private LobbyManager lobbyManager;
    [SerializeField] private CharacterPreviewStage previewStage;
    [SerializeField] private Button previous;
    [SerializeField] private Button next;
    [SerializeField] private TMP_Text nameLabel;
    [SerializeField] private Image namePlaque;

    private readonly List<CharacterDefinition> choices = new List<CharacterDefinition>();
    private int index;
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

        var roster = CharacterRoster.Instance;
        if (roster != null)
            foreach (var def in roster.characters)
                if (def != null) choices.Add(def);

        previous.onClick.AddListener(() => Step(-1));
        next.onClick.AddListener(() => Step(1));
        SetLocked(false);
    }

    private void OnEnable()
    {
        previewStage.CharacterShown += StyleName;
        lobbyManager.OnRoomJoined.AddListener(OnLobby);
        lobbyManager.OnRoomUpdated.AddListener(OnLobby);
        lobbyManager.OnRoomLeft.AddListener(OnLeft);
    }

    private void OnDisable()
    {
        previewStage.CharacterShown -= StyleName;
        lobbyManager.OnRoomJoined.RemoveListener(OnLobby);
        lobbyManager.OnRoomUpdated.RemoveListener(OnLobby);
        lobbyManager.OnRoomLeft.RemoveListener(OnLeft);
    }

    private void Start() => Select(null); // the default character, not the last one played

    private void Step(int direction)
    {
        if (locked || choices.Count < 2) return;
        Pick((index + direction + choices.Count) % choices.Count, direction);
    }

    public void Select(string id)
    {
        if (locked || choices.Count == 0) return;
        int match = choices.FindIndex(def => def.id == id);
        Pick(Mathf.Max(0, match), 0);
    }

    private void Pick(int choice, int direction)
    {
        index = choice;
        var def = choices[index];
        selectedId = def.id;
        CharacterSelection.LocalCharacterId = def.id;
        previewStage.Show(def, direction);
        Publish();
    }

    private void StyleName(CharacterDefinition def)
    {
        if (nameLabel == null) return;

        var (text, plaque, light, intensity) = def.rarity switch
        {
            CharacterRarity.Uncommon => (new Color32(169, 242, 194, 255), new Color32(154, 219, 176, 255), new Color32(91, 255, 166, 255), .65f),
            CharacterRarity.Rare => (new Color32(219, 191, 255, 255), new Color32(180, 146, 235, 255), new Color32(164, 100, 255, 255), 1.15f),
            CharacterRarity.Legendary => (new Color32(255, 108, 105, 255), new Color32(179, 63, 59, 255), new Color32(255, 39, 30, 255), 1.65f),
            _ => (new Color32(255, 255, 255, 255), new Color32(212, 212, 212, 255), new Color32(255, 255, 255, 255), 0f)
        };

        nameLabel.text = def.displayName;
        nameLabel.color = text;
        nameLabel.fontStyle = def.rarity >= CharacterRarity.Rare ? FontStyles.Bold | FontStyles.UpperCase : FontStyles.Normal;
        if (namePlaque != null) namePlaque.color = plaque;
        previewStage.SetRarityLight(light, intensity);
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
        // Every room starts on the default character; picking publishes it, as the new lobby has no data for us yet.
        if (publishedLobbyId != lobby.LobbyId)
        {
            publishedId = null;
            SetLocked(false);
            Select(null);
        }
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
        previous.interactable = next.interactable = !value && choices.Count > 1;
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
