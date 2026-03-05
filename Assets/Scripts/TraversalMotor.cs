using UnityEngine;

/// <summary>
/// Self-contained ledge traversal state machine.
/// Attach to the same GameObject as PlayerController.
/// Call Initialize()bgfdbfgf from PlayerController.Awake(), then Tick() every FixedUpdate when IsActive.
/// </summary>
public class TraversalMotor : MonoBehaviour
{
    // =========================================================================
    // PUBLIC STATE
    // =========================================================================

    public enum TraversalState
    {
        None,
        LedgeHang,   // hanging idle — awaiting input
        Shimmy,      // moving laterally along the ledge edge
        CornerWrap,  // Bezier arc around a convex 90° corner
        Hop,         // arc laterally to an adjacent ledge  (A/D + Space)
        Drop,        // arc down to a lower ledge            (Left Ctrl)
        HangUp,      // arc up to a higher ledge             (W + Space)
        Climb        // pulling up onto platform top          (Space)
    }

    /// <summary>Current traversal state. Only one state can be active at a time.</summary>
    public TraversalState State { get; private set; } = TraversalState.None;

    /// <summary>True while any traversal state is active. PlayerController must gate movement/gravity on this.</summary>
    public bool IsActive => State != TraversalState.None;

    /// <summary>True during states that want hand IK at full weight.</summary>
    public bool WantsIK => State == TraversalState.LedgeHang
                        || State == TraversalState.Shimmy
                        || State == TraversalState.CornerWrap;

    // ─── IK outputs — read by PlayerController.OnAnimatorIK ──────────────────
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

    [Header("Corner Wrap")]
    [SerializeField] private float cornerWrapDuration = 0.38f;
    [SerializeField] private float cornerLookAhead = 0.5f;

    [Header("Hop — A/D + Space")]
    [SerializeField] private float hopMaxDistance = 3.5f;
    [SerializeField] private float hopArcHeight = 1.2f;
    [SerializeField] private float hopDuration = 0.6f;

    [Header("Drop — Left Ctrl")]
    [SerializeField] private float dropMaxDistance = 3.0f;
    [SerializeField] private float dropDuration = 0.55f;

    [Header("Hang Up — W + Space")]
    [SerializeField] private float hangUpMaxDistance = 3.0f;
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

    [SerializeField]
    private AnimationCurve climbCurveXZ = new AnimationCurve(
        new Keyframe(0f, 0f),
        new Keyframe(0.45f, 0f),
        new Keyframe(1f, 1f)
    );

    [Header("IK")]
    [SerializeField] private float ikHandYOffset = -0.26f;

    [Header("Debug")]
    [SerializeField] private bool showDebugLogs;

    // =========================================================================
    // PRIVATE — DEPENDENCIES + LEDGE DATA
    // =========================================================================

    private CharacterController controller;
    private Animator animator;

    // Current ledge
    private Vector3 hangPosition;   // capsule-origin position while hanging
    private Vector3 surfacePoint;   // world position of the ledge top surface
    private Vector3 wallNormal;
    private RaycastHit wallHit;

    // Snap-to-hang
    private Vector3 snapFrom;
    private float snapTimer;
    private const float SnapDuration = 0.12f;

    // Arc state — shared by Hop, Drop, and HangUp
    private Vector3 arcFrom, arcTo;
    private Vector3 arcNewNormal;
    private RaycastHit arcNewWallHit;
    private float arcSurfaceY;
    private float arcTimer, arcDuration, arcHeight;

    // Corner wrap
    private Vector3 cwFrom, cwTo, cwControl;
    private Quaternion cwFromRot, cwToRot;
    private Vector3 cwNewNormal;
    private RaycastHit cwNewWallHit;
    private float cwSurfaceY, cwTimer, cwSign;

    // Climb
    private Vector3 climbStartPos, climbTargetPos;
    private bool climbTriggerSent;

    // ─── Animator hashes ──────────────────────────────────────────────────────
    private static readonly int HashIsLedgeHanging = Animator.StringToHash("IsLedgeHanging");
    private static readonly int HashIsShimmyLeft = Animator.StringToHash("IsShimmyLeft");
    private static readonly int HashIsShimmyRight = Animator.StringToHash("IsShimmyRight");
    private static readonly int HashClimbLedge = Animator.StringToHash("ClimbLedge");
    private static readonly int HashHopLeft = Animator.StringToHash("HopLeft");
    private static readonly int HashHopRight = Animator.StringToHash("HopRight");
    private static readonly int HashDropLedge = Animator.StringToHash("DropLedge");
    private static readonly int HashHangUp = Animator.StringToHash("HangUp");

    // =========================================================================
    // INITIALIZE — call from PlayerController.Awake
    // =========================================================================

    /// <summary>Wires up required dependencies. Must be called before any Tick() or GrabLedge() calls.</summary>
    public void Initialize(CharacterController cc, Animator anim, LayerMask layers, string tag)
    {
        controller = cc;
        animator = anim;
        ledgeLayers = layers;
        climbableTag = tag;
    }

    // =========================================================================
    // ENTER — called by PlayerController when a ledge grab is detected
    // =========================================================================

    /// <summary>
    /// Transitions into LedgeHang. wallHitIn is the wall-face contact; surfaceHit is the top-surface contact.
    /// </summary>
    public void GrabLedge(RaycastHit wallHitIn, RaycastHit surfaceHit)
    {
        wallHit = wallHitIn;
        wallNormal = wallHitIn.normal;
        hangPosition = ComputeHangPos(wallHitIn.point, surfaceHit.point.y);
        surfacePoint = surfaceHit.point;

        ApplyFacing(wallNormal);

        snapFrom = transform.position;
        snapTimer = 0f;

        RefreshIK();
        SetAnimatorHang(true);
        SetState(TraversalState.LedgeHang);

        if (showDebugLogs) Debug.Log($"[Traversal] GrabLedge → hangPos={hangPosition}  surfaceY={surfacePoint.y:F2}");
    }

    /// <summary>Drops off the ledge without arcing — player falls freely.</summary>
    public void Release()
    {
        SetAnimatorHang(false);
        SetState(TraversalState.None);
        if (showDebugLogs) Debug.Log("[Traversal] Released.");
    }

    // =========================================================================
    // TICK — call every FixedUpdate when IsActive
    // =========================================================================

    /// <summary>
    /// Advances the state machine one physics step.
    /// jumpPressed and dropPressed are single-frame flags; PlayerController clears them after this call.
    /// </summary>
    public void Tick(Vector2 moveInput, bool jumpPressed, bool dropPressed)
    {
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
    // HANG
    // ─────────────────────────────────────────────────────────────────────────

    private void TickHang(Vector2 input, bool jumpPressed, bool dropPressed)
    {
        // Smooth snap toward hang position
        if (snapTimer < SnapDuration)
        {
            snapTimer += Time.fixedDeltaTime;
            float st = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(snapTimer / SnapDuration));
            MovePlayerTo(Vector3.Lerp(snapFrom, hangPosition, st));
            // Skip remaining snap as soon as lateral input arrives
            if (Mathf.Abs(input.x) > 0.2f) snapTimer = SnapDuration;
        }

        if (dropPressed) { TryDrop(); return; }

        if (jumpPressed)
        {
            // W + Space: jump up to a higher ledge on the same wall if one exists
            if (input.y > 0.4f && TryHangUp()) return;
            // Space (any other direction, or W+Space with no valid higher ledge): climb onto platform
            StartClimb();
            return;
        }

        // Lateral input → begin shimmy
        if (Mathf.Abs(input.x) > 0.2f)
        {
            SetState(TraversalState.Shimmy);
            TickShimmy(input, false, false);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // SHIMMY
    // ─────────────────────────────────────────────────────────────────────────

    private void TickShimmy(Vector2 input, bool jumpPressed, bool dropPressed)
    {
        // No lateral input → return to idle hang
        if (Mathf.Abs(input.x) < 0.1f)
        {
            SetState(TraversalState.LedgeHang);
            animator.SetBool(HashIsShimmyLeft, false);
            animator.SetBool(HashIsShimmyRight, false);
            return;
        }

        if (dropPressed) { TryDrop(); return; }

        if (jumpPressed)
        {
            // Strong lateral + jump → hop to adjacent ledge in shimmy direction
            if (Mathf.Abs(input.x) > 0.4f && TryHop(Mathf.Sign(input.x))) return;
            // Weak or hop failed → climb current ledge
            StartClimb();
            return;
        }

        float sign = Mathf.Sign(input.x);
        var snap = TakeSnapshot();

        controller.Move(transform.right * sign * shimmySpeed * Time.fixedDeltaTime);

        if (TryRefreshContact())
        {
            animator.SetBool(HashIsShimmyLeft, sign < 0);
            animator.SetBool(HashIsShimmyRight, sign > 0);
        }
        else if (TryStartCornerWrap(sign, snap))
        {
            // Arc started — restore snapshot; TickCornerWrap drives position from here
            MovePlayerTo(snap.Position);
            RestoreSnapshot(snap);
            animator.SetBool(HashIsShimmyLeft, sign < 0);
            animator.SetBool(HashIsShimmyRight, sign > 0);
        }
        else
        {
            // End of ledge — revert everything
            MovePlayerTo(snap.Position);
            RestoreSnapshot(snap);
            animator.SetBool(HashIsShimmyLeft, false);
            animator.SetBool(HashIsShimmyRight, false);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // CORNER WRAP
    // ─────────────────────────────────────────────────────────────────────────

    private void TickCornerWrap()
    {
        cwTimer += Time.fixedDeltaTime;
        float t = Mathf.Clamp01(cwTimer / cornerWrapDuration);
        float s = Mathf.SmoothStep(0f, 1f, t);

        MovePlayerTo(QuadBezier(cwFrom, cwControl, cwTo, s));
        transform.rotation = Quaternion.Slerp(cwFromRot, cwToRot, s);

        if (t >= 1f)
        {
            wallNormal = cwNewNormal;
            wallHit = cwNewWallHit;
            hangPosition = cwTo;
            surfacePoint = new Vector3(cwTo.x, cwSurfaceY, cwTo.z);
            RefreshIK();
            snapTimer = SnapDuration; // already at target — skip snap
            animator.SetBool(HashIsShimmyLeft, false);
            animator.SetBool(HashIsShimmyRight, false);
            SetState(TraversalState.LedgeHang);
            if (showDebugLogs) Debug.Log("[Traversal] CornerWrap complete.");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ARC  (Hop / Drop / HangUp — differ only in arcHeight and the trigger fired)
    // ─────────────────────────────────────────────────────────────────────────

    private void TickArc()
    {
        arcTimer += Time.fixedDeltaTime;
        float t = Mathf.Clamp01(arcTimer / arcDuration);
        float s = Mathf.SmoothStep(0f, 1f, t);

        Vector3 pos = Vector3.Lerp(arcFrom, arcTo, s);
        pos.y += arcHeight * 4f * t * (1f - t);     // parabolic arc component
        MovePlayerTo(pos);

        if (t >= 1f)
        {
            wallNormal = arcNewNormal;
            wallHit = arcNewWallHit;
            hangPosition = arcTo;
            surfacePoint = new Vector3(arcTo.x, arcSurfaceY, arcTo.z);
            ApplyFacing(wallNormal);
            RefreshIK();
            snapTimer = SnapDuration;
            SetAnimatorHang(true);
            SetState(TraversalState.LedgeHang);
            if (showDebugLogs) Debug.Log("[Traversal] Arc complete → LedgeHang.");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // CLIMB
    // ─────────────────────────────────────────────────────────────────────────

    private void StartClimb()
    {
        MovePlayerTo(hangPosition);         // snap to exact hang first so curve math is clean
        climbStartPos = hangPosition;
        climbTargetPos = ComputeClimbTarget();
        climbTriggerSent = false;
        SetAnimatorHang(false);
        SetState(TraversalState.Climb);
        if (showDebugLogs) Debug.Log($"[Traversal] Climb {climbStartPos} → {climbTargetPos}");
    }

    private void TickClimb()
    {
        if (!climbTriggerSent)
        {
            animator.SetTrigger(HashClimbLedge);
            climbTriggerSent = true;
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

        controller.Move(new Vector3(xz.x, targetY, xz.z) - transform.position);

        if (norm >= 1f)
        {
            SetState(TraversalState.None);
            if (showDebugLogs) Debug.Log("[Traversal] Climb complete.");
        }
    }

    // =========================================================================
    // HOP  — arc to adjacent ledge  (A/D + Space)
    // =========================================================================

    private bool TryHop(float sign)
    {
        // Cast from hand height — hands are at ledge surface level while hanging
        float handY = transform.position.y + controller.center.y + controller.height * 0.45f;
        Vector3 origin = new Vector3(transform.position.x, handY, transform.position.z);
        Vector3 dir = transform.right * sign;

        if (!Physics.SphereCast(origin, controller.radius * 0.4f, dir,
                out RaycastHit wallResult, hopMaxDistance, ledgeLayers, QueryTriggerInteraction.Ignore)
            || !IsClimbable(wallResult.collider))
        { if (showDebugLogs) Debug.Log("[Hop] No climbable wall hit."); return false; }

        // Surface scan: start generously above and cast far down to always find the ledge top
        float currentSurfY = transform.position.y + controller.center.y + controller.height * 0.5f;
        float scanTopY = Mathf.Max(currentSurfY, wallResult.point.y) + 3f;
        Vector3 scanOrigin = new Vector3(
            wallResult.point.x + wallResult.normal.x * (controller.radius + 0.05f),
            scanTopY,
            wallResult.point.z + wallResult.normal.z * (controller.radius + 0.05f)
        );

        if (!Physics.Raycast(scanOrigin, Vector3.down, out RaycastHit surfHit, 10f, ledgeLayers))
        { if (showDebugLogs) Debug.Log("[Hop] Surface scan missed."); return false; }

        if (Mathf.Abs(surfHit.point.y - currentSurfY) > 4f)
        { if (showDebugLogs) Debug.Log("[Hop] Target surface out of vertical range."); return false; }

        float targetHangY = surfHit.point.y - controller.center.y - controller.height * 0.5f;
        Vector3 targetPos = new Vector3(
            wallResult.point.x + wallResult.normal.x * controller.radius,
            targetHangY,
            wallResult.point.z + wallResult.normal.z * controller.radius
        );

        StartArc(TraversalState.Hop, targetPos, wallResult, surfHit.point.y, hopDuration, hopArcHeight);
        animator.SetTrigger(sign > 0 ? HashHopRight : HashHopLeft);
        if (showDebugLogs) Debug.Log($"[Hop] {(sign > 0 ? "Right" : "Left")} → {targetPos}");
        return true;
    }

    // =========================================================================
    // DROP  — arc down to lower ledge  (Left Ctrl)
    // =========================================================================

    private void TryDrop()
    {
        // Start below the current hang position so the cast skips the ledge we are
        // already holding and finds the next one down. Using transform.position.y + 0.1f
        // (capsule centre) caused the sphere to graze the current ledge edge and land
        // on whatever was further below it rather than the immediately lower ledge.
        Vector3 castOrigin = new Vector3(
            hangPosition.x - wallNormal.x * (controller.radius * 0.5f),
            hangPosition.y - 0.35f,
            hangPosition.z - wallNormal.z * (controller.radius * 0.5f)
        );

        if (!Physics.SphereCast(castOrigin, controller.radius * 0.4f, Vector3.down,
                out RaycastHit lowerHit, dropMaxDistance, ledgeLayers, QueryTriggerInteraction.Ignore)
            || !IsClimbable(lowerHit.collider))
        {
            Release();
            if (showDebugLogs) Debug.Log("[Drop] No lower ledge — releasing.");
            return;
        }

        float targetHangY = lowerHit.point.y - controller.center.y - controller.height * 0.5f;
        Vector3 targetPos = new Vector3(hangPosition.x, targetHangY, hangPosition.z);

        StartArc(TraversalState.Drop, targetPos, wallHit, lowerHit.point.y, dropDuration, 0f);
        animator.SetTrigger(HashDropLedge);
        if (showDebugLogs) Debug.Log($"[Drop] → {targetPos}  (surfY={lowerHit.point.y:F2})");
    }

    // =========================================================================
    // HANG UP  — arc to higher ledge on same wall  (W + Space)
    // =========================================================================

    private bool TryHangUp()
    {
        float headY = transform.position.y + controller.center.y + controller.height * 0.5f;
        Vector3 origin = new Vector3(transform.position.x, headY + 0.05f, transform.position.z);

        if (!Physics.SphereCast(origin, controller.radius * 0.4f, Vector3.up,
                out RaycastHit ceilHit, hangUpMaxDistance, ledgeLayers, QueryTriggerInteraction.Ignore)
            || !IsClimbable(ceilHit.collider))
        { if (showDebugLogs) Debug.Log("[HangUp] No geometry above."); return false; }

        // Allow any climbable geometry above — the previous same-collider restriction
        // rejected valid higher ledges (separate collider) and fell back to StartClimb(),
        // which then clipped through the platform above. Instead, verify there is enough
        // vertical gain to rule out false hits on the underside of the current ledge.
        float verticalGain = ceilHit.point.y - (transform.position.y + controller.center.y + controller.height * 0.5f);
        if (verticalGain < controller.height * 0.5f)
        { if (showDebugLogs) Debug.Log("[HangUp] Hit geometry is not high enough above — ignoring."); return false; }

        // Top-surface scan: start 2 m above the underside hit to handle thick platforms
        Vector3 topScan = new Vector3(transform.position.x, ceilHit.point.y + 2f, transform.position.z);
        if (!Physics.Raycast(topScan, Vector3.down, out RaycastHit topHit, 3f, ledgeLayers))
        { if (showDebugLogs) Debug.Log("[HangUp] Top surface scan missed."); return false; }

        float targetHangY = topHit.point.y - controller.center.y - controller.height * 0.5f;
        Vector3 targetPos = new Vector3(transform.position.x, targetHangY, transform.position.z);

        StartArc(TraversalState.HangUp, targetPos, wallHit, topHit.point.y, hangUpDuration, 0f);
        animator.SetTrigger(HashHangUp);
        if (showDebugLogs) Debug.Log($"[HangUp] → {targetPos}  (surfY={topHit.point.y:F2})");
        return true;
    }

    // =========================================================================
    // CORNER WRAP DETECTION
    // =========================================================================

    private bool TryStartCornerWrap(float sign, ShimmySnapshot snap)
    {
        float surfY = snap.Position.y + controller.center.y + controller.height * 0.5f;

        // Probe origin: one cornerLookAhead step in the shimmy direction, at surface level
        Vector3 probeOrigin = new Vector3(
            snap.Position.x + transform.right.x * sign * cornerLookAhead,
            surfY - 0.1f,
            snap.Position.z + transform.right.z * sign * cornerLookAhead
        );

        RaycastHit newWH = default;
        bool found = false;

        // Sweep from 15° to 165° around the shimmy direction to locate the new wall face
        for (float angle = 15f; angle <= 165f; angle += 10f)
        {
            Vector3 probe = Quaternion.AngleAxis(sign * angle, Vector3.up) * (-snap.WallNormal);
            probe.y = 0f;
            probe.Normalize();

            if (!Physics.Raycast(probeOrigin, probe, out RaycastHit hit,
                    controller.radius + 0.7f, ledgeLayers, QueryTriggerInteraction.Ignore)) continue;

            if (!IsClimbable(hit.collider)) continue;
            if (Vector3.Dot(hit.normal, snap.WallNormal) > 0.85f) continue; // same face — skip

            newWH = hit;
            found = true;
            break;
        }

        if (!found) return false;

        // Tight surface scan on new wall — same 0.4 m window as TryRefreshContact
        Vector3 surfScanOrigin = new Vector3(
            newWH.point.x + newWH.normal.x * 0.1f,
            surfY + 0.2f,
            newWH.point.z + newWH.normal.z * 0.1f
        );
        if (!Physics.Raycast(surfScanOrigin, Vector3.down, out RaycastHit surfHit, 0.6f, ledgeLayers))
            return false;

        float newHangY = surfHit.point.y - controller.center.y - controller.height * 0.5f;
        Vector3 newLedge = new Vector3(
            newWH.point.x + newWH.normal.x * controller.radius,
            newHangY,
            newWH.point.z + newWH.normal.z * controller.radius
        );

        // Bezier control point: the corner vertex, pulled outward from both wall faces
        Vector3 cornerVtx = ComputeCornerVertex2D(snap.WallNormal, snap.WallHit.point,
                                                   newWH.normal, newWH.point, surfHit.point.y);
        Vector3 outDir = (snap.WallNormal + newWH.normal).normalized;
        Vector3 control = cornerVtx + outDir * (controller.radius * 0.6f);
        control.y = Mathf.Lerp(snap.HangPos.y, newLedge.y, 0.5f);

        cwFrom = snap.HangPos;
        cwTo = newLedge;
        cwControl = control;
        cwFromRot = Quaternion.LookRotation(-snap.WallNormal);
        cwToRot = Quaternion.LookRotation(-newWH.normal);
        cwNewNormal = newWH.normal;
        cwNewWallHit = newWH;
        cwSurfaceY = surfHit.point.y;
        cwTimer = 0f;
        cwSign = sign;
        SetState(TraversalState.CornerWrap);

        if (showDebugLogs) Debug.Log($"[CornerWrap] Started: {snap.HangPos} → {newLedge}");
        return true;
    }

    // =========================================================================
    // CONTACT REFRESH  — verifies ledge is still valid after a shimmy step
    // =========================================================================

    private bool TryRefreshContact()
    {
        float surfY = transform.position.y + controller.center.y + controller.height * 0.5f;
        Vector3 origin = new Vector3(transform.position.x, surfY - 0.1f, transform.position.z);
        Vector3 toWall = -wallNormal; toWall.y = 0f; toWall.Normalize();

        // Using -wallNormal (not transform.forward) so the cast stays perpendicular
        // to the wall face even as the player drifts laterally along it
        if (!Physics.Raycast(origin, toWall, out RaycastHit newWH,
                controller.radius + 0.25f, ledgeLayers, QueryTriggerInteraction.Ignore)
            || !IsClimbable(newWH.collider))
            return false;

        // Tight surface scan: 0.4 m window just above current surface level.
        // The narrow window prevents a higher ledge from being mistaken for this one,
        // which was causing shimmy to fail on sandwiched ledge geometry.
        Vector3 surfOrigin = new Vector3(
            transform.position.x + toWall.x * (controller.radius + 0.05f),
            surfY + 0.2f,
            transform.position.z + toWall.z * (controller.radius + 0.05f)
        );
        if (!Physics.Raycast(surfOrigin, Vector3.down, out RaycastHit surfHit, 0.4f, ledgeLayers))
            return false;

        // Commit
        wallNormal = newWH.normal;
        wallHit = newWH;
        hangPosition = new Vector3(
            transform.position.x,
            surfHit.point.y - controller.center.y - controller.height * 0.5f,
            transform.position.z
        );
        surfacePoint = surfHit.point;

        // Y-correct the player to sit flush with the refreshed ledge height
        transform.position = hangPosition;
        ApplyFacing(wallNormal);
        RefreshIK();
        return true;
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private void StartArc(TraversalState arcState, Vector3 to, RaycastHit newWallHit,
                           float newSurfaceY, float duration, float height)
    {
        arcFrom = hangPosition;
        arcTo = to;
        arcNewNormal = newWallHit.normal;
        arcNewWallHit = newWallHit;
        arcSurfaceY = newSurfaceY;
        arcTimer = 0f;
        arcDuration = duration;
        arcHeight = height;

        SetAnimatorHang(false);
        SetState(arcState);
    }

    private Vector3 ComputeHangPos(Vector3 wallPoint, float surfaceY)
    {
        return new Vector3(
            wallPoint.x + wallNormal.x * controller.radius,
            surfaceY - controller.center.y - controller.height * 0.5f,
            wallPoint.z + wallNormal.z * controller.radius
        );
    }

    private Vector3 ComputeClimbTarget()
    {
        float inset = controller.radius + 0.15f;
        return new Vector3(
            surfacePoint.x - wallNormal.x * inset,
            surfacePoint.y + 0.05f,
            surfacePoint.z - wallNormal.z * inset
        );
    }

    private void RefreshIK()
    {
        Vector3 edge = hangPosition;
        edge.y = surfacePoint.y + ikHandYOffset;
        LeftHandTarget = edge + transform.right * -0.25f;
        RightHandTarget = edge + transform.right * 0.25f;
        LeftHandRot = Quaternion.LookRotation(-wallNormal, Vector3.up);
        RightHandRot = Quaternion.LookRotation(-wallNormal, Vector3.up);
    }

    private void ApplyFacing(Vector3 normal)
    {
        Vector3 fd = -normal; fd.y = 0f;
        if (fd.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(fd);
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

    // ─── Snapshot struct — for shimmy revert on miss ──────────────────────────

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

    // ─── Math ─────────────────────────────────────────────────────────────────

    private static Vector3 QuadBezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    /// <summary>Finds the XZ intersection of two vertical wall planes (the wall corner vertex).</summary>
    private static Vector3 ComputeCornerVertex2D(
        Vector3 nA, Vector3 pA, Vector3 nB, Vector3 pB, float y)
    {
        float det = nA.x * nB.z - nA.z * nB.x;
        if (Mathf.Abs(det) < 0.001f) return Vector3.Lerp(pA, pB, 0.5f); // nearly parallel — fallback
        float da = nA.x * pA.x + nA.z * pA.z;
        float db = nB.x * pB.x + nB.z * pB.z;
        return new Vector3((da * nB.z - db * nA.z) / det, y, (nA.x * db - nB.x * da) / det);
    }

    // ─── Gizmos ───────────────────────────────────────────────────────────────

    private void OnDrawGizmosSelected()
    {
        if (controller == null || !IsActive) return;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(hangPosition, 0.12f);

        if (State != TraversalState.Climb)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(ComputeClimbTarget(), 0.10f);
        }

        Gizmos.color = Color.blue;
        Gizmos.DrawLine(hangPosition, hangPosition + wallNormal * 0.8f);

        if (State == TraversalState.CornerWrap)
        {
            Gizmos.color = Color.yellow;
            for (int i = 0; i < 12; i++)
            {
                float t0 = i / 12f, t1 = (i + 1) / 12f;
                Gizmos.DrawLine(QuadBezier(cwFrom, cwControl, cwTo, t0),
                                QuadBezier(cwFrom, cwControl, cwTo, t1));
            }
            Gizmos.DrawWireSphere(cwControl, 0.08f);
        }

        if (State == TraversalState.Hop || State == TraversalState.Drop || State == TraversalState.HangUp)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(arcTo, 0.12f);
            Gizmos.DrawLine(arcFrom, arcTo);
        }
    }
}