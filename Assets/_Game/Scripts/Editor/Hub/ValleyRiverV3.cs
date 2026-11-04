using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// The original ribbon ended six metres above the carved bed. Keep its route and waterfall,
// lower the downstream reach into the channel, and extend to the actual bank intersection.
// Called by ValleyRiverFix / ValleyKeep after every build. Sources and V2 stay immutable.
public static class ValleyRiverV3
{
    const string Dir = "Assets/_Game/Art/Hub/Valley/";
    const float Level = 54.6f;
    static Transform Child(Transform parent,string name,bool active=true)
    {
        var t=parent.Find(name);
        if(!t) {t=new GameObject(name).transform;t.SetParent(parent,false);t.gameObject.SetActive(active);}
        return t;
    }
    static Mesh Save(Mesh m,string path)
    {
        var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(old) {EditorUtility.CopySerialized(m,old);Object.DestroyImmediate(m);EditorUtility.SetDirty(old);return old;}
        AssetDatabase.CreateAsset(m,path);return m;
    }
    static float Ground(MeshCollider g,float x,float z) => g.Raycast(new Ray(new Vector3(x,400,z),Vector3.down),out var h,700)?h.point.y:float.NaN;
    static float Height(float x,float old) => Mathf.Lerp(old,Mathf.Min(old,Level),Mathf.SmoothStep(0,1,Mathf.InverseLerp(110,145,x)));

    public static string Apply()
    {
        if(EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play before applying the river repair.");
        var rs=GameObject.Find("HUB_KeepersCourt/Water/RiverSurface");var ws=GameObject.Find("WaterSpline");
        var source=AssetDatabase.LoadAssetAtPath<Mesh>(Dir+"Hub_RiverSurface_V2.asset");
        if(!rs || !ws || !source) throw new System.InvalidOperationException("River objects and V2 source required.");
        var ground=GameObject.Find("ground").GetComponent<MeshCollider>();Physics.SyncTransforms();
        var root=(GameObject.Find("RIVER_Astra")??new GameObject("RIVER_Astra")).transform;
        var undo=Child(root,"_Undo",false);var archive=Child(root,"_Archive_PackageA",false);
        // Always derive from V2: no cumulative lowering or expansion on repeated Apply.
        var mesh=Object.Instantiate(source);mesh.name="Hub_RiverSurface_V3";
        var verts=new List<Vector3>(mesh.vertices);var uv=new List<Vector2>(mesh.uv);var tris=new List<int>(mesh.triangles);
        var corners=new Dictionary<Vector2Int,int>();var cells=new Dictionary<Vector2Int,float>();
        for(int i=0;i<verts.Count;i++)
        {
            var p=rs.transform.TransformPoint(verts[i]);if(p.y>=70)continue;
            p.y=Height(p.x,p.y);verts[i]=rs.transform.InverseTransformPoint(p);
            corners[new Vector2Int(Mathf.RoundToInt(p.x),Mathf.RoundToInt(p.z))]=i;
        }
        for(int i=0;i<tris.Count;i+=3)
        {
            var a=rs.transform.TransformPoint(verts[tris[i]]);var b=rs.transform.TransformPoint(verts[tris[i+1]]);var c=rs.transform.TransformPoint(verts[tris[i+2]]);
            if(Mathf.Max(a.y,b.y,c.y)>=70)continue;
            cells[new Vector2Int(Mathf.RoundToInt(Mathf.Min(a.x,b.x,c.x)),Mathf.RoundToInt(Mathf.Min(a.z,b.z,c.z)))]=(a.y+b.y+c.y)/3;
        }
        // Traverse the low shelf instead of stopping at it (the old apron only accepted HIGH ground).
        var added=new List<Vector2Int>();var directions=new[]{Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down};
        for(int round=0;round<24;round++)
        {
            var next=new Dictionary<Vector2Int,float>();
            foreach(var cell in cells)foreach(var d in directions)
            {
                var p=cell.Key+d;if(p.x<125||p.x>215||p.y<245||p.y>334||cells.ContainsKey(p)||next.ContainsKey(p))continue;
                float gy=Ground(ground,p.x+.5f,p.y+.5f);if(float.IsNaN(gy)||gy>cell.Value+.8f)continue;
                next[p]=cell.Value;
            }
            if(next.Count==0)break;
            foreach(var pair in next){cells[pair.Key]=pair.Value;added.Add(pair.Key);}
        }
        int Corner(Vector2Int p)
        {
            if(corners.TryGetValue(p,out int id))return id;
            float sum=0;int count=0;
            for(int z=-1;z<=0;z++)for(int x=-1;x<=0;x++)if(cells.TryGetValue(p+new Vector2Int(x,z),out float y)){sum+=y;count++;}
            id=verts.Count;corners[p]=id;verts.Add(rs.transform.InverseTransformPoint(new Vector3(p.x,sum/count,p.y)));uv.Add(new Vector2(p.x*.1f,p.y*.1f));return id;
        }
        foreach(var p in added){int a=Corner(p),b=Corner(p+Vector2Int.right),c=Corner(p+Vector2Int.one),d=Corner(p+Vector2Int.up);tris.AddRange(new[]{a,d,c,a,c,b});}
        mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        rs.GetComponent<MeshFilter>().sharedMesh=Save(mesh,Dir+"Hub_RiverSurface_V3.asset");EditorUtility.SetDirty(rs.GetComponent<MeshFilter>());
        rs.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;

        // Keep original spline data and all waterfall geometry. Only its raised downstream
        // render faces are removed; leaving these would draw a second surface over V3.
        var original=AssetDatabase.LoadAssetAtPath<Mesh>(Dir+"WaterSpline_Source_V2.asset");
        if(!original){original=Object.Instantiate(ws.GetComponent<MeshFilter>().sharedMesh);original.name="WaterSpline_Source_V2";AssetDatabase.CreateAsset(original,Dir+"WaterSpline_Source_V2.asset");}
        var wm=Object.Instantiate(original);wm.name="WaterSpline_V3";var wv=wm.vertices;int removed=0;
        for(int sub=0;sub<wm.subMeshCount;sub++)
        {
            var indices=original.GetTriangles(sub);var keep=new List<int>();
            for(int i=0;i<indices.Length;i+=3)
            {
                var a=ws.transform.TransformPoint(wv[indices[i]]);var b=ws.transform.TransformPoint(wv[indices[i+1]]);var c=ws.transform.TransformPoint(wv[indices[i+2]]);
                if(Mathf.Max(a.x,b.x,c.x)>110&&Mathf.Max(a.y,b.y,c.y)<70){removed++;continue;}
                keep.Add(indices[i]);keep.Add(indices[i+1]);keep.Add(indices[i+2]);
            }
            wm.SetTriangles(keep,sub);
        }
        wm.RecalculateBounds();ws.GetComponent<MeshFilter>().sharedMesh=Save(wm,Dir+"WaterSpline_V3.asset");EditorUtility.SetDirty(ws.GetComponent<MeshFilter>());
        ws.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
        FixBankPaint();
        int grass=ClearGrass(undo);string dock=FixDock(root,archive,ground);int plants=ClearPlants(archive,rs.GetComponent<MeshFilter>(),ground);
        ConfigureOutlines();
        AssetDatabase.SaveAssets();string mask=ValleyBuilder.BuildWaterMask();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(rs.scene);
        return "V3: "+added.Count+" bank cells added, "+removed+" raised spline faces removed; "+grass+" grass points removed; "+plants+" submerged plants archived; "+dock+"; "+mask;
    }
    static void ConfigureOutlines()
    {
        // Transparent water exposes riverbed depth to the outline pass. The original pass
        // outlined an entire grazing plane. V3 rejects planar depth slopes, retaining silhouettes.
        // Keep the original shader asset; the serialized override is reversible and included in builds.
        var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Game/Art/Shaders/ScreenSpaceOutline_V3.shader");
        if(!shader)throw new System.InvalidOperationException("V3 outline shader missing.");
        var pipeline=GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        if(!pipeline)return;
        var field=pipeline.GetType().GetField("m_RendererDataList",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        var renderers=field.GetValue(pipeline) as UnityEngine.Rendering.Universal.ScriptableRendererData[];
        foreach(var renderer in renderers) if(renderer) foreach(var feature in renderer.rendererFeatures)
            if(feature is ScreenSpaceOutlineFeature outline && outline.shaderOverride!=shader)
            {outline.shaderOverride=shader;outline.Create();EditorUtility.SetDirty(outline);EditorUtility.SetDirty(renderer);}
    }
    static int ClearGrass(Transform undo)
    {
        var live=GameObject.Find("Grass System - Holder").GetComponent<GrassComputeScript>();
        if(!undo.Find("Grass_before_PackageA"))
        {
            var go=new GameObject("Grass_before_PackageA");go.SetActive(false);go.transform.SetParent(undo,false);
            var backup=go.AddComponent<GrassComputeScript>();EditorUtility.CopySerialized(live,backup);backup.enabled=false;EditorUtility.SetDirty(backup);
        }
        var keep=new List<GrassData>();int removed=0;
        foreach(var p in live.SetGrassPaintedDataList)
            if(p.position.x>=155&&p.position.x<=183&&p.position.z>=298&&p.position.z<=326)removed++;else keep.Add(p);
        if(removed>0){Undo.RecordObject(live,"Clear riverbank grass");live.SetGrassPaintedDataList=keep;live.Reset();EditorUtility.SetDirty(live);}
        return removed;
    }
    static void Archive(Transform t,Transform archive){t.SetParent(archive,true);t.gameObject.SetActive(false);}
    static string FixDock(Transform root,Transform archive,MeshCollider ground)
    {
        var landmarks=GameObject.Find("VALLEY_Reclaimed/Landmarks");if(!landmarks)return "landmarks missing";
        var old=landmarks.transform.Find("Dock");var jetty=root.Find("Jetty_V3");
        if(!jetty&&old){jetty=Object.Instantiate(old.gameObject,root).transform;jetty.name="Jetty_V3";}
        if(!jetty)return "dock missing";
        jetty.position=new Vector3(169,55.175f,307.6f);jetty.localScale=new Vector3(2.4f,.25f,12.4f);
        var list=new List<Transform>();
        foreach(Transform t in landmarks.transform)
            if(t.name=="Dock"||t.name=="DockPost"||(t.name.StartsWith("Tread_Dock_")&&t.GetComponent<Renderer>().bounds.max.y<=55.3f)
                ||(t.name.StartsWith("DockStairPost_")&&t.position.z<313.5f))list.Add(t);
        foreach(var t in list)Archive(t,archive);
        var timber=jetty.GetComponent<Renderer>().sharedMaterial;
        for(int i=0;i<4;i++)
        {
            string name="JettyPile_V3_"+i;var p=root.Find(name);
            if(!p){var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(root,false);p=go.transform;}
            float x=169+(i%2==0?-1.05f:1.05f),z=i<2?302:312.8f;float bottom=Ground(ground,x,z)-.3f,top=55.3f;
            p.position=new Vector3(x,(bottom+top)*.5f,z);p.localScale=new Vector3(.22f,top-bottom,.22f);p.GetComponent<Renderer>().sharedMaterial=timber;
        }
        return "jetty connected to upper stair; "+list.Count+" old pieces archived";
    }
    static void FixBankPaint()
    {
        var go=GameObject.Find("VALLEY_Reclaimed/GroundPaint");if(!go)return;
        var source=AssetDatabase.LoadAssetAtPath<Mesh>(Dir+"GroundPaint.asset");if(!source)return;
        var m=Object.Instantiate(source);m.name="GroundPaint_River_V3";
        var v=m.vertices;var colors=m.colors;
        // The coarse painted grid made rectangular dark patches on the newly wetted shelf.
        // Fade that overlay locally; the unmodified terrain supplies the continuous bank.
        for(int i=0;i<v.Length;i++)
        {
            var p=go.transform.TransformPoint(v[i]);
            float d=Mathf.Max(Mathf.Max(145-p.x,p.x-192),Mathf.Max(295-p.z,p.z-325));
            colors[i].a*=Mathf.SmoothStep(0,1,Mathf.Clamp01(d/5));
        }
        m.colors=colors;go.GetComponent<MeshFilter>().sharedMesh=Save(m,Dir+"GroundPaint_River_V3.asset");EditorUtility.SetDirty(go.GetComponent<MeshFilter>());
    }
    static int ClearPlants(Transform archive,MeshFilter river,MeshCollider ground)
    {
        var surface=new RiverSurfaceSampler(river);
        var candidates=new List<Transform>();
        foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if(!t.parent||t.position.y>=70)continue;
            bool plant=t.parent.name.StartsWith("Veg_")||t.parent.name=="Understory"||t.name.EndsWith("_Assembly")&&(t.name.Contains("Fern")||t.name.Contains("Plant"));
            if(!plant)continue;
            // A shrub's pivot can be dry while half its footprint is beneath the water.
            // Trees use their trunk only; understory also samples a modest half-metre footprint.
            var offsets=t.parent.name=="Understory" ? new[]{Vector2.zero,Vector2.left*.5f,Vector2.right*.5f,Vector2.up*.5f,Vector2.down*.5f} : new[]{Vector2.zero};
            foreach(var offset in offsets)
            {
                float x=t.position.x+offset.x,z=t.position.z+offset.y,water=surface.At(x,z);
                if(!float.IsNaN(water)&&Ground(ground,x,z)<water-.05f&&t.position.y<water-.05f){candidates.Add(t);break;}
            }
        }
        foreach(var t in candidates)Archive(t,archive);return candidates.Count;
    }
}
