using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Source-preserving full-scale seal and sanctuary; never rebuilds the rejected inner tube.</summary>
public static class SecretCaveEpic
{
    const string Dir = "Assets/_Game/Art/Hub/SecretCave/Epic";
    const string Kit = "Assets/_Game/Art/Hub/Kit/SyntyTemples/Prefabs/";
    const string RockKit = "Assets/_Game/Art/Hub/Kit/MeadowForest/PNB_Meadow_Forest/Prefabs/";
    static Transform ground, root;
    static Material rock, carved, moss, rune, ember, bronze;
    static RuneLibrary library;
    static readonly List<Renderer> runes = new List<Renderer>();
    static readonly List<Renderer> inlays = new List<Renderer>();
    static readonly List<Light> lights = new List<Light>();
    static RuneSequence.Registry registry;
    static readonly StringBuilder log = new StringBuilder();

    [MenuItem("Tools/Reliquary/Secret Cave/Build full stone seal and sanctuary")]
    public static void Menu() => Debug.Log(CavernRevision.Build());

    public static string Build(bool resumeOwnPartialBuild = false)
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before building.");
        ground = GameObject.Find("ground").transform; root = GameObject.Find("SecretCave").transform;
        if (ground.gameObject.scene.isDirty && !resumeOwnPartialBuild) throw new InvalidOperationException("Save/review current scene first.");
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/SecretCave", "Epic");
        Undo.RegisterFullObjectHierarchyUndo(root.gameObject, "Full stone seal and sanctuary");
        Undo.RegisterFullObjectHierarchyUndo(ground.gameObject, "Retexture cave interior");
        runes.Clear(); inlays.Clear(); lights.Clear(); log.Clear();registry=new RuneSequence.Registry();
        Materials();
        Retexture();
        Door();
        Sanctuary();
        Entrance();
        Physics.SyncTransforms(); AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        File.WriteAllText(CaveEpicAudit.Report + "/build.txt", log.ToString());
        return log.ToString();
    }

    static Material CopyMaterial(string path, string name, Action<Material> setup)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/" + name + ".mat");
        if (!m) { m = new Material(AssetDatabase.LoadAssetAtPath<Material>(path)); AssetDatabase.CreateAsset(m, Dir + "/" + name + ".mat"); }
        setup(m); EditorUtility.SetDirty(m); return m;
    }

    static void Materials()
    {
        string source = "Assets/_Game/Art/Hub/SecretCave/SecretCave_Rock.mat";
        rock = CopyMaterial(source, "CaveRock", m => { m.shader = Shader.Find("Reliquary/Cave/Stone"); m.SetColor("_BaseColor", new Color(.57f,.60f,.59f)); m.SetFloat("_DampAmount",.10f); m.SetFloat("_MossAmount",.025f); m.SetFloat("_EntranceBlend",1); m.SetFloat("_Scale",.22f); });
        carved = CopyMaterial(source, "SealStone", m => { m.shader = rock.shader; m.SetColor("_BaseColor",new Color(.44f,.49f,.48f)); m.SetFloat("_DampAmount",.12f); m.SetFloat("_MossAmount",.05f); m.SetFloat("_EntranceBlend",0); m.SetFloat("_Scale",.3f); });
        moss = CopyMaterial(source, "MossyEntrance", m => { m.shader=rock.shader; m.SetColor("_BaseColor",new Color(.54f,.56f,.48f)); m.SetFloat("_MossAmount",.68f); m.SetFloat("_DampAmount",.1f); m.SetFloat("_EntranceBlend",0); });
        rune = CopyMaterial("Assets/_Game/Art/Hub/SecretCave/SecretCave_RuneEmerald.mat", "SanctuaryRunes", m => {});
        ember = CopyMaterial("Assets/_Game/Art/Hub/SecretCave/SecretCave_Emerald.mat", "SteadyAmber", m => {m.SetColor("_BaseColor",new Color(1,.35f,.035f)); m.SetColor("_EmissionColor",new Color(3, .72f,.08f)); m.EnableKeyword("_EMISSION");});
        bronze = CopyMaterial(source,"OldBronze",m => {m.shader=rock.shader;m.SetColor("_BaseColor",new Color(.30f,.23f,.12f));m.SetFloat("_MossAmount",.05f);m.SetFloat("_DampAmount",0);});
        library = AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset");
    }

    static Mesh Store(Mesh m, string name)
    {
        m.name=name; string path=Dir+"/"+name+".asset";
        var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old) { old.Clear();old.indexFormat=m.indexFormat;old.vertices=m.vertices;old.normals=m.normals;old.uv=m.uv;old.colors=m.colors;old.tangents=m.tangents;for(int channel=1;channel<8;channel++){var uv=new List<Vector4>();m.GetUVs(channel,uv);if(uv.Count>0)old.SetUVs(channel,uv);}old.subMeshCount=m.subMeshCount;for(int i=0;i<m.subMeshCount;i++)old.SetTriangles(m.GetTriangles(i),i);old.RecalculateBounds();EditorUtility.SetDirty(old);Object.DestroyImmediate(m);return old; }
        AssetDatabase.CreateAsset(m,path); return m;
    }
    static Transform Group(Transform parent,string name)
    {
        var old=parent.Find(name); if(old) Object.DestroyImmediate(old.gameObject);
        var g=new GameObject(name).transform; g.SetParent(parent,false); return g;
    }
    static GameObject MeshObject(Transform parent,string name,Mesh mesh,Material mat,bool collision)
    {
        var g=new GameObject(name);g.transform.SetParent(parent,false);
        g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=mat;
        if(collision)g.AddComponent<MeshCollider>().sharedMesh=mesh;
        return g;
    }
    static GameObject Box(Transform p,string name,Vector3 position,Vector3 size,Material mat,bool collision=false)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(p,false);g.transform.position=position;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=mat;
        if(!collision)Object.DestroyImmediate(g.GetComponent<Collider>());return g;
    }
    static float Floor(float x,float z)
    {
        float startY=x>140?85:61;
        if(!ground.GetComponent<MeshCollider>().Raycast(new Ray(new Vector3(x,startY,z),Vector3.down),out var h,70))throw new InvalidOperationException("Missing cave floor "+x+"/"+z);
        return h.point.y;
    }
    static Light Light(Transform p,string name,Vector3 pos,Color color,float intensity,float range)
    {
        var g=new GameObject(name);g.transform.SetParent(p,false);g.transform.position=pos;var l=g.AddComponent<Light>();l.type=LightType.Point;l.color=color;l.intensity=intensity;l.range=range;l.shadows=LightShadows.None;return l;
    }

    static void Retexture()
    {
        var source=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/SecretCave/Reshaped/Ground_SecretCaveReshaped.asset");
        if(!source || source.subMeshCount!=2)throw new InvalidOperationException("Recovered reshape source missing.");
        var mesh=Object.Instantiate(source);var outer=source.GetTriangles(0);var inside=new List<int>(source.GetTriangles(1));var keep=new List<int>();var vertices=source.vertices;
        int count=0;
        // Only the existing rear hollow's inward-facing facets, no vertex motion or new small shell.
        for(int i=0;i<outer.Length;i+=3)
        {
            var a=ground.TransformPoint(vertices[outer[i]]);var b=ground.TransformPoint(vertices[outer[i+1]]);var c=ground.TransformPoint(vertices[outer[i+2]]);var p=(a+b+c)/3;
            var n=Vector3.Cross(b-a,c-a).normalized;var centre=new Vector3(125,57,p.z);
            bool rear=p.z>528 && p.z<555 && p.x>85 && p.x<160 && p.y<85 && p.y>30 && Vector3.Dot(n,(centre-p).normalized)>.05f;
            var target=rear?inside:keep;target.Add(outer[i]);target.Add(outer[i+1]);target.Add(outer[i+2]);if(rear)count++;
        }
        mesh.SetTriangles(keep,0);mesh.SetTriangles(inside,1);mesh=Store(mesh,"Ground_CaveSanctuary");
        ground.GetComponent<MeshFilter>().sharedMesh=mesh;var col=ground.GetComponent<MeshCollider>();col.sharedMesh=null;col.sharedMesh=mesh;
        ground.GetComponent<Renderer>().sharedMaterials=new[]{AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_Ground.mat"),rock};
        log.AppendLine("Recovered rounded island mesh retained exactly; "+count+" existing rear interior faces reassigned to rock. Both-sided cave material closes backface sky leaks.");
    }

    static List<Vector2> Hull(IEnumerable<Vector2> points)
    {
        var p=points.Distinct().OrderBy(v=>v.x).ThenBy(v=>v.y).ToArray();var h=new List<Vector2>();
        float Cross(Vector2 a,Vector2 b,Vector2 c)=>(b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
        foreach(var v in p){while(h.Count>=2&&Cross(h[h.Count-2],h[h.Count-1],v)<=0)h.RemoveAt(h.Count-1);h.Add(v);}int lower=h.Count;
        for(int i=p.Length-2;i>=0;i--){while(h.Count>lower&&Cross(h[h.Count-2],h[h.Count-1],p[i])<=0)h.RemoveAt(h.Count-1);h.Add(p[i]);}h.RemoveAt(h.Count-1);return h;
    }
    static List<Vector2> Clip(List<Vector2> input,Vector2 normal,float offset)
    {
        var output=new List<Vector2>(); if(input.Count==0)return output;var a=input[input.Count-1];float da=Vector2.Dot(a,normal)+offset;
        foreach(var b in input){float db=Vector2.Dot(b,normal)+offset;if((da>=0)!=(db>=0))output.Add(Vector2.LerpUnclamped(a,b,da/(da-db)));if(db>=0)output.Add(b);a=b;da=db;}return output;
    }
    static Mesh Prism(List<Vector2> polygon,float front,float back,Vector3 origin,string name)
    {
        var v=new List<Vector3>();var t=new List<int>();
        void Tri(Vector3 a,Vector3 b,Vector3 c){int n=v.Count;v.Add(a-origin);v.Add(b-origin);v.Add(c-origin);t.Add(n);t.Add(n+1);t.Add(n+2);}
        Vector3 P(Vector2 p,float z)=>new Vector3(p.x,p.y,z);
        var centre=new Vector2(polygon.Average(p=>p.x),polygon.Average(p=>p.y));
        bool bevel=name.StartsWith("Stone_");
        var face=polygon.Select(p=>bevel?Vector2.MoveTowards(p,centre,.16f):p).ToList();
        float edge=front+(bevel?.24f:0);
        for(int i=1;i+1<polygon.Count;i++){Tri(P(face[0],front),P(face[i+1],front),P(face[i],front));Tri(P(polygon[0],back),P(polygon[i],back),P(polygon[i+1],back));}
        for(int i=0;i<polygon.Count;i++){int j=(i+1)%polygon.Count;var a=polygon[i];var b=polygon[j];if(bevel){Tri(P(face[i],front),P(face[j],front),P(b,edge));Tri(P(face[i],front),P(b,edge),P(a,edge));}Tri(P(a,edge),P(b,edge),P(b,back));Tri(P(a,edge),P(b,back),P(a,back));}
        var m=new Mesh();m.SetVertices(v);m.SetTriangles(t,0);m.RecalculateNormals();m.RecalculateBounds();return Store(m,name);
    }
    static Renderer Band(Transform parent,string name,Vector3 world,int count,float height,bool vertical,Quaternion rotation)
    {
        var ids=RuneSequence.Band(count,library.glyphs.Count,RuneSequence.SeedFrom("CaveEpic/"+name),registry);
        var m=Store(RuneMeshBuilder.BuildBand(library,ids,height,.18f,vertical,name),name);
        var g=MeshObject(parent,name,m,rune,false);g.transform.position=world;g.transform.rotation=rotation;runes.Add(g.GetComponent<Renderer>());return g.GetComponent<Renderer>();
    }

    static void Door()
    {
        var d=root.Find("RuneDoor");var behaviour=d.GetComponent<SecretCaveDoor>();
        var room=root.Find("SecretRoom");
        foreach(var r in room.GetComponentsInChildren<Renderer>())if(r.name.Contains("Rune"))runes.Add(r);else if(r.name=="Crystal")inlays.Add(r);
        foreach(var l in room.GetComponentsInChildren<Light>())if(l.name=="RoomGlow")lights.Add(l);
        foreach(var name in new[]{"Frame","LeafLeft","LeafRight","FullStoneSeal","SealGlow"}){var old=d.Find(name);if(old)Object.DestroyImmediate(old.gameObject);}
        var jambs=root.Find("OriginalDoorJambs");if(jambs)Object.DestroyImmediate(jambs.gameObject);
        d.position=new Vector3(125,49,508.7f);d.rotation=Quaternion.identity;d.localScale=Vector3.one;
        var seal=Group(d,"FullStoneSeal");
        var original=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/SecretCave/Reshaped/CaveDoor_BeforeReshape.asset");var slab=ground.Find("cave_door");
        var points=original.vertices.Select(v=>{var p=slab.TransformPoint(v);return new Vector2(125.64f+(p.x-125.64f)*1.10f,58.52f+(p.y-58.52f)*1.12f);});
        var outline=Hull(points);var sections=new List<Transform>();var travel=new List<Vector3>();
        float[] levels={44,55.5f,62.5f,73};
        for(int side=0;side<2;side++)for(int row=0;row<3;row++)
        {
            var poly=Clip(outline,side==0?Vector2.left:Vector2.right,side==0?125.67f:-125.61f);
            poly=Clip(poly,Vector2.up,-levels[row]+.025f);poly=Clip(poly,Vector2.down,levels[row+1]+.025f);
            if(poly.Count<3)throw new InvalidOperationException("Empty full-size seal panel");
            var o=new Vector3(poly.Average(p=>p.x),poly.Average(p=>p.y),508.7f);
            string name="Stone_"+(side==0?"Left":"Right")+"_"+row;
            var m=Prism(poly,506.15f,511.55f,o,name);var g=MeshObject(seal,name,m,carved,true);g.transform.position=o;g.GetComponent<MeshCollider>().convex=true;
            sections.Add(g.transform);travel.Add(new Vector3(side==0?-22:22,(row-1)*.9f,1.8f));
            float x=side==0?121.5f:129.5f;float y=Mathf.Clamp((levels[row]+levels[row+1])/2,51.4f,67);
            Band(g.transform,"SealGlyphs_"+side+"_"+row,new Vector3(x,y,506.11f),3,1.05f,true,Quaternion.identity);
            inlays.Add(Box(g.transform,"EmeraldJoint",new Vector3(side==0?125.52f:125.76f,y,506.10f),new Vector3(.07f,Mathf.Min(5,levels[row+1]-levels[row]-1),.04f),AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/SecretCave/SecretCave_Emerald.mat")).GetComponent<Renderer>());
        }
        // A circular seal reads at the scale of the entire opening; every glyph rides its own stone.
        for(int i=0;i<24;i++)
        {
            float a=(i*15+7.5f)*Mathf.Deg2Rad;var p=new Vector3(125.64f+Mathf.Cos(a)*6.1f,59+Mathf.Sin(a)*6.1f,506.08f);
            int side=p.x<125.64f?0:1;int row=p.y<55.5f?0:p.y<62.5f?1:2;
            Band(sections[side*3+row],"SealRing_"+i,p,1,.72f,false,Quaternion.Euler(0,0,a*Mathf.Rad2Deg-90));
        }
        var dust=d.Find("Dust").GetComponent<ParticleSystem>();dust.transform.position=new Vector3(125.6f,58,505.9f);
        var shape=dust.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(25,19,.2f);var main=dust.main;main.maxParticles=128;
        lights.Add(Light(d,"SealGlow",new Vector3(125,59,503.5f),new Color(.25f,1,.65f),0,24));
        behaviour.Configure(null,null,0,runes.ToArray(),inlays.ToArray(),lights.ToArray(),dust,new Vector3(0,Floor(125,504.5f)+1.25f-49,-3.5f));
        behaviour.ConfigureStoneSections(sections.ToArray(),travel.ToArray());
        var so=new SerializedObject(behaviour);so.FindProperty("glowSeconds").floatValue=2.8f;so.FindProperty("slideStart").floatValue=1.8f;so.FindProperty("slideSeconds").floatValue=6.4f;so.FindProperty("glowLightIntensity").floatValue=4.5f;so.FindProperty("interactRange").floatValue=4;so.ApplyModifiedPropertiesWithoutUndo();
        behaviour.Snap(false);EditorUtility.SetDirty(behaviour);
        slab.GetComponent<Renderer>().enabled=false;slab.GetComponent<MeshCollider>().enabled=false;
        log.AppendLine("Replaced miniature frame and cutout with six sections derived from the complete imported slab silhouette, expanded 10/12% into rock. Full opening 8.2s; 22m lateral travel. Imported slab retained disabled for recovery.");
    }

    static Bounds Bounds(GameObject g)
    {
        var rs=g.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;for(int i=1;i<rs.Length;i++)b.Encapsulate(rs[i].bounds);return b;
    }
    static GameObject Prefab(Transform parent,string path,string name,Vector3 position,float targetHeight,Material mat,float yaw,bool collider=true)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!prefab)throw new InvalidOperationException("Missing library prefab "+path);
        var g=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);g.name=name;g.transform.rotation=Quaternion.Euler(0,yaw,0);g.transform.position=position;
        var b=Bounds(g);g.transform.localScale*=targetHeight/b.size.y;b=Bounds(g);g.transform.position+=new Vector3(position.x-b.center.x,position.y-b.min.y,position.z-b.center.z);
        foreach(var r in g.GetComponentsInChildren<Renderer>())r.sharedMaterials=r.sharedMaterials.Select(_=>mat).ToArray();
        if(!collider)foreach(var c in g.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
        if(collider)foreach(var mf in g.GetComponentsInChildren<MeshFilter>())if(mf.sharedMesh){var c=mf.GetComponent<MeshCollider>();if(!c)c=mf.gameObject.AddComponent<MeshCollider>();c.sharedMesh=mf.sharedMesh;c.enabled=true;}
        return g;
    }
    static void Sanctuary()
    {
        var s=Group(root,"Sanctuary");
        // Close the unsealed rear junction at its original broad cross section, not a narrow inner tube.
        var centre=new Vector3(125,57,532);var boundary=new List<Vector2>();bool old=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=true;
        try{for(int i=0;i<48;i++){float a=i*Mathf.PI*2/48;var dir=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);if(!ground.GetComponent<MeshCollider>().Raycast(new Ray(centre,dir),out var h,55))throw new InvalidOperationException("Rear junction has no measured rim at "+i);var p=h.point+dir*.65f;boundary.Add(new Vector2(p.x,p.y));}}
        finally{Physics.queriesHitBackfaces=old;}
        var rear=Prism(Hull(boundary),531.7f,534.4f,centre,"RearJunctionRock");var wall=MeshObject(s,"RearJunctionRock",rear,rock,true);wall.transform.position=centre;
        // Six columns flank the altar and leave the centre aisle and both altar approaches clear.
        foreach(float x in new[]{119f,132f})foreach(float z in new[]{515.8f,523.2f,528.8f})
        {
            float y=Floor(x,z);var p=Prefab(s,Kit+"Environment/ST_Env_Pillar_01.prefab","SanctuaryPillar_"+x+"_"+z,new Vector3(x,y-.12f,z),6.8f,carved,x<125?12:-12);
            Band(p.transform,"PillarRunes_"+x+"_"+z,new Vector3(x,y+3.5f,z-.72f),4,.62f,true,Quaternion.identity);
            if(z<528)Brazier(s,new Vector3(x+(x<125?1.7f:-1.7f),Floor(x+(x<125?1.7f:-1.7f),z),z-1),"Brazier_"+x+"_"+z);
        }
        // Existing small altar is deliberately left where it was; no speculative quest or reward.
        Light(s,"AltarSoftFill",new Vector3(125,54,519),new Color(.45f,.95f,.8f),14.0f,15);
        Light(s,"VaultFill",new Vector3(125,62,524),new Color(.43f,.60f,.68f),18.0f,22);
        for(int i=0;i<7;i++)
        {
            float x=113+i*4;float z=530.1f;float y=Floor(x,z);
            Prefab(s,RockKit+"SM_Env_Rock_0"+(i%3+1)+".prefab","RearRubble_"+i,new Vector3(x,y-.3f,z),1.2f+(i%3)*.48f,rock,i*53);
        }
        Band(s,"RearSanctumInscription",new Vector3(125,58,531.60f),12,.85f,false,Quaternion.identity);
        // Low worn stones and runes fitted individually to the original sloping floor.
        foreach(float z in new[]{513.5f,516f,522f,525f,528f})foreach(float x in new[]{123.5f,126.5f})
        {
            float y=Floor(x,z);var r=Band(s,"FloorGlyph_"+x+"_"+z,new Vector3(x,y+.04f,z),1,.5f,false,Quaternion.Euler(90,0,0));
            var m=Object.Instantiate(r.GetComponent<MeshFilter>().sharedMesh);var v=m.vertices;
            for(int i=0;i<v.Length;i++){var p=r.transform.TransformPoint(v[i]);p.y=Floor(p.x,p.z)+.045f;v[i]=r.transform.InverseTransformPoint(p);}m.vertices=v;m.RecalculateBounds();m.RecalculateNormals();r.GetComponent<MeshFilter>().sharedMesh=Store(m,"Fitted_"+r.name);
        }
        log.AppendLine("Sanctuary: six existing Synty temple pillars; four steady braziers, 7 rock clusters, fitted floor glyphs, full-width rear rock closure at z532. Original altar preserved. Every prop fitted by renderer bounds to original sloped floor.");
        // Newly added runes join the same non-pulsing door timeline.
        var d=root.Find("RuneDoor").GetComponent<SecretCaveDoor>();var so=new SerializedObject(d);var array=so.FindProperty("runeRenderers");array.arraySize=runes.Count;for(int i=0;i<runes.Count;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=runes[i];so.ApplyModifiedPropertiesWithoutUndo();d.Snap(false);
    }
    static void Brazier(Transform parent,Vector3 p,string name)
    {
        var g=new GameObject(name).transform;g.SetParent(parent,false);g.position=p;
        Prefab(g,Kit+"Props/ST_Prop_Torch_01.prefab","LibraryTorch",p,1.65f,bronze,0);
        var flame=new GameObject("Flame");flame.transform.SetParent(g,false);flame.transform.position=p+Vector3.up*1.28f;
        flame.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/Temple/Meshes/P3b_FlameCards.asset");
        flame.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Temple/Braziers/P3b_FlameCard.mat");
        Light(g,"SteadyWarmLight",p+Vector3.up*2.0f,new Color(1,.53f,.20f),28f,13);
        int index=name.Contains("119")?(name.Contains("515")?0:1):(name.Contains("515")?2:3);
        foreach(var m in new[]{rock,carved}){m.SetVector("_Fire"+index,new Vector4(p.x,p.y+1.8f,p.z,1));EditorUtility.SetDirty(m);}
    }
    static void Entrance()
    {
        var p=Group(root,"EntranceRocks");var rng=new System.Random(1116);
        // Stones cover the abrupt polygon/material boundary without obstructing the centre route.
        for(int i=0;i<18;i++)
        {
            float x=177+(i%6)*2.1f;float z=(i/6==0?493.2f:i/6==1?506.0f:495.2f)+(float)rng.NextDouble();
            float y=Floor(x,z);float h=1.2f+(float)rng.NextDouble()*1.8f;
            Prefab(p,RockKit+"SM_Env_Rock_0"+(i%5+1)+".prefab","MouthRock_"+i,new Vector3(x,y-.35f,z),h,i%3==0?rock:moss,i*71);
        }
        for(int i=0;i<6;i++)
        {
            float x=164+i*3;float z=i%2==0?493:506;
            Prefab(p,RockKit+"SM_Env_Rock_0"+(i%3+1)+".prefab","InnerRock_"+i,new Vector3(x,Floor(x,z)-.3f,z),1.3f,rock,i*87);
        }
        log.AppendLine("Entrance: 24 existing library rocks with matching triplanar scale and moss; cave shader fades moss across 15m. Central route left open.");
    }

    public static string Capture()
    {
        HubShots.OutputDir=CaveEpicAudit.Report;HubShots.OutlineOff=false;var b=new StringBuilder();
        b.AppendLine(HubShots.Shoot("after-door",new Vector3(126,54,493),new Vector3(125,58,509),75,1200,800));
        b.AppendLine(HubShots.Shoot("after-room",new Vector3(125,54,512),new Vector3(125,55,526),78,1200,800));
        b.AppendLine(HubShots.Shoot("after-mouth",new Vector3(195,74,499),new Vector3(166,66,499),72,1200,800));
        b.AppendLine(HubShots.Shoot("altar",new Vector3(128,52,515),new Vector3(125,51,520),65,1200,800));return b.ToString();
    }
}
