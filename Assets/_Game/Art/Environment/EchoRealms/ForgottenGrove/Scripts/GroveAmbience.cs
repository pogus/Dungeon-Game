using UnityEngine;

namespace Shirel.EchoRealms.Grove
{
    /// B5b-2 room-local ambience for the Forgotten Grove. The 2D bed (wind + leaves, no birdsong) and the 3D stream
    /// emitters are scaled every frame by how far the local listener is inside the room footprint (room-local box, so it
    /// works for any placement/rotation of the room in a generated floor): full volume deeper than `fade` metres inside,
    /// a linear crossfade to silence at the footprint edge (the collar doorways), silent outside. So nothing leaks into
    /// the neighbouring rooms, and the next room's own audio can take over across the same doorway.
    public sealed class GroveAmbience : MonoBehaviour
    {
        [SerializeField] private Vector2 halfExtent = new Vector2(39.4f, 39.4f);
        [SerializeField] private Vector3 centre;
        [SerializeField] private float fade = 4f;
        [SerializeField] private AudioSource bed;
        [SerializeField] private float bedVolume = .55f;
        [SerializeField] private AudioSource[] emitters;
        [SerializeField] private float emitterVolume = .6f;

        AudioListener listener;
        float nextSearch;

        /// Room gain (0..1) for a world position. Public so the editor leak check uses the same function.
        public float GainAt(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world) - centre;
            float inside = Mathf.Min(halfExtent.x - Mathf.Abs(p.x), halfExtent.y - Mathf.Abs(p.z));
            return Mathf.Clamp01(inside / Mathf.Max(.01f, fade));
        }

        public float BedVolume => bedVolume;
        public float EmitterVolume => emitterVolume;
        public AudioSource[] Emitters => emitters;

        void OnEnable() => Apply(0);

        void Update()
        {
            if ((!listener || !listener.isActiveAndEnabled) && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                listener = FindAnyObjectByType<AudioListener>();
            }
            Apply(listener ? GainAt(listener.transform.position) : 0f);
        }

        void Apply(float g)
        {
            if (bed)
            {
                bed.volume = bedVolume * g;
                if (g > 0 && !bed.isPlaying) bed.Play(); else if (g <= 0 && bed.isPlaying) bed.Stop();
            }
            if (emitters == null) return;
            foreach (var e in emitters)
            {
                if (!e) continue;
                e.volume = emitterVolume * g;
                if (g > 0 && !e.isPlaying) e.Play(); else if (g <= 0 && e.isPlaying) e.Stop();
            }
        }
    }
}
