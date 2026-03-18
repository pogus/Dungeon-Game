using System.IO;
using UnityEngine;
using UnityEditor;

/// <summary>
/// Custom editor for RoomShell. Provides inspector controls with live preview,
/// scene view dimension handles, prefab saving, and definition auto-management.
/// Editing is only allowed on scene instances — not on prefab assets directly.
/// </summary>
[CustomEditor(typeof(RoomShell))]
public class RoomShellEditor : Editor
{
    private const float HandleSize = 0.6f;
    private const string DefinitionsFolder = "Assets/Rooms/Definitions";
    private const string RoomsFolder = "Assets/Rooms";

    private static readonly Color DimensionHandleColor = new Color(1f, 0.7f, 0.2f, 0.9f);
    private static readonly Color RoomWireColor = new Color(0.2f, 0.8f, 1f, 0.5f);
    private static readonly Color DoorOpeningColor = new Color(0.2f, 1f, 0.4f, 0.6f);

    private RoomShell shell;
    private SerializedObject definitionSO;

    // Cached serialized properties
    private SerializedProperty propDefinition;
    private SerializedProperty propGenerateFloor;
    private SerializedProperty propGenerateCeiling;

    private void OnEnable()
    {
        shell = (RoomShell)target;

        propDefinition = serializedObject.FindProperty("roomDefinition");
        propGenerateFloor = serializedObject.FindProperty("generateFloor");
        propGenerateCeiling = serializedObject.FindProperty("generateCeiling");

        // Auto-link RoomDefinition if not assigned
        if (shell.RoomDefinition == null && !PrefabUtility.IsPartOfPrefabAsset(shell.gameObject))
        {
            if (shell.TryAutoLinkDefinition())
            {
                EditorUtility.SetDirty(shell);
            }
        }

        // Auto-link RoomBuildSettings if not assigned
        if (shell.BuildSettings == null && !PrefabUtility.IsPartOfPrefabAsset(shell.gameObject))
        {
            if (shell.TryAutoLinkBuildSettings())
            {
                EditorUtility.SetDirty(shell);
            }
        }
    }

    public override void OnInspectorGUI()
    {
        // Block editing on prefab assets to prevent data corruption
        if (PrefabUtility.IsPartOfPrefabAsset(shell.gameObject))
        {
            EditorGUILayout.HelpBox(
                "Drag this room prefab into the scene to edit.\n" +
                "Modifying prefab assets directly is disabled to prevent data corruption.",
                MessageType.Info);
            return;
        }

        serializedObject.Update();

        // ── Room Definition ──
        EditorGUILayout.LabelField("Room Definition", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(propDefinition);
        serializedObject.ApplyModifiedProperties();

        if (shell.RoomDefinition != null)
        {
            DrawDimensionFields();
        }
        else
        {
            EditorGUILayout.HelpBox(
                "No RoomDefinition linked. Expected: room 'second_Room' finds 'second_Room_Def.asset' in Definitions folder.",
                MessageType.Warning);

            if (GUILayout.Button("Auto-Find Definition"))
            {
                if (shell.TryAutoLinkDefinition())
                {
                    EditorUtility.SetDirty(shell);
                }
            }
        }

        EditorGUILayout.Space(6);

        // ── Structure Toggles (auto-rebuild on change) ──
        serializedObject.Update();

        EditorGUI.BeginChangeCheck();

        EditorGUILayout.LabelField("Structure Toggles", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(propGenerateFloor);
        EditorGUILayout.PropertyField(propGenerateCeiling);

        bool settingsChanged = EditorGUI.EndChangeCheck();
        serializedObject.ApplyModifiedProperties();

        if (settingsChanged)
        {
            shell.RebuildWalls();
            EditorUtility.SetDirty(shell);
        }

        // ── Socket Summary ──
        EditorGUILayout.Space(6);
        ConnectionSocket[] sockets = shell.GetComponentsInChildren<ConnectionSocket>();
        EditorGUILayout.LabelField("Sockets", EditorStyles.boldLabel);

        if (sockets.Length == 0)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.LabelField("No sockets found.");
            EditorGUI.indentLevel--;
        }

        foreach (ConnectionSocket socket in sockets)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Header: side, type, current position
            EditorGUILayout.LabelField(
                $"{socket.Side}  ({socket.Type})   pos: {socket.transform.localPosition:F1}",
                EditorStyles.miniBoldLabel);

            // Door prefab field — editing it auto-spawns/removes the door child
            SerializedObject socketSO = new SerializedObject(socket);
            socketSO.Update();
            SerializedProperty doorPrefabProp = socketSO.FindProperty("doorPrefab");

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(doorPrefabProp, new GUIContent("Door Prefab"));
            if (EditorGUI.EndChangeCheck())
            {
                socketSO.ApplyModifiedProperties();
                Undo.RecordObject(socket.gameObject, "Set Door Prefab");
                socket.SpawnOrReplaceDoor();
                EditorUtility.SetDirty(shell);
                SceneView.RepaintAll();
            }
            else
            {
                socketSO.ApplyModifiedProperties();
            }

            // Manual respawn button — useful if the Door child was accidentally deleted
            EditorGUI.BeginDisabledGroup(socket.DoorPrefab == null);
            GUI.backgroundColor = new Color(0.5f, 0.7f, 1f);
            if (GUILayout.Button("Respawn Door", GUILayout.Height(20)))
            {
                Undo.RecordObject(socket.gameObject, "Respawn Door");
                socket.SpawnOrReplaceDoor();
                EditorUtility.SetDirty(shell);
                SceneView.RepaintAll();
            }
            GUI.backgroundColor = Color.white;
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(2);
        }

        // ── Action Buttons ──
        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("Actions", EditorStyles.boldLabel);

        GUI.backgroundColor = new Color(0.4f, 0.85f, 0.4f);
        if (GUILayout.Button("Reset to Prefab Defaults", GUILayout.Height(28)))
        {
            shell.ResetToDefault();
            EditorUtility.SetDirty(shell);
        }

        GUI.backgroundColor = new Color(0.3f, 0.6f, 1f);
        if (GUILayout.Button("Save to Prefab", GUILayout.Height(28)))
        {
            SaveToPrefab();
        }

        GUI.backgroundColor = Color.white;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // DIMENSION EDITING (reads/writes to RoomDefinition asset)
    // ─────────────────────────────────────────────────────────────────────────

    private void DrawDimensionFields()
    {
        EnsureDefinitionSO();
        if (definitionSO == null) return;

        definitionSO.Update();

        SerializedProperty widthProp = definitionSO.FindProperty("roomWidth");
        SerializedProperty depthProp = definitionSO.FindProperty("roomDepth");
        SerializedProperty heightProp = definitionSO.FindProperty("roomHeight");

        EditorGUI.indentLevel++;
        EditorGUI.BeginChangeCheck();

        float minW = shell.MinRoomWidth;
        float minD = shell.MinRoomDepth;
        float minH = shell.MinRoomHeight;

        float newWidth = EditorGUILayout.FloatField("Width (X)", widthProp.floatValue);
        widthProp.floatValue = Mathf.Max(minW, newWidth);

        float newDepth = EditorGUILayout.FloatField("Depth (Z)", depthProp.floatValue);
        depthProp.floatValue = Mathf.Max(minD, newDepth);

        float newHeight = EditorGUILayout.FloatField("Height (Y)", heightProp.floatValue);
        heightProp.floatValue = Mathf.Max(minH, newHeight);

        if (EditorGUI.EndChangeCheck())
        {
            definitionSO.ApplyModifiedProperties();
            shell.RebuildWalls();
            EditorUtility.SetDirty(shell.RoomDefinition);
        }

        EditorGUI.indentLevel--;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // SAVE TO PREFAB
    // ─────────────────────────────────────────────────────────────────────────

    private void SaveToPrefab()
    {
        GameObject root = shell.gameObject;
        string prefabPath;

        if (PrefabUtility.IsPartOfPrefabInstance(root))
        {
            // Push overrides back to the source prefab
            GameObject prefabRoot = PrefabUtility.GetNearestPrefabInstanceRoot(root);
            prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
            PrefabUtility.ApplyPrefabInstance(prefabRoot, InteractionMode.UserAction);
            Debug.Log($"[RoomShell] Applied changes to prefab: {prefabPath}");
        }
        else
        {
            // Save as new prefab
            prefabPath = EditorUtility.SaveFilePanelInProject(
                "Save Room Prefab", root.name, "prefab",
                "Choose where to save the room prefab.", RoomsFolder);

            if (string.IsNullOrEmpty(prefabPath)) return;

            PrefabUtility.SaveAsPrefabAssetAndConnect(root, prefabPath, InteractionMode.UserAction);
            Debug.Log($"[RoomShell] Created new prefab: {prefabPath}");
        }

        // Ensure a matching RoomDefinition asset exists
        EnsureDefinitionExists(prefabPath);
    }

    private void EnsureDefinitionExists(string prefabPath)
    {
        string prefabName = Path.GetFileNameWithoutExtension(prefabPath);
        string defPath = $"{DefinitionsFolder}/{prefabName}_Def.asset";

        // Already exists — just make sure it's linked
        if (AssetDatabase.LoadAssetAtPath<RoomDefinition>(defPath) != null)
        {
            shell.TryAutoLinkDefinition();
            return;
        }

        // Ensure directory exists
        if (!AssetDatabase.IsValidFolder(DefinitionsFolder))
        {
            string parent = Path.GetDirectoryName(DefinitionsFolder);
            string folder = Path.GetFileName(DefinitionsFolder);
            AssetDatabase.CreateFolder(parent, folder);
        }

        // Create new definition asset
        RoomDefinition def = ScriptableObject.CreateInstance<RoomDefinition>();
        SerializedObject defSO = new SerializedObject(def);
        defSO.FindProperty("roomName").stringValue = prefabName;
        defSO.FindProperty("roomWidth").floatValue = shell.RoomWidth;
        defSO.FindProperty("roomDepth").floatValue = shell.RoomDepth;
        defSO.FindProperty("roomHeight").floatValue = shell.RoomHeight;

        // Link the prefab reference
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab != null)
        {
            defSO.FindProperty("roomPrefab").objectReferenceValue = prefab;
        }

        defSO.ApplyModifiedPropertiesWithoutUndo();

        AssetDatabase.CreateAsset(def, defPath);
        AssetDatabase.SaveAssets();

        Debug.Log($"[RoomShell] Created definition: {defPath}");

        // Auto-link the new definition
        shell.TryAutoLinkDefinition();
        EditorUtility.SetDirty(shell);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // SCENE VIEW
    // ─────────────────────────────────────────────────────────────────────────

    private void OnSceneGUI()
    {
        if (shell == null) return;
        if (PrefabUtility.IsPartOfPrefabAsset(shell.gameObject)) return;

        DrawRoomWireframe();
        DrawDoorOpenings();

        if (shell.RoomDefinition != null)
        {
            DrawDimensionHandles();
        }
    }

    private void DrawRoomWireframe()
    {
        Handles.color = RoomWireColor;
        Handles.matrix = shell.transform.localToWorldMatrix;

        Vector3 center = new Vector3(0f, shell.RoomHeight / 2f, 0f);
        Vector3 size = new Vector3(shell.RoomWidth, shell.RoomHeight, shell.RoomDepth);
        Handles.DrawWireCube(center, size);

        Handles.matrix = Matrix4x4.identity;
    }

    private void DrawDoorOpenings()
    {
        ConnectionSocket[] sockets = shell.GetComponentsInChildren<ConnectionSocket>();
        Handles.color = DoorOpeningColor;

        foreach (ConnectionSocket socket in sockets)
        {
            Vector3 localPos = socket.transform.localPosition;
            float halfDW = shell.DoorWidth / 2f;

            GetDoorCorners(socket.Side, localPos, halfDW, shell.DoorHeight,
                out Vector3 bl, out Vector3 br, out Vector3 tr, out Vector3 tl);

            Vector3 wBL = shell.transform.TransformPoint(bl);
            Vector3 wBR = shell.transform.TransformPoint(br);
            Vector3 wTR = shell.transform.TransformPoint(tr);
            Vector3 wTL = shell.transform.TransformPoint(tl);

            Handles.DrawLine(wBL, wBR);
            Handles.DrawLine(wBR, wTR);
            Handles.DrawLine(wTR, wTL);
            Handles.DrawLine(wTL, wBL);

            Handles.color = new Color(0.2f, 1f, 0.4f, 0.2f);
            Handles.DrawLine(wBL, wTR);
            Handles.DrawLine(wBR, wTL);
            Handles.color = DoorOpeningColor;
        }
    }

    private void GetDoorCorners(ConnectionSocket.WallSide side, Vector3 localPos,
        float halfDW, float doorHeight,
        out Vector3 bl, out Vector3 br, out Vector3 tr, out Vector3 tl)
    {
        // Socket Y is the BOTTOM of the opening. Door extends upward by doorHeight.
        float bottom = localPos.y;
        float top = localPos.y + doorHeight;

        switch (side)
        {
            case ConnectionSocket.WallSide.North:
            case ConnectionSocket.WallSide.South:
                bl = new Vector3(localPos.x - halfDW, bottom, localPos.z);
                br = new Vector3(localPos.x + halfDW, bottom, localPos.z);
                tr = new Vector3(localPos.x + halfDW, top, localPos.z);
                tl = new Vector3(localPos.x - halfDW, top, localPos.z);
                break;
            case ConnectionSocket.WallSide.East:
            case ConnectionSocket.WallSide.West:
                bl = new Vector3(localPos.x, bottom, localPos.z - halfDW);
                br = new Vector3(localPos.x, bottom, localPos.z + halfDW);
                tr = new Vector3(localPos.x, top, localPos.z + halfDW);
                tl = new Vector3(localPos.x, top, localPos.z - halfDW);
                break;
            default:
                bl = br = tr = tl = localPos;
                break;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // DIMENSION HANDLES
    // ─────────────────────────────────────────────────────────────────────────

    private void DrawDimensionHandles()
    {
        EnsureDefinitionSO();
        if (definitionSO == null) return;

        float width = shell.RoomWidth;
        float depth = shell.RoomDepth;
        float height = shell.RoomHeight;
        Vector3 roomCenter = shell.transform.TransformPoint(new Vector3(0f, height / 2f, 0f));

        DrawFaceHandle(roomCenter, shell.transform.right, width / 2f, "roomWidth", true);
        DrawFaceHandle(roomCenter, -shell.transform.right, width / 2f, "roomWidth", true);
        DrawFaceHandle(roomCenter, shell.transform.forward, depth / 2f, "roomDepth", true);
        DrawFaceHandle(roomCenter, -shell.transform.forward, depth / 2f, "roomDepth", true);
        DrawFaceHandle(
            shell.transform.TransformPoint(new Vector3(0f, height, 0f)),
            shell.transform.up, 0f, "roomHeight", false);
    }

    private void DrawFaceHandle(Vector3 center, Vector3 direction, float halfExtent,
        string propertyName, bool isSymmetric)
    {
        Vector3 handlePos = center + direction * halfExtent;
        float size = HandleUtility.GetHandleSize(handlePos) * HandleSize;

        Handles.color = DimensionHandleColor;
        EditorGUI.BeginChangeCheck();

        Vector3 newPos = Handles.Slider(handlePos, direction, size, Handles.CubeHandleCap, 0.1f);

        if (EditorGUI.EndChangeCheck())
        {
            definitionSO.Update();
            SerializedProperty prop = definitionSO.FindProperty(propertyName);

            if (isSymmetric)
            {
                float delta = Vector3.Dot(newPos - handlePos, direction);
                // Enforce minimum based on door + wall constraints
                float minDim = propertyName == "roomWidth" ? shell.MinRoomWidth :
                               propertyName == "roomDepth" ? shell.MinRoomDepth : shell.MinRoomHeight;
                float newValue = Mathf.Max(minDim, prop.floatValue + delta * 2f);
                prop.floatValue = newValue;
            }
            else
            {
                float localY = shell.transform.InverseTransformPoint(newPos).y;
                prop.floatValue = Mathf.Max(shell.MinRoomHeight, localY);
            }

            definitionSO.ApplyModifiedProperties();
            shell.RebuildWalls();
            EditorUtility.SetDirty(shell.RoomDefinition);
        }
    }

    private void EnsureDefinitionSO()
    {
        if (shell.RoomDefinition == null)
        {
            definitionSO = null;
            return;
        }

        if (definitionSO == null || definitionSO.targetObject != shell.RoomDefinition)
        {
            definitionSO = new SerializedObject(shell.RoomDefinition);
        }
    }
}