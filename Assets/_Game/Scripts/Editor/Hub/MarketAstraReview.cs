#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using Object=UnityEngine.Object;

public static class MarketAstraReview
{
    public static string Validate()
    {
        var sb=new StringBuilder();int failures=0;
        Action<bool,string> check=(ok,label)=>{sb.AppendLine((ok?"PASS ":"FAIL ")+label);if(!ok)failures++;};
        var root=GameObject.Find("MARKET_Astra");
        check(root&&root.transform.parent==null,"market is a scene root");if(!root)return sb.ToString();
        var ring=GameObject.Find("circle_brick");
        check(ring&&ring.transform.IsChildOf(root.transform),"original floor belongs to protected market");
        check(AssetDatabase.GetAssetPath(ring.GetComponent<Renderer>().sharedMaterial).EndsWith("/Hub_RingStone.mat"),"approved ring material retained");
        check(ring.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3==132912,"original carved mesh retained (132912 triangles)");
        int missing=0;foreach(var mf in root.GetComponentsInChildren<MeshFilter>())if(!mf.sharedMesh)missing++;
        foreach(var r in root.GetComponentsInChildren<Renderer>())foreach(var m in r.sharedMaterials)if(!m||!m.shader||!m.shader.isSupported)missing++;
        check(missing==0,"no missing meshes/materials or unsupported shaders");
        var wall=root.transform.Find("Curved_Ashlar_Foundation").GetComponent<MeshCollider>();
        var ground=GameObject.Find("ground").GetComponent<Collider>();int supported=0;
        for(int i=0;i<96;i++)
        {
            float a=(i+.25f)*Mathf.PI*2/96;var d=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
            var p=new Vector3(103,200,349)+d*16.8f;ground.Raycast(new Ray(p,Vector3.down),out var h,300);
            var start=new Vector3(103,h.point.y+.06f,349)+d*18;
            if(wall.Raycast(new Ray(start,-d),out var side,3))supported++;
        }
        check(supported==96,"foundation meets terrain around rim: "+supported+"/96 radial samples");
        // Sweep a player-sized controller in edit mode; this verifies actual collision, not only render bounds.
        for(int i=0;i<4;i++)
        {
            float a=i*Mathf.PI/2;var outward=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
            var start=new Vector3(103,100,349)+outward*24.5f;
            Physics.Raycast(start,Vector3.down,out var h,100);start.y=h.point.y+.06f;
            var probe=new GameObject("_Market_TraversalProbe");
            try
            {
                probe.transform.position=start;var cc=probe.AddComponent<CharacterController>();
                cc.height=1.8f;cc.radius=.3f;cc.center=Vector3.up*.9f;cc.stepOffset=.3f;cc.slopeLimit=50;cc.skinWidth=.025f;
                Physics.SyncTransforms();for(int step=0;step<450;step++){cc.Move(-outward*.05f+Vector3.down*.025f);Physics.SyncTransforms();}
                var final=probe.transform.position;float radius=new Vector2(final.x-103,final.z-349).magnitude;
                check(radius<4f&&final.y>60.9f,"entrance "+(i*90)+" controller reaches centre aisle: radius="+radius.ToString("F2")+", y="+final.y.ToString("F2"));
            }
            finally{Object.DestroyImmediate(probe);}
        }
        var pos=ring.transform.position;var mesh=ring.GetComponent<MeshFilter>().sharedMesh;
        ValleyBuilder.ApplyRingStone();typeof(ValleyBuilder).GetMethod("RingRamps",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).Invoke(null,null);
        check(ring.transform.position==pos&&ring.GetComponent<MeshFilter>().sharedMesh==mesh&&!GameObject.Find("RingRamps"),"generator ring-material and ramp guards preserve market");
        sb.AppendLine("Failures: "+failures);Directory.CreateDirectory("Docs/Hub/Overnight/diagnostics");File.WriteAllText("Docs/Hub/Overnight/diagnostics/C_validation.txt",sb.ToString());
        return sb.ToString();
    }
}
#endif
