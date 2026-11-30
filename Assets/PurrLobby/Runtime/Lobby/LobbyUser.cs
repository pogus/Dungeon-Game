using UnityEngine;

namespace PurrLobby
{
    public struct LobbyUser
    {
        public string Id;
        public string DisplayName;
        public bool IsReady;
        public bool WaitingForPassword;
        public Texture2D Avatar;
        public string CharacterId;
    }
}