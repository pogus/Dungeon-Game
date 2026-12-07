using UnityEngine;

namespace Shirel.EchoRealms.PaintedSky
{
    /// B8d fall catch. Each machine watches only ITS OWN player (LevelSession.LocalPlayer, the isOwner player; offline / Studio
    /// play: the single PlayerController). While that player stands on a route inside this room, the nearest route knot is
    /// remembered. When the player drops below `catchY` (room local) inside the footprint, the screen fades to the cloud colour
    /// (0.5 s), the player is put back on the remembered knot (owner-side TestTeleport, the same owner-authoritative move the
    /// level travel uses, so every peer sees it through the player's NetworkTransform) facing along the route, the camera
    /// snaps behind, and the screen fades back (0.8 s). No flash: one slow fade each way, no motion during the cover.
    /// No server state is touched: a fall cannot change the puzzle.
    public sealed class PaintedSkyFallCatch : MonoBehaviour
    {
        [SerializeField] private Vector2 halfSize = new(45, 45);
        [SerializeField] private float catchY = -3.5f;
        [SerializeField] private Vector3[] knots = System.Array.Empty<Vector3>();   // room-local route stations (feet)
        [SerializeField] private float[] knotYaw = System.Array.Empty<float>();
        [SerializeField] private Color cover = new(.96f, .85f, .75f, 1f);
        [SerializeField] private float fadeOut = .5f, hold = .25f, fadeIn = .8f;

        public static int Catches;
        public static string LastCatch = "";
        public static float CoverAlpha { get; private set; }

        PlayerController player;
        int lastKnot = -1, state;   // 0 idle, 1 fading out, 2 hold, 3 fading in
        float stateAt, nextFind;
        static Texture2D white;

        public int LastKnot => lastKnot;
        public Vector3 KnotWorld(int i) => transform.TransformPoint(knots[i]);
        public int KnotCount => knots.Length;

        PlayerController Local()
        {
            if (player && player.isActiveAndEnabled) return player;
            if (Time.time < nextFind) return null;
            nextFind = Time.time + .5f;
            player = LevelSession.LocalPlayer();
            if (!player && !(LevelSession.Instance && LevelSession.Instance.RoomControlsNetworked))
            {
                var all = FindObjectsByType<PlayerController>();
                if (all.Length == 1) player = all[0];
            }
            return player;
        }

        bool Inside(Vector3 local) => Mathf.Abs(local.x) < halfSize.x && Mathf.Abs(local.z) < halfSize.y;

        void Update()
        {
            var p = Local();
            if (!p) { CoverAlpha = 0; return; }
            var local = transform.InverseTransformPoint(p.transform.position);
            float t = Time.unscaledTime - stateAt;
            switch (state)
            {
                case 0:
                    if (!Inside(local)) return;
                    if (p.IsGrounded && local.y > -.6f) lastKnot = Nearest(local);
                    if (local.y < catchY && knots.Length > 0)
                    {
                        if (lastKnot < 0) lastKnot = Nearest(local);
                        state = 1; stateAt = Time.unscaledTime;
                        LastCatch = $"fall at {Fmt(local)}";
                    }
                    break;
                case 1:
                    CoverAlpha = Mathf.SmoothStep(0, 1, t / fadeOut);
                    if (t >= fadeOut)
                    {
                        CoverAlpha = 1;
                        var to = transform.TransformPoint(knots[lastKnot] + Vector3.up * .1f);
                        float yaw = transform.eulerAngles.y + knotYaw[lastKnot];
                        p.TestTeleport(to, yaw);
                        LevelSession.SnapCamera(yaw);
                        Catches++;
                        LastCatch += $" -> knot {lastKnot} {Fmt(knots[lastKnot])}";
                        Debug.Log("[PaintedSkyFallCatch] " + LastCatch);
                        state = 2; stateAt = Time.unscaledTime;
                    }
                    break;
                case 2:
                    CoverAlpha = 1;
                    if (t >= hold) { state = 3; stateAt = Time.unscaledTime; }
                    break;
                case 3:
                    CoverAlpha = 1 - Mathf.SmoothStep(0, 1, t / fadeIn);
                    if (t >= fadeIn) { CoverAlpha = 0; state = 0; }
                    break;
            }
        }

        int Nearest(Vector3 local)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < knots.Length; i++)
            {
                float d = new Vector2(knots[i].x - local.x, knots[i].z - local.z).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        static string Fmt(Vector3 v) => $"({v.x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)},{v.y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)},{v.z.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)})";

        void OnDisable() { if (state != 0) CoverAlpha = 0; state = 0; }

        void OnGUI()
        {
            if (CoverAlpha <= .001f || state == 0) return;
            if (!white) { white = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave }; white.SetPixel(0, 0, Color.white); white.Apply(); }
            var prev = GUI.color;
            GUI.color = new Color(cover.r, cover.g, cover.b, CoverAlpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
            GUI.color = prev;
        }
    }
}
