using UnityEngine;

namespace Shirel.EchoRealms.Stag
{
    /// B8b: root of the lake's reflection-only copies (parent scale y -1 about the lake plane). Tells the reflection shader
    /// the world water level once the room is placed (rooms are generated at any height, e.g. y -1200), so the copies fade
    /// with depth below the surface. Static afterwards: no per-frame work, no flicker.
    public sealed class StagReflection : MonoBehaviour
    {
        [SerializeField] private Transform roomRoot;
        [SerializeField] private float waterLocalY = -.6f;

        static readonly int WaterY = Shader.PropertyToID("_WaterY");
        float applied = float.NaN;

        void OnEnable() => Apply();
        void Start() => Apply();

        void LateUpdate()
        {
            var root = roomRoot ? roomRoot : transform.parent;
            if (root && !Mathf.Approximately(applied, root.TransformPoint(0, waterLocalY, 0).y)) Apply();   // moved by the generator
        }

        void Apply()
        {
            var root = roomRoot ? roomRoot : transform.parent;
            if (!root) return;
            applied = root.TransformPoint(0, waterLocalY, 0).y;
            var mpb = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                r.GetPropertyBlock(mpb);
                mpb.SetFloat(WaterY, applied);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
