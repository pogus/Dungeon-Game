using UnityEngine;

/// <summary>
/// Lightweight snapshot of a ConnectionSocket's spatial data.
/// Used by the graph generator without requiring prefab instantiation.
/// </summary>
[System.Serializable]
public struct SocketData
{
    /// <summary>Socket position relative to room root.</summary>
    public Vector3 LocalPosition;

    /// <summary>Outward-facing direction relative to room root.</summary>
    public Vector3 LocalForward;

    /// <summary>Which wall this socket sits on.</summary>
    public ConnectionSocket.WallSide Side;

    /// <summary>Socket type tag for compatibility matching.</summary>
    public ConnectionSocket.SocketType Type;

    /// <summary>ConnectionSocket.UpperLevel: opt-in upper-level door (see GraphGenerator.IsElevated).</summary>
    public bool UpperLevel;

    /// <summary>Extracts all socket data from a room prefab's ConnectionSocket components.</summary>
    public static SocketData[] ExtractFromPrefab(GameObject prefab)
    {
        if (prefab == null) return System.Array.Empty<SocketData>();

        ConnectionSocket[] components = prefab.GetComponentsInChildren<ConnectionSocket>(true);
        SocketData[] data = new SocketData[components.Length];
        Transform root = prefab.transform;

        for (int i = 0; i < components.Length; i++)
        {
            ConnectionSocket socket = components[i];
            data[i] = new SocketData
            {
                // Use root-relative position/direction, not parent-relative.
                // This is correct whether sockets are direct children or deeply nested.
                LocalPosition = root.InverseTransformPoint(socket.transform.position),
                LocalForward = root.InverseTransformDirection(socket.transform.forward),
                Side = socket.Side,
                Type = socket.Type,
                UpperLevel = socket.UpperLevel
            };
        }

        return data;
    }
}
