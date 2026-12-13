using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PurrNet;
using PurrNet.Logging;
using UnityEngine;
using UnityEngine.Events;

namespace PurrLobby
{
    public class LobbyManager : MonoBehaviour
    {
        [SerializeField] private MonoBehaviour currentProvider;
        private ILobbyProvider _currentProvider;

        private readonly Queue<Action> _delayedActions = new Queue<Action>();
        private int _taskLock;

        public CreateRoomArgs createRoomArgs = new();
        public SerializableDictionary<string, string> searchRoomArgs = new();

        // Events exposed by the manager
        public UnityEvent<Lobby> OnRoomJoined = new UnityEvent<Lobby>();
        public UnityEvent<string> OnRoomJoinFailed = new UnityEvent<string>();
        public UnityEvent OnRoomLeft = new UnityEvent();
        public UnityEvent<Lobby> OnRoomUpdated = new UnityEvent<Lobby>();
        public UnityEvent<List<LobbyUser>> OnPlayerListUpdated = new UnityEvent<List<LobbyUser>>();
        public UnityEvent<List<Lobby>> OnRoomSearchResults = new UnityEvent<List<Lobby>>();
        public UnityEvent<List<FriendUser>> OnFriendListPulled = new UnityEvent<List<FriendUser>>();
        public UnityEvent OnAllReady = new UnityEvent();
        public UnityEvent<string> OnError = new UnityEvent<string>();

        public UnityEvent onInitialized = new UnityEvent();
        public UnityEvent onShutdown = new UnityEvent();

        public ILobbyProvider CurrentProvider => currentProvider as ILobbyProvider;

        internal IRoomCodeLobbyProvider RoomCodeProvider => _currentProvider as IRoomCodeLobbyProvider;
        internal bool HasConfirmedRun => _hasInvokedAllReady;

        internal bool IsLocallyAdmitted => RoomCodeProvider?.IsLocallyAdmitted ?? true;
        internal bool CanReady => _currentLobby.IsValid && _currentLobby.GetProperty("Started") != "True" && IsLocallyAdmitted;

        private Lobby _currentLobby
        {
            get
            {
                if (!_lobbyDataHolder)
                    return default;
                return _lobbyDataHolder.CurrentLobby;
            }
            set
            {
                _lobbyDataHolder.SetCurrentLobby(value);
            }
        }

        private Lobby _lastKnownState;
        public Lobby CurrentLobby => _currentLobby;
        private LobbyDataHolder _lobbyDataHolder;

        private bool _isProcessingAllReady = false;
        private bool _hasInvokedAllReady = false;

        private void Awake()
        {
            _lastKnownState = new Lobby { IsValid = false };
            _isProcessingAllReady = false;
            _hasInvokedAllReady = false;

            if (CurrentProvider != null)
                SetProvider(CurrentProvider);
            else
                PurrLogger.LogWarning("No lobby provider assigned to LobbyManager.");

            SetupDataHolder();
        }

        private void SetupDataHolder()
        {
            _lobbyDataHolder = FindAnyObjectByType<LobbyDataHolder>();

            if (!_lobbyDataHolder)
            {
                var newObject = new GameObject("LobbyDataHolder");
                _lobbyDataHolder = newObject.AddComponent<LobbyDataHolder>();
                return;
            }

            if (_lobbyDataHolder.CurrentLobby.IsValid)
            {
                LeaveLobby(_lobbyDataHolder.CurrentLobby.LobbyId);
                _lobbyDataHolder.SetCurrentLobby(default);
                _lobbyDataHolder.ClearAdmission();
            }
        }

        private void Start()
        {
            if (RoomCodeProvider != null && FindAnyObjectByType<MainMenuView>() != null)
                gameObject.AddComponent<RoomOptionsUI>().Initialize(this);
        }

        private void Update()
        {
            while (_delayedActions.Count > 0)
            {
                _delayedActions.Dequeue()?.Invoke();
            }
        }

        private void InvokeDelayed(Action action)
        {
            try
            {
                _delayedActions.Enqueue(action);
            }
            catch (Exception ex)
            {
                PurrLogger.LogError($"Error in InvokeDelayed: {ex.Message}");
            }
        }

        public void SetProvider(ILobbyProvider provider)
        {
            if (_currentProvider != null)
            {
                UnsubscribeFromProviderEvents();
                _currentProvider.Shutdown();
            }

            _currentProvider = provider;

            if (_currentProvider != null)
            {
                SubscribeToProviderEvents();

                RunTask(async () =>
                {
                    await _currentProvider.InitializeAsync();
                    InvokeDelayed(() => onInitialized?.Invoke());
                });
            }
        }

        private void SubscribeToProviderEvents()
        {
            _currentProvider.OnLobbyJoinFailed += message =>
                InvokeDelayed(() => OnRoomJoinFailed.Invoke(message));

            _currentProvider.OnLobbyLeft += () =>
                InvokeDelayed(() =>
                {
                    _currentLobby = default;
                    _lastKnownState = default;
                    _lobbyDataHolder.ClearAdmission();
                    _isProcessingAllReady = false;
                    _hasInvokedAllReady = false;
                    OnRoomLeft?.Invoke();
                });

            _currentProvider.OnLobbyUpdated += room =>
                InvokeDelayed(() =>
                {
                    if (!room.IsValid || room.Members.Count == 0)
                        return;

                    if (RoomCodeProvider != null)
                    {
                        ApplySteamLobby(room);
                        return;
                    }

                    if (!_lastKnownState.HasChanged(room)) return;
                    _lastKnownState = room;
                    _currentLobby = room;
                    OnRoomUpdated?.Invoke(room);
                    OnRoomJoined?.Invoke(room);

                    if (!_isProcessingAllReady && room.Members.TrueForAll(x => x.IsReady))
                    {
                        _isProcessingAllReady = true;
                        CallOnAllReady();
                    }
                });

            _currentProvider.OnLobbyPlayerListUpdated += players =>
                InvokeDelayed(() => OnPlayerListUpdated.Invoke(players));

            _currentProvider.OnError += error =>
                InvokeDelayed(() => OnError.Invoke(error));
        }

        private void UnsubscribeFromProviderEvents()
        {
            // Note: Due to the use of lambdas in subscriptions, we cannot properly unsubscribe
            // This is acceptable in this context as the provider is typically owned by the LobbyManager
            // A future refactor could use stored delegates for proper cleanup
        }

        public void Shutdown()
        {
            EnsureProviderSet();
            _currentProvider.Shutdown();
            onShutdown?.Invoke();
        }

        public void PullFriends(FriendFilter filter)
        {
            RunTask(async () =>
            {
                EnsureProviderSet();
                var friends = await _currentProvider.GetFriendsAsync(filter);
                OnFriendListPulled?.Invoke(friends);
            });
        }

        public void InviteFriend(FriendUser user)
        {
            RunTask(async () =>
            {
                EnsureProviderSet();
                await _currentProvider.InviteFriendAsync(user);
            });
        }

        public void CreateRoom()
        {
            CreateRoomWithPassword(null);
        }

        internal void CreateRoomWithPassword(string password)
        {
            CreateRoom(createRoomArgs.maxPlayers, createRoomArgs.roomProperties?.ToDictionary(), password);
        }

        private void ApplySteamLobby(Lobby lobby)
        {
            if (_hasInvokedAllReady) return;
            bool joined = !_currentLobby.IsValid || _currentLobby.LobbyId != lobby.LobbyId;
            if (_lastKnownState.HasChanged(lobby))
            {
                _lastKnownState = lobby;
                _currentLobby = lobby;
                if (joined) OnRoomJoined?.Invoke(lobby);
                OnRoomUpdated?.Invoke(lobby);
            }

            bool confirmed = lobby.IsOwner
                ? lobby.Members.TrueForAll(member => !member.WaitingForPassword && member.IsReady) &&
                  RoomCodeProvider.TryStartRun(_lobbyDataHolder)
                : RoomCodeProvider.TryJoinStartedRun(_lobbyDataHolder);
            if (confirmed)
            {
                _hasInvokedAllReady = true;
                OnAllReady?.Invoke();
            }
        }

        public void CreateRoom(int maxPlayers,
            Dictionary<string, string> roomProperties = null) => CreateRoom(maxPlayers, roomProperties, null);

        private void CreateRoom(int maxPlayers, Dictionary<string, string> roomProperties, string password)
        {
            RunTask(async () =>
            {
                EnsureProviderSet();
                if (RoomCodeProvider != null)
                {
                    var steamRoom = await RoomCodeProvider.CreateLobbyAsync(maxPlayers, roomProperties, password);
                    if (steamRoom.IsValid) ApplySteamLobby(steamRoom);
                    else OnRoomJoinFailed?.Invoke("Couldn't create a Steam lobby.");
                    return;
                }
                var room = await _currentProvider.CreateLobbyAsync(maxPlayers, roomProperties);
                _currentLobby = room;
                _hasInvokedAllReady = false;
                OnRoomUpdated?.Invoke(room);
            });
        }

        public void LeaveLobby()
        {
            RunTask(async () =>
            {
                EnsureProviderSet();
                await _currentProvider.LeaveLobbyAsync();
                if (RoomCodeProvider == null) OnRoomLeft?.Invoke();
            });
        }

        public void LeaveLobby(string lobbyId)
        {
            RunTask(async () =>
            {
                EnsureProviderSet();
                await _currentProvider.LeaveLobbyAsync(lobbyId);
                OnRoomLeft?.Invoke();
            });
        }

        public void JoinLobby(string roomId)
        {
            if (RoomCodeProvider?.IsJoining == true) return;

            if (string.IsNullOrEmpty(roomId))
            {
                OnRoomJoinFailed?.Invoke("Null or empty room ID.");
                return;
            }

            RunTask(async () =>
            {
                EnsureProviderSet();
                var room = await _currentProvider.JoinLobbyAsync(roomId);

                if (RoomCodeProvider != null) return;

                if (room.IsValid)
                {
                    _hasInvokedAllReady = false;
                    OnRoomJoined?.Invoke(room);
                }
                else
                    OnRoomJoinFailed?.Invoke($"Failed to join room {roomId}");
            });
        }

        public void SearchLobbies(int maxRoomsToFind = 10,
            Dictionary<string, string> filters = null)
        {
            if (filters == null)
                filters = searchRoomArgs.ToDictionary();

            RunTask(async () =>
            {
                EnsureProviderSet();
                var rooms = await _currentProvider.SearchLobbiesAsync(maxRoomsToFind, filters);
                OnRoomSearchResults?.Invoke(rooms);
            });
        }

        public void SetIsReady(string userId, bool isReady)
        {
            RunTask(async () =>
            {
                EnsureProviderSet();
                await _currentProvider.SetIsReadyAsync(userId, isReady);
            });
        }

        /// <summary>Sets a value on the local member that every lobby member can read (e.g. the chosen character).</summary>
        public void SetLocalMemberData(string key, string value)
        {
            RunTask(async () =>
            {
                EnsureProviderSet();
                await _currentProvider.SetLocalMemberDataAsync(key, value);
            });
        }

        public void SetLobbyData(string key, string value)
        {
            RunTask(async () =>
            {
                EnsureProviderSet();
                await _currentProvider.SetLobbyDataAsync(key, value);
            });
        }

        public async Task<string> GetLobbyData(string key)
        {
            EnsureProviderSet();
            return await _currentProvider.GetLobbyDataAsync(key);
        }

        public void ToggleLocalReady()
        {
            if (!_currentLobby.IsValid)
            {
                PurrLogger.LogError("Current lobby is invalid.");
                return;
            }

            if (!CanReady) return;

            var localUserId = _currentProvider.GetLocalUserIdAsync().Result;

            if (string.IsNullOrEmpty(localUserId))
            {
                PurrLogger.LogError("Local user ID is null or empty.");
                return;
            }

            var localLobbyUser = _currentLobby.Members.Find(x => x.Id == localUserId);
            SetIsReady(localUserId, !localLobbyUser.IsReady);
        }

        private async void CallOnAllReady()
        {
            // Immediate safety check - if already invoked, don't proceed
            if (_hasInvokedAllReady)
                return;

            await WaitForAllTasksAsync();

            // Double-check before invoking
            if (!_hasInvokedAllReady && 
                _currentLobby.IsValid &&
                _currentLobby.Members.TrueForAll(x => x.IsReady))
            {
                _hasInvokedAllReady = true;
                await _currentProvider.SetAllReadyAsync();
                OnAllReady?.Invoke();
            }
        }

        public async Task WaitForAllTasksAsync()
        {
            while (_taskLock > 0)
                await Task.Yield();
        }

        private async void RunTask(Func<Task> taskFunc)
        {
            if (taskFunc == null || _currentProvider == null)
                return;

            _taskLock++;

            try
            {
                await taskFunc();
            }
            catch (Exception ex)
            {
                PurrLogger.LogError($"Task Error: {ex.Message}");
            }
            finally
            {
                _taskLock--;
                if (_taskLock < 0)
                    _taskLock = 0;
            }
        }

        private void EnsureProviderSet()
        {
            if (_currentProvider == null)
                throw new InvalidOperationException("No lobby provider has been set.");
        }

        public void SetLobbyStarted()
        {
            _currentProvider.SetLobbyStartedAsync();
        }

        [Serializable]
        public class CreateRoomArgs
        {
            public int maxPlayers = 5;
            public SerializableDictionary<string, string> roomProperties = null;
        }

        [Serializable]
        public enum FriendFilter
        {
            InThisGame,
            Online,
            All
        }
    }
}