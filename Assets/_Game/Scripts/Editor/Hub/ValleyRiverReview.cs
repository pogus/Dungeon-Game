using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

// Scene acceptance checks: catches suspended water edges, submerged docks and bridge decks.
public static class ValleyRiverReview
{
    public static float Surface(Mesh mesh, Transform transform, float x, float z)
    {
        float height = float.NaN;
        var vs = mesh.vertices; var ts = mesh.triangles;
        for (int i = 0; i < ts.Length; i += 3)
        {
            var a = transform.TransformPoint(vs[ts[i]]); var b = transform.TransformPoint(vs[ts[i + 1]]); var c = transform.TransformPoint(vs[ts[i + 2]]);
            float d = (b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);
            if (Mathf.Abs(d) < 0.00001f) continue;
            float u = ((b.z-c.z)*(x-c.x)+(c.x-b.x)*(z-c.z))/d;
            float v = ((c.z-a.z)*(x-c.x)+(a.x-c.x)*(z-c.z))/d;
            if (u < -0.0001f || v < -0.0001f || u+v > 1.0001f) continue;
            float y = u*a.y+v*b.y+(1-u-v)*c.y;
            if (float.IsNaN(height) || y > height) height = y;
        }
        return height;
    }

    public static string Validate()
    {
        var sb = new StringBuilder(); int failures = 0;
        void Check(bool ok, string message) { sb.AppendLine((ok ? "PASS " : "FAIL ") + message); if (!ok) failures++; }
        var river = GameObject.Find("HUB_KeepersCourt/Water/RiverSurface").GetComponent<MeshFilter>();
        var ground = GameObject.Find("ground").GetComponent<MeshCollider>();
        float Water(float x, float z) => Surface(river.sharedMesh, river.transform, x, z);
        var bridge = GameObject.Find("VALLEY_Reclaimed/Bridges/B1_timber/Deck").GetComponent<Renderer>();
        float by = Water(151,291);
        Check(!float.IsNaN(by) && by < bridge.bounds.min.y - .5f, "water continues below timber bridge with clearance: " + by);
        var dock = GameObject.Find("RIVER_Astra/Jetty_V3") ?? GameObject.Find("VALLEY_Reclaimed/Landmarks/Dock");
        float dy = Water(169,304);
        Check(dock && !float.IsNaN(dy) && dock.GetComponent<Renderer>().bounds.min.y > dy && dock.GetComponent<Renderer>().bounds.max.y < dy+1.2f,
            "jetty sits above water (water="+dy+")");
        var vs = river.sharedMesh.vertices; var ts = river.sharedMesh.triangles;
        var edges = new Dictionary<(int,int),int>();
        for(int i=0;i<ts.Length;i+=3) for(int j=0;j<3;j++) {int a=ts[i+j], b=ts[i+(j+1)%3];var key=(Mathf.Min(a,b),Mathf.Max(a,b));edges.TryGetValue(key,out int count);edges[key]=count+1;}
        int exposed=0; float gap=0;
        foreach(var edge in edges) if(edge.Value==1)
        {
            var p=river.transform.TransformPoint((vs[edge.Key.Item1]+vs[edge.Key.Item2])*.5f);
            if(p.x<145 || p.x>190 || p.z<298 || p.z>324) continue;
            if(ground.Raycast(new Ray(new Vector3(p.x,300,p.z),Vector3.down),out var hit,400) && p.y>hit.point.y+.15f) {exposed++;gap=Mathf.Max(gap,p.y-hit.point.y);}
        }
        Check(exposed==0,"no exposed river boundary above bank: edges="+exposed+" maximum gap="+gap);
        int grass=0;
        var live=GameObject.Find("Grass System - Holder").GetComponent<GrassComputeScript>();
        foreach(var p in live.SetGrassPaintedDataList) if(p.position.x>=155 && p.position.x<=183 && p.position.z>=298 && p.position.z<=326) grass++;
        Check(grass==0,"no compute grass around bank, steps and jetty: "+grass);
        sb.Insert(0,"PACKAGE A CHECKS: "+failures+" failed\n");
        return sb.ToString();
    }
}
