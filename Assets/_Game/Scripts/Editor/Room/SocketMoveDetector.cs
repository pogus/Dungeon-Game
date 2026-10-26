using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

/// <summary>
/// Monitors ConnectionSocket transforms for position changes in edit mode.
/// When a socket is moved, constrains it to its wall and triggers RoomShell rebuild.
/// Runs globally via InitializeOnLoad — no manual setup required.
/// </summary>
[InitializeOnLoad]
internal static class SocketMoveDetector
{
    private static readonly Dictionary<EntityId, Vector3> TrackedPositions = new Dictionary<EntityId, Vector3>();

    static SocketMoveDetector()
    {
        Selection.selectionChanged += OnSelectionChanged;
        EditorApplication.update += OnEditorUpdate;
    }

    private static void OnSelectionChanged()
    {
        TrackedPositions.Clear();
        CacheSelectedSocketPositions();
    }

    private static void CacheSelectedSocketPositions()
    {
        foreach (GameObject go in Selection.gameObjects)
        {
            if (go == null) continue;
            ConnectionSocket socket = go.GetComponent<ConnectionSocket>();
            if (socket != null)
            {
                TrackedPositions[socket.GetEntityId()] = socket.transform.localPosition;
            }
        }
    }

    private static void OnEditorUpdate()
    {
        if (Application.isPlaying) return;
        if (TrackedPositions.Count == 0) return;

        // Snapshot keys to avoid modifying dictionary during iteration
        EntityId[] keys = new EntityId[TrackedPositions.Count];
        TrackedPositions.Keys.CopyTo(keys, 0);

        List<EntityId> toRemove = null;

        foreach (EntityId id in keys)
        {
            if (!TrackedPositions.TryGetValue(id, out Vector3 lastPos)) continue;

            Object resolved = EditorUtility.EntityIdToObject(id);
            ConnectionSocket socket = resolved as ConnectionSocket;
            if (socket == null)
            {
                toRemove ??= new List<EntityId>();
                toRemove.Add(id);
                continue;
            }

            Vector3 currentPos = socket.transform.localPosition;
            if (currentPos == lastPos) continue;

            // Socket was moved — find parent RoomShell
            RoomShell shell = socket.GetComponentInParent<RoomShell>();
            if (shell != null && !PrefabUtility.IsPartOfPrefabAsset(shell.gameObject))
            {
                Undo.RecordObject(socket.transform, "Move Socket");
                shell.ConstrainSocket(socket);
                shell.RebuildWalls();
                EditorUtility.SetDirty(shell);

                // Update cached position after constraint
                TrackedPositions[id] = socket.transform.localPosition;
                SceneView.RepaintAll();
            }
            else
            {
                TrackedPositions[id] = currentPos;
            }
        }

        // Clean up destroyed sockets
        if (toRemove != null)
        {
            foreach (EntityId id in toRemove)
            {
                TrackedPositions.Remove(id);
            }
        }
    }
}
