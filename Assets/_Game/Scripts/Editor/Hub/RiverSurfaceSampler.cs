using UnityEngine;

// Cached world-space sampling for placement/cleanup; does not add colliders to visual water.
internal sealed class RiverSurfaceSampler
{
    readonly Vector3[] vertices;
    readonly int[] triangles;
    public RiverSurfaceSampler(MeshFilter filter)
    {
        vertices=filter.sharedMesh.vertices;triangles=filter.sharedMesh.triangles;
        for(int i=0;i<vertices.Length;i++)vertices[i]=filter.transform.TransformPoint(vertices[i]);
    }
    public float At(float x,float z)
    {
        float height=float.NaN;
        for(int i=0;i<triangles.Length;i+=3)
        {
            var a=vertices[triangles[i]];var b=vertices[triangles[i+1]];var c=vertices[triangles[i+2]];
            if(x<Mathf.Min(a.x,Mathf.Min(b.x,c.x))||x>Mathf.Max(a.x,Mathf.Max(b.x,c.x))||z<Mathf.Min(a.z,Mathf.Min(b.z,c.z))||z>Mathf.Max(a.z,Mathf.Max(b.z,c.z)))continue;
            float den=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);if(Mathf.Abs(den)<.00001f)continue;
            float u=((b.z-c.z)*(x-c.x)+(c.x-b.x)*(z-c.z))/den;
            float v=((c.z-a.z)*(x-c.x)+(a.x-c.x)*(z-c.z))/den;
            if(u<0||v<0||u+v>1)continue;
            float y=u*a.y+v*b.y+(1-u-v)*c.y;if(float.IsNaN(height)||y>height)height=y;
        }
        return height;
    }
}
