using UnityEngine;

namespace Shirel.EchoRealms.Autumn
{
    /// B8a (copy of the B7b GrottoPlayerFill): a warm fill that follows this machine's player inside the valley, so the player
    /// reads in the baked golden light. It lights the Default layer only (players); the valley renderers are on Light Layer 4,
    /// so the floor and walls do not get a moving light pool. The whole light sphere stays inside the room footprint
    /// (range shrinks near the walls, off outside), so it can never reach a neighbour room.
    [RequireComponent(typeof(Light))]
    public sealed class AutumnPlayerFill : MonoBehaviour
    {
        [SerializeField] private Transform roomRoot;
        [SerializeField] private Vector2 halfSize = new(42.5f, 35f);
        [SerializeField] private Vector2 heightRange = new(-3f, 25.3f);
        [SerializeField] private float range = 4.5f;
        [SerializeField] private Vector3 offset = new(0, 2.1f, 0);
        [SerializeField] private float towardCamera = 1.2f;

        Light fill;
        Transform player;
        float nextSearch;

        void Awake()
        {
            fill = GetComponent<Light>();
            fill.renderingLayerMask = 1;     // Default only: players, not the cave
            fill.shadows = LightShadows.None;
            fill.enabled = false;
        }

        void LateUpdate()
        {
            if (Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + .5f;
                player = null;
                foreach (var pc in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
                    if (pc.CanDriveLocalInteractions) { player = pc.transform; break; }
                if (!player) { var any = FindAnyObjectByType<PlayerController>(); if (any) player = any.transform; }
            }
            var root = roomRoot ? roomRoot : transform.parent;
            if (!player || !root) { fill.enabled = false; return; }
            var cam = Camera.main;
            Vector3 pos = player.position + offset;
            if (cam)
            {
                var back = cam.transform.position - player.position; back.y = 0;
                if (back.sqrMagnitude > .01f) pos += back.normalized * towardCamera;
            }
            var p = root.InverseTransformPoint(pos);
            float room = Mathf.Min(halfSize.x - Mathf.Abs(p.x), halfSize.y - Mathf.Abs(p.z), p.y - heightRange.x, heightRange.y - p.y) - .1f;
            float r = Mathf.Min(range, room);
            if (r < 1.5f) { fill.enabled = false; return; }
            transform.position = pos;
            fill.range = r;
            fill.enabled = true;
        }
    }
}
