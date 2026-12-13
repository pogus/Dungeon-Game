using UnityEngine;

public enum CrystalState { OnGround = 0, Carried = 1, Placed = 2 }

/// <summary>
/// A pick-up-able orb crystal (P7). Press E (DoorInteractor, same IInteractable path as HouseDoor, so the
/// PauseMenuController.GameIsPaused gate and the facing/range rules are inherited) next to an OnGround crystal to pick it up.
/// One crystal per player. While carried it floats above the player's head. Put it on a pedestal with
/// <see cref="CrystalSocket"/> (E next to an empty OrbSocket); E next to a filled socket takes it back.
///
/// In a network game the server owns where each crystal is (LevelSession.Hub): E only asks, and every machine
/// applies the same state. Offline (editor tests) the crystal changes locally.
/// No flicker: slow sine bob (0.2 Hz) and slow spin (0.15 Hz).
/// </summary>
public sealed class CrystalPickup : MonoBehaviour, IInteractable
{
    /// <summary>The crystal the local player carries (max one).</summary>
    public static CrystalPickup LocalCarried { get; private set; }

    [Header("State (sync-ready)")]
    [SerializeField] private CrystalState state = CrystalState.OnGround;
    [Tooltip("-1 = nobody. 0 = the local player (later: network player id).")]
    [SerializeField] private int carriedBy = -1;
    [Tooltip("-1 = not on a socket, otherwise OrbAltar index 0..2.")]
    [SerializeField] private int socketIndex = -1;

    [Header("Look")]
    [SerializeField] private Transform visual;
    [SerializeField] private Light glowLight;
    [SerializeField] private float groundHover = 0.9f;
    [SerializeField] private float carryHeight = 2.8f;
    [SerializeField] private float bobAmplitude = 0.1f;
    [SerializeField] private float bobHz = 0.2f;
    [SerializeField] private float spinHz = 0.15f;
    [SerializeField] private float pickupRadius = 2.2f;

    private Transform anchor;       // what a carried crystal follows (the owned player, or a test anchor)
    private float nextSearch;
    private Vector3 velocity;
    private Vector3 home;
    private Renderer[] renderers;

    public CrystalState State => state;
    public int CarriedBy => carriedBy;
    public int SocketIndex => socketIndex;
    public bool IsCarried => state == CrystalState.Carried;

    // IInteractable: only an OnGround crystal can be picked up, and only while this player carries nothing.
    public string Prompt => "E - Pick up crystal";
    public Vector3 InteractPoint => transform.position;
    public float InteractRange => (state == CrystalState.OnGround && LocalCarried == null) ? pickupRadius : -1f;

    private void Awake() { home = transform.position; renderers = visual != null ? visual.GetComponentsInChildren<Renderer>(true) : new Renderer[0]; }
    private void OnEnable() { DoorInteractor.Register(this); ApplyVisible(); }
    private void OnDisable() { DoorInteractor.Unregister(this); if (LocalCarried == this) LocalCarried = null; }

    public void Interact()
    {
        var session = LevelSession.Instance;
        if (session && session.IsNetworked) session.RequestPickUp(this);
        else PickUp(0);
    }

    /// <summary>Synced state: a player (this machine's when <paramref name="mine"/>) carries the crystal.</summary>
    internal void ApplyCarried(Transform carrier, bool mine, int playerId)
    {
        state = CrystalState.Carried; carriedBy = playerId; socketIndex = -1;
        if (mine) LocalCarried = this; else if (LocalCarried == this) LocalCarried = null;
        anchor = carrier; nextSearch = float.MaxValue; velocity = Vector3.zero;
        ApplyVisible();
    }

    /// <summary>Synced state: back where it started (its carrier left the game).</summary>
    internal void ApplyHome()
    {
        anchor = null; nextSearch = 0f;
        ResetToGround(home);
    }

    /// <summary>Pick this crystal up for a player (0 = local). False if already carrying one or not on the ground.</summary>
    public bool PickUp(int playerId)
    {
        if (state != CrystalState.OnGround || LocalCarried != null) return false;
        state = CrystalState.Carried; carriedBy = playerId; socketIndex = -1;
        LocalCarried = this; velocity = Vector3.zero;
        ApplyVisible();
        return true;
    }

    /// <summary>Called by <see cref="CrystalSocket"/>. Snaps to the socket centre.</summary>
    internal void SetPlaced(Vector3 centre, int index)
    {
        state = CrystalState.Placed; carriedBy = -1; socketIndex = index;
        if (LocalCarried == this) LocalCarried = null;
        transform.position = centre; transform.rotation = Quaternion.identity;
        ApplyVisible();
    }

    /// <summary>Called by <see cref="CrystalSocket"/> when taken back: becomes the carried crystal.</summary>
    internal void SetTaken(int playerId)
    {
        state = CrystalState.Carried; carriedBy = playerId; socketIndex = -1;
        LocalCarried = this; velocity = Vector3.zero;
        ApplyVisible();
    }

    /// <summary>Test hook: what a carried crystal follows when there is no spawned player.</summary>
    public void SetTestAnchor(Transform t) { anchor = t; nextSearch = float.MaxValue; }

    /// <summary>Test hook: put the crystal back on the ground at a point.</summary>
    public void ResetToGround(Vector3 groundPoint)
    {
        if (LocalCarried == this) LocalCarried = null;
        state = CrystalState.OnGround; carriedBy = -1; socketIndex = -1;
        transform.position = groundPoint; transform.rotation = Quaternion.identity;
        ApplyVisible(); SampleAt(0f);
    }

    private void ApplyVisible()
    {
        // Placed: the OrbAltar's own Crystal_i diamond is the visual (SetFilled turns it on), so hide ours (no z-fight).
        bool show = state != CrystalState.Placed;
        if (renderers == null) renderers = visual != null ? visual.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        foreach (var r in renderers) if (r) r.enabled = show;
        if (glowLight) glowLight.enabled = show;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (state == CrystalState.Carried) Follow(Time.deltaTime);
        SampleAt(Time.time);
    }

    private void Follow(float dt)
    {
        if (anchor == null && Time.unscaledTime >= nextSearch)
        {
            nextSearch = Time.unscaledTime + 0.5f;
            foreach (var pc in FindObjectsByType<PlayerController>(FindObjectsInactive.Exclude))
                if (pc.isOwner) { anchor = pc.transform; break; }
        }
        Vector3 basePos = anchor != null ? anchor.position : (Camera.main != null ? Camera.main.transform.position + Camera.main.transform.forward * 1.5f - Vector3.up * carryHeight : transform.position);
        Vector3 goal = basePos + Vector3.up * carryHeight;
        transform.position = Vector3.SmoothDamp(transform.position, goal, ref velocity, 0.25f, 20f, dt);
    }

    /// <summary>Deterministic visual pose at time t (bob + spin). Used by Update and by editor tests.</summary>
    public void SampleAt(float t)
    {
        if (visual == null) return;
        float baseY = state == CrystalState.OnGround ? groundHover : 0f;
        float bob = Mathf.Sin(t * bobHz * Mathf.PI * 2f) * bobAmplitude;
        visual.localPosition = new Vector3(0f, baseY + bob, 0f);
        visual.localRotation = Quaternion.Euler(0f, t * spinHz * 360f, 0f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, pickupRadius);
    }
}
