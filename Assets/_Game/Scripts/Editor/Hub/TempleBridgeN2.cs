#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class TempleBridgeN2
{
    const string Reports="Docs/Hub/Overnight/reports/";
    const string Art="Assets/_Game/Art/Hub/N2/";
    static Transform root;
    static Material stone,carved,glyph;
    static float top;
    static GameObject Box(string name,Vector3 p,Vector3 size,Material material,bool collider=false)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(root,false);go.transform.localPosition=p;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;
        if(!collider)UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go;
    }
    static void Quad(System.Collections.Generic.List<Vector3> v,System.Collections.Generic.List<int> t,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
    {int n=v.Count;v.AddRange(new[]{a,b,c,d});t.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});}
    static void Arch(float start,int index)
    {
        var v=new System.Collections.Generic.List<Vector3>();var t=new System.Collections.Generic.List<int>();
        for(int i=0;i<16;i++)
        {
            float z0=start+15*i/16f,z1=start+15*(i+1)/16f;
            float y0=-4.6f+4*Mathf.Sqrt(Mathf.Max(0,1-Mathf.Pow((z0-start-7.5f)/7.5f,2)));
            float y1=-4.6f+4*Mathf.Sqrt(Mathf.Max(0,1-Mathf.Pow((z1-start-7.5f)/7.5f,2)));
            float roof=top-.48f;
            Quad(v,t,new Vector3(-2.85f,y0,z0),new Vector3(-2.85f,y1,z1),new Vector3(-2.85f,roof,z1),new Vector3(-2.85f,roof,z0));
            Quad(v,t,new Vector3(2.85f,y1,z1),new Vector3(2.85f,y0,z0),new Vector3(2.85f,roof,z0),new Vector3(2.85f,roof,z1));
            Quad(v,t,new Vector3(-2.85f,y0,z0),new Vector3(2.85f,y0,z0),new Vector3(2.85f,y1,z1),new Vector3(-2.85f,y1,z1));
            Quad(v,t,new Vector3(-2.85f,roof,z1),new Vector3(2.85f,roof,z1),new Vector3(2.85f,roof,z0),new Vector3(-2.85f,roof,z0));
            // Individual radial stones on both arch faces leave fine recessed joints.
            for(int side=-1;side<=1;side+=2){var p=new Vector3(side*2.9f,(y0+y1)/2+.18f,(z0+z1)/2);var block=Box("Arch_"+index+"_Voussoir",p,new Vector3(.2f,.36f,Vector2.Distance(new Vector2(z0,y0),new Vector2(z1,y1))*.94f),carved);block.transform.localRotation=Quaternion.Euler(-Mathf.Atan2(y1-y0,z1-z0)*Mathf.Rad2Deg,0,0);}
        }
        var mesh=new Mesh{name="N2_Arch_"+index};mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Art+mesh.name+".asset");
        var go=new GameObject(mesh.name);go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=stone;
    }
    public static void Build()
    {
        if(GameObject.Find("REPAIR_F/Bridge_Temple_N2"))throw new Exception("Bridge already exists");
        var old=GameObject.Find("REPAIR_F/B1_timber_Crafted_F");if(!old)throw new Exception("Original missing");
        var originalDeck=old.GetComponentInChildren<BoxCollider>();top=originalDeck.center.y+originalDeck.size.y/2;
        Directory.CreateDirectory(Art);AssetDatabase.Refresh();
        stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneLimestone.mat");carved=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneCarved.mat");
        glyph=new Material(carved){name="N2_QuietGlyph"};glyph.SetFloat("_RuneStrength",.28f);AssetDatabase.CreateAsset(glyph,Art+"N2_QuietGlyph.mat");
        root=new GameObject("Bridge_Temple_N2").transform;root.SetParent(old.transform.parent,false);root.SetPositionAndRotation(old.transform.position,old.transform.rotation);root.localScale=old.transform.localScale;Undo.RegisterCreatedObjectUndo(root.gameObject,"Create temple bridge N2");
        var deck=new GameObject("Continuous_Walkable_Deck");deck.transform.SetParent(root,false);var box=deck.AddComponent<BoxCollider>();box.center=originalDeck.center;box.size=originalDeck.size;
        Box("Deck_Foundation",new Vector3(0,top-.4f,0),new Vector3(5.8f,.6f,54),stone);
        for(int i=0;i<27;i++)for(int lane=0;lane<2;lane++)Box("Worn_Slab_"+i+"_"+lane,new Vector3(lane==0?-1.25f:1.25f,top-.1f,-26+i*2),new Vector3(2.5f,.2f,1.97f),(i+lane)%5==0?carved:stone);
        for(int side=-1;side<=1;side+=2)
        {
            var rail=new GameObject("Continuous_Parapet_Collider");rail.transform.SetParent(root,false);var rc=rail.AddComponent<BoxCollider>();rc.center=new Vector3(side*2.85f,top+.5f,0);rc.size=new Vector3(.7f,1,54);
            for(int i=0;i<27;i++)
            {
                float z=-26+i*2;float height=.78f+(i%4)*.025f;
                Box("Parapet_Block",new Vector3(side*2.85f,top+height/2,z),new Vector3(.65f,height,1.96f),stone);
                Box("Worn_Coping",new Vector3(side*2.85f,top+height+.08f,z),new Vector3(.68f,.16f,1.94f),carved);
            }
            foreach(float z in new[]{-25.8f,-15f,0f,15f,25.8f})
            {
                Box("Carved_Waypost",new Vector3(side*3f,top+.65f,z),new Vector3(.82f,1.3f,.9f),glyph);
                Box("Waypost_Cap",new Vector3(side*3f,top+1.34f,z),new Vector3(.95f,.18f,1.04f),carved);
            }
        }
        Arch(-15,1);Arch(0,2);
        foreach(float z in new[]{-23f,-18f,-15f,0f,15f,18f,23f})
        {
            float length=Mathf.Abs(z)>15?6:1.8f;float low=100;
            foreach(float x in new[]{-3.25f,0,3.25f})foreach(float dz in new[]{-(length+.35f)/2,0,(length+.35f)/2}){var p=root.TransformPoint(new Vector3(x,0,z+dz));low=Mathf.Min(low,root.InverseTransformPoint(new Vector3(p.x,Bed(p.x,p.z),p.z)).y);}
            low-=.2f;float high=top-.5f;
            Box(z==0?"Centre_Pier":"Bank_Abutment",new Vector3(0,(low+high)/2,z),new Vector3(6.2f,high-low,length),stone);
            if(z==0||Mathf.Abs(z)==15)Box("Pier_Foundation",new Vector3(0,low+.22f,z),new Vector3(6.5f,.44f,length+.35f),carved);
        }
        Undo.RecordObject(old,"Archive original bridge");old.SetActive(false);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);Physics.SyncTransforms();
        Debug.Log("N2 built; original disabled at REPAIR_F/B1_timber_Crafted_F; scene unsaved");
    }
    public static float Bed(float x,float z)
    {
        foreach(var h in Physics.RaycastAll(new Vector3(x,90,z),Vector3.down,80))
            if(h.collider.name=="ground") return h.point.y;
        throw new Exception("No river bed at "+x+","+z);
    }
    public static void Verify()
    {
        var bridge=GameObject.Find("REPAIR_F/Bridge_Temple_N2");if(!bridge)throw new Exception("N2 missing");root=bridge.transform;
        var log=new StringBuilder();Physics.SyncTransforms();int passed=0;
        // Missing deck, slab snag colliders, wrong bank heights, or an obstruction fail these real CC routes.
        foreach(float x in new[]{149f,151f,153f})for(int reverse=0;reverse<2;reverse++)
        {
            float startZ=reverse==0?262:320,endZ=reverse==0?320:262,dir=reverse==0?1:-1;
            var go=new GameObject("N2_CapsuleProbe");
            try{go.transform.position=new Vector3(x,Bed(x,startZ)+.12f,startZ);var cc=go.AddComponent<CharacterController>();cc.radius=.3f;cc.height=1.8f;cc.center=Vector3.up*.9f;cc.stepOffset=.35f;cc.slopeLimit=55;cc.skinWidth=.03f;cc.minMoveDistance=0;
                float maxDrop=0;int stalled=0;
                for(int i=0;i<1670;i++){var prev=go.transform.position;cc.Move(new Vector3(0,-.025f,dir*.035f));maxDrop=Mathf.Max(maxDrop,prev.y-go.transform.position.y);if(Mathf.Abs(go.transform.position.z-prev.z)<.005f)stalled++;}
                bool ok=dir*(go.transform.position.z-endZ)>=-.15f && Mathf.Abs(go.transform.position.y-Bed(x,go.transform.position.z))<.3f && maxDrop<.36f && stalled<5;if(ok)passed++;
                log.AppendLine("Walk x="+x+" reverse="+reverse+" "+(ok?"PASS":"FAIL")+" end="+go.transform.position.ToString("F4")+" maxDrop="+maxDrop+" stalled="+stalled);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        log.AppendLine("Walk routes "+passed+"/6");
        int railPass=0;
        foreach(float z in new[]{268f,281f,291f,303f,314f})foreach(int side in new[]{-1,1})
        {
            var go=new GameObject("N2_ParapetProbe");try{go.transform.position=new Vector3(151,60.15f,z);var cc=go.AddComponent<CharacterController>();cc.radius=.3f;cc.height=1.8f;cc.center=Vector3.up*.9f;cc.stepOffset=.35f;cc.slopeLimit=55;cc.skinWidth=.03f;for(int i=0;i<150;i++)cc.Move(new Vector3(side*.035f,-.025f,0));bool ok=Mathf.Abs(go.transform.position.x-151)<2.3f&&go.transform.position.y>59.7f;if(ok)railPass++;log.AppendLine("Parapet z="+z+" side="+side+" "+(ok?"PASS":"FAIL")+" end="+go.transform.position);}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        log.AppendLine("Parapets "+railPass+"/10");
        var deck=root.Find("Continuous_Walkable_Deck").GetComponent<BoxCollider>();int clear=0,headTotal=0;
        for(float z=-26.9f;z<=27;z+=.5f){headTotal++;var p=root.TransformPoint(new Vector3(0,deck.center.y+deck.size.y/2+1.26f,z));var hits=Physics.OverlapBox(p,new Vector3(2.49f,1.24f,.24f),root.rotation,~0,QueryTriggerInteraction.Ignore);if(hits.Length==0)clear++;else foreach(var h in hits)log.AppendLine("Headroom blocked "+h.name+" z="+z);}
        log.AppendLine("2.5m headroom, 4.98m interior sampled "+clear+"/"+headTotal);
        int supported=0,supportTotal=0,tris=0;
        foreach(var mf in root.GetComponentsInChildren<MeshFilter>())tris+=mf.sharedMesh.triangles.Length/3;
        foreach(var tr in root.GetComponentsInChildren<Transform>())if(tr.name=="Centre_Pier"||tr.name=="Bank_Abutment"||tr.name=="Pier_Foundation")
        {foreach(float x in new[]{-.5f,.5f})foreach(float z in new[]{-.5f,.5f}){supportTotal++;var p=tr.TransformPoint(new Vector3(x,-.5f,z));float ground=Bed(p.x,p.z);bool ok=p.y<=ground+.01f;if(ok)supported++;log.AppendLine("Support "+tr.name+" "+(ok?"PASS":"FAIL")+" bottom="+p.ToString("F4")+" bed="+ground);}}
        var old=root.parent.Find("B1_timber_Crafted_F");var original=old.GetComponentInChildren<BoxCollider>(true);float maxEndError=0;foreach(int s in new[]{-1,1})maxEndError=Mathf.Max(maxEndError,Vector3.Distance(deck.transform.TransformPoint(deck.center+new Vector3(0,deck.size.y/2,s*deck.size.z/2)),original.transform.TransformPoint(original.center+new Vector3(0,original.size.y/2,s*original.size.z/2))));
        log.AppendLine("Support corners "+supported+"/"+supportTotal+"; triangles="+tris+"; endpoint error="+maxEndError+"; deck width="+deck.size.x+"; backup active="+old.gameObject.activeSelf+"; scene dirty="+bridge.scene.isDirty);
        bool all=passed==6&&railPass==10&&clear==headTotal&&supported==supportTotal&&tris<25000&&maxEndError<.001f&&!old.gameObject.activeSelf;
        log.AppendLine("OVERALL "+(all?"PASS":"FAIL"));File.WriteAllText(Reports+"N2_verification.txt",log.ToString());Debug.Log(log.ToString());
    }
    public static void Survey()
    {
        var b=GameObject.Find("REPAIR_F/B1_timber_Crafted_F");
        var log=new StringBuilder();
        foreach(var r in b.GetComponentsInChildren<Renderer>())log.AppendLine(r.name+" "+r.bounds+" material="+AssetDatabase.GetAssetPath(r.sharedMaterial)+" color="+r.sharedMaterial.color+" propertyBlock="+r.HasPropertyBlock());
        var deck=b.GetComponentInChildren<BoxCollider>();
        for(int side=-1;side<=1;side+=2)log.AppendLine("Deck end="+deck.transform.TransformPoint(deck.center+new Vector3(0,deck.size.y/2,side*deck.size.z/2)).ToString("F4"));
        for(float z=262;z<=320;z+=2)log.AppendLine("Centre bed/path x151 z"+z+" y="+Bed(151,z));
        var river=GameObject.Find("RiverSurface").GetComponent<MeshFilter>();
        var v=river.sharedMesh.vertices;var tri=river.sharedMesh.triangles;
        for(float z=276;z<=306;z+=3){float y=float.NaN;for(int i=0;i<tri.Length;i+=3){var a=river.transform.TransformPoint(v[tri[i]]);var c=river.transform.TransformPoint(v[tri[i+1]]);var d=river.transform.TransformPoint(v[tri[i+2]]);float den=(c.z-d.z)*(a.x-d.x)+(d.x-c.x)*(a.z-d.z);if(Mathf.Abs(den)<.00001f)continue;float u=((c.z-d.z)*(151-d.x)+(d.x-c.x)*(z-d.z))/den;float w=((d.z-a.z)*(151-d.x)+(a.x-d.x)*(z-d.z))/den; if(u>=0&&w>=0&&u+w<=1){y=u*a.y+w*c.y+(1-u-w)*d.y;break;}}log.AppendLine("Water x151 z"+z+" y="+y);}
        File.WriteAllText(Reports+"N2_measurements.txt",log.ToString());Debug.Log(log.ToString());
    }
    public static void Capture(string state)
    {
        var go=new GameObject("N2_TemporaryCamera");var cam=go.AddComponent<Camera>();if(Camera.main)cam.CopyFrom(Camera.main);
        cam.enabled=false;cam.useOcclusionCulling=false;cam.depthTextureMode=DepthTextureMode.Depth;cam.nearClipPlane=.1f;cam.farClipPlane=1000;cam.fieldOfView=65;
        cam.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
        var rt=new RenderTexture(1280,850,24);var tex=new Texture2D(1280,850,TextureFormat.RGB24,false);var previous=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;
        try{ShaderUtil.allowAsyncCompilation=false;cam.targetTexture=rt;
            Vector3[] pos={new Vector3(151,61.7f,260),new Vector3(151,61.6f,322),new Vector3(131,57.8f,289),new Vector3(178,88,254),new Vector3(127,88,328),new Vector3(151,110,291)};
            Vector3[] aim={new Vector3(151,60,291),new Vector3(151,60,291),new Vector3(151,57.7f,291),new Vector3(151,58,291),new Vector3(151,58,291),new Vector3(151,59,291)};
            string[] names={"south_eye","north_eye","water","south_aerial","north_aerial","above"};
            for(int i=0;i<pos.Length;i++){cam.transform.position=pos[i];cam.transform.LookAt(aim[i],i==5?Vector3.forward:Vector3.up);cam.Render();cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,850),0,0);tex.Apply();File.WriteAllBytes(Reports+"N2_"+state+"_"+names[i]+".png",tex.EncodeToPNG());}
        }finally{ShaderUtil.allowAsyncCompilation=async;RenderTexture.active=previous;cam.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(go);}
    }
}
#endif
