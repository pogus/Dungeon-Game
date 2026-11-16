using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// V9 one-wall-thickness convention for dungeon room prefabs: the room boundary (the socket plane) is the OUTER face
/// of every wall, lintel, door post and seal. Two connected rooms then meet on that plane with no shared volume.
/// Old RoomCreatorWindow rooms had walls centred on the boundary (half of each wall stuck 0.25 m into the neighbour
/// and z-fought with its wall); RoomShell rooms already inset the walls but centred the door posts on it.
/// This moves every child of "Walls" whose outer face lies past the boundary inward, so its outer face sits on the
/// boundary. Floors, ceilings and sockets are not moved. Menu: Tools/Reliquary/Levels/Inset Room Walls (V9). Idempotent.
/// </summary>
public static class RoomWallInsetV9
{
    const string RoomsDir = "Assets/_Game/Rooms";

    [MenuItem("Tools/Reliquary/Levels/Inset Room Walls (V9)")]
    static void Menu() { Debug.Log(Run()); }

    public static string Run()
    {
        var sb = new StringBuilder();
        int total = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { RoomsDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform walls = root.transform.Find("Walls");
                Transform floor = root.transform.Find("Floor");
                if (walls == null || floor == null) continue;
                // Boundary = floor footprint (the floor spans exactly the room in both styles).
                var fr = floor.GetComponent<Renderer>();
                if (fr == null) continue;
                Bounds fb = fr.bounds; // prefab root sits at the origin, unrotated
                float minX = fb.min.x, maxX = fb.max.x, minZ = fb.min.z, maxZ = fb.max.z;
                int moved = 0;
                foreach (Transform w in walls.GetComponentsInChildren<Transform>(true))
                {
                    if (w == walls) continue;
                    var r = w.GetComponent<Renderer>();
                    if (r == null) continue;
                    Bounds b = r.bounds;
                    Vector3 d = Vector3.zero;
                    const float eps = 0.001f;
                    // Only pieces that lie ON a boundary (thin along its normal) are moved.
                    bool thinX = b.size.x < 1.01f, thinZ = b.size.z < 1.01f;
                    if (thinX && b.max.x > maxX + eps && b.min.x < maxX) d.x = maxX - b.max.x;
                    else if (thinX && b.min.x < minX - eps && b.max.x > minX) d.x = minX - b.min.x;
                    if (thinZ && b.max.z > maxZ + eps && b.min.z < maxZ) d.z = maxZ - b.max.z;
                    else if (thinZ && b.min.z < minZ - eps && b.max.z > minZ) d.z = minZ - b.min.z;
                    // A piece thin on both axes (door post at a corner of nothing) only moves along its own wall normal:
                    // keep the larger correction, which is the one perpendicular to the wall it sits in.
                    if (d.x != 0f && d.z != 0f) { if (Mathf.Abs(d.x) >= Mathf.Abs(d.z)) d.z = 0f; else d.x = 0f; }
                    if (d == Vector3.zero) continue;
                    w.position += d;
                    moved++;
                }
                if (moved > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    total += moved;
                }
                sb.Append(System.IO.Path.GetFileNameWithoutExtension(path)).Append(' ').Append(moved).Append("; ");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        GraphGenerator.ClearFootprintCache();
        return $"[RoomWallInsetV9] moved {total} wall pieces: {sb}";
    }
}
