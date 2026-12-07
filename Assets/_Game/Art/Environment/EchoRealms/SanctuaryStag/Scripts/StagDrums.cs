using UnityEngine;

namespace Shirel.EchoRealms.Stag
{
    /// B8b Sanctuary of the Stag puzzle: three standing stones carry a rotating carved drum with three inlaid faces
    /// (sun, moon, star). The face that points at the lake is the drum's setting. The lake's reflection-only copy of the
    /// ring (built by the editor PostBuild) shows every drum at its TARGET face: the clue is read in the water.
    /// Server authoritative through LevelSession (same path as the Grotto/Autumn): drum settings are room controls 0..2;
    /// when a turn leaves all three on target the server resolves the reward TempleRoomAction once per floor, whose
    /// onAuthoritativeResolve is the reward hook. Offline (no network, Studio play test) the same rules run locally.
    /// Late join inside lateJoinWindow of the room becoming ready snaps every visual (no turn, no fades, no sounds).
    /// Reveal: the seal's inlay rings light (ease-out 2.2 s, emission capped), then the seal disc rolls aside into the bank
    /// (2.6 s ease-in-out, from 1.2 s), the cache crystal and the niche light fade in. No flash: every change is a slow fade.
    public sealed class StagDrums : MonoBehaviour, IRoomControlHost
    {
        public const int Count = 3, FaceCount = 3;
        public static readonly string[] FaceNames = { "sun", "moon", "star" };

        [SerializeField] private StagDrumControl[] drums = new StagDrumControl[3];
        [SerializeField] private int[] target = { 1, 2, 1 };
        [SerializeField] private TempleRoomAction reward;
        [SerializeField] private Transform sealDisc;
        [SerializeField] private Vector3 sealRoll = new(0, 0, 2.7f);   // local offset of the disc when open
        [SerializeField] private float sealRadius = 1.25f;
        [SerializeField] private float rollDelay = 1.2f, rollSeconds = 2.6f;
        [SerializeField] private Renderer[] revealRenderers;   // seal inlay + cache crystal: emission 0 -> base
        [SerializeField] private Light revealLight;
        [SerializeField] private float glowSeconds = 2.2f;
        [SerializeField] private float lateJoinWindow = 1f;

        public static int RewardHookCount;
        public static string LastServerEvent = "";

        int room = -1, rewardAction, foundSerial = -2;
        float readyAt, nextFind, solvedSeenAt = -1;
        bool solvedSnapped, wasSolved;
        readonly int[] local = new int[Count];
        bool localSolved;
        MaterialPropertyBlock mpb;
        Color[] revealEmission;
        float revealIntensity;
        Vector3 discRest;
        Quaternion discRot;
        AudioSource audioSource;

        public bool IsSolved => reward ? reward.Resolved : localSolved;
        public int RoomIndex => room;
        public int Target(int i) => target[i];
        public StagDrumControl Drum(int i) => drums[i];
        bool Online => room >= 0 && LevelSession.Instance && LevelSession.Instance.RoomControlsNetworked && LevelDirector.Instance;
        bool SessionOnline => LevelSession.Instance && LevelSession.Instance.RoomControlsNetworked;
        public int Face(int i) => Online ? Mathf.Max(0, LevelSession.Instance.GetRoomControl(room, i)) % FaceCount : local[i];
        bool Snapping => Time.time - readyAt <= lateJoinWindow;
        /// 0..1 progress of the reveal on this machine (test readout): min(glow, roll).
        public float RevealProgress { get; private set; }
        public float GlowProgress { get; private set; }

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
            if (sealDisc) { discRest = sealDisc.localPosition; discRot = sealDisc.localRotation; }
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false; audioSource.spatialBlend = 0; audioSource.volume = .5f;
            ApplyReveal(0);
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
        /// Called by a drum stone on the machine of the player who pressed it.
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
            var c = drums[control];
            if (!c) return;
            Vector3 d = c.InteractPoint - playerFeet;
            if (Mathf.Abs(d.y) > 3f || new Vector2(d.x, d.z).sqrMagnitude > 2.5f * 2.5f) { LastServerEvent = $"refused {control} reach"; return; }
            if (room < 0) room = roomIndex;
            Apply(control);
        }

        void Apply(int control)
        {
            if (IsSolved) { LastServerEvent = $"ignored {control} solved"; return; }
            int v = (Face(control) + 1) % FaceCount;
            if (Online) LevelSession.Instance.ServerSetRoomControl(room, control, v);
            else local[control] = v;
            bool match = true;
            for (int i = 0; i < Count; i++) match &= (i == control ? v : Face(i)) == target[i];
            LastServerEvent = $"turn {control} -> {FaceNames[v]}";
            if (!match) return;
            if (Online) LevelSession.Instance.ServerResolveRoomAction(room, rewardAction);
            else { localSolved = true; if (reward) reward.Resolve(authoritative: true); }
            LastServerEvent += " solved";
        }

        /// Reward hook target (wired to the reward TempleRoomAction's onAuthoritativeResolve by the builder).
        public void OnRewardHook()
        {
            RewardHookCount++;
            Debug.Log($"[StagDrums] reward hook fired ({RewardHookCount})");
        }

        // ── presentation ──────────────────────────────────────────────────
        void Update()
        {
            if (SessionOnline) FindRoom();
            bool snap = Snapping, solved = IsSolved;
            for (int i = 0; i < Count; i++) if (drums[i]) drums[i].Show(Face(i), snap, solved);
            if (solved && !wasSolved)
            {
                solvedSeenAt = Time.time; solvedSnapped = snap;
                if (!snap && audioSource) audioSource.PlayOneShot(Autumn.AutumnBrazierControl.ChordClip);
            }
            wasSolved = solved;
            float t = !solved ? 0 : solvedSnapped ? 99 : Time.time - solvedSeenAt;
            ApplyReveal(t);
        }

        float lastT = -1;
        void ApplyReveal(float t)
        {
            if (Mathf.Approximately(t, lastT) || (t > 10 && lastT > 10)) return;
            lastT = t;
            float x = Mathf.Clamp01(t / glowSeconds);
            float glow = 1 - (1 - x) * (1 - x);   // ease-out: visibly rising at 0.4 s, no step
            float r = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - rollDelay) / rollSeconds));
            GlowProgress = glow;
            RevealProgress = Mathf.Min(glow, r);
            if (sealDisc)
            {
                sealDisc.localPosition = discRest + sealRoll * r;
                float turn = -sealRoll.magnitude * r / Mathf.Max(.1f, sealRadius) * Mathf.Rad2Deg;   // rolls along its rim
                sealDisc.localRotation = discRot * Quaternion.Euler(turn, 0, 0);
            }
            for (int i = 0; i < revealEmission.Length; i++)
            {
                var rr = revealRenderers[i];
                if (!rr) continue;
                rr.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", revealEmission[i] * glow);
                rr.SetPropertyBlock(mpb);
            }
            float niche = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - rollDelay) / rollSeconds));
            if (revealLight) { revealLight.intensity = revealIntensity * niche; revealLight.enabled = niche > .001f; }
        }
    }
}
