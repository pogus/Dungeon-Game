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
    private const string DefinitionsFolder = "Assets/Rooms/Definitions";
    private const string DefinitionSuffix = "_Def";

    [Header("Room Definition")]
    [Tooltip("Auto-linked from room name. Override manually if naming convention differs.")]
    [SerializeField] private RoomDefinition roomDefinition;

    [HideInInspector]
    [SerializeField] private RoomBuildSettings buildSettings;

    // Persisted materials — survive floor/ceiling toggle-off and room rebuilds.
    // Updated every time geometry is written; restored when geometry is re-created.
    [HideInInspector][SerializeField] private Material savedWallMaterial;
    [HideInInspector][SerializeField] private Material savedDoorFrameMaterial;
    [HideInInspector][SerializeField] private Material savedFloorMaterial;
    [HideInInspector][SerializeField] private Material savedCeilingMaterial;

    [Header("Structure Toggles")]
    [SerializeField] private bool generateFloor = true;
    [SerializeField] private bool generateCeiling = true;

    /// <summary>Room width (X axis), sourced from RoomDefinition if assigned.</summary>
    public float RoomWidth => roomDefinition != null ? roomDefinition.RoomWidth : 16f;

    /// <summary>Room depth (Z axis), sourced from RoomDefinition if assigned.</summary>
    public float RoomDepth => roomDefinition != null ? roomDefinition.RoomDepth : 16f;

    /// <summary>Room height (Y axis), sourced from RoomDefinition if assigned.</summary>
    public float RoomHeight => roomDefinition != null ? roomDefinition.RoomHeight : 6f;

    /// <summary>The linked RoomDefinition asset.</summary>
    public RoomDefinition RoomDefinition => roomDefinition;

    /// <summary>The shared build settings asset.</summary>
    public RoomBuildSettings BuildSettings => buildSettings;

    /// <summary>Width of every door opening (from shared settings).</summary>
    public float DoorWidth => buildSettings != null ? buildSettings.DoorWidth : 3f;

    /// <summary>Height of every door opening (from shared settings).</summary>
    public float DoorHeight => buildSettings != null ? buildSettings.DoorHeight : 4f;

    /// <summary>Thickness of walls (from shared settings).</summary>
    public float WallThickness => buildSettings != null ? buildSettings.WallThickness : 0.5f;

    /// <summary>Thickness of floor and ceiling slabs (from shared settings).</summary>
    public float FloorThickness => buildSettings != null ? buildSettings.FloorThickness : 0.3f;

    /// <summary>Whether to generate a floor slab.</summary>
    public bool GenerateFloor => generateFloor;

    /// <summary>Whether to generate a ceiling slab.</summary>
    public bool GenerateCeiling => generateCeiling;

    // ─────────────────────────────────────────────────────────────────────────
    // SOCKET CONSTRAINT
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Constrains a socket to stay on its designated wall face.
    /// Clamps position so the door opening doesn't exceed room bounds.
    /// Updates socket rotation to face outward from the wall.
    /// </summary>
    public void ConstrainSocket(ConnectionSocket socket)
    {
        float halfW = RoomWidth / 2f;
        float halfD = RoomDepth / 2f;
        float halfDoorW = DoorWidth / 2f;
        float minY = 0f;
        float maxY = RoomHeight - DoorHeight;

        Vector3 pos = socket.transform.localPosition;
        Vector3 outward;

        switch (socket.Side)
        {
            case ConnectionSocket.WallSide.North:
                pos.z = halfD;
                pos.x = Mathf.Clamp(pos.x, -halfW + halfDoorW + WallThickness, halfW - halfDoorW - WallThickness);
                pos.y = Mathf.Clamp(pos.y, minY, maxY);
                outward = Vector3.forward;
                break;
            case ConnectionSocket.WallSide.South:
                pos.z = -halfD;
                pos.x = Mathf.Clamp(pos.x, -halfW + halfDoorW + WallThickness, halfW - halfDoorW - WallThickness);
                pos.y = Mathf.Clamp(pos.y, minY, maxY);
                outward = Vector3.back;
                break;
            case ConnectionSocket.WallSide.East:
                pos.x = halfW;
                pos.z = Mathf.Clamp(pos.z, -halfD + halfDoorW + WallThickness, halfD - halfDoorW - WallThickness);
                pos.y = Mathf.Clamp(pos.y, minY, maxY);
                outward = Vector3.right;
                break;
            case ConnectionSocket.WallSide.West:
                pos.x = -halfW;
                pos.z = Mathf.Clamp(pos.z, -halfD + halfDoorW + WallThickness, halfD - halfDoorW - WallThickness);
                pos.y = Mathf.Clamp(pos.y, minY, maxY);
                outward = Vector3.left;
                break;
            default:
                outward = Vector3.forward;
                break;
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

        // Determine axis and position based on wall side
        bool isXAxis; // true = wall runs along X (N/S), false = along Z (E/W)
        float wallLength;
        float normalPos; // position on the normal axis (Z for N/S, X for E/W)

        switch (side)
        {
            case ConnectionSocket.WallSide.North:
                isXAxis = true; wallLength = width; normalPos = depth / 2f;
                break;
            case ConnectionSocket.WallSide.South:
                isXAxis = true; wallLength = width; normalPos = -depth / 2f;
                break;
            case ConnectionSocket.WallSide.East:
                isXAxis = false; wallLength = depth; normalPos = width / 2f;
                break;
            case ConnectionSocket.WallSide.West:
                isXAxis = false; wallLength = depth; normalPos = -width / 2f;
                break;
            default:
                return;
        }

        // Filter and sort sockets for this side
        List<ConnectionSocket> sideSockets = allSockets
            .Where(s => s.Side == side)
            .OrderBy(s => isXAxis ? s.transform.localPosition.x : s.transform.localPosition.z)
            .ToList();

        float halfLength = wallLength / 2f;

        if (sideSockets.Count == 0)
        {
            // No doors — single full wall
            CreateWallCube($"Wall_{side}", side, -halfLength, halfLength, 0f, height,
                normalPos, isXAxis, parent);
            return;
        }

        // Build door openings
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

        // Build full-height wall segments between door openings
        float cursor = -halfLength;
        int segIndex = 0;

        for (int i = 0; i < doors.Count; i++)
        {
            DoorOpening door = doors[i];

            // Wall segment from cursor to left edge of this door
            if (door.Left - cursor > MinSegmentSize)
            {
                CreateWallCube($"Wall_{side}_Seg{segIndex}", side, cursor, door.Left, 0f, height,
                    normalPos, isXAxis, parent);
                segIndex++;
            }

            // Lintel above the door opening
            if (height - door.Top > MinSegmentSize)
            {
                CreateWallCube($"Lintel_{side}_{i}", side, door.Left, door.Right, door.Top, height,
                    normalPos, isXAxis, parent);
            }

            // Sub-door piece below an elevated door
            if (door.Bottom > MinSegmentSize)
            {
                CreateWallCube($"SubDoor_{side}_{i}", side, door.Left, door.Right, 0f, door.Bottom,
                    normalPos, isXAxis, parent);
            }

            // Door frame posts (left and right of opening)
            CreateDoorFrame(side, door, normalPos, isXAxis, parent, i);

            cursor = door.Right;
        }

        // Final wall segment from last door to wall end
        if (halfLength - cursor > MinSegmentSize)
        {
            CreateWallCube($"Wall_{side}_Seg{segIndex}", side, cursor, halfLength, 0f, height,
                normalPos, isXAxis, parent);
        }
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
                Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetColor("_BaseColor", new Color(1f, 0.6f, 0.1f, 1f));
                mat.name = "DoorFrameMarker";
                renderer.sharedMaterial = mat;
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
    /// Reads materials from whatever geometry currently exists and writes them into
    /// the persistent serialized fields on this component.  That way the values
    /// survive a floor/ceiling toggle-off (which destroys the GameObject) and are
    /// still available the next time geometry is created.
    /// </summary>
    private CapturedMaterials CaptureExistingMaterials()
    {
        CapturedMaterials mats = new CapturedMaterials();

        // Walls and door frames
        Transform walls = transform.Find(WallsContainerName);
        if (walls != null)
        {
            foreach (Transform child in walls)
            {
                Renderer r = child.GetComponent<Renderer>();
                if (r == null || r.sharedMaterial == null) continue;

                if (child.name.StartsWith("DoorFrame_"))
                {
                    if (mats.DoorFrame == null) mats.DoorFrame = r.sharedMaterial;
                }
                else
                {
                    if (mats.Wall == null) mats.Wall = r.sharedMaterial;
                }
            }
        }

        // Floor — read from live object if present, otherwise keep whatever was saved
        Transform floor = transform.Find(FloorObjectName);
        if (floor != null)
        {
            Renderer fr = floor.GetComponent<Renderer>();
            if (fr != null) mats.Floor = fr.sharedMaterial;
        }
        else
        {
            mats.Floor = savedFloorMaterial;   // preserve across toggle-off
        }

        // Ceiling — same pattern
        Transform ceiling = transform.Find(CeilingObjectName);
        if (ceiling != null)
        {
            Renderer cr = ceiling.GetComponent<Renderer>();
            if (cr != null) mats.Ceiling = cr.sharedMaterial;
        }
        else
        {
            mats.Ceiling = savedCeilingMaterial;  // preserve across toggle-off
        }

        // Persist everything we found back onto the component
        if (mats.Wall != null) savedWallMaterial = mats.Wall;
        if (mats.DoorFrame != null) savedDoorFrameMaterial = mats.DoorFrame;
        if (mats.Floor != null) savedFloorMaterial = mats.Floor;
        if (mats.Ceiling != null) savedCeilingMaterial = mats.Ceiling;

        return mats;
    }

    /// <summary>
    /// Applies captured materials to newly created geometry and refreshes the
    /// persistent fields so they stay in sync.
    /// </summary>
    private void ApplyMaterials(CapturedMaterials mats)
    {
        // Wall segments and door frames
        Transform walls = transform.Find(WallsContainerName);
        if (walls != null)
        {
            foreach (Transform child in walls)
            {
                Renderer r = child.GetComponent<Renderer>();
                if (r == null) continue;

                if (child.name.StartsWith("DoorFrame_"))
                {
                    if (mats.DoorFrame != null) r.sharedMaterial = mats.DoorFrame;
                }
                else
                {
                    if (mats.Wall != null) r.sharedMaterial = mats.Wall;
                }
            }
        }

        // Floor
        Transform floor = transform.Find(FloorObjectName);
        if (floor != null)
        {
            Renderer r = floor.GetComponent<Renderer>();
            if (r != null && mats.Floor != null)
            {
                r.sharedMaterial = mats.Floor;
                savedFloorMaterial = mats.Floor;   // keep in sync
            }
        }

        // Ceiling
        Transform ceiling = transform.Find(CeilingObjectName);
        if (ceiling != null)
        {
            Renderer r = ceiling.GetComponent<Renderer>();
            if (r != null && mats.Ceiling != null)
            {
                r.sharedMaterial = mats.Ceiling;
                savedCeilingMaterial = mats.Ceiling;  // keep in sync
            }
        }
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

    /// <summary>
    /// Tries to auto-link the RoomDefinition based on naming convention.
    /// Room "second_Room" looks for "second_Room_Def.asset" in the Definitions folder.
    /// Returns true if a definition was found and assigned.
    /// </summary>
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

    /// <summary>
    /// Tries to auto-link the default RoomBuildSettings asset.
    /// Searches for any RoomBuildSettings asset in the project.
    /// Returns true if settings were found and assigned.
    /// </summary>
    public bool TryAutoLinkBuildSettings()
    {
#if UNITY_EDITOR
        if (buildSettings != null) return true;

        // Search for any RoomBuildSettings asset in the project
        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:RoomBuildSettings");
        if (guids.Length > 0)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
            RoomBuildSettings found = UnityEditor.AssetDatabase.LoadAssetAtPath<RoomBuildSettings>(path);
            if (found != null)
            {
                buildSettings = found;
                Debug.Log($"[RoomShell] Auto-linked build settings: {path}");
                return true;
            }
        }

        Debug.LogWarning("[RoomShell] No RoomBuildSettings asset found in project. Create one via Create > Reliquary > Room Build Settings.");
        return false;
#else
        return buildSettings != null;
#endif
    }
}