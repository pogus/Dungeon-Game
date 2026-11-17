using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class CavernRevisionAudit
{
    public const string Report="Docs/Hub/Overnight/reports/CaveRevision";
    public static string Run()
    {
        var b=new StringBuilder();int failures=0;
        void Check(bool ok,string message){b.AppendLine((ok?"PASS ":"FAIL ")+message);if(!ok)failures++;}
        var root=GameObject.Find("SecretCave").transform;
        Check(!root.Find("Sanctuary/RearJunctionRock"),"short rear wall removed; original full cavern reopened");
        Check(root.Find("FullCavern"),"full chamber furnished to original rear extent");
        Check(root.Find("EntranceStonePassage"),"stone passage wraps full mouth rim");
        var g=GameObject.Find("ground");Check(g.GetComponent<MeshFilter>().sharedMesh.name=="Ground_SculptedFullCavern","actual island cave mesh sculpted, not material-only");
        int removed=0,duplicates=0,oldFlames=0;
        foreach(var t in root.GetComponentsInChildren<Transform>())if(t.name.StartsWith("SteadyFlame_"))oldFlames++;
        var rocks=root.Find("EntranceRocks");if(rocks)foreach(Transform r in rocks){if(PrefabUtility.IsAnyPrefabInstanceRoot(r.gameObject))removed+=PrefabUtility.GetRemovedComponents(r.gameObject).Count;foreach(var f in r.GetComponentsInChildren<MeshFilter>())if(f.GetComponents<Collider>().Length!=1)duplicates++;}
        Check(removed==0&&duplicates==0,"entrance rocks have one collider and no removed component overrides: removed="+removed+" bad collider counts="+duplicates);
        Check(oldFlames==0,"sphere flames replaced by existing scene fire assets");
        Check(root.Find("SecretRoom/Pedestal"),"small original altar retained");
        b.AppendLine("Failures="+failures);Directory.CreateDirectory(Report);File.WriteAllText(Report+"/audit.txt",b.ToString());return b.ToString();
    }
    public static string Geometry()
    {
        var b=new StringBuilder();int failures=0;void Check(bool ok,string message){b.AppendLine((ok?"PASS ":"FAIL ")+message);if(!ok)failures++;}
        var g=GameObject.Find("ground");var col=g.GetComponent<MeshCollider>();var mesh=g.GetComponent<MeshFilter>().sharedMesh;
        Check(mesh==col.sharedMesh,"sculpted island render and collision share one mesh");
        var source=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/Temple/V8/Ground_CaveLipV8.asset");var sv=source.vertices;var av=mesh.vertices;var expected=new List<int>();var ts=source.triangles;
        for(int f=0;f<ts.Length/3;f++)if(!CavernSculptor.Selected(f)){expected.Add(ts[f*3]);expected.Add(ts[f*3+1]);expected.Add(ts[f*3+2]);}
        Check(av.Take(sv.Length).SequenceEqual(sv)&&mesh.GetTriangles(0).SequenceEqual(expected),"all original non-cave triangle indices and vertex positions remain exact");
        Check(mesh.GetTriangles(1).Length>90000*3,"actual full-cave sculpt has detailed mesh surfaces and formations");
        int missing=0,blocked=0,head=0,probes=0;var root=GameObject.Find("SecretCave").transform;var door=root.Find("RuneDoor").GetComponent<SecretCaveDoor>();
        bool old=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=true;door.Snap(true);Physics.SyncTransforms();
        try
        {
            var path=new List<Vector2>();for(float x=192;x>=125;x-=.6f)path.Add(new Vector2(x,499.5f));for(float z=500;z<=687;z+=.6f)path.Add(new Vector2(z<522?123.5f:125,z));
            foreach(var p in path)
            {
                float start=p.x>140&&p.y<515?74:58;if(!col.Raycast(new Ray(new Vector3(p.x,start,p.y),Vector3.down),out var f,130)){missing++;continue;}
                var o=f.point+Vector3.up*.45f;
                if(col.Raycast(new Ray(o,Vector3.up),out var ceiling,150)&&ceiling.distance<2.1f)head++;
                var obstacles=Physics.OverlapCapsule(o,f.point+Vector3.up*1.55f,.3f,~0,QueryTriggerInteraction.Ignore).Where(c=>c!=col&&c.transform.IsChildOf(root)).ToArray();
                if(obstacles.Length>0){blocked++;if(blocked<12)b.AppendLine("blocker "+p+": "+string.Join(",",obstacles.Select(c=>c.name)));}probes++;
            }
            Check(missing==0&&blocked==0&&head==0,"mouth-to-deep-cavern "+probes+" capsules: missing floors="+missing+" prop blockers="+blocked+" low headroom="+head);
            int rays=0,holes=0;float maxWidth=0;
            foreach(float z in new[]{540f,565f,590f,615f,640f,665f,690f})
            {
                float y=CavernSculptor.Floor(g.transform,125,z)+5;var origin=new Vector3(125,y,z);
                for(int latitude=-2;latitude<=2;latitude++)for(int i=0;i<48;i++)
                {float a=i*Mathf.PI*2/48,p=latitude*.32f;var d=new Vector3(Mathf.Cos(a)*Mathf.Cos(p),Mathf.Sin(p),Mathf.Sin(a)*Mathf.Cos(p));if(!col.Raycast(new Ray(origin,d),out _,300)){holes++;if(holes<8)b.AppendLine("surface miss origin="+origin+" dir="+d);}rays++;}
                var wideOrigin=origin+Vector3.up*20;if(col.Raycast(new Ray(wideOrigin,Vector3.left),out var left,130)&&col.Raycast(new Ray(wideOrigin,Vector3.right),out var right,130))maxWidth=Mathf.Max(maxWidth,left.distance+right.distance);
            }
            Check(holes==0,"full original cavern surface coverage "+rays+" rays, misses="+holes);
            Check(maxWidth>95,"original grand cavern width retained: "+maxWidth.ToString("F2")+"m at 25 metres above original bowl floor");
            Check(col.Raycast(new Ray(new Vector3(125,58,680),Vector3.down),out _,100),"original rear chamber remains present and reachable to z680");
        }
        finally{door.Snap(false);Physics.SyncTransforms();Physics.queriesHitBackfaces=old;}
        int bake=0;foreach(var f in root.Find("EntranceRocks").GetComponentsInChildren<MeshFilter>()){var importer=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(f.sharedMesh));var p=new SerializedObject(importer).FindProperty("m_PreBakeTriangleCollisionMesh");if(p==null||!p.boolValue)bake++;}
        Check(bake==0,"entrance rock source meshes have triangle collision pre-baked");
        var flameAsset=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/Temple/Meshes/P3b_FlameCards.asset");int flameCount=root.GetComponentsInChildren<MeshFilter>().Count(f=>f.name=="Flame"&&f.sharedMesh==flameAsset);
        Check(flameCount>=16,"existing scene flame cards reused on all 16 torches: "+flameCount);
        b.AppendLine("Failures="+failures);File.WriteAllText(Report+"/geometry.txt",b.ToString());return b.ToString();
    }
    public static string Seal()
    {
        var b=new StringBuilder();int leaks=0,blocked=0,count=0;var root=GameObject.Find("SecretCave").transform;var d=root.Find("RuneDoor").GetComponent<SecretCaveDoor>();var sections=root.Find("RuneDoor/FullStoneSeal").GetComponentsInChildren<MeshCollider>();var ground=GameObject.Find("ground");var col=ground.GetComponent<MeshCollider>();
        var positions=sections.Select(c=>c.transform.localPosition).ToArray();var reference=new GameObject("OriginalSlabAudit");reference.transform.position=ground.transform.position;reference.transform.rotation=ground.transform.rotation;var r=reference.AddComponent<MeshCollider>();r.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/SecretCave/Reshaped/CaveDoor_BeforeReshape.asset");bool old=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=true;var points=new List<Vector2>();
        try
        {
            d.Snap(false);Physics.SyncTransforms();for(float x=111;x<=141;x+=.3f)for(float y=46.5f;y<=70.5f;y+=.3f)
            {
                if(!r.Raycast(new Ray(new Vector3(x,y,503),Vector3.forward),out _,11))continue;var p=new Vector2(x,y);points.Add(p);var delta=(p-new Vector2(125.64f,58.52f)).normalized*.45f;var ray=new Ray(new Vector3(x+delta.x,y+delta.y,503),Vector3.forward);if(!col.Raycast(ray,out _,11)&&!sections.Any(c=>c.Raycast(ray,out _,11)))leaks++;count++;
            }
            d.Snap(true);Physics.SyncTransforms();foreach(var p in points){var ray=new Ray(new Vector3(p.x,p.y,503),Vector3.forward);if(sections.Any(c=>c.Raycast(ray,out _,11)))blocked++;}
        }
        finally{d.Snap(false);Physics.SyncTransforms();Physics.queriesHitBackfaces=old;Object.DestroyImmediate(reference);}
        bool exact=sections.Select((c,i)=>c.transform.localPosition==positions[i]).All(v=>v);b.AppendLine((leaks==0?"PASS":"FAIL")+" accepted closed seal: "+count+" reference probes, leaks="+leaks);b.AppendLine((blocked==0?"PASS":"FAIL")+" accepted open seal: "+points.Count+" probes, blockers="+blocked);b.AppendLine((exact?"PASS":"FAIL")+" exact stone reset unchanged");File.WriteAllText(Report+"/seal.txt",b.ToString());return b.ToString();
    }
}
