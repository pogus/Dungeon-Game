#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Local return faces around the existing terrace opening. No central portal canopy.</summary>
public static class TempleSeamsV8
{
    const string Folder="Assets/_Game/Art/Hub/Temple/V8",Reports="Docs/Hub/Overnight/reports/V8/";
    static UnityEngine.Mesh Save(UnityEngine.Mesh mesh,string name)
    {
        var path=Folder+"/"+name+".asset";var old=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if(!old){mesh.name=name;AssetDatabase.CreateAsset(mesh,path);return mesh;}
        old.Clear();old.vertices=mesh.vertices;old.normals=mesh.normals;old.uv=mesh.uv;old.uv2=mesh.uv2;old.subMeshCount=mesh.subMeshCount;
        for(int s=0;s<mesh.subMeshCount;s++)old.SetTriangles(mesh.GetTriangles(s),s);old.RecalculateBounds();EditorUtility.SetDirty(old);UnityEngine.Object.DestroyImmediate(mesh);return old;
    }
    static Transform Root(string name,Transform parent,Transform frame)
    {
        var tr=parent.Find(name);if(!tr){tr=new GameObject(name).transform;tr.SetParent(parent,false);}tr.SetPositionAndRotation(frame.position,frame.rotation);return tr;
    }
    static Transform Geometry(string name,Transform root,UnityEngine.Mesh mesh,Material[] material)
    {
        var tr=root.Find(name);if(!tr){tr=new GameObject(name).transform;tr.SetParent(root,false);}
        var f=tr.GetComponent<MeshFilter>();if(!f)f=tr.gameObject.AddComponent<MeshFilter>();f.sharedMesh=mesh;
        var r=tr.GetComponent<MeshRenderer>();if(!r)r=tr.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=material;
        var col=tr.GetComponent<MeshCollider>();if(!col)col=tr.gameObject.AddComponent<MeshCollider>();col.sharedMesh=mesh;return tr;
    }
    static UnityEngine.Mesh RoofMesh(TempleFrontA4.MB builder)
    {
        var mesh=builder.ToMesh();var v=mesh.vertices;var ids=mesh.triangles;var sides=new List<int>();var tops=new List<int>();
        for(int i=0;i<ids.Length;i+=3){var normal=Vector3.Cross(v[ids[i+1]]-v[ids[i]],v[ids[i+2]]-v[ids[i]]);var list=normal.y>.001f?tops:sides;list.Add(ids[i]);list.Add(ids[i+1]);list.Add(ids[i+2]);}
        mesh.subMeshCount=2;mesh.SetTriangles(sides,0);mesh.SetTriangles(tops,1);return mesh;
    }
    public static string Build()
    {
        if(EditorApplication.isPlaying)throw new Exception("Stop Play first");
        var c=TempleAwakeningP6Build.Controller;c.SetState(1,0);var frame=c.portal.transform;
        var body=GameObject.Find("TEMPLE_Expedition/Unified_Body").GetComponent<MeshFilter>();var bodyCollider=body.GetComponent<MeshCollider>();
        if(bodyCollider.sharedMesh!=body.sharedMesh)throw new Exception("Resolve body render/collision mismatch first");
        if(!bodyCollider.Raycast(new Ray(frame.TransformPoint(new Vector3(12,30,6)),-frame.up),out var hit,15))throw new Exception("Missing reference terrace");
        int triangle=hit.triangleIndex,submesh=0;for(int s=0;s<body.sharedMesh.subMeshCount;s++){int count=(int)body.sharedMesh.GetIndexCount(s)/3;if(triangle<count){submesh=s;break;}triangle-=count;}
        var grass=body.GetComponent<Renderer>().sharedMaterials[submesh];var stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneRuin.mat");
        float roof=frame.InverseTransformPoint(hit.point).y+.002f;
        var returns=Root("V8_EntryReturns",c.transform,frame);var roofs=Root("V8_TerraceEdgeRepair",c.transform,frame);
        foreach(int side in new[]{-1,1})
        {
            float lo=side<0?-9.82f:9.72f,hi=side<0?-9.72f:9.82f;
            var wall=new TempleFrontA4.MB(1);
            wall.Box(0,lo,.1f,-7.7f,hi,8.92f,2.2f);wall.Box(0,lo,8.85f,-3.85f,hi,16.92f,2.2f);
            Geometry(side<0?"LeftEntryReturn":"RightEntryReturn",returns,Save(wall.ToMesh(),"EntryReturn_"+side),new[]{stone});
            var crown=new TempleFrontA4.MB(1);
            crown.Box(0,side<0?-10.21f:9.68f,16.9f,2.15f,side<0?-9.68f:10.21f,roof,5.55f);
            Geometry(side<0?"LeftCrownReturn":"RightCrownReturn",returns,Save(crown.ToMesh(),"CrownReturn_"+side),new[]{stone});
            var cap=new TempleFrontA4.MB(1);cap.Box(0,side<0?-10.21f:9.7f,23.55f,1.31f,side<0?-9.7f:10.21f,roof,5.56f);
            Geometry(side<0?"LeftTerraceStitch":"RightTerraceStitch",roofs,Save(RoofMesh(cap),"TerraceStitch_"+side),new[]{stone,grass});
            var middle=new TempleFrontA4.MB(1);middle.Box(0,side<0?-10.21f:9.7f,16.55f,-3.85f,side<0?-9.7f:10.21f,roof-7,2.21f);
            Geometry(side<0?"LeftMiddleStitch":"RightMiddleStitch",roofs,Save(RoofMesh(middle),"MiddleStitch_"+side),new[]{stone,grass});
            var lower=new TempleFrontA4.MB(1);lower.Box(0,side<0?-10.21f:9.7f,8.55f,-7.7f,side<0?-9.7f:10.21f,roof-15,-3.84f);
            Geometry(side<0?"LeftLowerStitch":"RightLowerStitch",roofs,Save(RoofMesh(lower),"LowerStitch_"+side),new[]{stone,grass});
        }
        var rear=new TempleFrontA4.MB(1);rear.Box(0,-9.7f,23.55f,5.3f,9.7f,roof,5.56f);
        Geometry("RearTerraceStitch",roofs,Save(RoofMesh(rear),"TerraceStitch_Rear"),new[]{stone,grass});
        var effect=c.transitionV7;var solids=new List<Transform>();var renderers=new List<Renderer>();var colliders=new List<Collider>();
        foreach(var tr in effect.solids)if(tr&&!tr.IsChildOf(returns))solids.Add(tr);
        foreach(var r in effect.stone)if(r&&!r.transform.IsChildOf(returns))renderers.Add(r);
        foreach(var col in effect.collision)if(col&&!col.transform.IsChildOf(returns))colliders.Add(col);
        foreach(Transform tr in returns)solids.Add(tr);renderers.AddRange(returns.GetComponentsInChildren<Renderer>());colliders.AddRange(returns.GetComponentsInChildren<Collider>());
        effect.solids=solids.ToArray();effect.stone=renderers.ToArray();effect.collision=colliders.ToArray();EditorUtility.SetDirty(effect);
        c.SetState(0,0);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        string report="Added thin stepped entry returns atx±9.77, crown-side returns and narrow edge stitches at all three terrace tiers. Measured pre-repair strip exposed interior roofs at8.5/15.9/22.7 instead of exterior8.9192/16.9192/23.9192. No centre canopy; no hall/furniture mesh edits. Top roof height="+roof+" material="+grass.name+" sampled from adjacent actual body terrace.";
        File.WriteAllText(Reports+"seam_build.txt",report);return report;
    }
    static bool Visible(Collider col)
    {
        var r=col.GetComponent<Renderer>();return r&&r.enabled&&!r.forceRenderingOff&&r.gameObject.activeInHierarchy&&r.sharedMaterial&&r.sharedMaterial.renderQueue<=2500;
    }
    public static string Check()
    {
        var c=TempleAwakeningP6Build.Controller;var frame=c.portal.transform;float old=c.T,idle=c.IdleSeconds;int rays=0;
        try
        {
            c.SetState(0,0);var root=c.transform.Find("V8_EntryReturns");foreach(var col in root.GetComponentsInChildren<Collider>())if(col.enabled)throw new Exception("Dormant new returns block original hall");
            foreach(float s in new[]{20f,22f,25f,28f,32f,36f})
            {
                c.SetState(s/c.duration,0);Physics.SyncTransforms();
                foreach(int side in new[]{-1,1})foreach(float y in new[]{1.4f,4f,8f,10f,13f,16f})foreach(float z in new[]{-7f,-5f,-3.5f,-1f,1f})
                {
                    if(y>8.9f&&z< -3.85f)continue;
                    var target=root.Find(side<0?"LeftEntryReturn":"RightEntryReturn").GetComponent<Collider>();
                    var ray=new Ray(frame.TransformPoint(new Vector3(side*15.5f,y,z)),-frame.right*side);
                    if(!target.Raycast(ray,out var wall,8))throw new Exception("Return surface missing "+side+","+y+","+z);
                    var hits=Physics.RaycastAll(ray,wall.distance+.03f,~0,QueryTriggerInteraction.Ignore);Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
                    foreach(var h in hits)if(Visible(h.collider))
                    {
                        // The hall's existing OUTER wall at |x|14..14.4 is already an opaque boundary,
                        // whereas its inner floor/ceiling seen through a nearer slit is not closure.
                        if(h.collider.name=="A4_Interior"&&Mathf.Abs(frame.InverseTransformPoint(h.point).x)<13.95f)throw new Exception("Inner hall exposed before exterior return "+side+","+y+","+z);break;
                    }
                    rays++;
                }
                foreach(int side in new[]{-1,1})foreach(float z in new[]{2.3f,3.5f,4.9f,5.4f})
                {
                    var target=c.transform.Find("V8_TerraceEdgeRepair/"+(side<0?"LeftTerraceStitch":"RightTerraceStitch")).GetComponent<Collider>();
                    var ray=new Ray(frame.TransformPoint(new Vector3(side*9.9f,25,z)),-frame.up);
                    if(!target.Raycast(ray,out var top,3))throw new Exception("Top interface missing "+side+","+z);
                    if(Mathf.Abs(frame.InverseTransformPoint(top.point).y-23.9212f)>.02f)throw new Exception("Roof does not match reference terrace");rays++;
                }
                foreach(int side in new[]{-1,1})foreach(bool middle in new[]{false,true})foreach(float z in middle?new[]{-3f,-1f,1f}:new[]{-7f,-6f,-4.5f})
                {
                    string name=(side<0?"Left":"Right")+(middle?"MiddleStitch":"LowerStitch");var target=c.transform.Find("V8_TerraceEdgeRepair/"+name).GetComponent<Collider>();float y=middle?16.9212f:8.9212f;
                    var ray=new Ray(frame.TransformPoint(new Vector3(side*9.9f,y+1,z)),-frame.up);
                    if(!target.Raycast(ray,out var edge,2)||Mathf.Abs(frame.InverseTransformPoint(edge.point).y-y)>.02f)throw new Exception("Middle/lower exterior strip missing "+name);
                    var hits=Physics.RaycastAll(ray,edge.distance+.02f,~0,QueryTriggerInteraction.Ignore);Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
                    foreach(var h in hits)if(Visible(h.collider)){if(h.collider.name=="A4_Interior")throw new Exception("Interior ceiling still visible through tier slit");break;}rays++;
                }
            }
            c.SetState(1,0);foreach(int side in new[]{-1,1})
            {
                var target=c.transform.Find("V8_TerraceEdgeRepair/"+(side<0?"LeftTerraceStitch":"RightTerraceStitch")).GetComponent<Collider>();
                var start=frame.TransformPoint(new Vector3(side*8,24.1f,1));var end=frame.TransformPoint(new Vector3(side*9.9f,23.7f,4.5f));
                if(!target.Raycast(new Ray(start,(end-start).normalized),out _,Vector3.Distance(start,end)))throw new Exception("Raised grazing hole still open");rays++;
            }
        }
        finally{c.SetState(old,idle);Physics.SyncTransforms();}
        string report="PASS "+rays+" intended-boundary/first-visible-hall exclusion/top-interface/grazing rays over six states; dormant return colliders off. Negative doorway/rope and visual checks are separate.";
        File.WriteAllText(Reports+"seam_check.txt",report);return report;
    }
    public static string Capture()
    {
        var c=TempleAwakeningP6Build.Controller;float t=c.T,idle=c.IdleSeconds;var previous=ScreenSpaceOutlineFeature.RuntimeOverride;
        var manager=UnityEngine.Object.FindAnyObjectByType<ArtStyleManager>();if(manager&&manager.ActivePreset){var p=manager.ActivePreset;ScreenSpaceOutlineFeature.RuntimeOverride=new ScreenSpaceOutlineFeature.OutlineSettings{outlineColor=p.enableScreenOutline?p.screenOutlineColor:Color.clear,outlineWidth=p.enableScreenOutline?p.screenOutlineWidth:0,depthThreshold=p.screenOutlineDepthThreshold,normalThreshold=p.screenOutlineNormalThreshold,depthMultiplier=p.screenOutlineDepthMultiplier};}
        try
        {
            c.SetState(1,0);using(var sh=new TempleV6Video.Shooter(1280,720))foreach(int side in new[]{-1,1})
            {
                File.WriteAllBytes(Reports+"top_seam_after_"+side+".jpg",sh.Shot(c.portal.transform.TransformPoint(new Vector3(side*11,24.4f,.3f)),c.portal.transform.TransformPoint(new Vector3(side*9.9f,23.5f,4.5f)),60));
                File.WriteAllBytes(Reports+"flank_after_"+side+".jpg",sh.Shot(c.portal.transform.TransformPoint(new Vector3(side*20,22,-10)),c.portal.transform.TransformPoint(new Vector3(side*10.5f,10,1)),60));
            }
        }
        finally{c.SetState(t,idle);ScreenSpaceOutlineFeature.RuntimeOverride=previous;}
        return "Both raised top/flank after views saved";
    }
}
#endif
