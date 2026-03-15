using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The abstract graph representing a generated floor of the Reliquary.
/// Contains nodes (rooms with positions) and edges (socket connections).
/// Pure data structure — no Unity GameObjects or MonoBehaviours.
/// </summary>
public class ReliquaryGraph
{
    private readonly List<GraphNode> nodes = new List<GraphNode>();
    private readonly List<GraphEdge> edges = new List<GraphEdge>();

    /// <summary>All room nodes in this graph.</summary>
    public IReadOnlyList<GraphNode> Nodes => nodes;

    /// <summary>All socket-to-socket connections in this graph.</summary>
    public IReadOnlyList<GraphEdge> Edges => edges;

    /// <summary>Adds a new room node to the graph.</summary>
    public GraphNode AddNode(RoomDefinition room, Vector3 worldPos, Quaternion worldRot, SocketData[] sockets)
    {
        GraphNode node = new GraphNode(nodes.Count, room, worldPos, worldRot, sockets);
        nodes.Add(node);
        return node;
    }

    /// <summary>Connects two nodes via their sockets and marks those sockets as used.</summary>
    public GraphEdge AddEdge(int sourceNodeId, int sourceSocketIdx, int targetNodeId, int targetSocketIdx)
    {
        GraphEdge edge = new GraphEdge(sourceNodeId, sourceSocketIdx, targetNodeId, targetSocketIdx);
        edges.Add(edge);
        nodes[sourceNodeId].MarkSocketUsed(sourceSocketIdx);
        nodes[targetNodeId].MarkSocketUsed(targetSocketIdx);
        return edge;
    }
}

/// <summary>
/// A single room placement in the reliquary graph.
/// Knows its room definition, world transform, and which sockets are in use.
/// </summary>
public class GraphNode
{
    /// <summary>Unique index within the graph.</summary>
    public int Id { get; }

    /// <summary>The room definition assigned to this node.</summary>
    public RoomDefinition Room { get; }

    /// <summary>World-space position of this room's origin.</summary>
    public Vector3 WorldPosition { get; }

    /// <summary>World-space rotation of this room.</summary>
    public Quaternion WorldRotation { get; }

    /// <summary>Socket data extracted from the room prefab.</summary>
    public SocketData[] Sockets { get; }

    private readonly HashSet<int> usedSockets = new HashSet<int>();

    /// <summary>Indices of sockets that are connected to other rooms.</summary>
    public IReadOnlyCollection<int> UsedSocketIndices => usedSockets;

    public GraphNode(int id, RoomDefinition room, Vector3 worldPos, Quaternion worldRot, SocketData[] sockets)
    {
        Id = id;
        Room = room;
        WorldPosition = worldPos;
        WorldRotation = worldRot;
        Sockets = sockets;
    }

    /// <summary>Marks a socket as connected.</summary>
    public void MarkSocketUsed(int socketIndex) => usedSockets.Add(socketIndex);

    /// <summary>Returns true if the socket at the given index is already connected.</summary>
    public bool IsSocketUsed(int socketIndex) => usedSockets.Contains(socketIndex);

    /// <summary>Returns the world-space position of a socket on this room.</summary>
    public Vector3 GetSocketWorldPosition(int socketIndex)
    {
        return WorldPosition + WorldRotation * Sockets[socketIndex].LocalPosition;
    }

    /// <summary>Returns the world-space outward direction of a socket on this room.</summary>
    public Vector3 GetSocketWorldForward(int socketIndex)
    {
        return WorldRotation * Sockets[socketIndex].LocalForward;
    }
}

/// <summary>
/// A connection between two room sockets in the graph.
/// </summary>
public class GraphEdge
{
    /// <summary>Node ID of the source room.</summary>
    public int SourceNodeId { get; }

    /// <summary>Socket index on the source room.</summary>
    public int SourceSocketIndex { get; }

    /// <summary>Node ID of the target room.</summary>
    public int TargetNodeId { get; }

    /// <summary>Socket index on the target room.</summary>
    public int TargetSocketIndex { get; }

    /// <summary>Whether this connection is currently active (can be severed by shift mechanics).</summary>
    public bool IsActive { get; set; } = true;

    public GraphEdge(int sourceNodeId, int sourceSocketIdx, int targetNodeId, int targetSocketIdx)
    {
        SourceNodeId = sourceNodeId;
        SourceSocketIndex = sourceSocketIdx;
        TargetNodeId = targetNodeId;
        TargetSocketIndex = targetSocketIdx;
    }
}
