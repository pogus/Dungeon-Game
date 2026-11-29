using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Instantiates room prefabs based on a generated ReliquaryGraph.
/// Handles creating instances at computed world positions and parenting them.
/// </summary>
public static class RoomPlacer
{
    /// <summary>
    /// Instantiates all rooms in the graph under the given parent transform.
    /// </summary>
    /// <param name="graph">The generated graph with room assignments and positions.</param>
    /// <param name="parent">Parent transform for all placed rooms.</param>
    /// <returns>List of instantiated room GameObjects in node order.</returns>
    public static List<GameObject> PlaceRooms(ReliquaryGraph graph, Transform parent, RoomSurfaceTheme theme = null)
    {
        List<GameObject> placed = new List<GameObject>();

        for (int i = 0; i < graph.Nodes.Count; i++)
        {
            GraphNode node = graph.Nodes[i];

            if (node.Room == null || node.Room.RoomPrefab == null)
            {
                Debug.LogWarning($"[RoomPlacer] Node {node.Id} has no room prefab, skipping.");
                placed.Add(null);
                continue;
            }

            GameObject instance = Object.Instantiate(
                node.Room.RoomPrefab,
                node.WorldPosition,
                node.WorldRotation,
                parent
            );

            instance.name = $"Room_{node.Id}_{node.Room.RoomName}";
            if (theme) theme.Apply(instance);
            var actions = instance.GetComponentsInChildren<TempleRoomAction>(true);
            for (int action = 0; action < actions.Length; action++)
                actions[action].Bind(i, action);
            placed.Add(instance);
        }

        Debug.Log($"[RoomPlacer] Placed {placed.Count} rooms.");
        return placed;
    }

    /// <summary>
    /// Destroys all room instances under the given parent.
    /// </summary>
    public static void ClearRooms(Transform parent)
    {
        if (parent == null) return;

        int count = parent.childCount;
        for (int i = count - 1; i >= 0; i--)
        {
            GameObject child = parent.GetChild(i).gameObject;
            if (Application.isPlaying)
            {
                // Destroy is deferred to the end of the frame: detach and hide first so a regeneration in the
                // same frame (Continue to the next level) never collides with the old floor.
                child.SetActive(false);
                child.transform.SetParent(null, false);
                Object.Destroy(child);
            }
            else
            {
                Object.DestroyImmediate(child);
            }
        }

        if (count > 0)
        {
            Debug.Log($"[RoomPlacer] Cleared {count} rooms.");
        }
    }
}
