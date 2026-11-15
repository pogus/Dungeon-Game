#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Small, source-preserving repair of the obsolete front access presentation.</summary>
public static class HatchPresentationV8
{
    const string Folder="Assets/_Game/Art/Hub/Temple/V8";
    const string Reports="Docs/Hub/Overnight/reports/V8/";
    // Only the front of the upper ceiling slab intersects the crown; never cut the furnished room below.
    static readonly Bounds Cut=new Bounds(new Vector3(0,22.5f,3.725f),new Vector3(19.62f,.42f,3.17f));
    struct Vertex
    {
        public Vector3 p,n;public Vector2 uv,uv2;
        public static Vertex Mix(Vertex a,Vertex b,float t)=>new Vertex{p=Vector3.Lerp(a.p,b.p,t),n=Vector3.Lerp(a.n,b.n,t).normalized,uv=Vector2.Lerp(a.uv,b.uv,t),uv2=Vector2.Lerp(a.uv2,b.uv2,t)};
    }
    static UnityEngine.Mesh Save(UnityEngine.Mesh mesh,string name)
    {
        string path=Folder+"/"+name+".asset";var old=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if(!old){mesh.name=name;AssetDatabase.CreateAsset(mesh,path);return mesh;}
        old.Clear();old.indexFormat=mesh.indexFormat;old.vertices=mesh.vertices;old.normals=mesh.normals;old.uv=mesh.uv;old.uv2=mesh.uv2;
        old.subMeshCount=mesh.subMeshCount;for(int s=0;s<mesh.subMeshCount;s++)old.SetTriangles(mesh.GetTriangles(s),s);
        old.RecalculateBounds();EditorUtility.SetDirty(old);UnityEngine.Object.DestroyImmediate(mesh);return old;
    }
    static UnityEngine.Mesh Clip(UnityEngine.Mesh source)
    {
        var v=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var uv2=new List<Vector2>();var sets=new List<int>[source.subMeshCount];
        var p=source.vertices;var n=source.normals;var u=source.uv;var u2=source.uv2;
        void Emit(List<Vertex> poly,List<int> indices)
        {
            if(poly.Count<3)return;int start=v.Count;
            foreach(var q in poly){v.Add(q.p);normals.Add(q.n);uv.Add(q.uv);uv2.Add(q.uv2);}
            for(int i=1;i<poly.Count-1;i++){indices.Add(start);indices.Add(start+i);indices.Add(start+i+1);}
        }
        for(int sub=0;sub<sets.Length;sub++)
        {
            sets[sub]=new List<int>();var triangles=source.GetTriangles(sub);
            for(int t=0;t<triangles.Length;t+=3)
            {
                var poly=new List<Vertex>();for(int j=0;j<3;j++){int k=triangles[t+j];poly.Add(new Vertex{p=p[k],n=n[k],uv=u[k],uv2=u2.Length>k?u2[k]:Vector2.zero});}
                var bounds=new Bounds(poly[0].p,Vector3.zero);bounds.Encapsulate(poly[1].p);bounds.Encapsulate(poly[2].p);
                if(!bounds.Intersects(Cut)){Emit(poly,sets[sub]);continue;}
                for(int plane=0;plane<6&&poly.Count>0;plane++)
                {
                    int axis=plane/2;float sign=plane%2==0?1:-1,edge=plane%2==0?Cut.min[axis]:Cut.max[axis];
                    var inside=new List<Vertex>();var outside=new List<Vertex>();
                    for(int j=0;j<poly.Count;j++)
                    {
                        var a=poly[j];var b=poly[(j+1)%poly.Count];float da=sign*(a.p[axis]-edge),db=sign*(b.p[axis]-edge);
                        if(da>=0)inside.Add(a);else outside.Add(a);
                        if((da<0)!=(db<0)){var point=Vertex.Mix(a,b,da/(da-db));inside.Add(point);outside.Add(point);}
                    }
                    Emit(outside,sets[sub]);poly=inside;
                }
            }
        }
        var mesh=new UnityEngine.Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.SetVertices(v);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetUVs(1,uv2);mesh.subMeshCount=sets.Length;
        for(int s=0;s<sets.Length;s++)mesh.SetTriangles(sets[s],s);mesh.RecalculateBounds();return mesh;
    }
    static Transform Geometry(string name,Transform parent,UnityEngine.Mesh mesh,Material material)
    {
        var tr=parent.Find(name);if(!tr){tr=new GameObject(name).transform;tr.SetParent(parent,false);}
        var f=tr.GetComponent<MeshFilter>();if(!f)f=tr.gameObject.AddComponent<MeshFilter>();f.sharedMesh=mesh;
        var r=tr.GetComponent<MeshRenderer>();if(!r)r=tr.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=material;
        var col=tr.GetComponent<MeshCollider>();if(!col)col=tr.gameObject.AddComponent<MeshCollider>();col.sharedMesh=mesh;return tr;
    }
    public static string Build()
    {
        if(EditorApplication.isPlaying)throw new Exception("Stop Play first");
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/Temple","V8");Directory.CreateDirectory(Reports);
        var c=TempleAwakeningP6Build.Controller;c.finale.SetState(0,0);c.SetState(0,0);
        var hall=c.transform.Find("A4_Front/A4_Interior");var f=hall.GetComponent<MeshFilter>();
        string sourcePath=Folder+"/Before_A4_Interior.asset";var original=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(sourcePath);
        if(!original){original=UnityEngine.Object.Instantiate(f.sharedMesh);AssetDatabase.CreateAsset(original,sourcePath);}
        var clipped=Save(Clip(original),"CrownClear_Interior");f.sharedMesh=clipped;foreach(var col in hall.GetComponents<MeshCollider>())col.sharedMesh=clipped;
        var caps=new TempleFrontA4.MB(1);
        caps.Box(0,-9.81f,22.3f,5.29f,9.81f,22.7f,5.31f);
        caps.Box(0,-9.83f,22.3f,2.15f,-9.8f,22.7f,5.31f);caps.Box(0,9.8f,22.3f,2.15f,9.83f,22.7f,5.31f);
        Geometry("V8_CeilingCutEdgeCaps",hall,Save(caps.ToMesh(),"CeilingCutEdgeCaps"),hall.GetComponent<Renderer>().sharedMaterials[0]);
        var old=c.transform.Find("V4_SealedAccess/V5_RestoredFrontStone");if(old)old.gameObject.SetActive(false);
        // Retain only the flush closure of the retired front floor hatch; live access remains at Sanctuary_Altar.
        var plug=new TempleFrontA4.MB(1);plug.Box(0,-1.2f,16.6f,1.6f,1.2f,16.86f,4);
        Geometry("V8_FormerAccessFloorPlug",c.transform.Find("V4_SealedAccess"),Save(plug.ToMesh(),"FormerAccessFloorPlug"),AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneRuin.mat"));
        var transition=c.transitionV7;transition.crownRevealMask=c.transform.Find("V7_FlatTransition/SolidFlatMask");transition.crownSettledScale=18.1f/22.35f;transition.crownRevealStart=21;transition.crownRevealReady=25;
        EditorUtility.SetDirty(transition);EditorSceneManager.MarkSceneDirty(c.gameObject.scene);c.SetState(0,0);AssetDatabase.SaveAssets();
        var report="Preserved full interior source; clipped only central ceiling strip x±9.81,y22.29..22.71,z2.14..5.31; capped cut edges. V5 front stone archived inactive, flush former-access floor plug retained. Mask stays full through21s then settles below portal header by25s; live altar access unchanged.";
        File.WriteAllText(Reports+"hatch_build.txt",report);return report;
    }
    sealed class MeshData
    {
        public Vector3[] v,n;public Vector2[] uv,uv2;
        public MeshData(UnityEngine.Mesh mesh){v=mesh.vertices;n=mesh.normals;uv=mesh.uv;uv2=mesh.uv2;}
    }
    static string Key(MeshData mesh,int sub,int[] triangles,int start)
    {
        var text=new StringBuilder(sub.ToString());
        for(int j=0;j<3;j++){int k=triangles[start+j];text.Append('|').Append(mesh.v[k].ToString("R")).Append(mesh.n[k].ToString("R")).Append(mesh.uv[k].ToString("R")).Append((mesh.uv2.Length>k?mesh.uv2[k]:Vector2.zero).ToString("R"));}return text.ToString();
    }
    public static string Check()
    {
        var c=TempleAwakeningP6Build.Controller;var hall=c.transform.Find("A4_Front/A4_Interior");var mesh=hall.GetComponent<MeshFilter>().sharedMesh;var source=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(Folder+"/Before_A4_Interior.asset");
        var fittedData=new MeshData(mesh);var sourceData=new MeshData(source);
        var keys=new HashSet<string>();for(int s=0;s<mesh.subMeshCount;s++){var ids=mesh.GetTriangles(s);for(int t=0;t<ids.Length;t+=3)keys.Add(Key(fittedData,s,ids,t));}
        int untouched=0;var vertices=sourceData.v;
        for(int s=0;s<source.subMeshCount;s++){var ids=source.GetTriangles(s);for(int t=0;t<ids.Length;t+=3){var b=new Bounds(vertices[ids[t]],Vector3.zero);b.Encapsulate(vertices[ids[t+1]]);b.Encapsulate(vertices[ids[t+2]]);if(b.Intersects(Cut))continue;untouched++;if(!keys.Contains(Key(sourceData,s,ids,t)))throw new Exception("Unrelated interior triangle changed sub="+s+" t="+t);}}
        if(c.upperAccess.stone.name!="Sanctuary_AltarSlab")throw new Exception("Live access moved");
        if(c.transform.Find("V4_SealedAccess/V5_RestoredFrontStone").gameObject.activeSelf)throw new Exception("Obsolete front stone active");
        float oldT=c.T,oldIdle=c.IdleSeconds;int closure=0,reveal=0;
        try
        {
            c.SetState(0,0);foreach(var col in c.transitionV7.collision)if(col.enabled)throw new Exception("Dormant mask blocks entry");
            foreach(float s in new[]{20f,22f,25f,28f,32f,36f})
            {
                c.SetState(s/c.duration,0);Physics.SyncTransforms();
                foreach(float x in new[]{-13f,-9f,-4f,0f,4f,9f,13f})foreach(float y in new[]{1.4f,5f,10f,16f,21f})
                {
                    var ray=new Ray(c.portal.transform.TransformPoint(new Vector3(x,y,-3)),c.portal.transform.forward);bool hit=false;
                    foreach(var contact in Physics.RaycastAll(ray,8,~0,QueryTriggerInteraction.Ignore))
                    {
                        var tr=contact.collider.transform;var renderer=tr.GetComponent<Renderer>();if(!renderer||!renderer.enabled||renderer.forceRenderingOff)continue;
                        if(tr.IsChildOf(c.transitionV7.transform)||tr.name=="V4_HatchStone")hit=true;
                    }
                    if(!hit)throw new Exception("Missing intended front closure s="+s+" x="+x+" y="+y);closure++;
                }
                if(s<25)continue;
                foreach(float x in new[]{-7f,-5f,0f,5f,7f})
                {
                    var crown=c.transform.Find("A4_Front/A4_Crown/V4_HatchStone");var ray=new Ray(c.portal.transform.TransformPoint(new Vector3(x,20.4f,-1)),c.portal.transform.forward);
                    if(!crown.GetComponent<MeshCollider>().Raycast(ray,out var crownHit,8))throw new Exception("Crown face not at expected site");
                    foreach(var hit in Physics.RaycastAll(ray,crownHit.distance-.03f,~0,QueryTriggerInteraction.Ignore)){var r=hit.collider.GetComponent<Renderer>();if(r&&r.enabled&&!r.forceRenderingOff&&hit.collider.transform!=crown)throw new Exception("Crown face still obstructed by "+hit.collider.name);}
                    reveal++;
                }
            }
        }
        finally{c.SetState(oldT,oldIdle);Physics.SyncTransforms();}
        string report="PASS unchanged interior triangles="+untouched+" (exact positions/normals/UV/submesh), intended front closure="+closure+", unobstructed crown-face rays="+reveal+". Retired front plug closed; live altar access unchanged. Visual/Play rope checks separate.";
        File.WriteAllText(Reports+"hatch_check.txt",report);return report;
    }
    public static string Capture()
    {
        if(EditorApplication.isPlaying)throw new Exception("Stop Play first");
        var c=TempleAwakeningP6Build.Controller;float oldT=c.T,oldIdle=c.IdleSeconds;
        var hall=c.transform.Find("A4_Front/A4_Interior");var filter=hall.GetComponent<MeshFilter>();var current=filter.sharedMesh;
        var retired=c.transform.Find("V4_SealedAccess/V5_RestoredFrontStone");bool active=retired.gameObject.activeSelf;
        var cap=hall.Find("V8_CeilingCutEdgeCaps");var plug=c.transform.Find("V4_SealedAccess/V8_FormerAccessFloorPlug");
        float scale=c.transitionV7.crownSettledScale;var oldOutline=ScreenSpaceOutlineFeature.RuntimeOverride;
        var style=UnityEngine.Object.FindAnyObjectByType<ArtStyleManager>();
        if(style&&style.ActivePreset)
        {
            var p=style.ActivePreset;ScreenSpaceOutlineFeature.RuntimeOverride=new ScreenSpaceOutlineFeature.OutlineSettings
            {outlineColor=p.enableScreenOutline?p.screenOutlineColor:Color.clear,outlineWidth=p.enableScreenOutline?p.screenOutlineWidth:0,depthThreshold=p.screenOutlineDepthThreshold,normalThreshold=p.screenOutlineNormalThreshold,depthMultiplier=p.screenOutlineDepthMultiplier};
        }
        try
        {
            using(var sh=new TempleV6Video.Shooter(1280,720))foreach(bool before in new[]{true,false})
            {
                filter.sharedMesh=before?AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(Folder+"/Before_A4_Interior.asset"):current;
                retired.gameObject.SetActive(before);cap.gameObject.SetActive(!before);plug.gameObject.SetActive(!before);c.transitionV7.crownSettledScale=before?1:scale;
                string label=before?"before":"after";
                foreach(float t in new[]{0f,1f})
                {
                    c.SetState(t,0);
                    File.WriteAllBytes(Reports+"hatch_"+label+"_"+(t==0?"dormant":"awake")+".jpg",sh.Shot(c.transform.TransformPoint(new Vector3(-12,96,-2)),c.transform.TransformPoint(new Vector3(0,85,12.6f)),55));
                }
                c.SetState(1,0);
                File.WriteAllBytes(Reports+"inside_"+label+".jpg",sh.Shot(c.portal.transform.TransformPoint(new Vector3(0,5,23)),c.portal.transform.TransformPoint(new Vector3(0,14,4)),65));
            }
        }
        finally
        {
            filter.sharedMesh=current;retired.gameObject.SetActive(active);cap.gameObject.SetActive(true);plug.gameObject.SetActive(true);c.transitionV7.crownSettledScale=scale;c.SetState(oldT,oldIdle);ScreenSpaceOutlineFeature.RuntimeOverride=oldOutline;
        }
        return "Matched game-preset before/after crown, dormant and furnished hall captures saved";
    }
}
#endif
