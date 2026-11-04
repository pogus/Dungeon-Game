#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

// Deliberate scene recipes, applied area by area and reviewed in renders. Never scatters.
public static class PlacementH2
{
    const string Dir = "Docs/Hub/Overnight/shots/H2";
    static Transform Life => GameObject.Find("LIFE_Astra").transform;
    static Transform ArchiveRoot {
        get { var s=EditorSceneManager.GetActiveScene();var g=s.GetRootGameObjects().FirstOrDefault(x=>x.name=="_Archive_H2");if(!g){g=new GameObject("_Archive_H2");g.SetActive(false);}return g.transform; }
    }
    static string PathOf(Transform t) => t.parent ? PathOf(t.parent)+"/"+t.name:t.name;
    static void Note(string s) { Directory.CreateDirectory("Docs/Hub/Overnight/diagnostics");File.AppendAllText("Docs/Hub/Overnight/diagnostics/H2_changes.txt",s+"\n"); }
    public static void Archive(Transform t) {if(!t)return; Note("ARCHIVE "+PathOf(t)+" at "+t.position);Undo.SetTransformParent(t,ArchiveRoot,"H2 archive");}
    static Transform Group(string name, Transform parent) {var old=parent.Find(name);if(old)Archive(old);var g=new GameObject(name);Undo.RegisterCreatedObjectUndo(g,"H2 scene");g.transform.SetParent(parent,false);return g.transform;}
    public static Bounds Bounds(Transform t) => PlacementH.BoundsOf(t);
    static Transform House(int id) => PlacementH.House(id);
    static float Floor(Transform h) {var r=h.GetComponentsInChildren<Renderer>().First(x=>x.name=="SM_Floor_LOD0");return r.bounds.max.y;}
    static float Ground(Vector3 p) {var c=GameObject.Find("ground").GetComponent<MeshCollider>();if(!c.Raycast(new Ray(new Vector3(p.x,400,p.z),Vector3.down),out var hit,700))throw new Exception("No ground "+p);return hit.point.y;}
    static Vector3 Local(Transform h,float x,float z,float y) {var p=h.position+h.rotation*new Vector3(x,0,z);p.y=y;return p;}
    static GameObject Put(string asset,string name,Transform parent,Vector3 p,float size,float yaw=0) {
        var method=typeof(LifeAstra).GetMethod("Place",BindingFlags.NonPublic|BindingFlags.Static);
        var g=(GameObject)method.Invoke(null,new object[]{asset,name,parent,p,size,yaw});
        Undo.RegisterCreatedObjectUndo(g,"H2 prop");Note("PLACE "+PathOf(g.transform)+" source="+asset+" bottom="+p);return g;
    }
    static GameObject At(string asset,string name,Transform g,Transform h,float x,float z,float y,float size,float yaw=0) => Put(asset,name,g,Local(h,x,z,y),size,h.eulerAngles.y+yaw);
    static GameObject On(string asset,string name,Transform g,GameObject support,float size,float dx=0,float dz=0) {var b=Bounds(support.transform);return Put(asset,name,g,new Vector3(b.center.x+dx,b.max.y,b.center.z+dz),size,support.transform.eulerAngles.y);}
    static GameObject Outside(string asset,string name,Transform g,Transform h,float x,float z,float size,float yaw=0) {var p=Local(h,x,z,0);p.y=Ground(p);return Put(asset,name,g,p,size,h.eulerAngles.y+yaw);}
    static GameObject Box(string name,Transform parent,Vector3 center,Vector3 size,string material="Hub_Timber",float yaw=0) {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent,false);g.transform.SetPositionAndRotation(center,Quaternion.Euler(0,yaw,0));g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/"+material+".mat");Undo.RegisterCreatedObjectUndo(g,"H2 support");return g;
    }
    public static void ClearOldHouse(int id) {
        foreach(Transform g in Life.Cast<Transform>().ToArray())if(g.name.StartsWith("House_"+id+"_"))Archive(g);
        var s=GameObject.Find("REPAIR_F/Prop_Supports_F");if(s)foreach(Transform g in s.transform.Cast<Transform>().ToArray())if(g.name.StartsWith("Suspension_House_"+id+"_"))Archive(g);
    }
    static readonly string[] Uses={"Sleeper","Kitchen","Family","Stores","Reader","Craft"};
    public static void Interior(int id,int layout) {
        var h=House(id);if(!h)throw new Exception("House absent "+id);ClearOldHouse(id);
        var g=Group("H2_Interior_"+id.ToString("00")+"_"+Uses[layout],Life);g.position=h.position;g.rotation=h.rotation;
        float y=Floor(h);float mirror=(id%2==0?-1:1);
        // All offsets are metres, not the house prefab's varied scale. Door lane x +-0.65 remains empty.
        Func<string,string,float,float,float,float,GameObject> p=(a,n,x,z,s,r)=>At(a,n,g,h,x*mirror,z,y,s,r*mirror);
        if(layout==0){
            p("Furniture_bed","Bed_against_left_wall",-1.65f,1.1f,2.1f,0);
            var c=p("SM_WoodenCrate","Bedside_chest",-1.7f,-.3f,.58f,0);On("SM_Candle","Bedside_candle",g,c,.24f);
            p("Furniture_cupboard3","Linen_cupboard",1.6f,1.85f,1.8f,0);
            p("Furniture_chair1","Dressing_stool",1.6f,-.4f,.55f,25);
            p("storage_basket_small","Laundry_basket",1.5f,.5f,.5f,0);
            p("storage_jug_small","Water_jug",-.9f,1.9f,.35f,0);
        } else if(layout==1){
            p("SM_PotStand","Cooking_hearth",-1.55f,1.2f,1.45f,0);
            var table=p("Furniture_table_small","Kitchen_table",1.25f,1.25f,1.45f,0);
            On("SM_Bowl01","Mixing_bowl",g,table,.27f,-.25f);On("Food_bread_1","Bread",g,table,.35f,.25f);
            p("Furniture_chair2","Kitchen_chair",1.3f,-.1f,.85f,180);
            p("storage_jug","Cooking_water",-1.85f,-.3f,.65f,0);
            p("storage_bag_carrot","Vegetable_sack",-1.15f,1.95f,.6f,0);
            var shelf=p("SM_Shelf","Kitchen_shelves",.15f,2.05f,1.55f,0);On("SM_Carafe","Stored_carafe",g,shelf,.3f);
        } else if(layout==2){
            var table=p("Furniture_table_small","Family_supper",0,1.15f,1.8f,90);
            p("Furniture_chair2","Chair_left",-1.35f,1.15f,.9f,270);p("Furniture_chair1","Stool_right",1.3f,1.2f,.6f,90);
            On("Food_pie","Shared_pie",g,table,.45f);On("Food_cup1","Cup_left",g,table,.2f,-.45f);On("SM_Bowl02","Bowl_right",g,table,.28f,.45f);
            p("Furniture_cupboard1","Family_cupboard",-1.75f,-.1f,1.7f,90);p("storage_basket","Food_basket",1.9f,-.2f,.6f,0);
        } else if(layout==3){
            p("storage_barrel","Dry_goods_barrel",-1.65f,1.6f,.95f,0);p("storage_barrel_small","Small_cask",-.65f,1.9f,.65f,0);
            var c=p("SM_WoodenCrate","Crate_lower",1.65f,1.7f,.7f,0);On("SM_WoodenCrate","Crate_upper",g,c,.6f);
            p("SM_Sack03","Grain_sack",.5f,1.9f,.7f,10);p("storage_bag_seeds","Seed_sack",1.65f,.7f,.65f,0);
            p("storage_basket_small","Sorting_basket",-1.6f,.5f,.5f,0);p("SM_WoodenTub","Sorting_tub",-1.65f,-.4f,.65f,0);
        } else if(layout==4){
            p("Furniture_chair4","Reading_armchair",-1.7f,.6f,1.25f,155);
            var table=p("Furniture_table_round","Reading_table",-.3f,1.45f,1.15f,0);
            On("Furniture_book1","Open_book",g,table,.35f,-.17f);On("Furniture_candlestick1","Reading_candle",g,table,.3f,.25f);
            p("Furniture_cupboard3","Book_cupboard",1.7f,1.9f,1.8f,0);
            var c=p("SM_WoodenCrate","Manuscript_chest",1.65f,-.1f,.65f,0);On("Furniture_scrolls","Stored_scrolls",g,c,.4f);
        } else {
            var table=p("Furniture_table_small","Craft_bench",-1.3f,1.6f,1.65f,0);
            On("Furniture_scrolls","Work_patterns",g,table,.45f);On("SM_Bowl01","Parts_bowl",g,table,.3f,.4f);
            p("Furniture_chair1","Craft_stool",-1.3f,.35f,.55f,180);
            p("SM_WoodenTub","Materials_tub",1.65f,.1f,.7f,0);p("storage_basket_small","Finished_work",1.65f,1.1f,.5f,0);
            p("Furniture_cupboard3","Tools_cupboard",1.6f,2,1.8f,0);p("storage_jug_small","Water",-1.9f,-.4f,.4f,0);
        }
        Note("INTERIOR "+id+" "+Uses[layout]+" floor="+y+" items="+g.childCount);EditorSceneManager.MarkSceneDirty(h.gameObject.scene);
    }
    public static void HouseShot(int id,string suffix="after") {
        var h=House(id);float y=Floor(h)+1.7f;Shoot("house_"+id.ToString("00")+"_"+suffix,Local(h,0,-2.5f,y),Local(h,0,1.6f,y-.4f));
    }
    public static void Shoot(string name,Vector3 pos,Vector3 look) {ShaderUtil.allowAsyncCompilation=false;HubShots.OutlineOff=false;HubShots.OutputDir=Dir;HubShots.Shoot(name,pos,look,60,1280,720);}
    public static void MatchedShots(string suffix) {foreach(var line in File.ReadAllLines(Dir+"/poses.txt")){var p=line.Split('|');Vector3 V(string s){var a=s.Split(',').Select(x=>float.Parse(x,System.Globalization.CultureInfo.InvariantCulture)).ToArray();return new Vector3(a[0],a[1],a[2]);}Shoot(p[0]+"_"+suffix,V(p[1]),V(p[2]));}}
    public static void Workshop() {
        var h=House(23);ClearOldHouse(23);var g=Group("H2_Workshop_23",Life);g.position=h.position;g.rotation=h.rotation;float y=Floor(h);
        var table=At("Furniture_table_small","Joiners_bench",g,h,-1.45f,1.5f,y,1.9f);On("SM_Axe","Bench_tool",g,table,.5f);
        At("Furniture_chair1","Work_stool",g,h,-1.4f,.2f,y,.5f);
        At("SM_Plank01","Timber_stock_A",g,h,1.8f,1.8f,y,1.9f);At("SM_Plank01","Timber_stock_B",g,h,1.55f,1.9f,y,1.65f,8);
        At("SM_WoodenCrate","Offcuts",g,h,1.7f,.8f,y,.6f);At("SM_WoodenTub","Work_tub",g,h,1.7f,-.4f,y,.6f);
        At("SM_GrindStone","Grinder",g,h,-1.7f,-.8f,y,.9f);
        var yard=Group("H2_Smithy_23",Life);yard.position=h.position;yard.rotation=h.rotation;
        Outside("SM_GrindStone","Yard_grindstone",yard,h,-4.5f,.7f,1.2f,90);
        var stump=Outside("SM_Stump","Anvil_stump",yard,h,-4.3f,-.8f,.7f);On("SM_Anvil","Anvil",yard,stump,.65f);
        Outside("SM_WoodenTub","Quench_tub",yard,h,-4.1f,-2.1f,.7f);
        Outside("SM_Logs","Timber_stack",yard,h,-3.7f,2.1f,1.25f,90);
    }
    public static void Woodshed(int id) {
        var h=House(id);var g=Group("H2_Woodshed_"+id,Life);g.position=h.position;g.rotation=h.rotation;
        float y=Ground(Local(h,-3.7f,1,0));
        // A lean-to shares the cottage wall; posts and rails visibly support its roof.
        foreach(float z in new[]{-.1f,2.1f})At("SM_LogPillar01","Outer_roof_post",g,h,-5,z,y,2.25f);
        Box("Sloping_shed_roof",g,Local(h,-4.1f,1,y+2.3f),new Vector3(2.25f,.12f,2.65f),"Hub_Timber",h.eulerAngles.y);
        for(int i=0;i<3;i++)At("SM_Logs","Stacked_firewood_"+i,g,h,-3.85f,1,y+i*.25f,1.4f,90);
        var stump=Outside("SM_Stump","Chopping_block",g,h,-4.4f,-1.1f,.65f);On("SM_Axe","Axe_on_block",g,stump,.5f);
    }
    public static void Garden(int id) {
        var h=House(id);var g=Group("H2_Garden_"+id,Life);g.position=h.position;g.rotation=h.rotation;
        foreach(float z in new[]{-.8f,1.5f})Outside("SM_FenceShort","Garden_fence",g,h,5.5f,z,2.3f,90);
        Outside("SM_FenceShort","Garden_end",g,h,4.35f,2.65f,2.3f);
        for(int i=0;i<4;i++)Outside(i%2==0?"Plant1":"Plant2","Herb_row_"+i,g,h,4.15f,-.65f+i*.75f,.65f);
        Outside("SM_Bucket","Watering_bucket",g,h,4,-1.8f,.5f);Outside("SM_Spade","Spade_inside_bed",g,h,5.1f,-1.5f,1.2f,90);
        Outside("storage_bag_seeds","Seeds_at_gate",g,h,3.6f,-1.8f,.5f);
    }
    public static void Doorstep(int id) {
        var h=House(id);var g=Group("H2_Doorstep_"+id,Life);g.position=h.position;g.rotation=h.rotation;
        // Threshold-side supplies, never detached in a field. Only selected houses get these.
        Outside("SM_WoodenCrate","Delivery_against_wall",g,h,1.85f,-3.1f,.6f);
        Outside("storage_jug","Door_water_jar",g,h,-1.9f,-3.05f,.6f);
    }
    public static void Dock() {
        var old=Life.Find("Fishing_spot_dock_extension");if(!old)throw new Exception("Dock absent");
        var lamp=old.Find("Dock_lantern");if(lamp)Archive(lamp);
        var stand=GameObject.Find("REPAIR_F/Prop_Supports_F/Dock_Lantern_Stand_F");if(stand)Archive(stand.transform);
        var deck=old.Find("Timber_working_deck");float y=Bounds(deck).max.y;
        var g=Group("H2_Fishing_Dock",Life);g.position=new Vector3(171.9f,y,303.5f);
        // Working platform edge leaves the route back to the jetty open.
        var crate=Put("SM_WoodenCrate","Fish_crate",g,new Vector3(172.65f,y,304.45f),.68f);
        On("Food_fish","Fresh_catch",g,crate,.45f);
        Put("storage_barrel_fish","Fish_barrel",g,new Vector3(173.05f,y,302.75f),.8f);
        Put("SM_Rope01","Coiled_mooring_rope",g,new Vector3(171.25f,y,304.5f),.65f);
        Put("SM_Bucket","Rinse_bucket",g,new Vector3(172.2f,y,302.65f),.45f);
        Put("PA_Bamboolamp_Set1","Dock_post_lamp",g,new Vector3(173.05f,y,304.5f),1.65f);
        for(int i=0;i<2;i++)Put("SM_LogPillar01","Drying_rack_post_"+i,g,new Vector3(171.4f+i*1.4f,y,305),1.8f);
        Box("Drying_rack_crossbar",g,new Vector3(172.1f,y+1.65f,305),new Vector3(1.65f,.09f,.09f));
        // Hanging rope is attached to the crossbar, plus working coils on the deck.
        Put("SM_Rope02","Rope_on_rack",g,new Vector3(172.1f,y+.7f,305),.95f,90);
    }
    public static void AllInteriors() {
        int[] cottage={7,8,10,11,12,14,16,19,20,21,22,24,26,27,29,30,31,32};
        for(int i=0;i<cottage.Length;i++)Interior(cottage[i],i%6);
        Interior(9,4);Interior(33,0);Interior(13,0);Interior(15,3);Interior(17,5);
        Interior(18,5);Interior(25,1);Interior(28,3);Workshop();
    }
    public static void Save() {AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());EditorSceneManager.SaveOpenScenes();}
}
#endif
