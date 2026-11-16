using UnityEngine;

/// <summary>Turns a swirl material instance slowly (choice portals in the end room).</summary>
public class SwirlSpinner : MonoBehaviour
{
    public float radPerSec = 0.6f;
    Material mat;
    float phase;

    void Start() { var r = GetComponent<Renderer>(); if (r != null) mat = r.material; }
    void Update() { if (mat == null) return; phase += radPerSec * Time.deltaTime; mat.SetFloat("_Phase", phase); }
    void OnDestroy() { if (mat == null) return; if (Application.isPlaying) Destroy(mat); else DestroyImmediate(mat); }
}
