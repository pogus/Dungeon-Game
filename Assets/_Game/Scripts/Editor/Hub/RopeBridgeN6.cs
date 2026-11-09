#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class RopeBridgeN6
{
    const string Reports = "Docs/Hub/Overnight/reports/";
    const string Art = "Assets/_Game/Art/Hub/N6/";
    const string Old = "VALLEY_Reclaimed/Bridges/B3_rope";
    const string New = "VALLEY_Reclaimed/Bridges/Bridge_PlankRope_N6";
    static Transform root;
    static Vector3 a, b;
    static float width;
    static Material wood, woodLight, rope, stone, rune;
    static GameObject Box(string name,Vector3 p,Vector3 size,Material mat)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(root,false);g.transform.position=p;g.transform.localScale=size;
        g.GetComponent<Renderer>().sharedMaterial=mat;UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());return g;
    }
    static Material CopyMaterial(string name,Material source,Color color)
    {
        var mat=new Material(source){name=name};mat.color=color;AssetDatabase.CreateAsset(mat,Art+name+".mat");return mat;
    }
    static GameObject MeshObject(string name,List<Vector3> v,List<int> indices,Material mat,bool solid=false)
    {
        var mesh=new Mesh{name="N6_"+name};mesh.SetVertices(v);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,Art+mesh.name+".asset");var g=new GameObject(name);g.transform.SetParent(root,false);
        if(mat){g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=mat;}
        if(solid)g.AddComponent<MeshCollider>().sharedMesh=mesh;return g;
    }
    static void Quad(List<Vector3> v,List<int> tr,Vector3 p,Vector3 q,Vector3 r,Vector3 s)
    {int n=v.Count;v.AddRange(new[]{p,q,r,s});tr.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});}
    static void Tube(List<Vector3> v,List<int> tr,List<Vector3> points,float radius)
    {
        int first=v.Count;const int sides=6;
        for(int i=0;i<points.Count;i++)
        {
            var tangent=points[Mathf.Min(i+1,points.Count-1)]-points[Mathf.Max(0,i-1)];tangent.Normalize();
            var axis=Vector3.Cross(tangent,Mathf.Abs(tangent.y)>.9f?Vector3.forward:Vector3.up).normalized;var other=Vector3.Cross(tangent,axis).normalized;
            for(int j=0;j<sides;j++){float angle=j*Mathf.PI*2/sides;v.Add(points[i]+radius*(axis*Mathf.Cos(angle)+other*Mathf.Sin(angle)));}
            if(i==0)continue;
            for(int j=0;j<sides;j++){int p=first+(i-1)*sides+j,q=first+(i-1)*sides+(j+1)%sides,r=q+sides,s=p+sides;tr.AddRange(new[]{p,q,r,p,r,s});}
        }
    }
    public static void Build()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play first");
        if(GameObject.Find(New))throw new Exception("N6 exists; refusing duplicate build");
        var old=GameObject.Find(Old);if(!old)throw new Exception("Original missing");ReadOriginal();
        Directory.CreateDirectory(Art);AssetDatabase.Refresh();
        wood=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_Timber.mat");
        stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneCarved.mat");
        woodLight=CopyMaterial("N6_WarmPlanks",wood,new Color(.43f,.29f,.16f));
        rope=CopyMaterial("N6_Hemp",wood,new Color(.63f,.48f,.27f));
        rune=new Material(Shader.Find("Reliquary/N1 Rune Inlay")){name="N6_AnchorInlay"};rune.SetFloat("_RuneGlow",.12f);AssetDatabase.CreateAsset(rune,Art+"N6_AnchorInlay.mat");
        root=new GameObject("Bridge_PlankRope_N6").transform;root.SetParent(old.transform.parent,false);Undo.RegisterCreatedObjectUndo(root.gameObject,"N6 rope bridge");
        var v=new List<Vector3>();var tr=new List<int>();const int count=114;
        for(int i=0;i<count;i++)
        {
            float t0=i/(float)count,t1=(i+1f)/count;var p=Point(t0);var q=Point(t1);
            Quad(v,tr,p+Vector3.left*.9f,q+Vector3.left*.9f,q+Vector3.right*.9f,p+Vector3.right*.9f);
            var plank=Box("Plank_"+i,(p+q)/2-Vector3.up*.085f,new Vector3(width,.17f,Vector3.Distance(p,q)-.018f),i%4==0?wood:woodLight);
            plank.transform.rotation=Quaternion.LookRotation(q-p);
            // Small dark wooden pegs and alternate wear marks, never separate walking colliders.
            foreach(int side in new[]{-1,1})Box("Wooden_Peg",(p+q)/2+new Vector3(side*.73f,.004f,0),new Vector3(.045f,.009f,.045f),wood);
        }
        MeshObject("Continuous_Walkable_Deck",v,tr,null,true);
        v=new List<Vector3>();tr=new List<int>();
        foreach(int side in new[]{-1,1})
        {
            float x=side*1.08f;
            foreach(float height in new[]{-.16f,.48f,1.22f})
            {
                var points=new List<Vector3>();for(int i=0;i<=114;i++){float t=i/114f;var p=Point(t,x);p.y+=height-(height>0?.20f*4*t*(1-t):0);points.Add(p);}
                Tube(v,tr,points,height<0?.065f:.045f);
            }
            for(int i=1;i<38;i++)
            {
                float t=i/38f;var p=Point(t,x);float sag=.20f*4*t*(1-t);
                Tube(v,tr,new List<Vector3>{p+Vector3.up*(-.16f),p+Vector3.up*(1.22f-sag)},.024f);
            }
            foreach(float t in new[]{0f,1f})
            {
                var p=Point(t,x);float low=100,high=-100;
                foreach(float dx in new[]{-.32f,0,.32f})foreach(float dz in new[]{-.40f,0,.40f})
                {float y=Bed(p.x+dx,p.z+dz);low=Mathf.Min(low,y);high=Mathf.Max(high,y);}
                low-=.2f;float cap=Mathf.Max(p.y+.12f,high+.12f);
                Box("Bedded_Anchor",new Vector3(p.x,(low+cap)/2,p.z),new Vector3(.64f,cap-low,.8f),stone);
                Box("Carved_End_Post",new Vector3(p.x,(cap+p.y+1.6f)/2,p.z),new Vector3(.30f,p.y+1.6f-cap,.34f),wood);
                Box("Post_Crown",p+Vector3.up*1.61f,new Vector3(.42f,.13f,.46f),woodLight);
                foreach(float h in new[]{.48f,1.22f})
                {
                    var wrap=new List<Vector3>();for(int j=0;j<=36;j++){float angle=j*Mathf.PI/6;wrap.Add(p+new Vector3(.225f*Mathf.Cos(angle),h-.07f+j*.004f,.245f*Mathf.Sin(angle)));}Tube(v,tr,wrap,.029f);
                    Tube(v,tr,new List<Vector3>{p+new Vector3(side*.2f,h,0),p+new Vector3(side*.31f,h-.1f,.09f),p+new Vector3(side*.20f,h-.17f,.14f),p+new Vector3(side*.18f,h-.04f,.02f),p+new Vector3(side*.28f,h-.30f,.06f)},.037f);
                }
                // Recess-like chevron carving and a quiet temple glyph on each stone anchor.
                foreach(int sign in new[]{-1,1})
                {
                    var mark=Box("Post_Carving",p+new Vector3(sign*.06f,1.44f,-.173f),new Vector3(.025f,.17f,.012f),woodLight);mark.transform.rotation=Quaternion.Euler(0,0,sign*35);
                    var glyph=Box("Anchor_Rune",new Vector3(p.x+side*.323f,cap-.14f,p.z+sign*.07f),new Vector3(.012f,.17f,.023f),rune);glyph.transform.rotation=Quaternion.Euler(sign*30,0,0);
                }
            }
        }
        MeshObject("Rope_Handlines_Lashings_Knots",v,tr,rope);
        // Cross battens carry the planks onto the lower suspension ropes.
        for(int i=1;i<38;i++)Box("Underdeck_Batten",Point(i/38f)-Vector3.up*.22f,new Vector3(2.26f,.12f,.16f),wood);
        Undo.RecordObject(old,"Archive original N6 bridge");old.SetActive(false);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);Physics.SyncTransforms();
        Debug.Log("N6 built, original disabled in place; scene NOT saved");
    }
    static void ReadOriginal()
    {
        var parent = GameObject.Find("VALLEY_Reclaimed/Bridges").transform;
        var deck = parent.Find("B3_rope/Deck");
        a = deck.TransformPoint(new Vector3(0,.5f,.5f));
        b = deck.TransformPoint(new Vector3(0,.5f,-.5f));
        width = deck.lossyScale.x;
    }
    static Vector3 Point(float t, float x=0)
    {
        var p=Vector3.Lerp(a,b,t); p.x+=x;
        p.y-=Sag(t); return p;
    }
    static float Sag(float t)
    {
        // Preserve the first/last 4.56m of original bank grading; ease into the hanging span.
        float u=Mathf.Clamp01((t-.08f)/.84f);return .45f*Mathf.Pow(Mathf.Sin(Mathf.PI*u),2);
    }
    static float Bed(float x,float z) => TempleBridgeN2.Bed(x,z);
    static float Water(float x,float z)
    {
        var mf=GameObject.Find("RiverSurface").GetComponent<MeshFilter>();
        var v=mf.sharedMesh.vertices; var tr=mf.sharedMesh.triangles;
        for(int i=0;i<tr.Length;i+=3)
        {
            var p=mf.transform.TransformPoint(v[tr[i]]);var q=mf.transform.TransformPoint(v[tr[i+1]]);var r=mf.transform.TransformPoint(v[tr[i+2]]);
            float d=(q.z-r.z)*(p.x-r.x)+(r.x-q.x)*(p.z-r.z);if(Mathf.Abs(d)<.000001f)continue;
            float u=((q.z-r.z)*(x-r.x)+(r.x-q.x)*(z-r.z))/d;
            float w=((r.z-p.z)*(x-r.x)+(p.x-r.x)*(z-r.z))/d;
            if(u>=0&&w>=0&&u+w<=1)return u*p.y+w*q.y+(1-u-w)*r.y;
        }
        return float.NaN;
    }
    public static void Survey()
    {
        ReadOriginal();Physics.SyncTransforms();var log=new StringBuilder();
        var old=GameObject.Find(Old);
        foreach(var r in old.GetComponentsInChildren<Renderer>())log.AppendLine(r.name+" "+r.bounds+" material="+AssetDatabase.GetAssetPath(r.sharedMaterial));
        log.AppendLine("South endpoint="+a.ToString("F5")+" north="+b.ToString("F5")+" width="+width);
        for(int i=-1;i<=20;i++)
        {
            float t=i/19f;var p=Vector3.LerpUnclamped(a,b,t);
            log.AppendLine("t="+t+" xyz="+p.ToString("F4")+" bed="+Bed(p.x,p.z)+" water="+Water(p.x,p.z)+" proposedSagTop="+Point(Mathf.Clamp01(t)).y);
        }
        foreach(int side in new[]{-1,1})foreach(float t in new[]{0f,1f})
        {var p=Point(t,side*1.18f);log.AppendLine("Anchor sample "+p+" bed="+Bed(p.x,p.z));}
        File.WriteAllText(Reports+"N6_measurements.txt",log.ToString());Debug.Log(log);
    }
    public static void Verify()
    {
        var g=GameObject.Find(New);
        if(!g){Debug.Log("N6 EXPECTED FAIL: replacement bridge absent");return;}
        ReadOriginal();root=g.transform;Physics.SyncTransforms();var log=new StringBuilder();int walks=0;
        foreach(float lane in new[]{-.45f,0,.45f})foreach(int direction in new[]{-1,1})
        {
            float start=direction==1?a.z-1.5f:b.z+1.5f;float end=direction==1?b.z+1.5f:a.z-1.5f;
            var probe=new GameObject("N6_CapsuleProbe");
            try
            {
                probe.transform.position=new Vector3(a.x+lane,Bed(a.x+lane,start)+.08f,start);
                var cc=probe.AddComponent<CharacterController>();cc.radius=.3f;cc.height=1.8f;cc.center=Vector3.up*.9f;cc.stepOffset=.35f;cc.slopeLimit=55;cc.skinWidth=.03f;cc.minMoveDistance=0;
                int stalls=0;float maxDrop=0,maxSurfaceError=0;
                for(int i=0;i<1720;i++)
                {
                    var prev=probe.transform.position;cc.Move(new Vector3(0,-.025f,direction*.035f));var p=probe.transform.position;
                    if(Mathf.Abs(p.z-prev.z)<.005f)stalls++;maxDrop=Mathf.Max(maxDrop,prev.y-p.y);
                    if(p.z>a.z+.4f&&p.z<b.z-.4f)maxSurfaceError=Mathf.Max(maxSurfaceError,Mathf.Abs(p.y-Point((p.z-a.z)/(b.z-a.z)).y));
                }
                bool ok=direction*(probe.transform.position.z-end)>-.15f&&stalls<5&&maxDrop<.35f&&maxSurfaceError<.15f;
                if(ok)walks++;log.AppendLine("Walk lane="+lane+" direction="+direction+" "+(ok?"PASS":"FAIL")+" end="+probe.transform.position+" stalls="+stalls+" maxDrop="+maxDrop+" surfaceError="+maxSurfaceError);
            }
            finally{UnityEngine.Object.DestroyImmediate(probe);}
        }
        int support=0,total=0,tris=0,clear=0,head=0,bankOverlaps=0;float maxSlope=0,endError=0;
        foreach(var mf in root.GetComponentsInChildren<MeshFilter>())tris+=mf.sharedMesh.triangles.Length/3;
        foreach(var tr in root.GetComponentsInChildren<Transform>())if(tr.name=="Bedded_Anchor")
        foreach(float x in new[]{-.5f,.5f})foreach(float z in new[]{-.5f,.5f})
        {total++;var p=tr.TransformPoint(new Vector3(x,-.5f,z));float bed=Bed(p.x,p.z);bool ok=p.y<=bed+.005f;if(ok)support++;log.AppendLine("Anchor corner "+(ok?"PASS":"FAIL")+" "+p+" bed="+bed);}
        var collision=root.Find("Continuous_Walkable_Deck").GetComponent<MeshCollider>();
        foreach(var p in new[]{a,b})
        {RaycastHit hit;if(collision.Raycast(new Ray(p+Vector3.up,Vector3.down),out hit,2))endError=Mathf.Max(endError,Mathf.Abs(hit.point.y-p.y));else endError=100;}
        for(int i=0;i<114;i++)
        {
            float t=(i+.5f)/114;var p=Point(t);head++;
            float surface=p.y;
            foreach(float dx in new[]{-.88f,0,.88f})foreach(float dz in new[]{-.2f,.2f})surface=Mathf.Max(surface,Bed(p.x+dx,p.z+dz));
            if(surface>p.y+.03f){bankOverlaps++;log.AppendLine("Existing bank above deck edge at "+p+" by="+(surface-p.y)+"; clearance sampled above actual walking surface");}
            if(Physics.OverlapBox(new Vector3(p.x,surface+1.27f,p.z),new Vector3(.88f,1.24f,.20f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore).Length==0)clear++;
            var d=Point((i+1)/114f)-Point(i/114f);maxSlope=Mathf.Max(maxSlope,Mathf.Atan2(Mathf.Abs(d.y),Mathf.Abs(d.z))*Mathf.Rad2Deg);
        }
        bool backup=!root.parent.Find("B3_rope").gameObject.activeSelf;
        int ropeColliders=0;foreach(var c in root.GetComponentsInChildren<Collider>())if(c.name.Contains("Rope"))ropeColliders++;
        log.AppendLine("Walks="+walks+"/6 support="+support+"/"+total+" headroomAboveWalkingSurface="+clear+"/"+head+" inheritedBankEdgeSamples="+bankOverlaps+" triangles="+tris+" slope="+maxSlope+" endpointError="+endError+" width="+width+" backupDisabled="+backup+" ropeColliders="+ropeColliders+" sceneDirty="+g.scene.isDirty);
        bool all=walks==6&&support==total&&total>0&&clear==head&&tris<25000&&maxSlope<20&&endError<.001f&&backup&&ropeColliders==0;
        log.AppendLine("OVERALL "+(all?"PASS":"FAIL"));File.WriteAllText(Reports+"N6_verification.txt",log.ToString());Debug.Log(log);
    }
    public static void Capture(string state)
    {
        ReadOriginal();var g=new GameObject("N6_TemporaryCamera");var cam=g.AddComponent<Camera>();if(Camera.main)cam.CopyFrom(Camera.main);
        cam.enabled=false;cam.useOcclusionCulling=false;cam.depthTextureMode=DepthTextureMode.Depth;cam.nearClipPlane=.1f;cam.farClipPlane=1000;cam.fieldOfView=65;cam.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
        var rt=new RenderTexture(1280,850,24);var tex=new Texture2D(1280,850,TextureFormat.RGB24,false);var previous=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation=false;cam.targetTexture=rt;
            Vector3[] pos={a+new Vector3(0,1.65f,-3),b+new Vector3(0,1.65f,3),new Vector3(207,85,274),new Vector3(174,56.4f,289)};
            Vector3[] aim={Point(.35f)+Vector3.up*.6f,Point(.65f)+Vector3.up*.6f,Point(.5f),Point(.5f)};
            string[] names={"south_eye","north_eye","aerial","water"};
            for(int i=0;i<pos.Length;i++){cam.transform.position=pos[i];cam.transform.LookAt(aim[i]);cam.Render();cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,850),0,0);tex.Apply();File.WriteAllBytes(Reports+"N6_"+state+"_"+names[i]+".png",tex.EncodeToPNG());}
        }
        finally{ShaderUtil.allowAsyncCompilation=async;RenderTexture.active=previous;cam.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(g);}
    }
}
#endif
