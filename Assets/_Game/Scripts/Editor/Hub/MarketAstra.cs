#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Package C: additive masonry and imported market furniture. Original floor and material stay intact.
public static class MarketAstra
{
    const string Dir = "Assets/_Game/Art/Hub/Market/";
    static readonly Vector3 Centre = new Vector3(103, 0, 349);
    static Transform root;
    static Collider ground;
    static Material stone;
    static float top;
    static Vector3 Radial(float angle, float radius, float y)
    { float a = angle * Mathf.Deg2Rad; return Centre + new Vector3(Mathf.Sin(a)*radius,y,Mathf.Cos(a)*radius); }
    static float Ground(Vector3 p)
    {
        if (!ground.Raycast(new Ray(new Vector3(p.x,400,p.z),Vector3.down),out var h,700))
            throw new InvalidOperationException("No ground under market at " + p);
        return h.point.y;
    }
    static Transform Group(string n, Transform parent)
    { var g = new GameObject(n); g.transform.SetParent(parent,false); return g.transform; }
    static Bounds BoundsOf(GameObject g)
    { var rs=g.GetComponentsInChildren<Renderer>(); if(rs.Length==0) throw new Exception("No renderer: "+g.name); var b=rs[0].bounds; foreach(var r in rs)b.Encapsulate(r.bounds);return b; }
    static GameObject Prefab(string name)
    {
        foreach(var id in AssetDatabase.FindAssets(name+" t:Prefab",new[]{"Assets/_Game/Art/Hub/Kit"}))
        { var p=AssetDatabase.GUIDToAssetPath(id);if(Path.GetFileNameWithoutExtension(p)==name)return AssetDatabase.LoadAssetAtPath<GameObject>(p); }
        throw new Exception("Required imported prefab missing: "+name);
    }
    static GameObject Place(string asset,string name,Transform parent,Vector3 bottom,float scale,float yaw)
    {
        var g=(GameObject)PrefabUtility.InstantiatePrefab(Prefab(asset));g.name=name;g.transform.SetParent(parent,false);
        g.transform.localScale=Vector3.one*scale;g.transform.rotation=Quaternion.Euler(0,yaw,0);
        var b=BoundsOf(g);g.transform.position+=bottom-new Vector3(b.center.x,b.min.y,b.center.z);
        return g;
    }
    static GameObject Box(string name,Transform parent,Vector3 p,Vector3 size,float yaw=0)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent,true);
        g.transform.SetPositionAndRotation(p,Quaternion.Euler(0,yaw,0));g.transform.localScale=size;
        g.GetComponent<Renderer>().sharedMaterial=stone;return g;
    }
    static void Quad(List<Vector3> v,List<int> t,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
    {int i=v.Count;v.AddRange(new[]{a,b,c,d});t.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});}
    static void MeshObject(string name,Transform parent,List<Vector3> v,List<int> t)
    {
        var mesh=new Mesh{name=name};mesh.SetVertices(v);mesh.SetTriangles(t,0);
        var uv=new Vector2[v.Count];for(int i=0;i<v.Count;i++)uv[i]=new Vector2(v[i].x*.25f,v[i].z*.25f+v[i].y*.25f);
        mesh.uv=uv;mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(Dir+name+".asset"));
        var g=Group(name,parent).gameObject;g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=stone;
        g.AddComponent<MeshCollider>().sharedMesh=mesh;
    }
    static void Foundation()
    {
        var v=new List<Vector3>();var t=new List<int>();
        // Staggered curved ashlar courses. Their feet extend beneath the actual ground, never into a void.
        for(int row=0;row<3;row++)for(int i=0;i<96;i++)
        {
            float a=(i+(row%2)*.5f)*3.75f+.035f,b=a+3.68f;
            float hi=top-.08f-row*.58f,lo=hi-.565f;
            if(row==2)lo=Mathf.Min(lo,Mathf.Min(Ground(Radial(a,16.7f,0)),Ground(Radial(b,16.7f,0)))-.3f);
            float ro=16.69f+row*.045f,ri=15.95f;
            var ao=Radial(a,ro,lo);var bo=Radial(b,ro,lo);var at=Radial(a,ro,hi);var bt=Radial(b,ro,hi);
            var ai=Radial(a,ri,hi);var bi=Radial(b,ri,hi);
            Quad(v,t,ao,at,bt,bo);Quad(v,t,at,ai,bi,bt);
            Quad(v,t,ao,Radial(a,ri,lo),ai,at);Quad(v,t,bo,bt,bi,Radial(b,ri,lo));
        }
        for(int i=0;i<t.Count;i+=3){int swap=t[i+1];t[i+1]=t[i+2];t[i+2]=swap;}
        MeshObject("Curved_Ashlar_Foundation",root,v,t);
    }
    static void Entrance(float angle)
    {
        var group=Group("Entrance_"+angle,root); var dir=Quaternion.Euler(0,angle,0)*Vector3.forward;
        var right=Quaternion.Euler(0,angle,0)*Vector3.right;
        float landingGround=Ground(Radial(angle,20.5f,0));float bottom=landingGround+.10f;
        int count=Mathf.Max(1,Mathf.CeilToInt((top-bottom)/.19f));float rise=(top-bottom)/count;
        float run=3.7f/count;
        for(int i=0;i<count;i++)
        {
            float y=top-i*rise;float radius=16.25f+(i+.5f)*run;
            float baseY=Ground(Radial(angle,radius,0))-.25f;
            Box("Tread_"+i,group,Radial(angle,radius,(y+baseY)/2),new Vector3(6,y-baseY,run+.012f),angle);
        }
        // Low stepped cheeks frame the stairs without narrowing the six-metre route.
        for(int side=-1;side<=1;side+=2)for(int i=0;i<count;i++)
        {
            float radius=16.25f+(i+.5f)*run,y=top-i*rise+.16f;
            var p=Radial(angle,radius,0)+right*(side*3.25f);float gy=Ground(p)-.2f;
            p.y=(gy+y)/2;Box("Stair_cheek",group,p,new Vector3(.48f,y-gy,run+.015f),angle);
        }
        var v=new List<Vector3>();var t=new List<int>(); const int rows=16;
        for(int i=0;i<rows;i++)for(int col=0;col<12;col++)
        {
            Vector3[] q=new Vector3[4];int n=0;
            foreach(var ix in new[]{i,i+1})foreach(var side in new[]{col,col+1})
            {float f=ix/(float)rows;var p=Radial(angle,19.95f+4.0f*f,0)+right*(-3+side*.5f);float gy=Ground(p);p.y=Mathf.Max(gy+.045f,Mathf.Lerp(bottom+rise,gy+.045f,Mathf.SmoothStep(0,1,f)));q[n++]=p;}
            Quad(v,t,q[0],q[2],q[3],q[1]);
        }
        MeshObject("Grounded_Approach_"+angle,group,v,t);
    }
    static void ConvertImportedMaterials()
    {
        foreach(var folder in new[]{"Assets/_Game/Art/Hub/Kit/MarketWoodC","Assets/_Game/Art/Hub/Kit/MarketGoodsC"})
        foreach(var id in AssetDatabase.FindAssets("t:Material",new[]{folder}))
        {
            var m=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id));
            if(m.shader.name=="Universal Render Pipeline/Lit")continue;
            var tex=m.HasProperty("_Base")?m.GetTexture("_Base"):(m.HasProperty("_MainTex")?m.GetTexture("_MainTex"):null);
            var color=m.HasProperty("_Color")?m.GetColor("_Color"):Color.white;
            m.shader=Shader.Find("Universal Render Pipeline/Lit");m.SetTexture("_BaseMap",tex);m.SetColor("_BaseColor",color);
            m.SetFloat("_Smoothness",.12f);m.enableInstancing=true;EditorUtility.SetDirty(m);
        }
    }
    static void Dress()
    {
        var stalls=Group("Wooden_Stalls",root);
        for(int i=0;i<4;i++)
        {
            float angle=45+i*90;var pos=Radial(angle,11.3f,top+.025f);float yaw=angle;
            var booth=Group(new[]{"Produce","Herbalist","Pottery","Provisions"}[i],stalls);
            Place(i%2==0?"SM_ExteriorSet_BigWoodStall":"SM_ExteriorSet_SmallWoodStall","Roofed_timber_stall",booth,pos,.78f,yaw);
            var front=Radial(angle,8.7f,top+.025f);
            var table=Place("Furniture_table_small","Display_counter",booth,front,1f,yaw+90);
            float tableTop=BoundsOf(table).max.y;
            var right=Quaternion.Euler(0,yaw,0)*Vector3.right;
            for(int j=0;j<3;j++)
            {
                string item=i==0?(j==0?"Food_corn":"Food_apple"):i==1?(j%2==0?"Food_bottle1":"Food_bottle2"):"ST_Prop_Vase_0"+(1+j%2);
                var p=front+right*((j-1)*.46f);p.y=tableTop+.015f;
                Place(item,"Goods_"+j,booth,p,i<2?1.35f:.55f,yaw+j*25);
            }
            var basket=pos+right*2f;basket.y=top+.025f;
            Place("storage_basket_small","Woven_basket",booth,basket,1.2f,angle);
            Place("storage_bag_carrot","Produce_sack",booth,basket+right*.85f,0.75f,angle+30);
            Place("SM_LightSet_Baloon","Lantern",booth,pos+right*1.2f+Vector3.up*1.7f,.45f,yaw);
            if(i==3)
            {
                var tool=Place("SM_Spade","Garden_tool_display",booth,pos-right*1.6f,.8f,yaw);
                var toolMat=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Kit/SlavicHut/FantasySlavicHut/Meshes/Props/Materials/MI_Spade.mat");
                foreach(var r in tool.GetComponentsInChildren<Renderer>())r.sharedMaterial=toolMat;
            }
        }
        var seating=Group("Seating",root);
        foreach(float a in new[]{20f,160f,200f,340f})
        {
            var bench=Place("SM_Bench","Timber_bench",seating,Radial(a,13.6f,top+.025f),1f,a);
            var bm=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Kit/SlavicHut/FantasySlavicHut/Meshes/Props/Materials/MI_Bench.mat");
            foreach(var r in bench.GetComponentsInChildren<Renderer>())r.sharedMaterial=bm;
        }
        var shrine=Group("Ceremonial_Relic",root);
        var dais=Place("ST_Env_Alter_03","Ceremonial_dais",shrine,Radial(0,0,top+.02f),.6f,0);
        var altar=Place("ST_Env_PillarCap_01","Carved_stone_pedestal",shrine,Radial(0,0,BoundsOf(dais).max.y),1f,0);
        foreach(var obj in new[]{dais,altar})foreach(var r in obj.GetComponentsInChildren<Renderer>())r.sharedMaterial=stone;
        var gem=Place("ST_Prop_Gem_01","Quiet_cyan_relic",shrine,Radial(0,0,BoundsOf(altar).max.y+.015f),2.8f,0);
        var glow=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Market_Cyan_Relic"};
        glow.SetColor("_BaseColor",new Color(.12f,.5f,.48f));glow.EnableKeyword("_EMISSION");glow.SetColor("_EmissionColor",new Color(.08f,.55f,.6f)*1.3f);glow.SetFloat("_Smoothness",.35f);
        AssetDatabase.CreateAsset(glow,AssetDatabase.GenerateUniqueAssetPath(Dir+"Market_Cyan_Relic.mat"));
        foreach(var r in gem.GetComponentsInChildren<Renderer>())r.sharedMaterial=glow;
    }
    [MenuItem("Tools/Reliquary/Market/Build Package C")]
    public static void Build()
    {
        if(EditorApplication.isPlaying)throw new Exception("Stop Play before building market.");
        if(GameObject.Find("MARKET_Astra"))throw new Exception("Market already exists; use scene backup to undo before rebuilding.");
        // Validate dependencies before changing scene objects.
        foreach(var n in new[]{"SM_ExteriorSet_BigWoodStall","SM_ExteriorSet_SmallWoodStall","Furniture_table_small","storage_basket_small","storage_bag_carrot","SM_LightSet_Baloon","SM_Bench","ST_Env_Alter_03","ST_Env_PillarCap_01","ST_Prop_Gem_01","Food_corn","Food_apple","Food_bottle1","Food_bottle2","ST_Prop_Vase_01","ST_Prop_Vase_02"})
        {var prefab=Prefab(n);foreach(var mf in prefab.GetComponentsInChildren<MeshFilter>())if(!mf.sharedMesh)throw new Exception("Missing mesh: "+n);}
        Directory.CreateDirectory(Dir);AssetDatabase.Refresh();ConvertImportedMaterials();
        ground=GameObject.Find("ground").GetComponent<Collider>();stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneCarved.mat");
        root=Group("MARKET_Astra",null);var archive=Group("_Archive_C_Primitives",root);
        foreach(var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        if((tr.name.StartsWith("stall_")&&tr.parent&&tr.parent.name=="Buildings"&&Vector2.Distance(new Vector2(tr.position.x,tr.position.z),new Vector2(103,349))<16)||tr.name=="RingRamps"||tr.name=="FountainRim"||tr.name=="FountainWater"||(tr.name=="ST_Prop_Statue_02"&&tr.parent&&tr.parent.name=="Reused"))tr.SetParent(archive,true);
        archive.gameObject.SetActive(false);
        var ring=GameObject.Find("circle_brick");ring.transform.SetParent(root,true);ring.transform.position-=Vector3.up*.65f;
        top=ring.GetComponentInChildren<Renderer>().bounds.max.y;
        Physics.SyncTransforms();Foundation();foreach(float a in new[]{0f,90f,180f,270f})Entrance(a);Dress();
        Physics.SyncTransforms();AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(root.gameObject.scene);EditorSceneManager.SaveOpenScenes();
        Debug.Log("Market C built. Floor top="+top+"; original mesh/material retained.");
    }
    // Keep the first review reversible while applying the inspected geometry/material corrections.
    public static void Polish()
    {
        root=GameObject.Find("MARKET_Astra").transform;
        if(root.Find("_Archive_C_FirstReview"))throw new Exception("Review corrections already applied.");
        var archive=Group("_Archive_C_FirstReview",root);
        var move=new List<Transform>();foreach(Transform child in root)
            if(child.name=="Curved_Ashlar_Foundation"||child.name.StartsWith("Entrance_")||child.name=="Wooden_Stalls"||child.name=="Seating"||child.name=="Ceremonial_Relic")move.Add(child);
        foreach(var child in move)child.SetParent(archive,true);archive.gameObject.SetActive(false);
        ground=GameObject.Find("ground").GetComponent<Collider>();stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneCarved.mat");
        top=GameObject.Find("circle_brick").GetComponentInChildren<Renderer>().bounds.max.y;
        Foundation();foreach(float a in new[]{0f,90f,180f,270f})Entrance(a);Dress();
        Physics.SyncTransforms();AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(root.gameObject.scene);EditorSceneManager.SaveOpenScenes();
    }
}
#endif
