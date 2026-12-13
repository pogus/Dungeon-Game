using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Self-contained ledge traversal state machine.
/// Attach to the same GameObject as PlayerController.
/// Call Initialize() from PlayerController.Awake(), then Tick() every FixedUpdate when IsActive.
/// </summary>
public class TraversalMotor : MonoBehaviour
{
    // =========================================================================
    // PUBLIC STATE
    // =========================================================================

    public enum TraversalState
    {
        None,
        LedgeHang,  // hanging idle — awaiting input
        Shimmy,     // moving laterally along the ledge edge
        CornerWrap, // smooth arc around a wall corner (position + rotation lerp)
        Hop,        // targeted arc to adjacent ledge  (A/D + Space)
        Drop,       // targeted arc to lower ledge     (Left Ctrl)
        HangUp,     // targeted arc to higher ledge    (W + Space)
        Climb       // pulling up onto platform top    (Space / no target above)
    }

    public TraversalState State { get; private set; } = TraversalState.None;
    public bool IsActive => State != TraversalState.None;

    /// <summary>Why the last ledge candidate was turned down (shown on the F2 HUD).</summary>
    public string LastLedgeRejection { get; private set; } = "-";

    /// <summary>World Y of the top of the ledge currently held (or last climbed).</summary>
    public float LedgeSurfaceY => surfacePoint.y;

    // IK at full weight during hang, shimmy, and corner wrap
    public bool WantsIK => State == TraversalState.LedgeHang
                        || State == TraversalState.Shimmy
                        || State == TraversalState.CornerWrap;

    // IK outputs — read by PlayerController.OnAnimatorIK
    public Vector3 LeftHandTarget { get; private set; }
    public Vector3 RightHandTarget { get; private set; }
    public Quaternion LeftHandRot { get; private set; }
    public Quaternion RightHandRot { get; private set; }

    // =========================================================================
    // CONFIGURATION
    // =========================================================================

    [Header("Detection")]
    [SerializeField] private LayerMask ledgeLayers = ~0;
    [SerializeField] private string climbableTag = "Climbable";

    [Header("Shimmy")]
    [SerializeField] private float shimmySpeed = 1.2f;

    [Header("Hop — A/D + Space (requires target wall; does nothing if none found)")]
    [SerializeField] private float hopMaxDistance = 3.5f;
    [SerializeField] private float hopArcHeight = 1.2f;
    [SerializeField] private float hopDuration = 0.6f;
    [SerializeField] private float hopMaxVerticalDelta = 1.5f;

    [Header("Drop — S + Space (arcs to lower ledge; releases if none found)")]
    [SerializeField] private float dropMaxDistance = 4.6f;
    [SerializeField] private float dropDuration = 0.55f;

    [Header("Hang Up — W + Space (arcs to higher ledge; climbs current if none found)")]
    [SerializeField] private float hangUpMaxDistance = 4.6f;
    [SerializeField] private float hangUpDuration = 0.55f;

    [Header("Climb Curves")]
    [SerializeField]
    private AnimationCurve climbCurveY = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0.05f),
        new Keyframe(0.4f, 0.05f, 0.05f, 0.05f),
        new Keyframe(0.7f, 0.10f, 0.05f, 0.05f),
        new Keyframe(0.85f, 0.12f, 0.05f, 0f),
        new Keyframe(0.92f, 0.35f, 0.8f, 0.8f),
        new Keyframe(1f, 1f, 1.2f, 0f)
    );

    [Tooltip("Forward progress over the climb clip; follows the clip's own root path (Braced to Crouch " +
             "has its forward motion unbaked, so the body moves only with the root).")]
    [SerializeField]
    private AnimationCurve climbCurveXZ = new AnimationCurve(
        new Keyframe(0f, 0f),
        new Keyframe(0.12f, 0f),
        new Keyframe(0.3f, 0.3f),
        new Keyframe(0.5f, 0.41f),
        new Keyframe(0.6f, 0.47f),
        new Keyframe(0.7f, 0.61f),
        new Keyframe(0.8f, 0.81f),
        new Keyframe(0.9f, 0.95f),
        new Keyframe(1f, 1f)
    );

    [Header("Hang")]
    [Tooltip("Height of the hands above the feet in the hanging pose. The hang position is set from " +
             "it, so the hands reach the ledge (the elves are 1.43; the capsule height is not the reach).")]
    [SerializeField] private float hangHandHeight = 1.43f;

    [Header("IK")]
    [Tooltip("Hand IK target below the ledge top. Keep equal to -PlayerController.ledgeHandGrip.")]
    [SerializeField] private float ikHandYOffset = -0.06f;

    [Header("What counts as a ledge")]
    [Tooltip("How far the top must reach back from the edge for a hand to grip it. Rejects decorative " +
             "bands, rings and mouldings, which the player used to catch on mid-pillar.")]
    [SerializeField] private float minLedgeDepth = 0.15f;
    [Tooltip("Free space needed above the top for the hands. Rejects a top with a block sitting on it.")]
    [SerializeField] private float minLedgeClearance = 0.35f;
    [Tooltip("Steepest top surface still treated as a ledge (degrees from flat).")]
    [SerializeField] private float maxLedgeSlope = 35f;

    [Tooltip("Wrist distance in front of the wall face. Each hand is placed on the real surface, " +
             "so hands wrap round pillars instead of floating on a straight line.")]
    [SerializeField] private float handWallGap = 0.05f;
    [Tooltip("How fast the player turns to face a curved wall while shimmying (degrees/s).")]
    [SerializeField] private float shimmyTurnSpeed = 540f;

    // How far the root hangs below the ledge top.
    private float HangDrop => hangHandHeight - ikHandYOffset;

    [Header("Debug")]
    [SerializeField] private bool showDebugLogs;

    // =========================================================================
    // PRIVATE — DEPENDENCIES + LEDGE DATA
    // =========================================================================

    private CharacterController controller;
    private Animator animator;
    private PurrNet.NetworkAnimator netAnimator;

    // Active ledge data — updated on every successful shimmy step and arc arrival
    private Vector3 hangPosition;   // capsule-origin position while hanging
    private Vector3 surfacePoint;   // top-surface world position of the ledge
    private Vector3 wallNormal;
    private RaycastHit wallHit;

    // Snap-to-hang on grab
    private Vector3 snapFrom;
    private float snapTimer;
    private const float SnapDuration = 0.12f;
    private float snapDuration = SnapDuration;   // longer for bigger moves (e.g. out from under an overhang)

    // Arc state — shared by Hop, Drop, and HangUp
    private Vector3 arcFrom, arcTo;
    private Vector3 arcNewNormal;
    private RaycastHit arcNewWallHit;
    private float arcSurfaceY;
    private float arcTimer, arcDuration, arcHeight;

    // Arc cooldown — prevents drop/hangup re-triggering immediately after arc arrival.
    private float arcCooldownTimer;
    [SerializeField] private float arcCooldown = 0.15f;

    // A press during a hop, a snap or the cooldown waits this long instead of being lost.
    private const float JumpBufferTime = 0.3f;
    private float jumpBufferTimer;

    // Corner snap cooldown — after a snap, wait this many FixedUpdate frames before
    // allowing TryCornerSnap again. Prevents the immediate re-snap on the same edge.
    private int cornerSnapCooldown;

    // Tracks the shimmy sign (+1 or -1) that failed all corner snap probes.
    // Blocks repeated futile TryCornerSnap calls in the same direction.
    // Cleared when the player releases input, changes direction, or shimmy succeeds.
    private float cornerSnapBlockedSign;

    // Corner wrap — smooth arc around a wall corner instead of instant snap.
    // Lerps position and slerps rotation over cornerWrapDuration seconds.
    private Vector3 cornerWrapFrom, cornerWrapTo;
    private Quaternion cornerWrapRotFrom, cornerWrapRotTo;
    private float cornerWrapTimer;
    [SerializeField] private float cornerWrapDuration = 0.25f;

    // Release grace — after Release() (free drop) block CheckLedge re-grab only.
    // Must NOT block CheckWall — player needs wall-slide on the next wall immediately.
    private float releaseCooldownTimer;
    [SerializeField] private float releaseCooldown = 0.4f;  // blocks re-grab after free drop
    public bool IsInReleaseCooldown => releaseCooldownTimer > 0f;

    // Track collider we just released from so we don't re-grab the SAME ledge after
    // cooldown expires. Cleared when the player grabs a different ledge or lands.
    private Collider releasedFromCollider;
    private float releasedFromSurfaceY;
    private const float ReleasedFromYTolerance = 0.5f;

    // Climb
    private Vector3 climbStartPos, climbTargetPos;
    private bool climbTriggerSent;
    private float climbTimer;
    private const float ClimbMaxDuration = 3f; // safety: exits if animator never enters LedgeClimb

    // Animator hashes
    private static readonly int HashIsLedgeHanging = Animator.StringToHash("IsLedgeHanging");
    private static readonly int HashIsShimmyLeft = Animator.StringToHash("IsShimmyLeft");
    private static readonly int HashIsShimmyRight = Animator.StringToHash("IsShimmyRight");
    private static readonly int HashClimbLedge = Animator.StringToHash("ClimbLedge");
    private static readonly int HashHopLeft = Animator.StringToHash("HopLeft");
    private static readonly int HashHopRight = Animator.StringToHash("HopRight");
    private static readonly int HashDropLedge = Animator.StringToHash("DropLedge");
    private static readonly int HashHangUp = Animator.StringToHash("HangUp");

    // Animation clip lengths — populated once in Initialize().
    // Used to scale animator.speed so arc animations fill the arc duration exactly.
    private Dictionary<string, float> clipLengths = new Dictionary<string, float>();

    // =========================================================================
    // INITIALIZE — call from PlayerController.Awake
    // =========================================================================

    public void Initialize(CharacterController cc, Animator anim, LayerMask layers, string tag)
    {
        controller = cc;
        animator = anim;
        netAnimator = anim ? anim.GetComponent<PurrNet.NetworkAnimator>() : null;
        ledgeLayers = layers;
        climbableTag = tag;

        // Cache animation clip lengths for arc-speed matching.
        // Clip name == asset name (filename without extension).
        clipLengths.Clear();
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            {
                if (!clipLengths.ContainsKey(clip.name))
                    clipLengths[clip.name] = clip.length;
            }
        }
    }

    // =========================================================================
    // ENTER / EXIT
    // =========================================================================

    public void GrabLedge(RaycastHit wallHitIn, RaycastHit surfaceHit)
    {
        // Sanity check: reject grabs where the surface is unreachably high above the
        // player. The player can only grab ledges roughly at head/hand height — if the
        // surface is much higher it means the downcast hit the wrong geometry (overhead
        // ceiling, a higher ledge, etc.) and the grab would look wrong.
        float maxReach = controller.height + 0.5f;
        if (surfaceHit.point.y > transform.position.y + maxReach)
        {
            Debug.Log($"[Traversal] GrabLedge REJECTED — surface {surfaceHit.point.y:F2} is {surfaceHit.point.y - transform.position.y:F2}m above player (max reach {maxReach:F2}m).");
            return;
        }

        // If we just released from this exact same collider/surface, reject the re-grab
        // to let the player wall-slide past it instead of ping-ponging.
        if (releasedFromCollider != null
            && wallHitIn.collider == releasedFromCollider
            && Mathf.Abs(surfaceHit.point.y - releasedFromSurfaceY) < ReleasedFromYTolerance)
        {
            Debug.Log("[Traversal] GrabLedge BLOCKED — same collider/surface we just released from.");
            return;
        }

        if (!TryResolveLedge(wallHitIn.point, wallHitIn.normal, surfaceHit.point.y, out RaycastHit lip, out float topY, out string why))
        {
            if (showDebugLogs) Debug.Log($"[Traversal] GrabLedge REJECTED — {why}");
            return;
        }

        Vector3 newHang = ComputeHangPos(lip.point, lip.normal, topY);
        if (!HasRoomToHang(newHang))
        {
            LastLedgeRejection = "no room to hang in front of the lip";
            if (showDebugLogs) Debug.Log("[Traversal] GrabLedge REJECTED — no room to hang in front of the lip.");
            return;
        }

        // New grab on a different ledge — clear released tracking.
        releasedFromCollider = null;

        wallHit = lip;
        wallNormal = lip.normal;
        hangPosition = newHang;
        surfacePoint = TopPointBehind(lip, topY);

        ApplyFacing(wallNormal);
        snapFrom = transform.position;
        snapTimer = 0f;
        snapDuration = Mathf.Clamp(Vector3.Distance(snapFrom, hangPosition) / 4f, SnapDuration, 0.3f);

        RefreshIK();
        SetAnimatorHang(true);
        SetState(TraversalState.LedgeHang);

        if (showDebugLogs) Debug.Log($"[Traversal] GrabLedge hangPos={hangPosition} surfY={surfacePoint.y:F2}");
    }

    // Triggers are not auto-synced, so they go through the NetworkAnimator when there is one.
    private void Fire(int trigger)
    {
        if (netAnimator && netAnimator.isSpawned) netAnimator.SetTrigger(trigger);
        else animator.SetTrigger(trigger);
    }

    public void Release()
    {
        animator.speed = 1f; // restore in case we were mid-arc

        // Store what we released from so GrabLedge can block re-grabs of the same surface.
        releasedFromCollider = wallHit.collider;
        releasedFromSurfaceY = surfacePoint.y;

        releaseCooldownTimer = releaseCooldown; // block CheckLedge re-grab only (see IsInReleaseCooldown)
        SetAnimatorHang(false);
        SetState(TraversalState.None);
        if (showDebugLogs) Debug.Log("[Traversal] Released.");
    }

    /// <summary>
    /// Call from PlayerController when the player touches the ground.
    /// Clears the released-collider tracking so the same ledge can be
    /// re-grabbed after landing (only blocks immediate re-grabs after drop).
    /// </summary>
    public void ClearReleaseMemory()
    {
        releasedFromCollider = null;
    }

    // =========================================================================
    // TICK
    // =========================================================================

    /// <summary>
    /// Must be called every FixedUpdate by PlayerController regardless of IsActive.
    /// Timers that must count down even when the motor is inactive live here.
    /// </summary>
    public void TickCooldowns()
    {
        // Here, not in Tick: a press left over from a climb must not fire on the next grab.
        if (jumpBufferTimer > 0f) jumpBufferTimer -= Time.fixedDeltaTime;
        if (releaseCooldownTimer > 0f) releaseCooldownTimer -= Time.fixedDeltaTime;
    }

    public void Tick(Vector2 moveInput, bool jumpPressed, bool dropPressed)
    {
        if (jumpPressed) jumpBufferTimer = JumpBufferTime;
        jumpPressed = jumpBufferTimer > 0f;

        switch (State)
        {
            case TraversalState.LedgeHang: TickHang(moveInput, jumpPressed, dropPressed); break;
            case TraversalState.Shimmy: TickShimmy(moveInput, jumpPressed, dropPressed); break;
            case TraversalState.CornerWrap: TickCornerWrap(); break;
            case TraversalState.Hop:
            case TraversalState.Drop:
            case TraversalState.HangUp: TickArc(); break;
            case TraversalState.Climb: TickClimb(); break;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // HANG IDLE
    // ─────────────────────────────────────────────────────────────────────────

    private void TickHang(Vector2 input, bool jumpPressed, bool dropPressed)
    {
        // Smooth snap toward hang position; any input skips the remainder immediately
        if (snapTimer < snapDuration)
        {
            snapTimer += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(snapTimer / snapDuration);
            // Input ends the snap early, but always at the hang spot - stopping part-way left
            // the player stuck under overhangs.
            if (Mathf.Abs(input.x) > 0.2f || jumpPressed || dropPressed) { snapTimer = snapDuration; t = 1f; }
            PlacePlayerAt(SnapPath(snapFrom, hangPosition, t));
            return;
        }

        // Tick down post-arc cooldown (prevents instant re-drop or re-hangup)
        if (arcCooldownTimer > 0f)
        {
            arcCooldownTimer -= Time.fixedDeltaTime;
            return;
        }

        if (dropPressed) { TryDrop(); return; }

        if (jumpPressed)
        {
            jumpBufferTimer = 0f;

            // ── S + Space: down to a lower ledge, or let go if there is none ──
            if (input.y < -0.4f) { TryDrop(); return; }

            // ── A/D + Space: targeted side hop ───────────────────────────────
            // Only arcs to a ledge if one is found in that direction.
            // Does NOT hop into empty space — if TryHop returns false the player
            // stays hanging and nothing happens, preserving safe intent.
            if (Mathf.Abs(input.x) > 0.4f)
            {
                TryHop(Mathf.Sign(input.x));
                return;
            }

            // ── W + Space: arc to higher ledge if one exists ─────────────────
            // Falls back to climbing the current ledge if no target found above.
            if (input.y > 0.4f)
            {
                if (TryHangUp()) return;
                StartClimb();   // no ledge above — climb current one instead
                return;
            }

            // ── Space alone: climb current ledge, or up if there is no room ──
            if (!StartClimb()) TryHangUp();
            return;
        }

        // Lateral input → begin shimmy
        if (Mathf.Abs(input.x) > 0.2f)
            SetState(TraversalState.Shimmy);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // SHIMMY
    //
    // Nothing stops shimmy except a genuine end of wall (TryRefreshContact fails
    // AND TryCornerSnap finds no adjacent face).
    //
    // Corners: TryCornerSnap detects the adjacent face, commits the new ledge
    // data, then enters CornerWrap state which smoothly lerps position and
    // rotation around the corner over ~0.25s.
    // ─────────────────────────────────────────────────────────────────────────

    private void TickShimmy(Vector2 input, bool jumpPressed, bool dropPressed)
    {
        // No lateral input → return to idle hang
        if (Mathf.Abs(input.x) < 0.1f)
        {
            cornerSnapBlockedSign = 0f;
            SetState(TraversalState.LedgeHang);
            animator.SetBool(HashIsShimmyLeft, false);
            animator.SetBool(HashIsShimmyRight, false);
            return;
        }

        if (dropPressed) { TryDrop(); return; }

        if (jumpPressed)
        {
            jumpBufferTimer = 0f;
            if (input.y < -0.4f) { TryDrop(); return; }
            if (Mathf.Abs(input.x) > 0.4f) { TryHop(Mathf.Sign(input.x)); return; }
            if (!StartClimb()) TryHangUp();
            return;
        }

        float sign = Mathf.Sign(input.x);

        // Clear blocked direction when player reverses shimmy
        if (Mathf.Abs(cornerSnapBlockedSign) > 0f && Mathf.Sign(cornerSnapBlockedSign) != Mathf.Sign(sign))
            cornerSnapBlockedSign = 0f;

        var snap = TakeSnapshot();

        // Move one step laterally
        controller.Move(transform.right * sign * shimmySpeed * Time.fixedDeltaTime);

        if (TryRefreshContact())
        {
            // Ledge still valid at new position — continue
            cornerSnapBlockedSign = 0f;
            animator.SetBool(HashIsShimmyLeft, sign < 0);
            animator.SetBool(HashIsShimmyRight, sign > 0);
        }
        else
        {
            // Stepped off this wall face. Revert to pre-step position.
            MovePlayerTo(snap.Position);
            RestoreSnapshot(snap);

            if (cornerSnapCooldown > 0) { cornerSnapCooldown--; }
            else if (Mathf.Abs(cornerSnapBlockedSign) > 0f && Mathf.Sign(cornerSnapBlockedSign) == Mathf.Sign(sign))
            {
                // Already proven no adjacent face in this direction — stop retrying.
                animator.SetBool(HashIsShimmyLeft, false);
                animator.SetBool(HashIsShimmyRight, false);
            }
            else if (TryCornerSnap(sign))
            {
                // TryCornerSnap entered CornerWrap state — nothing else needed here.
                cornerSnapBlockedSign = 0f;
            }
            else
            {
                cornerSnapBlockedSign = sign;
                animator.SetBool(HashIsShimmyLeft, false);
                animator.SetBool(HashIsShimmyRight, false);
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // CORNER WRAP — smooth arc around a wall corner
    //
    // Lerps position and slerps rotation over cornerWrapDuration so the
    // player slides around the corner visually instead of snapping 90°.
    // On completion enters LedgeHang at the new face.
    // ─────────────────────────────────────────────────────────────────────────

    private void TickCornerWrap()
    {
        cornerWrapTimer += Time.fixedDeltaTime;
        float t = Mathf.Clamp01(cornerWrapTimer / cornerWrapDuration);
        float s = Mathf.SmoothStep(0f, 1f, t);

        Vector3 pos = Vector3.Lerp(cornerWrapFrom, cornerWrapTo, s);
        transform.rotation = Quaternion.Slerp(cornerWrapRotFrom, cornerWrapRotTo, s);

        controller.enabled = false;
        transform.position = pos;
        controller.enabled = true;

        RefreshIK();

        if (t >= 1f)
        {
            snapFrom = transform.position;
            snapTimer = snapDuration = SnapDuration; // already at target — skip snap-to-hang
            cornerSnapCooldown = 8;
            SetState(TraversalState.LedgeHang);
            if (showDebugLogs) Debug.Log("[CornerWrap] Complete → LedgeHang.");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ARC  (Hop / Drop / HangUp share the same update)
    // ─────────────────────────────────────────────────────────────────────────

    private void TickArc()
    {
        arcTimer += Time.fixedDeltaTime;
        float t = Mathf.Clamp01(arcTimer / arcDuration);
        float s = Mathf.SmoothStep(0f, 1f, t);

        Vector3 pos = Vector3.Lerp(arcFrom, arcTo, s);
        pos.y += arcHeight * 4f * t * (1f - t);   // parabolic vertical arc
        // Placed, not swept: the end point is a checked ledge, and a swept move caught on
        // overhangs and stopped short (the player ended up inside or under the ledge).
        PlacePlayerAt(pos);

        if (t >= 1f)
        {
            animator.speed = 1f; // restore normal playback speed after arc
            wallNormal = arcNewNormal;
            wallHit = arcNewWallHit;
            hangPosition = arcTo;
            surfacePoint = new Vector3(arcTo.x, arcSurfaceY, arcTo.z);
            ApplyFacing(wallNormal);
            RefreshIK();
            snapTimer = snapDuration = SnapDuration; // already at target — skip snap
            arcCooldownTimer = arcCooldown;  // block drop/hangup re-trigger for a moment
            SetAnimatorHang(true);
            SetState(TraversalState.LedgeHang);
            if (showDebugLogs) Debug.Log("[Traversal] Arc complete → LedgeHang.");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // CLIMB
    // ─────────────────────────────────────────────────────────────────────────

    private bool StartClimb()
    {
        // Sync hangPosition XZ to the player's actual position before moving.
        // During shimmy, hangPosition is updated every step by TryRefreshContact,
        // but the Y may lag slightly. Syncing XZ here prevents any teleport back
        // to a stale lateral position from before shimmy/drop sequences, while
        // MovePlayerTo still corrects the player to the proper hang height.
        hangPosition = new Vector3(transform.position.x, hangPosition.y, transform.position.z);
        MovePlayerTo(hangPosition);

        // Refresh surfacePoint with a fresh raycast. After shimmy steps where the
        // surface scan missed (seam / thin mesh), surfacePoint XZ can be stuck at
        // the original grab position. ComputeClimbTarget uses surfacePoint for XZ,
        // so a stale value causes the climb to teleport the player laterally.
        RefreshSurfacePointForClimb();

        climbStartPos = transform.position; // use actual CC position after move
        if (!TryComputeClimbTarget(out climbTargetPos))
        {
            // Nothing to stand on (top too narrow or blocked): stay hanging instead of being
            // pushed into a wall or off the far side of a thin pillar.
            LastLedgeRejection = "no room to stand on top";
            Debug.Log("[Climb] No room on top of this ledge — staying on the ledge.");
            return false;
        }
        climbTimer = 0f;

        // Set ClimbLedge trigger BEFORE SetAnimatorHang.
        // If the animator is in a shimmy state, trigger transitions fire immediately
        // (before the IsShimmyX=false condition transition can fire). This ensures
        // LedgeClimb is entered in the same frame, not deferred via LedgeHang.
        Fire(HashClimbLedge);
        climbTriggerSent = true; // already sent

        SetAnimatorHang(false);
        SetState(TraversalState.Climb);
        Debug.Log($"[Climb] start={climbStartPos}  target={climbTargetPos}  hangPos={hangPosition}  surfPt={surfacePoint}");
        return true;
    }

    private void TickClimb()
    {
        climbTimer += Time.fixedDeltaTime;

        // Trigger already sent in StartClimb — nothing to do here.
        // (climbTriggerSent is always true when TickClimb runs)

        // Safety timeout: if animator never enters LedgeClimb tag
        // (trigger consumed mid-transition, tag missing, etc.) teleport to
        // target and exit so the player can never be permanently stuck.
        if (climbTimer >= ClimbMaxDuration)
        {
            if (showDebugLogs) Debug.LogWarning("[Traversal] Climb timed out — forcing exit.");
            controller.Move(climbTargetPos - transform.position);
            SetState(TraversalState.None);
            return;
        }

        AnimatorStateInfo asi = animator.GetCurrentAnimatorStateInfo(0);
        if (!asi.IsTag("LedgeClimb")) return;

        float norm = Mathf.Clamp01(asi.normalizedTime);
        float tY = climbCurveY.Evaluate(norm);
        float tXZ = climbCurveXZ.Evaluate(norm);

        float targetY = Mathf.Lerp(climbStartPos.y, climbTargetPos.y, tY);
        Vector3 xz = Vector3.Lerp(
            new Vector3(climbStartPos.x, 0f, climbStartPos.z),
            new Vector3(climbTargetPos.x, 0f, climbTargetPos.z), tXZ);

        // Scripted path: the capsule would catch on the wall below the top and then cover the
        // whole step forward in a frame or two once it cleared the edge.
        controller.enabled = false;
        transform.position = new Vector3(xz.x, targetY, xz.z);
        controller.enabled = true;

        if (norm >= 1f)
        {
            SetState(TraversalState.None);
            if (showDebugLogs) Debug.Log("[Traversal] Climb complete.");
        }
    }

    // =========================================================================
    // HOP — targeted side jump  (A/D + Space)
    //
    // Casts in the shimmy direction, finds the next climbable ledge face,
    // then arcs the player to hang on it. Returns false and does nothing
    // if no valid target exists — never jumps into empty space.
    // =========================================================================

    private bool TryHop(float sign)
    {
        // Unconditional entry log — always fires if TryHop is reached at all
        Debug.Log($"[Hop] TryHop called sign={sign}  pos={transform.position}  right={transform.right}");

        // Cast from hand height (hands are near surface level while hanging)
        float handY = transform.position.y + hangHandHeight;
        Vector3 origin = new Vector3(transform.position.x, handY, transform.position.z);
        Vector3 dir = transform.right * sign;

        // Player hangs controller.radius in front of the wall face.
        // Offset origin to the wall face so the sweep stays in the same plane
        // where adjacent wall faces exist (without this the cast misses by ~0.18m).
        Vector3 wallFaceOrigin = new Vector3(
            origin.x - wallNormal.x * controller.radius,
            origin.y,
            origin.z - wallNormal.z * controller.radius
        );
        Debug.Log($"[Hop] SphereCast wallFaceOrigin={wallFaceOrigin}  hangOrigin={origin}  dir={dir}  maxDist={hopMaxDistance}");

        bool wallHitSuccess = Physics.SphereCast(wallFaceOrigin, controller.radius * 0.8f, dir,
                out RaycastHit wallResult, hopMaxDistance, ledgeLayers, QueryTriggerInteraction.Ignore);

        if (!wallHitSuccess)
        { Debug.Log("[Hop] SphereCast missed — no wall in range."); return false; }

        Debug.Log($"[Hop] Wall hit: {wallResult.collider.name}  tag={wallResult.collider.tag}  climbableTag={climbableTag}");

        if (!IsClimbable(wallResult.collider))
        { Debug.Log($"[Hop] Wall not climbable (tag mismatch: got '{wallResult.collider.tag}' need '{climbableTag}')."); return false; }

        // Surface scan: start at current surfacePoint.y + 0.5f, cast down 6m.
        // Offset inward (against normal) so the ray lands on the ledge top, not past it.
        // Do NOT start +3m above wallResult.point — that overshoots and finds ledges
        // far above the intended target.
        float scanTopY = surfacePoint.y + 0.5f;
        Vector3 scanOrigin = new Vector3(
            wallResult.point.x - wallResult.normal.x * (controller.radius + 0.1f),
            scanTopY,
            wallResult.point.z - wallResult.normal.z * (controller.radius + 0.1f)
        );
        Debug.Log($"[Hop] Surface scan origin={scanOrigin}  down 6f");
        if (!Physics.Raycast(scanOrigin, Vector3.down, out RaycastHit surfHit, 6f, ledgeLayers))
        { Debug.Log("[Hop] Surface scan missed — no ledge top found."); return false; }

        Debug.Log($"[Hop] Surface found at y={surfHit.point.y:F2}  currentSurfY={surfacePoint.y:F2}");

        // Reject hops where the target surface is at a very different height.
        // Hops are meant to be lateral — large vertical gaps indicate the scan
        // hit a different geometry piece (invisible wall, distant ledge, etc.).
        float vertDelta = Mathf.Abs(surfHit.point.y - surfacePoint.y);
        if (vertDelta > hopMaxVerticalDelta)
        {
            Debug.Log($"[Hop] Vertical delta too large ({vertDelta:F2} > {hopMaxVerticalDelta:F2}) — rejecting.");
            return false;
        }

        // The SphereCast hit the SIDE face of the target ledge (the face perpendicular
        // to the hop direction). We want the SAME-FACING face — the one whose normal
        // matches our current wallNormal — so the player lands facing the same direction.
        // Cast from far away in the current wallNormal direction toward the target collider.
        Vector3 correctOrigin = new Vector3(
            wallResult.point.x + wallNormal.x * (hopMaxDistance + 1f),
            handY,
            wallResult.point.z + wallNormal.z * (hopMaxDistance + 1f)
        );
        if (Physics.Raycast(correctOrigin, -wallNormal, out RaycastHit correctFace,
                (hopMaxDistance + 1f) * 2f, ledgeLayers)
            && correctFace.collider == wallResult.collider
            && Vector3.Dot(correctFace.normal, wallNormal) > 0.8f)
        {
            Debug.Log($"[Hop] Corrected to same-facing face: point={correctFace.point}  normal={correctFace.normal}");
            wallResult = correctFace;
        }
        else
        {
            Debug.Log($"[Hop] Could not find same-facing face (dot too low or miss) — using side face");
        }

        if (!TryResolveLedge(wallResult.point, wallResult.normal, surfHit.point.y, out RaycastHit hopLip, out float hopTopY, out string hopWhy))
        { Debug.Log($"[Hop] Target is not a ledge — {hopWhy}"); return false; }
        wallResult = hopLip;
        surfHit.point = TopPointBehind(hopLip, hopTopY);

        Vector3 targetPos = ComputeHangPos(hopLip.point, hopLip.normal, hopTopY);

        // Fire trigger BEFORE StartArc clears IsLedgeHanging
        string hopClip = sign > 0 ? "braced_hop_right" : "braced_hop_left";
        Fire(sign > 0 ? HashHopRight : HashHopLeft);
        StartArc(TraversalState.Hop, targetPos, wallResult, surfHit.point.y, hopDuration, hopArcHeight, hopClip);
        if (showDebugLogs) Debug.Log($"[Hop] {(sign > 0 ? "Right" : "Left")} → {targetPos}");
        return true;
    }

    // =========================================================================
    // DROP — targeted downward move  (S + Space)
    //
    // Casts straight down from just below the current surface to find the next
    // lower ledge. Arcs to it if found; releases freely if not.
    //
    // Origin uses surfacePoint.y (not hangPosition.y which is ~1.8 m lower on a
    // standard capsule). Starting from hangPosition.y missed close ledges because
    // the cast began far below the current ledge surface already.
    // =========================================================================

    private void TryDrop()
    {
        Debug.Log($"[Drop] TryDrop called  hangPos={hangPosition}  surfY={surfacePoint.y:F2}  maxDist={dropMaxDistance}");

        if (!TryFindNextLedge(-1f, dropMaxDistance, out RaycastHit dropLip, out float dropTopY, out Vector3 targetPos))
        {
            Release();
            Debug.Log("[Drop] No ledge below — releasing.");
            return;
        }

        // Fire trigger BEFORE StartArc clears IsLedgeHanging so the animator
        // is still in the hang state when it receives the trigger.
        Fire(HashDropLedge);
        StartArc(TraversalState.Drop, targetPos, dropLip, dropTopY, ArcTime(dropDuration, dropTopY), 0f, "braced drop");
        if (showDebugLogs) Debug.Log($"[Drop] → {targetPos} (surfY={dropTopY:F2})");
    }

    // =========================================================================
    // HANG UP — targeted upward move  (W + Space)
    //
    // Casts upward from just above the current surface to find the next higher
    // ledge. Returns true and arcs to it if found. Returns false if not found —
    // TickHang then falls back to StartClimb (climb current ledge).
    //
    // Origin uses surfacePoint.y + 0.15f (not headY + 0.05f).
    // headY ≈ surfacePoint.y, so the old origin was essentially at the ledge
    // surface — the SphereCast immediately hit the current ledge's own geometry,
    // failed the vertical-gain check, and always returned false.
    // =========================================================================

    private bool TryHangUp()
    {
        if (!TryFindNextLedge(1f, hangUpMaxDistance, out RaycastHit upLip, out float topSurfaceY, out Vector3 targetPos))
        {
            LastLedgeRejection = "no ledge within reach above";
            Debug.Log("[HangUp] No ledge found above.");
            return false;
        }

        Fire(HashHangUp);
        StartArc(TraversalState.HangUp, targetPos, upLip, topSurfaceY, ArcTime(hangUpDuration, topSurfaceY), 0.5f, "braced_hang_up");
        Debug.Log($"[HangUp] Arc → {targetPos}  surfY={topSurfaceY:F2}");
        return true;
    }

    // =========================================================================
    // CORNER SNAP — detect adjacent face and start smooth CornerWrap arc
    //
    // How it works: cast in the shimmy direction (transform.right * sign) from the
    // current hang position. For a 90° box corner this vector is exactly
    // perpendicular to the current wall and points directly at the new face —
    // no rotation math required. A small ±15°, ±30° sweep handles non-90° angles
    // and minor positional error.
    //
    // On success: wallNormal, wallHit, hangPosition, surfacePoint update
    // immediately, then CornerWrap state lerps position and rotation over
    // cornerWrapDuration seconds for a smooth visual transition.
    // =========================================================================

    private bool TryCornerSnap(float sign)
    {
        float surfY = hangPosition.y + HangDrop;
        // Offset to wall face plane — hangPosition is controller.radius in front of the face.
        // Adjacent wall geometry starts at the corner edge; a ray from in front of the face
        // misses the box geometry of the adjacent wall entirely.
        Vector3 origin = new Vector3(
            hangPosition.x - wallNormal.x * controller.radius,
            surfY - 0.1f,
            hangPosition.z - wallNormal.z * controller.radius
        );
        Vector3 primary = transform.right * sign;

        // For a 90° exterior box corner, transform.right*sign is PARALLEL to the adjacent
        // face — it never intersects it. Use the predicted adjacent face normal instead.
        //
        // Adjacent face normal = AngleAxis(-90 * sign, up) * wallNormal
        //   wallNormal=(0,0,1), sign=+1 → N2=(1,0,0) ✓ (East face)
        //   wallNormal=(0,0,1), sign=-1 → N2=(-1,0,0) ✓ (West face)
        //
        // Origin: step slightly around the corner (in N2 direction) so we are in
        // front of the adjacent face, then cast in -N2 direction toward it.
        Vector3 N2 = Quaternion.AngleAxis(-90f * sign, Vector3.up) * wallNormal;
        // Push slightly inward past the corner seam so aroundCorner is clearly in
        // front of the adjacent face, not sitting on the shared edge.
        Vector3 aroundCorner = origin
                             + N2 * (controller.radius + 0.25f)
                             - wallNormal * 0.15f;   // step past the edge seam
        Vector3 castInward = -N2;

        Debug.Log($"[CornerSnap] sign={sign}  wallFaceOrigin={origin}  N2={N2}  aroundCorner={aroundCorner}");

        // Probe list: geometric primary first, then angular fallbacks
        var probeList = new (Vector3 o, Vector3 d)[] {
            (aroundCorner, castInward),                                                              // geometric: exact 90°
            (aroundCorner, Quaternion.AngleAxis( 15f, Vector3.up) * castInward),                    // +15° sweep
            (aroundCorner, Quaternion.AngleAxis(-15f, Vector3.up) * castInward),                    // -15° sweep
            (origin,       Quaternion.AngleAxis(-90f * sign,        Vector3.up) * wallNormal * -1), // old-style fallback
            (origin,       Quaternion.AngleAxis(-90f * sign + 15f,  Vector3.up) * wallNormal * -1),
            (origin,       Quaternion.AngleAxis(-90f * sign - 15f,  Vector3.up) * wallNormal * -1),
        };

        RaycastHit hit = default;
        bool found = false;

        for (int i = 0; i < probeList.Length; i++)
        {
            var (o, d) = probeList[i];
            if (!Physics.Raycast(o, d, out RaycastHit h, 1.5f, ledgeLayers, QueryTriggerInteraction.Ignore))
            { Debug.Log($"[CornerSnap] Probe {i} miss  origin={o}  dir={d}"); continue; }
            if (!IsClimbable(h.collider))
            { Debug.Log($"[CornerSnap] Probe {i} not climbable: {h.collider.name}"); continue; }
            float dot = Vector3.Dot(h.normal, wallNormal);
            if (dot > 0.85f)
            { Debug.Log($"[CornerSnap] Probe {i} same face dot={dot:F2}"); continue; }
            Debug.Log($"[CornerSnap] Probe {i} HIT {h.collider.name}  normal={h.normal}  point={h.point}");
            hit = h;
            found = true;
            break;
        }

        if (!found) { Debug.Log("[CornerSnap] All probes failed — end of ledge."); return false; }

        // Where this face ends (collider bounds were wrong for MeshColliders).
        if (!TryFindLedgeTop(hit.point, hit.normal, 1.0f, out float cornerTopY)
            || Mathf.Abs(cornerTopY - surfY) > 0.5f)
        { Debug.Log("[CornerSnap] Adjacent face has no ledge at this height — end of ledge."); return false; }
        if (!TryResolveLedge(hit.point, hit.normal, cornerTopY, out RaycastHit cornerLip, out cornerTopY, out string cornerWhy))
        { Debug.Log($"[CornerSnap] Adjacent face is not a ledge — {cornerWhy}"); return false; }
        hit = cornerLip;
        Debug.Log($"[CornerSnap] Top surface at y={cornerTopY:F2} ({hit.collider.name})");

        // Commit: instant face swap
        Vector3 oldNormal = wallNormal; // save before overwrite
        wallNormal = hit.normal;
        wallHit = hit;

        Vector3 newHang = new Vector3(
            hit.point.x + hit.normal.x * controller.radius,
            cornerTopY - HangDrop,
            hit.point.z + hit.normal.z * controller.radius
        );

        // After snap the player is placed at the corner edge of the new face.
        // Any shimmy step in the same direction immediately fails TryRefreshContact
        // because the new face doesn't exist past that corner point. Nudge the hang
        // position AGAINST the old normal (into the new face) so the player starts
        // solidly on the new wall face, not at its endpoint.
        float nudgeAmt = controller.radius * 1.2f;
        newHang.x -= oldNormal.x * nudgeAmt;
        newHang.z -= oldNormal.z * nudgeAmt;

        hangPosition = newHang;
        surfacePoint = new Vector3(newHang.x, cornerTopY, newHang.z);

        // Start smooth corner wrap instead of instant teleport.
        // Position and rotation lerp over cornerWrapDuration seconds.
        cornerWrapFrom = transform.position;
        cornerWrapTo = hangPosition;
        cornerWrapRotFrom = transform.rotation;
        cornerWrapRotTo = Quaternion.LookRotation(-wallNormal);
        cornerWrapTimer = 0f;

        animator.SetBool(HashIsShimmyLeft, false);
        animator.SetBool(HashIsShimmyRight, false);
        SetState(TraversalState.CornerWrap);

        cornerSnapCooldown = 8;
        Debug.Log($"[CornerSnap] Starting wrap. Normal={wallNormal}  hangPos={hangPosition}  nudge={nudgeAmt:F2}");
        return true;
    }

    // =========================================================================
    // CONTACT REFRESH — verifies ledge still valid after a shimmy step
    //
    // Uses -wallNormal for the wall cast (stable; transform.forward drifts).
    // Surface scan window is generous (±0.5 m) so normal platform height variation
    // never falsely fails a shimmy step.
    // If the wall hit succeeds but the surface scan misses (e.g. at a seam),
    // the step is still accepted — don't abort shimmy over a surface-only miss.
    // =========================================================================

    private bool TryRefreshContact()
    {
        float surfY = transform.position.y + HangDrop;
        Vector3 origin = new Vector3(transform.position.x, surfY - 0.1f, transform.position.z);
        Vector3 toWall = -wallNormal; toWall.y = 0f; toWall.Normalize();

        // Wall check — if the wall itself is gone this is a genuine edge or corner
        if (!Physics.Raycast(origin, toWall, out RaycastHit newWH,
                controller.radius + 0.3f, ledgeLayers, QueryTriggerInteraction.Ignore)
            || !IsClimbable(newWH.collider))
        {
            LastLedgeRejection = "shimmy: wall ray missed";
            if (showDebugLogs) Debug.Log($"[ShimmyDbg] wall ray missed from {origin} dir {toWall}");
            return false;
        }

        Vector3 facet = newWH.normal; facet.y = 0f;
        newWH.normal = SmoothWallNormal(newWH.point, -toWall, facet.sqrMagnitude > 0.01f ? facet.normalized : -toWall, newWH.collider);

        // Surface scan — generous window, never blocks a valid shimmy
        Vector3 surfOrigin = new Vector3(
            transform.position.x + toWall.x * (controller.radius + 0.05f),
            surfY + 0.5f,
            transform.position.z + toWall.z * (controller.radius + 0.05f)
        );

        if (!Physics.Raycast(surfOrigin, Vector3.down, out RaycastHit surfHit, 1.0f, ledgeLayers))
        {
            // Wall is present but surface scan missed (seam / thin mesh edge).
            // Accept step WITHOUT Y correction — but MUST update hangPosition XZ.
            // If we skip this, hangPosition stays at the original grab point.
            // StartClimb calls MovePlayerTo(hangPosition) → teleport back to start.
            wallNormal = newWH.normal;
            wallHit = newWH;
            Vector3 onWall = SnapToWall(newWH);
            hangPosition = new Vector3(onWall.x, hangPosition.y, onWall.z); // keep last known Y
            controller.Move(hangPosition - transform.position);
            TurnToFace(wallNormal);
            RefreshIK();
            return true;
        }

        // Full commit with Y correction.
        // Use controller.Move (not transform.position =) to keep the CharacterController's
        // internal position in sync with transform.position. Direct assignment bypasses
        // the CC and causes climbStartPos to be captured from a desynced position,
        // making the climb lerp start from the wrong place.
        // Still a real ledge here? (A block on top, or a shallow moulding, ends the shimmy.)
        if (!TryResolveLedge(newWH.point, newWH.normal, surfHit.point.y, out RaycastHit stepLip, out float stepTopY, out string stepWhy))
        {
            if (showDebugLogs) Debug.Log($"[ShimmyDbg] refused at {newWH.point:F3} surf {surfHit.point.y:F2} ({surfHit.collider.name}): {stepWhy}");
            return false;
        }
        if (showDebugLogs) Debug.Log($"[ShimmyDbg] pos {transform.position:F3} wallHit {newWH.point:F3} n {newWH.normal:F2} lip {stepLip.point:F3} ln {stepLip.normal:F2} top {stepTopY:F2}");
        newWH = stepLip;
        surfHit.point = TopPointBehind(stepLip, stepTopY);

        wallNormal = newWH.normal;
        wallHit = newWH;
        // Re-project onto the wall every step. On a flat wall this changes nothing; on a round
        // pillar a sideways step moves away from the surface, and without this the player
        // drifted off until the wall ray missed and the shimmy stopped.
        Vector3 snapped = SnapToWall(newWH);
        hangPosition = new Vector3(
            snapped.x,
            surfHit.point.y - HangDrop,
            snapped.z
        );
        surfacePoint = surfHit.point;

        controller.Move(hangPosition - transform.position);
        TurnToFace(wallNormal);
        RefreshIK();
        return true;
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private void StartArc(TraversalState arcState, Vector3 to, RaycastHit newWallHit,
                           float newSurfaceY, float duration, float height,
                           string arcClipName = null)
    {
        arcFrom = transform.position; // not hangPosition — CC may not land exactly there
        arcTo = to;
        arcNewNormal = newWallHit.normal;
        arcNewWallHit = newWallHit;
        arcSurfaceY = newSurfaceY;
        arcTimer = 0f;
        arcDuration = duration;
        arcHeight = height;

        // Scale animator speed so the arc animation fills the arc duration exactly.
        // If the clip is longer than the arc, speed up; if shorter, slow down.
        // Restores to 1.0 in TickArc when the arc completes.
        if (!string.IsNullOrEmpty(arcClipName)
            && clipLengths.TryGetValue(arcClipName, out float clipLen)
            && clipLen > 0f && duration > 0f)
        {
            animator.speed = clipLen / duration;
            if (showDebugLogs) Debug.Log($"[Arc] Anim speed={animator.speed:F2}  clip={arcClipName} ({clipLen:F2}s)  arc={duration:F2}s");
        }
        else
        {
            animator.speed = 1f;
        }

        // Always clear IsLedgeHanging during arcs. This prevents the
        // AnyState → Ledge Hang transition (condition: IsLedgeHanging=true)
        // from yanking the animator out of the Hang Up / Drop / Hop state
        // back to idle hang within ~0.1s. The hang bool is restored when
        // the arc completes in TickArc.
        SetAnimatorHang(false);

        SetState(arcState);
    }

    private Vector3 ComputeHangPos(Vector3 lipPoint, Vector3 lipNormal, float surfaceY)
    {
        Vector3 n = lipNormal; n.y = 0f; n.Normalize();
        return new Vector3(lipPoint.x + n.x * controller.radius, surfaceY - HangDrop, lipPoint.z + n.z * controller.radius);
    }

    private Vector3 ComputeHangPos(Vector3 wallPoint, float surfaceY)
        => new Vector3(
            wallPoint.x + wallNormal.x * controller.radius,
            surfaceY - HangDrop,
            wallPoint.z + wallNormal.z * controller.radius
        );

    // Longer moves take longer, so a big reach doesn't look like a teleport.
    private float ArcTime(float baseTime, float targetTopY)
        => baseTime * Mathf.Max(1f, Mathf.Abs(targetTopY - surfacePoint.y) / 2f);

    // The nearest real ledge above (sign 1) or below (sign -1) on this wall, checked height by height
    // from in front. A single ray along the wall missed anything set back or sticking out, and
    // found nothing on a pillar whose width changes on the way up.
    private bool TryFindNextLedge(float sign, float maxDistance, out RaycastHit lip, out float topY, out Vector3 hangPos)
    {
        lip = default; topY = 0f; hangPos = default;
        Vector3 outward = wallNormal; outward.y = 0f; outward.Normalize();
        const float step = 0.05f;

        // Also search toward the middle of the object: on a rough block the wall direction can point
        // well off centre, and a ray along it misses a thin shaft further down.
        Vector3 fromCentre = outward;
        if (wallHit.collider != null)
        {
            Vector3 c = wallHit.point - wallHit.collider.bounds.center; c.y = 0f;
            if (c.sqrMagnitude > 0.01f) fromCentre = c.normalized;
        }

        for (float d = 0.4f; d <= maxDistance; d += step)
        {
            float hint = surfacePoint.y + sign * d;
            // Both directions at every height: a ray along the wall direction can hit a thin shaft at a
            // grazing angle and fail, on the same side where the ray through the centre succeeds.
            if (TryLedgeAlong(outward, hint, out lip, out topY, out hangPos)) return true;
            if (fromCentre != outward && TryLedgeAlong(fromCentre, hint, out lip, out topY, out hangPos)) return true;
        }
        return false;
    }

    private bool TryLedgeAlong(Vector3 n, float hint, out RaycastHit lip, out float topY, out Vector3 hangPos)
    {
        lip = default; topY = 0f; hangPos = default;
        Vector3 from = new Vector3(wallHit.point.x, hint - 0.06f, wallHit.point.z) + n * 1.2f;
        if (!RaycastIgnoringSelf(from, -n, 3f, out RaycastHit face)) return false;

        string why = null;
        RaycastHit candidate = default;
        float candidateTop = hint;
        if (!ResolveLedge(face.point, n, hint, ref candidate, ref candidateTop, ref why)) return false;
        if (Mathf.Abs(candidateTop - surfacePoint.y) < 0.25f) return false;

        Vector3 pos = ComputeHangPos(candidate.point, candidate.normal, candidateTop);
        if (!HasRoomToHang(pos)) return false;

        lip = candidate; topY = candidateTop; hangPos = pos;
        return true;
    }

    /// <summary>
    /// Sliding down a wall that carries on above: grab a ledge on it when the hands reach it. The
    /// normal grab only looks for the end of the wall, so it never sees a ledge on a pillar shaft.
    /// </summary>
    public bool TryGrabAtHands(RaycastHit wall)
    {
        if (IsActive || releaseCooldownTimer > 0f) return false;
        Vector3 n = wall.normal; n.y = 0f;
        if (n.sqrMagnitude < 0.01f) return false;
        n.Normalize();

        float handY = transform.position.y + hangHandHeight;
        for (float hint = handY + 0.25f; hint >= handY - 0.25f; hint -= 0.05f)
        {
            Vector3 from = new Vector3(wall.point.x, hint - 0.06f, wall.point.z) + n * 1.2f;
            if (!RaycastIgnoringSelf(from, -n, 1.8f, out RaycastHit face)) continue;
            string why = null;
            RaycastHit candidate = default;
            float top = hint;
            if (!ResolveLedge(face.point, n, hint, ref candidate, ref top, ref why)) continue;

            RaycastHit surface = candidate;
            surface.point = TopPointBehind(candidate, top);
            GrabLedge(candidate, surface);
            return IsActive;
        }
        return false;
    }

    /// <summary>
    /// The one definition of a ledge, used by every grab, shimmy step, hop, drop, hang-up and
    /// corner. Given a point on a wall and roughly where its top is, a ledge is:
    ///   - a lip: the outermost face just below the top (found from in front, so an overhanging
    ///     capital gives its outer edge, not the shaft underneath),
    ///   - a top that is flat enough (maxLedgeSlope) and reaches back minLedgeDepth from the lip,
    ///   - free space minLedgeClearance above the top for the hands,
    ///   - nothing sticking out further than the lip just above it (the hands would be inside it).
    /// Returns the lip hit (point + flat normal) and the exact top height.
    /// </summary>
    private bool TryResolveLedge(Vector3 wallPoint, Vector3 wallNormalIn, float topYHint,
                                 out RaycastHit lip, out float topY, out string reason)
    {
        lip = default; topY = topYHint; reason = null;
        bool ok = ResolveLedge(wallPoint, wallNormalIn, topYHint, ref lip, ref topY, ref reason);
        if (!ok) LastLedgeRejection = $"{reason} (top y {topYHint:F2})";
        return ok;
    }

    private bool ResolveLedge(Vector3 wallPoint, Vector3 wallNormalIn, float topYHint,
                              ref RaycastHit lip, ref float topY, ref string reason)
    {
        Vector3 n = wallNormalIn; n.y = 0f;
        if (n.sqrMagnitude < 0.01f) { reason = "wall is not vertical"; return false; }
        n.Normalize();

        // Lip: cast toward the wall from well in front, just below the top.
        Vector3 from = new Vector3(wallPoint.x, topYHint - 0.06f, wallPoint.z) + n * 1.2f;
        if (!RaycastIgnoringSelf(from, -n, 1.8f, out lip))
        { reason = "no face under the top"; return false; }
        if (!IsClimbable(lip.collider)) { reason = $"{lip.collider.name} is not Climbable"; return false; }
        Vector3 ln = lip.normal; ln.y = 0f;
        if (ln.sqrMagnitude < 0.3f) { reason = "lip face is not vertical"; return false; }
        ln = SmoothWallNormal(lip.point, n, ln.normalized, lip.collider);
        lip.normal = ln;

        // Top just behind the edge: flat enough, and at the expected height.
        Vector3 edge = lip.point - ln * 0.05f;
        if (!Physics.Raycast(new Vector3(edge.x, topYHint + 0.4f, edge.z), Vector3.down, out RaycastHit top, 0.6f,
                ledgeLayers, QueryTriggerInteraction.Ignore))
        { reason = "nothing to grip above the lip (something sits on top)"; return false; }
        if (Vector3.Angle(top.normal, Vector3.up) > maxLedgeSlope) { reason = "top is too steep"; return false; }
        if (Mathf.Abs(top.point.y - topYHint) > 0.15f) { reason = "a different surface sits just above this top"; return false; }
        topY = top.point.y;

        // Not covered: casts from inside a mesh see nothing, so a surface hidden under a wider part
        // of the same mesh (a pillar's capital) passed the checks here, with the hands inside the stone.
        const float overhangProbeFrom = 1.2f, overhangTolerance = 0.05f;
        Vector3 aboveLip = new Vector3(lip.point.x, topY + 0.1f, lip.point.z) + ln * overhangProbeFrom;
        if (RaycastIgnoringSelf(aboveLip, -ln, overhangProbeFrom, out RaycastHit over)
            && over.distance < overhangProbeFrom - overhangTolerance)
        { reason = "something overhangs this ledge"; return false; }

        // A seam in a flat face, right under the real top: the hands could reach the top itself.
        const float seamFlush = 0.05f, realTopWithin = 1f;
        if (RaycastIgnoringSelf(aboveLip, -ln, overhangProbeFrom + seamFlush, out RaycastHit flush) && flush.collider == lip.collider
            && !RaycastIgnoringSelf(aboveLip + Vector3.up * realTopWithin, -ln, overhangProbeFrom + seamFlush, out _))
        { reason = "the real top is just above this"; return false; }

        // Deep enough for a hand: the same top continues minLedgeDepth back from the lip.
        Vector3 deep = lip.point - ln * minLedgeDepth;
        if (!Physics.Raycast(new Vector3(deep.x, topY + 0.4f, deep.z), Vector3.down, out RaycastHit back, 0.5f,
                ledgeLayers, QueryTriggerInteraction.Ignore)
            || Mathf.Abs(back.point.y - topY) > 0.06f)
        { reason = $"top is shallower than {minLedgeDepth:F2} m (a band or moulding)"; return false; }

        // Room for the hands above it.
        if (Physics.Raycast(new Vector3(edge.x, topY + 0.02f, edge.z), Vector3.up, minLedgeClearance,
                ledgeLayers, QueryTriggerInteraction.Ignore)
            || Physics.Raycast(new Vector3(deep.x, topY + 0.02f, deep.z), Vector3.up, minLedgeClearance,
                ledgeLayers, QueryTriggerInteraction.Ignore))
        { reason = "no room above the top for the hands"; return false; }

        return true;
    }

    // The wall's direction across a span instead of one facet, cast along the direction we already
    // trust. A fluted pillar has facets up to 70 degrees off radial: following one threw the player
    // 0.4 m sideways, and the next wall ray then ran along the shaft and missed it.
    // Same answer as the facet on a flat wall. Falls back to the facet at a corner, where a side ray misses.
    private Vector3 SmoothWallNormal(Vector3 point, Vector3 trusted, Vector3 facetNormal, Collider wall)
    {
        const float halfSpan = 0.2f, castFrom = 0.5f, castLength = 1.2f, maxTurn = 45f;
        Vector3 side = Vector3.Cross(Vector3.up, trusted);
        Vector3 origin = point + trusted * castFrom;
        if (!RaycastIgnoringSelf(origin + side * halfSpan, -trusted, castLength, out RaycastHit a) || a.collider != wall) return facetNormal;
        if (!RaycastIgnoringSelf(origin - side * halfSpan, -trusted, castLength, out RaycastHit b) || b.collider != wall) return facetNormal;

        Vector3 along = a.point - b.point; along.y = 0f;
        if (along.sqrMagnitude < 0.01f) return facetNormal;
        Vector3 smooth = Vector3.Cross(along.normalized, Vector3.up);
        if (Vector3.Dot(smooth, trusted) < 0f) smooth = -smooth;
        return Vector3.Angle(smooth, trusted) <= maxTurn ? smooth : facetNormal;
    }

    private readonly RaycastHit[] castBuffer = new RaycastHit[16];

    // Nearest hit that is not the player itself (casts from in front of a wall pass through it).
    private bool RaycastIgnoringSelf(Vector3 origin, Vector3 dir, float dist, out RaycastHit nearest)
    {
        nearest = default;
        int n = Physics.RaycastNonAlloc(origin, dir, castBuffer, dist, ledgeLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var h = castBuffer[i];
            if (h.collider == controller || h.collider.transform.IsChildOf(transform)) continue;
            if (h.distance < best) { best = h.distance; nearest = h; }
        }
        return best < float.MaxValue;
    }

    // A point on the ledge top just behind the lip.
    private static Vector3 TopPointBehind(RaycastHit lip, float topY)
    {
        Vector3 p = lip.point - lip.normal * 0.05f;
        return new Vector3(p.x, topY, p.z);
    }

    // The hanging capsule must not sit inside anything (e.g. under an overhang next to a wall).
    private bool HasRoomToHang(Vector3 hangPos)
    {
        float r = controller.radius * 0.9f;
        Vector3 bottom = hangPos + Vector3.up * (r + 0.05f);
        Vector3 top = hangPos + Vector3.up * (controller.height - r - 0.05f);
        foreach (var c in Physics.OverlapCapsule(bottom, top, r, ledgeLayers, QueryTriggerInteraction.Ignore))
            if (c != controller && !c.transform.IsChildOf(transform)) return false;
        return true;
    }

    /// <summary>
    /// Where the climb ends: on the ledge top, inset from the edge, with room for the capsule.
    /// Tries the normal inset first, then shallower ones for narrow tops (thin pillars).
    /// </summary>
    private bool TryComputeClimbTarget(out Vector3 target)
    {
        Vector3 n = wallNormal; n.y = 0f; n.Normalize();
        Vector3 face = hangPosition - n * controller.radius;
        float r = controller.radius;
        float[] insets = { r + 0.2f, r + 0.05f, r * 0.6f };

        foreach (float inset in insets)
        {
            Vector3 p = new Vector3(face.x - n.x * inset, surfacePoint.y, face.z - n.z * inset);
            if (!Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out RaycastHit top, 1.2f,
                    ledgeLayers, QueryTriggerInteraction.Ignore)) continue;
            if (Mathf.Abs(top.point.y - surfacePoint.y) > 0.35f) continue;

            Vector3 feet = new Vector3(p.x, top.point.y + 0.05f, p.z);
            Vector3 capBottom = feet + Vector3.up * (r + controller.skinWidth + 0.02f);
            Vector3 capTop = feet + Vector3.up * (controller.height - r);
            if (Physics.CheckCapsule(capBottom, capTop, r * 0.9f, ledgeLayers, QueryTriggerInteraction.Ignore))
                continue;

            target = feet;
            return true;
        }

        target = ComputeClimbTarget();
        return false;
    }

    /// <summary>
    /// Walks up a wall face in small steps until it ends, then drops onto the top just behind
    /// the edge. Finds the ledge belonging to this face (never a higher one stacked above) and
    /// works for MeshColliders - round, fluted, ornate - as well as boxes.
    /// </summary>
    private bool TryFindLedgeTop(Vector3 facePoint, Vector3 faceNormal, float maxUp, out float topY)
    {
        topY = 0f;
        Vector3 n = faceNormal; n.y = 0f;
        if (n.sqrMagnitude < 0.01f) return false;
        n.Normalize();

        const float step = 0.05f, back = 0.3f;
        for (float h = 0f; h <= maxUp; h += step)
        {
            Vector3 probe = facePoint + Vector3.up * h + n * back;
            if (Physics.Raycast(probe, -n, back + 0.1f, ledgeLayers, QueryTriggerInteraction.Ignore)) continue;

            // The face ended between h - step and h: drop onto the top just behind the edge.
            Vector3 down = facePoint + Vector3.up * (h + 0.05f) - n * 0.1f;
            if (Physics.Raycast(down, Vector3.down, out RaycastHit top, step + 0.15f,
                    ledgeLayers, QueryTriggerInteraction.Ignore))
            {
                topY = top.point.y;
                return true;
            }
            return false;
        }
        return false;
    }

    private Vector3 SnapToWall(RaycastHit hit)
    {
        Vector3 n = hit.normal; n.y = 0f;
        if (n.sqrMagnitude < 0.01f) return transform.position;
        return hit.point + n.normalized * controller.radius;
    }

    // Turn toward the wall over time: a MeshCollider pillar is flat facets, and snapping to each
    // facet's normal made the player twitch while shimmying.
    private void TurnToFace(Vector3 normal)
    {
        Vector3 fd = -normal; fd.y = 0f;
        if (fd.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation,
            Quaternion.LookRotation(fd), shimmyTurnSpeed * Time.fixedDeltaTime);
    }

    private Vector3 ComputeClimbTarget()
    {
        // Derive target XZ purely from hangPosition (always synced to the CC).
        // surfacePoint XZ can be stale after shimmy steps where the surface scan missed.
        // Geometry: hangPosition sits controller.radius away from the wall face.
        // The climb target is on top of the ledge, inset past the edge:
        //   wallFace   = hangPosition - wallNormal * radius
        //   target XZ  = wallFace - wallNormal * (radius + 0.2)
        //              = hangPosition - wallNormal * (2*radius + 0.2)
        float offset = controller.radius * 2f + 0.2f;
        return new Vector3(
            hangPosition.x - wallNormal.x * offset,
            surfacePoint.y + 0.05f,
            hangPosition.z - wallNormal.z * offset
        );
    }

    private void RefreshIK()
    {
        PlaceHand(-1f, out Vector3 l, out Quaternion lr);
        PlaceHand(1f, out Vector3 r, out Quaternion rr);
        LeftHandTarget = l; LeftHandRot = lr;
        RightHandTarget = r; RightHandRot = rr;
    }

    // Puts one hand on the real wall surface just below the ledge top, a hand-width to the side.
    // On a flat wall that is a straight line; on a round pillar each hand follows the curve and
    // turns with it. Narrower spread if the pillar is too thin for the full one.
    private void PlaceHand(float side, out Vector3 pos, out Quaternion rot)
    {
        Vector3 n = wallNormal; n.y = 0f; n.Normalize();
        float handY = surfacePoint.y + ikHandYOffset;
        foreach (float spread in new[] { 0.25f, 0.15f })
        {
            // Start just in front of the face (inside or behind the player's own capsule).
            Vector3 from = hangPosition - n * (controller.radius - 0.1f) + transform.right * (side * spread);
            from.y = surfacePoint.y - 0.08f;
            if (Physics.Raycast(from, -n, out RaycastHit h, 0.5f, ledgeLayers, QueryTriggerInteraction.Ignore)
                && h.collider != controller)
            {
                Vector3 hn = h.normal; hn.y = 0f;
                if (hn.sqrMagnitude < 0.01f) continue;
                hn.Normalize();
                pos = new Vector3(h.point.x + hn.x * handWallGap, handY, h.point.z + hn.z * handWallGap);
                rot = Quaternion.LookRotation(-hn, Vector3.up);
                return;
            }
        }
        // No surface found: on the wall plane.
        Vector3 face = hangPosition - n * (controller.radius - handWallGap);
        pos = new Vector3(face.x, handY, face.z) + transform.right * (side * 0.2f);
        rot = Quaternion.LookRotation(-n, Vector3.up);
    }

    /// <summary>
    /// Re-casts straight down from above the current hang position to refresh
    /// surfacePoint Y. Called before ComputeClimbTarget so the climb-target height
    /// matches the ledge the player is actually on (surfacePoint Y can drift after
    /// shimmy steps where the surface scan missed).
    /// XZ is no longer needed here — ComputeClimbTarget derives XZ from hangPosition.
    /// </summary>
    private void RefreshSurfacePointForClimb()
    {
        float surfY = hangPosition.y + HangDrop;
        Vector3 toWall = -wallNormal;
        toWall.y = 0f;
        toWall.Normalize();

        Vector3 scanOrigin = new Vector3(
            hangPosition.x + toWall.x * (controller.radius + 0.05f),
            surfY + 1.0f,
            hangPosition.z + toWall.z * (controller.radius + 0.05f)
        );

        if (Physics.Raycast(scanOrigin, Vector3.down, out RaycastHit freshSurf, 3.0f, ledgeLayers))
        {
            if (showDebugLogs && Mathf.Abs(surfacePoint.y - freshSurf.point.y) > 0.1f)
                Debug.Log($"[Climb] Refreshed surfacePoint Y: {surfacePoint.y:F2} → {freshSurf.point.y:F2}");
            surfacePoint = freshSurf.point;
        }
        else if (showDebugLogs)
        {
            Debug.LogWarning($"[Climb] RefreshSurfacePoint MISSED from {scanOrigin} — using stale surfPt.y={surfacePoint.y:F2}");
        }
    }

    private void ApplyFacing(Vector3 normal)
    {
        Vector3 fd = -normal; fd.y = 0f;
        if (fd.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(fd);
    }

    // Grab snap path. Going up to a lip that sticks out (an overhanging capital), move out first
    // and then up, so the body never passes through the overhang.
    private static Vector3 SnapPath(Vector3 from, Vector3 to, float t)
    {
        if (to.y <= from.y) return Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
        float tXZ = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.6f));
        float tY = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.3f) / 0.7f));
        Vector3 p = Vector3.Lerp(from, to, tXZ);
        p.y = Mathf.Lerp(from.y, to.y, tY);
        return p;
    }

    private void PlacePlayerAt(Vector3 target)
    {
        controller.enabled = false;
        transform.position = target;
        controller.enabled = true;
    }

    private void MovePlayerTo(Vector3 target)
        => controller.Move(target - transform.position);

    private bool IsClimbable(Collider col)
        => string.IsNullOrEmpty(climbableTag) || col.CompareTag(climbableTag);

    private void SetAnimatorHang(bool hanging)
    {
        animator.SetBool(HashIsLedgeHanging, hanging);
        if (!hanging)
        {
            animator.SetBool(HashIsShimmyLeft, false);
            animator.SetBool(HashIsShimmyRight, false);
        }
    }

    private void SetState(TraversalState newState)
    {
        if (showDebugLogs && State != newState)
            Debug.Log($"[Traversal] {State} → {newState}");
        State = newState;
    }

    // ─── Snapshot struct — shimmy revert on failed step ──────────────────────

    private struct ShimmySnapshot
    {
        public Vector3 Position;
        public Vector3 HangPos;
        public Vector3 SurfacePoint;
        public Vector3 WallNormal;
        public RaycastHit WallHit;
        public Quaternion Rotation;
    }

    private ShimmySnapshot TakeSnapshot() => new ShimmySnapshot
    {
        Position = transform.position,
        HangPos = hangPosition,
        SurfacePoint = surfacePoint,
        WallNormal = wallNormal,
        WallHit = wallHit,
        Rotation = transform.rotation
    };

    private void RestoreSnapshot(ShimmySnapshot snap)
    {
        hangPosition = snap.HangPos;
        surfacePoint = snap.SurfacePoint;
        wallNormal = snap.WallNormal;
        wallHit = snap.WallHit;
        transform.rotation = snap.Rotation;
    }

    // ─── Gizmos ───────────────────────────────────────────────────────────────

    private void OnDrawGizmosSelected()
    {
        if (controller == null || !IsActive) return;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(hangPosition, 0.12f);

        if (State == TraversalState.LedgeHang || State == TraversalState.Shimmy)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(ComputeClimbTarget(), 0.10f);
        }

        Gizmos.color = Color.blue;
        Gizmos.DrawLine(hangPosition, hangPosition + wallNormal * 0.8f);

        if (State == TraversalState.Hop || State == TraversalState.Drop || State == TraversalState.HangUp)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(arcTo, 0.12f);
            Gizmos.DrawLine(arcFrom, arcTo);
        }
    }
}