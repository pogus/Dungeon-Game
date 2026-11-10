#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>In-place decoration only; never rebuilds a bridge or fishing platform.</summary>
public static class BridgeRunesA6
{
    const string Dir="Assets/_Game/Art/Hub/Runes/A6";
    static readonly string[] Paths={"REPAIR_F/Bridge_Temple_N2","REPAIR_F/Jetty_Temple_N5","REPAIR_F/Bridge_TimberTemple_N7","VALLEY_Reclaimed/Bridges/Bridge_PlankRope_N6"};
    [MenuItem("Tools/Reliquary/Runes/A6 Replace bridge markings")]
    static void MenuBuild(){Debug.Log(Build());}
    public static string Build()
    {
        if(!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/Runes","A6");
        var lib=AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset");
        var mat=AssetDatabase.LoadAssetAtPath<Material>(Dir+"/BridgeGlyphs.mat");
        if(!mat){ mat=new Material(Shader.Find("Reliquary/Portal/Rune")); AssetDatabase.CreateAsset(mat,Dir+"/BridgeGlyphs.mat"); }
        mat.SetTexture("_BaseMap",lib.atlas); mat.SetFloat("_Solid",0); mat.SetFloat("_Reveal",1.2f); mat.SetFloat("_Glow",.16f);
        mat.SetColor("_Color",new Color(.23f,.55f,.46f)); mat.SetColor("_DormantColor",new Color(.055f,.075f,.055f)); EditorUtility.SetDirty(mat);
        var log=new StringBuilder();
        foreach(string path in Paths)
        {
            var go=GameObject.Find(path); if(!go) throw new System.Exception("A6 missing root "+path);
            var root=go.transform; int before=root.GetComponentsInChildren<Collider>().Length;
            var archive=root.Find("_Archive_A6_Markings");
            if(!archive){archive=new GameObject("_Archive_A6_Markings").transform; archive.SetParent(root,false);}
            var items=new List<Transform>(); foreach(Transform child in root)items.Add(child);
            foreach(var child in items)
                if(child.name=="Rune_Stem"||child.name=="Rune_Branch"||child.name=="Post_Glyph"||child.name=="Pier_Rune"||child.name=="Anchor_Rune") child.SetParent(archive,true);
            archive.gameObject.SetActive(false);
            var meshes=new List<UnityEngine.Mesh>(); var combines=new List<CombineInstance>();
            var ids=RuneSequence.Band(64,lib.Count,RuneSequence.SeedFrom("A6/"+path)); int n=0;
            System.Action<Vector3,float,float> glyph=(pos,yaw,height)=>{
                var mesh=RuneMeshBuilder.BuildBand(lib,new[]{ids[n++]},height,0f,false);
                meshes.Add(mesh); combines.Add(new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(pos,Quaternion.Euler(0,yaw,0),Vector3.one)});
            };
            foreach(var child in items)
            {
                var p=child.localPosition; var size=child.localScale;
                if(child.name=="Carved_Waypost"||child.name=="Glyph_Post"||child.name=="Carved_Parapet_Post")
                {
                    if(child.name=="Carved_Waypost")
                    {
                        var renderer=child.GetComponent<Renderer>(); var src=renderer.sharedMaterial;
                        string file=Dir+"/N2_UnmarkedStone.mat"; var stone=AssetDatabase.LoadAssetAtPath<Material>(file);
                        if(!stone){stone=new Material(src);stone.SetFloat("_RuneStrength",0f);AssetDatabase.CreateAsset(stone,file);}
                        renderer.sharedMaterial=stone;
                    }
                    float height=child.name=="Carved_Waypost"?.8f:child.name=="Glyph_Post"?.7f:.65f;
                    if(child.name=="Carved_Parapet_Post")p.y+=.09f;
                    foreach(int side in new[]{-1,1})glyph(p+Vector3.right*side*(size.x*.5f+.012f),side<0?90f:-90f,height);
                }
                else if(child.name=="Pier_Recess")
                { int side=p.x<0?-1:1; glyph(p+Vector3.right*side*(size.x*.5f+.012f),side<0?90f:-90f,.75f); }
                else if(child.name=="Bedded_Anchor")
                {
                    var center=p;center.y+=size.y*.5f-.22f;
                    foreach(int side in new[]{-1,1})glyph(center+Vector3.right*side*(size.x*.5f+.012f),side<0?90f:-90f,.3f);
                }
            }
            var combined=new UnityEngine.Mesh{name="A6_"+root.name}; combined.CombineMeshes(combines.ToArray(),true,true);
            string assetPath=Dir+"/"+combined.name+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(assetPath);
            if(existing){existing.Clear();existing.SetVertices(combined.vertices);existing.SetNormals(combined.normals);existing.SetUVs(0,new List<Vector2>(combined.uv));existing.SetTriangles(combined.triangles,0);existing.RecalculateBounds();EditorUtility.SetDirty(existing);Object.DestroyImmediate(combined);combined=existing;}
            else AssetDatabase.CreateAsset(combined,assetPath);
            foreach(var mesh in meshes)Object.DestroyImmediate(mesh);
            var overlay=root.Find("A6_LibraryRunes"); if(!overlay){overlay=new GameObject("A6_LibraryRunes").transform;overlay.SetParent(root,false);overlay.gameObject.AddComponent<MeshFilter>();overlay.gameObject.AddComponent<MeshRenderer>();}
            overlay.GetComponent<MeshFilter>().sharedMesh=combined;overlay.GetComponent<MeshRenderer>().sharedMaterial=mat;
            int after=root.GetComponentsInChildren<Collider>().Length;
            if(before!=after)throw new System.Exception("A6 collider count changed "+path);
            log.AppendLine(path+": "+n+" library glyphs, "+combined.vertexCount+" vertices, colliders unchanged "+before);
        }
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Directory.CreateDirectory("Docs/Hub/Overnight/reports/A6");File.WriteAllText("Docs/Hub/Overnight/reports/A6/build.txt",log.ToString());
        return log.ToString();
    }

    public static string Check()
    {
        var log=new StringBuilder();
        foreach(string path in Paths)
        {
            var root=GameObject.Find(path); if(!root)return "FAIL missing bridge "+path;
            var overlay=root.transform.Find("A6_LibraryRunes"); if(!overlay)return "FAIL library overlay absent "+path;
            var mesh=overlay.GetComponent<MeshFilter>().sharedMesh;
            if(mesh.vertexCount<4)return "FAIL empty overlay "+path;
            foreach(var r in root.GetComponentsInChildren<Renderer>())
                if(r.name=="Rune_Stem"||r.name=="Rune_Branch"||r.name=="Post_Glyph"||r.name=="Pier_Rune"||r.name=="Anchor_Rune")return "FAIL old repeating mark active";
            for(int i=4;i<mesh.uv.Length;i+=4)if(mesh.uv[i]==mesh.uv[i-4])return "FAIL adjacent glyph repeats";
            log.AppendLine("PASS "+path+": "+mesh.vertexCount/4+" glyphs, adjacent atlas IDs differ, old marks archived");
        }
        return log.ToString();
    }
}
#endif
