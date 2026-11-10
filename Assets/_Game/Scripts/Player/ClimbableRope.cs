using System.Collections.Generic;
using UnityEngine;

/// <summary>A straight rope with safe floor landings. Coordinates are local to its temple frame.</summary>
public sealed class ClimbableRope : MonoBehaviour
{
    public static readonly List<ClimbableRope> Active=new List<ClimbableRope>();
    public TempleUpperAccess access;
    public Vector3 bottom=new Vector3(0,.24f,2.8f),top=new Vector3(0,16.95f,2.8f);
    public Vector3 upperLanding=new Vector3(0,16.95f,.6f),lowerLanding=new Vector3(0,.24f,1.5f);
    public bool Available=>isActiveAndEnabled&&access&&access.IsOpen;
    public Vector3 Point(float height)=>transform.TransformPoint(new Vector3(bottom.x,height,bottom.z));
    public Vector3 Local(Vector3 world)=>transform.InverseTransformPoint(world);
    public Vector3 Grip(float height)=>Point(height)+transform.TransformDirection(Vector3.back)*.2f;
    void OnEnable(){if(!Active.Contains(this))Active.Add(this);}
    void OnDisable(){Active.Remove(this);}
}
