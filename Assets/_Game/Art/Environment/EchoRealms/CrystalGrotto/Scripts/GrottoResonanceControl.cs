using UnityEngine;

namespace Shirel.EchoRealms.Grotto
{
    /// One touchable part of the Grotto puzzle: a resonator (index 0..2, shows its tone as colour AND shape) or the commit
    /// stone (index 3). Visual timing: the new tone shape grows in within 0.3 s (the press response), the glow collar and
    /// light follow with a slow 1.2 s colour fade. Brightness never jumps above its steady level (no flash).
    public sealed class GrottoResonanceControl : MonoBehaviour, IInteractable
    {
        [SerializeField] private GrottoResonance host;
        [SerializeField] private int index;
        [SerializeField] private Transform[] shapes;      // per tone (resonators only)
        [SerializeField] private Renderer[] glow;         // collar / inlay ring
        [SerializeField] private Light glowLight;
        [SerializeField] private Transform pressPart;      // bobs (resonator shapes holder) or dips (commit top)
        [SerializeField] private Color idleColor = new(.7f, .88f, 1f);

        const float GrowSeconds = .3f, ShrinkSeconds = .2f, GlowFadeSeconds = 1.2f;
        int shown = -1, previous = -1;
        float changedAt = -10, pressedAt = -10, resetAt = -10;
        Color glowFrom, glowTo, glowNow;
        float baseLight;
        Vector3 pressRest;
        AudioSource audioSource;
        MaterialPropertyBlock mpb;
        Color[] shapeEmission;

        public int Index => index;
        public int ShownTone => shown;
        public string Prompt => index == GrottoResonance.CommitControl ? "E - Sound the chord" : "E - Tune the resonator";
        public Vector3 InteractPoint => transform.position;
        public float InteractRange => host && !host.IsSolved ? 2.5f : -1f;

        void Awake()
        {
            mpb = new MaterialPropertyBlock();
            if (pressPart) pressRest = pressPart.localPosition;
            baseLight = glowLight ? glowLight.intensity : 0;
            glowNow = glowFrom = glowTo = idleColor;
            shapeEmission = new Color[shapes?.Length ?? 0];
            for (int i = 0; i < shapeEmission.Length; i++)
            {
                var r = shapes[i] ? shapes[i].GetComponent<Renderer>() : null;
                shapeEmission[i] = r && r.sharedMaterial && r.sharedMaterial.HasProperty("_EmissionColor") ? r.sharedMaterial.GetColor("_EmissionColor") : Color.white;
            }
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false; audioSource.spatialBlend = 1; audioSource.volume = .45f;
            audioSource.rolloffMode = AudioRolloffMode.Linear; audioSource.minDistance = 2; audioSource.maxDistance = 24;
        }

        void OnEnable() => DoorInteractor.Register(this);
        void OnDisable() => DoorInteractor.Unregister(this);

        public void Interact()
        {
            if (InteractRange < 0 || !host) return;
            pressedAt = Time.time;
            host.Press(index);
        }

        /// Called every frame by the host with the synced tone (commit: tone ignored).
        public void Show(int tone, bool snap, bool solved)
        {
            if (index < GrottoResonance.CommitControl && tone != shown)
            {
                previous = snap || shown < 0 ? -1 : shown;
                bool audible = !snap && shown >= 0;
                shown = tone;
                changedAt = snap ? -10 : Time.time;
                glowFrom = snap ? GrottoResonance.ToneColors[tone] : glowNow;
                glowTo = GrottoResonance.ToneColors[tone];
                if (audible && audioSource) audioSource.PlayOneShot(GrottoResonance.ToneClip(tone));
            }
            Animate(solved);
        }

        public void PlayReset()
        {
            resetAt = Time.time;
            if (audioSource) audioSource.PlayOneShot(GrottoResonance.ResetClip, .8f);
        }

        public void PlaySolved(bool snap)
        {
            if (!snap && audioSource) audioSource.PlayOneShot(GrottoResonance.SolvedClip);
        }

        void Animate(bool solved)
        {
            float t = Time.time - changedAt;
            if (shapes != null)
                for (int k = 0; k < shapes.Length; k++)
                {
                    if (!shapes[k]) continue;
                    float s = k == shown ? Mathf.Lerp(.55f, 1f, Mathf.SmoothStep(0, 1, t / GrowSeconds))
                            : k == previous ? 1 - Mathf.SmoothStep(0, 1, t / ShrinkSeconds) : 0;
                    bool on = s > .01f;
                    if (shapes[k].gameObject.activeSelf != on) shapes[k].gameObject.SetActive(on);
                    if (!on) continue;
                    shapes[k].localScale = Vector3.one * s;
                    shapes[k].localRotation = Quaternion.Euler(0, Time.time * 14f + k * 40f, 0);
                    var r = shapes[k].GetComponent<Renderer>();
                    if (r)
                    {
                        float a = k == shown ? Mathf.SmoothStep(.35f, 1f, t / GrowSeconds) : s;
                        r.GetPropertyBlock(mpb);
                        mpb.SetColor("_EmissionColor", shapeEmission[k] * a);
                        r.SetPropertyBlock(mpb);
                    }
                }

            // Glow collar: slow colour fade to the tone (resonators) or idle/solved colour (commit).
            Color target = index < GrottoResonance.CommitControl ? glowTo : solved ? new Color(.55f, 1f, 1f) : idleColor;
            if (index == GrottoResonance.CommitControl && glowTo != target) { glowFrom = glowNow; glowTo = target; changedAt = Time.time; t = 0; }
            glowNow = Color.Lerp(glowFrom, glowTo, Mathf.SmoothStep(0, 1, t / GlowFadeSeconds));
            // Gentle reset: the commit ring dims to 45 % and recovers over 1.6 s (only ever darker, never a flash).
            float dim = 1 - .55f * Mathf.Clamp01(1 - Mathf.Abs((Time.time - resetAt) - .4f) / 1.2f);
            float level = (solved ? 1f : .8f) * dim;
            if (glow != null)
                foreach (var g in glow)
                {
                    if (!g) continue;
                    g.GetPropertyBlock(mpb);
                    mpb.SetColor("_EmissionColor", glowNow * level);
                    mpb.SetColor("_BaseColor", glowNow * (.55f + .3f * level));
                    g.SetPropertyBlock(mpb);
                }
            if (glowLight) { glowLight.color = glowNow; glowLight.intensity = baseLight * level * (solved ? 1.25f : 1f); }

            // Press response on the pressing machine: resonator shapes bob up 6 cm, the commit top dips 5 cm (0.35 s).
            if (pressPart)
            {
                float p = Time.time - pressedAt;
                float bob = p < 0 || p > .35f ? 0 : Mathf.Sin(p / .35f * Mathf.PI);
                pressPart.localPosition = pressRest + Vector3.up * (index == GrottoResonance.CommitControl ? -.05f : .06f) * bob;
            }
        }
    }
}
