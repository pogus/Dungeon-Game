using UnityEngine;
 
public class ShaderInteractor : MonoBehaviour
{
    [Tooltip("How far from this object the grass is affected.")]
    public float radius = 1f;

    [Tooltip("How strongly the grass bends away. 0 = no effect, 1 = full flatten.")]
    [Range(0f, 1f)]
    public float strength = 0.3f;
}