using UnityEngine;
using UnityEditor;

/// <summary>
/// Helper to quickly test the Visual Style Manager fixes.
/// Creates test objects with materials on children to verify fix #1.
/// </summary>
public static class VisualStyleTester
{
    [MenuItem("Tools/Reliquary/Debug/Create Test Scene for Style Manager")]
    private static void CreateTestScene()
    {
        // Create parent object
        GameObject parent = new GameObject("TestStyleObject");

        // Case 1: Material on parent
        GameObject parentCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        parentCube.name = "ParentCube";
        parentCube.transform.SetParent(parent.transform);
        parentCube.transform.localPosition = new Vector3(-3, 0, 0);
        Material parentMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        parentMat.name = "ParentMaterial";
        parentMat.SetColor("_BaseColor", Color.red);
        parentCube.GetComponent<Renderer>().sharedMaterial = parentMat;

        // Case 2: Material on nested child (depth 2)
        GameObject middleParent = new GameObject("MiddleParent");
        middleParent.transform.SetParent(parent.transform);
        middleParent.transform.localPosition = Vector3.zero;

        GameObject childCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        childCube.name = "ChildCube";
        childCube.transform.SetParent(middleParent.transform);
        childCube.transform.localPosition = Vector3.zero;
        Material childMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        childMat.name = "ChildMaterial";
        childMat.SetColor("_BaseColor", Color.green);
        childCube.GetComponent<Renderer>().sharedMaterial = childMat;

        // Case 3: Material on deeply nested child (depth 3)
        GameObject deepChild = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        deepChild.name = "DeepChild";
        deepChild.transform.SetParent(childCube.transform);
        deepChild.transform.localPosition = new Vector3(0, 1.5f, 0);
        Material deepMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        deepMat.name = "DeepMaterial";
        deepMat.SetColor("_BaseColor", Color.blue);
        deepChild.GetComponent<Renderer>().sharedMaterial = deepMat;

        // Case 4: Custom animated shader (should be skipped)
        Shader waterShader = Shader.Find("Custom/URP/rinning_water");
        if (waterShader != null)
        {
            GameObject waterPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterPlane.name = "WaterPlane_ShouldSkip";
            waterPlane.transform.SetParent(parent.transform);
            waterPlane.transform.localPosition = new Vector3(3, -0.5f, 0);
            Material waterMat = new Material(waterShader);
            waterMat.name = "WaterMaterial_Animated";
            waterPlane.GetComponent<Renderer>().sharedMaterial = waterMat;
        }

        Selection.activeGameObject = parent;
        Debug.Log("[StyleTester] Created test objects. Select 'TestStyleObject' and apply style.");
        Debug.Log("Expected results:");
        Debug.Log("  ? ParentMaterial should be converted");
        Debug.Log("  ? ChildMaterial should be converted (FIX #1 test)");
        Debug.Log("  ? DeepMaterial should be converted (FIX #1 test)");
        Debug.Log("  ? WaterMaterial_Animated should be SKIPPED (FIX #2 test)");
    }

    [MenuItem("Tools/Reliquary/Debug/Clear Test Objects")]
    private static void ClearTestObjects()
    {
        GameObject testObj = GameObject.Find("TestStyleObject");
        if (testObj != null)
        {
            Object.DestroyImmediate(testObj);
            Debug.Log("[StyleTester] Cleared test objects.");
        }
        else
        {
            Debug.Log("[StyleTester] No test objects found.");
        }
    }
}
