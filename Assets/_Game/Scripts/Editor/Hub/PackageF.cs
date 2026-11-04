using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Explicit, editor-only repair operations. Never runs on load or in Play.
// Originals remain in the pre-F scene, archive, or immutable mesh assets.
public static class PackageF
{
    const string Art = "Assets/_Game/Art/Hub/PackageF/";
    const string LogDir = "Docs/Hub/Overnight/diagnostics/";
    static Transform Root => (GameObject.Find("REPAIR_F") ?? new GameObject("REPAIR_F")).transform;
    static Material Mat(string n) => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/"+n+".mat");
    static string PathOf(Transform t) => t.parent ? PathOf(t.parent)+"/"+t.name : t.name;
    static void Ready() { if(EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first"); Directory.CreateDirectory(Art); Directory.CreateDirectory(LogDir); }
    static void Note(string s) { File.AppendAllText(LogDir+"F_changes.txt",s+"\n"); Debug.Log(s); }
    static Transform Group(string n, Transform parent) { var t=new GameObject(n).transform; t.SetParent(parent,false); Undo.RegisterCreatedObjectUndo(t.gameObject,"Package F"); return t; }
    static void Unpack(Transform t) { var g=PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject); if(g) PrefabUtility.UnpackPrefabInstance(g,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction); }
    static void Archive(Transform t)
    {
        if(PathOf(t).StartsWith("LIFE_Astra")||PathOf(t).StartsWith("PROPS_Astra")) throw new InvalidOperationException("Package H placement protected");
        var a=Root.Find("_Archive"); if(!a) {a=Group("_Archive",Root);a.gameObject.SetActive(false);}
        Note("ARCHIVE "+PathOf(t)); Unpack(t); Undo.SetTransformParent(t,a,"Archive F original");
    }
    static float Ground(float x,float z) { var g=GameObject.Find("ground").GetComponent<MeshCollider>(); return g.Raycast(new Ray(new Vector3(x,500,z),Vector3.down),out var h,1000)?h.point.y:float.NaN; }
    static Bounds BoundsOf(Transform t) { var rs=t.GetComponentsInChildren<Renderer>(); var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds); return b; }
    static Mesh Save(Mesh m,string name) { var p=Art+name+".asset"; if(File.Exists(p))throw new InvalidOperationException("Immutable output already exists: "+p);AssetDatabase.CreateAsset(m,p);return m; }
    static GameObject Box(string n,Transform p,Vector3 center,Vector3 size,Material mat,bool collision=true)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;g.transform.SetParent(p,false);g.transform.localPosition=center;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=mat;
        if(!collision) UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>()); Undo.RegisterCreatedObjectUndo(g,"Package F"); return g;
    }
    public static void TrimGrass()
    {
        Ready();var g=GameObject.Find("Grass System - Holder").GetComponent<GrassComputeScript>();
        if(Root.Find("Grass_before_F"))throw new InvalidOperationException("Grass already backed up");
        var backup=Group("Grass_before_F",Root);backup.gameObject.SetActive(false);var copy=backup.gameObject.AddComponent<GrassComputeScript>();EditorUtility.CopySerialized(g,copy);copy.enabled=false;
        var bounds=new List<Bounds>();
        foreach(var path in new[]{"VALLEY_Reclaimed/Buildings","VALLEY_Reclaimed/Bridges","TEMPLE_Expedition","MARKET_Astra","PROPS_Astra","LIFE_Astra"})
        {var go=GameObject.Find(path);if(!go)continue;foreach(Transform t in go.transform){if(!t.gameObject.activeInHierarchy||t.GetComponentsInChildren<Renderer>().Length==0)continue;var b=BoundsOf(t);b.Expand(new Vector3(1.4f,200,1.4f));bounds.Add(b);}}
        var paths=GameObject.Find("VALLEY_Reclaimed/Paths").GetComponentsInChildren<MeshFilter>();
        var tris=new List<Vector3[]>();foreach(var mf in paths){var m=mf.sharedMesh;if(!m)continue;var vs=m.vertices;var ts=m.triangles;for(int i=0;i<ts.Length;i+=3)tris.Add(new[]{mf.transform.TransformPoint(vs[ts[i]]),mf.transform.TransformPoint(vs[ts[i+1]]),mf.transform.TransformPoint(vs[ts[i+2]])});}
        var river=new RiverSurfaceSampler(GameObject.Find("HUB_KeepersCourt/Water/RiverSurface").GetComponent<MeshFilter>());
        int before=g.SetGrassPaintedDataList.Count; var kept=new List<GrassData>();
        foreach(var d in g.SetGrassPaintedDataList)
        {
            bool cut=bounds.Any(b=>b.Contains(d.position));
            if(!cut)foreach(var tr in tris)if(InTriangle(d.position,tr[0],tr[1],tr[2],.45f)){cut=true;break;}
            if(!cut)foreach(var o in new[]{Vector2.zero,Vector2.left*1.6f,Vector2.right*1.6f,Vector2.up*1.6f,Vector2.down*1.6f})if(!float.IsNaN(river.At(d.position.x+o.x,d.position.z+o.y))){cut=true;break;}
            if(!cut)kept.Add(d);
        }
        Undo.RecordObject(g,"Trim obstructing grass");g.SetGrassPaintedDataList=kept;g.Reset();EditorUtility.SetDirty(g);
        Note("GRASS before="+before+" after="+kept.Count+" removed="+(before-kept.Count)+"; full serialized backup REPAIR_F/Grass_before_F");
    }
    static bool InTriangle(Vector3 p,Vector3 a,Vector3 b,Vector3 c,float margin=0)
    {
        float Cross(Vector3 u,Vector3 v,Vector3 w)=>(v.x-u.x)*(w.z-u.z)-(v.z-u.z)*(w.x-u.x);
        float x=Cross(a,b,p),y=Cross(b,c,p),z=Cross(c,a,p);float tol=margin*Mathf.Max((a-b).magnitude,Mathf.Max((b-c).magnitude,(c-a).magnitude));
        return x>=-tol&&y>=-tol&&z>=-tol||x<=tol&&y<=tol&&z<=tol;
    }
    public static void ArchiveBlockouts()
    {
        Ready(); var ruins=GameObject.Find("VALLEY_Reclaimed/Ruins");int n=0;
        if(ruins)foreach(Transform t in ruins.transform.Cast<Transform>().ToArray())if(t.gameObject.activeInHierarchy&&t.GetComponentsInChildren<Renderer>().Any(r=>r.sharedMaterials.Any(m=>m&&(m.name.StartsWith("VB_Ruin")||m.name.StartsWith("VB_Temple"))))) {Archive(t);n++;}
        var lm=GameObject.Find("VALLEY_Reclaimed/Landmarks");if(lm)foreach(Transform t in lm.transform.Cast<Transform>().ToArray())if(t.name=="EastTerrace"||t.name=="Overlook")Archive(t);
        Note("GREY ruin/shrine groups archived="+n);
    }
    public static void Doors()
    {
        Ready();var doors=UnityEngine.Object.FindObjectsByType<Transform>().Where(t=>t.name=="SM_Door"&&t.position.y>45&&t.GetComponentsInChildren<MeshFilter>().Length>0&&t.parent.name=="SM_Door_Assembly").ToArray();int n=0;
        foreach(var d in doors)
        {
            if(d.parent.name.StartsWith("Hinge_F"))continue;
            var mf=d.GetComponentsInChildren<MeshFilter>().FirstOrDefault();if(!mf||!mf.sharedMesh)continue;
            var b=mf.sharedMesh.bounds;var hinge=mf.transform.TransformPoint(new Vector3(b.min.x,b.min.y,b.center.z));
            var original=d.localToWorldMatrix;var colliders=d.GetComponentsInChildren<Collider>().Length;
            Unpack(d);var p=Group("Hinge_F",d.parent);p.position=hinge;p.rotation=d.rotation;Undo.SetTransformParent(d,p,"Door hinge");
            float delta=0;for(int k=0;k<16;k++)delta=Mathf.Max(delta,Mathf.Abs(original[k]-d.localToWorldMatrix[k]));
            if(delta>.001f||colliders!=d.GetComponentsInChildren<Collider>().Length)throw new InvalidOperationException("Door changed world shape/colliders");
            Note("HINGE "+PathOf(p)+" world-matrix delta="+delta+" colliders="+colliders);n++;
        }
        Note("DOORS hinged="+n);
    }

    class Geo
    {
        public List<Vector3> v=new List<Vector3>(); public List<Vector2> uv=new List<Vector2>();public List<int>[] ts;
        public Geo(int materials=1){ts=Enumerable.Range(0,materials).Select(_=>new List<int>()).ToArray();}
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int mat=0){int n=v.Count;v.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{new Vector2(0,0),new Vector2(0,(a-b).magnitude/2),new Vector2((b-c).magnitude/2,(a-b).magnitude/2),new Vector2((b-c).magnitude/2,0)});ts[mat].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});}
        public void Box(Vector3 c,Vector3 s,int mat=0){var a=c-s/2;var b=c+s/2;Quad(new Vector3(a.x,b.y,a.z),new Vector3(a.x,b.y,b.z),new Vector3(b.x,b.y,b.z),new Vector3(b.x,b.y,a.z),mat);Quad(new Vector3(a.x,a.y,b.z),new Vector3(a.x,a.y,a.z),new Vector3(b.x,a.y,a.z),new Vector3(b.x,a.y,b.z),mat);Quad(new Vector3(a.x,a.y,a.z),new Vector3(a.x,a.y,b.z),new Vector3(a.x,b.y,b.z),new Vector3(a.x,b.y,a.z),mat);Quad(new Vector3(b.x,a.y,b.z),new Vector3(b.x,a.y,a.z),new Vector3(b.x,b.y,a.z),new Vector3(b.x,b.y,b.z),mat);Quad(new Vector3(b.x,a.y,a.z),new Vector3(a.x,a.y,a.z),new Vector3(a.x,b.y,a.z),new Vector3(b.x,b.y,a.z),mat);Quad(new Vector3(a.x,a.y,b.z),new Vector3(b.x,a.y,b.z),new Vector3(b.x,b.y,b.z),new Vector3(a.x,b.y,b.z),mat);}
        public GameObject Finish(string name,Transform parent,Material[] mats,bool collider=true)
        {var m=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=ts.Length;for(int i=0;i<ts.Length;i++)m.SetTriangles(ts[i],i);m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();Save(m,name);var g=Group(name,parent).gameObject;g.AddComponent<MeshFilter>().sharedMesh=m;g.AddComponent<MeshRenderer>().sharedMaterials=mats;if(collider)g.AddComponent<MeshCollider>().sharedMesh=m;return g;}
    }
    public static void Crossings()
    {
        Ready();foreach(string name in new[]{"B1_timber","B2_timber","Jetty_V3"})
        {
            var old=GameObject.Find(name);if(!old)continue;var deck=name=="Jetty_V3"?old.transform:old.transform.Find("Deck");
            if(!deck)continue;var b=deck.GetComponent<MeshFilter>().sharedMesh.bounds;float width=b.size.x*deck.lossyScale.x,length=b.size.z*deck.lossyScale.z;
            var r=Group(name+"_Crafted_F",Root);r.position=deck.TransformPoint(b.center);r.rotation=deck.rotation;
            float top=b.extents.y*deck.lossyScale.y;var wood=new Geo();int planks=Mathf.CeilToInt(length/.46f);float step=length/planks;
            for(int i=0;i<planks;i++)wood.Box(new Vector3(0,top-.09f,-length/2+(i+.5f)*step),new Vector3(width,.18f,step-.012f));
            foreach(float x in new[]{-width*.34f,width*.34f})wood.Box(new Vector3(x,top-.32f,0),new Vector3(.24f,.28f,length));
            wood.Finish(name+"_Planks_F",r,new[]{Mat("Hub_Timber")},false);
            var walk=Group("Deck",r).gameObject;var bc=walk.AddComponent<BoxCollider>();bc.center=new Vector3(0,top-.1f,0);bc.size=new Vector3(width,.2f,length);
            var rail=new Geo();var stone=new Geo();int bays=Mathf.CeilToInt(length/3f);float bay=length/bays;
            for(int i=0;i<=bays;i++)foreach(float x in new[]{-width/2+.12f,width/2-.12f})
            {
                float z=-length/2+i*bay;var world=r.TransformPoint(new Vector3(x,top,z));float gy=Ground(world.x,world.z);float bottom=float.IsNaN(gy)?top-3:r.InverseTransformPoint(new Vector3(world.x,gy-.18f,world.z)).y;
                rail.Box(new Vector3(x,(top+1.05f+bottom)/2,z),new Vector3(.23f,top+1.05f-bottom,.23f));
                if(i%2==0||i==bays)stone.Box(new Vector3(x,bottom+.22f,z),new Vector3(.58f,.44f,.58f));
                if(i<bays){float zz=z+bay/2;bool opening=name=="Jetty_V3"&&x>0&&r.TransformPoint(new Vector3(x,0,zz)).z<306; if(!opening)foreach(float y in new[]{top+.55f,top+.96f})rail.Box(new Vector3(x,y,zz),new Vector3(.13f,.12f,bay-.23f));}
            }
            rail.Finish(name+"_Joinery_F",r,new[]{Mat("Hub_Timber")});stone.Finish(name+"_Footings_F",r,new[]{Mat("Hub_StoneCarved")});
            Archive(old.transform);if(name=="Jetty_V3")foreach(var t in UnityEngine.Object.FindObjectsByType<Transform>().Where(t=>t.name.StartsWith("JettyPile_V3")).ToArray())Archive(t);
            Note("CROSSING "+name+" width="+width+" length="+length+" planks="+planks+"; original top and rotation retained");
        }
    }
    public static void Forecourt()
    {
        Ready();if(Root.Find("Tribal_Forecourt"))throw new InvalidOperationException("Forecourt already built");
        var temple=GameObject.Find("TEMPLE_Expedition").transform;var old=temple.Find("Forecourt_Polish2");if(old)Archive(old);
        var paths=GameObject.Find("VALLEY_Reclaimed/Paths");foreach(Transform t in paths.transform.Cast<Transform>().ToArray())if(t.name.StartsWith("Forecourt")||t.name=="Junction3")Archive(t);
        var r=Group("Tribal_Forecourt",Root);r.position=temple.position;r.rotation=temple.rotation;
        var geo=new Geo(4);float minX=-12,maxX=12,minZ=-34,maxZ=-14;float step=.5f;
        // One continuous surface, not overlays: each face belongs to exactly one material.
        float Height(float x,float z){var p=r.TransformPoint(new Vector3(x,0,z));float terrain=Ground(p.x,p.z);float design=Mathf.Lerp(61.7f,62.65f,Mathf.InverseLerp(minZ,maxZ,z));return Mathf.Max(design,terrain+.12f);}
        Vector3 P(float x,float z)=>new Vector3(x,Height(x,z),z);
        for(float x=minX;x<maxX;x+=step)for(float z=minZ;z<maxZ;z+=step)
        {
            float cx=x+.25f,cz=z+.25f,diamond=Mathf.Abs(cx)+Mathf.Abs(cz+24);int mat=0;
            if(x==minX||x==maxX-step||z==minZ||z==maxZ-step)mat=1;
            else if(diamond>5&&diamond<6||diamond>8&&diamond<9)mat=1;
            else if(diamond>3&&diamond<3.6f&&(Mathf.Abs(cx)<.6f||Mathf.Abs(cz+24)<.6f))mat=3;
            else if(((int)((x-minX)/2)+(int)((z-minZ)/2))%2==0)mat=2;
            geo.Quad(P(x,z),P(x,z+step),P(x+step,z+step),P(x+step,z),mat);
        }
        // Continuous rim down into terrain, no floating underside.
        void Skirt(Vector3 a,Vector3 b){var wa=r.TransformPoint(a);var wb=r.TransformPoint(b);var aa=a;var bb=b;aa.y=Ground(wa.x,wa.z)-.18f;bb.y=Ground(wb.x,wb.z)-.18f;geo.Quad(aa,bb,b,a,1);}
        for(float x=minX;x<maxX;x+=step){Skirt(P(x+step,minZ),P(x,minZ));Skirt(P(x,maxZ),P(x+step,maxZ));}
        for(float z=minZ;z<maxZ;z+=step){Skirt(P(minX,z),P(minX,z+step));Skirt(P(maxX,z+step),P(maxX,z));}
        geo.Finish("Forecourt_Stonework_F",r,new[]{Mat("Hub_StoneLimestone"),Mat("Hub_StoneCarved"),Mat("Hub_StonePath"),Mat("Hub_TealGlow")});
        foreach(float x in new[]{-9.5f,9.5f})
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Hub/Kit/SyntyTemples/Prefabs/Environment/ST_Env_Pillar_01.prefab");
            if(asset){var go=(GameObject)PrefabUtility.InstantiatePrefab(asset,r);go.name="Forecourt_Pillar_F";go.transform.localPosition=P(x,-17);go.transform.localScale=Vector3.one*.65f;foreach(var rd in go.GetComponentsInChildren<Renderer>())rd.sharedMaterials=rd.sharedMaterials.Select(_=>Mat("Hub_StoneCarved")).ToArray();}
        }
        Note("FORECOURT 24x20 m continuous patterned stone surface; 9 strips, junction, old paving archived; terrain-following skirt");
    }

    struct Vtx { public Vector3 p,n,q;public Vector2 uv;public Color color;public static Vtx Lerp(Vtx a,Vtx b,float t)=>new Vtx{p=Vector3.Lerp(a.p,b.p,t),n=Vector3.Lerp(a.n,b.n,t),q=Vector3.Lerp(a.q,b.q,t),uv=Vector2.Lerp(a.uv,b.uv,t),color=Color.Lerp(a.color,b.color,t)}; }
    // Subtract an axis-aligned rectangle in a supplied frame, preserving winding and UVs.
    static Mesh Cut(MeshFilter mf,Transform frame,int axisA,int axisB,float loA,float hiA,float loB,float hiB)
    {
        var src=mf.sharedMesh;var pv=src.vertices;var uv=src.uv;var ns=src.normals;var colors=src.colors;var vs=new List<Vector3>();var uvs=new List<Vector2>();var normals=new List<Vector3>();var cols=new List<Color>();var output=new List<int>[src.subMeshCount];
        for(int sm=0;sm<src.subMeshCount;sm++)
        {
            output[sm]=new List<int>();var ts=src.GetTriangles(sm);
            void Emit(List<Vtx> poly){for(int k=1;k+1<poly.Count;k++)foreach(var vv in new[]{poly[0],poly[k],poly[k+1]}){output[sm].Add(vs.Count);vs.Add(vv.p);uvs.Add(vv.uv);normals.Add(vv.n);cols.Add(vv.color);}}
            for(int i=0;i<ts.Length;i+=3)
            {
                var inside=new List<Vtx>();for(int k=0;k<3;k++){int j=ts[i+k];inside.Add(new Vtx{p=pv[j],n=ns.Length==pv.Length?ns[j]:Vector3.up,uv=uv.Length==pv.Length?uv[j]:Vector2.zero,color=colors.Length==pv.Length?colors[j]:Color.white,q=frame.InverseTransformPoint(mf.transform.TransformPoint(pv[j]))});}
                for(int side=0;side<4&&inside.Count>0;side++)
                {
                    float D(Vtx v)=>side==0?v.q[axisA]-loA:side==1?hiA-v.q[axisA]:side==2?v.q[axisB]-loB:hiB-v.q[axisB];
                    var keep=new List<Vtx>();var outside=new List<Vtx>();
                    for(int k=0;k<inside.Count;k++){var a=inside[k];var b=inside[(k+1)%inside.Count];float da=D(a),db=D(b);if(da>=0)keep.Add(a);else outside.Add(a);if((da>=0)!=(db>=0)){var cross=Vtx.Lerp(a,b,da/(da-db));keep.Add(cross);outside.Add(cross);}}
                    Emit(outside);inside=keep;
                }
            }
        }
        var m=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};m.SetVertices(vs);m.SetUVs(0,uvs);m.SetNormals(normals);if(colors.Length==pv.Length)m.SetColors(cols);m.subMeshCount=output.Length;for(int i=0;i<output.Length;i++)m.SetTriangles(output[i],i);m.RecalculateBounds();m.RecalculateTangents();return m;
    }
    public static void Windows()
    {
        Ready();var windows=UnityEngine.Object.FindObjectsByType<Transform>().Where(t=>t.name=="SM_Window_Assembly"&&t.position.y>45).ToArray();int count=0;
        foreach(var w in windows)
        {
            var house=w.parent;if(house.Find("Window_Reveal_F"))continue;Unpack(house);
            var center=house.InverseTransformPoint(BoundsOf(w).center);float ymin=center.y-.48f,ymax=center.y+.48f,zmin=center.z-.35f,zmax=center.z+.35f;
            var targets=house.GetComponentsInChildren<MeshFilter>().Where(m=>m.name=="SM_Wall"||m.name.StartsWith("ST_Env_Block")).Where(m=>{var c=house.InverseTransformPoint(m.GetComponent<Renderer>().bounds.center);return c.x>2&&Mathf.Abs(c.z)<1;}).ToArray();
            if(targets.Length==0){Note("WINDOW no wall found "+PathOf(w));continue;}
            int idx=0;
            foreach(var mf in targets)
            {
                string meshName=house.name+"_WindowWall_F_"+idx++;var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Art+meshName+".asset");
                if(!mesh){mesh=Cut(mf,house,1,2,ymin,ymax,zmin,zmax);mesh.name=meshName;Save(mesh,mesh.name);}Undo.RecordObject(mf,"Window opening");mf.sharedMesh=mesh;
                var mc=mf.GetComponent<MeshCollider>();if(!mc)mc=mf.gameObject.AddComponent<MeshCollider>();mc.sharedMesh=mesh;
            }
            var wallCollider=house.Find("WallRight");if(wallCollider){foreach(var c in wallCollider.GetComponents<Collider>()){Undo.RecordObject(c,"Window collision opening");c.enabled=false;}}
            var reveal=Group("Window_Reveal_F",house);float x=center.x-.16f;
            foreach(float y in new[]{ymin-.045f,ymax+.045f})Box("StoneSill",reveal,new Vector3(x,y,center.z),new Vector3(.38f,.09f,.86f),Mat("Hub_StoneLimestone"));
            foreach(float z in new[]{zmin-.045f,zmax+.045f})Box("StoneJamb",reveal,new Vector3(x,center.y,z),new Vector3(.38f,.96f,.09f),Mat("Hub_StoneLimestone"));
            Note("WINDOW real wall opening "+house.name+" wall meshes="+targets.Length);count++;
        }
        Note("WINDOWS opened="+count);
    }
    public static void RefineForecourt()
    {
        Ready();var r=Root.Find("Tribal_Forecourt");var old=r.Find("Forecourt_Stonework_F");if(!old)throw new Exception("Initial plaza required");Archive(old);
        Material Paving(string name,Color tint){var m=new Material(Mat("Hub_StoneLimestone"));m.name=name;m.SetColor("_BaseColor",tint);m.SetFloat("_MossAmount",.025f);m.SetFloat("_Scale",.32f);m.enableInstancing=true;AssetDatabase.CreateAsset(m,Art+name+".mat");return m;}
        var mats=new[]{Paving("F_Plaza_Limestone",new Color(.73f,.69f,.59f)),Paving("F_Plaza_Basalt",new Color(.24f,.30f,.29f)),Mat("Hub_TealGlow")};
        var geo=new Geo(3);float step=.25f;
        bool Inside(float x,float z)=>x>=-8&&x<=12&&z>=-32&&z<=-14&&!(x<-5&&z<-27);
        float Y(float x,float z){var w=r.TransformPoint(new Vector3(x,0,z));return Mathf.Max(Mathf.Lerp(61.75f,62.65f,Mathf.InverseLerp(-32,-14,z)),Ground(w.x,w.z)+.16f);}
        Vector3 P(float x,float z)=>new Vector3(x,Y(x,z),z);
        for(float x=-8;x<12;x+=step)for(float z=-32;z<-14;z+=step)
        {
            float cx=x+step/2,cz=z+step/2;if(!Inside(cx,cz))continue;
            float diamond=Mathf.Abs(cx-2)+Mathf.Abs(cz+23);int mat=0;
            bool edge=!Inside(cx-step,cz)||!Inside(cx+step,cz)||!Inside(cx,cz-step)||!Inside(cx,cz+step);
            if(edge||diamond>=3.5f&&diamond<4.25f||diamond>=6&&diamond<6.5f)mat=1;
            if(diamond>=1.75f&&diamond<2&&Mathf.Abs(cx-2)<1.5f)mat=2;
            geo.Quad(P(x,z),P(x,z+step),P(x+step,z+step),P(x+step,z),mat);
            void Edge(Vector3 a,Vector3 b){var wa=r.TransformPoint(a);var wb=r.TransformPoint(b);var aa=a;var bb=b;aa.y=Ground(wa.x,wa.z)-.2f;bb.y=Ground(wb.x,wb.z)-.2f;geo.Quad(aa,bb,b,a,1);}
            if(!Inside(cx,cz-step))Edge(P(x+step,z),P(x,z));if(!Inside(cx,cz+step))Edge(P(x,z+step),P(x+step,z+step));if(!Inside(cx-step,cz))Edge(P(x,z),P(x,z+step));if(!Inside(cx+step,cz))Edge(P(x+step,z+step),P(x+step,z));
        }
        geo.Finish("Forecourt_Designed_F2",r,mats);
        // Remove underlying paint and road faces instead of covering coplanar sheets.
        var paint=GameObject.Find("VALLEY_Reclaimed/GroundPaint");var targets=GameObject.Find("VALLEY_Reclaimed/Paths").GetComponentsInChildren<MeshFilter>().Concat(new[]{paint.GetComponent<MeshFilter>()}).ToArray();int k=0;
        foreach(var mf in targets)
        {
            if(!mf.GetComponent<Renderer>().bounds.Intersects(r.Find("Forecourt_Designed_F2").GetComponent<Renderer>().bounds))continue;
            var source=mf.sharedMesh;var cut=Cut(mf,r,0,2,-8,12,-32,-14);if(cut.vertexCount==0){Archive(mf.transform);continue;}
            // Keep immutable original mesh; the scene backup contains the original assignment.
            cut.name="F_Clipped_"+mf.name+"_"+k++;Save(cut,cut.name);mf.sharedMesh=cut;var mc=mf.GetComponent<MeshCollider>();if(mc)mc.sharedMesh=cut;
            Note("CLIPPED plaza overlap "+PathOf(mf.transform)+" source="+AssetDatabase.GetAssetPath(source));
        }
        var pillars=r.Cast<Transform>().Where(t=>t.name=="Forecourt_Pillar_F").ToArray();for(int i=0;i<pillars.Length;i++){float x=i==0?-7:11;var p=P(x,-17);pillars[i].localPosition=p;}
        // Continuous stone ramps share the plaza edge, reaching actual path/market heights.
        void Ramp(string name,Vector3 a,Vector3 b,float width){var d=(b-a);d.y=0;var side=Vector3.Cross(Vector3.up,d.normalized)*width/2;var gg=new Geo();gg.Quad(a-side,b-side,b+side,a+side);var lowA=a;var lowB=b;lowA.y-=.7f;lowB.y-=.3f;gg.Quad(lowA-side,lowB-side,b-side,a-side);gg.Quad(lowB+side,lowA+side,a+side,b+side);gg.Finish(name,r,new[]{mats[0]});}
        var market=r.InverseTransformPoint(new Vector3(120,61.55f,349));Ramp("Market_Connection_F",P(-8,-24),market,3);
        var village=r.InverseTransformPoint(new Vector3(143,Ground(143,332)+.09f,332));Ramp("Village_Connection_F",P(12,-29),village,3);
        Note("FORECOURT refined: stepped rim, basalt diamond bands, inset teal, clear paint/paths, market and village ramps");
    }
    public static void Audit()
    {
        Ready();Physics.SyncTransforms();var candidates=new List<Transform>();
        var houses=UnityEngine.Object.FindObjectsByType<Transform>().Where(t=>t.name.StartsWith("House_")&&t.parent&&t.parent.parent&&t.parent.parent.name=="Buildings");candidates.AddRange(houses);
        foreach(string rn in new[]{"LIFE_Astra","PROPS_Astra","MARKET_Astra"}){var root=GameObject.Find(rn);if(!root)continue;foreach(Transform group in root.transform){if(group.GetComponent<Renderer>())candidates.Add(group);else foreach(Transform t in group)if(t.gameObject.activeInHierarchy&&t.GetComponentsInChildren<Renderer>().Length>0)candidates.Add(t);}}
        var rows=new List<string>{"path,pivotX,pivotY,pivotZ,terrainY,pivotGap,boundsBottomGap,protectedH"};int over=0,miss=0;
        foreach(var t in candidates.Distinct())
        {
            if(!t.gameObject.activeInHierarchy||t.GetComponentsInChildren<Renderer>().Length==0)continue;float y=Ground(t.position.x,t.position.z);var b=BoundsOf(t);float gap=b.min.y-y;bool prot=PathOf(t).StartsWith("LIFE_Astra")||PathOf(t).StartsWith("PROPS_Astra");if(float.IsNaN(y))miss++;else if(gap>.3f)over++;
            string F(float v)=>v.ToString("F3",System.Globalization.CultureInfo.InvariantCulture);rows.Add(PathOf(t)+","+F(t.position.x)+","+F(t.position.y)+","+F(t.position.z)+","+F(y)+","+F(t.position.y-y)+","+F(gap)+","+prot);
        }
        File.WriteAllLines(LogDir+"F_pivot_gaps_after.csv",rows);Note("PIVOT terrain rays="+(rows.Count-1)+" bounds bottom >0.3 above terrain="+over+" misses="+miss+" (includes intentional indoor/stacked/hanging items; use prep support classifications)");
        var overlaps=new List<string>{"a,b,overlapX,overlapY,overlapZ"};var list=candidates.Distinct().Where(t=>t.gameObject.activeInHierarchy&&t.GetComponentsInChildren<Renderer>().Length>0).ToArray();
        var bs=list.Select(BoundsOf).ToArray();for(int i=0;i<list.Length;i++)for(int j=i+1;j<list.Length;j++)
        {if(list[i].IsChildOf(list[j])||list[j].IsChildOf(list[i])||!bs[i].Intersects(bs[j]))continue;var extent=Vector3.Min(bs[i].max,bs[j].max)-Vector3.Max(bs[i].min,bs[j].min);if(extent.x<.05f||extent.y<.05f||extent.z<.05f)continue;overlaps.Add(PathOf(list[i])+","+PathOf(list[j])+","+extent.x.ToString(System.Globalization.CultureInfo.InvariantCulture)+","+extent.y.ToString(System.Globalization.CultureInfo.InvariantCulture)+","+extent.z.ToString(System.Globalization.CultureInfo.InvariantCulture));}
        File.WriteAllLines(LogDir+"F_bounds_overlaps_after.csv",overlaps);Note("BOUNDS overlap candidates="+(overlaps.Count-1)+"; broad phase includes houses containing furniture");
        int missing=0,pink=0;var bad=new List<string>();foreach(var rd in UnityEngine.Object.FindObjectsByType<Renderer>()){if(rd.bounds.max.y<45)continue;foreach(var m in rd.sharedMaterials)if(!m){missing++;bad.Add(PathOf(rd.transform)+" missing material");}else if(!m.shader||m.shader.name.Contains("InternalError")){pink++;bad.Add(PathOf(rd.transform)+" "+m.name);}}
        File.WriteAllLines(LogDir+"F_material_audit.txt",bad);Note("MATERIALS missing="+missing+" error-shader="+pink);
        File.WriteAllText(LogDir+"F_after.txt",ValleyBuilder.Validate()+"\n"+ValleyBuilder.ValidatePlacement()+"\n"+ValleyBuilder.ValidateWater());
    }
    public static void ValidateRepairs()
    {
        Ready();Physics.SyncTransforms();int windows=0,blocked=0,doors=0;var log=new List<string>();
        foreach(var w in UnityEngine.Object.FindObjectsByType<Transform>().Where(t=>t.name=="SM_Window_Assembly"&&t.position.y>45))
        {
            var house=w.parent;var center=BoundsOf(w).center;var dir=-house.right;bool hit=false;
            // Test through each pane away from the mullion, against newly cut structural walls.
            foreach(float dz in new[]{-.15f,.15f}){var ray=new Ray(center+house.right*.5f+house.forward*dz,dir);foreach(var mc in house.GetComponentsInChildren<MeshCollider>())if(mc.Raycast(ray,out var h,1.1f)){hit=true;log.Add("WINDOW blocked "+house.name+" "+mc.name);}}
            windows++;if(hit)blocked++;
        }
        foreach(var h in UnityEngine.Object.FindObjectsByType<Transform>().Where(t=>t.name=="Hinge_F"))
        {
            var d=h.GetChild(0);var mf=d.GetComponentsInChildren<MeshFilter>()[0];var b=mf.sharedMesh.bounds;var edge=mf.transform.TransformPoint(new Vector3(b.min.x,b.min.y,b.center.z));var rot=h.localRotation;var matrix=d.localToWorldMatrix;
            try{h.localRotation=rot*Quaternion.Euler(0,40,0);var moved=mf.transform.TransformPoint(new Vector3(b.min.x,b.min.y,b.center.z));if(Vector3.Distance(edge,moved)>.001)throw new Exception("Hinge edge moved");}finally{h.localRotation=rot;}
            float delta=0;for(int k=0;k<16;k++)delta=Mathf.Max(delta,Mathf.Abs(matrix[k]-d.localToWorldMatrix[k]));if(delta>.001)throw new Exception("Door restore drift");doors++;
        }
        int gaps=0,samples=0;foreach(var t in Root.Cast<Transform>().Where(t=>t.name.EndsWith("_Crafted_F")))
        {var bc=t.Find("Deck").GetComponent<BoxCollider>();for(float z=-bc.size.z/2+.05f;z<bc.size.z/2;z+=.25f){var p=t.TransformPoint(new Vector3(0,bc.center.y+bc.size.y/2+.2f,z));samples++;if(!bc.Raycast(new Ray(p,-t.up),out var hit,.5f))gaps++;}}
        log.Add("WINDOWS pane rays: "+windows+" windows, "+blocked+" blocked by repaired wall colliders");log.Add("HINGES: "+doors+" rotation/restore tests passed");log.Add("CROSSINGS: "+samples+" deck ray samples, "+gaps+" gaps");
        File.WriteAllLines(LogDir+"F_repair_tests.txt",log);foreach(var l in log)Debug.Log(l);if(blocked>0||gaps>0)throw new Exception("Repair verification failed; see F_repair_tests.txt");
    }
    public static void FinishDetails()
    {
        Ready();var r=Root.Find("Tribal_Forecourt");var paint=GameObject.Find("VALLEY_Reclaimed/GroundPaint").GetComponent<MeshFilter>();paint.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/Valley/GroundPaint_River_V3.asset");var m=Cut(paint,r,0,2,-8,12,-32,-14);m.name="GroundPaint_F_Colors";Save(m,m.name);paint.sharedMesh=m;
        if(m.colors.Length!=m.vertexCount)throw new Exception("Ground paint vertex colors lost");
        foreach(var n in new[]{"F_Plaza_Limestone","F_Plaza_Basalt"}){var mat=AssetDatabase.LoadAssetAtPath<Material>(Art+n+".mat");mat.SetFloat("_MossAmount",0);EditorUtility.SetDirty(mat);}
        var submerged=GameObject.Find("VALLEY_Reclaimed/Paths/E26_trail");if(submerged)Archive(submerged.transform);
        var vegetation=GameObject.Find("VALLEY_Reclaimed/Vegetation");int trees=0;
        foreach(var t in vegetation.GetComponentsInChildren<Transform>().Where(t=>t.parent&&t.parent.name.StartsWith("Veg_")).ToArray())
            if(new[]{new Vector2(-34,390),new Vector2(36,295),new Vector2(11,330)}.Any(p=>Vector2.Distance(p,new Vector2(t.position.x,t.position.z))<1.5f)){Archive(t);trees++;}
        Note("BANK trees archived="+trees+"; underwater E26 visual path replaced by walkable dock");
        foreach(var rd in UnityEngine.Object.FindObjectsByType<Renderer>())
        {
            if(rd.transform.root.name=="LIFE_Astra"||rd.transform.root.name=="PROPS_Astra")continue;
            var mats=rd.sharedMaterials;bool changed=false;for(int i=0;i<mats.Length;i++)if(mats[i]&&(mats[i].name.StartsWith("VB_Timber")||mats[i].name.StartsWith("VB_Rope")||mats[i].name.StartsWith("VB_Bridge")||mats[i].name.StartsWith("VB_TempleStone"))){mats[i]=Mat(rd.name.Contains("Pier")||rd.name.Contains("Abutment")||rd.name.StartsWith("Tread")?"Hub_StoneCarved":"Hub_Timber");changed=true;}if(changed){Undo.RecordObject(rd,"Shared finished material");rd.sharedMaterials=mats;}
        }
        // Keep H's prop transforms intact. Add only visible suspension/support geometry.
        var supports=Group("Prop_Supports_F",Root);int supported=0;
        var life=GameObject.Find("LIFE_Astra");foreach(var t in life.GetComponentsInChildren<Transform>())
        {
            float length=0;if(t.name=="Steady_lantern"&&t.parent.name.Contains("_cottage"))length=.14f;
            if(t.name=="Steady_lantern"&&t.parent.name.Contains("_herbalist"))length=.14f;
            if(t.name=="Steady_lantern"&&t.parent.name.Contains("House_23"))length=.36f;
            if(t.name=="Hanging_decor"&&t.parent.name.Contains("House_9_"))length=1.54f;
            if(t.name=="Hanging_decor"&&t.parent.name.Contains("House_33_"))length=.28f;
            if(length<=0||t.GetComponentsInChildren<Renderer>().Length==0)continue;var b=BoundsOf(t);Box("Suspension_"+t.parent.name,supports,new Vector3(b.center.x,b.max.y+length/2,b.center.z),new Vector3(.035f,length+.03f,.035f),Mat("Hub_Timber"),false);supported++;
        }
        var bench=GameObject.Find("MARKET_Astra/Seating");if(bench)foreach(Transform t in bench.transform){if(t.name=="Timber_bench"&&Vector2.Distance(new Vector2(t.position.x,t.position.z),new Vector2(98.4f,361.8f))<2){Undo.RecordObject(t,"Ground market bench");t.position-=Vector3.up*1.16f;Note("MARKET bench lowered 1.16 m using prep audit");}}
        Note("SUPPORTS added="+supported+"; LIFE/PROPS transforms unchanged");
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(Root.gameObject.scene);
    }
    public static void EastApproach()
    {
        Ready();var r=Root.Find("Tribal_Forecourt");var geo=new Geo();var a=new Vector3(12,62.18f,-22.5f);var b=new Vector3(18,0,-22.5f);var wb=r.TransformPoint(b);b.y=Ground(wb.x,wb.z)+.1f;
        float half=2;geo.Quad(a+Vector3.forward*half,b+Vector3.forward*half,b-Vector3.forward*half,a-Vector3.forward*half);
        foreach(float sign in new[]{-1f,1f}){var p=a+Vector3.forward*(sign*half);var q=b+Vector3.forward*(sign*half);var wp=r.TransformPoint(p);var wq=r.TransformPoint(q);var lowP=p;var lowQ=q;lowP.y=Ground(wp.x,wp.z)-.15f;lowQ.y=Ground(wq.x,wq.z)-.15f;if(sign>0)geo.Quad(lowP,lowQ,q,p);else geo.Quad(lowQ,lowP,p,q);}
        var g=geo.Finish("East_Approach_F",r,new[]{AssetDatabase.LoadAssetAtPath<Material>(Art+"F_Plaza_Limestone.mat")});g.name="Ramp";
        Note("EAST APPROACH: 4 m wide ramp bridges original E6 route to plaza rim");
    }
    // Generator repair hook: never invokes the destructive generator itself.
    public static string PreserveAfterRebuild()
    {
        var root=GameObject.Find("REPAIR_F");if(!root)return "F not installed";
        Ready();int archived=0;
        if(File.Exists(LogDir+"F_changes.txt"))foreach(var line in File.ReadAllLines(LogDir+"F_changes.txt").Distinct().Where(s=>s.StartsWith("ARCHIVE ")))
        {var path=line.Substring(8);if((!path.StartsWith("VALLEY_Reclaimed/")&&!path.StartsWith("RIVER_Astra/"))||path.StartsWith("VALLEY_Reclaimed/Vegetation/"))continue;GameObject g;while((g=GameObject.Find(path))!=null){Archive(g.transform);archived++;}}
        foreach(var t in GameObject.Find("VALLEY_Reclaimed/Vegetation").GetComponentsInChildren<Transform>().Where(t=>t.parent&&t.parent.name.StartsWith("Veg_")).ToArray())
            if(new[]{new Vector2(-34,390),new Vector2(36,295),new Vector2(11,330)}.Any(p=>Vector2.Distance(p,new Vector2(t.position.x,t.position.z))<1.5f)){Archive(t);archived++;}
        Doors();Windows();
        var plaza=root.transform.Find("Tribal_Forecourt");var targets=GameObject.Find("VALLEY_Reclaimed/Paths").GetComponentsInChildren<MeshFilter>().Concat(new[]{GameObject.Find("VALLEY_Reclaimed/GroundPaint").GetComponent<MeshFilter>()});int clipped=0;
        foreach(var mf in targets){if(AssetDatabase.GetAssetPath(mf.sharedMesh).StartsWith(Art)||!mf.GetComponent<Renderer>().bounds.Intersects(plaza.Find("Forecourt_Designed_F2").GetComponent<Renderer>().bounds))continue;var m=Cut(mf,plaza,0,2,-8,12,-32,-14);var path=AssetDatabase.GenerateUniqueAssetPath(Art+"Rebuild_"+mf.name+".asset");AssetDatabase.CreateAsset(m,path);mf.sharedMesh=m;var mc=mf.GetComponent<MeshCollider>();if(mc)mc.sharedMesh=m;clipped++;}
        return "F preserved: archived="+archived+", clipped="+clipped;
    }
    [InitializeOnLoadMethod]
    static void RegisterPlayVerification()
    {
        EditorApplication.playModeStateChanged-=PlayVerification;
        EditorApplication.playModeStateChanged+=PlayVerification;
    }
    public static void StartPlayVerification(){SessionState.SetBool("PackageF.VerifyPlay",true);EditorApplication.isPlaying=true;}
    static void PlayVerification(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("PackageF.VerifyPlay",false))return;
        SessionState.SetBool("PackageF.VerifyPlay",false);EditorApplication.delayCall+=()=>
        {
            var rows=new List<string>();
            try
            {
                foreach(var name in new[]{"B1_timber_Crafted_F","B2_timber_Crafted_F","Jetty_V3_Crafted_F"})
                {
                    var t=GameObject.Find("REPAIR_F/"+name).transform;var deck=t.Find("Deck").GetComponent<BoxCollider>();var g=new GameObject("F_TestCapsule");
                    try{float z=-deck.size.z/2+.5f;g.transform.position=t.TransformPoint(new Vector3(0,deck.center.y+deck.size.y/2+.03f,z));var cc=g.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.3f;cc.center=new Vector3(0,.9f,0);cc.stepOffset=.3f;Physics.SyncTransforms();int count=Mathf.CeilToInt((deck.size.z-1)/.15f);for(int i=0;i<count;i++)cc.Move(t.forward*.15f+Vector3.down*.04f);float reached=t.InverseTransformPoint(g.transform.position).z;rows.Add(name+" reached="+reached+" expected>="+(deck.size.z/2-1)+" "+(reached>=deck.size.z/2-1?"PASS":"FAIL"));}finally{UnityEngine.Object.DestroyImmediate(g);}
                }
            }
            catch(Exception e){rows.Add("ERROR "+e);}
            finally{File.WriteAllLines(LogDir+"F_play_traversal.txt",rows);EditorApplication.isPlaying=false;}
        };
    }
}
