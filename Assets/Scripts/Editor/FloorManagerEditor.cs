using UnityEngine;
using UnityEditor;

/// <summary>
/// Custom inspector for FloorManager with Generate and Clear buttons.
/// </summary>
[CustomEditor(typeof(FloorManager))]
public class FloorManagerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        FloorManager manager = (FloorManager)target;

        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("Floor Generation", EditorStyles.boldLabel);

        if (manager.HasGeneratedFloor)
        {
            EditorGUILayout.HelpBox(
                $"Floor active: {manager.CurrentGraph.Nodes.Count} rooms, " +
                $"{manager.CurrentGraph.Edges.Count} connections.",
                MessageType.Info);
        }
        else
        {
            EditorGUILayout.HelpBox("No floor generated.", MessageType.None);
        }

        EditorGUILayout.BeginHorizontal();

        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("Generate Floor", GUILayout.Height(32)))
        {
            manager.GenerateFloor();
            EditorUtility.SetDirty(manager);
            SceneView.RepaintAll();
        }

        GUI.backgroundColor = new Color(1f, 0.5f, 0.4f);
        EditorGUI.BeginDisabledGroup(!manager.HasGeneratedFloor);
        if (GUILayout.Button("Clear Floor", GUILayout.Height(32)))
        {
            manager.ClearFloor();
            EditorUtility.SetDirty(manager);
            SceneView.RepaintAll();
        }
        EditorGUI.EndDisabledGroup();

        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);

        GUI.backgroundColor = new Color(0.6f, 0.7f, 1f);
        if (GUILayout.Button("Regenerate (New Seed)", GUILayout.Height(24)))
        {
            manager.ClearFloor();
            manager.GenerateFloor();
            EditorUtility.SetDirty(manager);
            SceneView.RepaintAll();
        }
        GUI.backgroundColor = Color.white;
    }
}
