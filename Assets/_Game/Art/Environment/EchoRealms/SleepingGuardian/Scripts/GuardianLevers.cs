using UnityEngine;

namespace Shirel.EchoRealms.Guardian
{
    /// B8c The Sleeping Guardian puzzle. The "guardian" is the dormant sluice regulator (a machine, never a figure). Three
    /// counterweight levers along the channels each have three notched positions (0 low = triangle down, 1 middle = disc,
    /// 2 high = triangle up). The dry stain lines on the basin's west wall show the water level each channel needs.
    /// Server authoritative through LevelSession (same path as the Grotto/Autumn/Stag): lever positions are room controls
    /// 0..2; when a move leaves all three on target the server resolves the reward TempleRoomAction once per floor, whose
    /// onAuthoritativeResolve is the reward hook. Offline (no network, Studio play test) the same rules run locally.
    /// Solve: the gate slab lifts over 5 s, the counterweights drop, a spill pours through the opened gate, the basin and the
    /// three channels fill over ~4-5 s, the shutter in the old-waterfall niche rises (2..5 s), the cache crystal glows and the
    /// niche light fades in. Every change is a slow fade, no flash. Late join inside lateJoinWindow snaps everything.
    public sealed class GuardianLevers : MonoBehaviour, IRoomControlHost
    {
        public const int Count = 3, Positions = 3;
        public static readonly string[] PositionNames = { "low", "middle", "high" };

        [SerializeField] private GuardianLeverControl[] levers = new GuardianLeverControl[3];
        [SerializeField] private int[] target = { 2, 1, 0 };
        [SerializeField] private TempleRoomAction reward;
        [SerializeField] private Transform gateSlab;
        [SerializeField] private float gateLift = 4.0f, gateSeconds = 5f;
        [SerializeField] private Transform[] weights;          // counterweights (drop by weightDrop)
        [SerializeField] private Transform[] ropes;            // rope pivots at the pulley; local y scale = length
        [SerializeField] private float weightDrop = 4.6f;
        [SerializeField] private Transform spill;              // water sheet through the gate (scaled in)
        [SerializeField] private Transform[] fills;            // water planes that rise (basin, channels)
        [SerializeField] private float[] fillRise;             // metres each plane rises
        [SerializeField] private float[] fillStart;            // seconds after the solve
        [SerializeField] private float fillSeconds = 4.5f;
        [SerializeField] private Transform shutter;
        [SerializeField] private float shutterLift = 3.5f, shutterDelay = 2f, shutterSeconds = 3f;
        [SerializeField] private Renderer[] revealRenderers;   // cache crystal: emission 0 -> base
        [SerializeField] private Light revealLight;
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
        Vector3 gateRest, shutterRest, spillScale;
        Vector3[] weightRest, fillRest;
        float[] ropeRest;
        AudioSource audioSource;

        public bool IsSolved => reward ? reward.Resolved : localSolved;
        public int RoomIndex => room;
        public int Target(int i) => target[i];
        public GuardianLeverControl Lever(int i) => levers[i];
        bool Online => room >= 0 && LevelSession.Instance && LevelSession.Instance.RoomControlsNetworked && LevelDirector.Instance;
        bool SessionOnline => LevelSession.Instance && LevelSession.Instance.RoomControlsNetworked;
        public int Position(int i) => Online ? Mathf.Max(0, LevelSession.Instance.GetRoomControl(room, i)) % Positions : local[i];
        bool Snapping => Time.time - readyAt <= lateJoinWindow;
        /// 0..1 progress of the whole reveal on this machine (test readout).
        public float RevealProgress { get; private set; }
        public float GateProgress { get; private set; }
        public float WaterProgress { get; private set; }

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
            if (gateSlab) gateRest = gateSlab.localPosition;
            if (shutter) shutterRest = shutter.localPosition;
            if (spill) spillScale = spill.localScale;
            weightRest = new Vector3[weights?.Length ?? 0];
            for (int i = 0; i < weightRest.Length; i++) if (weights[i]) weightRest[i] = weights[i].localPosition;
            ropeRest = new float[ropes?.Length ?? 0];
            for (int i = 0; i < ropeRest.Length; i++) if (ropes[i]) ropeRest[i] = ropes[i].localScale.y;
            fillRest = new Vector3[fills?.Length ?? 0];
            for (int i = 0; i < fillRest.Length; i++) if (fills[i]) fillRest[i] = fills[i].localPosition;
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false; audioSource.spatialBlend = 0; audioSource.volume = .5f;
            lastT = -1;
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
        /// Called by a lever on the machine of the player who pressed it.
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
            var c = levers[control];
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
            LastServerEvent = $"move {control} -> {PositionNames[v]}";
            if (!match) return;
            if (Online) LevelSession.Instance.ServerResolveRoomAction(room, rewardAction);
            else { localSolved = true; if (reward) reward.Resolve(authoritative: true); }
            LastServerEvent += " solved";
        }

        /// Reward hook target (wired to the reward TempleRoomAction's onAuthoritativeResolve by the builder).
        public void OnRewardHook()
        {
            RewardHookCount++;
            Debug.Log($"[GuardianLevers] reward hook fired ({RewardHookCount})");
        }

        // ── presentation ──────────────────────────────────────────────────
        void Update()
        {
            if (SessionOnline) FindRoom();
            bool snap = Snapping, solved = IsSolved;
            for (int i = 0; i < Count; i++) if (levers[i]) levers[i].Show(Position(i), snap, solved);
            if (solved && !wasSolved)
            {
                solvedSeenAt = Time.time; solvedSnapped = snap;
                if (!snap && audioSource) audioSource.PlayOneShot(Autumn.AutumnBrazierControl.ChordClip);
            }
            wasSolved = solved;
            float t = !solved ? 0 : solvedSnapped ? 99 : Time.time - solvedSeenAt;
            ApplyReveal(t);
        }

        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - a) / Mathf.Max(.01f, b - a)));

        float lastT = -1;
        void ApplyReveal(float t)
        {
            if (Mathf.Approximately(t, lastT) || (t > 12 && lastT > 12)) return;
            lastT = t;
            float g = Ease(0, gateSeconds, t);
            // visibly moving at 0.4 s: blend a gentle ease-out start into the smoothstep
            float early = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / gateSeconds), 2);
            g = Mathf.Lerp(early, g, Mathf.Clamp01(t / gateSeconds));
            GateProgress = g;
            if (gateSlab) gateSlab.localPosition = gateRest + Vector3.up * gateLift * g;
            for (int i = 0; i < weightRest.Length; i++) if (weights[i]) weights[i].localPosition = weightRest[i] + Vector3.down * weightDrop * g;
            for (int i = 0; i < ropeRest.Length; i++)
                if (ropes[i]) { var s = ropes[i].localScale; s.y = ropeRest[i] + weightDrop * g; ropes[i].localScale = s; }
            float sp = Ease(.8f, 2.6f, t);
            if (spill) { spill.localScale = new Vector3(spillScale.x, spillScale.y * Mathf.Max(.001f, sp), spillScale.z); spill.gameObject.SetActive(sp > .001f); }
            float water = 0;
            for (int i = 0; i < fillRest.Length; i++)
            {
                if (!fills[i]) continue;
                float st = fillStart != null && i < fillStart.Length ? fillStart[i] : 1.5f;
                float f = Ease(st, st + fillSeconds, t);
                water = Mathf.Max(water, f);
                float rise = fillRise != null && i < fillRise.Length ? fillRise[i] : .5f;
                fills[i].localPosition = fillRest[i] + Vector3.up * rise * f;
                fills[i].gameObject.SetActive(f > .001f);
            }
            WaterProgress = t <= 0 ? 0 : Ease(1.5f, 1.5f + fillSeconds + 1.5f, t);
            float sh = Ease(shutterDelay, shutterDelay + shutterSeconds, t);
            if (shutter) shutter.localPosition = shutterRest + Vector3.up * shutterLift * sh;
            float glow = Ease(shutterDelay + 1f, shutterDelay + shutterSeconds + .5f, t);
            for (int i = 0; i < revealEmission.Length; i++)
            {
                var rr = revealRenderers[i];
                if (!rr) continue;
                rr.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", revealEmission[i] * glow);
                rr.SetPropertyBlock(mpb);
            }
            if (revealLight) { revealLight.intensity = revealIntensity * glow; revealLight.enabled = glow > .001f; }
            RevealProgress = Mathf.Min(g, Mathf.Min(sh, WaterProgress));
        }
    }
}
