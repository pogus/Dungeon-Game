using UnityEngine;

namespace Shirel.EchoRealms.Guardian
{
    /// Slow texture scroll for the Sleeping Guardian's moving water (waterfall ribbon, spill, channel water) through a
    /// MaterialPropertyBlock (the material asset is never touched). Smooth constant motion: no flicker, no flash.
    public sealed class GuardianFlow : MonoBehaviour
    {
        [SerializeField] private Renderer[] targets;
        [SerializeField] private Vector2 speed = new(0, .55f);
        static readonly int St = Shader.PropertyToID("_BaseMap_ST");
        MaterialPropertyBlock mpb;
        Vector4[] baseSt;

        void OnEnable()
        {
            mpb ??= new MaterialPropertyBlock();
            baseSt = new Vector4[targets?.Length ?? 0];
            for (int i = 0; i < baseSt.Length; i++)
            {
                var m = targets[i] ? targets[i].sharedMaterial : null;
                baseSt[i] = m && m.HasProperty(St) ? m.GetVector(St) : new Vector4(1, 1, 0, 0);
            }
        }

        void Update()
        {
            float t = Time.time % 1000f;
            for (int i = 0; i < baseSt.Length; i++)
            {
                var r = targets[i];
                if (!r || !r.isVisible) continue;
                r.GetPropertyBlock(mpb);
                var s = baseSt[i];
                mpb.SetVector(St, new Vector4(s.x, s.y, Mathf.Repeat(s.z + speed.x * t, 1), Mathf.Repeat(s.w + speed.y * t, 1)));
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
