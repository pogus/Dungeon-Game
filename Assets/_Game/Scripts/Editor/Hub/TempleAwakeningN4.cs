#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering.Universal;

public static class TempleAwakeningN4
{
    const string Folder="Assets/_Game/Art/Hub/N4";
    const string Reports="Docs/Hub/Overnight/reports";
    static TempleAwakening Current => GameObject.Find("N4_TempleAwakening").GetComponent<TempleAwakening>();
    static Material Stone => GameObject.Find("TEMPLE_Expedition/Sanctuary_Stone").GetComponent<Renderer>().sharedMaterial;
    static Transform Group(string name,Transform parent) { var g=new GameObject(name); g.transform.SetParent(parent,false); return g.transform; }
    static Transform Box(string name,Transform parent,Vector3 p,Vector3 s,Material mat)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube); g.name=name; g.transform.SetParent(parent,false);
        UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.localPosition=p; g.transform.localScale=s; g.GetComponent<Renderer>().sharedMaterial=mat; return g.transform;
    }
    static Material Rune()
    {
        var m=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Rune.mat"); if(m) return m;
        m=new Material(Shader.Find("Reliquary/N1 Rune Inlay")); m.SetColor("_EmissionColor",new Color(.12f,1.5f,1.2f)); AssetDatabase.CreateAsset(m,Folder+"/Rune.mat"); return m;
    }
    [MenuItem("Tools/Reliquary/N4/1 Build dormant doorway")]
    public static void BuildDoor()
    {
        if(GameObject.Find("N4_TempleAwakening")) throw new InvalidOperationException("N4 exists; do not rebuild over it.");
        Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
        var source=GameObject.Find("HUB_KeepersCourt/Layout/Portal/ExpeditionPortal").transform;
        var root=new GameObject("N4_TempleAwakening"); Undo.RegisterCreatedObjectUndo(root,"N4 experiment");
        root.transform.SetPositionAndRotation(source.position,source.rotation);
        var a=root.AddComponent<TempleAwakening>(); a.altar=GameObject.Find("N1_OrbAltar").GetComponent<OrbAltar>();
        a.enabled=false; a.visuals=Group("Preview_and_runtime_only",root.transform);
        var original=new List<Renderer>();
        foreach(var r in source.GetComponentsInChildren<Renderer>()) if(r.name=="PortalDisc" || r.name.StartsWith("Ring") || r.name.StartsWith("Gem")) original.Add(r);
        a.originals=original.ToArray(); a.originalLights=source.GetComponentsInChildren<Light>();
        a.door=Group("Small_open_door",a.visuals); a.door.localPosition=new Vector3(0,.24f,-1.5f);
        Box("Left_jamb",a.door,new Vector3(-.9f,1.3f,0),new Vector3(.35f,2.6f,.5f),Stone);
        Box("Right_jamb",a.door,new Vector3(.9f,1.3f,0),new Vector3(.35f,2.6f,.5f),Stone);
        Box("Carved_lintel",a.door,new Vector3(0,2.65f,0),new Vector3(2.3f,.4f,.65f),Stone);
        var dark=new Material(Shader.Find("Universal Render Pipeline/Unlit")); dark.SetColor("_BaseColor",new Color(.018f,.025f,.025f)); AssetDatabase.CreateAsset(dark,Folder+"/DoorInterior.mat");
        Box("Dark_recess",a.door,new Vector3(0,1.2f,.16f),new Vector3(1.45f,2.4f,.04f),dark);
        var hinge=Group("Open_leaf_hinge",a.door); hinge.localPosition=new Vector3(-.72f,0,-.15f); hinge.localRotation=Quaternion.Euler(0,-105,0);
        Box("Stone_leaf",hinge,new Vector3(.7f,1.2f,0),new Vector3(1.4f,2.4f,.12f),Stone);
        a.enabled=true; a.PreviewReset(); EditorUtility.SetDirty(a);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
    }
    [MenuItem("Tools/Reliquary/N4/2 Build rune bands")]
    public static void BuildRunes()
    {
        var a=Current; a.PreviewReset(); if(a.runes.Length>0)throw new InvalidOperationException("Runes already built");
        var parent=Group("Temple_rune_bands",a.visuals); var list=new List<Renderer>(); var temple=GameObject.Find("TEMPLE_Expedition").transform;
        // Copy the existing fitted glyph mesh, never change its source renderer or material.
        var src=temple.Find("Ancient_Glyph_Inlays").GetComponent<MeshFilter>();
        var g=new GameObject("Base_glyphs"); g.transform.SetParent(parent,false); g.transform.SetPositionAndRotation(src.transform.position+Vector3.up*.035f,src.transform.rotation);
        g.AddComponent<MeshFilter>().sharedMesh=src.sharedMesh; var r=g.AddComponent<MeshRenderer>(); r.sharedMaterial=Rune(); list.Add(r);
        // Sample actual terrace cornice vertices to fit strips to the stepped silhouette.
        var mf=temple.Find("Terrace_Cornices").GetComponent<MeshFilter>(); var verts=mf.sharedMesh.vertices;
        foreach(float y in new[]{74f,80f,86f,92f})
        {
            float xmin=1000,xmax=-1000,zmin=1000,zmax=-1000;
            foreach(var v in verts) if(Mathf.Abs(v.y-y)<2) { xmin=Mathf.Min(xmin,v.x); xmax=Mathf.Max(xmax,v.x); zmin=Mathf.Min(zmin,v.z); zmax=Mathf.Max(zmax,v.z); }
            if(xmin>xmax)continue;
            for(int side=0;side<4;side++) for(int k=0;k<16;k++)
            {
                float f=(k+.5f)/16; Vector3 p=side<2?new Vector3(Mathf.Lerp(xmin,xmax,f),y,side==0?zmin-.04f:zmax+.04f):new Vector3(side==2?xmin-.04f:xmax+.04f,y,Mathf.Lerp(zmin,zmax,f));
                var b=Box("Cornice_glyph_"+y+"_"+side+"_"+k,parent,Vector3.zero,new Vector3(.65f,.12f,.07f),Rune());
                b.SetPositionAndRotation(temple.TransformPoint(p),temple.rotation*Quaternion.Euler(0,side<2?0:90,k%2==0?35:-35)); list.Add(b.GetComponent<Renderer>());
            }
        }
        a.runes=list.ToArray(); EditorUtility.SetDirty(a);
    }
    [MenuItem("Tools/Reliquary/N4/3 Build rising pillars")]
    public static void BuildPillars()
    {
        var a=Current; a.PreviewReset(); if(a.pillars.Length>0)throw new InvalidOperationException("Pillars already built");
        var list=new List<Transform>();
        foreach(float x in new[]{-9f,9f}) foreach(float z in new[]{-3f,-6f})
        {
            var world=a.transform.TransformPoint(new Vector3(x,0,z));
            if(!Physics.Raycast(world+Vector3.up*40,Vector3.down,out var hit,100))throw new InvalidOperationException("No pillar support");
            var p=Group("Rising_obelisk_"+list.Count,a.visuals); p.position=hit.point-Vector3.up*.15f;
            Box("Foot",p,new Vector3(0,.2f,0),new Vector3(1.3f,.4f,1.3f),Stone);
            Box("Shaft",p,new Vector3(0,2.4f,0),new Vector3(.8f,4.4f,.8f),Stone);
            var crown=Box("Crown",p,new Vector3(0,4.85f,0),new Vector3(.75f,.75f,.75f),Stone); crown.localRotation=Quaternion.Euler(0,0,45);
            list.Add(p); Debug.Log("N4 pillar support "+hit.point+" "+hit.collider.name);
        }
        a.pillars=list.ToArray(); EditorUtility.SetDirty(a);
    }
    [MenuItem("Tools/Reliquary/N4/4 Build floating relics")]
    public static void BuildFloating()
    {
        var a=Current; a.PreviewReset(); if(a.floating.Length>0)throw new InvalidOperationException("Relics already built");
        var list=new List<Transform>();
        for(int i=0;i<12;i++) {
            float angle=i*Mathf.PI/6; var p=new Vector3(Mathf.Cos(angle)*9,37+ i%3*.4f,24+Mathf.Sin(angle)*8);
            var t=Box(i%3==0?"Crystal":"Floating_tablet",a.visuals,p,i%3==0?new Vector3(.5f,1.1f,.5f):new Vector3(1.2f,.45f,.85f),i%3==0?Rune():Stone);
            t.localRotation=Quaternion.Euler(15,i*37,25); list.Add(t);
        }
        a.floating=list.ToArray(); EditorUtility.SetDirty(a);
    }
    [MenuItem("Tools/Reliquary/N4/5 Build portal transformation")]
    public static void BuildPortal()
    {
        var a=Current; a.PreviewReset(); if(a.portal)throw new InvalidOperationException("Portal already built");
        a.portal=Group("Growing_portal_copy",a.visuals); a.portal.localPosition=new Vector3(0,7.7f,0);
        foreach(var source in a.originals) {
            var g=new GameObject(source.name); g.transform.SetParent(a.portal,false); g.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation); g.transform.localScale=source.transform.lossyScale;
            g.AddComponent<MeshFilter>().sharedMesh=source.GetComponent<MeshFilter>().sharedMesh; var r=g.AddComponent<MeshRenderer>(); r.sharedMaterials=source.sharedMaterials;
        }
        var light=Group("Portal_light_copy",a.visuals); light.position=a.originalLights[0].transform.position; a.portalLight=light.gameObject.AddComponent<Light>();
        a.portalLight.type=LightType.Point; a.portalLight.color=a.originalLights[0].color; a.portalLight.range=a.originalLights[0].range; a.portalLight.intensity=0; a.portalLight.shadows=LightShadows.None;
        EditorUtility.SetDirty(a);
    }
    public static void FinishEffects()
    {
        var a=Current; a.PreviewReset();
        var glyphs=new List<Renderer>(); var runes=new List<Renderer>(a.runes);
        var source=GameObject.Find("HUB_KeepersCourt/Layout/Portal/ExpeditionPortal");
        foreach(var r in source.GetComponentsInChildren<Renderer>()) if(r.name.StartsWith("RuneBand"))glyphs.Add(r);
        glyphs.Add(GameObject.Find("TEMPLE_Expedition/Ancient_Glyph_Inlays").GetComponent<Renderer>());
        a.dormantGlyphs=glyphs.ToArray();
        foreach(var r in glyphs) if(r.name.StartsWith("RuneBand")) {
            var g=new GameObject("Awakening_"+r.name); g.transform.SetParent(a.visuals,false); g.transform.SetPositionAndRotation(r.transform.position,r.transform.rotation); g.transform.localScale=r.transform.lossyScale;
            g.AddComponent<MeshFilter>().sharedMesh=r.GetComponent<MeshFilter>().sharedMesh; var copy=g.AddComponent<MeshRenderer>(); copy.sharedMaterial=Rune(); runes.Add(copy);
        }
        a.runes=runes.ToArray();
        a.originalConduit=GameObject.Find("N1_OrbAltar/Portal_Floor_Conduit").GetComponent<Renderer>();
        var mf=a.originalConduit.GetComponent<MeshFilter>(); var mesh=mf.sharedMesh; var vertices=mesh.vertices; var triangles=mesh.triangles;
        var chunks=new List<Renderer>(); var altar=a.altar.transform.position; altar.y=0; var end=a.transform.position; end.y=0; var axis=(end-altar).normalized; float length=Vector3.Distance(altar,end);
        for(int c=0;c<12;c++) {
            var v=new List<Vector3>(); var indices=new List<int>();
            for(int k=0;k<triangles.Length;k+=3) {
                var centre=mf.transform.TransformPoint((vertices[triangles[k]]+vertices[triangles[k+1]]+vertices[triangles[k+2]])/3); centre.y=0;
                int section=Mathf.Clamp(Mathf.FloorToInt(Vector3.Dot(centre-altar,axis)/length*12),0,11); if(section!=c)continue;
                for(int j=0;j<3;j++) { indices.Add(v.Count); v.Add(mf.transform.TransformPoint(vertices[triangles[k+j]])); }
            }
            if(v.Count==0)continue; var part=new UnityEngine.Mesh(); part.SetVertices(v); part.SetTriangles(indices,0); part.RecalculateNormals(); part.RecalculateBounds(); AssetDatabase.CreateAsset(part,Folder+"/Conduit_"+c+".asset");
            var g=new GameObject("Conduit_wave_"+c); g.transform.SetParent(a.visuals,false); g.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity); g.AddComponent<MeshFilter>().sharedMesh=part;
            var r=g.AddComponent<MeshRenderer>(); r.sharedMaterial=Rune(); chunks.Add(r);
        }
        a.conduit=chunks.ToArray();
        var tex=new Texture2D(32,32,TextureFormat.RGBA32,false); for(int y=0;y<32;y++)for(int x=0;x<32;x++) { float d=Vector2.Distance(new Vector2(x,y),new Vector2(15.5f,15.5f))/15.5f; tex.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-d),2))); } tex.Apply(); AssetDatabase.CreateAsset(tex,Folder+"/SoftMote.asset");
        var mat=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); mat.SetTexture("_BaseMap",tex); mat.SetFloat("_Surface",1); mat.SetFloat("_Blend",0); mat.SetFloat("_SrcBlend",5); mat.SetFloat("_DstBlend",10); mat.SetFloat("_ZWrite",0); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.renderQueue=3000; AssetDatabase.CreateAsset(mat,Folder+"/SoftMote.mat");
        var ps=Group("Soft_dust_and_magic_128_max",a.visuals).gameObject.AddComponent<ParticleSystem>(); ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear); var main=ps.main; main.playOnAwake=false; main.maxParticles=128; main.simulationSpace=ParticleSystemSimulationSpace.Local; main.startSpeed=0;
        var em=ps.emission; em.enabled=false; ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=mat; a.motes=ps;
        EditorUtility.SetDirty(a); AssetDatabase.SaveAssets();
    }
    public static void Capture(string name)
    {
        Directory.CreateDirectory(Reports); var a=Current;
        for(int view=0;view<2;view++) {
            var g=new GameObject("N4_capture"); var cam=g.AddComponent<Camera>(); var rt=new RenderTexture(1280,850,24); var old=RenderTexture.active; Texture2D tex=null;
            try {
                if(Camera.main)cam.CopyFrom(Camera.main);
                cam.useOcclusionCulling=false; cam.nearClipPlane=.15f; cam.farClipPlane=1500; cam.fieldOfView=65;
                var data=cam.GetUniversalAdditionalCameraData(); data.requiresDepthOption=CameraOverrideOption.On;
                cam.transform.position=view==0?new Vector3(130.977f,64.04f,347.202f):a.transform.TransformPoint(new Vector3(63,60,-70));
                cam.transform.LookAt(a.transform.TransformPoint(new Vector3(0,view==0?15:20,12)));
                cam.targetTexture=rt; ShaderUtil.allowAsyncCompilation=false; cam.Render(); cam.Render(); RenderTexture.active=rt;
                tex=new Texture2D(1280,850,TextureFormat.RGB24,false); tex.ReadPixels(new Rect(0,0,1280,850),0,0); tex.Apply();
                File.WriteAllBytes(Reports+"/N4_"+name+"_"+(view==0?"front":"aerial")+".png",tex.EncodeToPNG());
            } finally { RenderTexture.active=old; cam.targetTexture=null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); if(tex)UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(g); }
        }
    }
    public static void RefineFrameGlyphs()
    {
        var a=Current; a.PreviewReset(); var keep=new List<Renderer>();
        foreach(var r in a.runes) { if(r.name.StartsWith("Awakening_RuneBand")) UnityEngine.Object.DestroyImmediate(r.gameObject); else keep.Add(r); }
        var group=Group("Portal_frame_glyphs",a.visuals); var pieces=new List<CombineInstance>();
        for(int side=0;side<3;side++) for(int i=0;i<12;i++) for(int stroke=0;stroke<3;stroke++) {
            Vector3 p=side<2?new Vector3(side==0?-5.9f:5.9f,3.4f+i*.68f,-1.62f):new Vector3(-5.6f+i*1.02f,14.7f,-1.75f);
            p+=new Vector3((stroke-1)*.12f,stroke==1?.12f:0,0);
            var b=Box("Glyph_stroke",group,p,new Vector3(.065f,.3f,.035f),Rune()); b.localRotation=Quaternion.Euler(0,0,stroke==1?65:0);
            pieces.Add(new CombineInstance{mesh=b.GetComponent<MeshFilter>().sharedMesh,transform=b.localToWorldMatrix});
        }
        var mesh=new UnityEngine.Mesh(); mesh.CombineMeshes(pieces.ToArray()); AssetDatabase.CreateAsset(mesh,Folder+"/FrameGlyphs.asset");
        for(int i=group.childCount-1;i>=0;i--)UnityEngine.Object.DestroyImmediate(group.GetChild(i).gameObject);
        group.SetPositionAndRotation(Vector3.zero,Quaternion.identity); group.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh; var renderer=group.gameObject.AddComponent<MeshRenderer>(); renderer.sharedMaterial=Rune(); keep.Add(renderer);
        a.runes=keep.ToArray(); EditorUtility.SetDirty(a); AssetDatabase.SaveAssets();
    }
    public static void FinishDoorAndBatch()
    {
        var a=Current; a.PreviewReset(); var glow=new List<Renderer>();
        foreach(float x in new[]{-.7f,.7f}) glow.Add(Box("Door_glow_inlay",a.door,new Vector3(x,1.3f,-.27f),new Vector3(.045f,2.5f,.035f),Rune()).GetComponent<Renderer>());
        glow.Add(Box("Door_glow_lintel",a.door,new Vector3(0,2.5f,-.34f),new Vector3(1.5f,.045f,.035f),Rune()).GetComponent<Renderer>()); a.doorGlow=glow.ToArray();
        var keep=new List<Renderer>(); var groups=new Dictionary<int,List<Renderer>>();
        foreach(var r in a.runes) { if(!r.name.StartsWith("Cornice_glyph")) {keep.Add(r);continue;} int y=Mathf.RoundToInt(r.bounds.center.y); if(!groups.ContainsKey(y))groups[y]=new List<Renderer>(); groups[y].Add(r); }
        foreach(var pair in groups) {
            var combine=new List<CombineInstance>(); foreach(var r in pair.Value)combine.Add(new CombineInstance{mesh=r.GetComponent<MeshFilter>().sharedMesh,transform=r.localToWorldMatrix});
            var m=new UnityEngine.Mesh(); m.CombineMeshes(combine.ToArray()); AssetDatabase.CreateAsset(m,Folder+"/Cornice_"+pair.Key+".asset");
            var g=new GameObject("Cornice_band_"+pair.Key); g.transform.SetParent(a.visuals,false); g.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity); g.AddComponent<MeshFilter>().sharedMesh=m; var renderer=g.AddComponent<MeshRenderer>(); renderer.sharedMaterial=Rune(); keep.Add(renderer);
            foreach(var r in pair.Value)UnityEngine.Object.DestroyImmediate(r.gameObject);
        }
        a.runes=keep.ToArray(); EditorUtility.SetDirty(a); AssetDatabase.SaveAssets();
    }
    public static void VerifyAndCapture()
    {
        var a=Current; a.PreviewReset(); var text=new System.Text.StringBuilder(); int passed=0;
        Action<bool,string> check=(ok,label)=>{text.AppendLine((ok?"PASS ":"FAIL ")+label); if(!ok)throw new Exception(label); passed++;};
        var renderers=UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include); var flags=new bool[renderers.Length];
        for(int i=0;i<renderers.Length;i++)flags[i]=renderers[i].forceRenderingOff;
        var colliders=UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Include); var states=new bool[colliders.Length]; for(int i=0;i<colliders.Length;i++)states[i]=colliders[i].enabled;
        try {
            check(!a.altar.AllFilled,"altar initially empty/incomplete");
            a.PreviewDormant(); foreach(var r in a.originals)check(r.forceRenderingOff,"dormant hides "+r.name);
            check(a.GetComponentsInChildren<Collider>(true).Length==0,"N4 adds zero colliders");
            a.altar.FillAll(); check(a.Awakened,"OnAllFilled sets awakened"); a.Sample(7); var mid=a.pillars[0].localPosition;
            a.altar.SetFilled(1,false); check(!a.Awakened,"removal reverses target immediately"); check(a.TimePosition==7,"interrupt preserves current time");
            a.Sample(14); foreach(var r in a.originals)check(!r.forceRenderingOff,"complete restores "+r.name);
            a.Sample(7); check(Vector3.Distance(mid,a.pillars[0].localPosition)<.00001f,"absolute timeline reversible at midpoint");
            a.Sample(0); check(a.portal.localScale.x<=.051f,"portal dormant scale");
            a.enabled=false; for(int i=0;i<renderers.Length;i++)check(renderers[i].forceRenderingOff==flags[i],"disable restores "+renderers[i].name);
            a.enabled=true; a.PreviewDormant(); a.PreviewReset(); check(!a.visuals.gameObject.activeSelf,"reset hides experiment visuals");
            for(int i=0;i<colliders.Length;i++)if(colliders[i].enabled!=states[i])throw new Exception("Collider changed "+colliders[i].name);
            check(true,"all existing collider enabled states unchanged");
            a.altar.FillAll();
            var progress=typeof(OrbAltar).GetField("progress",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            var apply=typeof(OrbAltar).GetMethod("ApplyGlow",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            for(int second=0;second<=14;second+=2) { progress.SetValue(a.altar,Mathf.Clamp01(second/a.altar.fadeSeconds)); apply.Invoke(a.altar,null); a.Sample(second); Capture("t"+second); }
            a.Sample(0); Capture("dormant"); a.Sample(14); Capture("end");
            text.AppendLine("Checks passed: "+passed+". 20 final PNGs. Editor sampling, not a Play-mode test.");
        } finally { a.PreviewReset(); a.altar.EmptyAll(); typeof(OrbAltar).GetField("progress",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(a.altar,0f); typeof(OrbAltar).GetMethod("ApplyGlow",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(a.altar,null); File.WriteAllText(Reports+"/N4_verification.txt",text.ToString()); }
        Debug.Log("N4 checks passed: "+passed);
    }
}
#endif
