using UnityEngine;

namespace Shirel.EchoRealms.Autumn
{
    /// B8a Eternal Autumn puzzle: three stone braziers, each with a bronze shutter drum a player turns through three
    /// glyph positions (leaf, sun, wave). The glyph stele shows the target for each brazier (marked by 1/2/3 studs).
    /// Server authoritative through LevelSession (same path as the Grotto): shutter positions are room controls 0..2;
    /// when a turn leaves all three on target the server resolves the reward TempleRoomAction once per floor
    /// (resolvedRoomActions), whose onAuthoritativeResolve is the reward hook. The reward action is not pressable.
    /// Offline (no network, Studio play test) the same rules run on a local copy. Late join inside lateJoinWindow of the
    /// room becoming ready snaps every visual (no turn, no fades, no sounds).
    /// Reveal: the cache slab in the hidden temple niche sinks (moving from the first frame, 2.4 s ease-out), the relic and
    /// the rune over the niche glow up over 1.6 s, the brazier flames warm over 3 s. No flash: every change is a slow fade.
    public sealed class AutumnBraziers : MonoBehaviour, IRoomControlHost
    {
        public const int Count = 3, GlyphCount = 3;
        public static readonly string[] GlyphNames = { "leaf", "sun", "wave" };

        [SerializeField] private AutumnBrazierControl[] braziers = new AutumnBrazierControl[3];
        [SerializeField] private int[] target = { 1, 2, 0 };
        [SerializeField] private TempleRoomAction reward;
        [SerializeField] private Transform cacheSlab;
        [SerializeField] private float cacheDrop = 1.75f;
        [SerializeField] private float cacheSeconds = 2.4f;
        [SerializeField] private Renderer[] revealRenderers;   // relic + rune: emission 0 -> base
        [SerializeField] private Light revealLight;
        [SerializeField] private float revealSeconds = 1.6f;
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
        Vector3 slabRest;
        AudioSource audioSource;

        public bool IsSolved => reward ? reward.Resolved : localSolved;
        public int RoomIndex => room;
        public int Target(int i) => target[i];
        public AutumnBrazierControl Brazier(int i) => braziers[i];
        bool Online => room >= 0 && LevelSession.Instance && LevelSession.Instance.RoomControlsNetworked && LevelDirector.Instance;
        bool SessionOnline => LevelSession.Instance && LevelSession.Instance.RoomControlsNetworked;
        public int Glyph(int i) => Online ? Mathf.Max(0, LevelSession.Instance.GetRoomControl(room, i)) % GlyphCount : local[i];
        bool Snapping => Time.time - readyAt <= lateJoinWindow;
        /// 0..1 progress of the reveal on this machine (test readout).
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
            if (cacheSlab) slabRest = cacheSlab.localPosition;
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
        /// Called by a brazier on the machine of the player who pressed it.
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
            var c = braziers[control];
            if (!c) return;
            Vector3 d = c.InteractPoint - playerFeet;
            if (Mathf.Abs(d.y) > 3f || new Vector2(d.x, d.z).sqrMagnitude > 2.5f * 2.5f) { LastServerEvent = $"refused {control} reach"; return; }
            if (room < 0) room = roomIndex;
            Apply(control);
        }

        void Apply(int control)
        {
            if (IsSolved) { LastServerEvent = $"ignored {control} solved"; return; }
            int v = (Glyph(control) + 1) % GlyphCount;
            if (Online) LevelSession.Instance.ServerSetRoomControl(room, control, v);
            else local[control] = v;
            bool match = true;
            for (int i = 0; i < Count; i++) match &= (i == control ? v : Glyph(i)) == target[i];
            LastServerEvent = $"turn {control} -> {GlyphNames[v]}";
            if (!match) return;
            if (Online) LevelSession.Instance.ServerResolveRoomAction(room, rewardAction);
            else { localSolved = true; if (reward) reward.Resolve(authoritative: true); }
            LastServerEvent += " solved";
        }

        /// Reward hook target (wired to the reward TempleRoomAction's onAuthoritativeResolve by the builder).
        public void OnRewardHook()
        {
            RewardHookCount++;
            Debug.Log($"[AutumnBraziers] reward hook fired ({RewardHookCount})");
        }

        // ── presentation ──────────────────────────────────────────────────
        void Update()
        {
            if (SessionOnline) FindRoom();
            bool snap = Snapping, solved = IsSolved;
            for (int i = 0; i < Count; i++) if (braziers[i]) braziers[i].Show(Glyph(i), snap, solved);
            if (solved && !wasSolved)
            {
                solvedSeenAt = Time.time; solvedSnapped = snap;
                if (!snap && audioSource) audioSource.PlayOneShot(AutumnBrazierControl.ChordClip);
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
            float slab = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / cacheSeconds), 2.2f);   // ease-out: moving from the first frame
            if (cacheSlab) cacheSlab.localPosition = slabRest + Vector3.down * cacheDrop * slab;
            float glow = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - .2f) / revealSeconds));
            RevealProgress = Mathf.Min(slab, glow);
            for (int i = 0; i < revealEmission.Length; i++)
            {
                var r = revealRenderers[i];
                if (!r) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", revealEmission[i] * glow);
                r.SetPropertyBlock(mpb);
            }
            if (revealLight) { revealLight.intensity = revealIntensity * glow; revealLight.enabled = glow > .001f; }
        }
    }
}
