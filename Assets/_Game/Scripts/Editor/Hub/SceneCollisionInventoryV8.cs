#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Read-only per-instance discovery. Candidate overlap is never a coverage proof.</summary>
public static class SceneCollisionInventoryV8
{
    const string Output = "Docs/Hub/Overnight/reports/V8";
    static string PathOf(Transform t)
    {
        string p = t.name + "[" + t.GetSiblingIndex() + "]";
        while (t.parent) { t = t.parent; p = t.name + "[" + t.GetSiblingIndex() + "]/" + p; }
        return p;
    }
    static string Csv(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
    static bool SceneObject(Component c) => c && c.gameObject.scene.IsValid() && c.gameObject.scene.isLoaded;
    static bool Related(Transform a, Transform b)
    {
        if (a == b || a.IsChildOf(b) || b.IsChildOf(a)) return true;
        // Only a nearby assembly, never an arbitrary scene-root sibling.
        for (int i = 0; i < 2 && a.parent; i++, a = a.parent)
            if (a.parent.parent && b.IsChildOf(a.parent)) return true;
        return false;
    }
    public static string RepairMissingStaticRocks()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first");
        var colliders = Resources.FindObjectsOfTypeAll<Collider>().Where(SceneObject).ToArray();
        var report = new StringBuilder("Narrow static SM_Env_Rock_ family repair; existing candidate proxies left unchanged.\n");
        int added = 0, probes = 0, failed = 0, skipped = 0;
        foreach (var f in Resources.FindObjectsOfTypeAll<MeshFilter>().Where(SceneObject))
        {
            var mesh = f.sharedMesh; var r = f.GetComponent<Renderer>();
            if (!mesh || !mesh.name.StartsWith("SM_Env_Rock_", StringComparison.Ordinal) || !r || !r.enabled || !f.gameObject.activeInHierarchy) continue;
            var lod = f.GetComponentInParent<LODGroup>();
            // Inspected rock prefabs have a one-renderer LODGroup. Complex/multi-LOD assemblies stay for review.
            bool simpleLod = !lod || (lod.GetLODs().Length == 1 && lod.GetLODs()[0].renderers.Length == 1 && lod.GetLODs()[0].renderers[0] == r);
            if (f.GetComponentInParent<Rigidbody>() || f.GetComponentInParent<Animator>() || !simpleLod ||
                colliders.Any(c => !c.isTrigger && Related(f.transform, c.transform) && (c.transform == f.transform || c.bounds.Intersects(r.bounds))))
            { skipped++; continue; }
            var mc = Undo.AddComponent<MeshCollider>(f.gameObject); mc.sharedMesh = mesh; mc.convex = false;
            EditorUtility.SetDirty(f.gameObject); added++;
            // Targeted Collider.Raycast isolates this rock from unrelated ground/other rocks.
            var v = mesh.vertices; var tri = mesh.triangles; int localFail = 0, localProbes = 0;
            for (int i = 0; i < tri.Length; i += Math.Max(1, tri.Length / 144) * 3)
            {
                if (i + 2 >= tri.Length) break;
                var a = f.transform.TransformPoint(v[tri[i]]); var b = f.transform.TransformPoint(v[tri[i+1]]); var c = f.transform.TransformPoint(v[tri[i+2]]);
                var normal = Vector3.Cross(b-a,c-a); if (normal.sqrMagnitude < 0.00000001f) continue;
                normal.Normalize(); var centre = (a+b+c)/3f;
                bool hit = mc.Raycast(new Ray(centre+normal*.15f,-normal),out var h,.18f) || mc.Raycast(new Ray(centre-normal*.15f,normal),out h,.18f);
                probes++; localProbes++; if (!hit) { failed++; localFail++; }
            }
            report.AppendLine(PathOf(f.transform) + " | " + mesh.name + " | surface probes=" + localProbes + " misses=" + localFail);
        }
        if (added > 0) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        report.AppendLine("added="+added+" skipped existing/proxy/dynamic/LOD="+skipped+" exact-target surface probes="+probes+" failed="+failed);
        report.AppendLine("No blanket scene repair. Existing proxies not certified. Closed-rock surface probes test either face orientation, not roof underside or actual player traversal. Save only after reviewing failures.");
        Directory.CreateDirectory(Output); File.WriteAllText(Output+"/static_rock_repair.txt",report.ToString());
        return report.ToString();
    }
    public static string Scan()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before inventory");
        var renderers = Resources.FindObjectsOfTypeAll<Renderer>().Where(SceneObject).OrderBy(r => PathOf(r.transform)).ToArray();
        var colliders = Resources.FindObjectsOfTypeAll<Collider>().Where(SceneObject).ToArray();
        var rows = new StringBuilder("scene,path,global_id,renderer,mesh,active,enabled,layer,lod_group,classification,candidate_count,candidate_paths,review\n");
        var counts = new SortedDictionary<string, int>();
        var referenced = new HashSet<Collider>();
        foreach (var r in renderers)
        {
            var filter = r.GetComponent<MeshFilter>();
            var mesh = filter ? filter.sharedMesh : (r is SkinnedMeshRenderer skin ? skin.sharedMesh : null);
            string n = (r.name + " " + (mesh ? mesh.name : "")).ToLowerInvariant();
            var nearby = colliders.Where(c => !c.isTrigger && Related(r.transform, c.transform) &&
                (c.transform == r.transform || c.bounds.Intersects(r.bounds))).ToArray();
            foreach (var c in nearby) referenced.Add(c);
            string classification;
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) classification = "EFFECT_RENDERER";
            else if (r is SkinnedMeshRenderer) classification = "ANIMATED_REVIEW";
            else if (n.Contains("water") || n.Contains("foam") || n.Contains("rune") || n.Contains("glow")) classification = "DECORATIVE_OR_WATER_REVIEW";
            else if (n.Contains("tree") || n.Contains("palm") || n.Contains("bush") || n.Contains("leaf") || n.Contains("grass")) classification = "FOLIAGE_TRUNK_REVIEW";
            else if (n.Contains("rock") || n.Contains("cliff") || n.Contains("wall") || n.Contains("roof") || n.Contains("floor") || n.Contains("bridge") || n.Contains("stair") || n.Contains("stone")) classification = nearby.Length == 0 ? "SOLID_NO_CANDIDATE" : "SOLID_COVERAGE_UNVERIFIED";
            else classification = nearby.Length == 0 ? "UNKNOWN_NO_CANDIDATE" : "UNKNOWN_COVERAGE_UNVERIFIED";
            if (!counts.ContainsKey(classification)) counts[classification] = 0;
            counts[classification]++;
            var lod = r.GetComponentInParent<LODGroup>();
            string candidates = string.Join(" | ", nearby.Select(c => PathOf(c.transform) + ":" + c.GetType().Name + ":enabled=" + c.enabled + ":active=" + c.gameObject.activeInHierarchy));
            string review = "No geometry coverage proof; inactive objects and LOD alternatives retained; name classification provisional";
            rows.AppendLine(string.Join(",", new[] { r.gameObject.scene.path, PathOf(r.transform), GlobalObjectId.GetGlobalObjectIdSlow(r).ToString(), r.GetType().Name, mesh ? mesh.name : "", r.gameObject.activeInHierarchy.ToString(), r.enabled.ToString(), LayerMask.LayerToName(r.gameObject.layer), lod ? PathOf(lod.transform) : "", classification, nearby.Length.ToString(), candidates, review }.Select(Csv)));
        }
        Directory.CreateDirectory(Output);
        File.WriteAllText(Output + "/scene_collision_renderers.csv", rows.ToString());
        var cr = new StringBuilder("scene,path,type,enabled,active,trigger,referenced_as_candidate\n");
        foreach (var c in colliders.OrderBy(c => PathOf(c.transform)))
            cr.AppendLine(string.Join(",", new[] { c.gameObject.scene.path, PathOf(c.transform), c.GetType().Name, c.enabled.ToString(), c.gameObject.activeInHierarchy.ToString(), c.isTrigger.ToString(), referenced.Contains(c).ToString() }.Select(Csv)));
        File.WriteAllText(Output + "/scene_collision_colliders.csv", cr.ToString());
        string report = "V8 collision DISCOVERY ONLY, " + DateTime.Now.ToString("s") + "\nLoaded scenes only; includes inactive renderers/colliders. Runtime-generated dungeons excluded. No scene changes.\n" + renderers.Length + " renderers; " + colliders.Length + " colliders\n" + string.Join("\n", counts.Select(p => p.Key + ": " + p.Value)) + "\n\nBounds/assembly candidates are NOT verified collision coverage. Disabled collider bounds may be empty. Parent/sibling proxies outside two local ancestor levels require review. All name-based water/foliage/decorative classes remain provisional, not approved exemptions. Collider-only objects are retained in the second manifest. Terrain requires separate surface traversal verification. Next: classify solid families, test actual surface rays/top/underside, repair only confirmed gaps; preserve intentional door/window openings and LOD proxies.\n";
        File.WriteAllText(Output + "/scene_collision_discovery.txt", report);
        return report;
    }
}
#endif
