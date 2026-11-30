#if UNITY_EDITOR // editor-only tool: keep it out of player builds
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor window for painting water splines in the scene.
/// Accessible via Tools > Water Painter.
/// Supports painting spline points, editing positions and widths, mesh generation,
/// and slope-aware material assignment with foam transitions.
/// </summary>
public class WaterPainterWindow : EditorWindow
{
    // Tab names
    private readonly string[] mainTabNames = { "Paint", "Edit", "Generate", "Settings" };
    private int currentTab;
    private Vector2 scrollPos;

    // Paint state
    private bool paintModeActive;

    // References
    [SerializeField]
    private SO_WaterToolSettings toolSettings;
    private GameObject waterObject;
    private WaterSplineData splineData;

    // Edit state
    private int selectedPointIndex = -1;

    // Raycast buffer
    private readonly RaycastHit[] hitBuffer = new RaycastHit[1];

    // Scene view colors
    private static readonly Color COLOR_WATERFALL = new(0.3f, 0.5f, 1f, 0.8f);
    private static readonly Color COLOR_FLAT_WATER = new(0f, 0.8f, 0.8f, 0.8f);
    private static readonly Color COLOR_FOAM = new(1f, 1f, 1f, 0.8f);
    private static readonly Color COLOR_BRUSH = new(0f, 0.7f, 1f, 0.5f);
    private static readonly Color COLOR_SELECTED = Color.yellow;
    private static readonly Color COLOR_POINT = Color.cyan;
    private static readonly Color COLOR_WIDTH = new(0.2f, 0.4f, 1f, 0.9f);

    [MenuItem("Tools/Water Painter")]
    public static void Open()
    {
        var window = GetWindow<WaterPainterWindow>("Water Painter");
        window.Show();
    }

    private void OnEnable()
    {
        SceneView.duringSceneGui += OnSceneGUI;
        LoadSettings();
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
    }

    private void LoadSettings()
    {
        if (toolSettings == null)
        {
            toolSettings = AssetDatabase.LoadAssetAtPath<SO_WaterToolSettings>(
                "Assets/_Game/Tools/Water/WaterToolSettings.asset");
        }
    }

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        // Tool settings reference
        toolSettings = (SO_WaterToolSettings)EditorGUILayout.ObjectField(
            "Tool Settings", toolSettings, typeof(SO_WaterToolSettings), false);

        if (toolSettings == null)
        {
            EditorGUILayout.HelpBox(
                "Assign a Water Tool Settings asset or create one.", MessageType.Warning);
            if (GUILayout.Button("Create Settings Asset"))
            {
                CreateSettingsAsset();
            }
            EditorGUILayout.EndScrollView();
            return;
        }

        // Water object reference
        EditorGUI.BeginChangeCheck();
        waterObject = (GameObject)EditorGUILayout.ObjectField(
            "Water Object", waterObject, typeof(GameObject), true);
        if (EditorGUI.EndChangeCheck() && waterObject != null)
        {
            splineData = waterObject.GetComponent<WaterSplineData>();
        }

        EditorGUILayout.Space(10);

        // Main tabs
        currentTab = GUILayout.Toolbar(currentTab, mainTabNames);
        EditorGUILayout.Space(5);

        switch (currentTab)
        {
            case 0: DrawPaintTab(); break;
            case 1: DrawEditTab(); break;
            case 2: DrawGenerateTab(); break;
            case 3: DrawSettingsTab(); break;
        }

        EditorGUILayout.EndScrollView();
    }

    // ═══════════════════════════════════════════════
    //  PAINT TAB
    // ═══════════════════════════════════════════════

    private void DrawPaintTab()
    {
        EditorGUILayout.LabelField("Paint Spline Points", EditorStyles.boldLabel);

        // Paint toggle button
        Color originalBg = GUI.backgroundColor;
        GUI.backgroundColor = paintModeActive ? Color.red : Color.green;
        string buttonLabel = paintModeActive ? "Stop Painting (Esc)" : "Start Painting";
        if (GUILayout.Button(buttonLabel, GUILayout.Height(30)))
        {
            paintModeActive = !paintModeActive;
            if (paintModeActive)
                EnsureWaterObject();
        }
        GUI.backgroundColor = originalBg;

        if (paintModeActive)
        {
            EditorGUILayout.HelpBox(
                "Left-click on terrain to place spline points.\n" +
                "Points are connected in placement order.\n" +
                "Press Escape or Right-click to stop painting.",
                MessageType.Info);
        }

        EditorGUILayout.Space(5);

        // Width defaults
        EditorGUI.BeginChangeCheck();
        toolSettings.defaultWidthLeft = EditorGUILayout.FloatField(
            "Default Width Left", toolSettings.defaultWidthLeft);
        toolSettings.defaultWidthRight = EditorGUILayout.FloatField(
            "Default Width Right", toolSettings.defaultWidthRight);
        toolSettings.defaultWaterHeight = EditorGUILayout.FloatField(
            "Default Water Height", toolSettings.defaultWaterHeight);
        if (EditorGUI.EndChangeCheck())
        {
            EditorUtility.SetDirty(toolSettings);
        }

        // Point count and clear
        if (splineData != null)
        {
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField($"Points placed: {splineData.PointCount}");

            if (splineData.PointCount > 0 && GUILayout.Button("Clear All Points"))
            {
                Undo.RecordObject(splineData, "Clear Water Points");
                splineData.ClearPoints();
                SceneView.RepaintAll();
            }

            // Quick actions
            EditorGUILayout.Space(5);
            if (GUILayout.Button("Create New Spline Object"))
            {
                waterObject = null;
                splineData = null;
                if (paintModeActive)
                    EnsureWaterObject();
            }
        }
    }

    // ═══════════════════════════════════════════════
    //  EDIT TAB
    // ═══════════════════════════════════════════════

    private void DrawEditTab()
    {
        if (splineData == null || splineData.PointCount == 0)
        {
            EditorGUILayout.HelpBox(
                "No spline data to edit. Use the Paint tab to place points first.",
                MessageType.Info);
            return;
        }

        EditorGUILayout.LabelField("Edit Control Points", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Click a point in Scene View to select it.\n" +
            "Drag position handle to move, cube handles to adjust width.\n" +
            "Delete key removes selected point.",
            MessageType.Info);

        EditorGUILayout.Space(5);

        // Point list overview
        EditorGUILayout.LabelField($"Total Points: {splineData.PointCount}");

        if (selectedPointIndex >= 0 && selectedPointIndex < splineData.PointCount)
        {
            DrawSelectedPointEditor();
        }
        else
        {
            EditorGUILayout.LabelField("No point selected. Click one in Scene View.");
        }

        // Connections
        EditorGUILayout.Space(10);
        DrawConnectionsEditor();

        // Batch operations
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Batch Operations", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Auto-Detect Heights"))
        {
            AutoDetectWaterHeights();
        }
        if (GUILayout.Button("Auto-Detect Widths"))
        {
            AutoDetectWidths();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Set All Heights"))
        {
            SetAllWaterHeights(toolSettings.defaultWaterHeight);
        }
        if (GUILayout.Button("Set All Widths"))
        {
            SetAllWidths(toolSettings.defaultWidthLeft, toolSettings.defaultWidthRight);
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawSelectedPointEditor()
    {
        EditorGUILayout.Space(5);
        EditorGUILayout.LabelField($"Selected: Point {selectedPointIndex}", EditorStyles.boldLabel);

        WaterSplinePoint point = splineData.Points[selectedPointIndex];

        EditorGUI.BeginChangeCheck();
        point.position = EditorGUILayout.Vector3Field("Position", point.position);
        point.widthLeft = Mathf.Max(0.05f, EditorGUILayout.FloatField("Width Left", point.widthLeft));
        point.widthRight = Mathf.Max(0.05f, EditorGUILayout.FloatField("Width Right", point.widthRight));
        point.waterHeight = Mathf.Max(0f, EditorGUILayout.FloatField("Water Height", point.waterHeight));
        point.normal = EditorGUILayout.Vector3Field("Normal", point.normal).normalized;
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(splineData, "Edit Water Point");
            SceneView.RepaintAll();
        }

        EditorGUILayout.Space(5);

        // Delete
        if (GUILayout.Button("Delete Selected Point"))
        {
            Undo.RecordObject(splineData, "Delete Water Point");
            splineData.RemovePoint(selectedPointIndex);
            selectedPointIndex = Mathf.Min(selectedPointIndex, splineData.PointCount - 1);
            SceneView.RepaintAll();
            Repaint();
        }

        // Insert before/after
        EditorGUILayout.BeginHorizontal();
        if (selectedPointIndex > 0 && GUILayout.Button("Insert Before"))
        {
            InsertPointBetween(selectedPointIndex - 1, selectedPointIndex);
        }
        if (selectedPointIndex < splineData.PointCount - 1 && GUILayout.Button("Insert After"))
        {
            InsertPointBetween(selectedPointIndex, selectedPointIndex + 1);
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawConnectionsEditor()
    {
        EditorGUILayout.LabelField("Spline Connections", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Connect splines to chain water flows: waterfall into dam, dam into river, etc.",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();
        splineData.upstream = (WaterSplineData)EditorGUILayout.ObjectField(
            "Upstream (flows in)", splineData.upstream, typeof(WaterSplineData), true);
        splineData.downstream = (WaterSplineData)EditorGUILayout.ObjectField(
            "Downstream (flows out)", splineData.downstream, typeof(WaterSplineData), true);
        if (EditorGUI.EndChangeCheck())
        {
            EditorUtility.SetDirty(splineData);
        }
    }

    // ═══════════════════════════════════════════════
    //  GENERATE TAB
    // ═══════════════════════════════════════════════

    private void DrawGenerateTab()
    {
        EditorGUILayout.LabelField("Mesh Generation", EditorStyles.boldLabel);

        if (splineData == null || splineData.PointCount < 2)
        {
            EditorGUILayout.HelpBox(
                "Need at least 2 spline points to generate a mesh.",
                MessageType.Warning);
            return;
        }

        // Stats
        EditorGUILayout.LabelField($"Control points: {splineData.PointCount}");
        EditorGUILayout.LabelField($"Subdivisions: {toolSettings.subdivisions}");
        int estimatedVerts = ((splineData.PointCount - 1) * toolSettings.subdivisions + 1) * 2;
        EditorGUILayout.LabelField($"Estimated vertices: {estimatedVerts}");

        EditorGUILayout.Space(5);

        // Subdivision control (quick access)
        EditorGUI.BeginChangeCheck();
        toolSettings.subdivisions = EditorGUILayout.IntSlider(
            "Subdivisions", toolSettings.subdivisions, 1, 20);
        if (EditorGUI.EndChangeCheck())
        {
            EditorUtility.SetDirty(toolSettings);
        }

        EditorGUILayout.Space(10);

        // Generate button
        if (GUILayout.Button("Generate Mesh", GUILayout.Height(35)))
        {
            GenerateWaterMesh();
        }

        if (GUILayout.Button("Clear Mesh"))
        {
            ClearMesh();
        }

        // Generate all connected splines
        EditorGUILayout.Space(5);
        if (GUILayout.Button("Generate All Connected Splines"))
        {
            GenerateAllConnected();
        }

        // Texture generation section
        EditorGUILayout.Space(15);
        EditorGUILayout.LabelField("Texture Generation", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Generate procedural textures for foam and water normals.\n" +
            "Saved to Assets/water/ folder.",
            MessageType.Info);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Generate Foam Texture"))
        {
            WaterTextureGenerator.GenerateAndSaveFoamTexture("Assets/_Game/Tools/Water/FoamNoise.png");
        }
        if (GUILayout.Button("Generate Water Normal"))
        {
            WaterTextureGenerator.GenerateAndSaveNormalTexture("Assets/_Game/Tools/Water/WaterNormal.png");
        }
        EditorGUILayout.EndHorizontal();
    }

    // ═══════════════════════════════════════════════
    //  SETTINGS TAB
    // ═══════════════════════════════════════════════

    private void DrawSettingsTab()
    {
        EditorGUILayout.LabelField("Water Tool Settings", EditorStyles.boldLabel);

        if (toolSettings == null) return;

        // Draw the full settings inspector inline
        Editor settingsEditor = Editor.CreateEditor(toolSettings);
        settingsEditor.OnInspectorGUI();
        DestroyImmediate(settingsEditor);

        EditorGUILayout.Space(10);

        // Material quick-assign helpers
        EditorGUILayout.LabelField("Quick Material Setup", EditorStyles.boldLabel);
        if (GUILayout.Button("Auto-Find Materials in Water Folder"))
        {
            AutoFindMaterials();
        }
    }

    // ═══════════════════════════════════════════════
    //  SCENE GUI
    // ═══════════════════════════════════════════════

    private void OnSceneGUI(SceneView sceneView)
    {
        if (toolSettings == null) return;

        // Paint mode input handling
        if (paintModeActive && currentTab == 0)
            HandlePaintMode(sceneView);

        // Edit mode handles
        if (currentTab == 1)
            HandleEditMode();

        // Always draw spline visualization
        DrawSplineVisualization();
    }

    private void HandlePaintMode(SceneView sceneView)
    {
        // Prevent default scene interaction while painting
        HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));

        Event e = Event.current;

        // Escape to stop
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
        {
            paintModeActive = false;
            e.Use();
            Repaint();
            return;
        }

        // Raycast to terrain
        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        if (Physics.RaycastNonAlloc(ray, hitBuffer, 1000f, toolSettings.hitMask) > 0)
        {
            RaycastHit hit = hitBuffer[0];

            // Draw brush preview
            Handles.color = COLOR_BRUSH;
            Handles.DrawSolidDisc(hit.point, hit.normal, 0.3f);
            Handles.DrawWireDisc(hit.point, hit.normal, 0.3f);

            // Draw preview width lines
            if (splineData != null)
            {
                Vector3 tangentPreview;
                if (splineData.PointCount > 0)
                {
                    Vector3 lastPos = splineData.Points[splineData.PointCount - 1].position;
                    tangentPreview = (hit.point - lastPos).normalized;

                    // Draw dotted line from last point to cursor
                    Handles.color = COLOR_POINT;
                    Handles.DrawDottedLine(lastPos, hit.point, 3f);
                }
                else
                {
                    tangentPreview = sceneView.camera.transform.right;
                }

                // Preview width at cursor
                Vector3 binormal = WaterSplineData.ComputeBinormal(tangentPreview);
                Vector3 left = hit.point - binormal * toolSettings.defaultWidthLeft;
                Vector3 right = hit.point + binormal * toolSettings.defaultWidthRight;

                Handles.color = COLOR_WIDTH;
                Handles.DrawLine(left, right, 2f);
            }

            // Left-click to place point
            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
            {
                PlacePoint(hit.point, hit.normal);
                e.Use();
            }

            // Right-click to stop painting
            if (e.type == EventType.MouseDown && e.button == 1)
            {
                paintModeActive = false;
                e.Use();
                Repaint();
            }
        }

        sceneView.Repaint();
    }

    private void HandleEditMode()
    {
        if (splineData == null || splineData.PointCount == 0) return;

        Event e = Event.current;

        // Delete key removes selected point
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Delete
            && selectedPointIndex >= 0)
        {
            Undo.RecordObject(splineData, "Delete Water Point");
            splineData.RemovePoint(selectedPointIndex);
            selectedPointIndex = Mathf.Min(selectedPointIndex, splineData.PointCount - 1);
            e.Use();
            Repaint();
            return;
        }

        // Draw handles for each point
        for (int i = 0; i < splineData.PointCount; i++)
        {
            WaterSplinePoint point = splineData.Points[i];
            bool isSelected = (i == selectedPointIndex);

            float handleSize = HandleUtility.GetHandleSize(point.position) * 0.12f;

            // Clickable point sphere
            Handles.color = isSelected ? COLOR_SELECTED : COLOR_POINT;
            if (Handles.Button(point.position, Quaternion.identity,
                    handleSize, handleSize * 1.5f, Handles.SphereHandleCap))
            {
                selectedPointIndex = i;
                Repaint();
            }

            // Draw handles for selected point
            if (isSelected)
            {
                DrawPointEditHandles(point, i);
            }
        }
    }

    private void DrawPointEditHandles(WaterSplinePoint point, int index)
    {
        // Position handle
        EditorGUI.BeginChangeCheck();
        Vector3 newPos = Handles.PositionHandle(point.position, Quaternion.identity);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(splineData, "Move Water Point");
            point.position = newPos;
        }

        // Width handles
        Vector3 tangent = splineData.GetTangentAtIndex(index);
        Vector3 binormal = WaterSplineData.ComputeBinormal(tangent);

        // Left width handle (cube)
        Vector3 leftPos = point.position - binormal * point.widthLeft;
        float cubeSize = HandleUtility.GetHandleSize(leftPos) * 0.08f;

        EditorGUI.BeginChangeCheck();
        Handles.color = COLOR_WIDTH;
        Vector3 newLeftPos = Handles.Slider(leftPos, -binormal, cubeSize * 3f,
            Handles.CubeHandleCap, 0.01f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(splineData, "Adjust Water Width Left");
            point.widthLeft = Mathf.Max(0.05f, Vector3.Distance(point.position, newLeftPos));
        }

        // Right width handle (cube)
        Vector3 rightPos = point.position + binormal * point.widthRight;

        EditorGUI.BeginChangeCheck();
        Handles.color = COLOR_WIDTH;
        Vector3 newRightPos = Handles.Slider(rightPos, binormal, cubeSize * 3f,
            Handles.CubeHandleCap, 0.01f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(splineData, "Adjust Water Width Right");
            point.widthRight = Mathf.Max(0.05f, Vector3.Distance(point.position, newRightPos));
        }

        // Water height handle (vertical slider above the point)
        Vector3 heightPos = point.position + Vector3.up * point.waterHeight;
        EditorGUI.BeginChangeCheck();
        Handles.color = new Color(0f, 0.5f, 1f, 0.9f);
        Vector3 newHeightPos = Handles.Slider(heightPos, Vector3.up, cubeSize * 3f,
            Handles.ConeHandleCap, 0.01f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(splineData, "Adjust Water Height");
            point.waterHeight = Mathf.Max(0f, newHeightPos.y - point.position.y);
        }

        // Draw water surface indicator at height level
        Vector3 surfaceCenter = point.position + Vector3.up * point.waterHeight;
        Vector3 surfaceLeft = surfaceCenter - binormal * point.widthLeft;
        Vector3 surfaceRight = surfaceCenter + binormal * point.widthRight;
        Handles.color = new Color(0.2f, 0.6f, 1f, 0.4f);
        Handles.DrawLine(surfaceLeft, surfaceRight, 2f);
        Handles.DrawDottedLine(point.position, surfaceCenter, 3f);

        // Draw width line at ground level
        Handles.color = COLOR_WIDTH;
        Handles.DrawLine(leftPos, rightPos, 2f);

        // Labels
        Handles.Label(leftPos + Vector3.up * 0.15f, $"L: {point.widthLeft:F2}");
        Handles.Label(rightPos + Vector3.up * 0.15f, $"R: {point.widthRight:F2}");
        Handles.Label(heightPos + Vector3.right * 0.15f, $"H: {point.waterHeight:F2}");
    }

    private void DrawSplineVisualization()
    {
        if (splineData == null || splineData.PointCount < 2) return;

        List<WaterSplinePoint> points = splineData.Points;

        // Draw slope-colored spline
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector3 tangent = (points[i + 1].position - points[i].position).normalized;
            float slopeAngle = Mathf.Asin(Mathf.Abs(tangent.y)) * Mathf.Rad2Deg;

            if (slopeAngle >= toolSettings.waterfallSlopeThreshold)
                Handles.color = COLOR_WATERFALL;
            else if (slopeAngle >= toolSettings.waterfallSlopeThreshold - toolSettings.foamTransitionRange)
                Handles.color = COLOR_FOAM;
            else
                Handles.color = COLOR_FLAT_WATER;

            Handles.DrawLine(points[i].position, points[i + 1].position, 3f);
        }

        // Draw live preview of water surface outline
        var outline = WaterMeshGenerator.GeneratePreviewOutline(points, toolSettings);
        if (outline.Count >= 4)
        {
            // Draw filled preview quads
            Handles.color = new Color(0.2f, 0.6f, 0.9f, 0.15f);
            for (int i = 0; i < outline.Count - 2; i += 2)
            {
                Vector3 tl = outline[i];
                Vector3 tr = outline[i + 1];
                Vector3 bl = outline[i + 2];
                Vector3 br = outline[i + 3];
                Handles.DrawSolidRectangleWithOutline(
                    new[] { tl, tr, br, bl },
                    new Color(0.2f, 0.6f, 0.9f, 0.12f),
                    new Color(0.3f, 0.7f, 1f, 0.4f));
            }

            // Draw left and right edges
            Handles.color = new Color(0.3f, 0.7f, 1f, 0.5f);
            for (int i = 0; i < outline.Count - 2; i += 2)
            {
                Handles.DrawLine(outline[i], outline[i + 2]);     // left edge
                Handles.DrawLine(outline[i + 1], outline[i + 3]); // right edge
            }
        }
    }

    // ═══════════════════════════════════════════════
    //  ACTIONS
    // ═══════════════════════════════════════════════

    /// <summary>
    /// Raycasts upward from each spline point to detect terrain/mesh edges above.
    /// Sets waterHeight so the water surface sits just below the detected edge.
    /// </summary>
    private void AutoDetectWaterHeights()
    {
        if (splineData == null || splineData.PointCount == 0) return;

        Undo.RecordObject(splineData, "Auto-Detect Water Heights");

        const float MAX_RAYCAST_HEIGHT = 10f;
        const float SURFACE_OFFSET = 0.05f;

        foreach (WaterSplinePoint point in splineData.Points)
        {
            // Raycast upward from ground position to find overhead geometry
            Ray upRay = new Ray(point.position + Vector3.up * 0.01f, Vector3.up);
            if (Physics.Raycast(upRay, out RaycastHit upHit, MAX_RAYCAST_HEIGHT, toolSettings.hitMask))
            {
                // Water height = distance to overhead geometry minus small offset
                point.waterHeight = Mathf.Max(0.05f, upHit.distance - SURFACE_OFFSET);
            }
            else
            {
                // No overhead geometry, raycast sideways to detect channel walls
                Vector3 tangent = splineData.GetTangentAtIndex(splineData.Points.IndexOf(point));
                Vector3 binormal = WaterSplineData.ComputeBinormal(tangent);

                float detectedHeight = toolSettings.defaultWaterHeight;

                // Check left and right walls at various heights
                for (float h = 0.1f; h <= MAX_RAYCAST_HEIGHT; h += 0.1f)
                {
                    Vector3 checkPos = point.position + Vector3.up * h;
                    bool leftOpen = !Physics.Raycast(checkPos, -binormal, point.widthLeft * 2f, toolSettings.hitMask);
                    bool rightOpen = !Physics.Raycast(checkPos, binormal, point.widthRight * 2f, toolSettings.hitMask);

                    if (leftOpen || rightOpen)
                    {
                        // Water can't go higher than this -- walls end here
                        detectedHeight = Mathf.Max(0.05f, h - 0.1f);
                        break;
                    }
                    detectedHeight = h;
                }

                point.waterHeight = detectedHeight;
            }
        }

        Debug.Log($"[Water Painter] Auto-detected heights for {splineData.PointCount} points.");
        SceneView.RepaintAll();
        Repaint();
    }

    /// <summary>
    /// Sets all points to the same water height.
    /// </summary>
    private void SetAllWaterHeights(float height)
    {
        if (splineData == null || splineData.PointCount == 0) return;

        Undo.RecordObject(splineData, "Set All Water Heights");
        foreach (WaterSplinePoint point in splineData.Points)
        {
            point.waterHeight = height;
        }
        SceneView.RepaintAll();
        Repaint();
    }

    /// <summary>
    /// Sets all points to the same width values.
    /// </summary>
    private void SetAllWidths(float left, float right)
    {
        if (splineData == null || splineData.PointCount == 0) return;

        Undo.RecordObject(splineData, "Set All Water Widths");
        foreach (WaterSplinePoint point in splineData.Points)
        {
            point.widthLeft = left;
            point.widthRight = right;
        }
        SceneView.RepaintAll();
        Repaint();
    }

    /// <summary>
    /// Uses raycasting to auto-detect channel width at each point.
    /// </summary>
    private void AutoDetectWidths()
    {
        if (splineData == null || splineData.PointCount < 2) return;

        Undo.RecordObject(splineData, "Auto-Detect Water Widths");
        WaterMeshGenerator.AutoDetectWidths(splineData.Points, toolSettings);
        Debug.Log($"[Water Painter] Auto-detected widths for {splineData.PointCount} points.");
        SceneView.RepaintAll();
        Repaint();
    }

    private void EnsureWaterObject()
    {
        if (waterObject == null)
        {
            waterObject = new GameObject("WaterSpline");
            waterObject.transform.position = Vector3.zero;
            Undo.RegisterCreatedObjectUndo(waterObject, "Create Water Spline");
            splineData = waterObject.AddComponent<WaterSplineData>();
            Selection.activeGameObject = waterObject;
        }
        else if (splineData == null)
        {
            splineData = waterObject.GetComponent<WaterSplineData>();
            if (splineData == null)
                splineData = Undo.AddComponent<WaterSplineData>(waterObject);
        }
    }

    private void PlacePoint(Vector3 position, Vector3 normal)
    {
        if (splineData == null) return;

        Undo.RecordObject(splineData, "Add Water Point");

        WaterSplinePoint point = new WaterSplinePoint(
            position, normal,
            toolSettings.defaultWidthLeft,
            toolSettings.defaultWidthRight,
            toolSettings.defaultWaterHeight);

        splineData.AddPoint(point);
        Repaint();
    }

    private void InsertPointBetween(int indexA, int indexB)
    {
        if (splineData == null) return;

        WaterSplinePoint a = splineData.Points[indexA];
        WaterSplinePoint b = splineData.Points[indexB];

        WaterSplinePoint mid = new WaterSplinePoint(
            Vector3.Lerp(a.position, b.position, 0.5f),
            Vector3.Slerp(a.normal, b.normal, 0.5f),
            Mathf.Lerp(a.widthLeft, b.widthLeft, 0.5f),
            Mathf.Lerp(a.widthRight, b.widthRight, 0.5f),
            Mathf.Lerp(a.waterHeight, b.waterHeight, 0.5f));

        Undo.RecordObject(splineData, "Insert Water Point");
        splineData.InsertPoint(indexB, mid);
        selectedPointIndex = indexB;
        Repaint();
        SceneView.RepaintAll();
    }

    private void GenerateWaterMesh()
    {
        if (splineData == null || toolSettings == null) return;

        Mesh mesh = WaterMeshGenerator.Generate(splineData.Points, toolSettings);
        if (mesh == null) return;

        // Build materials array: [waterfall, flat water, foam]
        Material[] materials = BuildMaterialsArray();

        Undo.RecordObject(splineData.gameObject, "Generate Water Mesh");
        splineData.ApplyMesh(mesh, materials);

        SceneView.RepaintAll();
    }

    private void GenerateAllConnected()
    {
        if (splineData == null) return;

        // Collect all connected splines
        HashSet<WaterSplineData> visited = new();
        Queue<WaterSplineData> queue = new();
        queue.Enqueue(splineData);

        while (queue.Count > 0)
        {
            WaterSplineData current = queue.Dequeue();
            if (current == null || visited.Contains(current)) continue;
            visited.Add(current);

            if (current.upstream != null) queue.Enqueue(current.upstream);
            if (current.downstream != null) queue.Enqueue(current.downstream);
        }

        // Generate mesh for each
        Material[] materials = BuildMaterialsArray();
        foreach (WaterSplineData data in visited)
        {
            if (data.PointCount < 2) continue;

            Mesh mesh = WaterMeshGenerator.Generate(data.Points, toolSettings);
            if (mesh != null)
            {
                Undo.RecordObject(data.gameObject, "Generate Connected Water Mesh");
                data.ApplyMesh(mesh, materials);
            }
        }

        Debug.Log($"[Water Painter] Generated meshes for {visited.Count} connected splines.");
        SceneView.RepaintAll();
    }

    private Material[] BuildMaterialsArray()
    {
        Material fallback = AssetDatabase.GetBuiltinExtraResource<Material>(
            "Default-Material.mat");

        return new Material[]
        {
            toolSettings.waterfallMaterial != null ? toolSettings.waterfallMaterial : fallback,
            toolSettings.flatWaterMaterial != null ? toolSettings.flatWaterMaterial : fallback,
            toolSettings.foamMaterial != null ? toolSettings.foamMaterial : fallback
        };
    }

    private void ClearMesh()
    {
        if (splineData == null) return;

        MeshFilter mf = splineData.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Undo.RecordObject(mf, "Clear Water Mesh");
            DestroyImmediate(mf.sharedMesh);
            mf.sharedMesh = null;
        }
    }

    private void CreateSettingsAsset()
    {
        toolSettings = CreateInstance<SO_WaterToolSettings>();
        AssetDatabase.CreateAsset(toolSettings, "Assets/_Game/Tools/Water/WaterToolSettings.asset");
        AssetDatabase.SaveAssets();
        EditorUtility.FocusProjectWindow();
        Selection.activeObject = toolSettings;
        Debug.Log("[Water Painter] Created WaterToolSettings.asset in Assets/water/");
    }

    private void AutoFindMaterials()
    {
        if (toolSettings == null) return;

        // Try to find materials in the water folder
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game/Tools/Water" });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;

            string nameLower = mat.name.ToLower();
            if (nameLower.Contains("waterfall") && toolSettings.waterfallMaterial == null)
                toolSettings.waterfallMaterial = mat;
            else if (nameLower.Contains("foam") && toolSettings.foamMaterial == null)
                toolSettings.foamMaterial = mat;
            else if ((nameLower.Contains("water") || nameLower.Contains("flat") || nameLower.Contains("river"))
                     && toolSettings.flatWaterMaterial == null)
                toolSettings.flatWaterMaterial = mat;
        }

        EditorUtility.SetDirty(toolSettings);
        Debug.Log("[Water Painter] Auto-assigned materials from Assets/water/ folder.");
    }
}
#endif
