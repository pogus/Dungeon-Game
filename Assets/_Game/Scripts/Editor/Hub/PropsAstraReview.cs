#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using Object=UnityEngine.Object;
public static class PropsAstraReview
{
    public static string ProbeGenerator()
    {
        var type=typeof(ValleyBuilder);var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static;
        var names=new[]{"root","ground","rng","L"};var previous=new object[names.Length];
        for(int i=0;i<names.Length;i++)previous[i]=type.GetField(names[i],flags).GetValue(null);
        var rects=(System.Collections.Generic.List<float[]>)type.GetField("bldRects",flags).GetValue(null);
        var oldRects=rects.ToArray();var probe=new GameObject("_D_GeneratorProbe");
        try {
            type.GetField("root",flags).SetValue(null,probe.transform);
            type.GetField("ground",flags).SetValue(null,GameObject.Find("ground").GetComponent<MeshCollider>());
            type.GetField("rng",flags).SetValue(null,new System.Random(20261102));
            type.GetField("L",flags).SetValue(null,new StringBuilder());
            type.GetMethod("BuildBuildings",flags).Invoke(null,null);
            int duplicates=0;foreach(var t in probe.GetComponentsInChildren<Transform>()) {
                var kind=t.name.Split('_')[0];if(PropsAstra.Skip(kind,t.position.x,t.position.z))duplicates++;
            }
            string s=(duplicates==0?"PASS":"FAIL")+" actual BuildBuildings invocation: "+duplicates+" duplicate replacement groups; "+probe.GetComponentsInChildren<Renderer>().Length+" unrelated renderers generated";
            File.WriteAllText("Docs/Hub/Overnight/diagnostics/D_generator_probe.txt",s);return s;
        }
        finally {Object.DestroyImmediate(probe);for(int i=0;i<names.Length;i++)type.GetField(names[i],flags).SetValue(null,previous[i]);rects.Clear();rects.AddRange(oldRects);}
    }
    public static string Validate()
    {
        var sb=new StringBuilder();int failures=0;
        Action<bool,string> check=(ok,s)=>{sb.AppendLine((ok?"PASS ":"FAIL ")+s);if(!ok)failures++;};
        var root=GameObject.Find("PROPS_Astra");check(root&&root.transform.parent==null,"persistent scene root");if(!root)return sb.ToString();
        int count=0,missing=0;foreach(Transform t in root.transform) {
            var kind=t.name.Split('_')[0];if(kind=="statue"||kind=="shrine"||kind=="ruin") {check(PropsAstra.Skip(kind,t.position.x,t.position.z),"generator suppresses "+t.name+" by coordinates");count++;}
        }
        check(count==9,"nine library replacements");check(!PropsAstra.Skip("shrine",999,999),"unreplaced generator objects remain enabled");
        check(PropsAstra.HasPavilion&&PropsAstra.HasGatewayArchive,"pavilion and gateway rebuild guards enabled");
        foreach(var r in root.GetComponentsInChildren<Renderer>())foreach(var m in r.sharedMaterials)if(!m||!m.shader||!m.shader.isSupported)missing++;
        foreach(var m in root.GetComponentsInChildren<MeshFilter>())if(!m.sharedMesh)missing++;
        check(missing==0,"no missing meshes/materials or unsupported shaders");
        Transform archive=null;foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))if(t.name=="_Archive_Props"&&t.parent==null)archive=t;
        check(archive&&!archive.gameObject.activeSelf,"obsolete objects inactive in scene-root archive");
        if(archive)foreach(Transform t in archive)check(PropsAstra.Protected(t)&&!t.gameObject.activeInHierarchy,"Remove preserves archive: "+t.name);
        var pavilion=root.transform.Find("Quest_Pavilion");check(pavilion&&pavilion.Find("Carved_Roof"),"imported curved roof fitted");
        check(GameObject.Find("MARKET_Astra")!=null,"finished market retained");
        sb.AppendLine("Failures: "+failures);File.WriteAllText("Docs/Hub/Overnight/diagnostics/D_validation.txt",sb.ToString());return sb.ToString();
    }
}
#endif
