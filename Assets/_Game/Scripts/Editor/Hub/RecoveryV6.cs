#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RecoveryV6
{
    const string Folder = "Assets/_Game/Art/Hub/Temple/V6";
    public static string Build()
    {
        var c = TempleAwakeningP6Build.Controller;
        var hood = GameObject.Find("V5_PortalStoneHood");
        c.transitionHood = hood.GetComponentsInChildren<Renderer>();
        c.transitionHoodColliders = hood.GetComponentsInChildren<Collider>();
        var interior = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Temple/V3/InteriorStone.mat");
        interior.SetFloat("_MossAmount", 0f); interior.SetFloat("_Lift", .24f); EditorUtility.SetDirty(interior);
        foreach (var r in Object.FindObjectsByType<Renderer>())
        {
            var p = c.transform.InverseTransformPoint(r.bounds.center);
            if (r.name.Contains("ST_Prop_Statue") && p.y > 64 && p.y < 80 && Mathf.Abs(p.x) < 14 && p.z > 0 && p.z < 38)
            {
                var materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) if (materials[i] && materials[i].shader.name.Contains("/Stone")) materials[i] = interior;
                r.sharedMaterials = materials;
            }
        }
        foreach (var r in c.transform.Find("A4_Front/A4_Interior").GetComponentsInChildren<Renderer>(true))
        {
            if (r.name == "V5_RiserCornerSeals") r.sharedMaterial = interior;
            var materials = r.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) if (materials[i] && materials[i].name == "P3b_ReliefPanel")
            {
                string path = Folder + "/V6_InteriorRelief.mat";
                var panel = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!panel) { panel = new Material(materials[i]); AssetDatabase.CreateAsset(panel, path); }
                panel.SetFloat("_MossAmount", 0); EditorUtility.SetDirty(panel); materials[i] = panel;
            }
            r.sharedMaterials = materials;
        }
        foreach (var col in Object.FindObjectsByType<Collider>()) if (col.name == "Main_Deck")
        {
            col.gameObject.tag = "Climbable";
            foreach (var edge in col.transform.parent.GetComponentsInChildren<Collider>())
                if (edge.name == "Low_Stone_Parapet" || edge.name == "Glyph_Post") edge.gameObject.tag = "Climbable";
        }
        var access = c.upperAccess;
        var slab = access.stone.GetComponent<MeshFilter>();
        string slabPath = Folder + "/V6_AltarSlab.asset";
        var smallSlab = AssetDatabase.LoadAssetAtPath<Mesh>(slabPath);
        if (!smallSlab)
        {
            smallSlab = Object.Instantiate(slab.sharedMesh); smallSlab.name = "V6_AltarSlab";
            var points = smallSlab.vertices; var centre = smallSlab.bounds.center;
            for (int i = 0; i < points.Length; i++) { var p = points[i] - centre; p.x *= .7f; p.z *= .7f; p.y *= .5f; points[i] = centre + p; }
            smallSlab.vertices = points; smallSlab.RecalculateBounds(); AssetDatabase.CreateAsset(smallSlab, slabPath);
        }
        slab.sharedMesh = smallSlab;
        var slabCollider = slab.GetComponent<MeshCollider>(); if (slabCollider) slabCollider.sharedMesh = smallSlab;
        access.openOffset = new Vector3(3.3f, 0f, 0f); EditorUtility.SetDirty(access);
        var rimRoot = access.transform.Find("V6_HatchRim");
        if (!rimRoot)
        {
            var rim = new GameObject("V6_HatchRim"); rim.transform.SetParent(access.transform, false);
            var centre = smallSlab.bounds.center;
            for (int i = 0; i < 4; i++)
            {
                var edge = GameObject.CreatePrimitive(PrimitiveType.Cube); edge.name = "Rim_" + i; edge.transform.SetParent(rim.transform, false);
                bool side = i < 2; float sign = i % 2 == 0 ? -1f : 1f;
                edge.transform.localPosition = new Vector3(centre.x + (side ? sign * 1.32f : 0), centre.y - .3f, centre.z + (side ? 0 : sign * 1.32f));
                edge.transform.localScale = side ? new Vector3(.22f, .15f, 2.85f) : new Vector3(2.85f, .15f, .22f);
                edge.GetComponent<Renderer>().sharedMaterial = interior; Object.DestroyImmediate(edge.GetComponent<Collider>());
            }
        }
        const string clipPath = "Assets/_Game/Player/Animations/SurfaceSwim.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(clipPath);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true; importer.materialImportMode = ModelImporterMaterialImportMode.None;
        var clips = importer.defaultClipAnimations;
        foreach (var clip in clips) { clip.loopTime = true; clip.lockRootRotation = true; clip.lockRootHeightY = true; clip.lockRootPositionXZ = true; clip.keepOriginalPositionY = true; }
        importer.clipAnimations = clips; importer.SaveAndReimport();
        AnimationClip swim = null;
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(clipPath)) if (asset is AnimationClip a && !a.name.StartsWith("__")) { swim = a; break; }
        if (!swim || !swim.humanMotion) throw new System.Exception("Swimming clip must be Humanoid");
        var continuousSwim = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Game/Player/Animations/SurfaceSwimCycleV7.anim");
        if (continuousSwim) swim = continuousSwim; // Preserve the V7 pause-free stroke on an old recovery rerun.
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Game/Player/PlayerAnimatorController.controller");
        bool parameter = false; foreach (var p in controller.parameters) if (p.name == "IsSwimming") parameter = true;
        if (!parameter) controller.AddParameter("IsSwimming", AnimatorControllerParameterType.Bool);
        var sm = controller.layers[0].stateMachine; AnimatorState state = null;
        foreach (var s in sm.states) if (s.state.name == "Surface Swim") state = s.state;
        if (!state) state = sm.AddState("Surface Swim");
        state.motion = swim; state.writeDefaultValues = false; EditorUtility.SetDirty(state);
        bool entry = false;
        foreach (var t in sm.anyStateTransitions)
        {
            if (t.destinationState == state) { entry = true; continue; }
            bool guarded = false; foreach (var condition in t.conditions) if (condition.parameter == "IsSwimming") guarded = true;
            if (!guarded) { t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsSwimming"); EditorUtility.SetDirty(t); }
        }
        if (!entry) { var t = sm.AddAnyStateTransition(state); t.hasExitTime = false; t.duration = .25f; t.canTransitionToSelf = false; t.AddCondition(AnimatorConditionMode.If, 0, "IsSwimming"); }
        if (state.transitions.Length == 0) { var t = state.AddTransition(sm.defaultState); t.hasExitTime = false; t.duration = .2f; t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsSwimming"); }
        EditorUtility.SetDirty(sm); EditorUtility.SetDirty(controller);
        var river = GameObject.Find("RiverSurface").GetComponent<MeshFilter>();
        var volume = river.GetComponent<SurfaceWaterVolume>(); if (!volume) volume = river.gameObject.AddComponent<SurfaceWaterVolume>();
        volume.surface = river; volume.Rebuild(); EditorUtility.SetDirty(volume);
        BuildWaterShell(river);
        c.SetState(0, 0); EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        return "Built surface swimming, Humanoid animation, river underside/shore shell, hood timing and clean interior material";
    }
    static void BuildWaterShell(MeshFilter river)
    {
        var mesh = river.sharedMesh; var src = mesh.vertices; var triangles = mesh.triangles;
        var edges = new Dictionary<(int, int), int>();
        for (int i = 0; i < triangles.Length; i += 3) for (int k = 0; k < 3; k++)
        {
            int a = triangles[i + k], b = triangles[i + (k + 1) % 3]; var edge = a < b ? (a, b) : (b, a);
            edges.TryGetValue(edge, out int count); edges[edge] = count + 1;
        }
        var vertices = new List<Vector3>(src); var indices = new List<int>();
        // Reversed surface is visible from below. Boundary skirts and a floor close the volume.
        for (int i = 0; i < triangles.Length; i += 3) indices.AddRange(new[] { triangles[i], triangles[i + 2], triangles[i + 1] });
        int bottom = vertices.Count;
        foreach (var p in src) vertices.Add(p - Vector3.up * 12f);
        foreach (int i in triangles) indices.Add(bottom + i);
        foreach (var pair in edges) if (pair.Value == 1)
        {
            int a = pair.Key.Item1, b = pair.Key.Item2;
            indices.AddRange(new[] { a, b, b + bottom, a, b + bottom, a + bottom });
        }
        var shell = new Mesh { name = "V6_WaterVolume", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        shell.SetVertices(vertices); shell.SetTriangles(indices, 0); shell.RecalculateNormals(); shell.RecalculateBounds();
        string path = Folder + "/V6_WaterVolume.asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!old) AssetDatabase.CreateAsset(shell, path); else { old.Clear(); old.indexFormat = shell.indexFormat; old.SetVertices(vertices); old.SetTriangles(indices, 0); old.RecalculateNormals(); old.RecalculateBounds(); Object.DestroyImmediate(shell); shell = old; EditorUtility.SetDirty(old); }
        var tr = river.transform.Find("V6_WaterVolume");
        var g = tr ? tr.gameObject : new GameObject("V6_WaterVolume"); g.transform.SetParent(river.transform, false);
        var mf = g.GetComponent<MeshFilter>(); if (!mf) mf = g.AddComponent<MeshFilter>(); mf.sharedMesh = shell;
        var mr = g.GetComponent<MeshRenderer>(); if (!mr) mr = g.AddComponent<MeshRenderer>();
        string mp = Folder + "/V6_Underwater.mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, mp); }
        mat.SetColor("_BaseColor", new Color(.035f, .20f, .23f, 1)); mat.SetFloat("_Cull", 2); EditorUtility.SetDirty(mat);
        mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // The original two-sided transparent surface paints bright foam over the underwater ceiling.
        // Keep its appearance above water; the inward shell supplies the view from underneath.
        string surfacePath = Folder + "/V6_RiverSurface.mat";
        var surfaceMaterial = AssetDatabase.LoadAssetAtPath<Material>(surfacePath);
        if (!surfaceMaterial) { surfaceMaterial = new Material(river.GetComponent<Renderer>().sharedMaterial); AssetDatabase.CreateAsset(surfaceMaterial, surfacePath); }
        surfaceMaterial.shader = Shader.Find("Custom/URP/PondWater_V6Surface");
        river.GetComponent<Renderer>().sharedMaterial = surfaceMaterial; EditorUtility.SetDirty(surfaceMaterial);
    }
    public static string Checks()
    {
        var c = TempleAwakeningP6Build.Controller; var log = new System.Text.StringBuilder();
        c.SetState(1, 0); foreach (var r in c.transitionHood) if (!r.forceRenderingOff) throw new System.Exception("hood remains over fully open portal");
        c.SetState(0, 0); foreach (var r in c.transitionHood) if (r.forceRenderingOff) throw new System.Exception("hood not restored when dormant");
        log.AppendLine("PASS hood absent at full awakening and restored on reverse");
        var volume = GameObject.Find("RiverSurface").GetComponent<SurfaceWaterVolume>(); volume.Rebuild();
        var mf = volume.surface; var v = mf.sharedMesh.vertices; var t = mf.sharedMesh.triangles;
        int checkedCount = 0;
        for (int i = 0; i < t.Length; i += 3 * 101)
        {
            var p = mf.transform.TransformPoint((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f);
            if (!volume.Sample(p, out float h) || Mathf.Abs(p.y - h) > .02f) throw new System.Exception("water sampling mismatch " + p);
            checkedCount++;
        }
        if (volume.Sample(new Vector3(10000, 0, 10000), out _)) throw new System.Exception("outside water counted as swimming");
        log.AppendLine("PASS water triangle centroid heights " + checkedCount + "; outside river rejected");
        log.AppendLine(TempleFixesV6.FinaleGateTest());
        return log.ToString();
    }
}
#endif
