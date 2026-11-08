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

    // ---- water2 (2026-11-08): the user hand-built a new waterfall (WaterSpline_new) whose river ribbon ends in a flat
    // plunge pool at y~60.7, closed by a diagonal end cap running (-39.3,364.3) -> (-23.9,379.9). Everything of V3 upstream of
    // that cap (old waterfall strip + the 61->69 ramp) duplicates the new water, so it is cut here, in the generator, so a rebuild keeps it.
    // The remaining V3 is flattened under the pool level near the cap and fades out (vertex alpha) over the last few metres so the
    // two water materials cross-blend instead of meeting in a hard diagonal seam. Constants come from the user's mesh; if they move the
    // waterfall again, update CapA / CapB / PoolY.
    internal static readonly Vector2 CapA = new Vector2(-39.3f, 364.3f), CapB = new Vector2(-23.9f, 379.9f);
    internal const float PoolY = 60.7f, CutOverlap = 3f, FadeIn = 10f, CutMaxX = -15f;
    internal static float CapSide(Vector3 p)   // metres from the cap line, positive = upstream (towards the waterfall)
    {
        var d = CapB - CapA;
        return ((p.z - CapA.y) * d.x - (p.x - CapA.x) * d.y) / d.magnitude;
    }
    // Returns per-vertex colours (alpha = fade) after cutting tris / flattening / lowering hovering edge verts. Compacts unused verts.
    static List<Color> CutAndShore(Transform rs, MeshCollider ground, List<Vector3> verts, List<Vector2> uv, List<int> tris, out string log)
    {
        int n = verts.Count; var w = new Vector3[n];
        for (int i = 0; i < n; i++) w[i] = rs.TransformPoint(verts[i]);
        // 1) cut everything upstream of the cap
        var keep = new List<int>(); int cut = 0;
        for (int i = 0; i < tris.Count; i += 3)
        {
            var a = w[tris[i]]; var b = w[tris[i + 1]]; var c = w[tris[i + 2]];
            bool upstream = Mathf.Min(a.x, b.x, c.x) < CutMaxX && Mathf.Max(CapSide(a), CapSide(b), CapSide(c)) > CutOverlap;
            if (upstream) { cut++; continue; }
            keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
        }
        tris.Clear(); tris.AddRange(keep);
        // 2) flatten near the cap, fade alpha
        var col = new Color[n]; for (int i = 0; i < n; i++) col[i] = Color.white;
        for (int i = 0; i < n; i++)
        {
            if (w[i].x >= CutMaxX) continue;
            float s = CapSide(w[i]);
            if (s > -12f && w[i].y > PoolY - .15f) w[i].y = PoolY - .15f;
            if (s > -FadeIn + CutOverlap) col[i].a = Mathf.SmoothStep(0, 1, Mathf.Clamp01((CutOverlap - s) / FadeIn));
        }
        // 3) hovering shore verts: boundary-edge verts whose water sits above the bank get lowered 0.3-0.5 m into it so the depth foam finds ground
        var edgeCount = new Dictionary<long, int>();
        void Edge(int p, int q) { long k = p < q ? ((long)p << 32) | (uint)q : ((long)q << 32) | (uint)p; edgeCount.TryGetValue(k, out int c); edgeCount[k] = c + 1; }
        for (int i = 0; i < tris.Count; i += 3) { Edge(tris[i], tris[i + 1]); Edge(tris[i + 1], tris[i + 2]); Edge(tris[i + 2], tris[i]); }
        var edgeVerts = new HashSet<int>();
        foreach (var kv in edgeCount) if (kv.Value == 1) { edgeVerts.Add((int)(kv.Key >> 32)); edgeVerts.Add((int)(kv.Key & 0xffffffff)); }
        int lowered = 0;
        foreach (int i in edgeVerts)
        {
            if (w[i].y >= 70 || (w[i].x < CutMaxX && CapSide(w[i]) > -10f)) continue;
            float g = Ground(ground, w[i].x, w[i].z);
            if (float.IsNaN(g)) continue;
            float h = w[i].y - g;
            if (h > .05f) { w[i].y -= Mathf.Clamp(h + .1f, .3f, .5f); lowered++; }
        }
        // 3b) shore proximity (colour.g): 1 within ~1 m of the mesh edge, 0 beyond ~3.5 m. The foam shader weakens foam away from the shore
        // so a wide shallow reach (under the bridges) can never go solid white. Skips the cut edge at the waterfall pool.
        var shore = new List<Vector2>();
        foreach (int i in edgeVerts) if (w[i].y < 70 && !(w[i].x < CutMaxX && CapSide(w[i]) > -10f)) shore.Add(new Vector2(w[i].x, w[i].z));
        float Prox(Vector3 p) { float m = float.MaxValue; var q = new Vector2(p.x, p.z); foreach (var s in shore) { float d = (s - q).sqrMagnitude; if (d < m) m = d; } return 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1f, 3.5f, Mathf.Sqrt(m))); }
        // 4) compact
        var map = new int[n]; for (int i = 0; i < n; i++) map[i] = -1;
        var nv = new List<Vector3>(); var nu = new List<Vector2>(); var nc = new List<Color>();
        for (int i = 0; i < tris.Count; i++)
        {
            int o = tris[i]; if (map[o] < 0) { map[o] = nv.Count; nv.Add(rs.InverseTransformPoint(w[o])); nu.Add(uv[o]); var cc = col[o]; cc.g = w[o].y >= 70 ? 1f : Prox(w[o]); nc.Add(cc); }
            tris[i] = map[o];
        }
        verts.Clear(); verts.AddRange(nv); uv.Clear(); uv.AddRange(nu);
        log = cut + " old-waterfall/ramp tris cut, " + edgeVerts.Count + " edge verts (" + lowered + " hovering lowered)";
        return nc;
    }

    // water2: river-surface mesh only (no grass / jetty / plants / outline / spline steps). Same result for the surface as Apply().
    const int ShoreRounds = 8;
    public static bool NoShoreGrow;   // review only: skip the water3 shoreline growth (for before-screenshots)
    static bool SurfaceOnly;
    public static bool DryRun;   // B1 review: build the B1 mesh in memory (ValleyRiverB1.LastMesh) and write nothing (scene, mesh assets untouched)
    public static bool UseB1 = true;   // B1 (2026-11-08): contour-cut river mesh from ValleyRiverB1; false = old V3 surface (review only)
    public static bool Legacy;   // review only: rebuild without the water2 cut / shore changes (for before-screenshots)
    public static string ApplySurfaceOnly(){SurfaceOnly=true;try{return Apply();}finally{SurfaceOnly=false;}}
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
        // water3: the 1 m cell mask left the water ending in a straight-edged staircase wherever the bank is a shallow shelf
        // BELOW the water level (ground outside the last cell is lower than the water, so the shelf shows as dry land with no
        // foam). Keep growing the water over such cells until the terrain rises above it, then add one buried cell as a
        // terminator. The visible shoreline is then the real water/terrain intersection (sub-metre, follows the terrain),
        // not the cell grid. Bounded so a flat lowland cannot be flooded.
        int shoreAdded=0;
        {
            float Lo(int x,int z){float m=float.MaxValue;for(int dz=0;dz<=2;dz++)for(int dx=0;dx<=2;dx++){float g=Ground(ground,x+dx*.5f,z+dz*.5f);if(!float.IsNaN(g))m=Mathf.Min(m,g);}return m;}
            var open=new List<Vector2Int>(cells.Keys);
            for(int round=0;round<(NoShoreGrow?0:ShoreRounds)&&open.Count>0;round++)
            {
                var next=new Dictionary<Vector2Int,float>();var nextOpen=new List<Vector2Int>();
                foreach(var cell in open)foreach(var d in directions)
                {
                    var p=cell+d;if(cells.ContainsKey(p)||next.ContainsKey(p))continue;
                    float val=cells[cell];float lo=Lo(p.x,p.y);if(lo==float.MaxValue)continue;
                    if(lo<=val+.05f){next[p]=val;nextOpen.Add(p);}
                    else{float hi=Ground(ground,p.x+.5f,p.y+.5f);if(!float.IsNaN(hi)&&hi<=val+.8f)next[p]=val;}
                }
                foreach(var pair in next){cells[pair.Key]=pair.Value;added.Add(pair.Key);shoreAdded++;}
                open=nextOpen;
            }
        }
        int Corner(Vector2Int p)
        {
            if(corners.TryGetValue(p,out int id))return id;
            float sum=0;int count=0;
            for(int z=-1;z<=0;z++)for(int x=-1;x<=0;x++)if(cells.TryGetValue(p+new Vector2Int(x,z),out float y)){sum+=y;count++;}
            id=verts.Count;corners[p]=id;verts.Add(rs.transform.InverseTransformPoint(new Vector3(p.x,sum/count,p.y)));uv.Add(new Vector2(p.x*.1f,p.y*.1f));return id;
        }
        foreach(var p in added){int a=Corner(p),b=Corner(p+Vector2Int.right),c=Corner(p+Vector2Int.one),d=Corner(p+Vector2Int.up);tris.AddRange(new[]{a,d,c,a,c,b});}
        string cutLog="legacy (cut disabled)";var shoreColors=Legacy?null:CutAndShore(rs.transform,ground,verts,uv,tris,out cutLog);
        if(UseB1&&!Legacy)
        {
            // B1: the V3 result above is only an in-memory level source now; the Hub_RiverSurface_V3 asset stays untouched as the archive.
            var b1=ValleyRiverB1.Build(rs.transform,ground,verts,tris,out string b1Log);Object.DestroyImmediate(mesh);
            if(DryRun){ValleyRiverB1.LastMesh=b1;return "DRY RUN (nothing written) B1 "+b1Log;}
            var mfB1=rs.GetComponent<MeshFilter>();Undo.RecordObject(mfB1,"River B1");
            mfB1.sharedMesh=Save(b1,ValleyRiverB1.MeshPath);EditorUtility.SetDirty(mfB1);
            rs.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
            cutLog="B1 "+b1Log+"; paint: "+ValleyRiverB1.FadePaintUnderWater()+"; (V3 source: "+cutLog+")";
        }
        else
        {
        mesh.Clear();mesh.indexFormat=IndexFormat.UInt32;mesh.SetVertices(verts);mesh.SetUVs(0,uv);if(shoreColors!=null)mesh.SetColors(shoreColors);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        rs.GetComponent<MeshFilter>().sharedMesh=Save(mesh,Dir+"Hub_RiverSurface_V3.asset");EditorUtility.SetDirty(rs.GetComponent<MeshFilter>());
        rs.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
        }
        if(SurfaceOnly){AssetDatabase.SaveAssets();UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(rs.scene);return "surface only: "+cutLog+"; shore cells grown "+shoreAdded;}

        // Keep original spline data and all waterfall geometry. Only its raised downstream
        // render faces are removed; leaving these would draw a second surface over V3.
        int removed=0;
        // water2: the user emptied the old WaterSpline mesh (replaced by WaterSpline_new). Do not resurrect it on a rebuild.
        if(ws.GetComponent<MeshFilter>().sharedMesh){
        var original=AssetDatabase.LoadAssetAtPath<Mesh>(Dir+"WaterSpline_Source_V2.asset");
        if(!original){original=Object.Instantiate(ws.GetComponent<MeshFilter>().sharedMesh);original.name="WaterSpline_Source_V2";AssetDatabase.CreateAsset(original,Dir+"WaterSpline_Source_V2.asset");}
        var wm=Object.Instantiate(original);wm.name="WaterSpline_V3";var wv=wm.vertices;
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
        }
        FixBankPaint();
        // B1: FixBankPaint derives from the pre-PackageF GroundPaint.asset; re-derive from the PackageF colours with the under-water fade.
        if(UseB1&&!Legacy)ValleyRiverB1.FadePaintUnderWater();
        int grass=ClearGrass(undo);string dock=FixDock(root,archive,ground);int plants=ClearPlants(archive,rs.GetComponent<MeshFilter>(),ground);
        ConfigureOutlines();
        AssetDatabase.SaveAssets();string mask=ValleyBuilder.BuildWaterMask();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(rs.scene);
        return "V3: "+cutLog+"; shore cells grown "+shoreAdded+"; "+added.Count+" bank cells added, "+removed+" raised spline faces removed; "+grass+" grass points removed; "+plants+" submerged plants archived; "+dock+"; "+mask;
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
