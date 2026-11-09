#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class OrbAltarN1
{
    const string Art = "Assets/_Game/Art/Hub/N1/";
    const string Reports = "Docs/Hub/Overnight/reports/";
    static Transform root;
    static MeshCollider original;
    static Material stone, dark, rune, crystal;
    static readonly List<Renderer> runes = new List<Renderer>(), beams = new List<Renderer>();
    static readonly List<Vector3[]> routes = new List<Vector3[]>();
    static float Ground(Vector3 world)
    {
        foreach (var h in Physics.RaycastAll(new Vector3(world.x,100,world.z),Vector3.down,70,~0,QueryTriggerInteraction.Ignore))
            if(h.collider.name == "ground") return h.point.y;
        throw new Exception("No terrain under " + world);
    }
    static float Y(float x,float z)
    {
        var w = root.TransformPoint(new Vector3(x,0,z));
        if(original && original.Raycast(new Ray(new Vector3(w.x,100,w.z),Vector3.down),out var hit,70)) return hit.point.y;
        return Mathf.Max(61.75f+(z+9)*.05f,Ground(w)+.16f);
    }
    static Vector3 P(float x,float z,float offset=0) => new Vector3(x,Y(x,z)+offset,z);
    static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/"+name+".mat");
    static GameObject Group(string name,Transform parent)
    { var go=new GameObject(name);Undo.RegisterCreatedObjectUndo(go,"N1 altar");go.transform.SetParent(parent,false);return go; }
    static GameObject Box(string name,Vector3 p,Vector3 size,Material mat,Transform parent=null,bool collision=true)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;Undo.RegisterCreatedObjectUndo(go,"N1 altar");
        go.transform.SetParent(parent?parent:root,false);go.transform.localPosition=p;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;
        if(!collision) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go;
    }
    static GameObject MeshObject(string name,List<Vector3> v,List<int> t,Material mat,bool collider)
    {
        var mesh=new Mesh {name=name};mesh.SetVertices(v);mesh.SetTriangles(t,0);
        var uv=new List<Vector2>();foreach(var p in v)uv.Add(new Vector2(p.x,p.z));mesh.SetUVs(0,uv);mesh.RecalculateNormals();mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(Art+name+".asset"));
        var go=Group(name,root);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;if(collider)go.AddComponent<MeshCollider>().sharedMesh=mesh;return go;
    }
    static void Quad(List<Vector3> v,List<int> t,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
    {int n=v.Count;v.AddRange(new[]{a,b,c,d});t.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});}
    static Renderer Stroke(string name,Vector2 a,Vector2 b,float width,bool beam=false)
    {
        var v=new List<Vector3>();var t=new List<int>();Vector2 d=(b-a).normalized;Vector2 s=new Vector2(-d.y,d.x)*width*.5f;int n=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)/.15f));
        for(int i=0;i<n;i++){Vector2 p=Vector2.Lerp(a,b,(float)i/n),q=Vector2.Lerp(a,b,(float)(i+1)/n);Quad(v,t,P(p.x-s.x,p.y-s.y,.018f),P(q.x-s.x,q.y-s.y,.018f),P(q.x+s.x,q.y+s.y,.018f),P(p.x+s.x,p.y+s.y,.018f));}
        for(int i=0;i<t.Count;i+=3){int q=t[i];t[i]=t[i+2];t[i+2]=q;}
        var r=MeshObject(name,v,t,rune,false).GetComponent<Renderer>();(beam?beams:runes).Add(r);return r;
    }
    static void Archive(Transform target,Transform archive)
    {
        string path=target.name;for(var p=target.parent;p;p=p.parent)path=p.name+"/"+path;
        File.AppendAllText(Reports+"N1_archive.txt",path+" position="+target.position.ToString("F4")+" rotation="+target.eulerAngles.ToString("F4")+"\n");
        Undo.SetTransformParent(target,archive,"Archive N1 original");Undo.RecordObject(target.gameObject,"Disable N1 original");target.gameObject.SetActive(false);
    }
    public static void Build()
    {
        if(GameObject.Find("N1_OrbAltar"))throw new Exception("N1 already exists; inspect before rebuilding");
        var old=GameObject.Find("Forecourt_Designed_F2");if(!old)throw new Exception("Confirmed platform missing");
        Directory.CreateDirectory(Art);Directory.CreateDirectory(Reports);AssetDatabase.Refresh();
        original=old.GetComponent<MeshCollider>();root=Group("N1_OrbAltar",null).transform;root.position=old.transform.TransformPoint(new Vector3(2,0,-23));root.rotation=old.transform.rotation;
        stone=Mat("Hub_StoneLimestone");dark=Mat("Hub_StoneCarved");
        rune=new Material(Shader.Find("Reliquary/N1 Rune Inlay"));AssetDatabase.CreateAsset(rune,Art+"N1_Rune.mat");
        crystal=new Material(rune);crystal.SetFloat("_RuneGlow",1);AssetDatabase.CreateAsset(crystal,Art+"N1_Crystal.mat");
        runes.Clear();beams.Clear();routes.Clear();
        // A chamfered perimeter, with a terrain-following top sampled from the original mesh.
        Vector2[] corners={new Vector2(-9.2f,-9),new Vector2(9.2f,-9),new Vector2(10,-8.2f),new Vector2(10,8.2f),new Vector2(9.2f,9),new Vector2(-9.2f,9),new Vector2(-10,8.2f),new Vector2(-10,-8.2f)};
        var edge=new List<Vector2>();for(int k=0;k<8;k++){var a=corners[k];var b=corners[(k+1)%8];int n=Mathf.CeilToInt(Vector2.Distance(a,b)/.4f);for(int j=0;j<n;j++)edge.Add(Vector2.Lerp(a,b,(float)j/n));}
        var v=new List<Vector3>();var tri=new List<int>();
        for(int ring=0;ring<25;ring++)for(int j=0;j<edge.Count;j++){Vector2 a=edge[j],b=edge[(j+1)%edge.Count];float f=ring/25f,g=(ring+1)/25f;Quad(v,tri,P(a.x*f,a.y*f),P(b.x*f,b.y*f),P(b.x*g,b.y*g),P(a.x*g,a.y*g));}
        // Ring quads already face upward (inner edge first).
        MeshObject("Altar_Top",v,tri,stone,true);
        v.Clear();tri.Clear();
        for(int j=0;j<edge.Count;j++){Vector2 a=edge[j],b=edge[(j+1)%edge.Count];var pa=P(a.x,a.y);var pb=P(b.x,b.y);Quad(v,tri,new Vector3(pa.x,59.994f,pa.z),new Vector3(pb.x,59.994f,pb.z),pb,pa);}
        for(int i=0;i<tri.Count;i+=3){int q=tri[i];tri[i]=tri[i+2];tri[i+2]=q;}
        MeshObject("Altar_Foundation",v,tri,dark,true);
        for(int j=0;j<8;j++){var a=corners[j]*.97f;var b=corners[(j+1)%8]*.97f;Stroke("Carved_Perimeter",a,b,.16f);}
        // Two diamonds made from discrete carved glyphs, with openings on stair axes.
        foreach(float radius in new[]{3.8f,6.5f})for(int side=0;side<4;side++)for(int j=0;j<7;j++)
        {
            var a=new Vector2(Mathf.Cos(side*Mathf.PI/2),Mathf.Sin(side*Mathf.PI/2))*radius;
            var b=new Vector2(Mathf.Cos((side+1)*Mathf.PI/2),Mathf.Sin((side+1)*Mathf.PI/2))*radius;
            var c=Vector2.Lerp(a,b,(j+.5f)/7);var d=(b-a).normalized;var n=new Vector2(-d.y,d.x);
            Stroke("Rune_Stem",c-d*.22f,c+d*.22f,.075f);Stroke("Rune_Branch",c,c+d*.16f+n*.22f,.075f);Stroke("Rune_Foot",c-d*.17f,c-d*.17f-n*.16f,.075f);
        }
        var altar=root.gameObject.AddComponent<OrbAltar>();
        for(int i=0;i<3;i++)
        {
            float angle=(30+i*120)*Mathf.Deg2Rad;var p=P(Mathf.Cos(angle)*5,Mathf.Sin(angle)*5);var socket=Group("OrbSocket_"+(i+1),root).transform;socket.localPosition=p;
            Box("Foot",new Vector3(0,.045f,0),new Vector3(1.6f,.39f,1.6f),dark,socket);
            Box("Plinth",new Vector3(0,.32f,0),new Vector3(1.3f,.16f,1.3f),stone,socket);
            Box("Carved_Pillar",new Vector3(0,.83f,0),new Vector3(.85f,.86f,.85f),dark,socket);
            Box("Capital",new Vector3(0,1.3f,0),new Vector3(1.25f,.16f,1.25f),stone,socket);
            // Open octagonal cup: separate wall segments leave a visible recessed interior.
            Box("Cup_Floor",new Vector3(0,1.42f,0),new Vector3(.95f,.12f,.95f),dark,socket);
            for(int k=0;k<8;k++){float a=k*45*Mathf.Deg2Rad;var lip=Box("Cup_Rim",new Vector3(Mathf.Sin(a)*.53f,1.61f,Mathf.Cos(a)*.53f),new Vector3(.48f,.38f,.16f),stone,socket);lip.transform.localRotation=Quaternion.Euler(0,k*45,0);}
            var trigger=socket.gameObject.AddComponent<SphereCollider>();trigger.radius=1.25f;trigger.center=Vector3.up;trigger.isTrigger=true;
            var cv=new List<Vector3>();var ct=new List<int>();for(int k=0;k<6;k++){float a=k*Mathf.PI/3,b=(k+1)*Mathf.PI/3;var u=new Vector3(Mathf.Cos(a)*.37f,1.9f,Mathf.Sin(a)*.37f);var w=new Vector3(Mathf.Cos(b)*.37f,1.9f,Mathf.Sin(b)*.37f);int index=cv.Count;cv.AddRange(new[]{new Vector3(0,2.55f,0),w,u,new Vector3(0,1.48f,0),u,w});ct.AddRange(new[]{index,index+1,index+2,index+3,index+4,index+5});}
            var gem=MeshObject("Diamond_"+(i+1),cv,ct,crystal,false);gem.transform.SetParent(socket,false);gem.SetActive(false);altar.diamonds[i]=gem;
            Stroke("Pillar_Conduit_"+i,new Vector2(p.x,p.z),Vector2.zero,.13f,true);
        }
        var archive=Group("_Archive_N1",null).transform;
        // Build top while the original is still available for accurate sampling; archive after that.
        var oldPillars=new List<Transform>();foreach(Transform t in old.transform.parent)if(t.name=="Forecourt_Pillar_F")oldPillars.Add(t);
        Archive(old.transform,archive);foreach(var p in oldPillars)Archive(p,archive);
        var entrance=GameObject.Find("MARKET_Astra/Entrance_90");if(entrance)Archive(entrance.transform,archive);
        Physics.SyncTransforms();
        Stairs("Market",new Vector2(-10,0),Vector2.left,5.5f);
        Stairs("Temple",new Vector2(0,9),Vector2.up,5.5f);
        GradeMarketTreads();
        Physics.SyncTransforms();
        // Floor-following conduit over the existing temple approach, all the way to the portal base.
        var portal=GameObject.Find("HUB_KeepersCourt/Layout/Portal/ExpeditionPortal").transform.position;
        Vector3 end=root.InverseTransformPoint(portal);v.Clear();tri.Clear();int count=Mathf.CeilToInt(new Vector2(end.x,end.z).magnitude/.10f);
        Vector3 Surface(float f,float side){var q=new Vector3(end.x*f+side,0,end.z*f);var world=root.TransformPoint(q);float y=-100;foreach(var hit in Physics.RaycastAll(new Vector3(world.x,66.5f,world.z),Vector3.down,10,~0,QueryTriggerInteraction.Ignore))if(hit.point.y>y)y=hit.point.y;if(y<50)throw new Exception("Beam unsupported");q.y=y+.025f;return q;}
        for(int i=0;i<count;i++)Quad(v,tri,Surface((float)i/count,-.1f),Surface((float)(i+1)/count,-.1f),Surface((float)(i+1)/count,.1f),Surface((float)i/count,.1f));
        beams.Add(MeshObject("Portal_Floor_Conduit",v,tri,rune,false).GetComponent<Renderer>());
        altar.runes=runes.ToArray();altar.beams=beams.ToArray();altar.EmptyAll();
        EditorUtility.SetDirty(altar);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        File.AppendAllText("Docs/Hub/Overnight/N_PROGRESS.md","\n2026-11-09 N1 build: N1_OrbAltar created; originals archived under _Archive_N1 (exact transforms in reports/N1_archive.txt). Three cup sockets, hidden diamonds, rune rings, grounded stairs and portal conduit. NEXT: compile/API, capsule and rendered verification.\n");
        Debug.Log("N1 built; scene left unsaved");
    }
    static void Stairs(string name,Vector2 edge,Vector2 outward,float width)
    {
        float top=Y(edge.x,edge.y);Vector2 toe=edge+outward*3;
        var wp=root.TransformPoint(new Vector3(toe.x,0,toe.y));float bottom=Ground(wp)+.025f;
        // The temple abuts an existing rising staircase. A shallow landing preserves its first tread.
        if(name=="Temple") {bottom=top;toe=edge+outward*.5f;}
        int steps=Mathf.Max(1,Mathf.CeilToInt((top-bottom)/.20f));float run=Mathf.Max(.4f,3f/steps);
        if(name=="Temple")run=.5f;
        for(int i=0;i<steps;i++)
        {
            float distance=(steps-i-.5f)*run;Vector2 p=edge+outward*distance;float y=Mathf.Lerp(bottom,top,(i+1f)/steps);
            float low=Ground(root.TransformPoint(new Vector3(p.x,0,p.y)))-.15f;
            var size=outward.x!=0?new Vector3(run,y-low,width):new Vector3(width,y-low,run);
            Box(name+"_Step_"+i,new Vector3(p.x,(low+y)/2,p.y),size,stone);
        }
        var start=edge+outward*(steps*run+.5f);var finish=edge-outward*1.2f;
        routes.Add(new[]{root.TransformPoint(new Vector3(start.x,bottom,start.y)),root.TransformPoint(new Vector3(finish.x,top,finish.y))});
        File.AppendAllText(Reports+"N1_measurements.txt",name+" stairs: count="+steps+" rise="+((top-bottom)/steps)+" run="+run+" width="+width+" top="+top+" toe="+bottom+"\n");
    }
    public static void Capture()
    {
        root=GameObject.Find("N1_OrbAltar").transform;var altar=root.GetComponent<OrbAltar>();
        string state=altar.AllFilled?"filled":"empty";
        var go=new GameObject("N1_TemporaryCamera");var cam=go.AddComponent<Camera>();if(Camera.main)cam.CopyFrom(Camera.main);
        cam.enabled=false;cam.useOcclusionCulling=false;cam.depthTextureMode=DepthTextureMode.Depth;cam.nearClipPlane=.1f;cam.farClipPlane=1000;cam.fieldOfView=65;
        cam.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
        var rt=new RenderTexture(1280,850,24);var tex=new Texture2D(1280,850,TextureFormat.RGB24,false);
        bool async=ShaderUtil.allowAsyncCompilation;var previous=RenderTexture.active;
        try { ShaderUtil.allowAsyncCompilation=false;cam.targetTexture=rt;
            Vector3[] local={new Vector3(-17,0,0),new Vector3(0,0,14),new Vector3(-12,0,-5),new Vector3(-5,0,-7),new Vector3(-15,81,-20)};
            string[] names={"market_eye","temple_eye","stairs_eye","sockets_eye","above"};
            for(int i=0;i<local.Length;i++){var pos=root.TransformPoint(local[i]);if(i<4){float y=Ground(pos);foreach(var hit in Physics.RaycastAll(new Vector3(pos.x,66,pos.z),Vector3.down,10,~0,QueryTriggerInteraction.Ignore))y=Mathf.Max(y,hit.point.y);pos.y=y+1.7f;}cam.transform.position=pos;cam.transform.LookAt(root.TransformPoint(new Vector3(0,63,0)));cam.Render();cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,850),0,0);tex.Apply();File.WriteAllBytes(Reports+"N1_"+state+"_"+names[i]+".png",tex.EncodeToPNG());}
        }finally{ShaderUtil.allowAsyncCompilation=async;RenderTexture.active=previous;cam.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(go);}
        Debug.Log("N1 captured "+state);
    }
    public static void WalkCheck()
    {
        root=GameObject.Find("N1_OrbAltar").transform;
        routes.Clear();
        routes.Add(new[]{root.TransformPoint(new Vector3(-13.5f,60.904f,0)),root.TransformPoint(new Vector3(-8.8f,62.2f,0))});
        routes.Add(new[]{root.TransformPoint(new Vector3(0,62.814f,7.8f)),root.TransformPoint(new Vector3(0,65.32f,30))});
        Physics.SyncTransforms();int pass=0,total=0;var log=new System.Text.StringBuilder();
        foreach(var route in routes)for(int lane=-1;lane<=1;lane++)for(int reverse=0;reverse<2;reverse++)
        {
            total++;var start=route[reverse];var end=route[1-reverse];var direction=(end-start);direction.y=0;direction.Normalize();var side=Vector3.Cross(Vector3.up,direction)*lane*1.5f;start+=side;end+=side;
            var go=new GameObject("N1_CapsuleProbe");try{go.transform.position=start+Vector3.up*.15f;var cc=go.AddComponent<CharacterController>();cc.radius=.3f;cc.height=1.8f;cc.center=Vector3.up*.9f;cc.stepOffset=.35f;cc.slopeLimit=55;cc.skinWidth=.03f;
                int ticks=Mathf.CeilToInt(Vector3.Dot(end-start,direction)/.035f)+30;
                for(int i=0;i<ticks;i++)cc.Move(direction*.035f+Vector3.down*.025f);
                var delta=go.transform.position-start;delta.y=0;float need=Vector3.Dot(end-start,direction);bool ok=Vector3.Dot(delta,direction)>=need-.2f;if(ok)pass++;log.AppendLine("route "+total+" "+(ok?"PASS":"FAIL")+" start="+start+" end="+go.transform.position+" required="+need);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        log.AppendLine(pass+" of "+total+" pass");File.WriteAllText(Reports+"N1_walk.txt",log.ToString());Debug.Log(log.ToString());
    }
    public static void Audit()
    {
        root=GameObject.Find("N1_OrbAltar").transform;Physics.SyncTransforms();
        var log=new System.Text.StringBuilder();var top=root.Find("Altar_Top").GetComponent<MeshCollider>();
        int supported=0,total=0;
        for(int i=1;i<=3;i++)
        {
            var socket=root.Find("OrbSocket_"+i);var foot=socket.Find("Foot");
            foreach(float x in new[]{-.8f,.8f})foreach(float z in new[]{-.8f,.8f})
            {total++;var p=socket.TransformPoint(new Vector3(x,0,z));bool hit=top.Raycast(new Ray(p+Vector3.up*2,Vector3.down),out var h,4);float bottom=socket.position.y-.15f;bool ok=hit && bottom<=h.point.y+.005f && bottom+.39f>=h.point.y;if(ok)supported++;log.AppendLine("Foot "+i+" corner "+x+","+z+" "+(ok?"PASS":"FAIL")+" bed depth="+(hit?h.point.y-bottom:-100));}
            log.AppendLine("Socket "+i+" world="+socket.position+" trigger="+socket.GetComponent<SphereCollider>().isTrigger);
        }
        log.AppendLine("Foot support: "+supported+" of "+total+" pass");
        log.AppendLine("Top bounds="+top.bounds+" local mesh="+top.sharedMesh.bounds);
        var altar=root.GetComponent<OrbAltar>();log.AppendLine("Rune renderers="+altar.runes.Length+" beam renderers="+altar.beams.Length+" allFilled="+altar.AllFilled);
        foreach(var gem in altar.diamonds)log.AppendLine(gem.name+" active="+gem.activeSelf);
        log.AppendLine("Rune shader error="+ShaderUtil.ShaderHasError(Shader.Find("Reliquary/N1 Rune Inlay")));
        File.WriteAllText(Reports+"N1_audit.txt",log.ToString());Debug.Log(log.ToString());
    }
    public static void GradeMarketTreads()
    {
        root=GameObject.Find("N1_OrbAltar").transform;
        var top=root.Find("Altar_Top").GetComponent<MeshCollider>();
        foreach(Transform step in root)
        {
            if(!step.name.StartsWith("Market_Step_"))continue;
            var mf=step.GetComponent<MeshFilter>();if(mf.sharedMesh.name.StartsWith("Graded_"))continue;
            var mesh=UnityEngine.Object.Instantiate(mf.sharedMesh);mesh.name="Graded_"+step.name;var vertices=mesh.vertices;
            for(int i=0;i<vertices.Length;i++)if(vertices[i].y>0)
            {
                var p=root.InverseTransformPoint(step.TransformPoint(vertices[i]));var world=root.TransformPoint(new Vector3(-9.999f,100,p.z));
                if(!top.Raycast(new Ray(world,Vector3.down),out var hit,60))throw new Exception("Missing stair-edge surface");
                vertices[i].y+=(hit.point.y-62.2f)/step.localScale.y;
            }
            mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Art+mesh.name+".asset");
            Undo.RecordObject(mf,"Grade tread");mf.sharedMesh=mesh;var box=step.GetComponent<BoxCollider>();Undo.RecordObject(box,"Grade collision");box.enabled=false;Undo.AddComponent<MeshCollider>(step.gameObject).sharedMesh=mesh;
        }
        AssetDatabase.SaveAssets();Physics.SyncTransforms();EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
    }
    public static void FadeCheck()
    {
        var altar=GameObject.Find("N1_OrbAltar").GetComponent<OrbAltar>();altar.EmptyAll();
        var renderer=altar.beams[0];var block=new MaterialPropertyBlock();var log=new System.Text.StringBuilder();
        double start=EditorApplication.timeSinceStartup;float previous=0;bool filled=false;int samples=0;bool monotonic=true;
        EditorApplication.CallbackFunction tick=null;
        tick=()=>{
            double elapsed=EditorApplication.timeSinceStartup-start;
            if(elapsed<3) return;
            if(!filled){altar.FillAll();filled=true;start=EditorApplication.timeSinceStartup-3;}
            renderer.GetPropertyBlock(block);float glow=block.GetFloat("_RuneGlow");
            if(glow+.00001f<previous)monotonic=false;previous=glow;samples++;
            log.AppendLine((elapsed-3).ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+","+glow.ToString("F5",System.Globalization.CultureInfo.InvariantCulture));
            if(elapsed>=6){EditorApplication.update-=tick;log.AppendLine("monotonic="+monotonic+" samples="+samples+" final="+glow);File.WriteAllText(Reports+"N1_fade.csv",log.ToString());Debug.Log("N1 fade monotonic="+monotonic+" final="+glow);}
        };
        EditorApplication.update+=tick;
    }
}
#endif
