using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace PurrLobby
{
    public class JoinButton : MonoBehaviour
    {
        [SerializeField] private TMP_InputField roomIdInput;
        [SerializeField] private LobbyManager lobbyManager;
        [SerializeField] private UnityEvent onStartJoin;

        internal TMP_InputField Input => roomIdInput;
        private bool searching;

        private void Awake()
        {
            if (lobbyManager.CurrentProvider is IRoomCodeLobbyProvider)
            {
                if (roomIdInput.placeholder is TMP_Text text)
                    text.text = "Room Code";
                roomIdInput.characterLimit = 20;
                roomIdInput.onValidateInput = (_, _, c) => char.IsLetterOrDigit(c) && c < 128 ? char.ToUpperInvariant(c) : '\0';
            }
        }

        public async void JoinRoom()
        {
            var steam = lobbyManager.CurrentProvider as IRoomCodeLobbyProvider;
            if (steam?.IsJoining == true || searching) return;

            string id = roomIdInput.text.Trim();
            if (string.IsNullOrEmpty(id))
            {
                lobbyManager.OnRoomJoinFailed.Invoke("Type the room code you were given.");
                return;
            }

            if (steam == null)
            {
                onStartJoin?.Invoke();
                lobbyManager.JoinLobby(id);
                return;
            }

            // The room code is what players share; the Steam lobby ID still works as a fallback.
            bool isCode = RoomCode.TryNormalize(id, out string code);
            bool isLobbyId = id.Length >= 15 && ulong.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out _);
            if (!isCode && !isLobbyId)
            {
                lobbyManager.OnRoomJoinFailed.Invoke("No room found with code " + id + ".");
                return;
            }

            string lobbyId = null;
            if (isCode)
            {
                searching = true;
                try { lobbyId = await steam.FindLobbyByCodeAsync(code); }
                finally { searching = false; }
            }
            if (lobbyId == null && isLobbyId)
                lobbyId = id;

            if (lobbyId == null)
            {
                lobbyManager.OnRoomJoinFailed.Invoke("No room found with code " + code + ".");
                return;
            }

            onStartJoin?.Invoke();
            lobbyManager.JoinLobby(lobbyId);
        }
    }
}
