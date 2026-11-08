#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

// Package E. All placements are scene-root additions; no source prefab is edited.
public static class LifeAstra
{
    const string Art = "Assets/_Game/Art/Hub/Life/";
    static Transform root;
    static Collider ground;
    static RiverSurfaceSampler water;
    static readonly List<Vector2[]> triangles = new List<Vector2[]>();
    static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
    static readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();
    static readonly List<Bounds> occupied = new List<Bounds>();
    static readonly List<string> notes = new List<string>();
    static Vector2 XZ(Vector3 v) => new Vector2(v.x,v.z);
    public static Bounds BoundsOf(GameObject g)
    {
        // Particle bounds can remain at world origin before simulation and must not resize a prop.
        var rs=g.GetComponentsInChildren<Renderer>().Where(r=>!(r is ParticleSystemRenderer)).ToArray();
        if(rs.Length==0)throw new Exception("No renderers: "+g.name);
        var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;
    }
    static Transform Group(string name,Transform parent)
    {var g=new GameObject(name);g.transform.SetParent(parent,false);return g.transform;}
    static float Ground(Vector3 p)
    {
        if(!ground.Raycast(new Ray(new Vector3(p.x,400,p.z),Vector3.down),out var hit,700))throw new Exception("No terrain: "+p);
        return hit.point.y;
    }
    static GameObject Prefab(string name)
    {
        if(prefabs.TryGetValue(name,out var pf))return pf;
        foreach(var id in AssetDatabase.FindAssets(name+" t:Prefab",new[]{"Assets/_Game/Art/Hub/Kit"}))
        {var path=AssetDatabase.GUIDToAssetPath(id);if(Path.GetFileNameWithoutExtension(path)==name){pf=AssetDatabase.LoadAssetAtPath<GameObject>(path);prefabs[name]=pf;return pf;}}
        throw new Exception("Missing imported prop: "+name);
    }
    static Material Shared(Material source)
    {
        if(!source)throw new Exception("Missing source material");
        if(materials.TryGetValue(source,out var m))return m;
        string path=Art+"M_"+AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source))+".mat";
        m=AssetDatabase.LoadAssetAtPath<Material>(path);
        bool create=!m;
        if(create)m=new Material(source);
        {
            if(!m.shader.name.StartsWith("Universal Render Pipeline") || (m.HasProperty("_BaseMap")&&!m.GetTexture("_BaseMap")))
            {
                var saved=new SerializedObject(source);var envs=saved.FindProperty("m_SavedProperties.m_TexEnvs");Texture tex=null;
                foreach(string key in new[]{"_BaseMap","_BaseColorTexture","_Base","_BaseColorMap","_MainTex","_Albedo"})for(int i=0;i<envs.arraySize;i++){var e=envs.GetArrayElementAtIndex(i);if(e.FindPropertyRelative("first").stringValue==key&&tex==null)tex=e.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;}
                var color=m.HasProperty("_Color")?m.GetColor("_Color"):Color.white;
                m.shader=Shader.Find("Universal Render Pipeline/Lit");m.SetTexture("_BaseMap",tex);m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.12f);
            }
            m.enableInstancing=true;if(create)AssetDatabase.CreateAsset(m,path);else EditorUtility.SetDirty(m);
        }
        materials[source]=m;return m;
    }
    static GameObject Place(string asset,string name,Transform parent,Vector3 bottom,float size,float yaw=0)
    {
        var g=(GameObject)PrefabUtility.InstantiatePrefab(Prefab(asset));
        // Unpack only our new instance so collider simplification cannot affect the source.
        PrefabUtility.UnpackPrefabInstance(g,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        g.name=name;g.transform.SetParent(parent,false);g.transform.rotation=Quaternion.Euler(0,yaw,0);
        var b=BoundsOf(g);float extent=Mathf.Max(b.size.x,b.size.y,b.size.z);
        if(extent<.001f)throw new Exception("Missing or zero-sized mesh: "+asset);
        float scale=size/extent;g.transform.localScale*=scale;
        b=BoundsOf(g);g.transform.position+=bottom-new Vector3(b.center.x,b.min.y,b.center.z);
        foreach(var c in g.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
        foreach(var r in g.GetComponentsInChildren<Renderer>())
        {
            var ms=r.sharedMaterials;
            string fixedMat=asset=="SM_Logs"?"Materials/M_Log":asset=="SM_Floor"?"Materials/M_WoodSurface":asset=="SM_Handrail"?"Materials/M_Handrails":asset=="SM_ThickBeam"?"Materials/M_ThickBeam":new[]{"SM_Box","SM_Spade","SM_Bench","SM_Barrel"}.Contains(asset)?"Materials/M_"+asset.Substring(3):null;
            for(int i=0;i<ms.Length;i++)ms[i]=Shared(fixedMat!=null?AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Kit/SlavicHut/FantasySlavicHut/"+fixedMat+".mat"):ms[i]);r.sharedMaterials=ms;
        }
        // A single local box for sizeable solid props. Small dressing remains nonblocking.
        if(size>.55f&&!asset.Contains("Daisy")&&!asset.Contains("Poppy")&&!asset.Contains("Vine"))
        {
            var local=new Bounds();bool first=true;
            foreach(var r in g.GetComponentsInChildren<Renderer>())
            {var rb=r.localBounds;for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2){var p=g.transform.InverseTransformPoint(r.transform.TransformPoint(rb.center+Vector3.Scale(rb.extents,new Vector3(x,y,z))));if(first){local=new Bounds(p,Vector3.zero);first=false;}else local.Encapsulate(p);}}
            var box=g.AddComponent<BoxCollider>();box.center=local.center;box.size=local.size;
        }
        if(!g.GetComponentInChildren<LODGroup>())
        {var lod=g.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.012f,g.GetComponentsInChildren<Renderer>())});lod.RecalculateBounds();}
        return g;
    }
    static void CachePaths()
    {
        triangles.Clear();var paths=GameObject.Find("VALLEY_Reclaimed/Paths");
        if(!paths)throw new Exception("Cannot validate clearance without Paths");
        foreach(var f in paths.GetComponentsInChildren<MeshFilter>())
        {var vs=f.sharedMesh.vertices;var ts=f.sharedMesh.triangles;for(int i=0;i<ts.Length;i+=3)triangles.Add(new[]{XZ(f.transform.TransformPoint(vs[ts[i]])),XZ(f.transform.TransformPoint(vs[ts[i+1]])),XZ(f.transform.TransformPoint(vs[ts[i+2]]))});}
    }
    static float Segment(Vector2 p,Vector2 a,Vector2 b)
    {var d=b-a;return Vector2.Distance(p,a+d*Mathf.Clamp01(Vector2.Dot(p-a,d)/Mathf.Max(d.sqrMagnitude,.000001f)));}
    static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
    public static float Clearance(Bounds b)
    {
        var p=XZ(b.center);float best=10000;
        foreach(var t in triangles)
        {
            float a=Cross(t[1]-t[0],p-t[0]),c=Cross(t[2]-t[1],p-t[1]),d=Cross(t[0]-t[2],p-t[2]);
            if((a>=0&&c>=0&&d>=0)||(a<=0&&c<=0&&d<=0))return -1;
            best=Mathf.Min(best,Mathf.Min(Segment(p,t[0],t[1]),Mathf.Min(Segment(p,t[1],t[2]),Segment(p,t[2],t[0]))));
        }
        return best-XZ(b.extents).magnitude; // conservative enclosing footprint circle
    }
    static bool Fits(Transform group)
    {
        var b=BoundsOf(group.gameObject);if(Clearance(b)<1.5f)return false;
        foreach(Transform child in group){var cb=BoundsOf(child.gameObject);float wy=water.At(cb.center.x,cb.center.z);if(!float.IsNaN(wy)&&cb.min.y<wy+.08f)return false;}
        foreach(var other in occupied)if(b.Intersects(other))return false;
        return true;
    }
    static Vector3 At(Transform g,float x,float z,float y=0)=>g.position+g.rotation*new Vector3(x,y,z);
    static GameObject Item(Transform g,string asset,string name,float x,float z,float size,float y=-999,float yaw=0)
    {var p=At(g,x,z);p.y=y==-999?Ground(p)+.015f:y;return Place(asset,name,g,p,size,g.eulerAngles.y+yaw);}
    static void Pot(Transform g,float x,float z)
    {var pot=Item(g,"ST_Prop_Vase_01","Clay_flower_pot",x,z,.48f);Item(g,"SM_Daisy","Kitchen_garden_flowers",x,z,.52f,BoundsOf(pot).max.y-.03f);}
    static void Table(Transform g,bool herbs)
    {
        var table=Item(g,"Furniture_table_small",herbs?"Herb_preparation_table":"Supper_table",0,0,1.25f);
        float top=BoundsOf(table).max.y;
        Item(g,"Food_bottle1",herbs?"Infusion_bottle":"Water_bottle",-.32f,0,.28f,top+.015f);
        Item(g,"Food_bottle2","Stoppered_bottle",.28f,.05f,.22f,top+.015f);
        Item(g,"Furniture_chair2","Chair",0,-1.15f,.85f);
    }
    static void Yard(Transform g,string type)
    {
        if(type=="workshop")
        {
            var table=Item(g,"Furniture_table_small","Repair_workbench",0,0,1.65f);
            Item(g,"SM_Spade","Tool_ready_for_work",1.3f,.1f,1.25f);
            Item(g,"SM_Logs","Seasoned_timber_stack",-1.6f,.2f,1.5f);
            Item(g,"SM_Box","Offcuts_crate",.1f,1.25f,.65f);
        }
        else if(type=="herbalist")
        {
            Table(g,true);Item(g,"Furniture_cupboard2","Herbalist_storage_shelves",1.55f,.6f,1.6f);
            Pot(g,-1.3f,.55f);Pot(g,-1.3f,-.35f);Item(g,"storage_basket_small","Gathered_herbs",1.2f,-1f,.55f);
        }
        else if(type=="stilt")
        {
            Item(g,"storage_basket","Fishing_creel",-.8f,0,.7f);Item(g,"SM_Box","Catch_crate",.8f,.2f,.65f);
            Item(g,"SM_Bench","Net_mending_bench",0,1.25f,1.6f);Cord(g,new Vector3(-.7f,.1f,-1),false);
            Cord(g,new Vector3(1.2f,.1f,-.9f),true);
        }
        else
        {
            Table(g,false);Item(g,"SM_Logs","Dry_firewood",1.4f,.4f,1.15f);Pot(g,-1.25f,.35f);
            Item(g,"storage_basket_small","Household_storage",1.25f,-.9f,.55f);
        }
        var lamp=Item(g,"SM_LightSet_Baloon","Steady_lantern",-1.6f,1.65f,.65f);
        // Lantern rests on a crate, without animated/flickering light scripts.
        var baseBox=Item(g,"SM_Box","Lantern_stand",-1.6f,1.65f,.55f);
        lamp.transform.position+=Vector3.up*(BoundsOf(baseBox).max.y-BoundsOf(lamp).min.y+.015f);
    }
    // No appropriate stylized fishing-net asset exists in the searched library. Small shared tube meshes,
    // not a wall/fence substitute, supply a coiled rope and a laid-out hand-knotted net.
    static void Cord(Transform group,Vector3 offset,bool net)
    {
        string path=Art+(net?"MendingNet":"RopeCoil")+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh)
        {
            var vertices=new List<Vector3>();var indices=new List<int>();
            Action<Vector3,Vector3> line=(a,b)=>{var axis=(b-a).normalized;var u=Vector3.Cross(axis,Vector3.up).normalized;if(u.sqrMagnitude<.1f)u=Vector3.right;var v=Vector3.Cross(axis,u);int start=vertices.Count;
                for(int end=0;end<2;end++)for(int j=0;j<5;j++){float angle=j*Mathf.PI*2/5;vertices.Add((end==0?a:b)+(u*Mathf.Cos(angle)+v*Mathf.Sin(angle))*.012f);}
                for(int j=0;j<5;j++){int k=(j+1)%5;indices.AddRange(new[]{start+j,start+k,start+5+j,start+k,start+5+k,start+5+j});}};
            if(net){for(int i=0;i<9;i++){float f=i*.12f;line(new Vector3(f,0,0),new Vector3(f,0,1.25f));line(new Vector3(0,0,f*1.3f),new Vector3(.96f,0,f*1.3f));}}
            else for(int i=0;i<160;i++){float a=i*.16f,b=(i+1)*.16f,ra=.16f+i*.0015f,rb=ra+.0015f;line(new Vector3(Mathf.Cos(a)*ra,0,Mathf.Sin(a)*ra),new Vector3(Mathf.Cos(b)*rb,0,Mathf.Sin(b)*rb));}
            mesh=new Mesh{name=net?"MendingNet":"RopeCoil"};mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);
        }
        var g=Group(net?"Fishing_net_drying":"Coiled_mooring_rope",group);var p=At(group,offset.x,offset.z);p.y=Ground(p)+.04f;g.position=p;g.rotation=group.rotation;
        g.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        g.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Shared(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Village/Materials/Astra_M_WoodSurface.mat"));
    }
    static void House(Transform h)
    {
        string type=h.name.Contains("Workshop")?"workshop":h.name.Contains("Herbalist")?"herbalist":h.name.Contains("Stilt")?"stilt":h.name.Contains("Tree")?"tree":"cottage";
        var g=Group(h.name+"_"+type,root);g.rotation=h.rotation;
        // Try authored side-yard layouts; never use the door approach or scatter individual rejects.
        bool accepted=false;
        foreach(var offset in new[]{new Vector3(7,0,0),new Vector3(-7,0,0),new Vector3(7,0,5),new Vector3(-7,0,5),new Vector3(0,0,9),new Vector3(9,0,-4),new Vector3(-9,0,-4),new Vector3(5,0,8),new Vector3(-5,0,8),new Vector3(9,0,3),new Vector3(-9,0,3)})
        {
            g.position=h.position+h.rotation*offset;Yard(g,type);
            if(Fits(g)){accepted=true;occupied.Add(BoundsOf(g.gameObject));break;}
            // Rejected NEW previews only; never deletes prior scene work.
            foreach(Transform child in g.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
        }
        if(!accepted)
        {
            // Narrow plots get a purposeful doorstep station instead of a forced full yard.
            foreach(var offset in new[]{new Vector3(4.8f,0,0),new Vector3(-4.8f,0,0),new Vector3(4,0,-5),new Vector3(-4,0,-5),new Vector3(4,0,5),new Vector3(-4,0,5),new Vector3(0,0,6),new Vector3(6,0,3),new Vector3(-6,0,3),new Vector3(4.5f,0,2),new Vector3(-4.5f,0,2),new Vector3(5,0,-2),new Vector3(-5,0,-2)})
            {
                g.position=h.position+h.rotation*offset;
                var crate=Item(g,"SM_Box",type=="herbalist"?"Herb_delivery_box":"Household_storage",0,0,.55f);
                Item(g,type=="herbalist"?"Food_bottle1":"SM_LightSet_Baloon",type=="herbalist"?"Herbal_tincture":"Doorstep_lantern",0,0,.35f,BoundsOf(crate).max.y+.01f);
                Pot(g,.8f,0);
                if(Fits(g)){accepted=true;occupied.Add(BoundsOf(g.gameObject));notes.Add("Compact doorstep: "+h.name);break;}
                foreach(Transform child in g.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
            }
            if(!accepted)
            {
                foreach(var offset in new[]{new Vector3(3.6f,0,0),new Vector3(-3.6f,0,0),new Vector3(3.6f,0,1.5f),new Vector3(-3.6f,0,1.5f)})
                {
                    g.position=h.position+h.rotation*offset;var box=Item(g,"SM_Box","Evening_delivery_box",0,0,.5f);
                    Item(g,"SM_LightSet_Baloon","Delivery_lantern",0,0,.35f,BoundsOf(box).max.y+.01f);
                    if(Fits(g)){accepted=true;occupied.Add(BoundsOf(g.gameObject));notes.Add("Delivery station: "+h.name);break;}
                    foreach(Transform child in g.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
                }
                if(!accepted){notes.Add("No clear yard or doorstep for "+h.name);Object.DestroyImmediate(g.gameObject);}
            }
        }
        else notes.Add("Yard: "+h.name+" at "+g.position);
        if(type=="tree"||type=="workshop"||type=="stilt")Interior(h,type);
        else notes.Add("Closed doors: no forced interior in "+h.name);
    }
    static void Interior(Transform h,string type)
    {
        var floor=h.GetComponentsInChildren<Renderer>().FirstOrDefault(r=>r.name=="SM_Floor_LOD0");if(!floor)return;
        var g=Group(h.name+"_Accessible_Interior",root);g.position=h.position;g.rotation=h.rotation;
        float y=floor.bounds.max.y+.02f;
        if(type=="tree")
        {
            Item(g,"Furniture_table_small","Compact_reading_table",-1.7f,-.6f,.95f,y);
            Item(g,"Furniture_chair2","Reading_chair",-.6f,-.6f,.8f,y);
            Item(g,"Furniture_bed","Daybed",-1.2f,-1.75f,1.6f,y);
            Item(g,"SM_LightSet_Baloon","Hanging_decor",-2.7f,-1.9f,.5f,y+1.6f);
        }
        else if(type=="stilt")
        {
            Item(g,"storage_basket_small","Fishing_basket",-1.2f,-2.7f,.6f,y);
            Item(g,"SM_Box","Fishing_tackle",1.2f,-2.7f,.65f,y);
            Item(g,"Furniture_bed","River_daybed",-1.15f,.2f,1.8f,y);
        }
        else
        {
            var table=Item(g,"Furniture_table_small","Interior_workbench",0,.65f,1.3f,y);
            Item(g,"SM_Box","Sorted_parts",0,.65f,.3f,BoundsOf(table).max.y+.01f);
        }
    }
    [MenuItem("Tools/Reliquary/Life/Build Package E")]
    public static void Build()
    {
        if(EditorApplication.isPlaying)throw new Exception("Stop Play first");
        ground=GameObject.Find("ground").GetComponent<Collider>();CachePaths();
        water=new RiverSurfaceSampler(GameObject.Find("HUB_KeepersCourt/Water/RiverSurface").GetComponent<MeshFilter>());
        foreach(var name in new[]{"Furniture_bed","Furniture_chair2","Furniture_cupboard2","Furniture_table_small","SM_Logs","SM_Box","SM_Bench","SM_Floor","SM_Spade","SM_Daisy","SM_LightSet_Baloon"})
        foreach(var mf in Prefab(name).GetComponentsInChildren<MeshFilter>())if(!mf.sharedMesh)throw new Exception("Missing mesh dependency: "+name);
        Directory.CreateDirectory(Art);AssetDatabase.Refresh();notes.Clear();occupied.Clear();materials.Clear();
        var old=GameObject.Find("LIFE_Astra");if(old){RestoreEncroachment();old.name="_Archive_LIFE_"+DateTime.Now.ToString("yyyyMMdd_HHmmss");old.SetActive(false);}
        var houses=Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).Where(t=>t.name.StartsWith("House_")).OrderBy(t=>t.name,StringComparer.Ordinal).ToArray();
        // Existing geometry participates in placement rejection, including vegetation and prior packages.
        foreach(var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            if(r.enabled&&r.bounds.size.y>.15f&&r.bounds.size.x<40&&r.bounds.size.z<40)occupied.Add(r.bounds);
        root=Group("LIFE_Astra",null);foreach(var h in houses)House(h);
        Fishing();
        Feature("Market_street_supper",new Vector3(82,0,361),15,"cottage");
        Shrine();
        ApproachLights();
        MarketBoundary();
        Physics.SyncTransforms();AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(root.gameObject.scene);EditorSceneManager.SaveOpenScenes();
        Directory.CreateDirectory("Docs/Hub/Overnight/diagnostics");File.WriteAllLines("Docs/Hub/Overnight/diagnostics/E_placement.txt",notes);
        Debug.Log("LIFE built: "+root.childCount+" purposeful groups for "+houses.Length+" houses. "+Validate());
    }
    static void Feature(string name,Vector3 p,float yaw,string type)
    {
        var g=Group(name,root);g.position=p;g.rotation=Quaternion.Euler(0,yaw,0);Yard(g,type);
        if(Fits(g)){occupied.Add(BoundsOf(g.gameObject));notes.Add(name+" placed");}
        else{notes.Add(name+" rejected: route or existing geometry");Object.DestroyImmediate(g.gameObject);}
    }
    static void Fishing()
    {
        var dock=GameObject.Find("RIVER_Astra/Jetty_V3");float deckY=BoundsOf(dock).max.y;
        var g=Group("Fishing_spot_dock_extension",root);g.position=new Vector3(171.91f,deckY,303.5f);
        var deck=Place("SM_Floor","Timber_working_deck",g,g.position,3.4f);
        deck.transform.position+=Vector3.up*(deckY-BoundsOf(deck).max.y);
        var db=BoundsOf(deck); // Ground-raycast piles carry the platform to the river bed.
        foreach(float x in new[]{db.min.x+.18f,db.max.x-.18f})foreach(float z in new[]{db.min.z+.18f,db.max.z-.18f})
        {float gy=Ground(new Vector3(x,0,z));var post=Place("SM_ThickBeam","Grounded_dock_pile",g,new Vector3(x,gy-.12f,z),db.min.y-gy+.12f);
            var pb=BoundsOf(post);if(pb.size.x>pb.size.y)post.transform.Rotate(0,0,90,Space.World);else if(pb.size.z>pb.size.y)post.transform.Rotate(90,0,0,Space.World);
            pb=BoundsOf(post);post.transform.position+=new Vector3(x,gy-.12f,z)-new Vector3(pb.center.x,pb.min.y,pb.center.z);}
        Item(g,"storage_basket_small","Catch_basket",-.9f,.4f,.55f,deckY+.015f);
        var crate=Item(g,"SM_Box","Fishing_tackle_crate",.9f,.7f,.55f,deckY+.015f);
        Item(g,"Furniture_chair1","Fishing_stool",-.9f,-.6f,.45f,deckY+.015f);
        Cord(g,new Vector3(0,0,.8f),false);Cord(g,new Vector3(-.25f,0,-1.2f),true);
        foreach(Transform t in g)if(t.name.StartsWith("Fishing_net")||t.name.StartsWith("Coiled_")){var p=t.position;p.y=deckY+.04f;t.position=p;}
        Item(g,"SM_LightSet_Baloon","Dock_lantern",.9f,.7f,.42f,BoundsOf(crate).max.y+.01f);
        notes.Add("Fishing deck joined to existing RIVER_Astra jetty; terrain-raycast piles, deck-supported props");
    }
    static void Shrine()
    {
        foreach(var p in new[]{new Vector3(126,0,355),new Vector3(130,0,354),new Vector3(146,0,355),new Vector3(150,0,357)})
        {
            var g=Group("Temple_approach_offerings",root);g.position=p;
            var table=Item(g,"SM_Box","Offering_stand",0,0,.7f);float y=BoundsOf(table).max.y;
            Item(g,"ST_Prop_Candles_01","Steady_offering_candles",-.15f,0,.25f,y+.01f);
            Item(g,"ST_Prop_Vase_01","Flower_offering_vase",.2f,0,.25f,y+.01f);
            Item(g,"SM_Daisy","Flower_offerings",.2f,0,.3f,y+.25f);
            Item(g,"SM_LightSet_Baloon","Approach_lantern",.9f,0,.7f);
            if(Fits(g)){occupied.Add(BoundsOf(g.gameObject));}else{notes.Add("Temple offering rejected at "+p);Object.DestroyImmediate(g.gameObject);}
        }
    }
    static void ApproachLights()
    {
        foreach(var p in new[]{new Vector3(156,0,350),new Vector3(161,0,354),new Vector3(164,0,358),new Vector3(124,0,354),new Vector3(123,0,359)})
        {
            var g=Group("Temple_approach_lantern",root);g.position=p;
            var baseBox=Item(g,"SM_Box","Timber_lantern_base",0,0,.6f);
            Item(g,"SM_LightSet_Baloon","Steady_wayfinding_lantern",0,0,.8f,BoundsOf(baseBox).max.y+.01f);
            if(Fits(g)){occupied.Add(BoundsOf(g.gameObject));notes.Add("Approach lantern: "+p);}
            else Object.DestroyImmediate(g.gameObject);
        }
    }
    static void MarketBoundary()
    {
        foreach(var p in new[]{new Vector3(77,0,362),new Vector3(77,0,366),new Vector3(84,0,368),new Vector3(80,0,369),new Vector3(85,0,374),new Vector3(90,0,377),new Vector3(80,0,356)})
        {
            var g=Group("Market_garden_boundary",root);g.position=p;
            Item(g,"SM_Handrail","Low_garden_fence",0,.8f,1.8f);
            Item(g,"SM_Barrel","Rainwater_barrel",-.6f,-.4f,.85f);
            Item(g,"ST_Prop_Banner_03","Market_cloth_standard",1.1f,.7f,1.8f);
            Pot(g,.6f,-.5f);
            if(Fits(g)){occupied.Add(BoundsOf(g.gameObject));notes.Add("Market garden fence, barrel and cloth: "+p);return;}
            Object.DestroyImmediate(g.gameObject);
        }
        notes.Add("Market garden boundary rejected");
    }
    public static string Validate()
    {
        CachePaths();var life=GameObject.Find("LIFE_Astra");if(!life)return "FAIL missing root";
        int missing=0,path=0,overlaps=0,instancing=0;var detail=new List<string>();
        foreach(var mf in life.GetComponentsInChildren<MeshFilter>())if(!mf.sharedMesh)missing++;
        foreach(var r in life.GetComponentsInChildren<Renderer>())foreach(var m in r.sharedMaterials){if(!m||!m.shader||!m.shader.isSupported)missing++;else if(!m.enableInstancing)instancing++;}
        foreach(Transform g in life.transform)
        {
            if(!g.gameObject.activeSelf)continue;
            if(!g.name.EndsWith("_Accessible_Interior")&&Clearance(BoundsOf(g.gameObject))<1.5f)path++;
            var items=g.Cast<Transform>().ToArray();
            for(int i=0;i<items.Length;i++)for(int j=i+1;j<items.Length;j++)
            {var a=BoundsOf(items[i].gameObject);var b=BoundsOf(items[j].gameObject);a.Expand(-.04f);b.Expand(-.04f);if(a.Intersects(b)){overlaps++;detail.Add(g.name+": "+items[i].name+" / "+items[j].name);}}
        }
        string report="groups="+life.transform.childCount+", missing meshes/materials="+missing+", path-clearance failures="+path+", prop bounds overlaps="+overlaps+", non-instanced material slots="+instancing+", renderers="+life.GetComponentsInChildren<Renderer>().Length+"\n"+string.Join("\n",detail);
        File.WriteAllText("Docs/Hub/Overnight/diagnostics/E_validation.txt",report);return report;
    }
    // Protect individual vignettes, not one valley-wide bounding box. Reversible vegetation archive.
    public static int KeepClear()
    {
        var life=GameObject.Find("LIFE_Astra");var valley=GameObject.Find("VALLEY_Reclaimed");if(!life||!valley)return 0;
        var zones=new List<Bounds>();foreach(Transform t in life.transform)if(t.gameObject.activeSelf&&!t.name.EndsWith("_Accessible_Interior")){var b=BoundsOf(t.gameObject);b.Expand(new Vector3(.8f,1,.8f));zones.Add(b);}
        Transform archive=life.transform.Find("_Archive_Generated_Encroachment");int count=0;
        foreach(string name in new[]{"Vegetation","CliffRocks","Ruins"})
        {var group=valley.transform.Find(name);if(!group)continue;
            var candidates=new HashSet<Transform>();
            foreach(var lod in group.GetComponentsInChildren<LODGroup>())candidates.Add(lod.transform);
            foreach(var renderer in group.GetComponentsInChildren<Renderer>())if(!renderer.GetComponentInParent<LODGroup>())candidates.Add(renderer.transform);
            foreach(Transform t in candidates)
            {var rs=t.GetComponentsInChildren<Renderer>();if(rs.Length==0)continue;var b=BoundsOf(t.gameObject);
                if(zones.Any(z=>z.Intersects(b))){if(!archive){archive=Group("_Archive_Generated_Encroachment",life.transform);archive.gameObject.SetActive(false);}
                    string parentPath=t.parent.name;for(var a=t.parent.parent;a;a=a.parent)parentPath=a.name+"/"+parentPath;
                    string key=parentPath.Replace('/','|');var savedParent=archive.Find(key);if(!savedParent)savedParent=Group(key,archive);
                    t.SetParent(savedParent,true);count++;}}
        }
        return count;
    }
    public static int RestoreEncroachment()
    {
        var life=GameObject.Find("LIFE_Astra");if(!life)return 0;var archive=life.transform.Find("_Archive_Generated_Encroachment");if(!archive)return 0;
        int n=0;foreach(Transform saved in archive)
        {var parent=GameObject.Find(saved.name.Replace('|','/'));if(!parent)continue;
            foreach(Transform child in saved.Cast<Transform>().ToArray()){child.SetParent(parent.transform,true);n++;}}
        return n;
    }
    [MenuItem("Tools/Reliquary/Life/Archive Package E")]
    public static void Remove()
    {
        if(EditorApplication.isPlaying)throw new Exception("Stop Play first");RestoreEncroachment();var life=GameObject.Find("LIFE_Astra");if(!life)return;
        life.name="_Archive_LIFE_"+DateTime.Now.ToString("yyyyMMdd_HHmmss");life.SetActive(false);EditorSceneManager.SaveOpenScenes();
    }
    public static void Shots(string phase)
    {
        ground=GameObject.Find("ground").GetComponent<Collider>();ShaderUtil.allowAsyncCompilation=false;
        HubShots.OutputDir="Docs/Hub/Overnight/shots";
        var eyes=new[]{new Vector3(78,0,350),new Vector3(147,0,311),new Vector3(169,0,306),new Vector3(122,0,210),new Vector3(158,0,347)};
        var targets=new[]{new Vector3(73,61,355),new Vector3(142.25f,61.8f,310.78f),new Vector3(171.6f,55.7f,303.5f),new Vector3(119,63.8f,207),new Vector3(153,61.7f,355)};
        for(int i=0;i<5;i++)
        {var p=eyes[i];p.y=Ground(p)+1.7f;if(i==2)p.y=BoundsOf(GameObject.Find("RIVER_Astra/Jetty_V3")).max.y+1.7f;if(i==3)p.y=64.7f;
            string jpg=HubShots.Shoot("E_"+(i+1)+"_"+phase,p,targets[i],65,1280,720);
            var tex=new Texture2D(2,2);tex.LoadImage(File.ReadAllBytes(jpg));File.WriteAllBytes(Path.ChangeExtension(jpg,"png"),tex.EncodeToPNG());Object.DestroyImmediate(tex);}
    }
}
#endif
