using UnityEngine;

namespace Shirel.EchoRealms.Autumn
{
    /// One brazier of the Autumn puzzle. Its bronze shutter drum carries three glyph panels at 0/120/240 deg; the glyph
    /// that faces the approach (local +Z) is the brazier's setting. Visual timing: on a press the drum starts turning at
    /// once (ease-out, 0.9 s for a third of a turn, ~70 % done at 0.4 s); the fire light dims gently to 75 % while the
    /// panels pass and recovers over 1.2 s (only ever darker than steady: no flash). Solved: light and flame warm over 3 s.
    public sealed class AutumnBrazierControl : MonoBehaviour, IInteractable
    {
        [SerializeField] private AutumnBraziers host;
        [SerializeField] private int index;
        [SerializeField] private Transform drum;
        [SerializeField] private Renderer flame;
        [SerializeField] private Light fireLight;
        [SerializeField] private Color solvedLight = new(1f, .62f, .26f);

        const float TurnSeconds = .9f, DimSeconds = 1.2f, SolveSeconds = 3f;
        int shown = -1;
        float turnFrom, turnTo, turnAt = -10, pressedAt = -10, solvedAt = -1;
        bool solvedSnap;
        float baseIntensity;
        Color baseColor, flameEmission;
        AudioSource audioSource;
        MaterialPropertyBlock mpb;

        public int Index => index;
        public int ShownGlyph => shown;
        public float DrumYaw => drum ? drum.localEulerAngles.y : 0;
        public string Prompt => "E - Turn the shutter";
        public Vector3 InteractPoint => transform.position;
        public float InteractRange => host && !host.IsSolved ? 2.5f : -1f;

        void Awake()
        {
            mpb = new MaterialPropertyBlock();
            baseIntensity = fireLight ? fireLight.intensity : 0;
            baseColor = fireLight ? fireLight.color : Color.white;
            flameEmission = flame && flame.sharedMaterial && flame.sharedMaterial.HasProperty("_EmissionColor") ? flame.sharedMaterial.GetColor("_EmissionColor") : Color.white;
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

        /// Yaw of the drum that puts glyph g in front (panel g sits at +120*g deg on the drum).
        public static float YawFor(int g) => -120f * g;

        /// Called every frame by the host with the synced glyph.
        public void Show(int glyph, bool snap, bool solved)
        {
            if (glyph != shown)
            {
                bool audible = !snap && shown >= 0;
                float now = CurrentYaw();
                shown = glyph;
                // always turn forward (clockwise seen from above) by the short way to the new setting
                float to = YawFor(glyph);
                while (to > now) to -= 360f;
                while (now - to > 360f) to += 360f;
                turnFrom = snap ? to : now; turnTo = to; turnAt = snap ? -10 : Time.time;
                if (audible && audioSource) audioSource.PlayOneShot(TurnClip);
            }
            if (solved && solvedAt < 0) { solvedAt = Time.time; solvedSnap = snap; }
            if (!solved) solvedAt = -1;
            Animate(solved);
        }

        float CurrentYaw()
        {
            if (shown < 0) return 0;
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
            float td = Time.time - turnAt;
            float dim = td >= 0 && td < DimSeconds ? 1 - .25f * Mathf.Sin(td / DimSeconds * Mathf.PI) : 1;
            float s = !solved ? 0 : solvedSnap ? 1 : Mathf.SmoothStep(0, 1, (Time.time - solvedAt) / SolveSeconds);
            if (fireLight)
            {
                fireLight.color = Color.Lerp(baseColor, solvedLight, s);
                fireLight.intensity = baseIntensity * dim * (1 + .25f * s);
            }
            if (flame)
            {
                flame.GetPropertyBlock(mpb);
                var e = Color.Lerp(flameEmission, new Color(1f, .7f, .3f), s * .6f) * Mathf.Lerp(1f, .85f, 1 - dim);
                mpb.SetColor("_EmissionColor", e);
                flame.SetPropertyBlock(mpb);
            }
        }

        // ── synthesized soft sounds (no audio assets) ──────────────────────
        static AudioClip turnClip, chordClip;
        public static AudioClip TurnClip { get { if (!turnClip) turnClip = Grind("Autumn shutter turn", .7f); return turnClip; } }
        public static AudioClip ChordClip { get { if (!chordClip) chordClip = Chime("Autumn solved", new[] { 261.6f, 329.6f, 392f, 523.3f }, 3.4f); return chordClip; } }
        static AudioClip Grind(string name, float seconds)
        {
            const int rate = 44100;
            int n = (int)(rate * seconds);
            var data = new float[n];
            var rng = new System.Random(7);
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Min(1, t / .05f) * Mathf.Exp(-t * 4.5f);
                lp += ((float)rng.NextDouble() * 2 - 1 - lp) * .08f;
                data[i] = (lp * .6f + .25f * Mathf.Sin(2 * Mathf.PI * 110 * t) * Mathf.Exp(-t * 6)) * env * .5f;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false); clip.SetData(data, 0); return clip;
        }
        static AudioClip Chime(string name, float[] freqs, float seconds)
        {
            const int rate = 44100;
            int n = (int)(rate * seconds);
            var data = new float[n];
            for (int f = 0; f < freqs.Length; f++)
            {
                float start = f * .12f;
                for (int i = (int)(start * rate); i < n; i++)
                {
                    float t = i / (float)rate - start;
                    float env = Mathf.Min(1, t / .06f) * Mathf.Exp(-t * 1.6f);
                    data[i] += (Mathf.Sin(2 * Mathf.PI * freqs[f] * t) + .25f * Mathf.Sin(2 * Mathf.PI * freqs[f] * 2.01f * t) * Mathf.Exp(-t * 3)) * env * .2f / Mathf.Sqrt(freqs.Length);
                }
            }
            var clip = AudioClip.Create(name, n, 1, rate, false); clip.SetData(data, 0); return clip;
        }
    }
}
