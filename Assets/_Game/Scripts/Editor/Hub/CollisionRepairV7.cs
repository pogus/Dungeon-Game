#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Targeted scene-instance repairs. Does not touch imported models or replace buildings with solid boxes.</summary>
public static class CollisionRepairV7
{
    static MeshCollider AddExact(MeshFilter filter)
    {
        var collider = filter.GetComponent<MeshCollider>();
        if (!collider) collider = Undo.AddComponent<MeshCollider>(filter.gameObject);
        collider.sharedMesh = filter.sharedMesh; collider.convex = false; collider.isTrigger = false;
        EditorUtility.SetDirty(collider); EditorSceneManager.MarkSceneDirty(filter.gameObject.scene);
        return collider;
    }
    static bool IsStructuralShingleRoof(MeshFilter filter)
    {
        if (!filter.name.EndsWith("LOD0") || (!filter.name.Contains("BigShingle") && !filter.name.Contains("BigBeam"))) return false;
        for (var p = filter.transform.parent; p; p = p.parent) if (p.name == "ShingleRoof") return true;
        return false;
    }
    public static string BuildRoofsAndPortal()
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Stop Play first");
        int roofCount = 0, portalCount = 0;
        var buildings = GameObject.Find("VALLEY_Reclaimed/Buildings");
        foreach (var filter in buildings.GetComponentsInChildren<MeshFilter>(true))
            if (IsStructuralShingleRoof(filter) && !filter.GetComponent<Collider>()) { AddExact(filter); roofCount++; }
        var portal = TempleAwakeningP6Build.Controller.portal;
        foreach (var renderer in portal.frameStone)
        {
            var filter = renderer.GetComponent<MeshFilter>();
            if (filter && filter.sharedMesh && !filter.GetComponent<Collider>()) { AddExact(filter); portalCount++; }
        }
        // PortalFX already disables its Visuals parent while dormant; new colliders follow that same hierarchy and rise.
        Physics.SyncTransforms();
        return "Added structural shingle-roof colliders=" + roofCount + "; portal stone colliders=" + portalCount;
    }
    static int Probe(MeshFilter filter, MeshCollider collider)
    {
        var vertices = filter.sharedMesh.vertices; var triangles = filter.sharedMesh.triangles;
        int count = 0, hits = 0, step = Mathf.Max(1, triangles.Length / 3 / 48);
        for (int t = 0; t < triangles.Length / 3; t += step)
        {
            var a = filter.transform.TransformPoint(vertices[triangles[t * 3]]);
            var b = filter.transform.TransformPoint(vertices[triangles[t * 3 + 1]]);
            var c = filter.transform.TransformPoint(vertices[triangles[t * 3 + 2]]);
            var normal = Vector3.Cross(b - a, c - a); if (normal.sqrMagnitude < .0000001f) continue;
            normal.Normalize(); var centre = (a + b + c) / 3; count++;
            if (collider.Raycast(new Ray(centre + normal * .08f, -normal), out _, .16f)
                || collider.Raycast(new Ray(centre - normal * .08f, normal), out _, .16f)) hits++;
        }
        if (count == 0 || hits < count * .95f) throw new System.Exception("FAIL physical mesh-surface coverage " + filter.name + " " + hits + "/" + count);
        return count;
    }
    public static string CheckRoofsAndPortal()
    {
        var c = TempleAwakeningP6Build.Controller; float oldT = c.T, oldIdle = c.IdleSeconds;
        var log = new StringBuilder(); int roofs = 0, samples = 0, frameSamples = 0;
        try
        {
            c.SetState(1, 0); Physics.SyncTransforms();
            foreach (var filter in GameObject.Find("VALLEY_Reclaimed/Buildings").GetComponentsInChildren<MeshFilter>(true))
            {
                if (!IsStructuralShingleRoof(filter) || !filter.gameObject.activeInHierarchy) continue;
                var collider = filter.GetComponent<MeshCollider>();
                if (!collider || !collider.enabled) throw new System.Exception("FAIL roof still missing collision " + filter.name);
                samples += Probe(filter, collider); roofs++;
            }
            if (roofs < 3) throw new System.Exception("Named storehouse roof was not covered");
            foreach (var renderer in c.portal.frameStone)
            {
                var filter = renderer.GetComponent<MeshFilter>(); var collider = renderer.GetComponent<MeshCollider>();
                if (!collider || !collider.gameObject.activeInHierarchy) throw new System.Exception("FAIL awake portal frame not solid");
                frameSamples += Probe(filter, collider);
            }
            c.SetState(0, 0); Physics.SyncTransforms();
            foreach (var r in c.portal.frameStone) if (r.GetComponent<MeshCollider>().gameObject.activeInHierarchy)
                throw new System.Exception("FAIL dormant portal has invisible frame collision");
            log.AppendLine("PASS " + roofs + " structural roof meshes / " + samples + " surface rays; portal stone / " + frameSamples + " surface rays; frame collision inactive with dormant Visuals.");
            log.AppendLine("Exact mesh holes preserved; physical owner capsule/roof traversal and other roof styles remain separate checks.");
            File.WriteAllText("Docs/Hub/Overnight/reports/V7/roof_portal_collision_check.txt", log.ToString());
            return log.ToString();
        }
        finally { c.SetState(oldT, oldIdle); Physics.SyncTransforms(); }
    }
    public static string BuildRocks()
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Stop Play before repairing scene colliders");
        int added = 0;
        foreach (var filter in Object.FindObjectsByType<MeshFilter>())
        {
            if (!filter.name.StartsWith("SM_Env_Rock_Cliff_01") || !filter.sharedMesh) continue;
            if (filter.GetComponent<Collider>()) continue;
            var collider = Undo.AddComponent<MeshCollider>(filter.gameObject);
            collider.sharedMesh = filter.sharedMesh; collider.convex = false; collider.isTrigger = false;
            EditorUtility.SetDirty(collider); EditorSceneManager.MarkSceneDirty(filter.gameObject.scene); added++;
        }
        Physics.SyncTransforms();
        return "Added exact mesh colliders to " + added + " existing cliff-rock scene instances; imported assets unchanged.";
    }
    public static string CheckRocks()
    {
        var report = new StringBuilder(); int rocks = 0, checkedPoints = 0;
        Physics.SyncTransforms();
        foreach (var filter in Object.FindObjectsByType<MeshFilter>())
        {
            if (!filter.name.StartsWith("SM_Env_Rock_Cliff_01") || !filter.sharedMesh) continue;
            var collider = filter.GetComponent<MeshCollider>();
            if (!collider || !collider.enabled || collider.isTrigger || collider.sharedMesh != filter.sharedMesh)
                throw new System.Exception("FAIL cliff collision missing/mismatched: " + filter.name);
            var vertices = filter.sharedMesh.vertices; var triangles = filter.sharedMesh.triangles;
            int hitCount = 0, total = 0;
            int step = Mathf.Max(1, triangles.Length / 3 / 48);
            for (int t = 0; t < triangles.Length / 3; t += step)
            {
                var a = filter.transform.TransformPoint(vertices[triangles[t * 3]]);
                var b = filter.transform.TransformPoint(vertices[triangles[t * 3 + 1]]);
                var c = filter.transform.TransformPoint(vertices[triangles[t * 3 + 2]]);
                var normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < .0000001f) continue;
                normal.Normalize(); var centre = (a + b + c) / 3; total++;
                bool hit = collider.Raycast(new Ray(centre + normal * .08f, -normal), out var front, .16f)
                    || collider.Raycast(new Ray(centre - normal * .08f, normal), out var back, .16f);
                if (hit) hitCount++;
            }
            report.AppendLine(filter.transform.parent.name + ": physical surface rays " + hitCount + "/" + total);
            if (hitCount < total * .95f) throw new System.Exception("FAIL rock surface probe mismatch: " + report);
            rocks++; checkedPoints += total;
        }
        if (rocks != 7) throw new System.Exception("Expected seven reported scene instances, found " + rocks);
        report.AppendLine("PASS " + rocks + " cliff rocks; " + checkedPoints + " physical mesh-surface samples. Roofs and portal frame are separate pending repairs.");
        File.WriteAllText("Docs/Hub/Overnight/reports/V7/rock_collision_check.txt", report.ToString());
        return report.ToString();
    }
}
#endif
