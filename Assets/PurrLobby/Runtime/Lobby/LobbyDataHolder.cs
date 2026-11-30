using System.Collections.Generic;
using UnityEngine;

namespace PurrLobby
{
    public class LobbyDataHolder : MonoBehaviour
    {
        [SerializeField] private Lobby serializedLobby;
        public Lobby CurrentLobby { get; private set; }
        internal string HostSteamId { get; set; }
        internal string LocalAdmissionTicket { get; set; }
        internal HashSet<string> HostAdmissionTickets { get; set; }

        internal void ClearAdmission()
        {
            HostSteamId = null;
            LocalAdmissionTicket = null;
            HostAdmissionTickets = null;
        }

        public void SetCurrentLobby(Lobby newLobby)
        {
            CurrentLobby = newLobby;
            serializedLobby = newLobby;
        }
        
        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
        }
    }
}
