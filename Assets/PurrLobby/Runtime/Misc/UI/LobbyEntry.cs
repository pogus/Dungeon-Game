using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PurrLobby
{
    public class LobbyEntry : MonoBehaviour
    {
        [SerializeField] private TMP_Text lobbyNameText;
        [SerializeField] private TMP_Text playersText;

        private Lobby _room;
        private LobbyManager _lobbyManager;
        private GameObject lockMarker;
        private Vector4 nameMargin;

        private void Awake()
        {
            MenuButtonHover.AttachToButtons(this);
            nameMargin = lobbyNameText.margin;
        }
        
        public void Init(Lobby room, LobbyManager lobbyManager)
        {
            string name = DisplayText.Safe(lobbyNameText, string.IsNullOrEmpty(room.Name) ? room.LobbyId : room.Name);
            // The room code is what players share and type into Join, so it is the row's title.
            string code = room.GetProperty(RoomCode.EditKey);
            lobbyNameText.text = string.IsNullOrEmpty(code) ? name : code + "  <size=60%><alpha=#B0>" + name + "</size>";
            if (room.IsLocked && lockMarker == null)
                BuildLockMarker();
            if (lockMarker != null)
                lockMarker.SetActive(room.IsLocked);
            lobbyNameText.margin = nameMargin + (room.IsLocked ? new Vector4(25f, 0f, 0f, 0f) : Vector4.zero);
            playersText.text = string.Format(CultureInfo.InvariantCulture, "{0}/{1}", room.Members.Count, room.MaxPlayers);
            _room = room;
            _lobbyManager = lobbyManager;
        }

        private void BuildLockMarker()
        {
            lockMarker = new GameObject("Locked", typeof(RectTransform));
            var rect = (RectTransform)lockMarker.transform;
            rect.SetParent(lobbyNameText.rectTransform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(nameMargin.x + 10f, 0f);
            rect.sizeDelta = new Vector2(18f, 22f);

            AddLockPart(rect, new Vector2(0f, -4f), new Vector2(18f, 12f));
            AddLockPart(rect, new Vector2(-4.5f, 4f), new Vector2(3f, 10f));
            AddLockPart(rect, new Vector2(4.5f, 4f), new Vector2(3f, 10f));
            AddLockPart(rect, new Vector2(0f, 8f), new Vector2(10f, 3f));
        }

        private void AddLockPart(RectTransform parent, Vector2 position, Vector2 size)
        {
            var part = new GameObject("Lock Shape", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)part.transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = part.GetComponent<Image>();
            image.color = lobbyNameText.color;
            image.raycastTarget = false;
        }

        public void OnClick()
        {
            _lobbyManager.JoinLobby(_room.LobbyId);
        }
    }
}
