using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Manages room wall geometry based on ConnectionSocket positions.
/// Moving a socket automatically rebuilds surrounding wall segments.
/// Attach to the root of a room prefab — RoomDefinition auto-links by name convention.
/// </summary>
public class RoomShell : MonoBehaviour
{
    private const string WallsContainerName = "Walls";
    private const string FloorObjectName = "Floor";
    private const string CeilingObjectName = "Ceiling";
    private const float MinSegmentSize = 0.01f;
    private const float DoorFramePostWidth = 0.15f;
    private const string DefinitionsFolder = "Assets/_Game/Rooms/Definitions";
    private const string DefinitionSuffix = "_Def";

    [Header("Room Definition")]
    [Tooltip("Auto-linked from room name. Override manually if naming convention differs.")]
    [SerializeField] private RoomDefinition roomDefinition;

    // ── Build constants — edit here if you ever need to change them ───────────
    private const float DoorWidth = 3f;
    private const float DoorHeight = 4f;
    private const float WallThickness = 0.5f;
    private const float FloorThickness = 0.3f;

    [Header("Structure Toggles")]
    [SerializeField] private bool generateFloor = true;
    [SerializeField] private bool generateCeiling = true;

    // Persisted materials — survive floor/ceiling toggle-off and rebuilds.
    [HideInInspector][SerializeField] private Material savedWallMaterial;
    [HideInInspector][SerializeField] private Material savedDoorFrameMaterial;
    [HideInInspector][SerializeField] private Material savedFloorMaterial;
    [HideInInspector][SerializeField] private Material savedCeilingMaterial;

    /// <summary>Room width (X axis), sourced from RoomDefinition if assigned.</summary>
    public float RoomWidth => roomDefinition != null ? roomDefinition.RoomWidth : 16f;

    /// <summary>Room depth (Z axis), sourced from RoomDefinition if assigned.</summary>
    public float RoomDepth => roomDefinition != null ? roomDefinition.RoomDepth : 16f;

    /// <summary>Room height (Y axis), sourced from RoomDefinition if assigned.</summary>
    public float RoomHeight => roomDefinition != null ? roomDefinition.RoomHeight : 6f;

    /// <summary>The linked RoomDefinition asset.</summary>
    public RoomDefinition RoomDefinition => roomDefinition;

    // Accessors so editor code can read constants without duplicating values.
    public float GetDoorWidth() => DoorWidth;
    public float GetDoorHeight() => DoorHeight;

    /// <summary>Whether to generate a floor slab.</summary>
    public bool GenerateFloor => generateFloor;

    /// <summary>Whether to generate a ceiling slab.</summary>
    public bool GenerateCeiling => generateCeiling;

    // ─────────────────────────────────────────────────────────────────────────
    // SOCKET CONSTRAINT
    // ─────────────────────────────────────────────────────────────────────────

    public void ConstrainSocket(ConnectionSocket socket)
    {
        float halfW = RoomWidth / 2f;
        float halfD = RoomDepth / 2f;
        float halfDoorW = DoorWidth / 2f;
        float minY = 0f;
        float maxY = RoomHeight - DoorHeight;

        Vector3 pos = socket.transform.localPosition;

        // Nearest-wall detection — lets sockets snap around corners
        float distN = Mathf.Abs(pos.z - halfD);
        float distS = Mathf.Abs(pos.z + halfD);
        float distE = Mathf.Abs(pos.x - halfW);
        float distW = Mathf.Abs(pos.x + halfW);
        float minDist = Mathf.Min(distN, distS, distE, distW);

        ConnectionSocket.WallSide nearest;
        if (minDist == distN) nearest = ConnectionSocket.WallSide.North;
        else if (minDist == distS) nearest = ConnectionSocket.WallSide.South;
        else if (minDist == distE) nearest = ConnectionSocket.WallSide.East;
        else nearest = ConnectionSocket.WallSide.West;

        if (socket.Side != nearest) socket.SetWallSide(nearest);

        Vector3 outward;
        switch (nearest)
        {
            case ConnectionSocket.WallSide.North:
                pos.z = halfD;
                pos.x = Mathf.Clamp(pos.x, -halfW + halfDoorW + WallThickness, halfW - halfDoorW - WallThickness);
                pos.y = Mathf.Clamp(pos.y, minY, maxY);
                outward = Vector3.forward; break;
            case ConnectionSocket.WallSide.South:
                pos.z = -halfD;
                pos.x = Mathf.Clamp(pos.x, -halfW + halfDoorW + WallThickness, halfW - halfDoorW - WallThickness);
                pos.y = Mathf.Clamp(pos.y, minY, maxY);
                outward = Vector3.back; break;
            case ConnectionSocket.WallSide.East:
                pos.x = halfW;
                pos.z = Mathf.Clamp(pos.z, -halfD + halfDoorW + WallThickness, halfD - halfDoorW - WallThickness);
                pos.y = Mathf.Clamp(pos.y, minY, maxY);
                outward = Vector3.right; break;
            default: // West
                pos.x = -halfW;
                pos.z = Mathf.Clamp(pos.z, -halfD + halfDoorW + WallThickness, halfD - halfDoorW - WallThickness);
                pos.y = Mathf.Clamp(pos.y, minY, maxY);
                outward = Vector3.left; break;
        }

        socket.transform.localPosition = pos;
        socket.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // WALL REBUILDING
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Rebuilds all wall segments, door frames, floor, and ceiling based on current socket positions.
    /// Preserves existing materials applied to walls, floor, ceiling, and door frames.
    /// Constrains all sockets first, then destroys old geometry and creates new segments.
    /// </summary>
    public void RebuildWalls()
    {
        // Capture existing materials before destroying anything
        CapturedMaterials mats = CaptureExistingMaterials();

        ConnectionSocket[] sockets = GetComponentsInChildren<ConnectionSocket>();

        // Constrain all sockets to their walls before rebuilding
        foreach (ConnectionSocket socket in sockets)
        {
            ConstrainSocket(socket);
        }

        // Rebuild wall segments and door frames
        Transform wallsParent = GetOrCreateChild(WallsContainerName);
        ClearChildren(wallsParent);

        RebuildSide(ConnectionSocket.WallSide.North, sockets, wallsParent);
        RebuildSide(ConnectionSocket.WallSide.South, sockets, wallsParent);
        RebuildSide(ConnectionSocket.WallSide.East, sockets, wallsParent);
        RebuildSide(ConnectionSocket.WallSide.West, sockets, wallsParent);

        // Rebuild floor and ceiling
        RebuildFloorCeiling();

        // Reapply captured materials to new geometry
        ApplyMaterials(mats);
    }

    /// <summary>
    /// Resets all sockets to their saved prefab positions and rebuilds geometry.
    /// Use this to restore the original room layout from the prefab.
    /// </summary>
    public void ResetToDefault()
    {
#if UNITY_EDITOR
        // Try to reload from prefab if this is a prefab instance
        if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(gameObject))
        {
            GameObject prefabRoot = UnityEditor.PrefabUtility.GetNearestPrefabInstanceRoot(gameObject);
            if (prefabRoot == gameObject)
            {
                // Revert all property and component overrides to prefab state
                UnityEditor.PrefabUtility.RevertPrefabInstance(prefabRoot, UnityEditor.InteractionMode.UserAction);
                Debug.Log($"[RoomShell] Reverted '{gameObject.name}' to prefab defaults.");
                return;
            }
        }

        // Fallback: reset to centered positions if not a prefab instance
        Debug.LogWarning($"[RoomShell] '{gameObject.name}' is not a prefab instance. Resetting to centered layout.");
#endif
        ConnectionSocket[] sockets = GetComponentsInChildren<ConnectionSocket>();
        foreach (ConnectionSocket socket in sockets)
        {
            float halfW = RoomWidth / 2f;
            float halfD = RoomDepth / 2f;
            float defaultY = 0f;

            Vector3 pos;
            Vector3 outward;

            switch (socket.Side)
            {
                case ConnectionSocket.WallSide.North:
                    pos = new Vector3(0f, defaultY, halfD);
                    outward = Vector3.forward;
                    break;
                case ConnectionSocket.WallSide.South:
                    pos = new Vector3(0f, defaultY, -halfD);
                    outward = Vector3.back;
                    break;
                case ConnectionSocket.WallSide.East:
                    pos = new Vector3(halfW, defaultY, 0f);
                    outward = Vector3.right;
                    break;
                case ConnectionSocket.WallSide.West:
                    pos = new Vector3(-halfW, defaultY, 0f);
                    outward = Vector3.left;
                    break;
                default:
                    continue;
            }

            socket.transform.localPosition = pos;
            socket.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);
        }

        RebuildWalls();
    }

    private void RebuildSide(ConnectionSocket.WallSide side, ConnectionSocket[] allSockets, Transform parent)
    {
        float width = RoomWidth;
        float depth = RoomDepth;
        float height = RoomHeight;

        bool isXAxis;
        float wallLength;
        float normalPos;

        switch (side)
        {
            case ConnectionSocket.WallSide.North:
                isXAxis = true; wallLength = width; normalPos = depth / 2f; break;
            case ConnectionSocket.WallSide.South:
                isXAxis = true; wallLength = width; normalPos = -depth / 2f; break;
            case ConnectionSocket.WallSide.East:
                isXAxis = false; wallLength = depth; normalPos = width / 2f; break;
            case ConnectionSocket.WallSide.West:
                isXAxis = false; wallLength = depth; normalPos = -width / 2f; break;
            default: return;
        }

        List<ConnectionSocket> sideSockets = allSockets.Where(s => s.Side == side).ToList();
        float halfLength = wallLength / 2f;

        if (sideSockets.Count == 0)
        {
            CreateWallCube($"Wall_{side}", side, -halfLength, halfLength, 0f, height, normalPos, isXAxis, parent);
            return;
        }

        // Build door rectangles — socket Y is the bottom of the opening
        List<DoorOpening> doors = new List<DoorOpening>();
        foreach (ConnectionSocket socket in sideSockets)
        {
            float posAlong = isXAxis ? socket.transform.localPosition.x : socket.transform.localPosition.z;
            float posY = socket.transform.localPosition.y;
            doors.Add(new DoorOpening
            {
                CenterAlong = posAlong,
                CenterY = posY + DoorHeight / 2f,
                Left = posAlong - DoorWidth / 2f,
                Right = posAlong + DoorWidth / 2f,
                Bottom = posY,
                Top = posY + DoorHeight
            });
        }

        // ── 2D: slice wall into columns at every door left/right edge ─────────
        // Within each column, merge overlapping Y intervals so stacked or
        // adjacent doors never generate geometry that blocks the opening.

        SortedSet<float> xSet = new SortedSet<float>();
        xSet.Add(-halfLength);
        xSet.Add(halfLength);
        foreach (DoorOpening d in doors)
        {
            xSet.Add(Mathf.Clamp(d.Left, -halfLength, halfLength));
            xSet.Add(Mathf.Clamp(d.Right, -halfLength, halfLength));
        }
        float[] xs = new float[xSet.Count];
        xSet.CopyTo(xs);

        int seg = 0;
        for (int xi = 0; xi + 1 < xs.Length; xi++)
        {
            float x0 = xs[xi];
            float x1 = xs[xi + 1];
            if (x1 - x0 <= MinSegmentSize) continue;

            // Doors that fully span this column
            List<DoorOpening> col = doors
                .Where(d => d.Left <= x0 + MinSegmentSize &&
                            d.Right >= x1 - MinSegmentSize)
                .OrderBy(d => d.Bottom)
                .ToList();

            if (col.Count == 0)
            {
                CreateWallCube($"Wall_{side}_Seg{seg++}", side, x0, x1, 0f, height, normalPos, isXAxis, parent);
                continue;
            }

            // Merge overlapping/touching Y intervals
            List<(float bot, float top)> merged = new List<(float, float)>();
            (float bot, float top) cur = (col[0].Bottom, col[0].Top);
            for (int k = 1; k < col.Count; k++)
            {
                if (col[k].Bottom <= cur.top + MinSegmentSize)
                    cur.top = Mathf.Max(cur.top, col[k].Top);
                else { merged.Add(cur); cur = (col[k].Bottom, col[k].Top); }
            }
            merged.Add(cur);

            // Fill gaps around the merged openings
            float y = 0f;
            foreach ((float bot, float top) interval in merged)
            {
                if (interval.bot - y > MinSegmentSize)
                    CreateWallCube($"Wall_{side}_Seg{seg++}", side, x0, x1, y, interval.bot, normalPos, isXAxis, parent);
                y = interval.top;
            }
            if (height - y > MinSegmentSize)
                CreateWallCube($"Wall_{side}_Seg{seg++}", side, x0, x1, y, height, normalPos, isXAxis, parent);
        }

        // Door frame posts — one set per door
        for (int i = 0; i < doors.Count; i++)
            CreateDoorFrame(side, doors[i], normalPos, isXAxis, parent, i);
    }

    /// <summary>
    /// Creates a wall cube segment with the correct local position and scale.
    /// </summary>
    private void CreateWallCube(string cubeName, ConnectionSocket.WallSide side,
        float startAlong, float endAlong, float bottomY, float topY,
        float normalPos, bool isXAxis, Transform parent)
    {
        float segLength = endAlong - startAlong;
        float segHeight = topY - bottomY;

        if (segLength <= MinSegmentSize || segHeight <= MinSegmentSize) return;

        float segCenter = (startAlong + endAlong) / 2f;
        float segMidY = (bottomY + topY) / 2f;

        // Wall is inset from room boundary toward room interior
        float sign = Mathf.Sign(normalPos);
        float wallCenterOnNormal = normalPos - sign * WallThickness / 2f;

        Vector3 position;
        Vector3 scale;

        if (isXAxis) // North/South walls run along X
        {
            position = new Vector3(segCenter, segMidY, wallCenterOnNormal);
            scale = new Vector3(segLength, segHeight, WallThickness);
        }
        else // East/West walls run along Z
        {
            position = new Vector3(wallCenterOnNormal, segMidY, segCenter);
            scale = new Vector3(WallThickness, segHeight, segLength);
        }

        GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Cube);
        segment.name = cubeName;
        segment.transform.SetParent(parent, false);
        segment.transform.localPosition = position;
        segment.transform.localScale = scale;
    }

    /// <summary>
    /// Creates left and right door frame posts at a door opening.
    /// </summary>
    private void CreateDoorFrame(ConnectionSocket.WallSide side, DoorOpening door,
        float normalPos, bool isXAxis, Transform parent, int doorIndex)
    {
        float postH = door.Top - door.Bottom;
        float postCenterY = (door.Bottom + door.Top) / 2f;
        // V9: posts sit inside the room with their outer face on the boundary (socket plane); centred on it they
        // shared volume with the connected room's posts and z-fought.
        normalPos -= Mathf.Sign(normalPos) * DoorFramePostWidth / 2f;

        for (int i = 0; i < 2; i++)
        {
            string postSide = i == 0 ? "Left" : "Right";
            float posAlongWall = i == 0 ? door.Left : door.Right;

            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = $"DoorFrame_{side}_{postSide}_{doorIndex}";
            post.transform.SetParent(parent, false);
            post.transform.localScale = new Vector3(DoorFramePostWidth, postH, DoorFramePostWidth);

            Vector3 position;
            if (isXAxis)
            {
                position = new Vector3(posAlongWall, postCenterY, normalPos);
            }
            else
            {
                position = new Vector3(normalPos, postCenterY, posAlongWall);
            }
            post.transform.localPosition = position;

            Renderer renderer = post.GetComponent<Renderer>();
            if (renderer != null)
            {
                // Shared, saved material (a per-post `new Material` was lost when the prefab saved).
                renderer.sharedMaterial = RoomMaterials.DoorFrameMarker;
            }
        }
    }

    private void RebuildFloorCeiling()
    {
        // Floor
        Transform existingFloor = transform.Find(FloorObjectName);
        if (generateFloor)
        {
            if (existingFloor == null)
            {
                GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = FloorObjectName;
                floor.transform.SetParent(transform, false);
                existingFloor = floor.transform;
            }
            existingFloor.localPosition = new Vector3(0f, -FloorThickness / 2f, 0f);
            existingFloor.localScale = new Vector3(RoomWidth, FloorThickness, RoomDepth);
        }
        else if (existingFloor != null)
        {
            DestroyImmediate(existingFloor.gameObject);
        }

        // Ceiling
        Transform existingCeiling = transform.Find(CeilingObjectName);
        if (generateCeiling)
        {
            if (existingCeiling == null)
            {
                GameObject ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceiling.name = CeilingObjectName;
                ceiling.transform.SetParent(transform, false);
                existingCeiling = ceiling.transform;
            }
            existingCeiling.localPosition = new Vector3(0f, RoomHeight + FloorThickness / 2f, 0f);
            existingCeiling.localScale = new Vector3(RoomWidth, FloorThickness, RoomDepth);
        }
        else if (existingCeiling != null)
        {
            DestroyImmediate(existingCeiling.gameObject);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // CONSTRAINTS
    // ─────────────────────────────────────────────────────────────────────────

    private const float DimensionPadding = 0.5f;

    /// <summary>Minimum room width that can contain the current door + walls.</summary>
    public float MinRoomWidth => DoorWidth + 2f * WallThickness + DimensionPadding;

    /// <summary>Minimum room depth that can contain the current door + walls.</summary>
    public float MinRoomDepth => DoorWidth + 2f * WallThickness + DimensionPadding;

    /// <summary>Minimum room height that can contain the current door.</summary>
    public float MinRoomHeight => DoorHeight + DimensionPadding;

    // ─────────────────────────────────────────────────────────────────────────
    // MATERIAL PRESERVATION
    // ─────────────────────────────────────────────────────────────────────────

    private struct CapturedMaterials
    {
        public Material Wall;
        public Material DoorFrame;
        public Material Floor;
        public Material Ceiling;
    }

    /// <summary>
    /// Scans existing geometry and captures one material per category.
    /// </summary>
    private CapturedMaterials CaptureExistingMaterials()
    {
        CapturedMaterials mats = new CapturedMaterials();

        Transform walls = transform.Find(WallsContainerName);
        if (walls != null)
        {
            foreach (Transform child in walls)
            {
                Renderer r = child.GetComponent<Renderer>();
                if (r == null || r.sharedMaterial == null) continue;
                if (child.name.StartsWith("DoorFrame_"))
                { if (mats.DoorFrame == null) mats.DoorFrame = r.sharedMaterial; }
                else
                { if (mats.Wall == null) mats.Wall = r.sharedMaterial; }
            }
        }

        Transform floor = transform.Find(FloorObjectName);
        if (floor != null) { Renderer fr = floor.GetComponent<Renderer>(); if (fr != null) mats.Floor = fr.sharedMaterial; }
        else mats.Floor = savedFloorMaterial;

        Transform ceiling = transform.Find(CeilingObjectName);
        if (ceiling != null) { Renderer cr = ceiling.GetComponent<Renderer>(); if (cr != null) mats.Ceiling = cr.sharedMaterial; }
        else mats.Ceiling = savedCeilingMaterial;

        if (mats.Wall != null) savedWallMaterial = mats.Wall;
        if (mats.DoorFrame != null) savedDoorFrameMaterial = mats.DoorFrame;
        if (mats.Floor != null) savedFloorMaterial = mats.Floor;
        if (mats.Ceiling != null) savedCeilingMaterial = mats.Ceiling;

        return mats;
    }

    private void ApplyMaterials(CapturedMaterials mats)
    {
        Transform walls = transform.Find(WallsContainerName);
        if (walls != null)
        {
            foreach (Transform child in walls)
            {
                Renderer r = child.GetComponent<Renderer>();
                if (r == null) continue;
                if (child.name.StartsWith("DoorFrame_"))
                { if (mats.DoorFrame != null) r.sharedMaterial = mats.DoorFrame; }
                else
                { if (mats.Wall != null) r.sharedMaterial = mats.Wall; }
            }
        }

        Transform floor = transform.Find(FloorObjectName);
        if (floor != null) { Renderer r = floor.GetComponent<Renderer>(); if (r != null && mats.Floor != null) { r.sharedMaterial = mats.Floor; savedFloorMaterial = mats.Floor; } }

        Transform ceiling = transform.Find(CeilingObjectName);
        if (ceiling != null) { Renderer r = ceiling.GetComponent<Renderer>(); if (r != null && mats.Ceiling != null) { r.sharedMaterial = mats.Ceiling; savedCeilingMaterial = mats.Ceiling; } }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // HELPERS
    // ─────────────────────────────────────────────────────────────────────────

    private Transform GetOrCreateChild(string childName)
    {
        Transform child = transform.Find(childName);
        if (child != null) return child;

        GameObject go = new GameObject(childName);
        go.transform.SetParent(transform, false);
        return go.transform;
    }

    private static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(parent.GetChild(i).gameObject);
        }
    }

    private struct DoorOpening
    {
        public float CenterAlong;
        public float CenterY;
        public float Left;
        public float Right;
        public float Bottom;
        public float Top;
    }

    public bool TryAutoLinkDefinition()
    {
#if UNITY_EDITOR
        if (roomDefinition != null) return true;

        string roomName = gameObject.name;
        string defPath = $"{DefinitionsFolder}/{roomName}{DefinitionSuffix}.asset";

        RoomDefinition found = UnityEditor.AssetDatabase.LoadAssetAtPath<RoomDefinition>(defPath);
        if (found != null)
        {
            roomDefinition = found;
            Debug.Log($"[RoomShell] Auto-linked definition: {defPath}");
            return true;
        }

        Debug.LogWarning($"[RoomShell] Could not find definition at '{defPath}'. Assign manually.");
        return false;
#else
        return roomDefinition != null;
#endif
    }
}