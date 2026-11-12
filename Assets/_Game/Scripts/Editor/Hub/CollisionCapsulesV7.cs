#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Translates exact geometry/capsules into empty space, avoiding unrelated facade obstructions.</summary>
public static class CollisionCapsulesV7
{
    static readonly Vector3 Offset = new Vector3(5000, 5000, 5000);
    static readonly List<GameObject> Temporary = new List<GameObject>();
    static MeshCollider Clone(MeshFilter source, Scene scene, List<UnityEngine.Mesh> meshes)
    {
        var actual = source.GetComponent<MeshCollider>();
        var mesh = Object.Instantiate(actual && actual.sharedMesh ? actual.sharedMesh : source.sharedMesh); var v = mesh.vertices;
        for (int i = 0; i < v.Length; i++) v[i] = source.transform.TransformPoint(v[i]);
        mesh.vertices = v; mesh.RecalculateBounds(); meshes.Add(mesh);
        var g = new GameObject("V7 isolated geometry") { hideFlags = HideFlags.HideAndDontSave };
        SceneManager.MoveGameObjectToScene(g, scene); g.transform.position = Offset; Temporary.Add(g);
        var collider = g.AddComponent<MeshCollider>(); collider.sharedMesh = mesh; return collider;
    }
    static CharacterController Actor(Scene scene, Vector3 position)
    {
        var g = new GameObject("V7 isolated player capsule") { hideFlags = HideFlags.HideAndDontSave };
        SceneManager.MoveGameObjectToScene(g, scene); Temporary.Add(g);
        g.transform.position = position;
        var capsule = g.AddComponent<CharacterController>(); capsule.height = 1.8f; capsule.radius = .3f; capsule.center = Vector3.up * .9f;
        Physics.SyncTransforms(); return capsule;
    }
    public static string Check()
    {
        var temple = TempleAwakeningP6Build.Controller; float t = temple.T, idle = temple.IdleSeconds;
        var previous = SceneManager.GetActiveScene();
        var scene = previous; Temporary.Clear();
        var meshes = new List<UnityEngine.Mesh>(); var log = new StringBuilder(); int frames = 0, roofs = 0;
        try
        {
            temple.SetState(1, 0);
            foreach (var renderer in temple.portal.frameStone)
            {
                var filter = renderer.GetComponent<MeshFilter>(); var clone = Clone(filter, scene, meshes);
                var v = clone.sharedMesh.vertices; var indices = clone.sharedMesh.triangles; var groups = new HashSet<int>();
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var a = v[indices[i]]; var b = v[indices[i + 1]]; var c = v[indices[i + 2]];
                    var normal = Vector3.Cross(b - a, c - a).normalized;
                    if (Vector3.Dot(normal, temple.portal.transform.forward) > -.9f) continue;
                    var point = (a + b + c) / 3; var local = filter.transform.InverseTransformPoint(point);
                    int group = local.y > filter.sharedMesh.bounds.center.y + filter.sharedMesh.bounds.extents.y * .65f ? 2 : local.x < 0 ? 0 : 1;
                    if (groups.Contains(group)) continue;
                    var actor = Actor(scene, point + Offset + normal * 1.4f - Vector3.up * .9f);
                    for (int step = 0; step < 50; step++) actor.Move(-normal * .04f);
                    float separation = Vector3.Dot(actor.transform.position - Offset + Vector3.up * .9f - point, normal);
                    Object.DestroyImmediate(actor.gameObject);
                    if (separation < .18f || separation > .6f) throw new System.Exception("FAIL frame capsule group " + group + ": " + separation);
                    log.AppendLine("PASS frame capsule group " + group + ": " + separation + "m outside stone"); frames++; groups.Add(group);
                }
                Object.DestroyImmediate(clone.gameObject);
            }
            if (frames < 3) throw new System.Exception("Both columns and header must be checked");
            foreach (var filter in GameObject.Find("VALLEY_Reclaimed/Buildings").GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh) continue;
                bool roof = filter.sharedMesh.name == "SM_BigShingle_LOD0" || filter.sharedMesh.name == "SM_Canopy_LOD0";
                if (filter.name.Contains("BigBeam")) for (var p = filter.transform.parent; p; p = p.parent) if (p.name == "ShingleRoof") roof = true;
                if (!roof) continue;
                var clone = Clone(filter, scene, meshes); Physics.SyncTransforms(); var bounds = clone.bounds;
                var ray = new Ray(new Vector3(bounds.center.x, bounds.max.y + 3, bounds.center.z), Vector3.down);
                if (!clone.Raycast(ray, out var hit, 20)) throw new System.Exception("FAIL roof down-ray " + filter.name);
                var actor = Actor(scene, hit.point + Vector3.up * .45f);
                for (int step = 0; step < 25; step++) actor.Move(Vector3.down * .035f);
                ray.origin = new Vector3(actor.transform.position.x, bounds.max.y + 3, actor.transform.position.z);
                bool landed = clone.Raycast(ray, out var floor, 20) && actor.transform.position.y >= floor.point.y - .08f && actor.transform.position.y <= floor.point.y + .25f;
                Object.DestroyImmediate(actor.gameObject);
                if (!landed) throw new System.Exception("FAIL roof capsule landing " + filter.name);
                actor=Actor(scene,hit.point-Vector3.up*3.1f);bool ceilingHit=false;
                for(int step=0;step<110;step++)if((actor.Move(Vector3.up*.03f)&CollisionFlags.Above)!=0){ceilingHit=true;break;}
                Object.DestroyImmediate(actor.gameObject);Object.DestroyImmediate(clone.gameObject);
                if(!ceilingHit)throw new System.Exception("FAIL jump capsule passed roof underside "+filter.name);
                roofs++;
            }
            log.AppendLine("PASS exact meshes translated into empty space: portal capsule approaches=" + frames + "; roof capsule landings=" + roofs + "; upward jump capsule ceiling contacts="+roofs+". Full-scene owner traversal is separate.");
            File.WriteAllText("Docs/Hub/Overnight/reports/V7/capsule_collision_check.txt", log.ToString()); return log.ToString();
        }
        finally
        {
            temple.SetState(t, idle);
            foreach (var g in Temporary) if (g) Object.DestroyImmediate(g); Temporary.Clear();
            foreach (var mesh in meshes) Object.DestroyImmediate(mesh); Physics.SyncTransforms();
        }
    }
}
#endif
