using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shirel.EchoRealms.Grove
{
    /// B5b-1c post-build pass on a built Grove candidate (run after every Studio `build`, before `validate`):
    /// 1. Camera clearance without reshuffling the scatter RNG: scatter instances within 1.5 m (xz) of a measured orbit
    ///    clearance point (LookSources/orbit_clearance_post.txt, written by RecordOrbitClearance) are deactivated in the
    ///    built prefab. The scatter placement itself (mask, seed, order) is untouched, so no other instance moves.
    /// 2. Draw budget: per scatter cell and material, the active instances are merged into one static mesh asset
    ///    (`Clump_Combined_<material>`, saved under <version>/Bake/Combined) and the instance renderers are disabled.
    ///    Instance GameObjects (and any colliders) stay, so bake checks and the audit still see every placement.
    /// Idempotent: earlier combined children are removed and instance renderers re-enabled first.
    public static partial class ForgottenGroveGreybox
    {
        public const string ClearancePostFile = LookSources + "/orbit_clearance_post.txt";

        public static string PostBuild(string version)
        {
            string folder = $"Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/{version}";
            string prefabPath = folder + "/Studio_Room.prefab";
            string meshFolder = folder + "/Bake/Combined";
            if (!AssetDatabase.IsValidFolder(meshFolder)) AssetDatabase.CreateFolder(folder + "/Bake", "Combined");
            var holes = new List<Vector2>();
            if (File.Exists(ClearancePostFile))
                foreach (var line in File.ReadAllLines(ClearancePostFile))
                {
                    var f = line.Split(',');
                    if (f.Length == 2 && float.TryParse(f[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
                        && float.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var z)) holes.Add(new Vector2(x, z));
                }

            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            int cleared = 0, merged = 0, combinedRenderers = 0;
            string b5b2 = "";
            try
            {
                var cells = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Scatter_")).ToArray();
                foreach (var cell in cells)
                {
                    foreach (var old in cell.Cast<Transform>().Where(t => t.name.StartsWith("Clump_Combined_")).ToArray())
                        Object.DestroyImmediate(old.gameObject);
                    var byMat = new Dictionary<Material, List<CombineInstance>>();
                    var shadow = new Dictionary<Material, ShadowCastingMode>();
                    foreach (var mr in cell.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.enabled = true;
                        var t = mr.transform;
                        // Instance root = direct child of a rule group (cell/rule/instance).
                        var inst = t; while (inst.parent && inst.parent.parent != cell) inst = inst.parent;
                        var local = root.transform.InverseTransformPoint(inst.position);
                        // B5b-1d: 2.1 m (was 1.5): bed/understory clumps spread their plants up to ~1.9 m from the instance root.
                        if (holes.Any(h => (h - new Vector2(local.x, local.z)).sqrMagnitude < 4.41f))
                        {
                            if (inst.gameObject.activeSelf) { inst.gameObject.SetActive(false); cleared++; }
                            continue;
                        }
                        if (!inst.gameObject.activeSelf) inst.gameObject.SetActive(true);
                        if (!t.gameObject.activeInHierarchy) continue;
                        var mf = mr.GetComponent<MeshFilter>();
                        if (!mf || !mf.sharedMesh) continue;
                        var mats = mr.sharedMaterials;
                        for (int s = 0; s < mf.sharedMesh.subMeshCount && s < mats.Length; s++)
                        {
                            if (!mats[s]) continue;
                            if (!byMat.TryGetValue(mats[s], out var list)) byMat[mats[s]] = list = new List<CombineInstance>();
                            list.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = cell.worldToLocalMatrix * t.localToWorldMatrix });
                            shadow[mats[s]] = mr.shadowCastingMode;
                        }
                        mr.enabled = false; merged++;
                    }
                    foreach (var (mat, list) in byMat)
                    {
                        var mesh = new UnityEngine.Mesh { name = $"Combined_{cell.name}_{mat.name}", indexFormat = IndexFormat.UInt32 };
                        mesh.CombineMeshes(list.ToArray(), true, true);
                        mesh.RecalculateBounds();
                        string path = $"{meshFolder}/{mesh.name}.asset";
                        var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
                        if (existing)
                        {
                            // Rewrite through the Mesh API (CopySerialized leaves a stale GPU mesh).
                            existing.Clear(); existing.indexFormat = IndexFormat.UInt32;
                            existing.SetVertices(mesh.vertices); existing.SetNormals(mesh.normals);
                            if (mesh.colors.Length > 0) existing.SetColors(mesh.colors);
                            if (mesh.tangents.Length > 0) existing.SetTangents(mesh.tangents);
                            existing.SetUVs(0, mesh.uv); if (mesh.uv2.Length > 0) existing.SetUVs(1, mesh.uv2);
                            existing.SetTriangles(mesh.triangles, 0); existing.RecalculateBounds();
                            EditorUtility.SetDirty(existing); Object.DestroyImmediate(mesh); mesh = existing;
                        }
                        else AssetDatabase.CreateAsset(mesh, path);
                        var go = new GameObject("Clump_Combined_" + mat.name);
                        go.transform.SetParent(cell, false);
                        go.isStatic = true;
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var r = go.AddComponent<MeshRenderer>();
                        r.sharedMaterial = mat; r.shadowCastingMode = shadow[mat];
                        combinedRenderers++;
                    }
                }
                // B5b-2: survey stone + reveal panel, shrine, room-local ambience (idempotent, rebuilt on every post-build).
                b5b2 = ApplyB5b2(root, folder);
                AssetDatabase.SaveAssets();
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return $"post-build {version}: {holes.Count} clearance points, {cleared} scatter instances cleared, {merged} renderers merged into {combinedRenderers} combined renderers; {b5b2}";
        }
    }
}
