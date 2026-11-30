using System.Collections.Generic;
using System.Threading.Tasks;
using PurrNet;
using PurrNet.Authentication;
using PurrNet.Transports;
using UnityEngine;

namespace PurrLobby
{
    [RegisterNetworkType(typeof(AuthenticationRequest<string>))]
    public sealed class LobbyAdmissionAuthenticator : AuthenticationBehaviour<string>
    {
        private readonly Dictionary<Connection, string> activeTickets = new();
        private LobbyDataHolder holder;

        private void Awake() => holder = FindAnyObjectByType<LobbyDataHolder>();

        internal bool CanStart(LobbyDataHolder lobby)
        {
            holder = lobby;
            return !string.IsNullOrEmpty(lobby.LocalAdmissionTicket) &&
                (!lobby.CurrentLobby.IsOwner || lobby.HostAdmissionTickets != null);
        }

        protected override Task<AuthenticationRequest<string>> GetClientPayload()
        {
            string ticket = holder != null ? holder.LocalAdmissionTicket : null;
            return Task.FromResult(new AuthenticationRequest<string>(ticket ?? string.Empty));
        }

        protected override Task<AuthenticationResponse> ValidateClientPayload(Connection connection, string ticket)
        {
            bool locked = holder != null && holder.CurrentLobby.IsLocked;
            bool allowed = !locked ||
                (holder.HostAdmissionTickets != null && holder.HostAdmissionTickets.Contains(ticket) &&
                 !activeTickets.ContainsValue(ticket) && !activeTickets.ContainsKey(connection));

            if (locked && allowed)
                activeTickets.Add(connection, ticket);

            // Never log the ticket itself.
            Debug.Log($"[Admission] connection {connection} locked={locked} admitted={allowed}");
            return Task.FromResult(new AuthenticationResponse { success = allowed });
        }

        protected override void UnAuthenticateClient(Connection connection) => activeTickets.Remove(connection);
    }
}
