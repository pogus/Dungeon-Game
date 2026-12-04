using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shirel.EchoRealms.Grove
{
    /// B5b-3 art pass helpers used by ApplyB5b2: Blender pieces placed as whole meshes (positions, normals, uv0 kept;
    /// vertex colours computed here in the RockStrata palette). Pieces live next to their script in Meshes/Blender
    /// (grove_b5b3.py). Blender (x, y, z) arrives as Unity (-x, z, -y); the FBX root transform is baked like BlenderMesh.
    public static partial class ForgottenGroveGreybox
    {
        static float Hash3(Vector3 p) => Mathf.Abs(Mathf.Sin(Vector3.Dot(p, new Vector3(12.9898f, 78.233f, 37.719f))) * 43758.5453f) % 1f;

        /// Survey bollard: weathered grey, darker damp moss foot, lichen flecks, fresh pale stone in the gauge cuts is
        /// left to the geometry (outline + SSAO).
        static Color StoneColour(Vector3 local, Vector3 n)
        {
            float moss = Mathf.Clamp01(1 - (local.y + .05f) / .32f);
            float fleck = Mathf.PerlinNoise(local.x * 9 + local.y * 3, local.z * 9 + 4) > .68f ? .55f : 0;
            var c = Color.Lerp(new Color(.92f, .89f, .82f), new Color(.80f, .79f, .74f), Mathf.PerlinNoise(local.y * 6, local.x * 6 + local.z * 6));
            c = Color.Lerp(c, new Color(.55f, .66f, .42f), Mathf.Max(moss * .85f, fleck * Mathf.Clamp01(n.y + .4f)));
            c.a = 1;
            return c;
        }

        /// Recess outcrop: strata bands by height, moss on the foot and on up-facing ledges, slightly darker tooled alcove.
        static Color RockColour(Vector3 world, Vector3 n)
        {
            int k = Mathf.FloorToInt((world.y + .3f * Mathf.PerlinNoise(world.x * .4f, world.z * .4f)) / .85f);
            var band = Color.Lerp(new Color(.98f, .90f, .76f), new Color(.80f, .76f, .70f), Hash3(new Vector3(k, 3, 7)));
            float moss = Mathf.Clamp01((1.9f - world.y) / 1.2f) * .7f + Mathf.Clamp01(n.y - .55f) * .9f;
            band = Color.Lerp(band, new Color(.55f, .66f, .42f), Mathf.Clamp01(moss) * .55f);
            bool alcove = world.x > -25.25f && world.x < -22.75f && world.z < 16.6f && world.y > 1.5f && world.y < 4.15f;
            if (alcove) band *= .9f;
            band.a = 1;
            return band;
        }

        /// Loads Meshes/Blender/<piece>.fbx, bakes its root transform, offsets it by `origin` (world metres for the
        /// world-framed shrine pieces, zero for parent-local pieces), colours it and saves it as a mesh asset.
        static Renderer B5b3Piece(string name, Transform parent, string piece, Vector3 origin, Material mat, string meshFolder,
            Func<Vector3, Vector3, Color> colour)
        {
            string path = $"{BlenderMeshes}/{piece}.fbx";
            if (AssetImporter.GetAtPath(path) is ModelImporter mi && (!mi.isReadable || mi.materialImportMode != ModelImporterMaterialImportMode.None))
                PrepareBlenderMeshes();
            UnityEngine.Mesh src = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is UnityEngine.Mesh m) { src = m; break; }
            if (!src) throw new InvalidOperationException("Blender mesh missing: " + path + " (run grove_b5b3.py)");
            var go0 = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var mf0 = go0.GetComponentInChildren<MeshFilter>();
            var m4 = go0.transform.worldToLocalMatrix * mf0.transform.localToWorldMatrix;
            var v = src.vertices; var nrm = src.normals; var uv = src.uv; var t = src.triangles;
            var cols = new Color[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = m4.MultiplyPoint3x4(v[i]) + origin;
                if (nrm.Length == v.Length) nrm[i] = m4.MultiplyVector(nrm[i]).normalized;
                cols[i] = colour != null ? colour(v[i], nrm.Length == v.Length ? nrm[i] : Vector3.up) : Color.white;
            }
            if (m4.determinant < 0) for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            var mesh = new UnityEngine.Mesh { name = "B5b3_" + piece, indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(v);
            if (nrm.Length == v.Length) mesh.SetNormals(nrm); else mesh.RecalculateNormals();
            if (uv.Length == v.Length) mesh.SetUVs(0, uv);
            mesh.SetColors(cols);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            mesh = SaveMesh(mesh, meshFolder + "/B5b3_" + piece + ".asset");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return mr;
        }

        static void ColliderBox(string name, Transform parent, Vector3 local, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.AddComponent<BoxCollider>().size = size;
        }

        /// RockStrata look at bollard scale (triplanar 1.1 m tiles, vertex colour on).
        static Material B5b3StoneMaterial()
        {
            string path = Mats + "/SurveyStone.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(AssetDatabase.LoadAssetAtPath<Material>(Mats + "/RockStrata.mat")) { name = "SurveyStone" };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_TriScale", 1.1f);
            mat.SetFloat("_VertexColor", 1f);
            mat.SetFloat("_Brightness", 1.7f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// Diagnostic: bounds and opening side of a placed shrine piece (mean z of the alcove-height band vs the bounds).
        public static string B5b3Orientation(string piece)
        {
            string path = $"{BlenderMeshes}/{piece}.fbx";
            UnityEngine.Mesh src = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is UnityEngine.Mesh m) { src = m; break; }
            if (!src) return "missing " + path;
            var go0 = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var mf0 = go0.GetComponentInChildren<MeshFilter>();
            var m4 = go0.transform.worldToLocalMatrix * mf0.transform.localToWorldMatrix;
            var b = new Bounds(); bool first = true; double zs = 0; int nz = 0; double xs = 0;
            foreach (var p0 in src.vertices)
            {
                var p = m4.MultiplyPoint3x4(p0);
                if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
                if (p.y > 2.0f && p.y < 3.5f) { zs += p.z; xs += p.x; nz++; }
            }
            return $"{piece} det {m4.determinant:0.00} bounds {b.min:F2}..{b.max:F2} band(y 2..3.5) n {nz} mean x {(nz > 0 ? xs / nz : 0):0.00} z {(nz > 0 ? zs / nz : 0):0.00}";
        }
    }
}
