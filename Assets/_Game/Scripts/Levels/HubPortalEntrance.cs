using UnityEngine;

/// <summary>
/// Makes the big temple portal in the hub enterable: when this machine's own player walks into the box in front
/// of the portal surface, it asks <see cref="LevelSession"/> to travel into the next level.
/// No physics trigger is used (CharacterController trigger events depend on layers and rigidbodies); the box is a
/// plain oriented-bounds test of the owned player, so only the player who walks in starts the travel.
/// While travelling the portal's own swirl (PortalFX) is spun up as the "entering" effect.
/// </summary>
public class HubPortalEntrance : MonoBehaviour
{
    [Tooltip("Local-space box (centre/size) the player's feet must be inside.")]
    [SerializeField] private Vector3 boxCenter = new Vector3(0f, 1.2f, 0f);
    [SerializeField] private Vector3 boxSize = new Vector3(6f, 3f, 2.5f);
    [SerializeField] private TempleAwakeningP6 temple;
    [SerializeField] private PortalFX portalFx;
    [SerializeField] private float cooldown = 4f;

    PlayerController me;
    float nextFind, readyAt;

    public bool IsReady => isActiveAndEnabled && temple && temple.isActiveAndEnabled
        && temple.Awakened && temple.T >= 1f && temple.portal && temple.portal.isActiveAndEnabled
        && temple.portal.Activation >= 1f;

    public bool Contains(Vector3 worldPos)
    {
        Vector3 l = transform.InverseTransformPoint(worldPos) - boxCenter;
        Vector3 h = boxSize * 0.5f;
        return Mathf.Abs(l.x) <= h.x && Mathf.Abs(l.y) <= h.y && Mathf.Abs(l.z) <= h.z;
    }

    void Update()
    {
        if (Time.unscaledTime >= nextFind) { nextFind = Time.unscaledTime + 0.5f; me = LevelSession.LocalPlayer(); }
        if (me == null || LevelFlow.IsTravelling || Time.unscaledTime < readyAt) return;
        if (!IsReady) return;
        if (!Contains(me.transform.position)) return;
        if (LevelSession.Instance == null) { Debug.LogWarning("[HubPortalEntrance] No LevelSession in the hub."); return; }

        readyAt = Time.unscaledTime + cooldown;
        LevelSession.Instance.RequestEnter();
    }

    void OnEnable() { LevelFlow.TravelStarted += OnTravel; }
    void OnDisable() { LevelFlow.TravelStarted -= OnTravel; }

    void OnTravel(LevelFlow.Travel t)
    {
        // Entering effect: the hub portal's swirl spins up to full (it is already a swirl, see PortalFX).
        if (t.kind == LevelFlow.TravelKind.EnterFromHub && portalFx != null && portalFx.Activation < 0.99f)
            portalFx.AnimateTo(1f, 1.5f);
    }

    void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.3f, 1f, 0.6f, 0.25f);
        Gizmos.DrawCube(boxCenter, boxSize);
        Gizmos.color = new Color(0.3f, 1f, 0.6f, 0.9f);
        Gizmos.DrawWireCube(boxCenter, boxSize);
    }
}
