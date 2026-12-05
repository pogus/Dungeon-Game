using UnityEngine;

namespace Shirel.EchoRealms.Grotto
{
    /// B7b Crystal Grotto puzzle: three stone-tuned resonators (3 tones each) and one shared commit stone.
    /// Server authoritative through LevelSession: resonator tones are room controls 0..2, control 4 counts wrong commits
    /// (clients play the gentle reset), and the solved state is the reward TempleRoomAction (resolvedRoomActions), whose
    /// onAuthoritativeResolve is the reward hook. The reward action is not pressable (its prerequisite is itself).
    /// Offline (no network, Studio play test) the same rules run on a local copy of the state.
    /// Late join: state seen within lateJoinWindow of the room becoming ready is snapped (no fades, no sounds).
    public sealed class GrottoResonance : MonoBehaviour, IRoomControlHost
    {
        public const int ToneCount = 3, CommitControl = 3, AttemptControl = 4;
        public static readonly Color[] ToneColors = { new(.3f, .95f, 1f), new(.76f, .52f, 1f), new(1f, .8f, .4f) };
        public static readonly string[] ToneNames = { "spire", "diamond", "fork" };

        [SerializeField] private GrottoResonanceControl[] resonators = new GrottoResonanceControl[3];
        [SerializeField] private GrottoResonanceControl commit;
        [SerializeField] private int[] target = { 1, 2, 0 };
        [SerializeField] private TempleRoomAction reward;
        [SerializeField] private Renderer[] brightenRenderers;
        [SerializeField] private Light[] brightenLights;
        [SerializeField] private float brightenSeconds = 3f;
        [SerializeField] private float lateJoinWindow = 1f;

        /// Test readouts: reward hook invocations on this machine (server or standalone only) and the last server log.
        public static int RewardHookCount;
        public static string LastServerEvent = "";

        int room = -1, rewardAction, foundSerial = -2;
        float readyAt, nextFind, solvedSeenAt = -1;
        bool solvedSnapped, wasSolved;
        int lastAttempts = -1;
        readonly int[] local = new int[ToneCount];
        int localAttempts;
        bool localSolved;
        MaterialPropertyBlock mpb;
        Color[] baseColor, baseEmission;
        float[] baseIntensity;

        public bool IsSolved => reward ? reward.Resolved : localSolved;
        public int RoomIndex => room;
        public int Target(int i) => target[i];
        public GrottoResonanceControl Resonator(int i) => resonators[i];
        public GrottoResonanceControl Commit => commit;
        bool Online => room >= 0 && LevelSession.Instance && LevelSession.Instance.RoomControlsNetworked && LevelDirector.Instance;
        bool SessionOnline => LevelSession.Instance && LevelSession.Instance.RoomControlsNetworked;

        public int Tone(int i) => Online ? Mathf.Max(0, LevelSession.Instance.GetRoomControl(room, i)) % ToneCount : local[i];
        int Attempts => Online ? Mathf.Max(0, LevelSession.Instance.GetRoomControl(room, AttemptControl)) : localAttempts;
        bool Snapping => Time.time - readyAt <= lateJoinWindow;

        void Awake()
        {
            mpb = new MaterialPropertyBlock();
            int n = brightenRenderers?.Length ?? 0;
            baseColor = new Color[n]; baseEmission = new Color[n];
            for (int i = 0; i < n; i++)
            {
                var m = brightenRenderers[i] ? brightenRenderers[i].sharedMaterial : null;
                baseColor[i] = m && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                baseEmission[i] = m && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            }
            baseIntensity = new float[brightenLights?.Length ?? 0];
            for (int i = 0; i < baseIntensity.Length; i++) baseIntensity[i] = brightenLights[i] ? brightenLights[i].intensity : 0;
        }

        void OnEnable() { readyAt = Time.time; foundSerial = -2; room = -1; }

        /// The room index this prefab instance has on the generated floor (needed for the synced state).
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
        /// Called by a control on the machine of the player who pressed it.
        public void Press(int control)
        {
            if (IsSolved) return;
            if (SessionOnline)
            {
                if (room >= 0) LevelSession.Instance.RequestRoomControl(room, control);
                return;
            }
            Apply(control);   // offline / Studio play test
        }

        public void ServerInteract(int roomIndex, int control, Vector3 playerFeet)
        {
            if (control < 0 || control > CommitControl) return;
            var c = control < CommitControl ? resonators[control] : commit;
            if (!c) return;
            Vector3 d = c.InteractPoint - playerFeet;
            if (Mathf.Abs(d.y) > 3f || new Vector2(d.x, d.z).sqrMagnitude > 2.5f * 2.5f) { LastServerEvent = $"refused {control} reach"; return; }
            if (room < 0) room = roomIndex;
            Apply(control);
        }

        void Apply(int control)
        {
            if (IsSolved) { LastServerEvent = $"ignored {control} solved"; return; }
            if (control < CommitControl)
            {
                int v = (Tone(control) + 1) % ToneCount;
                Set(control, v);
                LastServerEvent = $"tone {control} -> {v}";
                return;
            }
            bool match = true;
            for (int i = 0; i < ToneCount; i++) match &= Tone(i) == target[i];
            if (match)
            {
                if (Online) LevelSession.Instance.ServerResolveRoomAction(room, rewardAction);
                else { localSolved = true; if (reward) reward.Resolve(authoritative: true); }
                LastServerEvent = "commit solved";
            }
            else
            {
                for (int i = 0; i < ToneCount; i++) Set(i, 0);
                Set(AttemptControl, (Attempts + 1) & 0xFF);
                LastServerEvent = "commit reset";
            }
        }

        void Set(int control, int value)
        {
            if (Online) LevelSession.Instance.ServerSetRoomControl(room, control, value);
            else if (control < ToneCount) local[control] = value;
            else if (control == AttemptControl) localAttempts = value;
        }

        /// Reward hook target (wired to the reward TempleRoomAction's onAuthoritativeResolve by the builder).
        public void OnRewardHook()
        {
            RewardHookCount++;
            Debug.Log($"[GrottoResonance] reward hook fired ({RewardHookCount})");
        }

        // ── presentation ──────────────────────────────────────────────────
        void Update()
        {
            if (SessionOnline) FindRoom();
            bool snap = Snapping;
            for (int i = 0; i < ToneCount; i++) if (resonators[i]) resonators[i].Show(Tone(i), snap, IsSolved);

            int attempts = Attempts;
            if (lastAttempts >= 0 && attempts != lastAttempts && !snap && commit) commit.PlayReset();
            lastAttempts = attempts;

            bool solved = IsSolved;
            if (solved && !wasSolved)
            {
                solvedSeenAt = Time.time;
                solvedSnapped = snap;
                if (commit) commit.PlaySolved(snap);
            }
            wasSolved = solved;
            if (commit) commit.Show(0, snap, solved);
            float k = !solved ? 0 : solvedSnapped ? 1 : Mathf.SmoothStep(0, 1, (Time.time - solvedSeenAt) / brightenSeconds);
            Brighten(k);
        }

        // Brighten keeps the hue (B7c: saturate + cap, see SolvedEmission; v13 x1.35 emission / x1.15 albedo still went white).
        float lastK = -1;
        void Brighten(float k)
        {
            if (Mathf.Approximately(k, lastK)) return;
            lastK = k;
            for (int i = 0; i < baseColor.Length; i++)
            {
                var r = brightenRenderers[i];
                if (!r) continue;
                r.GetPropertyBlock(mpb);
                var bc = baseColor[i]; var e = baseEmission[i];
                mpb.SetColor("_BaseColor", Color.Lerp(bc, SolvedAlbedo(bc), k));
                mpb.SetColor("_EmissionColor", Color.Lerp(e, SolvedEmission(e), k));
                r.SetPropertyBlock(mpb);
            }
            // B7c: the light right over the hero only rises a little (it pushed the hero's own faces to white).
            for (int i = 0; i < baseIntensity.Length; i++)
                if (brightenLights[i]) brightenLights[i].intensity = baseIntensity[i] * (1 + (brightenLights[i].name == "Crystal glow hero" ? .15f : .8f) * k);
        }

        // B7c solved look: deepen the colour instead of adding white. Same hue, more saturation, and the emission's
        // brightest channel capped at 0.84 (HDR is off: anything past 1 clips, and v13's x1.35 pushed the hero to white).
        public const float SolvedEmissionCap = .84f;
        public static Color SolvedEmission(Color e)
        {
            Color.RGBToHSV(e, out float h, out float s, out float v);
            if (v <= 0) return e;
            var c = Color.HSVToRGB(h, Mathf.Min(1, s * 1.6f + .15f), Mathf.Min(SolvedEmissionCap, v * 1.35f + .03f));
            c.a = 1; return c;
        }
        public static Color SolvedAlbedo(Color bc)
        {
            Color.RGBToHSV(bc, out float h, out float s, out float v);
            var c = Color.HSVToRGB(h, Mathf.Min(1, s * 1.5f + .1f), Mathf.Min(.9f, v));
            c.a = bc.a; return c;
        }

        // ── synthesized soft sounds (no audio assets) ──────────────────────
        static AudioClip[] toneClips;
        static AudioClip solvedClip, resetClip;
        public static AudioClip ToneClip(int i) { Clips(); return toneClips[i]; }
        public static AudioClip SolvedClip { get { Clips(); return solvedClip; } }
        public static AudioClip ResetClip { get { Clips(); return resetClip; } }
        static void Clips()
        {
            if (toneClips != null) return;
            toneClips = new[] { Chime("Grotto tone spire", new[] { 392f }, 1.6f), Chime("Grotto tone diamond", new[] { 493.9f }, 1.6f), Chime("Grotto tone fork", new[] { 587.3f }, 1.6f) };
            solvedClip = Chime("Grotto chord", new[] { 392f, 493.9f, 587.3f, 784f }, 3.2f);
            resetClip = Chime("Grotto reset", new[] { 293.7f, 220f }, 1.8f, true);
        }
        static AudioClip Chime(string name, float[] freqs, float seconds, bool falling = false)
        {
            const int rate = 44100;
            int n = (int)(rate * seconds);
            var data = new float[n];
            for (int f = 0; f < freqs.Length; f++)
            {
                float start = falling ? f * .35f : f * .06f;
                for (int i = (int)(start * rate); i < n; i++)
                {
                    float t = i / (float)rate - start;
                    float env = Mathf.Min(1, t / .04f) * Mathf.Exp(-t * (2.4f / seconds) * 2.2f);
                    float w = Mathf.Sin(2 * Mathf.PI * freqs[f] * t) + .3f * Mathf.Sin(2 * Mathf.PI * freqs[f] * 2.01f * t) * Mathf.Exp(-t * 3)
                              + .12f * Mathf.Sin(2 * Mathf.PI * freqs[f] * 3.98f * t) * Mathf.Exp(-t * 5);
                    data[i] += w * env * .22f / Mathf.Sqrt(freqs.Length);
                }
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
