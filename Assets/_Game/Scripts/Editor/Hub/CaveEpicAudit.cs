using System.IO;
using System.Text;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class CaveEpicAudit
{
    public const string Report = "Docs/Hub/Overnight/reports/CaveEpic";
    [MenuItem("Tools/Reliquary/Secret Cave/Epic cave audit")]
    public static void Menu() => Debug.Log(Run());
    public static string Run()
    {
        var b = new StringBuilder(); int failures = 0;
        void Check(bool ok, string message) { b.AppendLine((ok ? "PASS " : "FAIL ") + message); if (!ok) failures++; }
        var root = GameObject.Find("SecretCave");
        var seal = root ? root.transform.Find("RuneDoor/FullStoneSeal") : null;
        Check(seal, "full-size stone seal replaces miniature door");
        if (seal)
        {
            var bounds = new Bounds(); bool first = true;
            foreach (var r in seal.GetComponentsInChildren<Renderer>()) { if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds); }
            Check(bounds.size.x >= 27 && bounds.size.y >= 21, "original slab scale retained: " + bounds.size);
            Check(seal.GetComponentsInChildren<MeshCollider>().Length == 6, "six moving stone sections have matching mesh colliders");
        }
        Check(root && !root.transform.Find("OriginalDoorJambs"), "miniature jambs removed");
        Check(root && root.transform.Find("Sanctuary"), "sanctuary dressing exists");
        Check(root && root.transform.Find("EntranceRocks"), "natural entrance rock transition exists");
        Check(root && root.transform.Find("SecretRoom/Pedestal"), "existing altar preserved");
        var ground = GameObject.Find("ground");
        if (ground)
        {
            Check(ground.GetComponent<MeshFilter>().sharedMesh == ground.GetComponent<MeshCollider>().sharedMesh, "ground render and collision use same versioned mesh");
            var d = ground.transform.Find("cave_door");
            Check(d && !d.GetComponent<Renderer>().enabled && !d.GetComponent<MeshCollider>().enabled, "retired cutout slab cannot obstruct full opening");
        }
        b.AppendLine("Failures=" + failures);
        Directory.CreateDirectory(Report); File.WriteAllText(Report + "/audit.txt", b.ToString());
        return b.ToString();
    }

    public static string Geometry()
    {
        var b=new StringBuilder();int failures=0;
        void Check(bool ok,string message){b.AppendLine((ok?"PASS ":"FAIL ")+message);if(!ok)failures++;}
        var ground=GameObject.Find("ground");var col=ground.GetComponent<MeshCollider>();
        var root=GameObject.Find("SecretCave");var door=root.transform.Find("RuneDoor").GetComponent<SecretCaveDoor>();
        var sections=root.transform.Find("RuneDoor/FullStoneSeal").GetComponentsInChildren<MeshCollider>();
        var originals=sections.Select(c=>c.transform.localPosition).ToArray();
        var mesh=col.sharedMesh;var source=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/SecretCave/Reshaped/Ground_SecretCaveReshaped.asset");
        Check(mesh.vertices.SequenceEqual(source.vertices),"all recovered island/cave vertex positions preserved exactly");
        string Key(int a,int c,int d)=>a+"/"+c+"/"+d;
        var expected=source.triangles;var actual=mesh.triangles;
        var counts=new System.Collections.Generic.Dictionary<string,int>();
        for(int i=0;i<expected.Length;i+=3){string k=Key(expected[i],expected[i+1],expected[i+2]);counts[k]=counts.ContainsKey(k)?counts[k]+1:1;}
        for(int i=0;i<actual.Length;i+=3){string k=Key(actual[i],actual[i+1],actual[i+2]);if(counts.ContainsKey(k))counts[k]--;else counts[k]=-1;}
        Check(counts.Values.All(n=>n==0),"all recovered island triangles retained exactly; only material assignments differ");
        int closed=0,leaks=0,openHits=0;bool old=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=true;
        try
        {
            door.Snap(false);Physics.SyncTransforms();
            var points=new System.Collections.Generic.List<Vector3>();
            var originalSlab=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/SecretCave/Reshaped/CaveDoor_BeforeReshape.asset");
            var reference=new GameObject("CaveAuditReference");reference.transform.position=ground.transform.position;reference.transform.rotation=ground.transform.rotation;reference.transform.localScale=ground.transform.lossyScale;
            var referenceCollider=reference.AddComponent<MeshCollider>();referenceCollider.sharedMesh=originalSlab;
            // The side of this junction opens into the existing east-west tunnel. Its distant
            // wall is NOT the portal rim. Use the unmodified imported slab as the independent
            // full-size footprint, including samples extended 0.45m beyond that original outline.
            try
            {
                for(float x=111;x<=141;x+=.3f)for(float y=46.5f;y<=70.5f;y+=.3f)
                {
                    var originalRay=new Ray(new Vector3(x,y,503),Vector3.forward);
                    if(!referenceCollider.Raycast(originalRay,out _,11))continue;
                    var delta=new Vector2(x-125.64f,y-58.52f).normalized*.45f;
                    var p=new Vector3(x+delta.x,y+delta.y,508.8f);var ray=new Ray(new Vector3(p.x,p.y,503),Vector3.forward);
                    bool hit=col.Raycast(ray,out _,11)||sections.Any(c=>c.Raycast(ray,out _,11));
                    if(!hit){leaks++;if(leaks<12)b.AppendLine("closed leak at "+p);}closed++;
                    points.Add(new Vector3(x,y,508.8f));
                }
            }
            finally{Object.DestroyImmediate(reference);}
            Check(leaks==0,"closed seal coverage including perimeter: "+closed+" rays, leaks="+leaks);
            door.Snap(true);Physics.SyncTransforms();
            foreach(var p in points){var ray=new Ray(new Vector3(p.x,p.y,503),Vector3.forward);if(sections.Any(c=>c.Raycast(ray,out _,11))){openHits++;if(openHits<8)b.AppendLine("open section hit at "+p);}}
            Check(openHits==0,"fully open stone sections clear cavity interior: "+points.Count+" rays, blockers="+openHits);
            door.Snap(false);Physics.SyncTransforms();
            Check(sections.Select((c,i)=>c.transform.localPosition==originals[i]).All(v=>v),"opening and reversal restore exact section transforms");
            int roomMiss=0,roomRays=0;var surfaces=root.transform.Find("Sanctuary").GetComponentsInChildren<MeshCollider>().Concat(new[]{col}).ToArray();
            foreach(var p in new[]{new Vector3(125,54,515),new Vector3(125,54,519),new Vector3(125,55,526)})
                for(int row=0;row<5;row++)for(int i=0;i<32;i++)
                {
                    float yaw=i*Mathf.PI*2/32,pitch=(row-2)*.26f;var d=new Vector3(Mathf.Cos(yaw)*Mathf.Cos(pitch),Mathf.Sin(pitch),Mathf.Sin(yaw)*Mathf.Cos(pitch));
                    var ray=new Ray(p,d);bool hit=surfaces.Any(c=>c.Raycast(ray,out _,60))||sections.Any(c=>c.Raycast(ray,out _,60));if(!hit)roomMiss++;roomRays++;
                }
            Check(roomMiss==0,"sanctuary surface coverage "+roomRays+" rays, misses="+roomMiss);
            int blocked=0,probes=0,missing=0;
            // The altar centre is intentionally solid. Check two routes beside it, not through it.
            door.Snap(true);Physics.SyncTransforms();
            foreach(float x in new[]{123.5f,126.5f})for(float z=502;z<=529;z+=.3f)
            {
                if(!col.Raycast(new Ray(new Vector3(x,58,z),Vector3.down),out var h,30)){missing++;continue;}
                var hits=Physics.OverlapCapsule(h.point+Vector3.up*.48f,h.point+Vector3.up*1.53f,.30f,~0,QueryTriggerInteraction.Ignore);
                var obstacles=hits.Where(c=>c!=col && c.enabled && c.gameObject.activeInHierarchy && c.transform.IsChildOf(root.transform)).ToArray();
                if(obstacles.Length>0){blocked++;if(blocked<10)b.AppendLine("route blocker "+x+"/"+z+" "+string.Join(",",obstacles.Select(c=>c.name)));}probes++;
            }
            Check(blocked==0&&missing==0,"two altar approach routes "+probes+" capsule probes, blockers="+blocked+" missing floors="+missing);
        }
        finally{door.Snap(false);Physics.SyncTransforms();Physics.queriesHitBackfaces=old;}
        b.AppendLine("Failures="+failures);File.WriteAllText(Report+"/geometry.txt",b.ToString());return b.ToString();
    }
}
