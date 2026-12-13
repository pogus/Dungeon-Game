#if (STEAMWORKS_NET || STEAMWORKS_NET_PACKAGE) && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Steamworks;
using UnityEngine;

namespace PurrLobby.Providers
{
    public partial class SteamLobbyProvider
    {
        internal const int PasswordLimit = 64;
        private const int AdmissionChannel = 103;
        private const string ProtocolKey = "RoomProtocol";
        private const string ProtocolVersion = "1";
        // SteamNetworkingSend_Reliable and SteamNetworkingSend_AutoRestartBrokenSession (SDK 1.60).
        private const int ReliableWithAutoRestart = 8 | 32;
        private const float RetrySeconds = 2f;

        private readonly IntPtr[] admissionMessages = new IntPtr[16];
        private readonly Dictionary<ulong, float> nextAttempts = new();
        private readonly Dictionary<ulong, string> tickets = new();
        private Callback<SteamNetworkingMessagesSessionRequest_t> admissionRequests;
        private string hostPassword;
        private string clientTicket;
        private string pendingAttempt;
        private float responseDeadline;
        private float nextSubmission;
        public string AdmissionStatus { get; private set; }
        public string HostPassword => IsOwner ? hostPassword : null;
        public bool AdmissionPending => pendingAttempt != null;
        private bool HasClientTicket => clientTicket != null;
        public bool IsLocallyAdmitted => _currentLobby != CSteamID.Nil && IsSteamClientAvailable &&
            (IsOwner || SteamMatchmaking.GetLobbyData(_currentLobby, "Locked") != "1" ||
             (HasClientTicket && IsAdmitted(_currentLobby, SteamUser.GetSteamID())));
        public bool IsJoining { get; private set; }

        private bool IsOwner => roomHost == SteamUser.GetSteamID() && IsOriginalHostPresent;
        private bool IsOriginalHostPresent => roomHost != CSteamID.Nil && SteamMatchmaking.GetLobbyOwner(_currentLobby) == roomHost;
        private bool HasStarted => SteamMatchmaking.GetLobbyData(_currentLobby, "Started") == "True";

        private static string FormatId(ulong id) => id.ToString(CultureInfo.InvariantCulture);
        private static string AdmissionKey(ulong id) => "Adm_" + FormatId(id);

        private bool IsAdmitted(CSteamID lobby, CSteamID member)
        {
            return SteamMatchmaking.GetLobbyData(lobby, "Locked") != "1"
                || member == SteamMatchmaking.GetLobbyOwner(lobby)
                || (lobby == _currentLobby && IsOwner ? tickets.ContainsKey(member.m_SteamID) :
                   SteamMatchmaking.GetLobbyData(lobby, AdmissionKey(member.m_SteamID)) == "1");
        }

        private bool IsCurrentMember(CSteamID member)
        {
            int count = SteamMatchmaking.GetNumLobbyMembers(_currentLobby);
            for (int i = 0; i < count; i++)
                if (SteamMatchmaking.GetLobbyMemberByIndex(_currentLobby, i) == member)
                    return true;
            return false;
        }

        private void AcceptAdmissionSession(SteamNetworkingMessagesSessionRequest_t request)
        {
            if (_currentLobby == CSteamID.Nil || HasStarted)
                return;

            var remote = request.m_identityRemote;
            if (!IsOwner)
            {
                // The host may push a ticket when it locks a room this member joined while it was public.
                if (IsOriginalHostPresent && remote.GetSteamID() == roomHost)
                    SteamNetworkingMessages.AcceptSessionWithUser(ref remote);
                return;
            }

            if (hostPassword != null && IsCurrentMember(remote.GetSteamID()))
                SteamNetworkingMessages.AcceptSessionWithUser(ref remote);
        }

        public void SubmitPassword(string password)
        {
            if (_currentLobby == CSteamID.Nil || !IsOriginalHostPresent || IsOwner || HasStarted || AdmissionPending || HasClientTicket)
                return;
            if (string.IsNullOrEmpty(password) || password.Length > PasswordLimit)
            {
                AdmissionStatus = "Enter a password (1-64 characters).";
                return;
            }
            if (Time.unscaledTime < nextSubmission)
            {
                AdmissionStatus = "Wait a moment, then try again.";
                return;
            }

            string attempt = Guid.NewGuid().ToString("N");
            nextSubmission = Time.unscaledTime + RetrySeconds;
            if (!SendAdmission(roomHost, attempt + "|" + password))
            {
                AdmissionStatus = "Couldn't reach the host. Try again.";
                return;
            }

            pendingAttempt = attempt;
            responseDeadline = Time.unscaledTime + 10f;
            AdmissionStatus = "Checking password...";
        }

        private bool SendAdmission(CSteamID recipient, string body)
        {
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID(recipient);
            byte[] bytes = Encoding.UTF8.GetBytes(FormatId(_currentLobby.m_SteamID) + "|" + body);
            var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                return SteamNetworkingMessages.SendMessageToUser(ref identity, pinned.AddrOfPinnedObject(),
                    (uint)bytes.Length, ReliableWithAutoRestart, AdmissionChannel) == EResult.k_EResultOK;
            }
            finally
            {
                Array.Clear(bytes, 0, bytes.Length);
                pinned.Free();
            }
        }

        private void Update()
        {
            if (_currentLobby == CSteamID.Nil || !IsSteamClientAvailable)
                return;

            if (AdmissionPending && Time.unscaledTime >= responseDeadline)
            {
                pendingAttempt = null;
                AdmissionStatus = "Host didn't respond. Try again.";
            }

            int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(AdmissionChannel, admissionMessages, admissionMessages.Length);
            for (int i = 0; i < count; i++)
            {
                var pointer = admissionMessages[i];
                try
                {
                    var message = Marshal.PtrToStructure<SteamNetworkingMessage_t>(pointer);
                    if (message.m_cbSize <= 0 || message.m_cbSize > 512)
                        continue;

                    byte[] data = new byte[message.m_cbSize];
                    Marshal.Copy(message.m_pData, data, 0, data.Length);
                    string payload = Encoding.UTF8.GetString(data);
                    Array.Clear(data, 0, data.Length);
                    HandleAdmission(message.m_identityPeer.GetSteamID(), payload);
                }
                finally
                {
                    SteamNetworkingMessage_t.Release(pointer);
                }
            }
        }

        private void HandleAdmission(CSteamID sender, string payload)
        {
            string[] parts = payload.Split(new[] { '|' }, 3);
            if (parts.Length != 3 || parts[0] != FormatId(_currentLobby.m_SteamID) ||
                !Guid.TryParseExact(parts[1], "N", out _))
                return;

            string attempt = parts[1];
            string body = parts[2];
            if (IsOwner)
            {
                if (hostPassword == null || HasStarted || !IsCurrentMember(sender))
                    return;

                ulong id = sender.m_SteamID;
                if (nextAttempts.TryGetValue(id, out float next) && Time.unscaledTime < next)
                {
                    SendAdmission(sender, attempt + "|wait");
                    return;
                }

                nextAttempts[id] = Time.unscaledTime + RetrySeconds;
                if (!string.Equals(hostPassword, body, StringComparison.Ordinal))
                {
                    SendAdmission(sender, attempt + "|wrong");
                    return;
                }

                bool alreadyAdmitted = tickets.TryGetValue(id, out string ticket);
                if (!alreadyAdmitted)
                {
                    ticket = Guid.NewGuid().ToString("N");
                    if (!SteamMatchmaking.SetLobbyData(_currentLobby, AdmissionKey(id), "1"))
                    {
                        SendAdmission(sender, attempt + "|unavailable");
                        return;
                    }
                }

                if (!SendAdmission(sender, attempt + "|" + ticket))
                {
                    if (!alreadyAdmitted)
                        SteamMatchmaking.DeleteLobbyData(_currentLobby, AdmissionKey(id));
                    return;
                }

                tickets[id] = ticket;
                PublishCurrentLobby();
                return;
            }

            if (sender != roomHost || !IsOriginalHostPresent)
                return;

            if (body.StartsWith(GrantPrefix, StringComparison.Ordinal))
            {
                string granted = body.Substring(GrantPrefix.Length);
                if (Guid.TryParseExact(granted, "N", out _))
                {
                    clientTicket = granted;
                    pendingAttempt = null;
                    AdmissionStatus = null;
                    PublishCurrentLobby();
                }
                return;
            }

            if (attempt != pendingAttempt)
                return;

            pendingAttempt = null;
            if (Guid.TryParseExact(body, "N", out _))
            {
                clientTicket = body;
                AdmissionStatus = "Password accepted.";
                PublishCurrentLobby();
            }
            else
            {
                AdmissionStatus = body switch
                {
                    "wrong" => "Wrong password, try again",
                    "wait" => "Wait a moment, then try again.",
                    _ => "Couldn't confirm admission. Try again."
                };
            }
        }

        private void ClearAdmission()
        {
            tickets.Clear();
            nextAttempts.Clear();
            hostPassword = null;
            clientTicket = null;
            pendingAttempt = null;
            nextSubmission = 0;
            AdmissionStatus = null;
        }

        private const string GrantPrefix = "grant:";

        public async Task<string> SetRoomCodeAsync(string code)
        {
            if (_currentLobby == CSteamID.Nil || !IsOwner || HasStarted)
                return "Only the host can change the room code.";
            if (!RoomCode.TryNormalize(code, out code))
                return "Room codes are 4-12 letters or digits.";
            if (SteamMatchmaking.GetLobbyData(_currentLobby, RoomCode.EditKey) == code)
                return null;

            var lobby = _currentLobby;
            string other = await FindLobbyByCodeAsync(code);
            if (lobby != _currentLobby || !IsOwner || HasStarted)
                return "The room changed. Try again.";
            if (other != null && other != FormatId(_currentLobby.m_SteamID))
                return "Another room already uses " + code + ".";

            if (!SteamMatchmaking.SetLobbyData(_currentLobby, RoomCode.EditKey, code))
                return "Couldn't update the room code.";

            PublishCurrentLobby();
            return null;
        }

        private static string KickKey(ulong id) => "Kick_" + FormatId(id);

        private const uint KickCooldownSeconds = 10;

        public int KickSecondsLeft
        {
            get
            {
                if (_currentLobby == CSteamID.Nil || IsOwner ||
                    !uint.TryParse(SteamMatchmaking.GetLobbyData(_currentLobby, KickKey(SteamUser.GetSteamID().m_SteamID)),
                        NumberStyles.None, CultureInfo.InvariantCulture, out uint until))
                    return 0;
                uint now = SteamUtils.GetServerRealTime();
                return until > now ? (int)Math.Min(until - now, KickCooldownSeconds) : 0;
            }
        }

        public bool TryKickMember(string memberId)
        {
            if (_currentLobby == CSteamID.Nil || !IsOwner || HasStarted ||
                !ulong.TryParse(memberId, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id))
                return false;

            var member = new CSteamID(id);
            if (member == roomHost || member == SteamUser.GetSteamID())
                return false;

            // Steam has no lobby kick: the end time tells the member's game to leave, and keeps them out until then.
            if (!SteamMatchmaking.SetLobbyData(_currentLobby, KickKey(id),
                    FormatId(SteamUtils.GetServerRealTime() + KickCooldownSeconds)))
                return false;
            tickets.Remove(id);
            SteamMatchmaking.DeleteLobbyData(_currentLobby, AdmissionKey(id));
            PublishCurrentLobby();
            return true;
        }

        public bool TrySetPassword(string password)
        {
            if (_currentLobby == CSteamID.Nil || !IsOwner || HasStarted)
                return false;

            if (string.IsNullOrEmpty(password))
            {
                hostPassword = null;
                if (!SteamMatchmaking.SetLobbyData(_currentLobby, "Locked", "0"))
                    return false;
                PublishCurrentLobby();
                return true;
            }

            if (password.Length > PasswordLimit)
                return false;

            hostPassword = password;
            if (SteamMatchmaking.GetLobbyData(_currentLobby, "Locked") != "1")
            {
                // Everyone already in the room keeps their seat: admit them before the lock is published.
                int count = SteamMatchmaking.GetNumLobbyMembers(_currentLobby);
                for (int i = 0; i < count; i++)
                {
                    var member = SteamMatchmaking.GetLobbyMemberByIndex(_currentLobby, i);
                    if (member == roomHost)
                        continue;
                    ulong id = member.m_SteamID;
                    if (!tickets.TryGetValue(id, out string ticket))
                    {
                        ticket = Guid.NewGuid().ToString("N");
                        tickets[id] = ticket;
                    }
                    SteamMatchmaking.SetLobbyData(_currentLobby, AdmissionKey(id), "1");
                    SendAdmission(member, Guid.NewGuid().ToString("N") + "|" + GrantPrefix + ticket);
                }

                if (!SteamMatchmaking.SetLobbyData(_currentLobby, "Locked", "1"))
                    return false;
            }

            PublishCurrentLobby();
            return true;
        }

        public bool TryStartRun(LobbyDataHolder holder)
        {
            if (_currentLobby == CSteamID.Nil || !IsOwner || HasStarted)
                return false;

            var lobby = ReadCurrentLobby();
            // Everyone in the room starts together: nobody is left behind, waiting or not ready.
            if (!lobby.Members.TrueForAll(member => !member.WaitingForPassword && member.IsReady) ||
                !RoomCode.TryNormalize(lobby.GetProperty(RoomCode.EditKey), out string code))
                return false;

            if (!SteamMatchmaking.SetLobbyJoinable(_currentLobby, false))
                return false;

            if (!SteamMatchmaking.SetLobbyData(_currentLobby, RoomCode.RunKey, code) ||
                !SteamMatchmaking.SetLobbyData(_currentLobby, "Started", "True"))
            {
                SteamMatchmaking.DeleteLobbyData(_currentLobby, RoomCode.RunKey);
                SteamMatchmaking.SetLobbyJoinable(_currentLobby, true);
                return false;
            }

            if (lobby.IsLocked)
            {
                holder.LocalAdmissionTicket = Guid.NewGuid().ToString("N");
                holder.HostAdmissionTickets = new HashSet<string> { holder.LocalAdmissionTicket };
                foreach (var member in lobby.Members)
                {
                    if (!member.WaitingForPassword &&
                        ulong.TryParse(member.Id, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id) &&
                        tickets.TryGetValue(id, out string ticket))
                        holder.HostAdmissionTickets.Add(ticket);
                }
            }

            hostPassword = null;
            holder.HostSteamId = FormatId(roomHost.m_SteamID);
            holder.SetCurrentLobby(ReadCurrentLobby());
            SteamMatchmaking.SetLobbyGameServer(_currentLobby, 0, 0, roomHost);
            return true;
        }

        public bool TryJoinStartedRun(LobbyDataHolder holder)
        {
            if (_currentLobby == CSteamID.Nil || !IsOriginalHostPresent || IsOwner || !HasStarted)
                return false;

            var lobby = ReadCurrentLobby();
            if (!RoomCode.TryNormalize(lobby.GetProperty(RoomCode.RunKey), out _) ||
                !IsAdmitted(_currentLobby, SteamUser.GetSteamID()) ||
                (lobby.IsLocked && !HasClientTicket))
                return false;

            holder.LocalAdmissionTicket = clientTicket;
            holder.HostSteamId = FormatId(roomHost.m_SteamID);
            holder.SetCurrentLobby(lobby);
            return true;
        }

        private Lobby ReadCurrentLobby()
        {
            return LobbyFactory.Create(
                SteamMatchmaking.GetLobbyData(_currentLobby, "Name"),
                FormatId(_currentLobby.m_SteamID),
                SteamMatchmaking.GetLobbyMemberLimit(_currentLobby),
                IsOwner,
                GetLobbyUsers(_currentLobby),
                GetLobbyProperties(_currentLobby));
        }

        private void PublishCurrentLobby() => OnLobbyUpdated?.Invoke(ReadCurrentLobby());
    }
}

#endif
