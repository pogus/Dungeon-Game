using UnityEngine;

/// <summary>
/// Marker added by the editor tool ValleyBuilder to a scene object it moved, scaled or archived, so the change
/// can be reversed (Tools/Reliquary/Valley/Remove Valley Blockout). Holds the object's original parent and transform.
/// Harmless at runtime.
/// </summary>
public class ValleyOrigin : MonoBehaviour
{
    public Transform parentRef;
    public int siblingIndex;
    public Vector3 localPosition;
    public Quaternion localRotation = Quaternion.identity;
    public Vector3 localScale = Vector3.one;
    public bool wasActive = true;
}
