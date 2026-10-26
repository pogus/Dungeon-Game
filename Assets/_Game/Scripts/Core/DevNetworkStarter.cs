using PurrLobby;
using PurrNet;
using PurrNet.Transports;
using UnityEngine;

/// <summary>
/// Lets you press Play straight in the game scene, without going through the Steam lobby:
/// when no lobby came along, it swaps to the local UDP transport and starts a host - or a client
/// in a ParrelSync clone or a build launched with -devclient. Pick a character for one run with
/// -character &lt;id&gt; (the clone's ParrelSync "Argument" works too, e.g. "-character darkelf").
/// Does nothing when the game was started from the lobby.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class DevNetworkStarter : MonoBehaviour
{
    [SerializeField] private NetworkManager networkManager;
    [SerializeField] private UDPTransport udpTransport;

    // ParrelSync is editor-only, so it is reached by name (assembly "ParrelSync", see its asmdef).
    private const string ClonesManagerType = "ParrelSync.ClonesManager, ParrelSync";

    private bool devMode;

    private void Awake()
    {
        var holder = FindAnyObjectByType<LobbyDataHolder>();
        devMode = holder == null || !holder.CurrentLobby.IsValid;
        if (!devMode) return;

        var starter = networkManager.GetComponent<ConnectionStarter>();
        if (starter != null) starter.enabled = false;
    }

    private void Start()
    {
        if (!devMode) return;

        bool asClient = HasArg("-devclient") || IsParrelSyncClone();
        ApplyCloneArgument();

        udpTransport.enabled = true;
        networkManager.transport = udpTransport;

        if (asClient)
        {
            Debug.Log("[DevNetwork] No lobby - starting a local UDP client.");
            networkManager.StartClient();
        }
        else
        {
            Debug.Log("[DevNetwork] No lobby - starting a local UDP host.");
            networkManager.StartHost();
        }
    }

    private static bool HasArg(string arg) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), arg) >= 0;

    private static bool IsParrelSyncClone()
    {
#if UNITY_EDITOR
        var type = System.Type.GetType(ClonesManagerType);
        var method = type?.GetMethod("IsClone", System.Type.EmptyTypes);
        return method != null && (bool)method.Invoke(null, null);
#else
        return false;
#endif
    }

    private static void ApplyCloneArgument()
    {
#if UNITY_EDITOR
        if (!IsParrelSyncClone()) return;
        var type = System.Type.GetType(ClonesManagerType);
        var argument = type?.GetMethod("GetArgument", System.Type.EmptyTypes)?.Invoke(null, null) as string;
        if (string.IsNullOrEmpty(argument)) return;
        var parts = argument.Split(' ');
        for (int i = 0; i < parts.Length - 1; i++)
            if (parts[i] == "-character")
                CharacterSelection.SetSessionOverride(parts[i + 1]);
#endif
    }
}
