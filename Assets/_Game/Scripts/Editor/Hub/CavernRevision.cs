using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static class CavernRevision
{
    const string Kit="Assets/_Game/Art/Hub/Kit/SyntyTemples/Prefabs/";
    const string Rocks="Assets/_Game/Art/Hub/Kit/MeadowForest/PNB_Meadow_Forest/Prefabs/";
    static Transform root,ground;static Material rock,stone,moss,rune;static RuneLibrary library;
    static readonly StringBuilder report=new StringBuilder();static RuneSequence.Registry registry;static readonly List<Renderer> addedRunes=new List<Renderer>();
    [MenuItem("Tools/Reliquary/Secret Cave/Revise full cavern from original mesh")]
    public static void Menu()=>Debug.Log(Build());
    public static string Build(bool resumeOwnBuild=false)
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play first");root=GameObject.Find("SecretCave").transform;ground=GameObject.Find("ground").transform;
        if(ground.gameObject.scene.isDirty&&!resumeOwnBuild)throw new InvalidOperationException("Save/review current scene before rebuilding");
        Directory.CreateDirectory(CavernRevisionAudit.Report);Undo.RegisterFullObjectHierarchyUndo(root.gameObject,"Full original cavern revision");Undo.RegisterFullObjectHierarchyUndo(ground.gameObject,"Sculpt original cave");
        report.Clear();addedRunes.Clear();registry=new RuneSequence.Registry();
        rock=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/SecretCave/Epic/CaveRock.mat");stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/SecretCave/Epic/SealStone.mat");moss=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/SecretCave/Epic/MossyEntrance.mat");rune=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/SecretCave/Epic/SanctuaryRunes.mat");library=AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset");
        var mesh=CavernSculptor.Sculpt(ground,report);ground.GetComponent<MeshFilter>().sharedMesh=mesh;var col=ground.GetComponent<MeshCollider>();col.sharedMesh=null;col.sharedMesh=mesh;
        ground.GetComponent<Renderer>().sharedMaterials=new[]{AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_Ground.mat"),rock};
        CavernSculptor.Formations(ground,mesh,report);
        Reopen();CleanColliderOverrides();ReplaceFlames();RefitNearRoom();RefitVines();Portal();Furnish();SettleFoundations();RegisterRunes();
        Physics.SyncTransforms();AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        File.WriteAllText(CavernRevisionAudit.Report+"/build.txt",report.ToString());return report.ToString();
    }
    static Transform Group(string name)
    {
        var old=root.Find(name);if(old)Object.DestroyImmediate(old.gameObject);var t=new GameObject(name).transform;t.SetParent(root,false);return t;
    }
    static Bounds Bounds(GameObject g){var rs=g.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
    static GameObject Place(Transform parent,string path,string name,Vector3 p,float height,Material mat,float yaw=0)
    {
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!asset)throw new InvalidOperationException("Missing existing prefab "+path);
        var g=(GameObject)PrefabUtility.InstantiatePrefab(asset,parent);g.name=name;g.transform.position=p;g.transform.rotation=Quaternion.Euler(0,yaw,0);g.transform.localScale*=height/Bounds(g).size.y;
        var b=Bounds(g);g.transform.position+=new Vector3(p.x-b.center.x,p.y-b.min.y,p.z-b.center.z);
        foreach(var r in g.GetComponentsInChildren<Renderer>())r.sharedMaterials=r.sharedMaterials.Select(_=>mat).ToArray();
        foreach(var f in g.GetComponentsInChildren<MeshFilter>())if(f.sharedMesh&&!f.GetComponent<Collider>())f.gameObject.AddComponent<MeshCollider>().sharedMesh=f.sharedMesh;
        return g;
    }
    static float Floor(float x,float z)=>CavernSculptor.Floor(ground,x,z);
    static void Reopen()
    {
        var s=root.Find("Sanctuary");foreach(Transform t in s.Cast<Transform>().ToArray())if(t.name=="RearJunctionRock"||t.name.StartsWith("RearRubble_")||t.name=="RearSanctumInscription")Object.DestroyImmediate(t.gameObject);
        report.AppendLine("Removed z532 closure, its blocking rubble row and floating rear inscription. Original chamber to z711 is open.");
    }
    static void CleanColliderOverrides()
    {
        int restored=0;var importPaths=new HashSet<string>();
        foreach(var t in root.GetComponentsInChildren<Transform>())
        {
            if(!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))continue;var removed=PrefabUtility.GetRemovedComponents(t.gameObject).ToArray();if(removed.Length==0)continue;
            foreach(var c in t.GetComponentsInChildren<Collider>().ToArray())if(PrefabUtility.IsAddedComponentOverride(c))PrefabUtility.RevertAddedComponent(c,InteractionMode.AutomatedAction);
            foreach(var entry in removed){PrefabUtility.RevertRemovedComponent(entry.containingInstanceGameObject,entry.assetComponent,InteractionMode.AutomatedAction);restored++;}
        }
        foreach(var f in root.Find("EntranceRocks").GetComponentsInChildren<MeshFilter>())
        {
            var cs=f.GetComponents<Collider>();if(cs.Length!=1)throw new InvalidOperationException("Expected one original rock collider on "+f.name+", got "+cs.Length);
            var path=AssetDatabase.GetAssetPath(f.sharedMesh);if(AssetImporter.GetAtPath(path) is ModelImporter)importPaths.Add(path);
        }
        int baked=0;foreach(var path in importPaths)
        {
            var importer=AssetImporter.GetAtPath(path);var so=new SerializedObject(importer);var p=so.FindProperty("m_PreBakeTriangleCollisionMesh");if(p!=null&&!p.boolValue){p.boolValue=true;so.ApplyModifiedPropertiesWithoutUndo();importer.SaveAndReimport();baked++;}
        }
        report.AppendLine("Restored "+restored+" original prefab collider components and reverted replacement overrides. Enabled triangle collision pre-bake on "+baked+" existing project rock models.");
    }
    static void Flame(Transform parent,Vector3 p,float scale)
    {
        var go=new GameObject("Flame");go.transform.SetParent(parent,false);go.transform.position=p;var parentScale=parent.lossyScale;go.transform.localScale=new Vector3(scale/parentScale.x,scale/parentScale.y,scale/parentScale.z);
        go.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/Temple/Meshes/P3b_FlameCards.asset");
        go.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Temple/Braziers/P3b_FlameCard.mat");
    }
    static void ReplaceFlames()
    {
        int n=0;foreach(var t in root.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Brazier_")).ToArray())
        {
            foreach(Transform child in t.Cast<Transform>().ToArray())if(child.name.StartsWith("SteadyFlame_")||child.name=="Flame")Object.DestroyImmediate(child.gameObject);
            Flame(t,t.position+Vector3.up*1.28f,.72f);n++;
        }
        report.AppendLine("Replaced "+n+" sphere-flame groups with existing P3b scene flame cards/material; slow sway and breathing, no intensity flicker.");
    }
    static void RefitNearRoom()
    {
        var room=root.Find("SecretRoom");var pedestal=room.Find("Pedestal").GetComponent<Renderer>();room.position+=Vector3.up*(Floor(125,519)+.012f-pedestal.bounds.min.y);
        var circle=room.Find("RuneCircle").GetComponent<MeshFilter>();var circleMesh=Object.Instantiate(circle.sharedMesh);var circleVertices=circleMesh.vertices;
        for(int i=0;i<circleVertices.Length;i++){var p=circle.transform.TransformPoint(circleVertices[i]);p.y=Floor(p.x,p.z)+.045f;circleVertices[i]=circle.transform.InverseTransformPoint(p);}circleMesh.vertices=circleVertices;circleMesh.RecalculateNormals();circleMesh.RecalculateBounds();circle.sharedMesh=CavernSculptor.Store(circleMesh,"SmallAltarRunes_Fitted");
        var s=root.Find("Sanctuary");foreach(Transform t in s)
        {
            if(t.name.StartsWith("SanctuaryPillar_")||t.name.StartsWith("Brazier_"))
            {var b=Bounds(t.gameObject);float target=Floor(b.center.x,b.center.z)-.08f;t.position+=Vector3.up*(target-b.min.y);}
        }
        foreach(var r in s.GetComponentsInChildren<MeshFilter>())if(r.name.StartsWith("FloorGlyph_"))
        {
            var m=Object.Instantiate(r.sharedMesh);var v=m.vertices;for(int i=0;i<v.Length;i++){var p=r.transform.TransformPoint(v[i]);p.y=Floor(p.x,p.z)+.045f;v[i]=r.transform.InverseTransformPoint(p);}m.vertices=v;m.RecalculateBounds();m.RecalculateNormals();r.sharedMesh=CavernSculptor.Store(m,"NearRoom_"+r.name);
        }
    }
    static void RefitVines()
    {
        var vines=root.Find("Vines");if(!vines)return;bool old=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=true;int count=0;
        try{foreach(Transform t in vines){var p=t.position;var direction=p.z<499.5f?Vector3.back:Vector3.forward;var origin=new Vector3(p.x,p.y,499.5f);if(ground.GetComponent<MeshCollider>().Raycast(new Ray(origin,direction),out var h,30)&&Mathf.Abs(h.normal.y)<.65f){t.position+=h.point-p-direction*.04f;count++;}}}
        finally{Physics.queriesHitBackfaces=old;}report.AppendLine("Refitted "+count+" existing vine anchors to the sculpted original walls.");
    }

    sealed class Geometry
    {
        public readonly List<Vector3> vertices=new List<Vector3>();public readonly List<int> tris=new List<int>();
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 desired)
        {if(Vector3.Dot(Vector3.Cross(b-a,c-a),desired)<0){var s=b;b=c;c=s;}int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);tris.Add(i);tris.Add(i+1);tris.Add(i+2);}
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 desired){Tri(a,b,c,desired);Tri(a,c,d,desired);}
    }
    static void Portal()
    {
        var parent=Group("EntranceStonePassage");var geo=new Geometry();const int n=48;var centre=new Vector3(174,Floor(174,499.5f)+12,499.5f);var inner=new Vector3[3,n];var outer=new Vector3[3,n];
        bool old=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=true;
        try
        {
            for(int i=0;i<n;i++)
            {
                float a=i*Mathf.PI*2/n;var dir=new Vector3(0,Mathf.Cos(a),Mathf.Sin(a));
                if(!ground.GetComponent<MeshCollider>().Raycast(new Ray(centre,dir),out var h,70))throw new InvalidOperationException("Mouth rim missing at angle "+i);
                for(int row=0;row<3;row++)
                {
                    float x=row==0?173:row==1?179.5f:185.5f;float vary=Mathf.Sin(i*1.7f+row)*.12f;
                    inner[row,i]=h.point-dir*(.10f+vary);inner[row,i].x=x;
                    if(dir.y<-.6f)inner[row,i].y=Floor(x,inner[row,i].z)-.12f;
                    outer[row,i]=h.point+dir*(2.5f+Mathf.Sin(a*5+.6f)*.65f);outer[row,i].x=x+Mathf.Sin(a*3+row)*.3f;
                }
            }
        }
        finally{Physics.queriesHitBackfaces=old;}
        for(int i=0;i<n;i++)
        {
            int j=(i+1)%n;var inward=(centre-inner[1,i]);inward.x=0;
            for(int row=0;row<2;row++){geo.Quad(inner[row,i],inner[row+1,i],inner[row+1,j],inner[row,j],inward);geo.Quad(outer[row,i],outer[row,j],outer[row+1,j],outer[row+1,i],-inward);}
            geo.Quad(inner[2,i],outer[2,i],outer[2,j],inner[2,j],Vector3.right);geo.Quad(inner[0,i],inner[0,j],outer[0,j],outer[0,i],Vector3.left);
        }
        var mesh=new Mesh();mesh.SetVertices(geo.vertices);mesh.SetTriangles(geo.tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();mesh=CavernSculptor.Store(mesh,"EntranceFullRockCollar");
        var portalMat=AssetDatabase.LoadAssetAtPath<Material>(CavernSculptor.Dir+"/EntranceRock.mat");if(!portalMat){portalMat=new Material(rock);AssetDatabase.CreateAsset(portalMat,CavernSculptor.Dir+"/EntranceRock.mat");}portalMat.SetFloat("_EntranceBlend",0);portalMat.SetFloat("_MossAmount",.29f);EditorUtility.SetDirty(portalMat);
        var g=new GameObject("FullRimRockPassage");g.transform.SetParent(parent,false);g.transform.position=Vector3.zero;g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=portalMat;g.AddComponent<MeshCollider>().sharedMesh=mesh;
        // Library outcrops break up the silhouette on top and flanks, embedded in the continuous collar.
        for(int i=0;i<12;i++)
        {
            int index=(i*4)%n;var p=outer[1,index];p.x=182;Place(parent,Rocks+"SM_Env_Rock_0"+(i%5+1)+".prefab","RimBoulder_"+i,p-Vector3.up*.7f,2.0f+i%3*.5f,i%3==0?moss:portalMat,i*63);
        }
        report.AppendLine("Full 360-degree entrance stone passage: 48 measured rim sectors, 12.5m deep, embedded rock outer profile plus 12 existing library rim outcrops; centre stays open.");
    }
    static Renderer Band(Transform parent,string name,Vector3 p,int count,float size,bool vertical=false)
    {
        var ids=RuneSequence.Band(count,library.glyphs.Count,RuneSequence.SeedFrom("FullCavern/"+name),registry);var mesh=CavernSculptor.Store(RuneMeshBuilder.BuildBand(library,ids,size,.25f,vertical,name),name);
        var g=new GameObject(name);g.transform.SetParent(parent,false);g.transform.position=p;var scale=parent.lossyScale;g.transform.localScale=new Vector3(1/scale.x,1/scale.y,1/scale.z);g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=rune;addedRunes.Add(r);return r;
    }
    static void Light(Transform parent,string name,Vector3 p,Color color,float intensity,float range)
    {var g=new GameObject(name);g.transform.SetParent(parent,false);g.transform.position=p;var l=g.AddComponent<Light>();l.type=LightType.Point;l.color=color;l.intensity=intensity;l.range=range;l.shadows=LightShadows.None;}
    static void Torch(Transform parent,float x,float z,int index)
    {
        float f=Floor(x,z);var p=new Vector3(x,f-.1f,z);var g=Place(parent,Kit+"Props/ST_Prop_Torch_01.prefab","OldTorch_"+index,p,2.8f,stone,index*47);
        Flame(g.transform,p+Vector3.up*2.15f,1.1f);Light(g.transform,"SteadyWarmLight",p+Vector3.up*3,new Color(1,.53f,.22f),45,19);
        foreach(var mat in new[]{rock,stone}){mat.SetVector("_Fire"+(index+4),new Vector4(x,f+2.5f,z,1));EditorUtility.SetDirty(mat);}
    }
    static void Furnish()
    {
        var full=Group("FullCavern");int index=0;
        // Successive ruin groups reveal the full descending chamber; no partition walls or small inner room.
        foreach(float z in new[]{548f,574f,606f,638f,667f,691f})
        {
            float half=z<560?13:z<590?21:30;
            foreach(float side in new[]{-1f,1f})
            {
                float x=125+side*half;float f=Floor(x,z);float height=z<560?10:z<590?17:23;
                var col=Place(full,Kit+"Environment/ST_Env_Pillar_01.prefab","ForgottenPillar_"+index,new Vector3(x,f-.22f,z),height,stone,index*7);
                Band(col.transform,"TallColumnRunes_"+index,new Vector3(x,f+height*.48f,z-height*.1f),7,height*.065f,true);
                Torch(full,x-side*3.3f,z-2,index);index++;
            }
        }
        // Broken columns, individual boulders and remnants around the broad bowl.
        for(int i=0;i<20;i++)
        {
            float z=550+i*7.2f;float half=z<578?17:34;float x=125+(i%2==0?-half:half);float f=Floor(x,z);
            Place(full,Rocks+"SM_Env_Rock_0"+(i%5+1)+".prefab","AncientOutcrop_"+i,new Vector3(x,f-.65f,z),3.5f+i%4,rock,i*71);
            if(i%3==0)Place(full,Kit+"Environment/ST_Env_Pillar_02.prefab","BrokenColumn_"+i,new Vector3(x+(i%2==0?5:-5),Floor(x+(i%2==0?5:-5),z)-.1f,z),3.5f+i%3,stone,i*59);
        }
        // A broad, ground-fitted ceremonial trace leaves the future purpose of this room open.
        var ids=RuneSequence.Band(32,library.glyphs.Count,RuneSequence.SeedFrom("Cavern/FloorCircle"),registry);
        var ring=RuneMeshBuilder.BuildRing(library,ids,13,1.05f,.035f,"OldSanctumCircle");
        var ringGo=new GameObject("OldSanctumCircle");ringGo.transform.SetParent(full,false);ringGo.transform.position=new Vector3(125,Floor(125,650)+.05f,650);ringGo.transform.rotation=Quaternion.Euler(90,0,0);
        var v=ring.vertices;for(int i=0;i<v.Length;i++){var p=ringGo.transform.TransformPoint(v[i]);p.y=Floor(p.x,p.z)+.07f;v[i]=ringGo.transform.InverseTransformPoint(p);}ring.vertices=v;ring.RecalculateNormals();ring.RecalculateBounds();ringGo.AddComponent<MeshFilter>().sharedMesh=CavernSculptor.Store(ring,"OldSanctumCircle");var rr=ringGo.AddComponent<MeshRenderer>();rr.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/SecretCave/SecretCave_RuneSolidEmerald.mat");addedRunes.Add(rr);
        // Trail markers are fitted to rock, leaving a two-way central route around the old altar.
        for(int i=0;i<15;i++)
        {
            float z=540+i*10;float x=125+(i%2==0?-2.5f:2.5f);var r=Band(full,"DescentMarker_"+i,new Vector3(x,Floor(x,z)+.04f,z),1,.8f);r.transform.rotation=Quaternion.Euler(90,0,0);
        }
        for(int i=0;i<5;i++)Light(full,"LowVaultFill_"+i,new Vector3(125,48+i*2,560+i*28),new Color(.35f,.58f,.63f),16,40);
        for(int i=0;i<4;i++){float x=115.5f,z=490+i*4.4f;Place(full,Rocks+"SM_Env_Rock_0"+(i%3+1)+".prefab","TunnelEndButtress_"+i,new Vector3(x,Floor(x,z)-.35f,z),2.5f+i*.45f,rock,i*81);}
        report.AppendLine("Full chamber furnished to z691 (original rock hull ends z711): 12 tall library pillars, 12 real flame-card torches, 20 outcrops, 7 broken columns, 26m fitted rune circle and descent markers. Original small altar kept at z519.");
    }
    static void RegisterRunes()
    {
        var d=root.Find("RuneDoor").GetComponent<SecretCaveDoor>();var so=new SerializedObject(d);var array=so.FindProperty("runeRenderers");var valid=new List<Object>();
        for(int i=0;i<array.arraySize;i++){var r=array.GetArrayElementAtIndex(i).objectReferenceValue;if(r)valid.Add(r);}valid.AddRange(addedRunes);array.arraySize=valid.Count;for(int i=0;i<valid.Count;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=valid[i];so.ApplyModifiedPropertiesWithoutUndo();d.Snap(false);EditorUtility.SetDirty(d);
    }
    static void SettleFoundations()
    {
        int count=0;foreach(var parent in new[]{root.Find("FullCavern"),root.Find("Sanctuary")})foreach(Transform t in parent)
        {
            if(!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&!t.name.StartsWith("Brazier_"))continue;
            var b=Bounds(t.gameObject);float minimum=Floor(b.center.x,b.center.z);
            foreach(float x in new[]{b.min.x,b.max.x})foreach(float z in new[]{b.min.z,b.max.z})if(ground.GetComponent<MeshCollider>().Raycast(new Ray(new Vector3(x,x>140&&z<515?74:58,z),Vector3.down),out var h,130))minimum=Mathf.Min(minimum,h.point.y);
            float delta=Mathf.Min(0,minimum-.10f-b.min.y);if(delta<-.02f){t.position+=Vector3.up*delta;count++;}
            if(t.name.StartsWith("OldTorch_")&&int.TryParse(t.name.Substring(9),out int index))
            {var flame=t.Find("Flame");if(flame)foreach(var mat in new[]{rock,stone}){var p=flame.position+Vector3.up*.5f;mat.SetVector("_Fire"+(index+4),new Vector4(p.x,p.y,p.z,1));EditorUtility.SetDirty(mat);}}
        }
        report.AppendLine("Seated "+count+" ruin/torch/rock foundations below their lowest measured footprint corner on the sloping original floor.");
    }
    public static string Capture()
    {
        HubShots.OutputDir=CavernRevisionAudit.Report;HubShots.OutlineOff=false;var b=new StringBuilder();
        b.AppendLine(HubShots.Shoot("entrance",new Vector3(204,78,499),new Vector3(177,77,499),78,1200,800));
        b.AppendLine(HubShots.Shoot("tunnel-in",new Vector3(175,69,499),new Vector3(140,57,499),80,1200,800));
        b.AppendLine(HubShots.Shoot("tunnel-end",new Vector3(137,51,499),new Vector3(114,54,499),78,1200,800));
        b.AppendLine(HubShots.Shoot("full-cavern",new Vector3(125,58,535),new Vector3(125,42,640),82,1400,900));
        b.AppendLine(HubShots.Shoot("chamber-floor",new Vector3(125,34,610),new Vector3(125,32,665),85,1400,900));return b.ToString();
    }
}
