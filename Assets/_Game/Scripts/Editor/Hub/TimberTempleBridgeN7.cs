#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class TimberTempleBridgeN7
{
    const string Reports="Docs/Hub/Overnight/reports/";
    const string Old="REPAIR_F/B2_timber_Crafted_F";
    const string New="REPAIR_F/Bridge_TimberTemple_N7";
    static Transform root;
    static float top,half;
    const string Art="Assets/_Game/Art/Hub/N7/";
    static Material stone,carved,timber,rune,amber;
    static Material Mat(string name)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/"+name+".mat");
    static GameObject Box(string name,Vector3 p,Vector3 size,Material mat)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(root,false);g.transform.localPosition=p;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=mat;UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());return g;
    }
    static void Beam(string name,Vector3 a,Vector3 b,float width,Material mat)
    {var g=Box(name,(a+b)/2,new Vector3(width,width,Vector3.Distance(a,b)),mat);g.transform.localRotation=Quaternion.LookRotation(b-a);}
    static void Pier(float z)
    {
        float low=100;
        foreach(float x in new[]{-3.2f,0,3.2f})foreach(float dz in new[]{-1.15f,0,1.15f}){var p=root.TransformPoint(new Vector3(x,0,z+dz));p.y=Bed(p);low=Mathf.Min(low,root.InverseTransformPoint(p).y);}low-=.2f;
        float high=top-.45f;
        // Near the banks the buried foundations remain connected to the deck even on sloping bedrock.
        low=Mathf.Min(low,high-.3f);
        Box("Bedded_Foundation_"+z,new Vector3(0,low+.18f,z),new Vector3(6.4f,.36f,2.3f),carved);
        Box("Bedded_Pier_"+z,new Vector3(0,(low+high)/2,z),new Vector3(5.85f,high-low,1.7f),stone);
        Box("Flat_Carved_Capital",new Vector3(0,top-.39f,z),new Vector3(6.3f,.28f,2.05f),carved);
        if(high-low>1.4f)foreach(int side in new[]{-1,1})
        {
            Box("Pier_Recess",new Vector3(side*2.931f,(high+low)/2,z),new Vector3(.035f,(high-low)*.52f,.92f),carved);
            float y=(high+low)/2;float x=side*2.956f;
            Beam("Pier_Rune",new Vector3(x,y-.4f,z),new Vector3(x,y+.4f,z),.055f,rune);
            Beam("Pier_Rune",new Vector3(x,y,z-.25f),new Vector3(x,y+.25f,z),.055f,rune);
            Beam("Pier_Rune",new Vector3(x,y,z+.25f),new Vector3(x,y-.25f,z),.055f,rune);
        }
    }
    static void Post(float x,float z,bool lamp)
    {
        Box("Carved_Parapet_Post",new Vector3(x,top+.58f,z),new Vector3(.58f,1.16f,.64f),stone);
        Box("Post_Foot",new Vector3(x,top+.12f,z),new Vector3(.7f,.24f,.76f),carved);
        Box("Glyph_Crown",new Vector3(x,top+1.18f,z),new Vector3(.72f,.16f,.78f),carved);
        foreach(int face in new[]{-1,1}){float xx=x+face*.296f;Beam("Post_Glyph",new Vector3(xx,top+.35f,z),new Vector3(xx,top+.96f,z),.035f,rune);Beam("Post_Glyph",new Vector3(xx,top+.65f,z-.17f),new Vector3(xx,top+.86f,z),.035f,rune);Beam("Post_Glyph",new Vector3(xx,top+.65f,z+.17f),new Vector3(xx,top+.44f,z),.035f,rune);}
        if(!lamp)return;
        float side=Mathf.Sign(x),lx=x+side*.63f;
        Box("Lantern_Holder",new Vector3(x,top+1.68f,z),new Vector3(.12f,.88f,.12f),timber);
        Beam("Lantern_Bracket",new Vector3(x,top+2.06f,z),new Vector3(lx,top+2.06f,z),.1f,timber);
        Beam("Lantern_Brace",new Vector3(x,top+1.68f,z),new Vector3(lx,top+2.06f,z),.07f,timber);
        Box("Lantern_Hanger",new Vector3(lx,top+1.94f,z),new Vector3(.055f,.24f,.055f),carved);
        Box("Warm_Lantern_Core",new Vector3(lx,top+1.60f,z),new Vector3(.24f,.34f,.24f),amber);
        Box("Lantern_Lid",new Vector3(lx,top+1.83f,z),new Vector3(.42f,.13f,.42f),carved);
        Box("Lantern_Base",new Vector3(lx,top+1.38f,z),new Vector3(.38f,.12f,.38f),carved);
        foreach(float dx in new[]{-.16f,.16f})foreach(float dz in new[]{-.16f,.16f})Box("Lantern_Frame",new Vector3(lx+dx,top+1.61f,z+dz),new Vector3(.045f,.4f,.045f),timber);
    }
    public static void Build()
    {
        if(EditorApplication.isPlaying)throw new Exception("Edit mode only");if(GameObject.Find(New))throw new Exception("N7 already exists");var old=Original();if(!old||!old.gameObject.activeSelf)throw new Exception("Active original required");
        Directory.CreateDirectory(Art);AssetDatabase.Refresh();stone=Mat("Hub_StoneLimestone");carved=Mat("Hub_StoneCarved");timber=Mat("Hub_Timber");
        rune=new Material(Shader.Find("Reliquary/N1 Rune Inlay")){name="N7_DimRune"};rune.SetFloat("_RuneGlow",.09f);AssetDatabase.CreateAsset(rune,Art+"N7_DimRune.mat");
        amber=new Material(rune){name="N7_WarmLantern"};amber.SetColor("_BaseColor",new Color(.34f,.17f,.035f));amber.SetColor("_EmissionColor",new Color(1.5f,.6f,.12f));amber.SetFloat("_RuneGlow",.35f);AssetDatabase.CreateAsset(amber,Art+"N7_WarmLantern.mat");
        root=new GameObject("Bridge_TimberTemple_N7").transform;root.SetParent(old.parent,false);root.SetPositionAndRotation(old.position,old.rotation);root.localScale=old.localScale;Undo.RegisterCreatedObjectUndo(root.gameObject,"N7 timber temple bridge");Setup(root);
        var original=old.GetComponentInChildren<BoxCollider>(true);var dg=new GameObject("Continuous_Deck");dg.transform.SetParent(root,false);var deck=dg.AddComponent<BoxCollider>();deck.center=original.center;deck.size=original.size;
        Box("Recessed_Timber_Deck",new Vector3(0,top-.22f,0),new Vector3(5,.28f,half*2),timber);
        int boards=88;float pitch=half*2/boards;for(int i=0;i<boards;i++)Box("Timber_Plank_"+i,new Vector3(0,top-.06f,-half+(i+.5f)*pitch),new Vector3(5,.12f,pitch-.014f),timber);
        foreach(int side in new[]{-1,1})
        {
            float x=side*2.86f;
            Box("Stone_Edge_Cap",new Vector3(side*2.75f,top-.03f,0),new Vector3(.5f,.3f,half*2),carved);
            Box("Timber_Stringer",new Vector3(side*2.25f,top-.48f,0),new Vector3(.38f,.5f,half*2),timber);
            var rail=new GameObject("Continuous_Rail_Collision");rail.transform.SetParent(root,false);var rc=rail.AddComponent<BoxCollider>();rc.center=new Vector3(side*2.78f,top+.58f,0);rc.size=new Vector3(.56f,1.16f,half*2);
            foreach(float y in new[]{.43f,.99f})Box("Timber_Handrail",new Vector3(x,top+y,0),new Vector3(.18f,.2f,half*2),timber);
            for(int i=0;i<11;i++){float z=-half+.6f+i*(half*2-1.2f)/10;Post(x,z,i==0||i==5||i==10);}
            for(int i=0;i<44;i++)Box("Dim_Edge_Inlay",new Vector3(side*2.68f,top+.124f,-half+(i+.5f)*half*2/44),new Vector3(.045f,.012f,half*2/44-.18f),rune);
        }
        foreach(float z in new[]{-24f,-16,-8,0,8,16,24})Pier(z);
        Undo.RecordObject(old.gameObject,"Disable original N7 bridge");old.gameObject.SetActive(false);Physics.SyncTransforms();UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);Debug.Log("N7 built; original disabled in place; scene NOT saved");
    }
    static Transform Original()=>GameObject.Find("REPAIR_F").transform.Find("B2_timber_Crafted_F");
    static float Bed(Vector3 p)=>TempleBridgeN2.Bed(p.x,p.z);
    static string V(Vector3 v)=>v.ToString("F5");
    static void Setup(Transform tr){root=tr;var d=Original().GetComponentInChildren<BoxCollider>(true);top=d.center.y+d.size.y/2;half=d.size.z/2;}
    static float Water(Vector3 p)
    {
        var f=GameObject.Find("RiverSurface").GetComponent<MeshFilter>();var v=f.sharedMesh.vertices;var t=f.sharedMesh.triangles;
        for(int i=0;i<t.Length;i+=3){var a=f.transform.TransformPoint(v[t[i]]);var b=f.transform.TransformPoint(v[t[i+1]]);var c=f.transform.TransformPoint(v[t[i+2]]);float den=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);if(Mathf.Abs(den)<.000001f)continue;float u=((b.z-c.z)*(p.x-c.x)+(c.x-b.x)*(p.z-c.z))/den;float w=((c.z-a.z)*(p.x-c.x)+(a.x-c.x)*(p.z-c.z))/den;if(u>=0&&w>=0&&u+w<=1)return u*a.y+w*b.y+(1-u-w)*c.y;}
        return float.NaN;
    }
    public static void Survey()
    {
        Setup(Original());Physics.SyncTransforms();var s=new StringBuilder();s.AppendLine("Original "+Old+" position="+V(root.position)+" rotation="+V(root.eulerAngles)+" scale="+V(root.lossyScale));
        foreach(var r in root.GetComponentsInChildren<Renderer>())s.AppendLine(r.name+" bounds="+r.bounds+" material="+AssetDatabase.GetAssetPath(r.sharedMaterial)+" color="+r.sharedMaterial.color+" MPB="+r.HasPropertyBlock());
        var d=root.GetComponentInChildren<BoxCollider>();s.AppendLine("Deck center="+V(d.center)+" size="+V(d.size));
        foreach(int end in new[]{-1,1})foreach(float dz in new[]{-2f,0,2f})foreach(float x in new[]{-2f,0,2f}){var p=root.TransformPoint(new Vector3(x,top,end*(half+dz)));s.AppendLine("Join side="+end+" offset="+dz+" lane="+x+" deck="+V(p)+" ground="+Bed(p));}
        for(float z=-24;z<=24;z+=4){var p=root.TransformPoint(new Vector3(0,top,z));s.AppendLine("River localZ="+z+" point="+V(p)+" water="+Water(p)+" bed="+Bed(p));}
        foreach(var t in GameObject.Find("VALLEY_Reclaimed").GetComponentsInChildren<Transform>())if(t.name.Contains("Path"))s.AppendLine("Path root="+t.name+" position="+V(t.position));
        File.WriteAllText(Reports+"N7_measurements.txt",s.ToString());Debug.Log(s.ToString());
    }
    public static void Verify()
    {
        var bridge=GameObject.Find(New);if(!bridge){File.WriteAllText(Reports+"N7_prebuild.txt","FAIL: replacement missing as expected; acceptance checks require new bridge.");Debug.Log("N7 PREBUILD FAIL: replacement missing as expected");return;}Setup(bridge.transform);Physics.SyncTransforms();var s=new StringBuilder();int walks=0,rails=0,clear=0,count=0,support=0,total=0,tris=0;
        foreach(float x in new[]{-2f,0,2f})foreach(int dir in new[]{-1,1})
        {
            var go=new GameObject("N7_CapsuleProbe");try{var start=root.TransformPoint(new Vector3(x,top,-dir*(half+2)));start.y=Bed(start)+.12f;go.transform.position=start;var cc=go.AddComponent<CharacterController>();cc.radius=.3f;cc.height=1.8f;cc.center=Vector3.up*.9f;cc.stepOffset=.35f;cc.slopeLimit=55;cc.skinWidth=.03f;cc.minMoveDistance=0;float drop=0;int stalled=0;int steps=Mathf.CeilToInt((2*half+4)/.035f);
                for(int i=0;i<steps;i++){var prev=go.transform.position;cc.Move(root.forward*(dir*.035f)+Vector3.down*.025f);drop=Mathf.Max(drop,prev.y-go.transform.position.y);if(Vector3.Dot(go.transform.position-prev,root.forward*dir)<.005f)stalled++;}
                var end=root.InverseTransformPoint(go.transform.position);bool ok=dir*end.z>=half+1.8f&&Mathf.Abs(go.transform.position.y-Bed(go.transform.position))<.3f&&drop<.36f&&stalled<5;if(ok)walks++;s.AppendLine("Walk lane="+x+" dir="+dir+" "+(ok?"PASS":"FAIL")+" end="+V(go.transform.position)+" local="+V(end)+" drop="+drop+" stalled="+stalled);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        foreach(float z in new[]{-22f,-12,0,12,22})foreach(int side in new[]{-1,1}){var go=new GameObject("N7_RailProbe");try{go.transform.position=root.TransformPoint(new Vector3(0,top+.05f,z));var cc=go.AddComponent<CharacterController>();cc.radius=.3f;cc.height=1.8f;cc.center=Vector3.up*.9f;cc.stepOffset=.35f;cc.slopeLimit=55;cc.skinWidth=.03f;for(int i=0;i<150;i++)cc.Move(root.right*(side*.035f)+Vector3.down*.025f);var p=root.InverseTransformPoint(go.transform.position);bool ok=Mathf.Abs(p.x)<2.3f&&p.y>top-.1f;if(ok)rails++;s.AppendLine("Rail z="+z+" side="+side+" "+(ok?"PASS":"FAIL")+" local="+V(p));}finally{UnityEngine.Object.DestroyImmediate(go);}}
        for(float z=-half+.25f;z<half;z+=.5f){count++;var p=root.TransformPoint(new Vector3(0,top+1.26f,z));var hits=Physics.OverlapBox(p,new Vector3(2.49f,1.24f,.24f),root.rotation,~0,QueryTriggerInteraction.Ignore);if(hits.Length==0)clear++;else foreach(var h in hits)s.AppendLine("Clearance blocked "+h.name+" localZ="+z);}
        foreach(var mf in root.GetComponentsInChildren<MeshFilter>())tris+=mf.sharedMesh.triangles.Length/3;
        foreach(var t in root.GetComponentsInChildren<Transform>())if(t.name.StartsWith("Bedded_"))foreach(float x in new[]{-.5f,.5f})foreach(float z in new[]{-.5f,.5f}){total++;var p=t.TransformPoint(new Vector3(x,-.5f,z));float bed=Bed(p);bool ok=p.y<=bed+.01f;if(ok)support++;s.AppendLine("Support "+t.name+" "+(ok?"PASS":"FAIL")+" bottom="+V(p)+" bed="+bed);}
        var deck=root.Find("Continuous_Deck").GetComponent<BoxCollider>();var orig=Original().GetComponentInChildren<BoxCollider>(true);float error=0;foreach(int end in new[]{-1,1})error=Mathf.Max(error,Vector3.Distance(deck.transform.TransformPoint(deck.center+new Vector3(0,deck.size.y/2,end*deck.size.z/2)),orig.transform.TransformPoint(orig.center+new Vector3(0,orig.size.y/2,end*orig.size.z/2))));
        bool all=walks==6&&rails==10&&clear==count&&support==total&&total>0&&tris<25000&&deck.size.x>=3&&error<.001f&&!Original().gameObject.activeSelf;
        s.AppendLine("CC="+walks+"/6 rails="+rails+"/10 clearance="+clear+"/"+count+" support="+support+"/"+total+" tris="+tris+" endpointError="+error+" width="+deck.size.x+" backupActive="+Original().gameObject.activeSelf+" dirty="+bridge.scene.isDirty);s.AppendLine("OVERALL "+(all?"PASS":"FAIL"));File.WriteAllText(Reports+"N7_verification.txt",s.ToString());Debug.Log(s.ToString());
    }
    public static void Capture(string state)
    {
        Setup(Original());var go=new GameObject("N7_TemporaryCamera");var cam=go.AddComponent<Camera>();if(Camera.main)cam.CopyFrom(Camera.main);cam.enabled=false;cam.useOcclusionCulling=false;cam.depthTextureMode=DepthTextureMode.Depth;cam.nearClipPlane=.1f;cam.farClipPlane=1000;cam.fieldOfView=65;cam.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
        var rt=new RenderTexture(1280,850,24);var tex=new Texture2D(1280,850,TextureFormat.RGB24,false);var previous=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;
        try{ShaderUtil.allowAsyncCompilation=false;cam.targetTexture=rt;Vector3[] pos={new Vector3(0,top+1.65f,-half-3),new Vector3(0,top+1.65f,half+3),new Vector3(-24,-.4f,0),new Vector3(26,29,-33)};Vector3[] aim={new Vector3(0,top,0),new Vector3(0,top,0),new Vector3(0,-.4f,0),Vector3.zero};string[] names={"north_eye","south_eye","water","aerial"};for(int i=0;i<pos.Length;i++){cam.transform.position=root.TransformPoint(pos[i]);cam.transform.LookAt(root.TransformPoint(aim[i]));cam.Render();cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,850),0,0);tex.Apply();File.WriteAllBytes(Reports+"N7_"+state+"_"+names[i]+".png",tex.EncodeToPNG());}}finally{ShaderUtil.allowAsyncCompilation=async;RenderTexture.active=previous;cam.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(go);}
    }
}
#endif
