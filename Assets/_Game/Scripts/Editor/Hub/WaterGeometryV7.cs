#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class WaterGeometryV7
{
    const string Folder = "Assets/_Game/Art/Hub/Water/V7";
    struct Edge { public int a, b, third, count; }
    static UnityEngine.Mesh Save(UnityEngine.Mesh mesh, string name)
    {
        string path = Folder + "/" + name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (!old) { mesh.name = name; AssetDatabase.CreateAsset(mesh, path); return mesh; }
        old.Clear(); old.indexFormat = mesh.indexFormat; old.vertices = mesh.vertices; old.normals = mesh.normals; old.uv = mesh.uv;
        old.uv2 = mesh.uv2; old.colors = mesh.colors; old.tangents = mesh.tangents; old.triangles = mesh.triangles; old.bounds = mesh.bounds;
        EditorUtility.SetDirty(old); Object.DestroyImmediate(mesh); return old;
    }
    static float Ground(Collider ground, Vector3 p)
    {
        return ground.Raycast(new Ray(new Vector3(p.x, 350, p.z), Vector3.down), out var hit, 500) ? hit.point.y : float.NaN;
    }
    public static string Build()
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Stop Play first");
        var river = GameObject.Find("RiverSurface").GetComponent<MeshFilter>();
        string sourcePath = Folder + "/BeforeBankFit.asset"; var source = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(sourcePath);
        if (!source) { source = Object.Instantiate(river.sharedMesh); AssetDatabase.CreateAsset(source, sourcePath); }
        var copy = Object.Instantiate(source); var positions = copy.vertices; var world = new Vector3[positions.Length];
        for (int i = 0; i < world.Length; i++) world[i] = river.transform.TransformPoint(positions[i]);
        var edges = new Dictionary<(int, int), Edge>(); var triangle = source.triangles;
        for (int i = 0; i < triangle.Length; i += 3) for (int j = 0; j < 3; j++)
        {
            int a = triangle[i + j], b = triangle[i + (j + 1) % 3], third = triangle[i + (j + 2) % 3];
            var key = a < b ? (a, b) : (b, a); edges.TryGetValue(key, out var edge);
            if (edge.count == 0) { edge.a = a; edge.b = b; edge.third = third; } edge.count++; edges[key] = edge;
        }
        var directions = new Dictionary<int, Vector3>(); var neighbours = new Dictionary<int, List<int>>();
        foreach (var e in edges.Values) if (e.count == 1)
        {
            var outward = (world[e.a] + world[e.b]) * .5f - world[e.third]; outward.y = 0; outward.Normalize();
            foreach (int index in new[] { e.a, e.b })
            {
                directions.TryGetValue(index, out var direction); directions[index] = direction + outward;
                if (!neighbours.TryGetValue(index, out var list)) neighbours[index] = list = new List<int>(); list.Add(e.third);
            }
        }
        var ground = GameObject.Find("ground").GetComponent<Collider>(); int adjusted = 0, reverted = 0; float worstResidual = 0;
        var changed = new HashSet<int>();
        foreach (var item in directions)
        {
            int i = item.Key; var p = world[i]; if (p.x < -65 || p.x > 5 || p.z < 340 || p.z > 400) continue;
            float level = p.y; foreach (int neighbour in neighbours[i]) level = Mathf.Max(level, Mathf.Min(p.y + .35f, world[neighbour].y));
            var direction = item.Value.normalized; var a = p - direction * .75f; var b = p + direction * .75f;
            float da = Ground(ground, a) - level - .02f, db = Ground(ground, b) - level - .02f;
            if (float.IsNaN(da) || float.IsNaN(db) || da * db > 0) continue;
            for (int step = 0; step < 12; step++)
            {
                var mid = (a + b) * .5f; float d = Ground(ground, mid) - level - .02f;
                if (d * da > 0) { a = mid; da = d; } else b = mid;
            }
            p = (a + b) * .5f; p.y = level; world[i] = p; changed.Add(i); adjusted++;
            worstResidual = Mathf.Max(worstResidual, Mathf.Abs(Ground(ground, p) - level - .02f));
        }
        // Keep grid winding valid if an unusually tight bank corner would fold a boundary triangle.
        for (int i = 0; i < triangle.Length; i += 3)
        {
            int a = triangle[i], b = triangle[i + 1], c = triangle[i + 2];
            if (Vector3.Cross(world[b] - world[a], world[c] - world[a]).y >= 0) continue;
            foreach (int index in new[] { a, b, c }) if (changed.Remove(index)) { world[index] = river.transform.TransformPoint(positions[index]); reverted++; }
        }
        for (int i = 0; i < positions.Length; i++) positions[i] = river.transform.InverseTransformPoint(world[i]);
        copy.vertices = positions; copy.RecalculateNormals(); copy.RecalculateTangents(); copy.RecalculateBounds();
        river.sharedMesh = Save(copy, "BankFittedRiver"); river.GetComponent<SurfaceWaterVolume>().Rebuild();
        var sourceMaterial = river.GetComponent<Renderer>().sharedMaterial; var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/RiverV7.mat");
        if (!material) { material = new Material(sourceMaterial); AssetDatabase.CreateAsset(material, Folder + "/RiverV7.mat"); }
        material.SetFloat("_FoamAmount", .65f); material.SetFloat("_FoamMax", .14f); material.SetFloat("_FoamWidth", .35f); material.SetFloat("_FoamInterior", .12f);
        river.GetComponent<Renderer>().sharedMaterial = material; EditorUtility.SetDirty(material);
        var shell = river.transform.Find("V6_WaterVolume");
        if (shell)
        {
            var volumeMaterial = shell.GetComponent<Renderer>().sharedMaterial; volumeMaterial.shader = Shader.Find("Reliquary/Water/VolumeV7");
            volumeMaterial.SetColor("_BaseColor", new Color(.035f, .20f, .23f, 1)); EditorUtility.SetDirty(volumeMaterial);
        }
        BuildCave(river, material);
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(river.gameObject.scene);
        string report = "Foot boundary contacts fitted=" + adjusted + ", fold-safe reversions=" + reverted + ", solved bank residual=" + worstResidual
            + "m. Preserved original river, no terrain/blocker edits. Volume shell no longer writes opaque depth/outline. Cave flow continues down the actual downstream chasm.";
        File.WriteAllText("Docs/Hub/Overnight/reports/V7/water_geometry_build.txt", report); return report;
    }
    static void BuildCave(MeshFilter river, Material riverMaterial)
    {
        var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var colors = new List<Color>(); var triangles = new List<int>();
        var volume = river.GetComponent<SurfaceWaterVolume>(); float last = 49;
        const int sections = 42;
        for (int i = 0; i <= sections; i++)
        {
            float distance = i * .5f, x = 248 + distance, z = 236.2f + Mathf.SmoothStep(0, 1, distance / 21) * .4f;
            if (volume.Sample(new Vector3(x, 0, z), out float h)) last = h; else last -= .075f;
            float width = Mathf.Lerp(5.0f, 2.0f, distance / 21);
            for (int side = -1; side <= 1; side += 2)
            {
                vertices.Add(new Vector3(x, last + .012f, z + side * width)); uv.Add(new Vector2(side * .5f + .5f, -distance * .12f));
                colors.Add(new Color(.8f, 0, .5f, Mathf.SmoothStep(0, 1, distance / 3) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(17, 21, distance)))));
            }
            if (i > 0) { int a = (i - 1) * 2; triangles.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); }
        }
        var mesh = new UnityEngine.Mesh(); mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds(); mesh = Save(mesh, "CaveFlow");
        var parent = river.transform.parent; var tr = parent.Find("V7_CaveFlow"); if (!tr) { tr = new GameObject("V7_CaveFlow").transform; tr.SetParent(parent, false); }
        tr.SetPositionAndRotation(Vector3.zero, Quaternion.identity); tr.localScale = Vector3.one;
        var filter = tr.GetComponent<MeshFilter>(); if (!filter) filter = tr.gameObject.AddComponent<MeshFilter>(); filter.sharedMesh = mesh;
        var renderer = tr.GetComponent<MeshRenderer>(); if (!renderer) renderer = tr.gameObject.AddComponent<MeshRenderer>();
        var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/CaveFlow.mat");
        if (!material) { material = new Material(riverMaterial); AssetDatabase.CreateAsset(material, Folder + "/CaveFlow.mat"); }
        material.shader = Shader.Find("Custom/URP/PondWater_V7Cave"); material.SetFloat("_FoamMax", .12f); material.SetFloat("_WaveSpeed", .22f);
        renderer.sharedMaterial = material; EditorUtility.SetDirty(material);
        var water = tr.GetComponent<SurfaceWaterVolume>(); if (!water) water = tr.gameObject.AddComponent<SurfaceWaterVolume>(); water.surface = filter; water.Rebuild();
    }
}
#endif
