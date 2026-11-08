using PurrNet;
using UnityEngine;

/// <summary>
/// A village-house door: a plain hinge pivot that swings with a short tween, no Animator needed.
///
/// Networking (PurrNet): the open/closed state is a server-authoritative SyncVar. Any player may press
/// interact; RequestToggle() sends a ServerRpc (requireOwnership: false, nobody owns a scene door) that
/// flips the SyncVar, and every client plays the tween from the SyncVar change callback. A late joiner
/// receives the current value on spawn and snaps straight to the right pose.
/// With no network running (editor single-player test) RequestToggle() toggles locally instead.
/// </summary>
public class HouseDoor : NetworkBehaviour, IInteractable
{
    [Tooltip("The hinge pivot that rotates. Its child holds the door mesh and the blocking collider.")]
    [SerializeField] private Transform hinge;
    [Tooltip("Optional second leaf (double door). Swings the mirror way of the first: -openYaw. One HouseDoor drives both leaves, so there is still one networked SyncVar per door.")]
    [SerializeField] private Transform hingeB;
    [SerializeField] private float closedYaw = 0f;
    [Tooltip("Positive swings the leaf outward (away from the room) for these houses.")]
    [SerializeField] private float openYaw = 95f;
    [SerializeField] private float tweenSeconds = 0.6f;
    [Tooltip("Interaction point in this object's local space (the middle of the doorway).")]
    [SerializeField] private Vector3 interactLocalPoint;
    [SerializeField] private float interactRange = 2.5f;

    [SerializeField] private SyncVar<bool> isOpen = new SyncVar<bool>(false);

    private bool target;        // what the tween is heading to (also the local-only state offline)
    private float openAmount;   // 0 closed .. 1 open

    public bool IsOpen => target;
    public string Prompt => target ? "E - Close door" : "E - Open door";
    public Vector3 InteractPoint => transform.TransformPoint(interactLocalPoint);
    public float InteractRange => interactRange;

    private void Awake()
    {
        isOpen.onChanged += OnOpenChanged;
        SnapTo(isOpen.value);
    }

    private void OnEnable() { DoorInteractor.Register(this); }
    private void OnDisable() { DoorInteractor.Unregister(this); }

    protected override void OnDestroy()
    {
        isOpen.onChanged -= OnOpenChanged;
        base.OnDestroy();
    }

    // Spawn (including a late join) -> show whatever the SyncVar already says, no animation.
    protected override void OnSpawned()
    {
        base.OnSpawned();
        SnapTo(isOpen.value);
    }

    public void Interact() { RequestToggle(); }

    /// <summary>Single entry point for "the player wants to use this door".</summary>
    public void RequestToggle()
    {
        if (isSpawned)
            ToggleServerRpc();
        else
            target = !target; // no network running: single-player/editor fallback
    }

    [ServerRpc(requireOwnership: false)]
    private void ToggleServerRpc()
    {
        isOpen.value = !isOpen.value;
    }

    private void OnOpenChanged(bool open) { target = open; }

    private void Update()
    {
        float goal = target ? 1f : 0f;
        if (Mathf.Approximately(openAmount, goal)) return;
        openAmount = Mathf.MoveTowards(openAmount, goal, Time.deltaTime / Mathf.Max(0.05f, tweenSeconds));
        ApplyPose();
    }

    /// <summary>Jump to a state with no tween (spawn, late join, editor checks).</summary>
    public void SnapTo(bool open)
    {
        target = open;
        openAmount = open ? 1f : 0f;
        ApplyPose();
    }

    /// <summary>Editor/test hook: put the leaf at a given open amount (0..1) without running Update.</summary>
    public void SampleAt(float open01)
    {
        openAmount = Mathf.Clamp01(open01);
        ApplyPose();
    }

    private void ApplyPose()
    {
        float e = Mathf.SmoothStep(0f, 1f, openAmount);
        if (hinge != null)
            hinge.localRotation = Quaternion.Euler(0f, Mathf.Lerp(closedYaw, openYaw, e), 0f);
        if (hingeB != null)
            hingeB.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-closedYaw, -openYaw, e), 0f);
    }

    /// <summary>Used by the editor door builder: the second leaf of a double door (null for a single door).</summary>
    public void SetSecondHinge(Transform hingeBTransform) { hingeB = hingeBTransform; }

    /// <summary>Used by the editor builder.</summary>
    public void Configure(Transform hingeTransform, Vector3 localInteractPoint)
    {
        hinge = hingeTransform;
        interactLocalPoint = localInteractPoint;
    }
}
