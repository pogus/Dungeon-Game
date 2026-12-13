#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

#if STEAMWORKS_NET
#define STEAMWORKS_NET_PACKAGE
#endif

using PurrNet.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
#if STEAMWORKS_NET_PACKAGE && !DISABLESTEAMWORKS
using Steamworks;
#endif
using UnityEngine;
using UnityEngine.Events;

namespace PurrLobby.Providers
{
    public partial class SteamLobbyProvider : MonoBehaviour
#if STEAMWORKS_NET_PACKAGE && !DISABLESTEAMWORKS
        , ILobbyProvider, IRoomCodeLobbyProvider
#endif
    {
        public enum LobbyType
        {
            Private,
            FriendsOnly,
            Public,
        }

#if STEAMWORKS_NET_PACKAGE && !DISABLESTEAMWORKS
        public LobbyType lobbyType = LobbyType.Public;
        public int maxLobbiesToFind = 10;

        public event UnityAction<string> OnLobbyJoinFailed;
        public event UnityAction OnLobbyLeft;
        public event UnityAction<Lobby> OnLobbyUpdated;
        public event UnityAction<List<LobbyUser>> OnLobbyPlayerListUpdated;
        public event UnityAction<List<FriendUser>> OnFriendListPulled;
        public event UnityAction<string> OnError;
        
        [SerializeField] private bool handleSteamInit = false;

        private Steamworks.CallResult<Steamworks.LobbyCreated_t> _LobbyCreated;
        private Steamworks.CallResult<Steamworks.LobbyEnter_t> _LobbyEnter;
        private Steamworks.CallResult<Steamworks.LobbyMatchList_t> _LobbyMatchList;

        private Steamworks.CSteamID _currentLobby = Steamworks.CSteamID.Nil;
        private CSteamID roomHost;

#pragma warning disable IDE0052 // Remove unread private members
        private Steamworks.Callback<Steamworks.LobbyDataUpdate_t> _lobbyDataUpdateCallback;
        private Steamworks.Callback<Steamworks.AvatarImageLoaded_t> _avatarImageLoadedCallback;
        private Steamworks.Callback<Steamworks.LobbyChatUpdate_t> _lobbyChatUpdateCallback;
        private Steamworks.Callback<Steamworks.GameLobbyJoinRequested_t> _gameLobbyJoinRequestedCallback;
#pragma warning restore IDE0052 // Remove unread private members

        public bool IsSteamClientAvailable
        {
            get
            {
                try
                {
                    Steamworks.InteropHelp.TestIfAvailableClient();
                    return true;
                }
                catch
                {
                    return false;
                }
            }
        }

        public Task<Lobby> CreateLobbyAsync(int maxPlayers, Dictionary<string, string> lobbyProperties = null) =>
            CreateLobbyAsync(maxPlayers, lobbyProperties, null);

        public async Task<Lobby> CreateLobbyAsync(int maxPlayers, Dictionary<string, string> lobbyProperties, string password)
        {
            if (!IsSteamClientAvailable || IsJoining || _currentLobby != CSteamID.Nil ||
                (password != null && (password.Length == 0 || password.Length > PasswordLimit)))
                return default;

            IsJoining = true;

            _LobbyCreated ??= Steamworks.CallResult<Steamworks.LobbyCreated_t>.Create();

            var tcs = new TaskCompletionSource<bool>();
            Steamworks.CSteamID lobbyId = Steamworks.CSteamID.Nil;
            var lobbyName = $"{Steamworks.SteamFriends.GetPersonaName()}'s Lobby";

            var handle = SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePrivate, maxPlayers);
            _LobbyCreated.Set(handle, (result, ioError) =>
            {
                if(!ioError && result.m_eResult == Steamworks.EResult.k_EResultOK)
                {
                    lobbyId = new Steamworks.CSteamID(result.m_ulSteamIDLobby);
                    tcs.TrySetResult(true);
                }
                else
                    tcs.TrySetResult(false);
            });

            bool created = await tcs.Task;
            IsJoining = false;
            if (!created)
                return default;

            ClearAdmission();
            _currentLobby = lobbyId;
            roomHost = SteamUser.GetSteamID();
            hostPassword = password;

            if (lobbyProperties != null)
            {
                foreach (var prop in lobbyProperties)
                {
                    Steamworks.SteamMatchmaking.SetLobbyData(lobbyId, prop.Key, prop.Value);
                }
            }

            if (!SteamMatchmaking.SetLobbyData(lobbyId, "Name", lobbyName) ||
                !SteamMatchmaking.SetLobbyData(lobbyId, "Locked", password != null ? "1" : "0") ||
                !SteamMatchmaking.SetLobbyData(lobbyId, RoomCode.EditKey, RoomCode.RandomCode()) ||
                !SteamMatchmaking.SetLobbyData(lobbyId, "Started", "False") ||
                !SteamMatchmaking.SetLobbyData(lobbyId, ProtocolKey, ProtocolVersion) ||
                !SteamMatchmaking.SetLobbyType(lobbyId, (ELobbyType)lobbyType))
            {
                await LeaveLobbyAsync();
                return default;
            }

            return ReadCurrentLobby();
        }

        public Task<List<FriendUser>> GetFriendsAsync(LobbyManager.FriendFilter filter)
        {
            if (!IsSteamClientAvailable)
                return default;

            var friends = new List<FriendUser>();
            int friendCount = Steamworks.SteamFriends.GetFriendCount(Steamworks.EFriendFlags.k_EFriendFlagImmediate);

            for (int i = 0; i < friendCount; i++)
            {
                var steamID = Steamworks.SteamFriends.GetFriendByIndex(i, Steamworks.EFriendFlags.k_EFriendFlagImmediate);
                bool shouldAdd = filter switch
                {
                    LobbyManager.FriendFilter.InThisGame => Steamworks.SteamFriends.GetFriendGamePlayed(steamID, out Steamworks.FriendGameInfo_t gameInfo) &&
                                                            gameInfo.m_gameID.AppID() == Steamworks.SteamUtils.GetAppID(),
                    LobbyManager.FriendFilter.Online => Steamworks.SteamFriends.GetFriendPersonaState(steamID) == Steamworks.EPersonaState.k_EPersonaStateOnline,
                    LobbyManager.FriendFilter.All => true,
                    _ => false
                };

                if (shouldAdd)
                    friends.Add(CreateFriendUser(steamID));
            }

            return Task.FromResult(friends);
        }

        public Task<string> GetLobbyDataAsync(string key)
        {
            if (!IsSteamClientAvailable)
                return Task.FromResult(string.Empty);

            return Task.FromResult(Steamworks.SteamMatchmaking.GetLobbyData(_currentLobby, key));
        }

        public Task<List<LobbyUser>> GetLobbyMembersAsync()
        {
            if (!IsSteamClientAvailable)
                return Task.FromResult(new List<LobbyUser>());

            return Task.FromResult(GetLobbyUsers(_currentLobby));
        }

        public Task<string> GetLocalUserIdAsync()
        {
            if (!IsSteamClientAvailable)
                return Task.FromResult(string.Empty);

            return Task.FromResult(Steamworks.SteamUser.GetSteamID().m_SteamID.ToString(CultureInfo.InvariantCulture));
        }

        public Task InitializeAsync()
        {
            _avatarImageLoadedCallback = Steamworks.Callback<Steamworks.AvatarImageLoaded_t>.Create(OnAvatarImageLoaded);
            _lobbyDataUpdateCallback = Steamworks.Callback<Steamworks.LobbyDataUpdate_t>.Create(OnLobbyDataUpdate);
            _lobbyChatUpdateCallback = Steamworks.Callback<Steamworks.LobbyChatUpdate_t>.Create(OnLobbyChatUpdate);
            _gameLobbyJoinRequestedCallback = Steamworks.Callback<Steamworks.GameLobbyJoinRequested_t>.Create(OnGameLobbyJoinRequested);

            admissionRequests = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(AcceptAdmissionSession);

            if (handleSteamInit)
                HandleSteamInit();
            
            return Task.CompletedTask;
        }

        private void HandleSteamInit()
        {
            if (handleSteamInit)
            {
                if (!SteamAPI.Init())
                {
                    PurrLogger.LogError("SteamAPI initialization failed.");
                    OnError?.Invoke("SteamAPI initialization failed.");
                    return;
                }
#if UNITY_EDITOR
                TrackEditorSteamInit();
#endif
                RunSteamCallbacks();
            }
        }
        
        // Must outlive this provider: it is destroyed with MainMenu, but SteamTransport in Lobby_scene still needs
        // SteamAPI.RunCallbacks() for its connection-status callbacks (otherwise the client hangs at "Connecting").
        // One loop per play session; it ends when Play/the app stops.
        private static bool steamCallbackLoopRunning;

#if UNITY_EDITOR
        // The editor process outlives Play mode, and so does the native Steam API. Without a shutdown the host's
        // P2P listen socket from the last Play session stays open and the next host start fails with
        // "[SteamServer] Failed to create listen socket." (no player spawns). Shut Steam down once Play has
        // fully ended (every object destroyed), as many times as it was initialised in that session.
        private static int editorSteamInits;

        private static void TrackEditorSteamInit()
        {
            if (editorSteamInits++ == 0)
                UnityEditor.EditorApplication.playModeStateChanged += ShutdownSteamAfterPlay;
        }

        private static void ShutdownSteamAfterPlay(UnityEditor.PlayModeStateChange change)
        {
            if (change != UnityEditor.PlayModeStateChange.EnteredEditMode)
                return;
            UnityEditor.EditorApplication.playModeStateChanged -= ShutdownSteamAfterPlay;
            for (; editorSteamInits > 0; editorSteamInits--)
            {
                try { SteamAPI.Shutdown(); }
                catch (Exception e) { Debug.LogWarning("[SteamLobbyProvider] Steam shutdown after Play: " + e.Message); }
            }
            Debug.Log("[SteamLobbyProvider] Steam shut down after Play (frees the host listen socket).");
        }
#endif

        private static async void RunSteamCallbacks()
        {
            if (steamCallbackLoopRunning) return;
            steamCallbackLoopRunning = true;
            try
            {
                while (Application.isPlaying)
                {
                    SteamAPI.RunCallbacks();
                    await Task.Delay(16);
                }
            }
            finally
            {
                steamCallbackLoopRunning = false;
            }
        }

        public Task InviteFriendAsync(FriendUser user)
        {
            if (IsSteamClientAvailable && _currentLobby != CSteamID.Nil && !HasStarted &&
                ulong.TryParse(user.Id, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            {
                var steamID = new Steamworks.CSteamID(id);
                Steamworks.SteamMatchmaking.InviteUserToLobby(_currentLobby, steamID);
            }

            return Task.FromResult(Task.CompletedTask);
        }

        public async Task<Lobby> JoinLobbyAsync(string lobbyId)
        {
            if (IsJoining || _currentLobby != CSteamID.Nil)
                return default;
            if (!IsSteamClientAvailable ||
                !ulong.TryParse(lobbyId, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id) ||
                !new CSteamID(id).IsValid())
            {
                OnLobbyJoinFailed?.Invoke("Enter a valid Steam Lobby ID.");
                return default;
            }

            IsJoining = true;
            ClearAdmission();
            _LobbyEnter ??= Steamworks.CallResult<Steamworks.LobbyEnter_t>.Create();

            var tcs = new TaskCompletionSource<bool>();
            var cLobbyId = new Steamworks.CSteamID(id);
            var handle = Steamworks.SteamMatchmaking.JoinLobby(cLobbyId);

            _LobbyEnter.Set(handle, (result, ioError) =>
            {
                if (!ioError && result.m_EChatRoomEnterResponse == (uint)Steamworks.EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
                {
                    _currentLobby = new Steamworks.CSteamID(result.m_ulSteamIDLobby);
                    tcs.TrySetResult(true);
                }
                else
                {
                    tcs.TrySetResult(false);
                }
            });

            bool joined = await tcs.Task;
            IsJoining = false;
            if (!joined)
            {
                OnLobbyJoinFailed?.Invoke($"Failed to join lobby {lobbyId}.");
                return default;
            }

            roomHost = SteamMatchmaking.GetLobbyOwner(_currentLobby);
            if (HasStarted)
            {
                await LeaveLobbyAsync();
                OnLobbyJoinFailed?.Invoke("The run has already started.");
                return default;
            }

            if (roomHost == CSteamID.Nil ||
                SteamMatchmaking.GetLobbyData(_currentLobby, ProtocolKey) != ProtocolVersion)
            {
                await LeaveLobbyAsync();
                OnLobbyJoinFailed?.Invoke("This lobby uses a different version of the game.");
                return default;
            }

            var lobby = ReadCurrentLobby();

            OnLobbyUpdated?.Invoke(lobby);
            return lobby;
        }

        public Task LeaveLobbyAsync()
        {
            if (!IsSteamClientAvailable || _currentLobby == Steamworks.CSteamID.Nil) 
                return Task.CompletedTask;

            if (IsOwner) SteamMatchmaking.SetLobbyJoinable(_currentLobby, false);
            Steamworks.SteamMatchmaking.LeaveLobby(_currentLobby);
            _currentLobby = CSteamID.Nil;
            roomHost = CSteamID.Nil;
            ClearAdmission();
            OnLobbyLeft?.Invoke();
            return Task.CompletedTask;
        }

        public Task LeaveLobbyAsync(string lobbyId)
        {
            if (IsSteamClientAvailable && !string.IsNullOrEmpty(lobbyId) && ulong.TryParse(lobbyId, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            {
                var cLobbyId = new Steamworks.CSteamID(id);
                if (cLobbyId == _currentLobby) return LeaveLobbyAsync();
                Steamworks.SteamMatchmaking.LeaveLobby(cLobbyId);
            }

            return Task.CompletedTask;
        }

        public async Task<List<Lobby>> SearchLobbiesAsync(int maxRoomsToFind = 10, Dictionary<string, string> filters = null)
        {
            if (!IsSteamClientAvailable)
                return new List<Lobby>();

            var tcs = new TaskCompletionSource<List<Lobby>>();
            var results = new List<Lobby>();

            if (filters != null)
            {
                foreach (var filter in filters)
                {
                    Steamworks.SteamMatchmaking.AddRequestLobbyListStringFilter(filter.Key, filter.Value, Steamworks.ELobbyComparison.k_ELobbyComparisonEqual);
                }
            }

            SteamMatchmaking.AddRequestLobbyListStringFilter(ProtocolKey, ProtocolVersion, ELobbyComparison.k_ELobbyComparisonEqual);
            Steamworks.SteamMatchmaking.AddRequestLobbyListStringFilter("Started", "False", Steamworks.ELobbyComparison.k_ELobbyComparisonEqual);
            Steamworks.SteamMatchmaking.AddRequestLobbyListResultCountFilter(maxLobbiesToFind);

            _LobbyMatchList ??= Steamworks.CallResult<Steamworks.LobbyMatchList_t>.Create();
            _LobbyMatchList.Set(Steamworks.SteamMatchmaking.RequestLobbyList(), (result, ioError) =>
            {
                int totalLobbies = (int)result.m_nLobbiesMatching;

                for (int i = 0; i < totalLobbies; i++)
                {
                    var lobbyId = Steamworks.SteamMatchmaking.GetLobbyByIndex(i);
                    var lobbyProperties = GetLobbyProperties(lobbyId);
                    int maxPlayers = Steamworks.SteamMatchmaking.GetLobbyMemberLimit(lobbyId);

                    results.Add(new Lobby
                    {
                        Name = Steamworks.SteamMatchmaking.GetLobbyData(lobbyId, "Name"),
                        IsValid = true,
                        LobbyId = lobbyId.m_SteamID.ToString(CultureInfo.InvariantCulture),
                        MaxPlayers = maxPlayers,
                        Properties = lobbyProperties,
                        Members = GetLobbyUsers(lobbyId)
                    });
                }

                tcs.TrySetResult(results);
            });

            return await tcs.Task;
        }

        public Task SetIsReadyAsync(string userId, bool isReady)
        {
            //You can only set the ready state for your own user
            if (IsSteamClientAvailable && !string.IsNullOrEmpty(userId) && ulong.TryParse(userId, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                && Steamworks.SteamUser.GetSteamID().m_SteamID == id && _currentLobby != CSteamID.Nil &&
                !HasStarted && IsAdmitted(_currentLobby, SteamUser.GetSteamID()) &&
                (IsOwner || SteamMatchmaking.GetLobbyData(_currentLobby, "Locked") != "1" || HasClientTicket))
            {
                Steamworks.SteamMatchmaking.SetLobbyMemberData(_currentLobby, "IsReady", isReady.ToString());
                if (IsOwner)
                    SteamMatchmaking.SetLobbyData(_currentLobby, "UpdateTrigger", FormatId((ulong)DateTime.UtcNow.Ticks));
            }

            return Task.FromResult(Task.CompletedTask);
        }

        public Task SetLocalMemberDataAsync(string key, string value)
        {
            if (IsSteamClientAvailable && _currentLobby != Steamworks.CSteamID.Nil)
            {
                Steamworks.SteamMatchmaking.SetLobbyMemberData(_currentLobby, key, value);
                if (IsOwner)
                    SteamMatchmaking.SetLobbyData(_currentLobby, "UpdateTrigger", FormatId((ulong)DateTime.UtcNow.Ticks));
            }

            return Task.FromResult(Task.CompletedTask);
        }

        public Task SetLobbyDataAsync(string key, string value)
        {
            if (IsSteamClientAvailable)
                Steamworks.SteamMatchmaking.SetLobbyData(_currentLobby, key, value);

            return Task.FromResult(Task.CompletedTask);
        }

        public Task SetLobbyStartedAsync()
        {
            if (IsSteamClientAvailable)
            {
                Steamworks.SteamMatchmaking.SetLobbyGameServer(_currentLobby, 0, 0, Steamworks.SteamUser.GetSteamID());
                Steamworks.SteamMatchmaking.SetLobbyData(_currentLobby, "Started", "True");
            }

            return Task.FromResult(Task.CompletedTask);
        }

        public void SetLobbyStarted(Steamworks.CSteamID serverId)
        {
            if (IsSteamClientAvailable)
            {
                Steamworks.SteamMatchmaking.SetLobbyGameServer(_currentLobby, 0, 0, serverId);
                Steamworks.SteamMatchmaking.SetLobbyData(_currentLobby, "Started", "True");
            }
        }

        public void SetLobbyStarted(string address, short port)
        {
            if (IsSteamClientAvailable)
            {
                var ipAddress = System.Net.IPAddress.Parse(address);
                var ipBytes = ipAddress.GetAddressBytes();
                var ip = (uint)ipBytes[0] << 24;
                ip += (uint)ipBytes[1] << 16;
                ip += (uint)ipBytes[2] << 8;
                ip += (uint)ipBytes[3];
                Steamworks.SteamMatchmaking.SetLobbyGameServer(_currentLobby, ip, (ushort)port, Steamworks.CSteamID.Nil);
                Steamworks.SteamMatchmaking.SetLobbyData(_currentLobby, "Started", "True");
            }
        }

        public void SetLobbyStarted(string address, short port, Steamworks.CSteamID serverId)
        {
            if (IsSteamClientAvailable)
            {
                var ipAddress = System.Net.IPAddress.Parse(address);
                var ipBytes = ipAddress.GetAddressBytes();
                var ip = (uint)ipBytes[0] << 24;
                ip += (uint)ipBytes[1] << 16;
                ip += (uint)ipBytes[2] << 8;
                ip += (uint)ipBytes[3];
                Steamworks.SteamMatchmaking.SetLobbyGameServer(_currentLobby, ip, (ushort)port, Steamworks.CSteamID.Nil);
                Steamworks.SteamMatchmaking.SetLobbyData(_currentLobby, "Started", "True");
            }
        }

        public void Shutdown()
        {
            admissionRequests?.Dispose();
            admissionRequests = null;
        }

        private void OnDestroy()
        {
            Shutdown();
            _avatarImageLoadedCallback?.Dispose();
            _lobbyDataUpdateCallback?.Dispose();
            _lobbyChatUpdateCallback?.Dispose();
            _gameLobbyJoinRequestedCallback?.Dispose();
            _LobbyCreated?.Dispose();
            _LobbyEnter?.Dispose();
            _LobbyMatchList?.Dispose();
            ClearAdmission();
        }

        private List<LobbyUser> GetLobbyUsers(Steamworks.CSteamID lobbyId)
        {
            var users = new List<LobbyUser>();
            int memberCount = Steamworks.SteamMatchmaking.GetNumLobbyMembers(lobbyId);

            for (int i = 0; i < memberCount; i++)
            {
                var steamId = Steamworks.SteamMatchmaking.GetLobbyMemberByIndex(lobbyId, i);
                users.Add(CreateLobbyUser(steamId, lobbyId));
            }

            return users;
        }

        private LobbyUser CreateLobbyUser(Steamworks.CSteamID steamId, Steamworks.CSteamID lobbyId)
        {
            _avatarImageLoadedCallback ??= Steamworks.Callback<Steamworks.AvatarImageLoaded_t>.Create(OnAvatarImageLoaded);

            var displayName = Steamworks.SteamFriends.GetFriendPersonaName(steamId);
            var isReadyString = Steamworks.SteamMatchmaking.GetLobbyMemberData(lobbyId, steamId, "IsReady");
            var isReady = !string.IsNullOrEmpty(isReadyString) && isReadyString == "True";
            var characterId = Steamworks.SteamMatchmaking.GetLobbyMemberData(lobbyId, steamId, "Character");

            var avatarHandle = Steamworks.SteamFriends.GetLargeFriendAvatar(steamId);
            Texture2D avatar = null;

            if (avatarHandle != -1 && Steamworks.SteamUtils.GetImageSize(avatarHandle, out uint width, out uint height))
            {
                byte[] imageBuffer = new byte[width * height * 4];
                if (Steamworks.SteamUtils.GetImageRGBA(avatarHandle, imageBuffer, imageBuffer.Length))
                {
                    avatar = new Texture2D((int)width, (int)height, TextureFormat.RGBA32, false);
                    avatar.LoadRawTextureData(imageBuffer);
                    FlipTextureVertically(avatar);
                    avatar.Apply();
                }
            }

            return new LobbyUser
            {
                Id = steamId.m_SteamID.ToString(CultureInfo.InvariantCulture),
                DisplayName = displayName,
                IsReady = isReady,
                WaitingForPassword = !IsAdmitted(lobbyId, steamId),
                Avatar = avatar,
                CharacterId = characterId
            };
        }

        private void FlipTextureVertically(Texture2D texture)
        {
            var pixels = texture.GetPixels();
            int width = texture.width;
            int height = texture.height;

            for (int y = 0; y < height / 2; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    var topPixel = pixels[y * width + x];
                    var bottomPixel = pixels[(height - 1 - y) * width + x];

                    pixels[y * width + x] = bottomPixel;
                    pixels[(height - 1 - y) * width + x] = topPixel;
                }
            }

            texture.SetPixels(pixels);
        }

        private FriendUser CreateFriendUser(Steamworks.CSteamID steamId)
        {
            var displayName = Steamworks.SteamFriends.GetFriendPersonaName(steamId);

            var avatarHandle = Steamworks.SteamFriends.GetLargeFriendAvatar(steamId);
            Texture2D avatar = null;

            if (avatarHandle != -1 && Steamworks.SteamUtils.GetImageSize(avatarHandle, out uint width, out uint height))
            {
                byte[] imageBuffer = new byte[width * height * 4];
                if (Steamworks.SteamUtils.GetImageRGBA(avatarHandle, imageBuffer, imageBuffer.Length))
                {
                    avatar = new Texture2D((int)width, (int)height, TextureFormat.RGBA32, false);
                    avatar.LoadRawTextureData(imageBuffer);
                    FlipTextureVertically(avatar);
                    avatar.Apply();
                }
            }

            return new FriendUser()
            {
                Id = steamId.m_SteamID.ToString(CultureInfo.InvariantCulture),
                DisplayName = displayName,
                Avatar = avatar
            };
        }

        private void OnAvatarImageLoaded(Steamworks.AvatarImageLoaded_t callback)
        {
            var steamId = callback.m_steamID;
            if (callback.m_iImage == -1)
            {
                PurrLogger.LogWarning($"Failed to load avatar for user {steamId}");
                return;
            }

            if (Steamworks.SteamUtils.GetImageSize(callback.m_iImage, out uint width, out uint height))
            {
                byte[] imageBuffer = new byte[width * height * 4];
                if (Steamworks.SteamUtils.GetImageRGBA(callback.m_iImage, imageBuffer, imageBuffer.Length))
                {
                    Texture2D avatar = new Texture2D((int)width, (int)height, TextureFormat.RGBA32, false);
                    avatar.LoadRawTextureData(imageBuffer);
                    FlipTextureVertically(avatar);
                    avatar.Apply();

                    UpdateUserAvatar(steamId, avatar);
                }
            }
        }

        private void UpdateUserAvatar(Steamworks.CSteamID steamId, Texture2D avatar)
        {
            if (!_currentLobby.IsValid())
                return;
            var updatedMembers = GetLobbyUsers(_currentLobby);
            if (updatedMembers == null || updatedMembers.Count <= 0)
                return;

            for (int i = 0; i < updatedMembers.Count; i++)
            {
                if (updatedMembers[i].Id == steamId.m_SteamID.ToString(CultureInfo.InvariantCulture))
                {
                    var updatedUser = updatedMembers[i];
                    updatedUser.Avatar = avatar;
                    updatedMembers[i] = updatedUser;
                    break;
                }
            }

            var updatedLobby = ReadCurrentLobby();
            updatedLobby.Members = updatedMembers;

            OnLobbyUpdated?.Invoke(updatedLobby);
        }

        private void OnLobbyDataUpdate(Steamworks.LobbyDataUpdate_t callback)
        {
            if (_currentLobby.m_SteamID != callback.m_ulSteamIDLobby || roomHost == CSteamID.Nil)
                return;
            if (SteamMatchmaking.GetLobbyOwner(_currentLobby) != roomHost)
            {
                _ = LeaveLobbyAsync();
                return;
            }

            if (callback.m_bSuccess != 0)
                PublishCurrentLobby();
        }

        private Dictionary<string, string> GetLobbyProperties(Steamworks.CSteamID lobbyId)
        {
            // Steam treats lobby keys as case-insensitive, so lookups here must too.
            var properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int propertyCount = Steamworks.SteamMatchmaking.GetLobbyDataCount(lobbyId);

            for (int i = 0; i < propertyCount; i++)
            {
                string key = string.Empty;
                string value = string.Empty;
                int keySize = 256;
                int valueSize = 256;

                bool success = Steamworks.SteamMatchmaking.GetLobbyDataByIndex(
                    lobbyId,
                    i,
                    out key,
                    keySize,
                    out value,
                    valueSize
                );

                if (success)
                {
                    key = key.TrimEnd('\0');
                    value = value.TrimEnd('\0');
                    properties[key] = value;
                }
            }

            return properties;
        }

        private void OnLobbyChatUpdate(Steamworks.LobbyChatUpdate_t callback)
        {
            if (_currentLobby.m_SteamID != callback.m_ulSteamIDLobby || roomHost == CSteamID.Nil)
                return;
            if (SteamMatchmaking.GetLobbyOwner(_currentLobby) != roomHost)
            {
                _ = LeaveLobbyAsync();
                return;
            }

            var stateChange = (Steamworks.EChatMemberStateChange)callback.m_rgfChatMemberStateChange;

            // Rooms can be locked and unlocked while open, so always forget a departed member's admission.
            if (IsOwner && !stateChange.HasFlag(EChatMemberStateChange.k_EChatMemberStateChangeEntered))
            {
                ulong id = callback.m_ulSteamIDUserChanged;
                tickets.Remove(id);
                SteamMatchmaking.DeleteLobbyData(_currentLobby, AdmissionKey(id));
            }

            PublishCurrentLobby();
        }

        private void OnGameLobbyJoinRequested(Steamworks.GameLobbyJoinRequested_t callback)
        {
            var lobbyId = callback.m_steamIDLobby;

            if (_currentLobby == CSteamID.Nil && !IsJoining)
                _ = JoinLobbyAsync(FormatId(lobbyId.m_SteamID));
        }

        private Steamworks.CallResult<Steamworks.LobbyMatchList_t> _codeSearch;

        public async Task<string> FindLobbyByCodeAsync(string code)
        {
            if (!IsSteamClientAvailable || !RoomCode.TryNormalize(code, out code))
                return null;

            SteamMatchmaking.AddRequestLobbyListStringFilter(RoomCode.EditKey, code, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter(ProtocolKey, ProtocolVersion, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("Started", "False", ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(5);

            var tcs = new TaskCompletionSource<string>();
            _codeSearch ??= Steamworks.CallResult<Steamworks.LobbyMatchList_t>.Create();
            _codeSearch.Set(SteamMatchmaking.RequestLobbyList(), (result, ioError) =>
            {
                string found = null;
                if (!ioError)
                {
                    for (int i = 0; i < (int)result.m_nLobbiesMatching; i++)
                    {
                        var id = SteamMatchmaking.GetLobbyByIndex(i);
                        // Prefer someone else's room; our own lobby only counts when it is the sole match.
                        if (id != _currentLobby) { found = FormatId(id.m_SteamID); break; }
                        found ??= FormatId(id.m_SteamID);
                    }
                }
                tcs.TrySetResult(found);
            });

            var done = await Task.WhenAny(tcs.Task, Task.Delay(8000));
            return done == tcs.Task ? tcs.Task.Result : null;
        }

        public Task SetAllReadyAsync()
        {
            return Task.FromResult(Task.CompletedTask);
        }
#endif
    }
}
