using System.Collections.Generic;
using System.Threading.Tasks;

namespace PurrLobby
{
    internal interface IRoomCodeLobbyProvider
    {
        bool IsJoining { get; }
        bool AdmissionPending { get; }
        bool IsLocallyAdmitted { get; }
        string AdmissionStatus { get; }
        /// <summary>The host's current password (in memory only, host side); null when the room is public.</summary>
        string HostPassword { get; }
        Task<Lobby> CreateLobbyAsync(int maxPlayers, Dictionary<string, string> properties, string password);
        void SubmitPassword(string password);
        /// <summary>Sets the room code if no other open room uses it. Returns null on success, else a short reason.</summary>
        Task<string> SetRoomCodeAsync(string code);
        /// <summary>Steam lobby ID of the open room with this code, or null when none is found.</summary>
        Task<string> FindLobbyByCodeAsync(string code);
        /// <summary>Host only: a non-empty password locks the room (current members stay admitted); null or empty makes it public.</summary>
        bool TrySetPassword(string password);
        /// <summary>Host only, before the run: removes a member. They leave on their side and are bounced if they rejoin this room.</summary>
        bool TryKickMember(string memberId);
        /// <summary>True when the host has removed the local player from the current room.</summary>
        bool IsLocallyKicked { get; }
        bool TryStartRun(LobbyDataHolder holder);
        bool TryJoinStartedRun(LobbyDataHolder holder);
    }
}
