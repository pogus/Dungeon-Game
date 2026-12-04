using UnityEngine;

namespace Shirel.EchoRealms.Grove
{
    /// B5b-2 survey stone (Forgotten Grove, end of the dry maintenance track). Cosmetic and local to each peer: E presses
    /// the sighting plate down (grounded response well inside 0.4 s), then one slow ripple runs over a bounded panel on the
    /// rock face behind the inlet and exposes the dressed temple joints and a chevron engraving aimed at the shrine recess.
    /// The lines hold, then fade slowly (no flashing: shader ramps are >= 0.5 s in, 3 s out). Repeatable once the fade
    /// has finished. Nothing here is networked and no collider moves except the small plate (the stone body stays solid).
    public sealed class GroveSurveyStone : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform plate;
        [SerializeField] private float plateDrop = .25f;
        [SerializeField] private Renderer revealPanel;
        [SerializeField] private AudioSource pressSound;
        [SerializeField] private AudioSource rippleSound;
        [SerializeField] private string prompt = "Press the survey plate";
        [Tooltip("Seconds from the press to the end of the fade (must match the reveal shader: ripple 2.2 + hold 4 + fade 3).")]
        [SerializeField] private float cycle = 9.4f;

        static readonly int RevealT = Shader.PropertyToID("_RevealT");
        Vector3 plateRest;
        float pressedAt = float.NegativeInfinity;
        MaterialPropertyBlock block;

        /// Time of the last accepted press (Time.time), for evidence/timing probes.
        public float PressedAt => pressedAt;
        public float PlateDisplacement => plate ? Vector3.Distance(plate.localPosition, plateRest) : 0f;
        public bool Busy => Time.time - pressedAt < cycle;

        public string Prompt => "E - " + prompt;
        public Vector3 InteractPoint => transform.position;
        public float InteractRange => Busy ? -1f : 2.5f;

        void Awake()
        {
            if (plate) plateRest = plate.localPosition;
            block = new MaterialPropertyBlock();
            SetReveal(-1f);
        }

        void OnEnable() => DoorInteractor.Register(this);
        void OnDisable() => DoorInteractor.Unregister(this);

        public void Interact()
        {
            if (Busy) return;
            pressedAt = Time.time;
            if (pressSound) pressSound.Play();
            if (rippleSound) rippleSound.PlayDelayed(.15f);
        }

        void Update()
        {
            float t = Time.time - pressedAt;
            if (plate)
            {
                // Down 0.25 m in 0.12 s (ease-out), held 1.2 s, back up over 1.6 s.
                float d = t < 0 ? 0 : t < .12f ? 1 - (1 - t / .12f) * (1 - t / .12f) : t < 1.32f ? 1 : t < 2.92f ? 1 - Smooth((t - 1.32f) / 1.6f) : 0;
                plate.localPosition = plateRest + Vector3.down * plateDrop * d;
            }
            SetReveal(t >= 0 && t < cycle ? t : -1f);
        }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }

        void SetReveal(float t)
        {
            if (!revealPanel) return;
            revealPanel.GetPropertyBlock(block);
            block.SetFloat(RevealT, t);
            revealPanel.SetPropertyBlock(block);
            // Hidden between reveals: no transparent draw cost while idle.
            revealPanel.enabled = t >= 0;
        }
    }
}
