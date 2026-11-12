#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Scene-wide structural family audit. Exact, two-sided triangle geometry preserves every modelled opening.</summary>
public static class VillageCollisionAuditV7
{
    const string Folder = "Assets/_Game/Art/Hub/Collisions/V7";
    static void Ensure(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/'); Ensure(path.Substring(0, slash)); AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
    public static bool Structural(MeshFilter f)
    {
        var r = f.GetComponent<Renderer>();
        if (!f.sharedMesh || !r || !r.enabled || r.forceRenderingOff || !f.gameObject.activeInHierarchy) return false;
        string n = f.sharedMesh.name;
        if (n.Contains("LOD") && !n.Contains("LOD0")) return false;
        if (n.StartsWith("SM_Wall") || n.Contains("_WindowWall_")) return true;
        if (n == "SM_BigShingle_LOD0" || n == "SM_BigBeam_LOD0" || n == "SM_GableBig_LOD0"
            || n == "SM_Pediment_LOD0" || n == "SM_Canopy_LOD0") return true;
        if (n == "Cube")
        {
            for (var p = f.transform; p; p = p.parent)
                if (p.name == "Walls_Finish" || (p.name.StartsWith("House_") && f.name.ToLowerInvariant().Contains("roof"))) return true;
        }
        return false;
    }
    static UnityEngine.Mesh TwoSided(UnityEngine.Mesh source, Dictionary<UnityEngine.Mesh, UnityEngine.Mesh> cache)
    {
        if (cache.TryGetValue(source, out var found)) return found;
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long id);
        string path = Folder + "/" + guid + "_" + id + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (!mesh)
        {
            mesh = new UnityEngine.Mesh { name = source.name + "_SolidV7", indexFormat = source.indexFormat };
            mesh.vertices = source.vertices;
            var original = source.triangles; var triangles = new int[original.Length * 2];
            System.Array.Copy(original, triangles, original.Length);
            for (int i = 0; i < original.Length; i += 3)
            { triangles[original.Length + i] = original[i]; triangles[original.Length + i + 1] = original[i + 2]; triangles[original.Length + i + 2] = original[i + 1]; }
            mesh.triangles = triangles; mesh.bounds = source.bounds; AssetDatabase.CreateAsset(mesh, path);
        }
        cache[source] = mesh; return mesh;
    }
    public static string Build()
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Stop Play first");
        Ensure(Folder); var cache = new Dictionary<UnityEngine.Mesh, UnityEngine.Mesh>(); int added = 0, updated = 0;
        foreach (var f in Object.FindObjectsByType<MeshFilter>())
        {
            if (!Structural(f)) continue;
            var existing = f.GetComponent<Collider>();
            // Preserve authored box/compound collision. The post-build audit tests its physical coverage.
            if (existing && !(existing is MeshCollider)) continue;
            var collider = existing as MeshCollider;
            if (!collider) { collider = Undo.AddComponent<MeshCollider>(f.gameObject); added++; }
            else updated++;
            collider.sharedMesh = TwoSided(f.sharedMesh, cache); collider.convex = false; collider.isTrigger = false; collider.enabled = true;
            EditorUtility.SetDirty(collider); EditorSceneManager.MarkSceneDirty(f.gameObject.scene);
        }
        AssetDatabase.SaveAssets(); Physics.SyncTransforms();
        return "Structural meshes: added=" + added + " updated=" + updated + " unique two-sided collision assets=" + cache.Count;
    }
    public static string Check()
    {
        var log = new StringBuilder(); int objects = 0, rays = 0, missing = 0, frontL = 0, workshop = 0;
        Physics.SyncTransforms();
        foreach (var f in Object.FindObjectsByType<MeshFilter>())
        {
            if (!Structural(f)) continue;
            var colliders = f.GetComponents<Collider>(); string path = f.name;
            for (var p = f.transform.parent; p; p = p.parent) path = p.name + "/" + path;
            if (f.name == "Wall_FrontL") frontL++;
            if (path.Contains("House_23_Village_VillageWorkshop_Thatch")) workshop++;
            var v = f.sharedMesh.vertices; var triangles = f.sharedMesh.triangles;
            int tested = 0, hit = 0, step = Mathf.Max(1, triangles.Length / 3 / 12);
            for (int t = 0; t < triangles.Length / 3; t += step)
            {
                var a = f.transform.TransformPoint(v[triangles[t * 3]]); var b = f.transform.TransformPoint(v[triangles[t * 3 + 1]]);
                var c = f.transform.TransformPoint(v[triangles[t * 3 + 2]]); var normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < .0000001f) continue; normal.Normalize(); var centre = (a + b + c) / 3;
                foreach (float sign in new[] { -1f, 1f })
                {
                    tested++; bool covered = false; var ray = new Ray(centre + normal * (.12f * sign), -normal * sign);
                    foreach (var collider in colliders) if (collider.enabled && !collider.isTrigger && collider.Raycast(ray, out _, .24f)) { covered = true; break; }
                    if (covered) hit++;
                }
            }
            objects++; rays += tested;
            if (hit < tested * .95f || colliders.Length == 0) { missing++; log.AppendLine("FAIL " + path + " coverage=" + hit + "/" + tested); }
        }
        log.AppendLine("Structural targets=" + objects + " bidirectional surface rays=" + rays + " failed targets=" + missing + " Wall_FrontL=" + frontL + " House23 meshes=" + workshop);
        File.WriteAllText("Docs/Hub/Overnight/reports/V7/village_collision_full_check.txt", log.ToString());
        if (missing > 0 || frontL < 3 || workshop < 3) throw new System.Exception(log.ToString());
        return "PASS " + log;
    }
}
#endif
