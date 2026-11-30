#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

#if STEAMWORKS_NET
#define STEAMWORKS_NET_PACKAGE
#endif

using System.Collections;
using PurrNet;
using PurrNet.Logging;
using PurrNet.Transports;
using UnityEngine;

#if STEAMWORKS_NET_PACKAGE && !DISABLESTEAMWORKS
using Steamworks;
#endif

#if UTP_LOBBYRELAY
using PurrNet.UTP;
using Unity.Services.Relay.Models;
#endif

namespace PurrLobby
{
    /// <summary>
    /// Manages network connection initialization for different lobby providers.
    /// 
    /// For Unity Lobby with Relay (UTP_LOBBYRELAY):
    /// - Async relay configuration with proper timing
    /// - NetworkManager disabled until relay is ready
    /// - Host initializes both server AND client relay data for P2P mode
    /// 
    /// For Steam/Other providers:
    /// - Simple synchronous initialization
    /// - Standard NetworkManager startup flow
    /// </summary>
    public class ConnectionStarter : MonoBehaviour
    {
        private NetworkManager _networkManager;
        private LobbyDataHolder _lobbyDataHolder;
        
        // Prevents duplicate network starts if scene loads multiple times
        private static bool _hasStarted = false;
        private bool _useUnityRelay = false;
        
        private void Awake()
        {
            if(!TryGetComponent(out _networkManager)) {
                PurrLogger.LogError($"Failed to get {nameof(NetworkManager)} component.", this);
                return;
            }
            
            _lobbyDataHolder = FindAnyObjectByType<LobbyDataHolder>();
            if(!_lobbyDataHolder) {
                // Normal when the game scene is played directly (DevNetworkStarter then runs a local session).
                if (Application.isEditor) PurrLogger.Log("Direct scene Play - DevNetworkStarter handles the local test session.", this);
                else PurrLogger.LogWarning($"No {nameof(LobbyDataHolder)} - scene was not started from the lobby.", this);
                return;
            }
            
#if UTP_LOBBYRELAY
            // Check if we're using UTP with relay - requires async configuration
            _useUnityRelay = IsUsingUTPTransport();
            
            if (_useUnityRelay)
            {
                // CRITICAL FIX for Unity Relay: Disable NetworkManager to prevent auto-start
                // Relay data must be configured asynchronously before NetworkManager starts
                PurrLogger.Log("Unity Relay detected - configuring relay data before NetworkManager starts", this);
                _networkManager.enabled = false;
                _ = ConfigureRelayData();
                return;
            }
#endif
            
            // For non-relay providers (Steam, etc.), use standard synchronous flow
            // Auto-start is DISABLED in NetworkManager, ConnectionStarter has full manual control
            PurrLogger.Log("ConnectionStarter: Auto-start disabled, using manual control", this);
        }
        
#if UTP_LOBBYRELAY
        private bool IsUsingUTPTransport()
        {
            if (_networkManager.transport is UTPTransport)
                return true;
                
            if (_networkManager.transport is CompositeTransport composite)
            {
                foreach (var transport in composite.transports)
                {
                    if (transport is UTPTransport)
                        return true;
                }
            }
            
            return false;
        }
#endif

        private void Start()
        {
            // Skip Start() if using Unity Relay - ConfigureRelayData() handles startup
            if (_useUnityRelay)
                return;
            
            PurrLogger.Log("=== ConnectionStarter.Start() CALLED ===", this);
            
            // Check if lobby is already valid (came from another scene)
            if (_lobbyDataHolder && _lobbyDataHolder.CurrentLobby.IsValid)
            {
                PurrLogger.Log("ConnectionStarter.Start(): Lobby already valid, checking Steam and starting network", this);
                
#if STEAMWORKS_NET_PACKAGE && !DISABLESTEAMWORKS
                // CRITICAL: Check if Steam is initialized when using SteamTransport
                if (_networkManager.transport.GetType().Name == "SteamTransport")
                {
                    if (!SteamAPI.IsSteamRunning())
                    {
                        PurrLogger.LogError("STEAM NOT RUNNING! Cannot use SteamTransport. Make sure Steam is running and game is launched via Steam.", this);
                        PurrLogger.LogError($"Try launching with steam_appid.txt containing '480' in game folder", this);
                        return;
                    }
                    
                    PurrLogger.Log($"Steam IS running. SteamID: {SteamUser.GetSteamID()}", this);
                }
#endif
                
                // Standard startup for Steam and other non-relay providers
                StartNetworkStandard();
            }
            else
            {
                PurrLogger.Log("ConnectionStarter.Start(): Lobby not yet valid, will wait for OnLobbyUpdated event", this);
                // If lobby isn't valid yet, it means we're creating/joining in this scene
                // Subscribe to lobby updates to start network when ready
                if (_lobbyDataHolder)
                {
                    var lobbyManager = FindAnyObjectByType<LobbyManager>();
                    if (lobbyManager != null)
                    {
                        lobbyManager.OnRoomUpdated.AddListener(OnLobbyUpdated);
                        lobbyManager.OnRoomJoined.AddListener(OnLobbyUpdated);
                        PurrLogger.Log("ConnectionStarter: Subscribed to lobby events", this);
                    }
                    else
                    {
                        PurrLogger.LogError("ConnectionStarter: LobbyManager not found!", this);
                    }
                }
            }
        }
        
        private void OnLobbyUpdated(Lobby lobby)
        {
            PurrLogger.Log($"=== ConnectionStarter.OnLobbyUpdated CALLED ===", this);
            PurrLogger.Log($"ConnectionStarter.OnLobbyUpdated: Lobby={lobby.LobbyId}, IsOwner={lobby.IsOwner}, IsValid={lobby.IsValid}", this);
            
            // Only start network once
            if (!_networkManager.isServer && !_networkManager.isClient && lobby.IsValid)
            {
                PurrLogger.Log("ConnectionStarter: Network not started yet, checking Steam and starting now", this);
                
#if STEAMWORKS_NET_PACKAGE && !DISABLESTEAMWORKS
                // CRITICAL: Check if Steam is initialized when using SteamTransport
                if (_networkManager.transport.GetType().Name == "SteamTransport")
                {
                    if (!SteamAPI.IsSteamRunning())
                    {
                        PurrLogger.LogError("STEAM NOT RUNNING! Cannot use SteamTransport.", this);
                        return;
                    }
                    
                    PurrLogger.Log($"Steam IS running. SteamID: {SteamUser.GetSteamID()}", this);
                }
#endif
                
                StartNetworkStandard();
                
                // Unsubscribe after starting
                var lobbyManager = FindAnyObjectByType<LobbyManager>();
                if (lobbyManager != null)
                {
                    lobbyManager.OnRoomUpdated.RemoveListener(OnLobbyUpdated);
                    lobbyManager.OnRoomJoined.RemoveListener(OnLobbyUpdated);
                }
            }
            else
            {
                PurrLogger.Log($"ConnectionStarter: Network already started or lobby invalid. isServer={_networkManager.isServer}, isClient={_networkManager.isClient}", this);
            }
        }
        
        private void StartNetworkStandard()
        {
            if (!_networkManager)
            {
                PurrLogger.LogError($"Failed to start connection. {nameof(NetworkManager)} is null!", this);
                return;
            }
            
            if (!_lobbyDataHolder)
            {
                PurrLogger.LogError($"Failed to start connection. {nameof(LobbyDataHolder)} is null!", this);
                return;
            }
            
            if (!_lobbyDataHolder.CurrentLobby.IsValid)
            {
                PurrLogger.LogError($"Failed to start connection. Lobby is invalid! LobbyId={_lobbyDataHolder.CurrentLobby.LobbyId ?? "NULL"}", this);
                return;
            }

            // Prevent duplicate starts
            if (_networkManager.isServer || _networkManager.isClient)
            {
                PurrLogger.LogWarning($"Network already started! isServer={_networkManager.isServer}, isClient={_networkManager.isClient}", this);
                return;
            }

            // The admission authenticator is attached only for password rooms. Public rooms (and dev/UDP sessions)
            // run without one, exactly as before room codes existed.
            var admission = _networkManager.GetComponent<LobbyAdmissionAuthenticator>();
            if (_lobbyDataHolder.CurrentLobby.IsLocked)
            {
                if (_networkManager.transport.GetType().Name != "SteamTransport" ||
                    !admission || !admission.isActiveAndEnabled || !admission.CanStart(_lobbyDataHolder))
                {
                    PurrLogger.LogError("Locked lobby requires SteamTransport, a LobbyAdmissionAuthenticator on the NetworkManager, and an admission ticket.", this);
                    return;
                }
                _networkManager.authenticator = admission;
                PurrLogger.Log("Password room: admission authenticator attached.", this);
            }
            else if (admission && _networkManager.authenticator == admission)
            {
                _networkManager.authenticator = null;
            }

            // Configure transport based on type
            ConfigureTransport();

            var lobby = _lobbyDataHolder.CurrentLobby;
            PurrLogger.Log($"Starting network connection. LobbyId={lobby.LobbyId}, IsOwner={lobby.IsOwner}, MemberCount={lobby.Members?.Count ?? 0}", this);

            if(lobby.IsOwner)
            {
                PurrLogger.Log("=== STARTING AS SERVER (LOBBY OWNER) ===", this);
                _networkManager.StartServer();
                PurrLogger.Log($"NetworkManager.StartServer() called. isServer={_networkManager.isServer}", this);
            }
            else
            {
                PurrLogger.Log("=== WILL START AS CLIENT ONLY (NOT LOBBY OWNER) ===", this);
            }
            
            StartCoroutine(StartClient());
        }

        private void ConfigureTransport()
        {
            // Check if using PurrTransport and set room name
            if(_networkManager.transport is PurrTransport purrTransport) 
            {
                purrTransport.roomName = _lobbyDataHolder.CurrentLobby.LobbyId;
                PurrLogger.Log($"PurrTransport configured with room: {purrTransport.roomName}", this);
            }
#if STEAMWORKS_NET_PACKAGE && !DISABLESTEAMWORKS
            // Check if using SteamTransport
            else if(_networkManager.transport.GetType().Name == "SteamTransport")
            {
                PurrLogger.Log("=== CONFIGURING STEAMTRANSPORT ===", this);
                
                var steamTransport = _networkManager.transport as UnityEngine.Component;
                var transportType = steamTransport.GetType();
                
                // Get the lobby to find host Steam ID
                var lobby = _lobbyDataHolder.CurrentLobby;
                
                // Find the host's Steam ID from lobby members
                string hostSteamId = null;
                if (lobby.Members != null && lobby.Members.Count > 0)
                {
                    // The first member or the owner should be the host
                    // Or we can find by checking who created the lobby
                    foreach (var member in lobby.Members)
                    {
                        // In Steam lobbies, we need to find who is the owner
                        // For now, assume first member is host or check lobby properties
                        PurrLogger.Log($"Lobby member: {member.DisplayName}, ID: {member.Id}", this);
                    }
                    
                    // Get host ID from Steam lobby owner
                    var lobbyOwnerId = Steamworks.SteamMatchmaking.GetLobbyOwner(new Steamworks.CSteamID(ulong.Parse(lobby.LobbyId)));
                    hostSteamId = _lobbyDataHolder.HostSteamId ??
                        lobbyOwnerId.m_SteamID.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    PurrLogger.Log($"Steam Lobby Owner ID: {hostSteamId}", this);
                }
                
                if (!lobby.IsOwner && !string.IsNullOrEmpty(hostSteamId))
                {
                    // CLIENT: Set the address to the host's Steam ID for P2P connection
                    var addressField = transportType.GetField("_address", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (addressField != null)
                    {
                        addressField.SetValue(steamTransport, hostSteamId);
                        PurrLogger.Log($"CLIENT: SteamTransport address set to host Steam ID: {hostSteamId}", this);
                    }
                }
                else if (lobby.IsOwner)
                {
                    PurrLogger.Log("HOST: SteamTransport will listen for P2P connections", this);
                }
                
                PurrLogger.Log("SteamTransport P2P configured - Steam will handle NAT traversal", this);
            }
            // Check if using CompositeTransport with Steam
            else if(_networkManager.transport is CompositeTransport composite)
            {
                foreach(var transport in composite.transports)
                {
                    if(transport.GetType().Name == "SteamTransport")
                    {
                        PurrLogger.Log("SteamTransport found in CompositeTransport - Steam P2P will be used", this);
                        break;
                    }
                    else if(transport is PurrTransport purrT)
                    {
                        purrT.roomName = _lobbyDataHolder.CurrentLobby.LobbyId;
                        PurrLogger.Log($"PurrTransport in CompositeTransport configured with room: {purrT.roomName}", this);
                    }
                }
            }
#endif
        }

#if UTP_LOBBYRELAY
        /// <summary>
        /// Configures Unity Relay data asynchronously for UTP transport.
        /// CRITICAL: Must complete before NetworkManager starts to avoid connection failures.
        /// </summary>
        private async System.Threading.Tasks.Task ConfigureRelayData()
        {
            if (!_networkManager)
            {
                PurrLogger.LogError($"Failed to configure relay. {nameof(NetworkManager)} is null!", this);
                return;
            }
            
            PurrLogger.Log("NetworkManager found", this);
            
            if (!_lobbyDataHolder)
            {
                PurrLogger.LogError($"Failed to configure relay. {nameof(LobbyDataHolder)} is null!", this);
                return;
            }
            
            PurrLogger.Log($"LobbyDataHolder found. Lobby IsValid: {_lobbyDataHolder.CurrentLobby.IsValid}", this);
            
            if (!_lobbyDataHolder.CurrentLobby.IsValid)
            {
                PurrLogger.LogError($"Failed to configure relay. Lobby is invalid!", this);
                return;
            }

            PurrLogger.Log($"Checking transport type: {_networkManager.transport?.GetType().Name ?? "NULL"}", this);
            
            // Find UTPTransport (either direct or inside CompositeTransport)
            UTPTransport utpTransport = null;
            
            if(_networkManager.transport is UTPTransport) {
                utpTransport = _networkManager.transport as UTPTransport;
            }
            else if(_networkManager.transport is CompositeTransport) {
                var composite = _networkManager.transport as CompositeTransport;
                foreach(var transport in composite.transports) {
                    if(transport is UTPTransport) {
                        utpTransport = transport as UTPTransport;
                        PurrLogger.Log("Found UTPTransport inside CompositeTransport", this);
                        break;
                    }
                }
            }
            
            if(utpTransport != null) {
                var lobby = _lobbyDataHolder.CurrentLobby;
                
                PurrLogger.Log($"Configuring UTP Relay: IsOwner={lobby.IsOwner}, ServerObject={(lobby.ServerObject != null ? "EXISTS" : "NULL")}, JoinCode={(lobby.Properties.ContainsKey("JoinCode") ? lobby.Properties["JoinCode"] : "MISSING")}", this);
                
                // Validate relay data is available before initializing
                if(lobby.ServerObject == null && lobby.IsOwner) {
                    PurrLogger.LogError("Cannot configure UTP server: Relay ServerObject is null! Make sure SetAllReadyAsync() was called on the lobby provider.", this);
                    return;
                }
                
                if(!lobby.Properties.ContainsKey("JoinCode") || 
                   string.IsNullOrEmpty(lobby.Properties["JoinCode"])) {
                    PurrLogger.LogError("Cannot configure UTP client: JoinCode is missing! Make sure SetAllReadyAsync() was called on the lobby provider.", this);
                    return;
                }
                
                if(lobby.IsOwner) {
                    // HOST INITIALIZATION: Initialize both server and client relay data
                    // Server data: Allows remote clients to connect through relay
                    // Client data: Allows host's client to connect to its own server in P2P mode
                    
                    PurrLogger.Log("Initializing UTP Relay Server (for host)...", this);
                    bool serverInit = utpTransport.InitializeRelayServer((Allocation)lobby.ServerObject);
                    PurrLogger.Log($"Relay Server initialized: {serverInit}", this);
                    
                    // CRITICAL FIX: Host needs client relay data too for P2P mode
                    // Without this, host's client gets "Relay data is required for P2P connection" error
                    PurrLogger.Log("Initializing UTP Relay Client for host (required for P2P mode)...", this);
                    
                    try {
                        bool clientInit = await utpTransport.InitializeRelayClient(lobby.Properties["JoinCode"]);
                        PurrLogger.Log($"Relay Client initialized for host: {clientInit}", this);
                    }
                    catch (System.Exception ex) {
                        PurrLogger.LogError($"Failed to initialize relay client for host: {ex.Message}", this);
                    }
                }
                else {
                    // REMOTE CLIENT INITIALIZATION: Only needs client relay data
                    PurrLogger.Log($"Initializing UTP Relay Client with JoinCode: {lobby.Properties["JoinCode"]}", this);
                    
                    try {
                        bool clientInit = await utpTransport.InitializeRelayClient(lobby.Properties["JoinCode"]);
                        PurrLogger.Log($"Relay Client initialized: {clientInit}", this);
                    }
                    catch (System.Exception ex) {
                        PurrLogger.LogError($"Failed to initialize relay client: {ex.Message}", this);
                    }
                }
                
                // Relay configuration complete - now safe to start NetworkManager
                StartNetworkAfterRelayConfig();
            }
        }

        private void StartNetworkAfterRelayConfig()
        {
            // Prevent duplicate starts from multiple scene loads or concurrent calls
            if (_hasStarted)
            {
                PurrLogger.LogWarning("StartNetworkAfterRelayConfig() already called - ignoring duplicate", this);
                return;
            }
            
            if (!_networkManager || !_lobbyDataHolder || !_lobbyDataHolder.CurrentLobby.IsValid)
                return;

            _hasStarted = true;
            
            // CRITICAL FIX: Re-enable NetworkManager now that relay is fully configured
            // This allows NetworkManager.Start() to run with properly initialized relay data
            _networkManager.enabled = true;

            if(_lobbyDataHolder.CurrentLobby.IsOwner)
            {
                // HOST: Start as host with P2P mode enabled
                // - Server listens through relay for remote clients
                // - Host's client uses P2P mode for in-process communication with its own server
                // - P2P mode must stay ENABLED for host
                PurrLogger.Log("Starting as Host", this);
                _networkManager.StartHost();
            }
            else
            {
                // REMOTE CLIENT: Connect to host through relay
                PurrLogger.Log("Starting as Client", this);
                StartCoroutine(StartClient());
            }
        }
#endif

        private IEnumerator StartClient()
        {
            // For Steam P2P, give server more time to set up Steam networking session
            float delay = 1f;
            
#if STEAMWORKS_NET_PACKAGE && !DISABLESTEAMWORKS
            if (_networkManager.transport.GetType().Name == "SteamTransport")
            {
                delay = 2f; // Steam P2P needs more time to establish connection
                PurrLogger.Log("Using SteamTransport - waiting 2 seconds before client connects", this);
            }
#endif
            
            yield return new WaitForSeconds(delay);
            
            PurrLogger.Log($"Starting client connection...", this);
            _networkManager.StartClient();
            PurrLogger.Log($"NetworkManager.StartClient() called. isClient={_networkManager.isClient}", this);
        }
    }
}
