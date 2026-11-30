using UnityEngine;

namespace PurrLobby
{
    public class LobbyView : View
    {
        [SerializeField] private CodeButton codeButton;
        [SerializeField] private LobbyManager lobbyManager;

        public override void OnShow()
        {
            if (lobbyManager.RoomCodeProvider == null)
                codeButton.Init(lobbyManager.CurrentLobby.LobbyId);
        }
    }
}
