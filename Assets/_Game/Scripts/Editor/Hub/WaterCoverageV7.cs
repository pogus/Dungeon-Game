#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEngine;

public static class WaterCoverageV7
{
    const string Folder="Docs/Hub/Overnight/reports/V7/";
    public static string Check()
    {
        var log=new StringBuilder();int checks=0;var ground=GameObject.Find("ground").GetComponent<Collider>();
        var river=GameObject.Find("RiverSurface").GetComponent<SurfaceWaterVolume>();var mesh=river.surface.sharedMesh;
        var regions=new[]{new Vector3(80,0,237),new Vector3(-30,0,375),new Vector3(255,0,236),new Vector3(264,0,236.5f)};
        var names=new[]{"river_deep","waterfall_foot","cave_entry","cave_inner"};
        using(var camera=new TempleV6Video.Shooter(960,540))for(int i=0;i<regions.Length;i++)
        {
            var point=regions[i];
            if(!SurfaceWaterVolume.Find(point,out float h))throw new System.Exception("No water at "+names[i]);
            point.y=h;
            // Start below a cave roof: a ray from the sky measures the ceiling, not the river bed.
            float bed=float.NaN;if(ground.Raycast(new Ray(point+Vector3.up*.5f,Vector3.down),out var contact,80))bed=contact.point.y;
            foreach(float depth in new[]{-.4f,-.02f,.02f,.09f,.18f,.6f})
            {
                var position=point-Vector3.up*depth;float measured=UnderwaterEffectV7.DepthAt(position);
                if(Mathf.Abs(measured-Mathf.Max(0,depth))>.002f)throw new System.Exception("Water camera depth mismatch "+names[i]+" "+depth);
                checks++;
                string state=depth<0?"above":depth<.18f?"crossing":"below";
                File.WriteAllBytes(Folder+names[i]+"_"+state+"_"+depth.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+".jpg",camera.Shot(position,position+new Vector3(1,-2,1),70));
            }
            log.AppendLine(names[i]+" surface="+h+" bed="+bed+" depth="+(h-bed)+"; six above/crossing/below down-facing renders");
        }
        var cave=GameObject.Find("V7_CaveFlow").GetComponent<MeshFilter>();var v=cave.sharedMesh.vertices;var n=cave.sharedMesh.normals;float last=float.PositiveInfinity;
        for(int i=0;i<v.Length;i+=2)
        {
            var point=cave.transform.TransformPoint((v[i]+v[i+1])*.5f);
            if(point.y>last+.02f)throw new System.Exception("Cave water rises uphill at "+i);last=point.y;
            if(!SurfaceWaterVolume.Find(point,out float h)||Mathf.Abs(h-point.y)>.04f)throw new System.Exception("Cave sampling gap "+i);
            if(n[i].y<.5f)throw new System.Exception("Downward cave surface");checks++;
        }
        // Survey shallow-water triangles, independently of the deep-water gameplay fixture.
        bool shallow=false;var verts=mesh.vertices;var tris=mesh.triangles;
        for(int i=0;i<tris.Length&&!shallow;i+=3)
        {
            var point=river.transform.TransformPoint((verts[tris[i]]+verts[tris[i+1]]+verts[tris[i+2]])/3);
            if(!ground.Raycast(new Ray(point+Vector3.up*2,Vector3.down),out var hit,5))continue;
            float d=point.y-hit.point.y;if(d<.4f||d>1.1f)continue;
            using(var camera=new TempleV6Video.Shooter(960,540))
            {
                var eye=point-Vector3.up*.2f;
                File.WriteAllBytes(Folder+"water_shallow_down.jpg",camera.Shot(eye,eye+Vector3.down*2+Vector3.forward,70));
            }
            log.AppendLine("Shallow down-facing water render at "+point+" bed depth="+d);shallow=true;checks++;
        }
        if(!shallow)throw new System.Exception("No shallow fixture");
        var dry=new Vector3(-200,120,100);if(UnderwaterEffectV7.DepthAt(dry)!=0)throw new System.Exception("Dry volume leak");checks++;
        log.AppendLine("PASS "+checks+" depth/descending continuity/normal/dry checks. No terrain or cave blocker edited; renders require visual review. Sampling does not certify player collision at cave blocker.");
        File.WriteAllText(Folder+"water_coverage.txt",log.ToString());return log.ToString();
    }
}
#endif
