#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Part=TempleAwakeningP6.Part;
using Kind=TempleAwakeningP6.Kind;

/// <summary>Portal-local royal hall, kept inside the measured temple envelope.</summary>
public static class RoyalHallV3
{
    public const string Dir="Assets/_Game/Art/Hub/Temple/V3";
    static Transform room;
    static TempleFrontA4.MB mesh;
    static readonly List<Collider> colliders=new List<Collider>();
    static Material stone;

    static void Folder(string p){if(AssetDatabase.IsValidFolder(p))return;Folder(Path.GetDirectoryName(p).Replace('\\','/'));AssetDatabase.CreateFolder(Path.GetDirectoryName(p).Replace('\\','/'),Path.GetFileName(p));}
    static UnityEngine.Mesh Save(UnityEngine.Mesh m,string name)
    {
        string p=Dir+"/"+name+".asset";var old=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(p);
        if(!old){m.name=name;AssetDatabase.CreateAsset(m,p);return m;}
        old.Clear();old.SetVertices(m.vertices);old.SetNormals(m.normals);old.SetUVs(0,new List<Vector2>(m.uv));old.SetUVs(1,new List<Vector2>(m.uv2));old.subMeshCount=m.subMeshCount;
        for(int i=0;i<m.subMeshCount;i++)old.SetTriangles(m.GetTriangles(i),i);old.RecalculateBounds();EditorUtility.SetDirty(old);Object.DestroyImmediate(m);return old;
    }
    static void Box(Vector3 a,Vector3 b,bool solid=true,int sub=0)
    {
        mesh.Box(sub,a.x,a.y,a.z,b.x,b.y,b.z);
        if(!solid)return;var col=room.gameObject.AddComponent<BoxCollider>();col.center=(a+b)/2;col.size=b-a;colliders.Add(col);
    }
    static void Prop(string asset,string name,Vector3 floor,float height,float yaw,bool stoneFinish)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Hub/Kit/SyntyTemples/Prefabs/Props/"+asset+".prefab");
        if(!prefab)throw new System.Exception("Missing furnished-hall prop "+asset);
        var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,room);go.name=name;go.transform.localPosition=Vector3.zero;go.transform.localRotation=Quaternion.Euler(0,yaw,0);
        var renderers=go.GetComponentsInChildren<Renderer>();var bounds=new Bounds();bool first=true;
        foreach(var r in renderers){if(first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);if(stoneFinish){var mats=r.sharedMaterials;for(int i=0;i<mats.Length;i++)mats[i]=stone;r.sharedMaterials=mats;}}
        go.transform.localScale*=height/Mathf.Max(.01f,bounds.size.y);
        first=true;foreach(var r in renderers){if(first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);}
        var delta=room.TransformPoint(floor)-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);go.transform.position+=delta;
        var box=go.AddComponent<BoxCollider>();first=true;Bounds local=new Bounds();
        foreach(var r in renderers)for(int k=0;k<8;k++){var e=r.bounds.extents;var p=go.transform.InverseTransformPoint(r.bounds.center+Vector3.Scale(e,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1)));if(first){local=new Bounds(p,Vector3.zero);first=false;}else local.Encapsulate(p);}
        box.center=local.center;box.size=local.size;
    }
    static void Light(List<Part> parts,string name,Vector3 position,float strength,float range)
    {
        var g=new GameObject(name);g.transform.SetParent(room,false);g.transform.localPosition=position;var light=g.AddComponent<UnityEngine.Light>();
        var colour=new Color(1f,.71f,.4f);light.type=LightType.Point;light.color=colour;light.intensity=strength;light.range=range;light.shadows=LightShadows.None;
        parts.Add(new Part{name=name,kind=Kind.Visible,tr=g.transform,a=21f,light=light,lightMax=strength,lightFrom=colour,lightTo=colour});
    }
    public static string Build(Transform parent,TempleAwakeningP6 c,List<Part> parts,RuneLibrary lib,Material ruinStone)
    {
        Folder(Dir);colliders.Clear();
        stone=AssetDatabase.LoadAssetAtPath<Material>(Dir+"/InteriorStone.mat");
        if(!stone){stone=new Material(ruinStone);AssetDatabase.CreateAsset(stone,Dir+"/InteriorStone.mat");}
        stone.shader=Shader.Find("Reliquary/Hub/StoneAwaken");
        stone.SetFloat("_MossAmount",.025f);stone.SetFloat("_DampAmount",0f);stone.SetFloat("_Lift",.12f);stone.SetFloat("_RimStrength",0f);EditorUtility.SetDirty(stone);
        room=new GameObject("A4_Interior").transform;room.SetParent(parent,false);
        mesh=new TempleFrontA4.MB(5);
        // The small doorway opens immediately into a 28 x 38 m hall.
        Box(new Vector3(-.8f,0f,-9f),new Vector3(.8f,.24f,-7.5f));
        Box(new Vector3(-14.4f,0f,-7.85f),new Vector3(14.4f,.24f,30.4f));
        float[] depth={-7.85f,-3.85f,2.15f,30.4f},height={8.1f,15.5f,22.3f};
        for(int tier=0;tier<3;tier++)
        {
            Box(new Vector3(-14.4f,.24f,depth[tier]),new Vector3(-14f,height[tier]+.4f,depth[tier+1]));
            Box(new Vector3(14f,.24f,depth[tier]),new Vector3(14.4f,height[tier]+.4f,depth[tier+1]));
            Box(new Vector3(-14.4f,height[tier],depth[tier]),new Vector3(14.4f,height[tier]+.4f,depth[tier+1]));
            if(tier>0)Box(new Vector3(-14.4f,height[tier-1],depth[tier]-.4f),new Vector3(14.4f,height[tier],depth[tier]));
        }
        Box(new Vector3(-14f,.24f,-7.85f),new Vector3(-.8f,2.94f,-7.45f));
        Box(new Vector3(.8f,.24f,-7.85f),new Vector3(14f,2.94f,-7.45f));
        Box(new Vector3(-14f,2.94f,-7.85f),new Vector3(14f,8.1f,-7.45f));
        Box(new Vector3(-14f,.24f,30f),new Vector3(14f,22.3f,30.4f));
        // Tall I-pillars keep a wide central procession route clear.
        foreach(int s in new[]{-1,1})foreach(float z in new[]{9f,17f,25f})
        {
            float x=s*5.1f;
            Box(new Vector3(x-.85f,.24f,z-.85f),new Vector3(x+.85f,.65f,z+.85f));
            Box(new Vector3(x-.5f,.65f,z-.5f),new Vector3(x+.5f,21.9f,z+.5f));
            Box(new Vector3(x-.85f,21.9f,z-.85f),new Vector3(x+.85f,22.3f,z+.85f));
        }
        // Broad, shallow stairs to the ruler's dais; a physical seat and high carved back.
        for(int k=0;k<5;k++)Box(new Vector3(-4.3f,.24f,21f+k*.5f),new Vector3(4.3f,.44f+k*.2f,29.5f));
        Box(new Vector3(-1.4f,1.24f,26f),new Vector3(1.4f,2.1f,28.2f));
        Box(new Vector3(-1.8f,1.24f,27.9f),new Vector3(1.8f,6.7f,28.5f));
        foreach(int s in new[]{-1,1})Box(new Vector3(s<0?-1.8f:1.1f,2.1f,26f),new Vector3(s<0?-1.1f:1.8f,3f,28.1f));
        int[] ids=RuneSequence.Band(48,lib.Count,RuneSequence.SeedFrom("V3/RoyalHall"));int glyph=0;
        mesh.Glyph(1,lib,ids[glyph++],Matrix4x4.Translate(new Vector3(0,5f,27.89f)),1.5f,0f);
        // Existing people/animal relief atlas decorates throne wall and side chambers.
        for(int s=-1;s<=1;s+=2)
        {
            mesh.Relief(2,Matrix4x4.Translate(new Vector3(s*8f,4.4f,29.98f)),3.5f,5f,new Vector4(s<0?.75f:.875f,.6f,.125f,.2f));
            foreach(float z in new[]{10.5f,18.5f,26f})
            {
                var pose=Matrix4x4.TRS(new Vector3(s*13.98f,4.3f,z),Quaternion.Euler(0,s>0?90:-90,0),Vector3.one);
                mesh.Relief(2,pose,3.5f,4.8f,new Vector4((glyph%8)*.125f,.8f,.125f,.2f));
                mesh.Glyph(1,lib,ids[glyph++],Matrix4x4.TRS(new Vector3(s*9.88f,11.8f,z),Quaternion.Euler(0,s>0?90:-90,0),Vector3.one),1.6f,0f);
            }
        }
        // Stone feast benches and treasury tables, off the central route.
        foreach(int s in new[]{-1,1})foreach(float z in new[]{12f,20f})
        {
            float x=s*9f;
            Box(new Vector3(x-1.4f,.24f,z-.5f),new Vector3(x+1.4f,1.1f,z+.5f));
            Box(new Vector3(x-1.1f,.24f,z+1.3f),new Vector3(x+1.1f,.8f,z+2f));
        }
        var hallMesh=Save(mesh.ToMesh(),"RoyalHall_Structure");room.gameObject.AddComponent<MeshFilter>().sharedMesh=hallMesh;
        var rune=AssetDatabase.LoadAssetAtPath<Material>(TempleFrontA4.ArtDir+"/Materials/A4_RoomRunes.mat");
        var panel=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Temple/Reliefs/P3b_ReliefPanel.mat");
        var gold=AssetDatabase.LoadAssetAtPath<Material>(Dir+"/TreasureGold.mat");if(!gold){gold=new Material(Shader.Find("Universal Render Pipeline/Lit"));gold.SetColor("_BaseColor",new Color(.65f,.36f,.055f));gold.SetFloat("_Metallic",.55f);gold.SetFloat("_Smoothness",.35f);AssetDatabase.CreateAsset(gold,Dir+"/TreasureGold.mat");}
        var warm=AssetDatabase.LoadAssetAtPath<Material>(TempleFrontA4.ArtDir+"/Materials/A4_Warm.mat");
        foreach(int s in new[]{-1,1})foreach(float z in new[]{10f,25f})
        {
            float x=s*10f;
            Box(new Vector3(x-.35f,.24f,z-.35f),new Vector3(x+.35f,2.0f,z+.35f));
            mesh.Prism(0,new Vector3(x,2f,z),.65f,.3f,8);
            mesh.Disc(4,new Vector3(x,2.31f,z),.48f,10);
        }
        // Static ten-sided coins share the hall mesh instead of instancing the 3941-vertex pickup model.
        for(int i=0;i<24;i++)mesh.Prism(3,new Vector3((i%2==0?-1:1)*(8.2f+(i%3)*.23f),1.14f+(i%4)*.025f,i<12?12f:20f),.16f,.025f,10);
        hallMesh=Save(mesh.ToMesh(),"RoyalHall_Structure");room.GetComponent<MeshFilter>().sharedMesh=hallMesh;
        room.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{stone,rune,panel,gold,warm};
        foreach(int s in new[]{-1,1})
        {
            Prop("ST_Prop_Statue_03","Vestibule_Guardian_"+s,new Vector3(s*6f,.24f,-5.5f),2.8f,180,true);
            Prop("ST_Prop_Statue_01","Ancestor_Eagle_"+s,new Vector3(s*11.7f,.24f,8.2f),3.4f,s<0?90:-90,true);
            Prop("ST_Prop_Statue_02","Ancestor_Serpent_"+s,new Vector3(s*11.7f,.24f,23f),3.8f,s<0?90:-90,true);
            Prop("ST_Prop_Statue_Large_01","Royal_Stele_"+s,new Vector3(s*8f,.24f,28f),6.2f,180,true);
            foreach(float z in new[]{11f,16f,24f})Prop(s<0?"ST_Prop_Vase_01":"ST_Prop_Vase_03","Ancient_Vessel_"+s+"_"+z,new Vector3(s*12.8f,.24f,z),1.1f,z*17f,false);
            foreach(float z in new[]{12f,20f})Prop("ST_Prop_Vase_06","Treasury_Vessel_"+s+"_"+z,new Vector3(s*9f,1.1f,z),.65f,z*13f,false);
        }
        Light(parts,"Entry_WarmLight",new Vector3(0,3f,-4f),12f,12f);
        foreach(int s in new[]{-1,1})foreach(float z in new[]{10f,25f})Light(parts,"Hall_WarmLight_"+s+"_"+z,new Vector3(s*10f,3f,z),45f,18f);
        Light(parts,"Throne_WarmLight",new Vector3(0,7f,24f),60f,22f);
        parts.Add(new Part{name="RoyalHall_Visible",kind=Kind.Visible,a=21f,renderers=room.GetComponentsInChildren<Renderer>(true)});
        // Deliberately omit colliders from the visibility Part: hidden rooms retain safe floors/walls.
        return "Royal hall 28 x 38m; stepped ceilings 8.1/15.5/22.3m, eight ancestor statues, ten vessels, throne, feast benches and 24 treasure coins. Structure "+hallMesh.vertexCount+" vertices; colliders retained after activation.";
    }

    public static string PrepareEnvelopeAndRemovePortal()
    {
        Folder(Dir);
        var temple=GameObject.Find("TEMPLE_Expedition").transform;var p4=temple.Find("P4_Portal");var c=TempleAwakeningP6Build.Controller;c.PreviewReset();
        var mf=temple.Find("Unified_Body").GetComponent<MeshFilter>();var mc=mf.GetComponent<MeshCollider>();
        string sourcePath=Dir+"/Body_BeforeRoyalHall.asset";var source=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(sourcePath);
        if(!source){source=Object.Instantiate(mf.sharedMesh);AssetDatabase.CreateAsset(source,sourcePath);}
        var body=Object.Instantiate(source);var matrix=p4.worldToLocalMatrix*mf.transform.localToWorldMatrix;var vertices=body.vertices;int removed=0;
        for(int sub=0;sub<body.subMeshCount;sub++)
        {
            var old=body.GetTriangles(sub);var kept=new List<int>();
            for(int i=0;i<old.Length;i+=3)
            {
                bool slot=true,side=true;for(int k=0;k<3;k++){var v=matrix.MultiplyPoint3x4(vertices[old[i+k]]);if(Mathf.Abs(v.z-5.31f)>.08f||Mathf.Abs(v.x)>10.25f||v.y>24f||v.y<-.1f)slot=false;if(Mathf.Abs(Mathf.Abs(v.x)-10f)>.25f||v.z< -8.8f||v.z>5.4f||v.y>24f||v.y<-.1f)side=false;}
                slot|=side;
                if(slot)removed++;else{kept.Add(old[i]);kept.Add(old[i+1]);kept.Add(old[i+2]);}
            }
            body.SetTriangles(kept,sub);
        }
        var fitted=Save(body,"Body_RoyalHallEntry");mf.sharedMesh=fitted;mc.sharedMesh=null;mc.sharedMesh=fitted;EditorUtility.SetDirty(mf);EditorUtility.SetDirty(mc);
        var oldPortal=GameObject.Find("HUB_KeepersCourt/Layout/Portal/ExpeditionPortal");
        if(oldPortal)
        {
            var backup=Object.Instantiate(oldPortal);backup.name="Archived_ExpeditionPortal";
            int archiveMesh=0;foreach(var f in backup.GetComponentsInChildren<MeshFilter>(true))if(f.sharedMesh&&string.IsNullOrEmpty(AssetDatabase.GetAssetPath(f.sharedMesh))){var copy=Object.Instantiate(f.sharedMesh);AssetDatabase.CreateAsset(copy,Dir+"/ArchivedPortalMesh_"+(archiveMesh++)+".asset");f.sharedMesh=copy;}
            PrefabUtility.SaveAsPrefabAsset(backup,Dir+"/Archived_ExpeditionPortal.prefab");Object.DestroyImmediate(backup);
            c.enabled=false;
            var barrier=new GameObject("Portal_InteriorBarrier");barrier.transform.SetParent(c.transform,false);
            barrier.transform.SetPositionAndRotation(p4.TransformPoint(new Vector3(0,12f,-8.4f)),p4.rotation);
            var collider=barrier.AddComponent<BoxCollider>();collider.size=new Vector3(20.6f,24f,.2f);collider.enabled=false;c.doorWall=collider;
            System.Func<Renderer[],Renderer[]> Filter=rs=>{var keep=new List<Renderer>();foreach(var r in rs)if(r&&!r.transform.IsChildOf(oldPortal.transform))keep.Add(r);return keep.ToArray();};
            c.originalsAlwaysHidden=Filter(c.originalsAlwaysHidden);c.originalStone=Filter(c.originalStone);
            var lights=new List<UnityEngine.Light>();foreach(var l in c.originalLightsOff)if(l&&!l.transform.IsChildOf(oldPortal.transform))lights.Add(l);c.originalLightsOff=lights.ToArray();
            var fx=p4.GetComponent<PortalFX>();fx.hideWhenActive=Filter(fx.hideWhenActive);fx.lightsHideWhenActive=lights.ToArray();EditorUtility.SetDirty(fx);
            Object.DestroyImmediate(oldPortal);c.enabled=true;
        }
        if(c.doorWall)c.doorWall.transform.SetPositionAndRotation(p4.TransformPoint(new Vector3(0,12f,-8.4f)),p4.rotation);
        EditorUtility.SetDirty(c);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        return "Removed "+removed+" internal slot-wall triangles to open the hall; exterior shell retained. ExpeditionPortal removed from scene after prefab archive; P6 now owns its independent full-width entry blocker.";
    }

    public static string FitGroundPaint()
    {
        Folder(Dir);
        string paint=FitMeshHole(GameObject.Find("VALLEY_Reclaimed/GroundPaint").GetComponent<MeshFilter>(),AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>("Assets/_Game/Art/Hub/PackageF/GroundPaint_F_River_B1.asset"),"GroundPaint_OutsideRoyalHall",false);
        var ground=GameObject.Find("ground").GetComponent<MeshFilter>();
        var source=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(Dir+"/Ground_BeforeRoyalHall.asset");
        if(!source){source=Object.Instantiate(ground.sharedMesh);AssetDatabase.CreateAsset(source,Dir+"/Ground_BeforeRoyalHall.asset");}
        return paint+"\n"+FitMeshHole(ground,source,"Ground_OutsideRoyalHall",true);
    }
    static string FitMeshHole(MeshFilter filter,UnityEngine.Mesh source,string name,bool updateCollider)
    {
        var portal=GameObject.Find("TEMPLE_Expedition/P4_Portal").transform;var matrix=portal.worldToLocalMatrix*filter.transform.localToWorldMatrix;
        var v=new List<Vector3>(source.vertices);var n=new List<Vector3>(source.normals);var uv=new List<Vector2>(source.uv);var uv1=new List<Vector2>(source.uv2);var colour=new List<Color>(source.colors);var tangent=new List<Vector4>(source.tangents);
        bool hasN=n.Count==v.Count,hasUV=uv.Count==v.Count,hasUV1=uv1.Count==v.Count,hasC=colour.Count==v.Count,hasT=tangent.Count==v.Count;
        var local=new List<Vector3>();foreach(var p in v)local.Add(matrix.MultiplyPoint3x4(p));
        float D(int index,int plane){var p=local[index];switch(plane){case 0:return p.x+14.4f;case 1:return 14.4f-p.x;case 2:return p.z+7.85f;default:return 30.4f-p.z;}}
        int Between(int a,int b,float t)
        {
            int index=v.Count;v.Add(Vector3.LerpUnclamped(v[a],v[b],t));local.Add(Vector3.LerpUnclamped(local[a],local[b],t));
            if(hasN)n.Add(Vector3.LerpUnclamped(n[a],n[b],t).normalized);if(hasUV)uv.Add(Vector2.LerpUnclamped(uv[a],uv[b],t));if(hasUV1)uv1.Add(Vector2.LerpUnclamped(uv1[a],uv1[b],t));if(hasC)colour.Add(Color.LerpUnclamped(colour[a],colour[b],t));if(hasT)tangent.Add(Vector4.LerpUnclamped(tangent[a],tangent[b],t));return index;
        }
        List<int> Clip(List<int> poly,int plane,bool inside)
        {
            var output=new List<int>();if(poly.Count==0)return output;int previous=poly[poly.Count-1];float dp=D(previous,plane);bool previousIn=inside?dp>=0f:dp<=0f;
            foreach(int current in poly){float dc=D(current,plane);bool currentIn=inside?dc>=0f:dc<=0f;if(currentIn!=previousIn)output.Add(Between(previous,current,dp/(dp-dc)));if(currentIn)output.Add(current);previous=current;dp=dc;previousIn=currentIn;}return output;
        }
        var triangles=new List<int>[source.subMeshCount];int changed=0;
        for(int sub=0;sub<source.subMeshCount;sub++)
        {
            var output=new List<int>();triangles[sub]=output;var old=source.GetTriangles(sub);
            for(int i=0;i<old.Length;i+=3)
            {
                var polygon=new List<int>{old[i],old[i+1],old[i+2]};bool outside=false;
                for(int plane=0;plane<4;plane++)if(D(old[i],plane)<0&&D(old[i+1],plane)<0&&D(old[i+2],plane)<0){outside=true;break;}
                if(outside){output.Add(old[i]);output.Add(old[i+1]);output.Add(old[i+2]);continue;}
                changed++;
                for(int plane=0;plane<4&&polygon.Count>0;plane++)
                {
                    var exterior=Clip(polygon,plane,false);for(int k=1;k+1<exterior.Count;k++){output.Add(exterior[0]);output.Add(exterior[k]);output.Add(exterior[k+1]);}
                    polygon=Clip(polygon,plane,true);
                }
            }
        }
        var mesh=new UnityEngine.Mesh{name="GroundPaint_OutsideRoyalHall",indexFormat=v.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16};
        mesh.SetVertices(v);if(hasN)mesh.SetNormals(n);if(hasUV)mesh.SetUVs(0,uv);if(hasUV1)mesh.SetUVs(1,uv1);if(hasC)mesh.SetColors(colour);if(hasT)mesh.SetTangents(tangent);
        mesh.subMeshCount=triangles.Length;for(int i=0;i<triangles.Length;i++)mesh.SetTriangles(triangles[i],i);mesh.RecalculateBounds();
        // Preserve paint's colour/tangent channels when updating this saved mesh.
        string path=Dir+"/"+name+".asset";var target=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if(!target){AssetDatabase.CreateAsset(mesh,path);target=mesh;}
        else{target.Clear();target.indexFormat=mesh.indexFormat;target.SetVertices(v);if(hasN)target.SetNormals(n);if(hasUV)target.SetUVs(0,uv);if(hasUV1)target.SetUVs(1,uv1);if(hasC)target.SetColors(colour);if(hasT)target.SetTangents(tangent);target.subMeshCount=triangles.Length;for(int i=0;i<triangles.Length;i++)target.SetTriangles(triangles[i],i);target.RecalculateBounds();EditorUtility.SetDirty(target);Object.DestroyImmediate(mesh);}
        filter.sharedMesh=target;if(updateCollider){var collider=filter.GetComponent<MeshCollider>();collider.sharedMesh=null;collider.sharedMesh=target;EditorUtility.SetDirty(collider);}EditorUtility.SetDirty(filter);AssetDatabase.SaveAssets();
        return name+" trimmed only inside royal-hall footprint: "+changed+" intersecting triangles; original source asset unchanged.";
    }

    public static string Check()
    {
        var c=TempleAwakeningP6Build.Controller;var p4=GameObject.Find("TEMPLE_Expedition/P4_Portal").transform;
        if(GameObject.Find("ExpeditionPortal"))return "FAIL old ExpeditionPortal still in scene";
        var hall=c.transform.Find("A4_Front/A4_Interior");if(!hall)return "FAIL no interior";
        var bounds=hall.GetComponent<MeshFilter>().sharedMesh.bounds;
        if(bounds.size.x<27f||bounds.size.z<37f)return "FAIL royal hall still too small: "+bounds.size;
        var stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneRuin.mat");
        foreach(Transform child in c.transform.Find("A4_Front"))if(child.name.StartsWith("A4_Inner")||child.name.StartsWith("A4_Flank")||child.name.StartsWith("A4_Upper"))if(child.GetComponent<Renderer>().sharedMaterials[0]!=stone)return "FAIL facade not Hub_StoneRuin";
        float oldT=c.T,oldIdle=c.IdleSeconds;int roof=0,total=0;
        try
        {
            c.SetState(0f,0f);Physics.SyncTransforms();
            foreach(float x in new[]{-9f,-5f,-1f,1f,5f,9f})foreach(float z in new[]{-7f,-5.2f,-2f,0f,2.5f,4.8f})
            {
                total++;float expect=z< -4.69f?8.9f:z<1.31f?16.9f:23.9f;
                var origin=p4.TransformPoint(new Vector3(x,40f,z));RaycastHit h;
                if(Physics.Raycast(origin,Vector3.down,out h,50f,~0,QueryTriggerInteraction.Ignore)&&Mathf.Abs(p4.InverseTransformPoint(h.point).y-expect)<.2f)roof++;
            }
            if(roof!=total)return "FAIL stepped roof closure "+roof+"/"+total;
            c.SetState(1f,0f);foreach(var r in hall.GetComponentsInChildren<Renderer>(true))if(r.forceRenderingOff)return "FAIL persistent interior hidden after portal activation";
            bool fittedCollider=false;foreach(var col in hall.GetComponents<MeshCollider>())if(col.enabled&&col.sharedMesh==hall.GetComponent<MeshFilter>().sharedMesh)fittedCollider=true;
            if(!fittedCollider)return "FAIL fitted hall collision mesh missing";
            foreach(float x in new[]{-12f,0f,12f})foreach(float z in new[]{5f,10f,15f,20f,24f})if(!Physics.Raycast(p4.TransformPoint(new Vector3(x,3f,z)),Vector3.down,4f,~0,QueryTriggerInteraction.Ignore))return "FAIL hall floor missing";
            if(!c.doorWall||!c.doorWall.enabled)return "FAIL portal does not seal hall";
            return "PASS old portal removed; 28x38m hall; exact Hub_StoneRuin facade; stepped roof closure "+roof+"/"+total+"; interior retained and safely collidable behind active barrier.";
        }
        finally{c.SetState(oldT,oldIdle);Physics.SyncTransforms();}
    }
    public static string EnvelopeCheck()
    {
        var body=GameObject.Find("TEMPLE_Expedition/Unified_Body").GetComponent<MeshFilter>();
        var portal=GameObject.Find("TEMPLE_Expedition/P4_Portal").transform;
        var source=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(Dir+"/Body_BeforeRoyalHall.asset");
        var matrix=portal.worldToLocalMatrix*body.transform.localToWorldMatrix;var vertices=source.vertices;for(int i=0;i<vertices.Length;i++)vertices[i]=matrix.MultiplyPoint3x4(vertices[i]);var triangles=source.triangles;
        var hall=GameObject.Find("P6_TempleAwakening").transform.Find("A4_Front/A4_Interior").GetComponent<MeshFilter>();
        float clearance=999f;int checkedPoints=0;var cache=new Dictionary<Vector2,float>();
        foreach(var p in hall.sharedMesh.vertices)
        {
            if(p.y<6f)continue;
            var key=new Vector2(Mathf.Max(10.5f,Mathf.Abs(p.x)),p.z);
            if(!cache.TryGetValue(key,out float roof))
            {
                roof=-999f;
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var a=vertices[triangles[i]];var b=vertices[triangles[i+1]];var c=vertices[triangles[i+2]];
                    float d=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);if(Mathf.Abs(d)<.00001f)continue;
                    float u=((b.z-c.z)*(key.x-c.x)+(c.x-b.x)*(key.y-c.z))/d;
                    float w=((c.z-a.z)*(key.x-c.x)+(a.x-c.x)*(key.y-c.z))/d;float q=1-u-w;
                    if(u>=-.00001f&&w>=-.00001f&&q>=-.00001f)roof=Mathf.Max(roof,u*a.y+w*b.y+q*c.y);
                }
                cache[key]=roof;
            }
            clearance=Mathf.Min(clearance,roof-p.y);checkedPoints++;
        }
        // The original centre slot had no roof; use the adjacent intact tier profile at |x|>=10.5 as its envelope.
        if(clearance<.15f)return "FAIL interior exceeds measured tier envelope: clearance="+clearance;
        var ground=GameObject.Find("ground").GetComponent<MeshCollider>();int intrusive=0;
        foreach(float x in new[]{-12f,-6f,0f,6f,12f})foreach(float z in new[]{-5f,3f,11f,19f,27f})
            if(ground.Raycast(new Ray(portal.TransformPoint(new Vector3(x,10f,z)),Vector3.down),out var hit,20f)&&portal.InverseTransformPoint(hit.point).y>.25f)intrusive++;
        return (intrusive==0?"PASS":"FAIL")+" interior-envelope points="+checkedPoints+", minimum clearance="+clearance+"m; terrain intrusion rays="+intrusive+"/25";
    }
    public static string RuntimeSmokeCheck()
    {
        if(!Application.isPlaying)return "FAIL runtime check requires Play";
        var c=TempleAwakeningP6Build.Controller;var hall=c.transform.Find("A4_Front/A4_Interior");
        c.SetAwakened(true);c.Step(c.duration+1f);
        if(c.T<1f||!c.doorWall.enabled)return "FAIL awakening did not seal the royal hall";
        foreach(var r in hall.GetComponentsInChildren<Renderer>())if(r.forceRenderingOff)return "FAIL runtime persistent interior hidden";
        foreach(var collider in hall.GetComponentsInChildren<Collider>())if(!collider.enabled)return "FAIL runtime hidden interior lost floor/walls";
        c.SetAwakened(false);c.Step(c.duration);
        if(c.T>0f||c.doorWall.enabled||hall.GetComponent<Renderer>().forceRenderingOff)return "FAIL runtime reverse did not reopen the hall";
        return "PASS Play awakening: room retained and ground door sealed, colliders retained; reverse reopened furnished hall";
    }
    public static string Renders()
    {
        Directory.CreateDirectory("Docs/Hub/Overnight/reports/V3");
        var c=TempleAwakeningP6Build.Controller;var p4=GameObject.Find("TEMPLE_Expedition/P4_Portal").transform;var sb=new System.Text.StringBuilder();
        System.Action<string,float,Vector3,Vector3,float> Shot=(name,time,cam,look,fov)=>sb.AppendLine(AwakeningRender.Shot("V3/"+name,time,c.transform.InverseTransformPoint(p4.TransformPoint(cam)),c.transform.InverseTransformPoint(p4.TransformPoint(look)),fov));
        Shot("dormant_front",0,new Vector3(0,3,-28),new Vector3(0,12,0),58);
        Shot("dormant_high",0,new Vector3(-26,35,-24),new Vector3(0,14,4),55);
        Shot("roof_close",0,new Vector3(-15,30,-2),new Vector3(0,17,2),55);
        Shot("door",0,new Vector3(2,1.8f,-14),new Vector3(0,1.7f,-7),60);
        Shot("hall_from_entry",0,new Vector3(0,1.9f,-6.5f),new Vector3(0,5,26),75);
        Shot("hall_nave",0,new Vector3(-2,2,4),new Vector3(0,8,26),80);
        Shot("hall_treasury",0,new Vector3(1,2,10),new Vector3(10,2,18),75);
        Shot("hall_throne",0,new Vector3(-3,2.5f,18),new Vector3(0,3.7f,27),65);
        Shot("hall_reverse",0,new Vector3(3,3,25),new Vector3(0,7,-6),80);
        Shot("transform",24,new Vector3(-22,12,-22),new Vector3(0,13,2),60);
        Shot("awake",40,new Vector3(-22,20,-28),new Vector3(0,15,4),60);
        return sb.ToString();
    }
}
#endif
