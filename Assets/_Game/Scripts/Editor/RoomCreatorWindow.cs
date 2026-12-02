using UnityEngine;
using UnityEditor;
using System.IO;
using Shirel.EchoRealms;

/// <summary>
/// Editor window for creating new room prefabs with a basic shell structure.
/// Generates floor, walls with door gaps, connection sockets, and organizer nodes.
/// Access via Tools → Reliquary → Create Room.
/// </summary>
public class RoomCreatorWindow : EditorWindow
{
    private const string RoomsFolderPath = "Assets/_Game/Rooms";
    private const string DefinitionSubFolder = "Definitions";
    private const float WallThickness = 0.5f;
    private const float DoorWidth = 3f;
    private const float DoorHeight = 4f;
    private const float FloorThickness = 0.3f;

    // Room settings
    private string roomName = "NewRoom";
    [SerializeField] private RoomStudioKind roomKind = RoomStudioKind.Traditional;
    [SerializeField] private EchoRealmProfile echoProfile;
    private RoomSize roomSize = RoomSize.Medium;
    private float customWidth = 16f;
    private float customDepth = 16f;
    private float roomHeight = 6f;

    // Door settings
    private bool doorNorth = true;
    private bool doorSouth = true;
    private bool doorEast;
    private bool doorWest;
    private bool randomizeDoors;

    // Per-direction door prefabs (optional)
    private GameObject doorPrefabNorth;
    private GameObject doorPrefabSouth;
    private GameObject doorPrefabEast;
    private GameObject doorPrefabWest;

    // Room tags
    private RoomTag primaryTag = RoomTag.Puzzle;
    private int difficultyTier = 1;

    // Shift flags
    private bool canRotate;
    private bool canPhase;
    private bool canInvertGravity;

    // Material
    private Material floorMaterial;
    private Material wallMaterial;

    private enum RoomSize
    {
        Small,
        Medium,
        Large,
        Custom
    }

    [MenuItem("Tools/Reliquary/Create Room")]
    private static void ShowWindow()
    {
        RoomCreatorWindow window = GetWindow<RoomCreatorWindow>("Room Creator");
        window.minSize = new Vector2(380, 660);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Reliquary Room Creator", EditorStyles.boldLabel);
        EditorGUILayout.Space(4);

        DrawIdentitySection();
        DrawDimensionsSection();
        DrawDoorsSection();
        DrawClassificationSection();
        DrawMaterialSection();
        DrawCreateButton();
    }

    private void DrawIdentitySection()
    {
        EditorGUILayout.LabelField("Identity", EditorStyles.miniBoldLabel);
        roomName = EditorGUILayout.TextField("Room Name", roomName);
        roomKind = RoomStudioCapabilities.DrawKind(roomKind);
        echoProfile = (EchoRealmProfile)EditorGUILayout.ObjectField("Echo profile (optional)",
            echoProfile, typeof(EchoRealmProfile), false);
        EditorGUILayout.Space(4);
    }

    private void DrawDimensionsSection()
    {
        EditorGUILayout.LabelField("Dimensions", EditorStyles.miniBoldLabel);
        roomSize = (RoomSize)EditorGUILayout.EnumPopup("Size Preset", roomSize);

        switch (roomSize)
        {
            case RoomSize.Small:
                customWidth = 10f;
                customDepth = 10f;
                roomHeight = 5f;
                break;
            case RoomSize.Medium:
                customWidth = 16f;
                customDepth = 16f;
                roomHeight = 6f;
                break;
            case RoomSize.Large:
                customWidth = 24f;
                customDepth = 24f;
                roomHeight = 8f;
                break;
            case RoomSize.Custom:
                customWidth = EditorGUILayout.FloatField("Width (X)", customWidth);
                customDepth = EditorGUILayout.FloatField("Depth (Z)", customDepth);
                roomHeight = EditorGUILayout.FloatField("Height (Y)", roomHeight);
                break;
        }

        EditorGUI.BeginDisabledGroup(roomSize != RoomSize.Custom);
        if (roomSize != RoomSize.Custom)
        {
            EditorGUILayout.LabelField($"  {customWidth}m x {customDepth}m, Height: {roomHeight}m",
                EditorStyles.helpBox);
        }
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.Space(4);
    }

    private void DrawDoorsSection()
    {
        EditorGUILayout.LabelField("Doors", EditorStyles.miniBoldLabel);

        randomizeDoors = EditorGUILayout.Toggle("Randomize (2-4 doors)", randomizeDoors);

        EditorGUI.BeginDisabledGroup(randomizeDoors);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.Space(16, false);
        EditorGUILayout.BeginVertical();

        DrawDoorToggleWithPrefab("North", ref doorNorth, ref doorPrefabNorth);
        DrawDoorToggleWithPrefab("South", ref doorSouth, ref doorPrefabSouth);
        DrawDoorToggleWithPrefab("East", ref doorEast, ref doorPrefabEast);
        DrawDoorToggleWithPrefab("West", ref doorWest, ref doorPrefabWest);

        EditorGUILayout.EndVertical();
        EditorGUILayout.EndHorizontal();
        EditorGUI.EndDisabledGroup();

        if (!randomizeDoors && !doorNorth && !doorSouth && !doorEast && !doorWest)
            EditorGUILayout.HelpBox("A room needs at least one door.", MessageType.Warning);

        EditorGUILayout.HelpBox(
            "A generated floor installs one themed door per connected pair of sockets.\n" +
            "The optional preview prefab sits at the base of the socket for standalone review. " +
            "Move sockets in the RoomShell editor after creation.",
            MessageType.None);

        EditorGUILayout.Space(4);
    }

    /// <summary>Toggle + optional door-prefab field for one wall side.</summary>
    private void DrawDoorToggleWithPrefab(string label, ref bool enabled, ref GameObject prefab)
    {
        enabled = EditorGUILayout.Toggle(label, enabled);
        if (enabled)
        {
            EditorGUI.indentLevel++;
            prefab = (GameObject)EditorGUILayout.ObjectField(
                new GUIContent("Preview Door", "Generated floors install one themed door when this socket connects."),
                prefab, typeof(GameObject), false);
            EditorGUI.indentLevel--;
        }
        else
        {
            prefab = null;
        }
    }

    private void DrawClassificationSection()
    {
        EditorGUILayout.LabelField("Classification", EditorStyles.miniBoldLabel);
        primaryTag = (RoomTag)EditorGUILayout.EnumPopup("Primary Tag", primaryTag);
        difficultyTier = EditorGUILayout.IntSlider("Difficulty Tier", difficultyTier, 1, 5);

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Shift Compatibility", EditorStyles.miniBoldLabel);
        canRotate = EditorGUILayout.Toggle("Can Rotate", canRotate);
        canPhase = EditorGUILayout.Toggle("Can Phase", canPhase);
        canInvertGravity = EditorGUILayout.Toggle("Can Invert Gravity", canInvertGravity);

        EditorGUILayout.Space(4);
    }

    private void DrawMaterialSection()
    {
        EditorGUILayout.LabelField("Materials (Optional)", EditorStyles.miniBoldLabel);
        floorMaterial = (Material)EditorGUILayout.ObjectField("Floor Material", floorMaterial,
            typeof(Material), false);
        wallMaterial = (Material)EditorGUILayout.ObjectField("Wall Material", wallMaterial,
            typeof(Material), false);
        EditorGUILayout.Space(8);
    }

    private void DrawCreateButton()
    {
        bool hasName = !string.IsNullOrWhiteSpace(roomName);
        bool hasDoors = randomizeDoors || doorNorth || doorSouth || doorEast || doorWest;

        EditorGUI.BeginDisabledGroup(!hasName || !hasDoors);
        if (GUILayout.Button("Create Room", GUILayout.Height(36)))
        {
            var doors = ResolveDoors();
            CreateRoomAsset(new RoomSpec
            {
                name = roomName, width = customWidth, depth = customDepth, height = roomHeight,
                north = doors[0], south = doors[1], east = doors[2], west = doors[3],
                northDoor = doorPrefabNorth, southDoor = doorPrefabSouth,
                eastDoor = doorPrefabEast, westDoor = doorPrefabWest,
                tag = primaryTag, difficultyTier = difficultyTier,
                canRotate = canRotate, canPhase = canPhase, canInvertGravity = canInvertGravity,
                floorMaterial = floorMaterial, wallMaterial = wallMaterial, kind = roomKind, profile = echoProfile
            }, RoomsFolderPath, true);
        }
        EditorGUI.EndDisabledGroup();
    }

    /// <summary>Everything the window asks for, so code (menus, builders) can create rooms with the same tool.</summary>
    public struct RoomSpec
    {
        public string name;
        public float width, depth, height;
        public bool north, south, east, west;
        public RoomTag tag;
        public int difficultyTier;
        public Material floorMaterial, wallMaterial;
        public GameObject northDoor, southDoor, eastDoor, westDoor;
        public bool canRotate, canPhase, canInvertGravity;
        public RoomDefinition template;
        public RoomStudioKind kind;
        public EchoRealmProfile profile;
    }

    /// <summary>
    /// Creates (or overwrites without asking) `Rooms/&lt;name&gt;_Room.prefab` and its RoomDefinition exactly like the
    /// Create Room button does. Returns the definition.
    /// </summary>
    public static RoomDefinition CreateRoomAsset(RoomSpec spec)
        => CreateRoomAsset(spec, RoomsFolderPath);

    public static RoomDefinition CreateRoomAsset(RoomSpec spec, string destination, bool interactive = false)
    {
        var w = CreateInstance<RoomCreatorWindow>();
        try
        {
            w.roomName = spec.name;
            w.roomSize = RoomSize.Custom;
            w.customWidth = spec.width; w.customDepth = spec.depth; w.roomHeight = spec.height;
            w.doorNorth = spec.north; w.doorSouth = spec.south; w.doorEast = spec.east; w.doorWest = spec.west;
            w.randomizeDoors = false;
            w.primaryTag = spec.tag;
            w.difficultyTier = spec.difficultyTier;
            w.floorMaterial = spec.floorMaterial;
            w.wallMaterial = spec.wallMaterial;
            w.roomKind = spec.kind;
            w.echoProfile = spec.profile;
            w.doorPrefabNorth = spec.northDoor; w.doorPrefabSouth = spec.southDoor;
            w.doorPrefabEast = spec.eastDoor; w.doorPrefabWest = spec.westDoor;
            w.canRotate = spec.canRotate; w.canPhase = spec.canPhase; w.canInvertGravity = spec.canInvertGravity;
            return w.CreateRoom(destination, interactive, spec.template);
        }
        finally { DestroyImmediate(w); }
    }

    private RoomDefinition CreateRoom(string destination, bool interactive, RoomDefinition template)
    {
        EnsureFolderExists(destination);
        string definitionsPath = destination + "/" + DefinitionSubFolder;
        EnsureFolderExists(definitionsPath);

        string safeName = roomName.Replace(" ", "_");
        string prefabName = $"{safeName}_Room";
        string prefabPath = destination + $"/{prefabName}.prefab";

        if (interactive && File.Exists(prefabPath))
        {
            if (!EditorUtility.DisplayDialog("Room Exists",
                $"A room named '{prefabName}' already exists. Overwrite?",
                "Overwrite", "Cancel"))
            {
                return null;
            }
        }

        // Resolve doors
        bool[] doors = ResolveDoors();
        bool hasNorth = doors[0];
        bool hasSouth = doors[1];
        bool hasEast = doors[2];
        bool hasWest = doors[3];

        // Build room hierarchy
        GameObject root = template
            ? (GameObject)PrefabUtility.InstantiatePrefab(template.RoomPrefab)
            : new GameObject(prefabName);
        root.name = prefabName;

        if (template)
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
        else
        {
            CreateFloor(root.transform);
            GameObject wallsParent = CreateChild(root.transform, "Walls");
            GameObject socketsParent = CreateChild(root.transform, "Sockets");

            CreateWall(wallsParent.transform, socketsParent.transform,
                ConnectionSocket.WallSide.North, hasNorth, doorPrefabNorth);
            CreateWall(wallsParent.transform, socketsParent.transform,
                ConnectionSocket.WallSide.South, hasSouth, doorPrefabSouth);
            CreateWall(wallsParent.transform, socketsParent.transform,
                ConnectionSocket.WallSide.East, hasEast, doorPrefabEast);
            CreateWall(wallsParent.transform, socketsParent.transform,
                ConnectionSocket.WallSide.West, hasWest, doorPrefabWest);

            CreateChild(root.transform, "Props");
            CreateChild(root.transform, "Hazards");
            CreateChild(root.transform, "Lighting");
            CreateCeiling(root.transform);
        }

        bool configureKind = roomKind != RoomStudioKind.Unspecified || echoProfile;
        var kind = roomKind == RoomStudioKind.Unspecified ? RoomStudioKind.Traditional : roomKind;
        bool echo = RoomStudioCapabilities.UsesEcho(kind) || echoProfile;
        var envelope = RoomStudioCapabilities.DefaultEnvelope(customWidth, customDepth, roomHeight);
        if (template && template.TryGetPlacementFootprint(out var authored)) envelope = authored;
        // Save the optional starter alongside the generated room.
        if (configureKind)
            echoProfile = RoomStudioCapabilities.Bind(root, echoProfile, echo, envelope, null, destination, safeName);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        DestroyImmediate(root);

        // Create RoomDefinition ScriptableObject
        string definitionAssetPath = definitionsPath + $"/{prefabName}_Def.asset";
        RoomDefinition definition = CreateOrLoadDefinition(definitionAssetPath);
        if (template)
        {
            EditorUtility.CopySerialized(template, definition);
            var copy = new SerializedObject(definition);
            copy.FindProperty("roomPrefab").objectReferenceValue = prefab;
            copy.ApplyModifiedPropertiesWithoutUndo();
        }
        else SetDefinitionValues(definition, prefab);
        if (configureKind && echo)
        {
            var settings = new SerializedObject(definition);
            RoomStudioCapabilities.SetEnvelope(settings, envelope);
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
        if (configureKind)
            RoomStudioCapabilities.Save(kind, System.Array.Empty<RoomStudioLayerSet>(), echoProfile, echo, prefabPath);
        EditorUtility.SetDirty(definition);
        AssetDatabase.SaveAssetIfDirty(definition);
        AssetDatabase.Refresh();

        // Select and ping the new prefab
        if (interactive)
        {
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
        }

        int doorCount = template ? prefab.GetComponentsInChildren<ConnectionSocket>().Length : CountDoors(doors);
        Debug.Log($"[RoomCreator] Created '{prefabName}' ({definition.RoomWidth}x{definition.RoomDepth}m, " +
                  $"{doorCount} door(s)) at {prefabPath}");
        Debug.Log($"[RoomCreator] Definition saved at {definitionAssetPath}");
        if (interactive) Debug.Log("[RoomCreator] Open the prefab to start designing the interior.");
        return definition;
    }

    /// <summary>Creates the floor plane as a scaled cube.</summary>
    private GameObject CreateFloor(Transform parent)
    {
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor";
        floor.transform.SetParent(parent, false);
        floor.transform.localPosition = new Vector3(0f, -FloorThickness / 2f, 0f);
        floor.transform.localScale = new Vector3(customWidth, FloorThickness, customDepth);

        if (floorMaterial != null)
        {
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
        }

        return floor;
    }

    /// <summary>Creates the ceiling as a scaled cube.</summary>
    private GameObject CreateCeiling(Transform parent)
    {
        GameObject ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ceiling.name = "Ceiling";
        ceiling.transform.SetParent(parent, false);
        ceiling.transform.localPosition = new Vector3(0f, roomHeight + FloorThickness / 2f, 0f);
        ceiling.transform.localScale = new Vector3(customWidth, FloorThickness, customDepth);

        if (wallMaterial != null)
        {
            ceiling.GetComponent<Renderer>().sharedMaterial = wallMaterial;
        }

        return ceiling;
    }

    /// <summary>Creates a wall on the given side, splitting it if a door is present.</summary>
    private void CreateWall(Transform wallsParent, Transform socketsParent,
        ConnectionSocket.WallSide side, bool hasDoor, GameObject doorPrefab = null)
    {
        float halfWidth = customWidth / 2f;
        float halfDepth = customDepth / 2f;
        float wallCenterY = roomHeight / 2f;

        if (!hasDoor)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = $"Wall_{side}";
            wall.transform.SetParent(wallsParent, false);
            SetWallTransform(wall.transform, side, halfWidth, halfDepth, wallCenterY,
                customWidth, customDepth, roomHeight);
            if (wallMaterial != null)
                wall.GetComponent<Renderer>().sharedMaterial = wallMaterial;
        }
        else
        {
            CreateSplitWallWithDoor(wallsParent, socketsParent, side,
                halfWidth, halfDepth, wallCenterY, doorPrefab);
        }
    }

    /// <summary>
    /// Creates two wall segments with a door gap, a connection socket at the bottom of the
    /// opening, and optionally spawns a door prefab as a child of that socket.
    /// </summary>
    private void CreateSplitWallWithDoor(Transform wallsParent, Transform socketsParent,
        ConnectionSocket.WallSide side, float halfWidth, float halfDepth, float wallCenterY,
        GameObject doorPrefab = null)
    {
        bool isNorthSouth = side == ConnectionSocket.WallSide.North ||
                            side == ConnectionSocket.WallSide.South;
        float wallLength = isNorthSouth ? customWidth : customDepth;
        float segmentLength = (wallLength - DoorWidth) / 2f;

        // Left wall segment
        GameObject leftWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leftWall.name = $"Wall_{side}_Left";
        leftWall.transform.SetParent(wallsParent, false);
        SetSplitWallTransform(leftWall.transform, side, halfWidth, halfDepth,
            wallCenterY, segmentLength, isLeft: true);

        // Right wall segment
        GameObject rightWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rightWall.name = $"Wall_{side}_Right";
        rightWall.transform.SetParent(wallsParent, false);
        SetSplitWallTransform(rightWall.transform, side, halfWidth, halfDepth,
            wallCenterY, segmentLength, isLeft: false);

        // Lintel above door gap
        if (roomHeight > DoorHeight)
        {
            float lintelHeight = roomHeight - DoorHeight;
            GameObject lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lintel.name = $"Wall_{side}_Lintel";
            lintel.transform.SetParent(wallsParent, false);
            SetLintelTransform(lintel.transform, side, halfWidth, halfDepth, lintelHeight);
            if (wallMaterial != null)
                lintel.GetComponent<Renderer>().sharedMaterial = wallMaterial;
        }

        if (wallMaterial != null)
        {
            leftWall.GetComponent<Renderer>().sharedMaterial = wallMaterial;
            rightWall.GetComponent<Renderer>().sharedMaterial = wallMaterial;
        }

        // ── Connection socket ──
        // Y = 0: socket sits at floor level (bottom of the door opening).
        // After creation the designer can drag the socket up/down in the RoomShell editor;
        // it will stay clamped between 0 and (RoomHeight - DoorHeight).
        GameObject socketObj = new GameObject($"Socket_{side}");
        socketObj.transform.SetParent(socketsParent, false);
        SetSocketTransform(socketObj.transform, side, halfWidth, halfDepth);  // Y stays 0

        ConnectionSocket socket = socketObj.AddComponent<ConnectionSocket>();
        var so = new SerializedObject(socket);
        so.FindProperty("wallSide").enumValueIndex = (int)side;
        so.FindProperty("socketType").enumValueIndex = (int)ConnectionSocket.SocketType.Standard;
        so.FindProperty("doorPrefab").objectReferenceValue = doorPrefab;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Spawn door as child of socket so it moves with it automatically
        if (doorPrefab != null)
        {
            GameObject doorInstance = PrefabUtility.InstantiatePrefab(doorPrefab, socketObj.transform) as GameObject;
            if (doorInstance == null)
                doorInstance = Object.Instantiate(doorPrefab, socketObj.transform);
            doorInstance.name = "Door";
            doorInstance.transform.localPosition = Vector3.zero;
            doorInstance.transform.localRotation = Quaternion.identity;
            doorInstance.transform.localScale = Vector3.one;
        }

        // Visual door-frame marker posts
        CreateDoorFrameMarker(wallsParent, side, halfWidth, halfDepth);
    }

    /// <summary>Creates visual door frame posts so the designer can see the door opening.</summary>
    private void CreateDoorFrameMarker(Transform wallsParent, ConnectionSocket.WallSide side,
        float halfWidth, float halfDepth)
    {
        float postWidth = 0.15f;
        float halfDoor = DoorWidth / 2f;
        // V9: posts sit inside the room (outer face on the boundary), not centred on it.
        halfWidth -= postWidth / 2f; halfDepth -= postWidth / 2f;

        for (int i = 0; i < 2; i++)
        {
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = $"DoorFrame_{side}_{(i == 0 ? "Left" : "Right")}";
            post.transform.SetParent(wallsParent, false);
            post.transform.localScale = new Vector3(postWidth, DoorHeight, postWidth);

            float offset = i == 0 ? -halfDoor : halfDoor;

            switch (side)
            {
                case ConnectionSocket.WallSide.North:
                    post.transform.localPosition = new Vector3(offset, DoorHeight / 2f, halfDepth);
                    break;
                case ConnectionSocket.WallSide.South:
                    post.transform.localPosition = new Vector3(offset, DoorHeight / 2f, -halfDepth);
                    break;
                case ConnectionSocket.WallSide.East:
                    post.transform.localPosition = new Vector3(halfWidth, DoorHeight / 2f, offset);
                    break;
                case ConnectionSocket.WallSide.West:
                    post.transform.localPosition = new Vector3(-halfWidth, DoorHeight / 2f, offset);
                    break;
            }

            // Orange-ish color for visibility
            Renderer renderer = post.GetComponent<Renderer>();
            if (renderer != null)
            {
                // Shared, saved material (a per-post `new Material` was lost when the prefab saved).
                renderer.sharedMaterial = RoomMaterials.DoorFrameMarker;
            }
        }
    }

    /// <summary>Sets position and scale for a solid (no door) wall.</summary>
    private void SetWallTransform(Transform wall, ConnectionSocket.WallSide side,
        float halfWidth, float halfDepth, float centerY, float width, float depth, float height)
    {
        // V9 convention: the room boundary (socket plane) is the OUTER face of every wall, so two connected rooms
        // meet on that plane with no shared volume (walls centred on it overlapped the neighbour and z-fought).
        halfWidth -= WallThickness / 2f; halfDepth -= WallThickness / 2f;
        switch (side)
        {
            case ConnectionSocket.WallSide.North:
                wall.localPosition = new Vector3(0f, centerY, halfDepth);
                wall.localScale = new Vector3(width, height, WallThickness);
                break;
            case ConnectionSocket.WallSide.South:
                wall.localPosition = new Vector3(0f, centerY, -halfDepth);
                wall.localScale = new Vector3(width, height, WallThickness);
                break;
            case ConnectionSocket.WallSide.East:
                wall.localPosition = new Vector3(halfWidth, centerY, 0f);
                wall.localScale = new Vector3(WallThickness, height, depth);
                break;
            case ConnectionSocket.WallSide.West:
                wall.localPosition = new Vector3(-halfWidth, centerY, 0f);
                wall.localScale = new Vector3(WallThickness, height, depth);
                break;
        }
    }

    /// <summary>Sets position and scale for a split wall segment (left or right of the door).</summary>
    private void SetSplitWallTransform(Transform wall, ConnectionSocket.WallSide side,
        float halfWidth, float halfDepth, float centerY, float segmentLength, bool isLeft)
    {
        // V9 convention: the room boundary (socket plane) is the OUTER face of every wall, so two connected rooms
        // meet on that plane with no shared volume (walls centred on it overlapped the neighbour and z-fought).
        halfWidth -= WallThickness / 2f; halfDepth -= WallThickness / 2f;
        float halfDoor = DoorWidth / 2f;
        float segmentCenter = halfDoor + segmentLength / 2f;
        float sign = isLeft ? -1f : 1f;

        switch (side)
        {
            case ConnectionSocket.WallSide.North:
                wall.localPosition = new Vector3(sign * segmentCenter, centerY, halfDepth);
                wall.localScale = new Vector3(segmentLength, roomHeight, WallThickness);
                break;
            case ConnectionSocket.WallSide.South:
                wall.localPosition = new Vector3(sign * segmentCenter, centerY, -halfDepth);
                wall.localScale = new Vector3(segmentLength, roomHeight, WallThickness);
                break;
            case ConnectionSocket.WallSide.East:
                wall.localPosition = new Vector3(halfWidth, centerY, sign * segmentCenter);
                wall.localScale = new Vector3(WallThickness, roomHeight, segmentLength);
                break;
            case ConnectionSocket.WallSide.West:
                wall.localPosition = new Vector3(-halfWidth, centerY, sign * segmentCenter);
                wall.localScale = new Vector3(WallThickness, roomHeight, segmentLength);
                break;
        }
    }

    /// <summary>Sets position and scale for the lintel piece above a door gap.</summary>
    private void SetLintelTransform(Transform lintel, ConnectionSocket.WallSide side,
        float halfWidth, float halfDepth, float lintelHeight)
    {
        // V9 convention: the room boundary (socket plane) is the OUTER face of every wall, so two connected rooms
        // meet on that plane with no shared volume (walls centred on it overlapped the neighbour and z-fought).
        halfWidth -= WallThickness / 2f; halfDepth -= WallThickness / 2f;
        float lintelCenterY = DoorHeight + lintelHeight / 2f;

        switch (side)
        {
            case ConnectionSocket.WallSide.North:
                lintel.localPosition = new Vector3(0f, lintelCenterY, halfDepth);
                lintel.localScale = new Vector3(DoorWidth, lintelHeight, WallThickness);
                break;
            case ConnectionSocket.WallSide.South:
                lintel.localPosition = new Vector3(0f, lintelCenterY, -halfDepth);
                lintel.localScale = new Vector3(DoorWidth, lintelHeight, WallThickness);
                break;
            case ConnectionSocket.WallSide.East:
                lintel.localPosition = new Vector3(halfWidth, lintelCenterY, 0f);
                lintel.localScale = new Vector3(WallThickness, lintelHeight, DoorWidth);
                break;
            case ConnectionSocket.WallSide.West:
                lintel.localPosition = new Vector3(-halfWidth, lintelCenterY, 0f);
                lintel.localScale = new Vector3(WallThickness, lintelHeight, DoorWidth);
                break;
        }
    }

    /// <summary>Sets socket position and rotation (facing outward from the room).</summary>
    private void SetSocketTransform(Transform socket, ConnectionSocket.WallSide side,
        float halfWidth, float halfDepth)
    {
        switch (side)
        {
            case ConnectionSocket.WallSide.North:
                socket.localPosition = new Vector3(0f, 0f, halfDepth);
                socket.localRotation = Quaternion.LookRotation(Vector3.forward);
                break;
            case ConnectionSocket.WallSide.South:
                socket.localPosition = new Vector3(0f, 0f, -halfDepth);
                socket.localRotation = Quaternion.LookRotation(Vector3.back);
                break;
            case ConnectionSocket.WallSide.East:
                socket.localPosition = new Vector3(halfWidth, 0f, 0f);
                socket.localRotation = Quaternion.LookRotation(Vector3.right);
                break;
            case ConnectionSocket.WallSide.West:
                socket.localPosition = new Vector3(-halfWidth, 0f, 0f);
                socket.localRotation = Quaternion.LookRotation(Vector3.left);
                break;
        }
    }

    /// <summary>Resolves which doors to create, handling randomization.</summary>
    private bool[] ResolveDoors()
    {
        if (!randomizeDoors)
        {
            return new[] { doorNorth, doorSouth, doorEast, doorWest };
        }

        // Random 2-4 doors
        bool[] doors = { false, false, false, false };
        int count = Random.Range(2, 5); // 2 to 4 inclusive

        // Always include at least one opposing pair for connectivity
        int first = Random.Range(0, 4);
        doors[first] = true;

        // Prefer an opposing door as second
        int opposite = first switch
        {
            0 => 1, // North → South
            1 => 0,
            2 => 3, // East → West
            _ => 2
        };
        doors[opposite] = true;

        // Fill remaining randomly
        int placed = 2;
        while (placed < count)
        {
            int idx = Random.Range(0, 4);
            if (!doors[idx])
            {
                doors[idx] = true;
                placed++;
            }
        }

        return doors;
    }

    /// <summary>Creates or loads an existing RoomDefinition asset.</summary>
    private RoomDefinition CreateOrLoadDefinition(string path)
    {
        RoomDefinition existing = AssetDatabase.LoadAssetAtPath<RoomDefinition>(path);
        if (existing != null) return existing;

        RoomDefinition definition = CreateInstance<RoomDefinition>();
        AssetDatabase.CreateAsset(definition, path);
        return definition;
    }

    /// <summary>Sets the RoomDefinition fields via SerializedObject for reliable serialization.</summary>
    private void SetDefinitionValues(RoomDefinition definition, GameObject prefab)
    {
        var so = new SerializedObject(definition);
        so.FindProperty("roomName").stringValue = roomName;
        so.FindProperty("roomPrefab").objectReferenceValue = prefab;
        so.FindProperty("difficultyTier").intValue = difficultyTier;
        so.FindProperty("canRotate").boolValue = canRotate;
        so.FindProperty("canPhase").boolValue = canPhase;
        so.FindProperty("canInvertGravity").boolValue = canInvertGravity;
        so.FindProperty("roomWidth").floatValue = customWidth;
        so.FindProperty("roomDepth").floatValue = customDepth;
        so.FindProperty("roomHeight").floatValue = roomHeight;

        // Set primary tag
        SerializedProperty tagsProp = so.FindProperty("roomTags");
        tagsProp.arraySize = 1;
        tagsProp.GetArrayElementAtIndex(0).enumValueIndex = (int)primaryTag;

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Creates an empty child GameObject under the given parent.</summary>
    private static GameObject CreateChild(Transform parent, string childName)
    {
        GameObject child = new GameObject(childName);
        child.transform.SetParent(parent, false);
        return child;
    }

    /// <summary>Ensures a folder path exists, creating intermediate folders as needed.</summary>
    private static void EnsureFolderExists(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
        string folderName = Path.GetFileName(path);

        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
        {
            EnsureFolderExists(parent);
        }

        AssetDatabase.CreateFolder(parent, folderName);
    }

    private static int CountDoors(bool[] doors)
    {
        int count = 0;
        for (int i = 0; i < doors.Length; i++)
        {
            if (doors[i]) count++;
        }
        return count;
    }
}
