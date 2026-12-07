using UnityEngine;

namespace Shirel.EchoRealms.Guardian
{
    /// One counterweight lever of the Sleeping Guardian puzzle. The arm swings about its local x axis between three
    /// notches in a stone quadrant: 0 low (triangle down, north end down), 1 middle (disc, level), 2 high (triangle up,
    /// north end up). On a press the arm starts moving at once (ease-out, 0.9 s per notch, about 70 % at 0.4 s) with a soft
    /// stone thud. Solved: the arm's bronze fittings warm up over 3 s (emission x1.3). Position = shape + angle, never colour.
    public sealed class GuardianLeverControl : MonoBehaviour, IInteractable
    {
        [SerializeField] private GuardianLevers host;
        [SerializeField] private int index;
        [SerializeField] private Transform arm;
        [SerializeField] private Renderer armRenderer;
        [SerializeField] private Vector3 interactOffset = new(1.3f, 0, 0);   // local: the quadrant (east) side

        const float MoveSeconds = .9f, SolveSeconds = 3f;
        int shown = -1;
        float fromA, toA, moveAt = -10, pressedAt = -10, solvedAt = -1;
        bool solvedSnap;
        AudioSource audioSource;
        MaterialPropertyBlock mpb;
        Color baseEmission = Color.white;

        public int Index => index;
        public int ShownPosition => shown;
        public float ArmAngle => arm ? Mathf.DeltaAngle(0, arm.localEulerAngles.x) : 0;
        public string Prompt => "E - Move the counterweight lever";
        public Vector3 InteractPoint => transform.TransformPoint(interactOffset);
        public float InteractRange => host && !host.IsSolved ? 2.5f : -1f;

        /// Local x rotation of the arm for a notch. Unity +x rotation tips +z (north end) down.
        public static float AngleFor(int p) => 35f - 35f * p;

        void Awake()
        {
            mpb = new MaterialPropertyBlock();
            if (armRenderer && armRenderer.sharedMaterial && armRenderer.sharedMaterial.HasProperty("_EmissionColor"))
                baseEmission = armRenderer.sharedMaterial.GetColor("_EmissionColor");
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

        /// Called every frame by the host with the synced position.
        public void Show(int position, bool snap, bool solved)
        {
            if (position != shown)
            {
                bool audible = !snap && shown >= 0;
                float now = Current();
                shown = position;
                fromA = snap ? AngleFor(position) : now; toA = AngleFor(position); moveAt = snap ? -10 : Time.time;
                if (audible && audioSource) audioSource.PlayOneShot(Autumn.AutumnBrazierControl.TurnClip);
            }
            if (solved && solvedAt < 0) { solvedAt = Time.time; solvedSnap = snap; }
            if (!solved) solvedAt = -1;
            Animate(solved);
        }

        float Current()
        {
            if (shown < 0) return AngleFor(0);
            float t = Mathf.Clamp01((Time.time - moveAt) / MoveSeconds);
            return Mathf.Lerp(fromA, toA, 1 - (1 - t) * (1 - t));
        }

        void Animate(bool solved)
        {
            float a = Current();
            float p = Time.time - pressedAt;   // local press response before the synced value returns: a 3 deg nudge
            if (p >= 0 && p < .3f && Time.time - moveAt > MoveSeconds) a -= 3f * Mathf.Sin(p / .3f * Mathf.PI);
            if (arm) arm.localRotation = Quaternion.Euler(a, 0, 0);
            float s = !solved ? 0 : solvedSnap ? 1 : Mathf.SmoothStep(0, 1, (Time.time - solvedAt) / SolveSeconds);
            if (armRenderer)
            {
                armRenderer.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", baseEmission * (1 + .3f * s));
                armRenderer.SetPropertyBlock(mpb);
            }
        }
    }
}
