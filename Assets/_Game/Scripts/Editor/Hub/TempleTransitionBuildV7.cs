#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class TempleTransitionBuildV7
{
    const string Folder = "Assets/_Game/Art/Hub/Temple/V7";
    static UnityEngine.Mesh Save(UnityEngine.Mesh mesh, string name)
    {
        var path = Folder + "/" + name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (!old) { mesh.name = name; AssetDatabase.CreateAsset(mesh, path); return mesh; }
        old.Clear(); old.vertices = mesh.vertices; old.normals = mesh.normals; old.uv = mesh.uv;
        old.subMeshCount = mesh.subMeshCount; for (int s = 0; s < mesh.subMeshCount; s++) old.SetTriangles(mesh.GetTriangles(s), s);
        old.bounds = mesh.bounds; EditorUtility.SetDirty(old); Object.DestroyImmediate(mesh); return old;
    }
    static Transform Stone(string name, Transform parent, UnityEngine.Mesh mesh, Material material)
    {
        var tr = parent.Find(name); if (!tr) { tr = new GameObject(name).transform; tr.SetParent(parent, false); }
        var f = tr.GetComponent<MeshFilter>(); if (!f) f = tr.gameObject.AddComponent<MeshFilter>(); f.sharedMesh = mesh;
        var r = tr.GetComponent<MeshRenderer>(); if (!r) r = tr.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = material;
        var c = tr.GetComponent<MeshCollider>(); if (!c) c = tr.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = mesh;
        return tr;
    }
    public static string Build()
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Stop Play first");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/Temple", "V7");
        var c = TempleAwakeningP6Build.Controller; var frame = c.portal.transform; c.SetState(1, 0);
        float outer = 0; foreach (var r in c.portal.frameStone) foreach (var v in r.GetComponent<MeshFilter>().sharedMesh.vertices)
            outer = Mathf.Max(outer, Mathf.Abs(frame.InverseTransformPoint(r.transform.TransformPoint(v)).x));
        c.SetState(0, 0);
        var hood = c.transform.Find("V4_SealedAccess/V5_PortalStoneHood"); if (hood) hood.gameObject.SetActive(false);
        c.transitionHood = new Renderer[0]; c.transitionHoodColliders = new Collider[0];
        // Keep only the old deep backing behind the new flat wall; remove its projecting roofs/notched front geometry.
        var backing = c.transform.Find("V4_SealedAccess/Permanent_StoneBacking");
        if (backing)
        {
            string originalPath = Folder + "/Before_PermanentBacking.asset";
            var source = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(originalPath);
            if (!source) { source = Object.Instantiate(backing.GetComponent<MeshFilter>().sharedMesh); AssetDatabase.CreateAsset(source, originalPath); }
            var copy = Object.Instantiate(source); var vertices = source.vertices;
            for (int s = 0; s < source.subMeshCount; s++)
            {
                var kept = new List<int>(); var triangles = source.GetTriangles(s);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    bool deep = true; for (int k = 0; k < 3; k++)
                        if (frame.InverseTransformPoint(backing.TransformPoint(vertices[triangles[i + k]])).z < 2.2f) deep = false;
                    if (deep) { kept.Add(triangles[i]); kept.Add(triangles[i + 1]); kept.Add(triangles[i + 2]); }
                }
                copy.SetTriangles(kept, s);
            }
            copy.RecalculateBounds(); var saved = Save(copy, "RecessedBacking"); backing.GetComponent<MeshFilter>().sharedMesh = saved;
            foreach (var col in backing.GetComponents<MeshCollider>()) col.sharedMesh = saved;
        }
        var root = c.transform.Find("V7_FlatTransition"); if (!root) { root = new GameObject("V7_FlatTransition").transform; root.SetParent(c.transform, false); }
        root.SetPositionAndRotation(frame.position, frame.rotation);
        var effect = root.GetComponent<TempleTransitionV7>(); if (!effect) effect = root.gameObject.AddComponent<TempleTransitionV7>(); effect.controller = c;
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneRuin.mat");
        var wall = new TempleFrontA4.MB(1); wall.Box(0, -14.45f, .1f, 1.55f, 14.45f, 22.35f, 1.9f);
        var mask = Stone("SolidFlatMask", root, Save(wall.ToMesh(), "SolidFlatMask"), material);
        var transforms = new List<Transform> { mask };
        for (int side = -1; side <= 1; side += 2)
        {
            var mesh = new TempleFrontA4.MB(1); float inner = Mathf.Max(7, outer - .25f);
            if (side < 0) mesh.Box(0, -14.45f, .1f, .55f, -inner, 22.35f, 2.2f);
            else mesh.Box(0, inner, .1f, .55f, 14.45f, 22.35f, 2.2f);
            transforms.Add(Stone(side < 0 ? "RecessedSealLeft" : "RecessedSealRight", root, Save(mesh.ToMesh(), "Seal_" + side), material));
        }
        effect.solids = transforms.ToArray(); effect.stone = root.GetComponentsInChildren<Renderer>(); effect.collision = root.GetComponentsInChildren<Collider>();
        c.transitionV7 = effect; EditorUtility.SetDirty(effect); EditorUtility.SetDirty(c); c.SetState(0, 0);
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        return "Archived rejected hood; replaced old projecting/notched backing with flat no-door mask and recessed seals. Portal outer half width=" + outer;
    }
    public static string Check()
    {
        var c = TempleAwakeningP6Build.Controller; var frame = c.portal.transform;
        // V8 deliberately reveals the solid crown above the shorter final mask. Its closure contract
        // includes that real crown and the measured return boundaries, instead of demanding an obscuring slab.
        if(c.transitionV7&&c.transitionV7.crownRevealMask&&c.transitionV7.crownSettledScale<.99f)
        {
            string report=HatchPresentationV8.Check();
            if(c.transform.Find("V8_EntryReturns"))report+="\n"+TempleSeamsV8.Check();
            return report;
        }
        float t = c.T, idle = c.IdleSeconds; int rays = 0;
        try
        {
            c.SetState(0, 0); Physics.SyncTransforms();
            foreach (var r in c.transitionV7.stone) if (!r.forceRenderingOff) throw new System.Exception("Dormant temporary wall visible");
            foreach (var col in c.transitionV7.collision) if (col.enabled) throw new System.Exception("Dormant entrance blocked by temporary wall");
            var hood = c.transform.Find("V4_SealedAccess/V5_PortalStoneHood"); if (hood && hood.gameObject.activeSelf) throw new System.Exception("Rejected hood still active");
            foreach (float s in new[] { 20f, 22f, 25f, 28f, 32f, 36f })
            {
                c.SetState(s / c.duration, 0); Physics.SyncTransforms();
                foreach (float y in new[] { 1.4f, 5f, 10f, 16f, 21f }) foreach (float x in new[] { -13f, -9f, -4f, 0f, 4f, 9f, 13f })
                {
                    bool closed = false; var ray = new Ray(frame.TransformPoint(new Vector3(x, y, -12)), frame.forward);
                    foreach (var col in c.transitionV7.collision) if (col.Raycast(ray, out _, 15)) closed = true;
                    if (!closed) throw new System.Exception("Flat wall has a hole at " + x + "," + y + " time=" + s); rays++;
                }
                foreach (int side in new[] { -1, 1 }) foreach (float y in new[] { 2f, 8f, 15f, 20f }) foreach (float x in new[] { 5f, 10f, 13f })
                {
                    var start = frame.TransformPoint(new Vector3(side * (x + 6), y, -4)); var end = frame.TransformPoint(new Vector3(side * x, y, 8));
                    bool closed = false; var ray = new Ray(start, (end - start).normalized);
                    foreach (var hit in Physics.RaycastAll(ray, Vector3.Distance(start, end), ~0, QueryTriggerInteraction.Ignore))
                    {
                        var renderer = hit.collider.GetComponent<Renderer>(); if (!renderer || !renderer.enabled || renderer.forceRenderingOff) continue;
                        foreach (var material in renderer.sharedMaterials) if (material && material.shader.name.Contains("/Stone")) closed = true;
                    }
                    if (!closed) throw new System.Exception("Side peek into hall " + side + "," + x + "," + y); rays++;
                }
            }
            var report = "PASS dormant mask hidden/nonblocking; rejected hood archived; solid no-notch mask and both recessed side seals " + rays + "/" + rays + " physical closure rays across six transition states. Render/rope checks are separate.";
            File.WriteAllText("Docs/Hub/Overnight/reports/V7/flat_transition_check.txt", report); return report;
        }
        finally { c.SetState(t, idle); Physics.SyncTransforms(); }
    }
}
#endif
