using UnityEngine;

namespace Shirel.EchoRealms.PaintedSky
{
    /// B8d Beyond the Painted Sky puzzle. Three projection anchors (room controls 0..2), each with three aperture stops aimed
    /// at the three constellation marks in the north sky (triangle, diamond, ring of five). An anchor aimed at its own mark
    /// (the sigil on its plinth) shows a soft beam from the mark into its lens and from the lens to the centre node above
    /// the Heart. Server authoritative through LevelSession (same path as the Grotto/Autumn/Stag/Guardian): when a turn
    /// leaves all three aimed right, the server resolves the reward TempleRoomAction once per floor (its
    /// onAuthoritativeResolve is the reward hook). Offline (no network, Studio play test) the same rules run locally.
    /// Solve (all slow fades, no flash): a beam rises from the centre node to the outline base (0-1.5 s), the temple outline
    /// traces itself in the sky (0.8-6 s), the hidden bridge rises out of the clouds to the cache island (4-9 s), the
    /// alcove seal lifts (6-9 s), the cache crystal and its light fade in. Late join inside lateJoinWindow snaps everything.
    public sealed class PaintedSkyAnchors : MonoBehaviour, IRoomControlHost
    {
        public const int Count = 3, Positions = 3;

        [SerializeField] private PaintedSkyAnchorControl[] anchors = new PaintedSkyAnchorControl[3];
        [SerializeField] private int[] target = { 2, 1, 0 };
        [SerializeField] private TempleRoomAction reward;
        [SerializeField] private Renderer[] beamsIn = new Renderer[3];    // mark -> lens, per anchor
        [SerializeField] private Renderer[] beamsOut = new Renderer[3];   // lens -> centre node, per anchor
        [SerializeField] private Renderer[] marks = new Renderer[3];      // the mark each anchor must aim at (by anchor)
        [SerializeField] private Renderer heartBeam;                      // centre node -> outline base
        [SerializeField] private Renderer[] outline;                      // core + glow ribbons (_Reveal 0..1.05)
        [SerializeField] private Transform hiddenBridge;
        [SerializeField] private float bridgeRise = 12f;
        [SerializeField] private Transform seal;
        [SerializeField] private float sealLift = 3.3f;
        [SerializeField] private Renderer[] revealRenderers;              // cache crystal: emission 0 -> base
        [SerializeField] private Light revealLight;
        [SerializeField] private float markRest = .32f, beamIntensity = 1f;
        [SerializeField] private float lateJoinWindow = 1f;

        public static int RewardHookCount;
        public static string LastServerEvent = "";
        static readonly int Reveal = Shader.PropertyToID("_Reveal"), Intensity = Shader.PropertyToID("_Intensity");

        int room = -1, rewardAction, foundSerial = -2;
        float readyAt, nextFind, solvedSeenAt = -1;
        bool solvedSnapped, wasSolved;
        readonly int[] local = new int[Count];
        readonly float[] beam = new float[Count];
        bool localSolved;
        MaterialPropertyBlock mpb;
        Color[] revealEmission;
        float revealIntensity;
        Vector3 bridgeRest, sealRest;
        AudioSource audioSource;

        public bool IsSolved => reward ? reward.Resolved : localSolved;
        public int RoomIndex => room;
        public int Target(int i) => target[i];
        public PaintedSkyAnchorControl Anchor(int i) => anchors[i];
        public float Beam(int i) => beam[i];
        bool Online => room >= 0 && LevelSession.Instance && LevelSession.Instance.RoomControlsNetworked && LevelDirector.Instance;
        bool SessionOnline => LevelSession.Instance && LevelSession.Instance.RoomControlsNetworked;
        public int Position(int i) => Online ? Mathf.Max(0, LevelSession.Instance.GetRoomControl(room, i)) % Positions : local[i];
        bool Snapping => Time.time - readyAt <= lateJoinWindow;
        public float OutlineProgress { get; private set; }
        public float BridgeProgress { get; private set; }
        public float RevealProgress { get; private set; }

        void Awake()
        {
            mpb = new MaterialPropertyBlock();
            revealEmission = new Color[revealRenderers?.Length ?? 0];
            for (int i = 0; i < revealEmission.Length; i++)
            {
                var m = revealRenderers[i] ? revealRenderers[i].sharedMaterial : null;
                revealEmission[i] = m && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.white;
            }
            revealIntensity = revealLight ? revealLight.intensity : 0;
            if (hiddenBridge) bridgeRest = hiddenBridge.localPosition;
            if (seal) sealRest = seal.localPosition;
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false; audioSource.spatialBlend = 0; audioSource.volume = .5f;
            lastT = -1;
            ApplyReveal(0);
            for (int i = 0; i < Count; i++) SetLine(beamsIn[i], 0);
            for (int i = 0; i < Count; i++) SetLine(beamsOut[i], 0);
        }

        void OnEnable() { readyAt = Time.time; foundSerial = -2; room = -1; }

        void FindRoom()
        {
            if (Time.time < nextFind) return;
            nextFind = Time.time + .5f;
            var director = LevelDirector.Instance;
            if (!director || !director.Floor || director.GeneratedSerial == foundSerial) return;
            for (int i = 0; i < 400; i++)
            {
                var placed = director.Floor.GetPlacedRoom(i);
                if (!placed || !transform.IsChildOf(placed.transform)) continue;
                room = i; foundSerial = director.GeneratedSerial; readyAt = Time.time;
                var actions = placed.GetComponentsInChildren<TempleRoomAction>(true);
                rewardAction = System.Array.IndexOf(actions, reward);
                return;
            }
        }

        // ── input ─────────────────────────────────────────────────────────
        /// Called by an anchor on the machine of the player who pressed it.
        public void Press(int control)
        {
            if (IsSolved) return;
            if (SessionOnline)
            {
                if (room >= 0) LevelSession.Instance.RequestRoomControl(room, control);
                return;
            }
            Apply(control);
        }

        public void ServerInteract(int roomIndex, int control, Vector3 playerFeet)
        {
            if (control < 0 || control >= Count) return;
            var c = anchors[control];
            if (!c) return;
            Vector3 d = c.InteractPoint - playerFeet;
            if (Mathf.Abs(d.y) > 3f || new Vector2(d.x, d.z).sqrMagnitude > 2.5f * 2.5f) { LastServerEvent = $"refused {control} reach"; return; }
            if (room < 0) room = roomIndex;
            Apply(control);
        }

        void Apply(int control)
        {
            if (IsSolved) { LastServerEvent = $"ignored {control} solved"; return; }
            int v = (Position(control) + 1) % Positions;
            if (Online) LevelSession.Instance.ServerSetRoomControl(room, control, v);
            else local[control] = v;
            bool match = true;
            for (int i = 0; i < Count; i++) match &= (i == control ? v : Position(i)) == target[i];
            LastServerEvent = $"turn {control} -> stop {v}";
            if (!match) return;
            if (Online) LevelSession.Instance.ServerResolveRoomAction(room, rewardAction);
            else { localSolved = true; if (reward) reward.Resolve(authoritative: true); }
            LastServerEvent += " solved";
        }

        /// Reward hook target (wired to the reward TempleRoomAction's onAuthoritativeResolve by the builder).
        public void OnRewardHook()
        {
            RewardHookCount++;
            Debug.Log($"[PaintedSkyAnchors] reward hook fired ({RewardHookCount})");
        }

        // ── presentation ──────────────────────────────────────────────────
        void Update()
        {
            if (SessionOnline) FindRoom();
            bool snap = Snapping, solved = IsSolved;
            for (int i = 0; i < Count; i++)
            {
                bool matched = Position(i) == target[i];
                if (anchors[i]) anchors[i].Show(Position(i), snap, matched || solved);
                float goal = matched || solved ? 1 : 0;
                beam[i] = snap ? goal : Mathf.MoveTowards(beam[i], goal, Time.deltaTime / 1.5f);
                float s = Mathf.SmoothStep(0, 1, beam[i]);
                SetLine(beamsIn[i], s * .8f * beamIntensity);
                SetLine(beamsOut[i], s * beamIntensity);
                SetLine(marks[i], markRest + (1 - markRest) * s);
            }
            if (solved && !wasSolved)
            {
                solvedSeenAt = Time.time; solvedSnapped = snap;
                if (!snap && audioSource) audioSource.PlayOneShot(Autumn.AutumnBrazierControl.ChordClip);
            }
            wasSolved = solved;
            float t = !solved ? 0 : solvedSnapped ? 99 : Time.time - solvedSeenAt;
            ApplyReveal(t);
        }

        void SetLine(Renderer r, float intensity, float reveal = 2f)
        {
            if (!r) return;
            r.GetPropertyBlock(mpb);
            mpb.SetFloat(Intensity, intensity);
            mpb.SetFloat(Reveal, reveal);
            r.SetPropertyBlock(mpb);
            bool on = intensity > .002f;
            if (r.enabled != on) r.enabled = on;
        }

        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - a) / Mathf.Max(.01f, b - a)));

        float lastT = -1;
        void ApplyReveal(float t)
        {
            if (Mathf.Approximately(t, lastT) || (t > 14 && lastT > 14)) return;
            lastT = t;
            float hb = Ease(0, 1.5f, t);
            if (heartBeam) SetLine(heartBeam, hb, t <= 0 ? 0 : Mathf.Clamp01(t / 1.2f) * 1.05f);
            float o = Mathf.Clamp01((t - .8f) / 5.2f);
            OutlineProgress = o;
            if (outline != null) foreach (var r in outline) SetLine(r, t <= .8f ? 0 : 1, Mathf.SmoothStep(0, 1.06f, o));
            float b = Ease(4f, 9f, t);
            // visibly moving at once: blend a gentle ease-out start into the smoothstep
            BridgeProgress = b;
            if (hiddenBridge)
            {
                hiddenBridge.localPosition = bridgeRest + Vector3.up * bridgeRise * b;
                hiddenBridge.gameObject.SetActive(t > 3.9f);
            }
            float sl = Ease(6f, 9f, t);
            if (seal) seal.localPosition = sealRest + Vector3.up * sealLift * sl;
            float glow = Ease(7f, 9.5f, t);
            for (int i = 0; i < revealEmission.Length; i++)
            {
                var rr = revealRenderers[i];
                if (!rr) continue;
                rr.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", revealEmission[i] * glow);
                rr.SetPropertyBlock(mpb);
            }
            if (revealLight) { revealLight.intensity = revealIntensity * glow; revealLight.enabled = glow > .001f; }
            RevealProgress = Mathf.Min(o, Mathf.Min(b, sl));
        }
    }
}
