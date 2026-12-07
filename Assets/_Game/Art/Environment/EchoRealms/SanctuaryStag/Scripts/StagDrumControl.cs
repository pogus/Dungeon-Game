using UnityEngine;

namespace Shirel.EchoRealms.Stag
{
    /// One drum stone of the Stag puzzle. The carved drum carries three inlaid faces at 0/120/240 deg (sun, moon, star);
    /// the face that points at the lake (the stone's local -Z) is the setting. On a press the drum starts turning at once
    /// (ease-out, 0.9 s for a third of a turn, about 70 % done at 0.4 s) with a soft grind. Solved: the inlays warm up over
    /// 3 s (emission x1.3, slow, no flash). The renderers stay on Light Layer 4 (no real light needed: the sun is baked).
    public sealed class StagDrumControl : MonoBehaviour, IInteractable
    {
        [SerializeField] private StagDrums host;
        [SerializeField] private int index;
        [SerializeField] private Transform drum;
        [SerializeField] private Renderer drumRenderer;
        [SerializeField] private Vector3 interactOffset = new(0, 0, -1.2f);   // local: the lake side of the stone

        const float TurnSeconds = .9f, SolveSeconds = 3f;
        int shown = -1;
        float turnFrom, turnTo, turnAt = -10, pressedAt = -10, solvedAt = -1;
        bool solvedSnap;
        AudioSource audioSource;
        MaterialPropertyBlock mpb;
        Color baseEmission = Color.white;

        public int Index => index;
        public int ShownFace => shown;
        public float DrumYaw => drum ? drum.localEulerAngles.y : 0;
        public string Prompt => "E - Turn the carved drum";
        public Vector3 InteractPoint => transform.TransformPoint(interactOffset);
        public float InteractRange => host && !host.IsSolved ? 2.5f : -1f;

        void Awake()
        {
            mpb = new MaterialPropertyBlock();
            if (drumRenderer && drumRenderer.sharedMaterial && drumRenderer.sharedMaterial.HasProperty("_EmissionColor"))
                baseEmission = drumRenderer.sharedMaterial.GetColor("_EmissionColor");
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false; audioSource.spatialBlend = 1; audioSource.volume = .45f;
            audioSource.rolloffMode = AudioRolloffMode.Linear; audioSource.minDistance = 2; audioSource.maxDistance = 18;
        }

        void OnEnable() => DoorInteractor.Register(this);
        void OnDisable() => DoorInteractor.Unregister(this);

        public void Interact()
        {
            if (InteractRange < 0 || !host) return;
            pressedAt = Time.time;
            host.Press(index);
        }

        /// Local yaw of the drum that puts face g toward the lake. Face g sits at drum-local yaw 120*g (face 0 = +Z); the
        /// drum's parent stone faces the lake with its local -Z, so the drum needs 180 - 120*g.
        public static float YawFor(int g) => 180f - 120f * g;

        /// Called every frame by the host with the synced face.
        public void Show(int face, bool snap, bool solved)
        {
            if (face != shown)
            {
                bool audible = !snap && shown >= 0;
                float now = CurrentYaw();
                shown = face;
                float to = YawFor(face);
                while (to > now) to -= 360f;                 // always turn the same way (clockwise from above)
                while (now - to > 360f) to += 360f;
                turnFrom = snap ? to : now; turnTo = to; turnAt = snap ? -10 : Time.time;
                if (audible && audioSource) audioSource.PlayOneShot(Autumn.AutumnBrazierControl.TurnClip);
            }
            if (solved && solvedAt < 0) { solvedAt = Time.time; solvedSnap = snap; }
            if (!solved) solvedAt = -1;
            Animate(solved);
        }

        float CurrentYaw()
        {
            if (shown < 0) return YawFor(0);
            float t = Mathf.Clamp01((Time.time - turnAt) / TurnSeconds);
            return Mathf.Lerp(turnFrom, turnTo, 1 - (1 - t) * (1 - t));
        }

        void Animate(bool solved)
        {
            float yaw = CurrentYaw();
            // press response on the pressing machine before the synced value returns: a 4 deg nudge in the turn direction
            float p = Time.time - pressedAt;
            if (p >= 0 && p < .3f && Time.time - turnAt > TurnSeconds) yaw -= 4f * Mathf.Sin(p / .3f * Mathf.PI);
            if (drum) drum.localRotation = Quaternion.Euler(0, yaw, 0);
            float s = !solved ? 0 : solvedSnap ? 1 : Mathf.SmoothStep(0, 1, (Time.time - solvedAt) / SolveSeconds);
            if (drumRenderer)
            {
                drumRenderer.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", baseEmission * (1 + .3f * s));
                drumRenderer.SetPropertyBlock(mpb);
            }
        }
    }
}
