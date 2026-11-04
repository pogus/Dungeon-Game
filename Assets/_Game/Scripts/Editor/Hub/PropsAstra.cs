#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static class PropsAstra
{
    const string Kit="Assets/_Game/Art/Hub/Kit/SyntyTemples/Prefabs/";
    static Transform root,archive;
    static Material stone,wood;
    public static string InstanceMaterials()
    {
        var g=GameObject.Find("PROPS_Astra");if(!g)return "No props";
        var copies=new System.Collections.Generic.Dictionary<Material,Material>();
        foreach(var r in g.GetComponentsInChildren<Renderer>()) {
            var mats=r.sharedMaterials;
            for(int i=0;i<mats.Length;i++) {
                var source=mats[i];if(!source||source.enableInstancing)continue;
                if(!copies.TryGetValue(source,out var m)) {
                    string path="Assets/_Game/Art/Hub/Kit/PropsD/D_"+source.name+".mat";
                    m=AssetDatabase.LoadAssetAtPath<Material>(path);
                    if(!m){m=new Material(source);m.enableInstancing=true;AssetDatabase.CreateAsset(m,path);}copies[source]=m;
                }mats[i]=m;
            }r.sharedMaterials=mats;
        }
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(g.scene);EditorSceneManager.SaveOpenScenes();return "Shared instanced prop materials: "+copies.Count;
    }
    public static bool Protected(Transform t) => t && (t.root.name=="PROPS_Astra" || t.root.name=="_Archive_Props");
    // Coordinate keys survive changes to the generator's sequential object numbering.
    public static bool Skip(string kind,float x,float z)
    {
        var r=GameObject.Find("PROPS_Astra"); if(!r)return false;
        foreach(Transform t in r.transform)
            if(t.name.StartsWith(kind+"_") && Mathf.Abs(t.position.x-x)<.1f && Mathf.Abs(t.position.z-z)<.1f)return true;
        return false;
    }
    public static bool HasPavilion => GameObject.Find("PROPS_Astra/Quest_Pavilion")!=null;
    public static bool HasGatewayArchive
    {
        get { foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))if(t.name=="Gateway"&&t.root.name=="_Archive_Props")return true;return false; }
    }
    static Bounds BoundsOf(GameObject g)
    {var rs=g.GetComponentsInChildren<Renderer>();if(rs.Length==0)throw new Exception("No renderers: "+g.name);var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
    static Transform Group(string name,Transform parent,Vector3 p)
    {var g=new GameObject(name).transform;g.SetParent(parent,false);g.position=p;return g;}
    static void Archive(Transform t){t.SetParent(archive,true);t.gameObject.SetActive(false);}
    static GameObject Model(string path,Transform parent,Vector3 bottom,float height,Material mat,float yaw=0)
    {
        var pf=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!pf)throw new Exception("Missing model "+path);
        var g=(GameObject)PrefabUtility.InstantiatePrefab(pf);g.transform.SetParent(parent,false);g.transform.rotation=Quaternion.Euler(0,yaw,0);
        var b=BoundsOf(g);g.transform.localScale*=height/b.size.y;b=BoundsOf(g);g.transform.position+=bottom-new Vector3(b.center.x,b.min.y,b.center.z);
        foreach(var r in g.GetComponentsInChildren<Renderer>())if(mat){var ms=r.sharedMaterials;for(int i=0;i<ms.Length;i++)ms[i]=mat;r.sharedMaterials=ms;}
        foreach(var c in g.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
        foreach(var mf in g.GetComponentsInChildren<MeshFilter>())if(mf.sharedMesh)mf.gameObject.AddComponent<MeshCollider>().sharedMesh=mf.sharedMesh;
        return g;
    }
    static float Ground(Vector3 p)
    {var c=GameObject.Find("ground").GetComponent<Collider>();if(!c.Raycast(new Ray(new Vector3(p.x,400,p.z),Vector3.down),out var h,600))throw new Exception("No terrain "+p);return h.point.y;}
    public static string AccessSteps()
    {
        var pavilion=GameObject.Find("PROPS_Astra/Quest_Pavilion");if(pavilion.transform.Find("Approach_Steps"))return "Steps already fitted";
        Renderer floor=null,plinth=null;foreach(var r in pavilion.GetComponentsInChildren<Renderer>()){if(r.name=="Floor")floor=r;if(r.name=="Plinth_Quest")plinth=r;}
        var b=plinth.bounds;float z0=b.min.z-2.4f;float top=floor.bounds.max.y;
        float start=Ground(new Vector3(b.center.x,0,z0));var group=Group("Approach_Steps",pavilion.transform,Vector3.zero);
        for(int i=0;i<8;i++) {
            float z=z0+(i+.5f)*.4f,hi=Mathf.Lerp(start,top,(i+1)/8f);
            float lo=Mathf.Min(Ground(new Vector3(b.center.x-1.3f,0,z)),Ground(new Vector3(b.center.x+1.3f,0,z)))-.15f;
            lo=Mathf.Min(lo,hi-.12f);var step=GameObject.CreatePrimitive(PrimitiveType.Cube);step.name="Stone_Tread_"+i;
            step.transform.SetParent(group,true);step.transform.position=new Vector3(b.center.x,(hi+lo)*.5f,z);step.transform.localScale=new Vector3(2.6f,hi-lo,.42f);
            step.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneCarved.mat");
        }
        EditorSceneManager.MarkSceneDirty(pavilion.scene);EditorSceneManager.SaveOpenScenes();return "Eight terrain-supported approach treads";
    }
    public static string FinishPavilion()
    {
        var pavilion=GameObject.Find("PROPS_Astra/Quest_Pavilion");if(!pavilion)throw new Exception("Build first");
        if(pavilion.transform.Find("Carved_Roof"))return "Roof already fitted";
        const string dir="Assets/_Game/Art/Hub/Kit/PropsD/AsianDynastyEnvironment/Art/";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(dir+"Materials/M_MiniPavilionRoof.mat");
        mat.shader=Shader.Find("Universal Render Pipeline/Lit");mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture>(dir+"Textures/T_MiniPavilionRoof_BaseColor.png"));
        mat.SetColor("_BaseColor",new Color(.62f,.7f,.58f));mat.SetFloat("_Smoothness",.15f);mat.enableInstancing=true;EditorUtility.SetDirty(mat);
        Renderer old=null;foreach(var r in pavilion.GetComponentsInChildren<Renderer>())if(r.name=="Roof")old=r;
        if(!old)throw new Exception("No original roof");var b=old.bounds;
        var roof=Model(dir+"Prefabs/SM_MiniPavilionRoof_1.prefab",pavilion.transform,new Vector3(b.center.x,b.min.y-.18f,b.center.z),3.1f,mat);
        roof.name="Carved_Roof";
        archive=null;foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))if(t.name=="_Archive_Props"&&t.parent==null)archive=t;
        Archive(old.transform);
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(pavilion.scene);EditorSceneManager.SaveOpenScenes();return "Fitted imported curved roof";
    }
    public static string Build()
    {
        if(EditorApplication.isPlaying)throw new Exception("Stop Play first");
        if(GameObject.Find("PROPS_Astra"))return "Already built; inspect existing props";
        stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Village/Materials/Astra_MossStone.mat");
        wood=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Village/Materials/Astra_M_WoodSurface.mat");
        root=Group("PROPS_Astra",null,Vector3.zero);archive=Group("_Archive_Props",null,Vector3.zero);archive.gameObject.SetActive(false);
        var ruins=GameObject.Find("VALLEY_Reclaimed/Ruins").transform;
        var originals=new System.Collections.Generic.List<Transform>();foreach(Transform t in ruins)originals.Add(t);
        int count=0;
        foreach(var t in originals)
        {
            bool statue=t.name.StartsWith("statue_");bool shrine=t.name=="shrine_54"||t.name=="shrine_45"||t.name=="shrine_52";
            bool ruin=t.name=="ruin_56"||t.name=="ruin_44";
            if(!statue&&!shrine&&!ruin)continue;
            var p=t.position;p.y=Ground(p)-.12f;var group=Group(t.name,root,p);
            if(statue)Model(Kit+"Props/ST_Prop_Statue_Large_01.prefab",group,p,3.8f,stone,t.eulerAngles.y+180);
            else if(shrine) {
                Model(Kit+"Environment/ST_Env_Alter_02.prefab",group,p,2.5f,stone,t.eulerAngles.y);
                Model(Kit+"Props/ST_Prop_Vase_03.prefab",group,p+new Vector3(1.15f,.12f,-.6f),.8f,null);
            }
            else {
                Model(Kit+"Environment/ST_Env_Wall_03.prefab",group,p,2.2f,stone,t.eulerAngles.y);
                Model(Kit+"Props/ST_Prop_Rocks_01.prefab",group,p+new Vector3(1.3f,0,-.8f),.65f,stone);
            }
            Archive(t);count++;
        }
        var old=GameObject.Find("VALLEY_Reclaimed/Reused/Pavilion_Quest");
        if(old){var copy=Object.Instantiate(old);copy.name="Quest_Pavilion";copy.transform.SetParent(root,true);
            var p=new Vector3(176,0,341);p.y=Ground(p)+.15f;copy.transform.position=p;
            foreach(var o in copy.GetComponentsInChildren<ValleyOrigin>(true))Object.DestroyImmediate(o);
            foreach(var r in copy.GetComponentsInChildren<Renderer>()) {
                if(r.sharedMaterial&&r.sharedMaterial.name.Contains("Timber"))r.sharedMaterial=wood;
                else if(r.sharedMaterial&&r.sharedMaterial.name.Contains("Stone"))r.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneMoss.mat");
            }
            Archive(old.transform);
        }
        foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))if(t.name=="Gateway"&&t.root.name=="VALLEY_Reclaimed")Archive(t);
        var test=GameObject.Find("TestCourse");if(test)Archive(test.transform);
        FinishPavilion();AccessSteps();InstanceMaterials();EditorSceneManager.MarkSceneDirty(root.gameObject.scene);AssetDatabase.SaveAssets();EditorSceneManager.SaveOpenScenes();
        return "Replaced "+count+" props; pavilion relocated; obsolete gateway and TestCourse archived";
    }
}
#endif
