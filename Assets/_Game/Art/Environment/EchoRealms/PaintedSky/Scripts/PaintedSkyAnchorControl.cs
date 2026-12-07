using UnityEngine;

namespace Shirel.EchoRealms.PaintedSky
{
    /// One projection anchor of Beyond the Painted Sky. Its aperture ring sits on a vertical axle (the fork) and has three
    /// stops; each stop aims the ring (fork yaw + ring pitch) at one of the three constellation marks. The dial on the plinth
    /// carries the three mark shapes as raised notches at the stops; the pointer on the axle foot shows the current stop.
    /// E at the capstan turns to the next stop (1.1 s ease-out, visibly moving at once). The lens glows when the anchor is
    /// aimed at its own mark (the plinth sigil). Shape + direction, never colour alone.
    public sealed class PaintedSkyAnchorControl : MonoBehaviour, IInteractable
    {
        [SerializeField] private PaintedSkyAnchors host;
        [SerializeField] private int index;
        [SerializeField] private Transform fork;
        [SerializeField] private Transform ring;
        [SerializeField] private Renderer lensRenderer;
        [SerializeField] private float[] stopYaw = new float[3];
        [SerializeField] private float[] stopPitch = new float[3];
        [SerializeField] private Vector3 interactOffset = new(0, 0, 1.6f);   // local: the capstan (approach) side

        const float MoveSeconds = 1.1f, GlowSeconds = 1.5f;
        int shown = -1;
        float fromYaw, toYaw, fromPitch, toPitch, moveAt = -10, pressedAt = -10, glow, glowTarget;
        AudioSource audioSource;
        MaterialPropertyBlock mpb;
        Color baseEmission = Color.white;

        public int Index => index;
        public int ShownPosition => shown;
        public float Yaw => fork ? fork.localEulerAngles.y : 0;
        public float LensGlow => glow;
        public string Prompt => "E - Turn the aperture ring";
        public Vector3 InteractPoint => transform.TransformPoint(interactOffset);
        public float InteractRange => host && !host.IsSolved ? 2.5f : -1f;
        public float StopYaw(int p) => stopYaw[p];
        public float StopPitch(int p) => stopPitch[p];

        void Awake()
        {
            mpb = new MaterialPropertyBlock();
            if (lensRenderer && lensRenderer.sharedMaterial && lensRenderer.sharedMaterial.HasProperty("_EmissionColor"))
                baseEmission = lensRenderer.sharedMaterial.GetColor("_EmissionColor");
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false; audioSource.spatialBlend = 1; audioSource.volume = .45f;
            audioSource.rolloffMode = AudioRolloffMode.Linear; audioSource.minDistance = 2; audioSource.maxDistance = 14;
        }

        void OnEnable() => DoorInteractor.Register(this);
        void OnDisable() => DoorInteractor.Unregister(this);

        public void Interact()
        {
            if (InteractRange < 0 || !host) return;
            pressedAt = Time.time;
            host.Press(index);
        }

        /// Called every frame by the host with the synced stop.
        public void Show(int position, bool snap, bool matched)
        {
            if (position != shown)
            {
                bool audible = !snap && shown >= 0;
                Current(out float y, out float p);
                shown = position;
                fromYaw = snap ? stopYaw[position] : y; toYaw = stopYaw[position];
                fromPitch = snap ? stopPitch[position] : p; toPitch = stopPitch[position];
                moveAt = snap ? -10 : Time.time;
                if (audible && audioSource) audioSource.PlayOneShot(Autumn.AutumnBrazierControl.TurnClip);
            }
            glowTarget = matched ? 1 : 0;
            glow = snap ? glowTarget : Mathf.MoveTowards(glow, glowTarget, Time.deltaTime / GlowSeconds);
            Animate();
        }

        void Current(out float yaw, out float pitch)
        {
            if (shown < 0) { yaw = stopYaw[0]; pitch = stopPitch[0]; return; }
            float t = Mathf.Clamp01((Time.time - moveAt) / MoveSeconds);
            float e = 1 - (1 - t) * (1 - t);
            yaw = Mathf.LerpAngle(fromYaw, toYaw, e); pitch = Mathf.Lerp(fromPitch, toPitch, e);
        }

        void Animate()
        {
            Current(out float yaw, out float pitch);
            float p = Time.time - pressedAt;   // local press response before the synced value returns: a 3 deg nudge
            if (p >= 0 && p < .3f && Time.time - moveAt > MoveSeconds) yaw += 3f * Mathf.Sin(p / .3f * Mathf.PI);
            if (fork) fork.localRotation = Quaternion.Euler(0, yaw, 0);
            if (ring) ring.localRotation = Quaternion.Euler(-pitch, 0, 0);
            if (lensRenderer)
            {
                lensRenderer.GetPropertyBlock(mpb);
                float s = Mathf.SmoothStep(0, 1, glow);
                mpb.SetColor("_EmissionColor", baseEmission * (.35f + .65f * s));
                lensRenderer.SetPropertyBlock(mpb);
            }
        }
    }
}
