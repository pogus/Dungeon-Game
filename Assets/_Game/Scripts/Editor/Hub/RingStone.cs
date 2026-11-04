// Replaces the market ring's experimental animated "magic ground" shader with a static weathered-stone URP material.
// The original shader and material (Hub_RingSoft / Custom/URP/MagicGroundWithGlow) are NOT deleted or modified.
// The ring mesh has no UVs, so a copy of it with planar top-down UVs is saved next to the material; the original mesh asset is untouched.
using UnityEngine;
using UnityEditor;
using System.IO;

public static partial class ValleyBuilder
{
    const string RingDir = "Assets/_Game/Art/Hub/";
    public static string ApplyRingStone()
    {
        if (GameObject.Find("MARKET_Astra")) return "authored market ring preserved";
        var ring = GameObject.Find("circle_brick"); if (ring == null) return "ring not found";
        var mf = ring.GetComponentInChildren<MeshFilter>(); var rd = mf.GetComponent<Renderer>();
        // textures
        foreach (var n in new[] { "RingStone_albedo", "RingStone_normal" })
        {
            string p = RingDir + "Textures/" + n + ".png"; AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            if (ti != null) { ti.textureType = n.EndsWith("normal") ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.sRGBTexture = !n.EndsWith("normal"); ti.maxTextureSize = 2048; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 8; ti.SaveAndReimport(); }
        }
        // material
        string mp = RingDir + "Materials/Hub_RingStone.mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, mp); }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(RingDir + "Textures/RingStone_albedo.png"));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(RingDir + "Textures/RingStone_normal.png")); mat.EnableKeyword("_NORMALMAP");
        mat.SetColor("_BaseColor", Color.white); mat.SetFloat("_Smoothness", 0.12f); mat.SetFloat("_Metallic", 0f); mat.SetFloat("_BumpScale", 1f); mat.SetFloat("_Cull", 2);
        EditorUtility.SetDirty(mat);
        // mesh copy with planar UVs (once; the source mesh is whatever the ring currently uses unless it is already our copy)
        string meshPath = RingDir + "Valley/RingStone_Mesh.asset"; Mesh src = mf.sharedMesh; var copy = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (copy == null || src != copy)
        {
            if (src != copy && src != null && !src.name.EndsWith("_RingStone"))
            {
                var m = Object.Instantiate(src); m.name = src.name + "_RingStone"; var vs = m.vertices; var uv = new Vector2[vs.Length];
                var tf = mf.transform; var c = rd.bounds.center; // world-space planar projection centred on the ring, 34 m across
                for (int i = 0; i < vs.Length; i++) { var w = tf.TransformPoint(vs[i]); uv[i] = new Vector2((w.x - c.x) / 34f + 0.5f, (w.z - c.z) / 34f + 0.5f); }
                m.uv = uv; m.RecalculateTangents(); m.UploadMeshData(false);
                if (copy != null) AssetDatabase.DeleteAsset(meshPath);
                Directory.CreateDirectory(Path.GetDirectoryName(meshPath)); AssetDatabase.CreateAsset(m, meshPath); copy = m;
            }
        }
        if (copy != null) mf.sharedMesh = copy;
        rd.sharedMaterials = new[] { mat };
        rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; rd.receiveShadows = true;
        AssetDatabase.SaveAssets();
        return "ring stone applied: mesh " + (copy ? copy.name : "?") + " verts " + (copy ? copy.vertexCount : 0) + ", material Hub_RingStone (original Hub_RingSoft kept)";
    }
    [MenuItem("Tools/Reliquary/Valley/Apply Ring Stone")]
    static void MenuRing() { Debug.Log(ApplyRingStone()); }
}
