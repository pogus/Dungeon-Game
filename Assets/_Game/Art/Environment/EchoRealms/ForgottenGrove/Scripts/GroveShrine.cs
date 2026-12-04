using UnityEngine;

namespace Shirel.EchoRealms.Grove
{
    /// B5b-2 Forgotten Grove shrine in the interior stone recess. The E draw-latch is a TempleRoomAction (press face + latch
    /// carriage, networked and late-join safe through LevelSession). This component follows that action's Resolved state:
    /// after a short beat the cover slab sinks slowly into its floor slot and settles, and the inspection niche (carved
    /// survey record, water gauge) brightens with the opening. No inventory, nothing spawns.
    /// Late join: if the action is already resolved within LateJoinWindow seconds of this component starting, the slab
    /// and niche snap to open (the floor state was decided before this peer arrived).
    public sealed class GroveShrine : MonoBehaviour
    {
        [SerializeField] private TempleRoomAction latch;
        [SerializeField] private Transform slab;
        [SerializeField] private float slabDrop = 1.62f;
        [SerializeField] private float openDelay = .45f;
        [SerializeField] private float openTime = 3.2f;
        [SerializeField] private Renderer[] nicheSurfaces;
        [SerializeField] private float nicheDim = .55f, nicheLit = 1.55f;
        [SerializeField] private Color nicheLitTint = new Color(1f, .93f, .80f, 1f);
        [SerializeField] private Renderer gaugeColumn;
        [SerializeField] private Color gaugeLit = new Color(.35f, .85f, 1f, 1f);
        [SerializeField] private AudioSource latchSound;
        [SerializeField] private AudioSource slabSound;
        [SerializeField] private float lateJoinWindow = .5f;

        static readonly int Brightness = Shader.PropertyToID("_Brightness");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        Vector3 slabRest;
        float enabledAt, openAt = float.PositiveInfinity;
        bool seen;
        MaterialPropertyBlock block;

        /// 0 closed .. 1 open (evidence readout).
        public float Open { get; private set; }
        public bool Resolved => latch && latch.Resolved;
        public float OpenStartedAt => openAt;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (slab) slabRest = slab.localPosition;
            Apply(0);
        }

        // Re-arms the late-join check on every enable: a room that is (re)activated after the latch resolved snaps open
        // instead of replaying the 3.2 s sink.
        void OnEnable() { enabledAt = Time.time; seen = false; }

        void Update()
        {
            if (!seen && Resolved)
            {
                seen = true;
                if (Time.time - enabledAt <= lateJoinWindow) { openAt = float.NegativeInfinity; Apply(1); return; }
                openAt = Time.time + openDelay;
                if (latchSound) latchSound.Play();
                if (slabSound) slabSound.PlayDelayed(openDelay);
            }
            if (!seen || Open >= 1f) return;
            float u = Mathf.Clamp01((Time.time - openAt) / openTime);
            Apply(u);
        }

        /// Sink with ease-in-out, then a 2 cm settle below the rest depth that eases back (no bounce flicker).
        void Apply(float u)
        {
            Open = u;
            if (slab)
            {
                float s = u * u * (3 - 2 * u);
                float settle = .02f * Mathf.Sin(Mathf.Clamp01((u - .8f) / .2f) * Mathf.PI);
                slab.localPosition = slabRest + Vector3.down * (slabDrop * s + settle);
            }
            // Niche light follows the opening (>= 3 s ramp): brightness and warm tint on the Grove Lit surfaces,
            // the gauge's water column rises from dark to its cyan glow.
            float light = Mathf.SmoothStep(0, 1, Mathf.Clamp01((u - .15f) / .85f));
            if (nicheSurfaces != null)
                foreach (var r in nicheSurfaces)
                {
                    if (!r) continue;
                    r.GetPropertyBlock(block);
                    block.SetFloat(Brightness, Mathf.Lerp(nicheDim, nicheLit, light));
                    block.SetColor(BaseColor, Color.Lerp(Color.white, nicheLitTint, light));
                    r.SetPropertyBlock(block);
                }
            if (gaugeColumn)
            {
                gaugeColumn.GetPropertyBlock(block);
                block.SetColor(BaseColor, Color.Lerp(new Color(.05f, .09f, .11f, 1), gaugeLit, light));
                gaugeColumn.SetPropertyBlock(block);
            }
        }
    }
}
