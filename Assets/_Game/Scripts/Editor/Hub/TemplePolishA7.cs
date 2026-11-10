#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class TemplePolishA7
{
    const string Dir="Assets/_Game/Tools/Water/O1/A7";
    static float Ground(Vector3 p)
    {
        float y=float.NegativeInfinity;
        foreach(var h in Physics.RaycastAll(p+Vector3.up*200f,Vector3.down,400f,~0,QueryTriggerInteraction.Ignore))
            if(h.collider.name=="ground")y=Mathf.Max(y,h.point.y);
        return y;
    }
    public static string Check()
    {
        var c=TempleAwakeningP6Build.Controller;
        Vector3 last=Vector3.zero,lastDir=Vector3.forward;float maxStep=0,maxAngle=0;int worst=0;
        for(int f=0;f<1008;f++)
        {
            AwakeningRender.FullCyclePose(c,f/24f,out var p,out var look,out var fov);
            var direction=(look-p).normalized;
            if(f>0){float d=Vector3.Distance(last,p);if(d>maxStep){maxStep=d;worst=f;}maxAngle=Mathf.Max(maxAngle,Vector3.Angle(lastDir,direction));}
            last=p;lastDir=direction;
        }
        var stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Awakening/Materials/P6_Stone_Awaken.mat");
        var temple=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneRuin.mat");
        return "A7 stone tint equal "+(stone.GetColor("_BaseColor")==temple.GetColor("_BaseColor"))+"; camera max/frame "+maxStep+" m at "+worst/24f+" s, turn "+maxAngle+" deg; "+(maxStep<2f&&maxAngle<3f?"PASS camera continuity":"FAIL camera continuity");
    }
    public static string Build()
    {
        var log=new StringBuilder();
        var stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Awakening/Materials/P6_Stone_Awaken.mat");
        var temple=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneRuin.mat");
        stone.SetColor("_BaseColor",temple.GetColor("_BaseColor"));stone.SetFloat("_Lift",.10f);stone.SetFloat("_RimStrength",.3f);EditorUtility.SetDirty(stone);
        log.AppendLine("Awaken stone tint matches temple "+stone.GetColor("_BaseColor")+"; lift .32 -> .10, rim .7 -> .3");
        foreach(string name in new[]{"SplineWaterfall_O1","SplineWater_O1","SplineFoam_O1"})
        {
            var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Tools/Water/O1/"+name+".mat");
            mat.SetVector("_FootZone",new Vector4(12f,20f,0f,0f));mat.SetVector("_FoamLine",new Vector4(6.2f,7f,4f,.85f));EditorUtility.SetDirty(mat);
        }
        if(!AssetDatabase.IsValidFolder(Dir))AssetDatabase.CreateFolder("Assets/_Game/Tools/Water/O1","A7");
        var mf=GameObject.Find("WaterSpline_new").GetComponent<MeshFilter>();
        string sourcePath=Dir+"/Before_A7.asset",targetPath=Dir+"/BankFitted_A7.asset";
        var source=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(sourcePath);
        if(!source){source=Object.Instantiate(mf.sharedMesh);source.name="Water_before_A7";AssetDatabase.CreateAsset(source,sourcePath);}
        var mesh=Object.Instantiate(source);mesh.name="Water_bank_fitted_A7";var v=mesh.vertices;
        int moved=0;float max=0f;var csv=new StringBuilder("ring,extension_m,bed_before,bed_after,water_y\n");
        for(int ring=264;ring<v.Length/6;ring++)
        {
            int b=ring*6;var edge=mf.transform.TransformPoint(v[b+2]);float water=Mathf.Max(edge.y,59.49f);
            var direction=mf.transform.TransformVector(v[b+2]-v[b+1]);direction.y=0f;direction.Normalize();
            float bed=Ground(edge),extension=0f;
            if(bed<water-.03f)
            {
                for(float d=.1f;d<=2.51f;d+=.1f)if(Ground(edge+direction*d)>=water-.03f){extension=d;break;}
                if(extension>0f){var offset=mf.transform.InverseTransformVector(direction*extension);v[b+2]+=offset;v[b+3]+=offset;v[b+5]+=offset;moved++;max=Mathf.Max(max,extension);}
            }
            csv.AppendLine(string.Join(",",ring,extension.ToString("F2",System.Globalization.CultureInfo.InvariantCulture),bed.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),Ground(edge+direction*extension).ToString("F3",System.Globalization.CultureInfo.InvariantCulture),water.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)));
        }
        mesh.vertices=v;mesh.RecalculateBounds();
        var target=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(targetPath);
        if(!target){AssetDatabase.CreateAsset(mesh,targetPath);target=mesh;}
        else{target.Clear();target.SetVertices(mesh.vertices);target.SetNormals(mesh.normals);target.SetUVs(0,new System.Collections.Generic.List<Vector2>(mesh.uv));target.SetTangents(mesh.tangents);target.SetColors(mesh.colors);target.subMeshCount=mesh.subMeshCount;for(int i=0;i<mesh.subMeshCount;i++)target.SetTriangles(mesh.GetTriangles(i),i);target.RecalculateBounds();EditorUtility.SetDirty(target);Object.DestroyImmediate(mesh);}
        mf.sharedMesh=target;EditorUtility.SetDirty(mf);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(mf.gameObject.scene);
        Directory.CreateDirectory("Docs/Hub/Overnight/reports/A7");File.WriteAllText("Docs/Hub/Overnight/reports/A7/bank_fit.csv",csv.ToString());
        log.AppendLine("Right-bank extension: "+moved+" rings, max "+max+" m; same vertex/triangle counts; source mesh archived, spline points unchanged.");
        return log.ToString();
    }
}
#endif
