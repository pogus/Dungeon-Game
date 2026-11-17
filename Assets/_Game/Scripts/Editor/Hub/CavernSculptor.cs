using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

/// <summary>Edits selected ORIGINAL island cave surfaces, including the entire chamber to z711.</summary>
public static class CavernSculptor
{
    public const string Dir="Assets/_Game/Art/Hub/SecretCave/Revision";
    public static bool Selected(int face)=>face==0||(face>=7&&face<=91)||(face>=8828&&face<=9110)||face==6649||face==6650||face==6736||face==6737;
    const int Div=16;
    static string Key(Vector3 p)=>Mathf.RoundToInt(p.x*10000)+"/"+Mathf.RoundToInt(p.y*10000)+"/"+Mathf.RoundToInt(p.z*10000);
    static string Edge(Vector3 a,Vector3 b){var x=Key(a);var y=Key(b);return string.CompareOrdinal(x,y)<0?x+":"+y:y+":"+x;}
    sealed class Boundary{public Vector3 a,b;public int selected,other;}
    public static Mesh Store(Mesh mesh,string name)
    {
        if(!AssetDatabase.IsValidFolder(Dir))AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/SecretCave","Revision");
        mesh.name=name;var old=AssetDatabase.LoadAssetAtPath<Mesh>(Dir+"/"+name+".asset");
        if(!old){AssetDatabase.CreateAsset(mesh,Dir+"/"+name+".asset");return mesh;}
        old.Clear();old.indexFormat=mesh.indexFormat;old.vertices=mesh.vertices;old.normals=mesh.normals;old.colors=mesh.colors;old.tangents=mesh.tangents;
        for(int ch=0;ch<8;ch++){var values=new List<Vector4>();mesh.GetUVs(ch,values);if(values.Count>0)old.SetUVs(ch,values);}
        old.subMeshCount=mesh.subMeshCount;for(int s=0;s<mesh.subMeshCount;s++)old.SetTriangles(mesh.GetTriangles(s),s);old.RecalculateBounds();EditorUtility.SetDirty(old);Object.DestroyImmediate(mesh);return old;
    }
    static float Noise(Vector3 p,float scale)=>Mathf.PerlinNoise(p.x*scale+p.y*scale*.47f,p.z*scale+p.y*scale*.73f)*2-1;
    public static Mesh Sculpt(Transform ground,StringBuilder report)
    {
        var source=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Hub/Temple/V8/Ground_CaveLipV8.asset");
        if(source.vertexCount!=16474||source.triangles.Length!=27900)throw new InvalidOperationException("Original source changed; remeasure cave selection.");
        var sv=source.vertices;var st=source.triangles;var su=source.uv;var world=sv.Select(ground.TransformPoint).ToArray();
        var edges=new Dictionary<string,Boundary>();
        for(int f=0;f<st.Length/3;f++)for(int k=0;k<3;k++)
        {var a=world[st[3*f+k]];var b=world[st[3*f+(k+1)%3]];string key=Edge(a,b);if(!edges.TryGetValue(key,out var e))edges[key]=e=new Boundary{a=a,b=b};if(Selected(f))e.selected++;else e.other++;}
        var boundary=edges.Values.Where(e=>e.selected>0&&(e.other>0||e.selected==1)).ToArray();
        var points=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();var lookup=new Dictionary<string,int>();
        int Point(Vector3 p,Vector2 tex){string key=Key(p);if(lookup.TryGetValue(key,out int old))return old;int i=points.Count;lookup[key]=i;points.Add(p);uv.Add(tex);return i;}
        int selected=0;
        for(int f=0;f<st.Length/3;f++)
        {
            if(!Selected(f))continue;selected++;int ia=st[3*f],ib=st[3*f+1],ic=st[3*f+2];var grid=new Dictionary<Vector2Int,int>();
            for(int i=0;i<=Div;i++)for(int j=0;j<=Div-i;j++){float b=(float)i/Div,c=(float)j/Div,a=1-b-c;grid[new Vector2Int(i,j)]=Point(world[ia]*a+world[ib]*b+world[ic]*c,su[ia]*a+su[ib]*b+su[ic]*c);}
            for(int i=0;i<Div;i++)for(int j=0;j<Div-i;j++){tris.Add(grid[new Vector2Int(i,j)]);tris.Add(grid[new Vector2Int(i+1,j)]);tris.Add(grid[new Vector2Int(i,j+1)]);if(i+j<Div-1){tris.Add(grid[new Vector2Int(i+1,j)]);tris.Add(grid[new Vector2Int(i+1,j+1)]);tris.Add(grid[new Vector2Int(i,j+1)]);}}
        }
        var original=points.ToArray();var normal=new Vector3[points.Count];var links=new HashSet<int>[points.Count];for(int i=0;i<links.Length;i++)links[i]=new HashSet<int>();
        var reference=new GameObject("CaveNativeFloorReference");reference.transform.position=ground.position;reference.transform.rotation=ground.rotation;reference.transform.localScale=ground.lossyScale;var referenceCollider=reference.AddComponent<MeshCollider>();referenceCollider.sharedMesh=source;
        var bendFloor=new float[81];
        try{for(int i=0;i<bendFloor.Length;i++){float z=499.5f+i*9.5f/80;if(!referenceCollider.Raycast(new Ray(new Vector3(125,58,z),Vector3.down),out var h,40))throw new InvalidOperationException("Original bend floor missing");bendFloor[i]=h.point.y;}}
        finally{Object.DestroyImmediate(reference);}
        for(int i=0;i<tris.Count;i+=3){int a=tris[i],b=tris[i+1],c=tris[i+2];var n=Vector3.Cross(points[b]-points[a],points[c]-points[a]).normalized;normal[a]+=n;normal[b]+=n;normal[c]+=n;links[a].Add(b);links[a].Add(c);links[b].Add(a);links[b].Add(c);links[c].Add(a);links[c].Add(b);}
        var pinned=new bool[points.Count];var weight=new float[points.Count];
        for(int i=0;i<points.Count;i++)
        {
            normal[i]=normal[i].normalized;foreach(var e in boundary){var ab=e.b-e.a;float u=Mathf.Clamp01(Vector3.Dot(points[i]-e.a,ab)/Mathf.Max(.000001f,ab.sqrMagnitude));if((points[i]-(e.a+ab*u)).sqrMagnitude<.000002f){pinned[i]=true;break;}}
            var p=points[i];float gate=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((Mathf.Abs(p.z-508.8f)-3)/5));
            weight[i]=pinned[i]?0:1-gate*Mathf.Clamp01(1-Mathf.Abs(p.x-125)/22);
        }
        for(int pass=0;pass<18;pass++)
        {
            var next=points.ToArray();for(int i=0;i<points.Count;i++)
            {
                if(weight[i]<=0||normal[i].y>.55f)continue;Vector3 sum=Vector3.zero;float w=0;
                foreach(int j in links[i]){float factor=1/Mathf.Max(.2f,(original[j]-original[i]).magnitude);sum+=points[j]*factor;w+=factor;}
                float limit=original[i].z>540?4:2.1f;next[i]=original[i]+Vector3.ClampMagnitude(Vector3.Lerp(points[i],sum/w,.36f)-original[i],limit*weight[i]);
            }
            for(int i=0;i<points.Count;i++)points[i]=next[i];
        }
        float maxFloor=0,maxRock=0;
        for(int i=0;i<points.Count;i++)
        {
            if(weight[i]<=0)continue;var p=original[i];var n=normal[i];bool floor=n.y>.55f;
            if(floor)
            {
                float path=p.z<507&&p.x>124?Mathf.Abs(p.z-499.5f):Mathf.Abs(p.x-125);
                float amplitude=Mathf.Lerp(.16f,p.z>540?1.55f:.85f,Mathf.SmoothStep(0,1,Mathf.Clamp01((path-1.6f)/4)));
                float altar=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(125,519));amplitude*=Mathf.SmoothStep(0,1,Mathf.Clamp01((altar-2)/2));
                float delta=(Noise(p,.11f)*.7f+Mathf.Sin(p.x*.29f+p.z*.37f)*.3f)*amplitude*weight[i];points[i]=original[i]+Vector3.up*delta;maxFloor=Mathf.Max(maxFloor,Mathf.Abs(delta));
            }
            else
            {
                float size=p.z>540?2.8f:1.3f;float delta=(Noise(p,.13f)*.7f+Noise(p,.38f)*.3f)*size*weight[i];points[i]+=n*delta;maxRock=Mathf.Max(maxRock,(points[i]-original[i]).magnitude);
            }
        }
        int restricted=0;
        for(int pass=0;pass<36;pass++)
        {
            var relax=new HashSet<int>();for(int i=0;i<tris.Count;i+=3){int a=tris[i],b=tris[i+1],c=tris[i+2];var before=Vector3.Cross(original[b]-original[a],original[c]-original[a]);var after=Vector3.Cross(points[b]-points[a],points[c]-points[a]);if(Vector3.Dot(before,after)<before.sqrMagnitude*.03f){relax.Add(a);relax.Add(b);relax.Add(c);}}
            if(relax.Count==0)break;if(pass==35)throw new InvalidOperationException("Sculpt folds did not converge");restricted+=relax.Count;foreach(int i in relax)points[i]=Vector3.Lerp(points[i],original[i],.5f);
        }
        // Author the bend's floor independently of averaged wall normals and the gate's
        // wall-preservation mask. Those two masks meet here and otherwise leave a steep sliver.
        for(int i=0;i<points.Count;i++)
        {
            var p=original[i];if(p.z<499.5f||p.z>509||p.x<=120.5f||p.x>=129.5f||p.y>54||p.y<40)continue;
            float u=(p.z-499.5f)/9.5f,sample=u*80;int lo=Mathf.FloorToInt(sample),hi=Mathf.Min(80,lo+1);
            float native=Mathf.Lerp(bendFloor[lo],bendFloor[hi],sample-lo)+.35f*(p.x-125);
            if(Mathf.Abs(p.y-native)>1.75f)continue;
            float corridor=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((Mathf.Abs(p.x-125)-1.8f)/2.7f));
            var goal=new Vector3(p.x,Mathf.Lerp(bendFloor[0],bendFloor[80],u)+.35f*(p.x-125),p.z);points[i]=Vector3.Lerp(points[i],goal,corridor);maxFloor=Mathf.Max(maxFloor,Mathf.Abs(points[i].y-p.y));
        }
        var vertices=new List<Vector3>(sv);var normals=new List<Vector3>(source.normals);var texs=new List<Vector2>(su);var outside=new List<int>();
        for(int f=0;f<st.Length/3;f++)if(!Selected(f)){outside.Add(st[3*f]);outside.Add(st[3*f+1]);outside.Add(st[3*f+2]);}
        var smooth=new Vector3[points.Count];for(int i=0;i<tris.Count;i+=3){int a=tris[i],b=tris[i+1],c=tris[i+2];var n=Vector3.Cross(points[b]-points[a],points[c]-points[a]).normalized;smooth[a]+=n;smooth[b]+=n;smooth[c]+=n;}
        for(int i=0;i<points.Count;i++){vertices.Add(ground.InverseTransformPoint(points[i]));normals.Add(ground.InverseTransformDirection(smooth[i].normalized));texs.Add(uv[i]);}
        var mesh=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,texs);
        if(source.colors.Length==sv.Length)mesh.colors=source.colors.Concat(Enumerable.Repeat(Color.white,points.Count)).ToArray();
        if(source.tangents.Length==sv.Length)mesh.tangents=source.tangents.Concat(Enumerable.Repeat(new Vector4(1,0,0,1),points.Count)).ToArray();
        for(int channel=1;channel<8;channel++){var values=new List<Vector4>();source.GetUVs(channel,values);if(values.Count==sv.Length){values.AddRange(Enumerable.Repeat(Vector4.zero,points.Count));mesh.SetUVs(channel,values);}}
        mesh.subMeshCount=2;mesh.SetTriangles(outside,0);mesh.SetTriangles(tris.Select(i=>i+sv.Length).ToArray(),1);mesh.RecalculateBounds();
        report.AppendLine($"Original source: {selected} cave faces -> {tris.Count/3} sculpted faces; {outside.Count/3} non-cave triangles and original vertices unchanged. Pinned boundary edges={boundary.Length}. Floor displacement <= {maxFloor:F3}m; rock shaping <= {maxRock:F3}m; fold guard visits={restricted}.");
        return Store(mesh,"Ground_SculptedFullCavern");
    }

    public static float Floor(Transform ground,float x,float z)
    {
        float y=x>140&&z<515?74:58;
        if(!ground.GetComponent<MeshCollider>().Raycast(new Ray(new Vector3(x,y,z),Vector3.down),out var h,130))throw new InvalidOperationException("Missing floor "+x+"/"+z);return h.point.y;
    }

    public static void Formations(Transform ground,Mesh mesh,StringBuilder report)
    {
        var vertices=new List<Vector3>(mesh.vertices);var normals=new List<Vector3>(mesh.normals);var uv=new List<Vector2>(mesh.uv);var tris=new List<int>(mesh.GetTriangles(1));var oldColors=mesh.colors;var oldTangents=mesh.tangents;var extraUv=new List<Vector4>[8];for(int ch=1;ch<8;ch++){extraUv[ch]=new List<Vector4>();mesh.GetUVs(ch,extraUv[ch]);}int count=0;
        void Triangle(Vector3 a,Vector3 b,Vector3 c,Vector3 axis)
        {
            var centre=(a+b+c)/3;var outward=centre-new Vector3(axis.x,centre.y,axis.z);if(Vector3.Dot(Vector3.Cross(b-a,c-a),outward)<0){var swap=b;b=c;c=swap;}
            int i=vertices.Count;var n=ground.InverseTransformDirection(Vector3.Cross(b-a,c-a).normalized);vertices.Add(ground.InverseTransformPoint(a));vertices.Add(ground.InverseTransformPoint(b));vertices.Add(ground.InverseTransformPoint(c));normals.Add(n);normals.Add(n);normals.Add(n);uv.Add(Vector2.zero);uv.Add(Vector2.zero);uv.Add(Vector2.zero);tris.Add(i);tris.Add(i+1);tris.Add(i+2);
        }
        void Formation(Vector3 p,float height,float radius,bool hanging,int seed)
        {
            var random=new System.Random(seed);var rings=new Vector3[5,9];float sign=hanging?-1:1;
            for(int row=0;row<5;row++)for(int side=0;side<9;side++){float a=side*Mathf.PI*2/9;float taper=Mathf.Pow(1-row/4f,1.4f);float r=radius*(.04f+taper)*(.86f+(float)random.NextDouble()*.25f);rings[row,side]=p+new Vector3(Mathf.Cos(a)*r+.18f*row,sign*(height*row/4f-.6f),Mathf.Sin(a)*r);}
            for(int row=0;row<4;row++)for(int side=0;side<9;side++){int next=(side+1)%9;Triangle(rings[row,side],rings[row,next],rings[row+1,next],p);Triangle(rings[row,side],rings[row+1,next],rings[row+1,side],p);}count++;
        }
        // Silhouette formations avoid the walking route and keep at least six metres headroom.
        int id=0;
        foreach(float x in new[]{130f,142f,155f,168f,176f})foreach(float z in new[]{492.2f,506.8f})
        {
            float f=Floor(ground,x,z);var origin=new Vector3(x,f+2,z);if(ground.GetComponent<MeshCollider>().Raycast(new Ray(origin,Vector3.up),out var roof,60))
            {float h=Mathf.Min(5.5f,roof.point.y-f-6);if(h>1.8f)Formation(roof.point+Vector3.up*.15f,h,1.0f+id%3*.2f,true,1100+id);}
            if(id%2==0)Formation(new Vector3(x,f,z),1.4f+id%3,1.1f,false,1200+id);id++;
        }
        foreach(float z in new[]{551f,577f,603f,637f,672f})foreach(float x in new[]{94f,151f})
        {
            float f=Floor(ground,x,z);if(ground.GetComponent<MeshCollider>().Raycast(new Ray(new Vector3(x,f+2,z),Vector3.up),out var roof,120)){float h=Mathf.Min(12+id%3*2,roof.point.y-f-8);if(h>3)Formation(roof.point+Vector3.up*.3f,h,2.5f+id%2,true,1300+id);}
            Formation(new Vector3(x,f,z),3.8f+id%4,1.8f+id%2*.5f,false,1400+id);id++;
        }
        mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);
        if(oldColors.Length>0){var colors=new List<Color>(oldColors);while(colors.Count<vertices.Count)colors.Add(Color.white);mesh.SetColors(colors);}
        if(oldTangents.Length>0){var tangents=new List<Vector4>(oldTangents);while(tangents.Count<vertices.Count)tangents.Add(new Vector4(1,0,0,1));mesh.SetTangents(tangents);}
        for(int ch=1;ch<8;ch++){var values=extraUv[ch];if(values.Count>0){while(values.Count<vertices.Count)values.Add(Vector4.zero);mesh.SetUVs(ch,values);}}
        mesh.SetTriangles(tris,1);mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);var col=ground.GetComponent<MeshCollider>();col.sharedMesh=null;col.sharedMesh=mesh;
        report.AppendLine("Added "+count+" irregular floor/ceiling rock formations directly to the island render/collision mesh, outside the central route.");
    }
}
