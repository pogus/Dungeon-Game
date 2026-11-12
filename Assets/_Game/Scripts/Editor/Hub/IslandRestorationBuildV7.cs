#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class IslandRestorationBuildV7
{
    const string Folder = "Assets/_Game/Art/Hub/Temple/V7";
    static GameObject Child(Transform parent, string name)
    { var old = parent.Find(name); if (old) return old.gameObject; var g = new GameObject(name); g.transform.SetParent(parent, false); return g; }
    static UnityEngine.Mesh Save(UnityEngine.Mesh mesh, string name)
    {
        string path = Folder + "/" + name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (!old) { mesh.name = name; AssetDatabase.CreateAsset(mesh, path); return mesh; }
        old.Clear(); old.indexFormat = mesh.indexFormat; old.vertices = mesh.vertices; old.normals = mesh.normals; old.uv = mesh.uv; old.uv2 = mesh.uv2;
        var uv1 = new List<Vector4>(); mesh.GetUVs(1, uv1); if (uv1.Count > 0) old.SetUVs(1, uv1);
        old.triangles = mesh.triangles; old.bounds = mesh.bounds; EditorUtility.SetDirty(old); Object.DestroyImmediate(mesh); return old;
    }
    static Material Material(string name, string shader)
    {
        var path = Folder + "/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); } else m.shader = Shader.Find(shader);
        EditorUtility.SetDirty(m); return m;
    }
    static Renderer Geometry(GameObject g, UnityEngine.Mesh mesh, Material material)
    {
        var filter = g.GetComponent<MeshFilter>(); if (!filter) filter = g.AddComponent<MeshFilter>(); filter.sharedMesh = mesh;
        var r = g.GetComponent<MeshRenderer>(); if (!r) r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return r;
    }
    static UnityEngine.Mesh TwinMesh()
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var slots = new List<Vector2>(); var tri = new List<int>();
        for (int eye = 0; eye < 2; eye++) for (int plane = 0; plane < 2; plane++)
        {
            int n = v.Count; v.AddRange(new[] { new Vector3(-.35f,0,0), new Vector3(.35f,0,0), new Vector3(.35f,0,1), new Vector3(-.35f,0,1) });
            uv.AddRange(new[] { new Vector2(-1,0),new Vector2(1,0),new Vector2(1,1),new Vector2(-1,1) });
            for (int k = 0; k < 4; k++) slots.Add(new Vector2(eye,plane)); tri.AddRange(new[] {n,n+1,n+2,n,n+2,n+3});
        }
        var mesh = new UnityEngine.Mesh(); mesh.SetVertices(v); mesh.SetUVs(0,uv); mesh.SetUVs(1,slots); mesh.SetTriangles(tri,0);
        mesh.bounds = new Bounds(new Vector3(0,112,31.5f),Vector3.one*180); return mesh;
    }
    static UnityEngine.Mesh Gem()
    {
        var v = new List<Vector3>(); var tri = new List<int>();
        void Face(Vector3 a,Vector3 b,Vector3 c){int n=v.Count;v.Add(a);v.Add(c);v.Add(b);tri.Add(n);tri.Add(n+1);tri.Add(n+2);}
        Vector3 Point(int i,float radius,float y){float a=i*Mathf.PI/4;return new Vector3(Mathf.Cos(a)*radius,y,Mathf.Sin(a)*radius);}
        for(int i=0;i<8;i++)
        {
            var a=Point(i,5,0);var b=Point(i+1,5,0);var c=Point(i,3.4f,4);var d=Point(i+1,3.4f,4);var e=Point(i,2.2f,5.6f);var f=Point(i+1,2.2f,5.6f);
            Face(Vector3.down*6,a,b);Face(a,c,d);Face(a,d,b);Face(c,e,f);Face(c,f,d);Face(Vector3.up*5.6f,f,e);
        }
        var mesh=new UnityEngine.Mesh();mesh.SetVertices(v);mesh.SetTriangles(tri,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    public static string Build()
    {
        if(EditorApplication.isPlaying)throw new System.Exception("Stop Play first");
        var c=TempleAwakeningP6Build.Controller;var fin=c.finale; fin.SetState(0,0); c.SetState(1,0);
        // The old demonstration remains archived in place; only its focus glow is reused at low strength.
        foreach(Transform tr in fin.transform)if(tr.name.StartsWith("Ribbon_")||tr.name=="SkyBeam"||tr.name=="Crown")tr.gameObject.SetActive(false);
        var root=Child(fin.transform,"V7_IslandRestoration");var effect=root.GetComponent<IslandRestorationV7>();if(!effect)effect=root.AddComponent<IslandRestorationV7>();
        effect.finale=fin;effect.focus=new Vector3(0,112,31.5f);effect.focusGlow=fin.focusGlow;
        if(effect.focusGlow)effect.focusGlow.transform.position=c.transform.TransformPoint(effect.focus);
        fin.duration=54;fin.restoration=effect;var heads=new List<int>();var pillars=new List<int>();
        effect.faceAxes=new Vector3[6];effect.eyePoints=new Vector3[12];effect.twinEyeRenderers=new Renderer[6];
        var twin=Save(TwinMesh(),"TwinEyes");var beamMaterial=Material("TwinEyes","Reliquary/Hub/TwinEyeBeamV7");
        for(int i=0;i<6;i++)
        {
            var h=c.headStates.heads[i];var head=h.eyes.transform.parent;
            for(int p=0;p<c.parts.Length;p++)if(c.parts[p].tr==head)heads.Add(p);
            var eyeMesh=h.eyes.GetComponent<MeshFilter>().sharedMesh;Vector3 left=Vector3.zero,right=Vector3.zero,normal=Vector3.zero;int nl=0,nr=0;
            foreach(var p in eyeMesh.vertices){if(p.x<eyeMesh.bounds.center.x){left+=p;nl++;}else{right+=p;nr++;}}
            foreach(var n in eyeMesh.normals)normal+=n;
            if(normal.sqrMagnitude<.01f)normal=Vector3.back;
            effect.faceAxes[i]=head.InverseTransformDirection(h.eyes.transform.TransformDirection(normal.normalized));
            effect.eyePoints[i*2]=head.InverseTransformPoint(h.eyes.transform.TransformPoint(left/Mathf.Max(1,nl)));
            effect.eyePoints[i*2+1]=head.InverseTransformPoint(h.eyes.transform.TransformPoint(right/Mathf.Max(1,nr)));
            effect.twinEyeRenderers[i]=Geometry(Child(root.transform,"TwinEyes_"+i),twin,beamMaterial);
        }
        if(heads.Count!=6)throw new System.Exception("Could not map all six actual head transforms");
        for(int p=0;p<c.parts.Length;p++)if(c.parts[p].kind==TempleAwakeningP6.Kind.RingPillar)pillars.Add(p);
        effect.headParts=heads.ToArray();effect.pillarParts=pillars.ToArray();effect.pillarScales=new Vector3[pillars.Count];
        for(int i=0;i<pillars.Count;i++)effect.pillarScales[i]=c.parts[pillars[i]].tr.localScale;
        var gem=Child(root.transform,"MasterDiamond");effect.diamond=gem.transform;
        effect.diamondRenderer=Geometry(gem,Save(Gem(),"MasterDiamond"),Material("MasterDiamond","Reliquary/Hub/MasterDiamondV7"));
        var ground=GameObject.Find("ground").GetComponent<Collider>();effect.groundTargets=new Vector3[6];effect.reflections=new Transform[6];effect.reflectionRenderers=new Renderer[6];
        var ribbon=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>("Assets/_Game/Art/Hub/Temple/V6/V6_Ribbon.asset");
        var reflectionMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Temple/V6/V6_FinaleRibbon.mat");
        for(int i=0;i<6;i++)
        {
            var point=Vector3.zero;bool found=false;
            for(int radius=70;radius<=120&&!found;radius+=10)
            {
                float angle=i*Mathf.PI/3;var origin=new Vector3(120+Mathf.Sin(angle)*radius,350,320+Mathf.Cos(angle)*radius);
                if(ground.Raycast(new Ray(origin,Vector3.down),out var hit,600)&&(!SurfaceWaterVolume.Find(hit.point,out var water)||hit.point.y>water+.4f)){point=hit.point+hit.normal*.1f;found=true;}
            }
            if(!found)throw new System.Exception("No dry ground for reflected beam "+i);
            effect.groundTargets[i]=c.transform.InverseTransformPoint(point);var g=Child(root.transform,"ReflectedColour_"+i);
            effect.reflections[i]=g.transform;effect.reflectionRenderers[i]=Geometry(g,ribbon,reflectionMaterial);
        }
        var lib=AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset");var sequence=RuneSequence.Band(1000,lib.Count,1177);
        var batches=new TempleFrontA4.MB[6];for(int i=0;i<6;i++)batches[i]=new TempleFrontA4.MB(1);
        var origins=new List<Vector3>();var colours=new List<int>();int glyph=0;
        for(float x=-70;x<=290;x+=14)for(float z=200;z<=450;z+=14)
        {
            if(!ground.Raycast(new Ray(new Vector3(x,350,z),Vector3.down),out var hit,600))continue;
            if(SurfaceWaterVolume.Find(hit.point,out float water)&&hit.point.y<water+.3f)continue;
            float angle=Mathf.Atan2(x-120,z-320);int zone=Mathf.FloorToInt(Mathf.Repeat(angle*Mathf.Rad2Deg+30,360)/60);
            var local=c.transform.InverseTransformPoint(hit.point+hit.normal*.08f);var rotation=Quaternion.Inverse(c.transform.rotation)*Quaternion.FromToRotation(Vector3.back,hit.normal);
            float arrival=32+Mathf.Clamp01(Vector3.Distance(hit.point,c.transform.TransformPoint(effect.groundTargets[zone]))/200)*8;
            batches[zone].Glyph(0,lib,sequence[glyph++%sequence.Length],Matrix4x4.TRS(local,rotation,Vector3.one),hit.point.y>90?4:2.8f,arrival);
            origins.Add(local);colours.Add(zone);
        }
        effect.islandRunes=new Renderer[6];int rejectedGlyphs=0;
        for(int i=0;i<6;i++)
        {
            var material=Material("RestorationRunes_"+i,"Reliquary/Hub/RestorationRunesV7");material.SetTexture("_RuneMap",lib.atlas);
            var mesh=batches[i].ToMesh();var vertices=mesh.vertices;var normals=mesh.normals;var sourceUV=mesh.uv;var sourceArrival=mesh.uv2;
            var fitted=new List<Vector3>();var fittedNormals=new List<Vector3>();var fittedUV=new List<Vector2>();var fittedArrival=new List<Vector2>();var indices=new List<int>();
            for(int q=0;q<vertices.Length;q+=4)
            {
                bool valid=true;var corners=new Vector3[4];var cornerNormals=new Vector3[4];
                for(int j=0;j<4;j++)
                {
                    int k=q+j;var n=c.transform.TransformDirection(normals[k]);var world=c.transform.TransformPoint(vertices[k]);
                    if(!ground.Raycast(new Ray(world+n*6,-n),out var contact,12)){valid=false;break;}
                    corners[j]=c.transform.InverseTransformPoint(contact.point+contact.normal*.06f);
                    cornerNormals[j]=c.transform.InverseTransformDirection(contact.normal);
                }
                // A glyph crossing a sharp ridge or unsupported edge would clip or hover. Leave that spot bare.
                if(valid)for(int j=1;j<4;j++)if(Vector3.Dot(cornerNormals[0],cornerNormals[j])<.8f)valid=false;
                if(!valid){rejectedGlyphs++;continue;}
                int start=fitted.Count;
                for(int j=0;j<4;j++){fitted.Add(corners[j]);fittedNormals.Add(cornerNormals[j]);fittedUV.Add(sourceUV[q+j]);fittedArrival.Add(sourceArrival[q+j]);}
                indices.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
            }
            mesh.Clear();mesh.SetVertices(fitted);mesh.SetNormals(fittedNormals);mesh.SetUVs(0,fittedUV);mesh.SetUVs(1,fittedArrival);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
            effect.islandRunes[i]=Geometry(Child(root.transform,"IslandRunes_"+i),Save(mesh,"IslandRunes_"+i),material);
        }
        var dustRoot=Child(root.transform,"RisingSpiritDust");var dust=dustRoot.GetComponent<ParticleSystem>();if(!dust)dust=dustRoot.AddComponent<ParticleSystem>();
        dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);var main=dust.main;main.playOnAwake=false;main.loop=false;main.maxParticles=128;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startSpeed=0;
        var emission=dust.emission;emission.enabled=false;dust.GetComponent<ParticleSystemRenderer>().sharedMaterial=c.particles.GetComponent<ParticleSystemRenderer>().sharedMaterial;
        effect.dust=dust;int count=Mathf.Min(128,origins.Count);effect.dustOrigins=new Vector3[count];effect.dustColours=new int[count];
        for(int i=0;i<count;i++){int index=i*origins.Count/count;effect.dustOrigins[i]=origins[index];effect.dustColours[i]=colours[index];}
        EditorUtility.SetDirty(effect);EditorUtility.SetDirty(fin);c.SetState(0,0);fin.SetState(0,0);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        var report="54s restoration built: 6 heads, "+pillars.Count+" pillars, 12 eye-origin rays in 6 draws, 6 reflected rays, "+(glyph-rejectedGlyphs)+" terrain/mountain glyphs ("+rejectedGlyphs+" unsupported/sharp-ridge placements omitted), "+count+" dust particles. Approx added draws=21; original emerald=144 vertices.";
        File.WriteAllText("Docs/Hub/Overnight/reports/V7/restoration_build.txt",report);return report;
    }
}
#endif
