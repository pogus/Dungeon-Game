#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;

public static class TempleFixesV5
{
    public const string Report="Docs/Hub/Overnight/reports/V5";
    public const string Art="Assets/_Game/Art/Hub/Temple/V5";
    static Transform Frame=>GameObject.Find("TEMPLE_Expedition/P4_Portal").transform;
    struct Vertex
    {
        public Vector3 p,n;public Vector2 uv,uv2;
        public static Vertex Lerp(Vertex a,Vertex b,float t)=>new Vertex{p=Vector3.Lerp(a.p,b.p,t),n=Vector3.Lerp(a.n,b.n,t).normalized,uv=Vector2.Lerp(a.uv,b.uv,t),uv2=Vector2.Lerp(a.uv2,b.uv2,t)};
    }
    // Subtract a portal-local box, retaining UVs/normals and all source meshes as assets.
    static Mesh Outside(Mesh source,Matrix4x4 toFrame,Bounds cut,bool keepInside=false)
    {
        var verts=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var uv2=new List<Vector2>();var subs=new List<int>[source.subMeshCount];
        var p=source.vertices;var n=source.normals;var u=source.uv;var u2=source.uv2;
        Action<List<Vertex>,List<int>> emit=(poly,ids)=>{if(poly.Count<3)return;int start=verts.Count;foreach(var v in poly){verts.Add(v.p);normals.Add(v.n);uv.Add(v.uv);uv2.Add(v.uv2);}for(int j=1;j<poly.Count-1;j++){ids.Add(start);ids.Add(start+j);ids.Add(start+j+1);}};
        for(int sub=0;sub<subs.Length;sub++)
        {
            subs[sub]=new List<int>();var ids=source.GetTriangles(sub);
            for(int k=0;k<ids.Length;k+=3)
            {
                var poly=new List<Vertex>();for(int j=0;j<3;j++){int i=ids[k+j];poly.Add(new Vertex{p=p[i],n=n.Length>i?n[i]:Vector3.up,uv=u.Length>i?u[i]:Vector2.zero,uv2=u2.Length>i?u2[i]:Vector2.zero});}
                var bounds=new Bounds(toFrame.MultiplyPoint3x4(poly[0].p),Vector3.zero);bounds.Encapsulate(toFrame.MultiplyPoint3x4(poly[1].p));bounds.Encapsulate(toFrame.MultiplyPoint3x4(poly[2].p));
                if(!bounds.Intersects(cut)){if(!keepInside)emit(poly,subs[sub]);continue;}
                for(int plane=0;plane<6&&poly.Count>0;plane++)
                {
                    int axis=plane/2;float sign=plane%2==0?1:-1;float edge=plane%2==0?cut.min[axis]:cut.max[axis];
                    Func<Vertex,float> dist=v=>sign*(toFrame.MultiplyPoint3x4(v.p)[axis]-edge);
                    var inside=new List<Vertex>();var outside=new List<Vertex>();
                    for(int j=0;j<poly.Count;j++)
                    {
                        var a=poly[j];var b=poly[(j+1)%poly.Count];float da=dist(a),db=dist(b);
                        if(da>=0)inside.Add(a);else outside.Add(a);
                        if((da<0)!=(db<0)){var v=Vertex.Lerp(a,b,da/(da-db));inside.Add(v);outside.Add(v);}
                    }
                    if(!keepInside)emit(outside,subs[sub]);poly=inside;
                }
                if(keepInside)emit(poly,subs[sub]);
            }
        }
        var mesh=new Mesh();mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.SetVertices(verts);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetUVs(1,uv2);mesh.subMeshCount=subs.Length;
        for(int i=0;i<subs.Length;i++)mesh.SetTriangles(subs[i],i);mesh.RecalculateBounds();return mesh;
    }
    static Mesh Save(Mesh mesh,string name)
    {
        if(!AssetDatabase.IsValidFolder(Art))AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/Temple","V5");
        string path=Art+"/"+name+".asset";
        if(AssetDatabase.LoadAssetAtPath<Mesh>(path))throw new InvalidOperationException("Archive existing V5 asset before rebuilding: "+path);
        mesh.name=name;AssetDatabase.CreateAsset(mesh,path);return mesh;
    }
    static GameObject MeshObject(string name,Transform parent,Mesh mesh)
    {
        var go=new GameObject(name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=Save(mesh,name);
        go.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneRuin.mat");
        go.AddComponent<MeshCollider>().sharedMesh=go.GetComponent<MeshFilter>().sharedMesh;return go;
    }
    public static string SealHall()
    {
        var hall=TempleAwakeningP6Build.Controller.transform.Find("A4_Front/A4_Interior");
        if(hall.Find("V5_RiserCornerSeals"))throw new InvalidOperationException("V5 hall seals already installed; inspect in place instead of replaying source meshes.");
        var mb=new TempleFrontA4.MB(1);
        mb.Box(0,-14.4f,16.5f,1.75f,-9.79f,22.31f,2.15f);
        mb.Box(0,9.79f,16.5f,1.75f,14.4f,22.31f,2.15f);
        var go=MeshObject("V5_RiserCornerSeals",hall,mb.ToMesh());
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);AssetDatabase.SaveAssets();
        return "Added two closed stone riser patches: 48 vertices / 24 triangles; inside and outside faces.";
    }
    public static string RestorePortal()
    {
        var c=TempleAwakeningP6Build.Controller;
        if(c.transform.Find("V4_SealedAccess/V5_PortalStoneHood"))throw new InvalidOperationException("V5 portal already restored; inspect in place instead of replaying source meshes.");
        c.SetState(0,0);var parts=new List<TempleAwakeningP6.Part>(c.parts);
        Frame.Find("Visuals").localPosition=Vector3.zero;
        var barrier=(BoxCollider)c.doorWall;barrier.transform.SetPositionAndRotation(Frame.TransformPoint(new Vector3(0,7.15f,.9f)),Frame.rotation);
        barrier.center=new Vector3(0,4.85f,0);barrier.size=new Vector3(20.6f,24f,.9f);
        var cut=new Bounds(new Vector3(0,8.43f,-4),new Vector3(19f,16.36f,11f));
        foreach(var t in new[]{c.transform.Find("A4_Front/A4_Interior"),c.transform.Find("V4_SealedAccess/Permanent_StoneBacking")})
        {
            var mf=t.GetComponent<MeshFilter>();var source=mf.sharedMesh;var matrix=Frame.worldToLocalMatrix*t.localToWorldMatrix;
            mf.sharedMesh=Save(Outside(source,matrix,cut),"PortalClear_"+t.name);
            // Retain old collider definitions, disabled; new mesh collider follows the clipped geometry.
            foreach(var col in t.GetComponents<Collider>())col.enabled=false;
            t.gameObject.AddComponent<MeshCollider>().sharedMesh=mf.sharedMesh;
            for(int side=-1;side<=1;side+=2)
            {
                var half=new Bounds(new Vector3(side*4.75f,8.43f,-4),new Vector3(9.5f,16.36f,11f));
                var go=new GameObject("V5_PortalClearance_"+t.name+"_"+side);go.transform.SetParent(t,false);
                go.AddComponent<MeshFilter>().sharedMesh=Save(Outside(source,matrix,half,true),go.name);var mats=t.GetComponent<Renderer>().sharedMaterials;
                for(int i=0;i<mats.Length;i++)if(mats[i]&&mats[i].shader.name.Contains("/Stone"))mats[i]=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneRuin.mat");
                go.AddComponent<MeshRenderer>().sharedMaterials=mats;
                var col=go.AddComponent<MeshCollider>();col.sharedMesh=go.GetComponent<MeshFilter>().sharedMesh;
                go.transform.SetParent(c.transform.Find("V4_SealedAccess"),true);
                var pos=c.transform.InverseTransformPoint(go.transform.position);var rot=Quaternion.Inverse(c.transform.rotation)*go.transform.rotation;
                parts.Add(new TempleAwakeningP6.Part{name=go.name,kind=TempleAwakeningP6.Kind.Slab,tr=go.transform,p0=pos,p1=pos+c.transform.InverseTransformVector(Frame.right*(side*10.3f)),r0=rot,r1=rot,a=23,b=3.5f,c=26.7f,renderers=new[]{go.GetComponent<Renderer>()},colliders=new Collider[]{col}});
            }
        }
        // The revealed portal receives a closed stone hood; the dormant stepped caps remain on their existing timeline.
        var mb=new TempleFrontA4.MB(1);mb.Box(0,-9.5f,16.61f,-7.85f,9.5f,16.85f,1.51f);
        mb.Box(0,-9.7f,.25f,-7.85f,-9.5f,16.85f,1.51f);mb.Box(0,9.5f,.25f,-7.85f,9.7f,16.85f,1.51f);
        mb.Box(0,-9.5f,.25f,1.51f,-.9f,2.94f,1.75f);mb.Box(0,.9f,.25f,1.51f,9.5f,2.94f,1.75f);mb.Box(0,-9.5f,2.94f,1.51f,9.5f,16.85f,1.75f);
        var hood=MeshObject("V5_PortalStoneHood",c.transform.Find("V4_SealedAccess"),mb.ToMesh());
        var hp=c.transform.InverseTransformPoint(hood.transform.position);var hr=Quaternion.Inverse(c.transform.rotation)*hood.transform.rotation;
        parts.Add(new TempleAwakeningP6.Part{name=hood.name,kind=TempleAwakeningP6.Kind.Rise,tr=hood.transform,p0=hp,p1=hp,r0=hr,r1=hr,a=20.4f,b=.1f,renderers=new[]{hood.GetComponent<Renderer>()},colliders=hood.GetComponents<Collider>()});
        c.parts=parts.ToArray();c.SetState(0,0);EditorUtility.SetDirty(c);UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(c.gameObject.scene);AssetDatabase.SaveAssets();
        return "Restored Visuals local position zero and original blocker pose. Front obstructions now follow existing slab timing 23-26.7 seconds; revealed portal has a closed stone hood.";
    }
    public static string MoveAccessToAltar()
    {
        var c=TempleAwakeningP6Build.Controller;c.SetState(0,0);var old=c.upperAccess;var root=old.transform;
        var altar=GameObject.Find("TEMPLE_Expedition/Sanctuary_Altar").transform;var mf=altar.GetComponent<MeshFilter>();
        if(altar.GetComponent<TempleUpperAccess>())throw new InvalidOperationException("V5 altar access already installed; inspect in place instead of replaying source meshes.");
        var centre=Frame.InverseTransformPoint(altar.GetComponent<Renderer>().bounds.center);float x=centre.x,z=centre.z,top=centre.y-.5f;
        var shaft=new Bounds(new Vector3(x,(top+22.2f)/2,z),new Vector3(2.4f,top-22.2f+.04f,2.4f));
        foreach(var target in new[]{GameObject.Find("TEMPLE_Expedition/Unified_Body").transform,c.transform.Find("A4_Front/A4_Interior")})
        {
            var filter=target.GetComponent<MeshFilter>();var cut=Save(Outside(filter.sharedMesh,Frame.worldToLocalMatrix*target.localToWorldMatrix,shaft),"AltarShaft_"+target.name);
            filter.sharedMesh=cut;foreach(var col in target.GetComponents<MeshCollider>())if(col.enabled)col.sharedMesh=cut;
        }
        // Close the old front access permanently; retain its mesh assets and disabled component for recovery.
        old.stone.localPosition=old.closedPosition;var cover=old.stone.Find("Hatch_HoleCover");if(cover)cover.gameObject.SetActive(false);
        var solid=new TempleFrontA4.MB(1);solid.Box(0,-1.2f,16.6f,1.6f,1.2f,16.86f,4f);solid.Box(0,-9.79f,16.5f,1.75f,9.79f,22.31f,2.15f);
        MeshObject("V5_RestoredFrontStone",root,solid.ToMesh());
        var leaf=new GameObject("Sanctuary_AltarSlab");leaf.transform.SetParent(altar,false);leaf.AddComponent<MeshFilter>().sharedMesh=mf.sharedMesh;
        leaf.AddComponent<MeshRenderer>().sharedMaterials=altar.GetComponent<Renderer>().sharedMaterials;leaf.AddComponent<MeshCollider>().sharedMesh=mf.sharedMesh;
        altar.GetComponent<Renderer>().enabled=false;foreach(var col in altar.GetComponents<Collider>())col.enabled=false;
        var access=altar.gameObject.AddComponent<TempleUpperAccess>();access.controller=c;access.stone=leaf.transform;access.closedPosition=Vector3.zero;
        access.openOffset=altar.InverseTransformVector(Frame.right*4.5f);access.travelSeconds=2.5f;
        var anchor=new GameObject("V5_AltarInteractPoint").transform;anchor.SetParent(root,false);anchor.localPosition=new Vector3(x,top+1,z-2.05f);access.interactionPoint=anchor;
        var rope=old.rope;access.rope=rope;
        var rm=new TempleFrontA4.MB(1);rm.Prism(0,new Vector3(x,1.5f,z),.07f,top-1.4f,8);rope.GetComponent<MeshFilter>().sharedMesh=Save(rm.ToMesh(),"AltarRope");
        var climb=rope.gameObject.AddComponent<ClimbableRope>();climb.access=access;climb.bottom=new Vector3(x,1.24f,z);climb.top=new Vector3(x,top+.05f,z);
        climb.upperLanding=new Vector3(x,top+.05f,z-2.4f);climb.lowerLanding=new Vector3(x,1.24f,z-1.3f);
        var oldClimb=root.GetComponent<ClimbableRope>();oldClimb.enabled=false;
        var lower=root.Find("LowerLatch");lower.localPosition=new Vector3(x,2.4f,z);lower.GetComponent<TempleLowerAccess>().access=access;
        // Closed lining through the thickness between the royal hall ceiling and sanctuary roof.
        var lining=new TempleFrontA4.MB(1);lining.Box(0,x-1.4f,22.3f,z-1.4f,x-1.2f,top,z+1.4f);lining.Box(0,x+1.2f,22.3f,z-1.4f,x+1.4f,top,z+1.4f);
        lining.Box(0,x-1.2f,22.3f,z-1.4f,x+1.2f,top,z-1.2f);lining.Box(0,x-1.2f,22.3f,z+1.2f,x+1.2f,top,z+1.4f);
        MeshObject("V5_AltarShaftLining",root,lining.ToMesh());
        old.enabled=false;c.upperAccess=access;c.SetState(0,0);access.Evaluate();EditorUtility.SetDirty(c);EditorUtility.SetDirty(access);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(c.gameObject.scene);AssetDatabase.SaveAssets();
        return "Altar access installed at portal-local "+centre+"; rope bottom "+climb.bottom+" top "+climb.top+"; upper landing "+climb.upperLanding+"; old crown and shaft sealed.";
    }
    public static string Render(string name)
    {
        Directory.CreateDirectory(Report);HubShots.OutputDir=Path.GetFullPath(Report);HubShots.OutlineOff=false;
        var c=TempleAwakeningP6Build.Controller;float old=c.T,idle=c.IdleSeconds;
        try { foreach(float t in new[]{0f,1f}) { c.SetState(t,0);HubShots.Shoot(name+"_hall_"+t,Frame.TransformPoint(new Vector3(0,2,20)),Frame.TransformPoint(new Vector3(0,16,2)),75);HubShots.Shoot(name+"_front_"+t,Frame.TransformPoint(new Vector3(38,30,-48)),Frame.TransformPoint(new Vector3(0,12,5)),65); } }
        finally{c.SetState(old,idle);}return "Saved dormant/awake hall and front renders to "+Report;
    }
    public static string ShaftCheck()
    {
        var c=TempleAwakeningP6Build.Controller;float old=c.T,idle=c.IdleSeconds;int count=0;
        try
        {
            c.SetState(1,0);c.upperAccess.SetOpen(true);c.upperAccess.Advance(5);Physics.SyncTransforms();var rope=c.upperAccess.rope.GetComponent<ClimbableRope>();
            for(float y=rope.bottom.y+.15f;y<=rope.top.y+.1f;y+=.25f)
            {
                var p=rope.Grip(y);var hits=Physics.OverlapCapsule(p+Vector3.up*.31f,p+Vector3.up*1.49f,.3f,~0,QueryTriggerInteraction.Ignore);
                if(hits.Length>0)return "FAIL shaft capsule height="+y+" collider="+hits[0].name;count++;
            }
            var a=rope.Grip(rope.top.y);var b=rope.transform.TransformPoint(rope.upperLanding);var delta=b-a;
            if(Physics.CapsuleCast(a+Vector3.up*.31f,a+Vector3.up*1.49f,.3f,delta.normalized,out var hit,delta.magnitude,~0,QueryTriggerInteraction.Ignore))return "FAIL upper landing capsule path "+hit.collider.name;
            return "PASS shaft body capsules "+count+"/"+count+" and upper landing capsule cast";
        }
        finally{c.SetState(0,0);c.SetState(old,idle);Physics.SyncTransforms();}
    }
    public static string VerifyAll()
    {
        var log=new StringBuilder();log.AppendLine(TempleCompletionV4.Check());log.AppendLine(TempleCompletionV4.GapCheck());
        log.AppendLine(ShaftCheck());log.AppendLine(PortalSightCheck());log.AppendLine(HallFan("hall_final"));log.AppendLine(HallFan("hall_hatch_open",true));log.AppendLine(TempleFrontA4.Tests());
        log.AppendLine(RoyalHallV3.Check());log.AppendLine(RoyalHallV3.EnvelopeCheck());log.AppendLine(PlatformA2.WalkTests());log.AppendLine(A5Checks.Run());
        File.WriteAllText(Report+"/verification.txt",log.ToString());return log.ToString();
    }
    public static string WeldGeneratedMeshes()
    {
        var report=new StringBuilder();
        foreach(var guid in AssetDatabase.FindAssets("t:Mesh",new[]{Art}))
        {
            var m=AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(guid));int before=m.vertexCount;
            var p=m.vertices;var n=m.normals;var u=m.uv;var u2=m.uv2;var map=new Dictionary<Vertex,int>();var remap=new int[p.Length];
            var vp=new List<Vector3>();var vn=new List<Vector3>();var vu=new List<Vector2>();var vu2=new List<Vector2>();
            for(int i=0;i<p.Length;i++)
            {
                var v=new Vertex{p=p[i],n=n[i],uv=u.Length>i?u[i]:Vector2.zero,uv2=u2.Length>i?u2[i]:Vector2.zero};
                if(!map.TryGetValue(v,out int index)){index=vp.Count;map.Add(v,index);vp.Add(v.p);vn.Add(v.n);vu.Add(v.uv);vu2.Add(v.uv2);}remap[i]=index;
            }
            var subs=new int[m.subMeshCount][];for(int i=0;i<subs.Length;i++){subs[i]=m.GetTriangles(i);for(int j=0;j<subs[i].Length;j++)subs[i][j]=remap[subs[i][j]];}
            m.Clear();m.SetVertices(vp);m.SetNormals(vn);m.SetUVs(0,vu);m.SetUVs(1,vu2);m.subMeshCount=subs.Length;for(int i=0;i<subs.Length;i++)m.SetTriangles(subs[i],i);m.RecalculateBounds();EditorUtility.SetDirty(m);
            report.AppendLine(m.name+": "+before+" -> "+m.vertexCount+" vertices; "+m.triangles.Length/3+" triangles (unchanged). Normal and UV seams preserved.");
        }
        AssetDatabase.SaveAssets();File.WriteAllText(Report+"/mesh_counts.txt",report.ToString());return report.ToString();
    }
    static void ReplaceGenerated(Mesh mesh,string name)
    {
        var existing=AssetDatabase.LoadAssetAtPath<Mesh>(Art+"/"+name+".asset");
        if(!existing)throw new InvalidOperationException("Missing generated mesh "+name);
        existing.Clear();existing.SetVertices(mesh.vertices);existing.SetNormals(mesh.normals);existing.SetUVs(0,new List<Vector2>(mesh.uv));existing.SetUVs(1,new List<Vector2>(mesh.uv2));existing.subMeshCount=mesh.subMeshCount;
        for(int i=0;i<mesh.subMeshCount;i++)existing.SetTriangles(mesh.GetTriangles(i),i);existing.RecalculateBounds();EditorUtility.SetDirty(existing);
    }
    public static string ReduceCutTessellation()
    {
        var c=TempleAwakeningP6Build.Controller;c.SetState(0,0);var cut=new Bounds(new Vector3(0,8.43f,-4),new Vector3(19,16.36f,11));
        foreach(var pair in new[]{new[]{"A4_Interior","RoyalHall_AccessPassage"},new[]{"Permanent_StoneBacking","SealedBacking"}})
        {
            var source=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/Temple/V4/"+pair[1]+".asset");
            ReplaceGenerated(Outside(source,Matrix4x4.identity,cut),"PortalClear_"+pair[0]);
            foreach(int side in new[]{-1,1})ReplaceGenerated(Outside(source,Matrix4x4.identity,new Bounds(new Vector3(side*4.75f,8.43f,-4),new Vector3(9.5f,16.36f,11)),true),"V5_PortalClearance_"+pair[0]+"_"+side);
        }
        var rope=c.upperAccess.rope.GetComponent<ClimbableRope>();float top=rope.top.y-.05f;
        var shaft=new Bounds(new Vector3(rope.top.x,(top+22.2f)/2,rope.top.z),new Vector3(2.4f,top-22.2f+.04f,2.4f));
        ReplaceGenerated(Outside(AssetDatabase.LoadAssetAtPath<Mesh>(Art+"/PortalClear_A4_Interior.asset"),Matrix4x4.identity,shaft),"AltarShaft_A4_Interior");
        var body=GameObject.Find("TEMPLE_Expedition/Unified_Body").transform;
        ReplaceGenerated(Outside(AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/Temple/V3/Body_RoyalHallEntry.asset"),Frame.worldToLocalMatrix*body.localToWorldMatrix,shaft),"AltarShaft_Unified_Body");
        var result=WeldGeneratedMeshes();
        RefreshGeneratedColliders();
        Physics.SyncTransforms();return result;
    }
    public static void RefreshGeneratedColliders()
    {
        foreach(var col in UnityEngine.Object.FindObjectsByType<MeshCollider>())
        {
            var mf=col.GetComponent<MeshFilter>();
            if(!mf||!mf.sharedMesh||!AssetDatabase.GetAssetPath(mf.sharedMesh).StartsWith(Art+"/"))continue;
            // Mesh.Clear may detach a disabled collider. Recover from its renderer, not the now-null collider reference.
            // Retained source colliders deliberately keep their original V3/V4 assets and remain disabled.
            if(col.sharedMesh&&!AssetDatabase.GetAssetPath(col.sharedMesh).StartsWith(Art+"/"))continue;
            col.sharedMesh=null;col.sharedMesh=mf.sharedMesh;EditorUtility.SetDirty(col);
        }
    }
    public static string PortalSightCheck()
    {
        var c=TempleAwakeningP6Build.Controller;float old=c.T,idle=c.IdleSeconds;int clear=0;
        try
        {
            if(Frame.Find("Visuals").localPosition!=Vector3.zero)return "FAIL original portal visuals pose";
            if(Vector3.Distance(Frame.InverseTransformPoint(c.doorWall.transform.position),new Vector3(0,7.15f,.9f))>.001f)return "FAIL original portal blocker pose";
            c.SetState(1,0);Physics.SyncTransforms();
            foreach(float x in new[]{-4f,0f,4f})foreach(float y in new[]{2f,5f,9f,12f})
            {
                var origin=Frame.TransformPoint(new Vector3(0,1.8f,-14));var d=Frame.TransformPoint(new Vector3(x,y,-1))-origin;
                if(Physics.Raycast(origin,d.normalized,out var hit,d.magnitude,~0,QueryTriggerInteraction.Ignore))return "FAIL portal face obstructed by "+hit.collider.name;clear++;
            }
            return "PASS original portal/blocker pose; portal face sight lines "+clear+"/12";
        }
        finally{c.SetState(old,idle);Physics.SyncTransforms();}
    }
    struct Face { public Vector3 a,b,c; }
    sealed class Surface { public Bounds bounds; public List<Face> faces=new List<Face>(); }
    static List<Surface> Surfaces()
    {
        var list=new List<Surface>();
        var temple=GameObject.Find("TEMPLE_Expedition").transform;var animated=TempleAwakeningP6Build.Controller.transform;
        foreach(var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>())
        {
            if(!mf.transform.IsChildOf(temple)&&!mf.transform.IsChildOf(animated))continue;
            var r=mf.GetComponent<Renderer>();if(!r||!r.enabled||r.forceRenderingOff||!mf.sharedMesh)continue;
            // Only structural stone counts. Decorations/energy cannot falsely seal the hall.
            var mats=r.sharedMaterials;var m=mf.sharedMesh;var v=m.vertices;var tr=Frame.worldToLocalMatrix*mf.transform.localToWorldMatrix;
            var surface=new Surface();bool first=true;
            for(int s=0;s<m.subMeshCount;s++)
            {
                if(s>=mats.Length||!mats[s]||!mats[s].shader.name.Contains("/Stone"))continue;
                var ids=m.GetTriangles(s);
                for(int i=0;i<ids.Length;i+=3)
                {
                    var f=new Face{a=tr.MultiplyPoint3x4(v[ids[i]]),b=tr.MultiplyPoint3x4(v[ids[i+1]]),c=tr.MultiplyPoint3x4(v[ids[i+2]])};
                    surface.faces.Add(f);if(first){surface.bounds=new Bounds(f.a,Vector3.zero);first=false;}
                    surface.bounds.Encapsulate(f.a);surface.bounds.Encapsulate(f.b);surface.bounds.Encapsulate(f.c);
                }
            }
            if(!first)list.Add(surface);
        }
        return list;
    }
    static bool Hit(List<Surface> surfaces,Vector3 origin,Vector3 direction)
    {
        var ray=new Ray(origin,direction);
        foreach(var s in surfaces)
        {
            if(!s.bounds.IntersectRay(ray,out float distance)||distance>70)continue;
            foreach(var f in s.faces)
            {
                var e1=f.b-f.a;var e2=f.c-f.a;var p=Vector3.Cross(direction,e2);float det=Vector3.Dot(e1,p);
                if(det<.000001f)continue; // Front faces only, exactly as the opaque stone shader renders.
                var t=origin-f.a;float u=Vector3.Dot(t,p)/det;if(u<0||u>1)continue;
                var q=Vector3.Cross(t,e1);float w=Vector3.Dot(direction,q)/det;if(w<0||u+w>1)continue;
                float d=Vector3.Dot(e2,q)/det;if(d>.002f&&d<70)return true;
            }
        }
        return false;
    }
    public static string HallFan(string label,bool hatchOpen=false)
    {
        Directory.CreateDirectory(Report);var c=TempleAwakeningP6Build.Controller;float old=c.T,idle=c.IdleSeconds;var log=new StringBuilder();int total=0,miss=0,door=0;
        try
        {
            foreach(float state in new[]{0f,1f})
            {
                c.SetState(state,0);if(hatchOpen&&state==1){c.upperAccess.SetOpen(true);c.upperAccess.Advance(5);}var surfaces=Surfaces();int misses=0;
                foreach(float x in new[]{-13.5f,-9f,0f,9f,13.5f})foreach(float z in new[]{-6f,0f,3f,15f,29f})foreach(float y in new[]{1.8f,4f})
                foreach(float elevation in new[]{-30f,0f,15f,30f,45f,60f,80f})for(int yaw=0;yaw<360;yaw+=3)
                {
                    var o=new Vector3(x,y,z);var d=Quaternion.Euler(-elevation,yaw,0)*Vector3.forward;
                    // The designed ground doorway is an opening, not a wall defect.
                    float t=(-7.5f-o.z)/d.z;var p=o+d*t;
                    if(d.z<0&&t>0&&Mathf.Abs(p.x)<.91f&&p.y>0&&p.y<2.95f){door++;continue;}
                    // Awake front vestibule is outside the restored portal; its enlarged entrance is intentional.
                    if(state==1&&o.z<1.51f&&Mathf.Abs(o.x)<9.5f&&d.z<0&&t>0&&Mathf.Abs(p.x)<9.5f&&p.y>.25f&&p.y<16.61f){door++;continue;}
                    if(hatchOpen&&state==1&&d.y>0)
                    {
                        var rope=c.upperAccess.rope.GetComponent<ClimbableRope>();var a=o+d*((22.3f-o.y)/d.y);var b=o+d*((rope.top.y-o.y)/d.y);
                        if(Mathf.Abs(a.x-rope.top.x)<1.2f&&Mathf.Abs(a.z-rope.top.z)<1.2f&&Mathf.Abs(b.x-rope.top.x)<1.2f&&Mathf.Abs(b.z-rope.top.z)<1.2f){door++;continue;}
                    }
                    total++;if(Hit(surfaces,o,d))continue;
                    miss++;misses++;if(misses<100)log.AppendLine("MISS state="+state+" origin="+o+" direction="+d+" yaw="+yaw+" elevation="+elevation);
                }
                log.AppendLine("State "+state+" misses="+misses);
            }
        }
        finally{c.SetState(0,0);c.SetState(old,idle);}
        string summary=(miss==0?"PASS":"FAIL")+" front-face hall rays "+(total-miss)+"/"+total+"; misses="+miss+"; designed doorway exclusions="+door;
        log.AppendLine(summary);File.WriteAllText(Report+"/"+label+".txt",log.ToString());return summary;
    }
}
#endif
