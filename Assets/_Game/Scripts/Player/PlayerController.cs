using UnityEngine;
using UnityEngine.InputSystem;
using PurrNet;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(Animator))]
public class PlayerController : NetworkBehaviour
{
    [Header("Movement")]
    [SerializeField] private float walkSpeed = 2f;
    [SerializeField] private float runSpeed = 5f;
    [SerializeField] private float rotationSpeed = 10f;
    [SerializeField] private bool useCameraRelativeMovement = true;

    [Header("Jump")]
    [SerializeField] private float jumpHeight = 1.5f;
    [SerializeField] private float gravity = -15f;
    [SerializeField] private float coyoteTime = 0.1f;

    [Header("Wall Jump")]
    [SerializeField] private bool enableWallJump = true;
    [SerializeField] private float wallJumpHeight = 2.0f;
    [SerializeField] private float wallSlideSpeed = -1.2f;
    [SerializeField] private float wallCheckDistance = 0.7f;
    [SerializeField] private LayerMask wallJumpLayers = ~0;
    [SerializeField] private string wallJumpTag = "Climbable";
    [SerializeField] private bool requireWallAlternation = true;

    [Header("Ledge Detection")]
    [SerializeField] private bool enableLedgeClimb = true;
    [SerializeField] private float ledgeDetectionHeight = 0.5f;
    [SerializeField] private float ledgeGrabDistance = 0.6f;
    // Shimmy speed, hop, drop, hang-up, corner wrap, and climb curve settings
    // are on the TraversalMotor component.

    [Header("Ground Check")]
    [SerializeField] private float groundCheckDistance = 0.3f;
    [SerializeField] private LayerMask groundMask = ~0;

    [Header("Debug")]
    [SerializeField] private bool showDebugLogs = false;

    [Header("Network Input")]
    [SerializeField] private SyncInput<Vector2> moveInput = new SyncInput<Vector2>();
    [SerializeField] private SyncInput<bool> runInput = new SyncInput<bool>();
    [SerializeField] private SyncInput<bool> jumpInput = new SyncInput<bool>();
    [SerializeField] private SyncInput<Vector3> cameraForward = new SyncInput<Vector3>(Vector3.forward);
    [SerializeField] private SyncInput<Vector3> cameraRight = new SyncInput<Vector3>(Vector3.right);

    [Header("Network")]
    [SerializeField] private bool useNetworkAnimator = true;

    // ─── Components ───────────────────────────────────────────────────────────
    private CharacterController controller;
    private Animator animator;
    private Transform cameraTransform;
    private TraversalMotor traversalMotor;

    // ─── Core physics ─────────────────────────────────────────────────────────
    private Vector3 velocity;
    private bool isGrounded;
    private float lastGroundedTime;
    private bool isMushroomBouncing;

    // ─── Input flags ──────────────────────────────────────────────────────────
    // Captured in Update() so FixedUpdate() never misses a single-frame press.
    private bool jumpFlag;
    private bool isJumping;
    private bool dropFlag;

    // Holds IsJumping = true long enough for the Animator to reliably pick it up
    // and begin the Jump Start crossfade, but clears before Jump Start exits
    // to Jump Falling (preventing an AnyState re-entry loop).
    private float jumpAnimHoldTimer;
    private const float JumpAnimHoldDuration = 0.15f;

    // ─── Wall ─────────────────────────────────────────────────────────────────
    private bool isWallSliding;
    private Vector3 wallNormal;
    private RaycastHit wallHit;
    private Transform lastWallTransform;
    private Vector3 lastWallNormal;
    private Transform currentWallTransform;

    // ─── IK fade (IK targets come from TraversalMotor) ────────────────────────
    private float ikWeight;

    // ─── Animator hashes ──────────────────────────────────────────────────────
    private static readonly int HashSpeed = Animator.StringToHash("Speed");
    private static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");
    private static readonly int HashIsRunning = Animator.StringToHash("IsRunning");
    private static readonly int HashIsJumping = Animator.StringToHash("IsJumping");
    private static readonly int HashVelocityY = Animator.StringToHash("VelocityY");
    private static readonly int HashIsWallSliding = Animator.StringToHash("IsWallSliding");
    private static readonly int HashJumpStart = Animator.StringToHash("Jump Start");

    // =========================================================================
    // LIFECYCLE
    // =========================================================================

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();
        traversalMotor = GetComponent<TraversalMotor>();
        traversalMotor.Initialize(controller, animator, wallJumpLayers, wallJumpTag);

        jumpInput.onChanged += OnJumpServer;
        jumpInput.onSentData += OnJumpSent;

        if (Camera.main != null) cameraTransform = Camera.main.transform;
    }

    protected override void OnSpawned(bool asServer)
    {
        base.OnSpawned(asServer);
        var pi = GetComponent<UnityEngine.InputSystem.PlayerInput>();
        if (pi != null) pi.enabled = isOwner;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        jumpInput.onChanged -= OnJumpServer;
        jumpInput.onSentData -= OnJumpSent;
    }

    private void Update()
    {
        if (!isOwner) return;

        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;

        if (cameraTransform != null)
        {
            Vector3 f = cameraTransform.forward; f.y = 0; f.Normalize();
            Vector3 r = cameraTransform.right; r.y = 0; r.Normalize();
            cameraForward.value = f;
            cameraRight.value = r;
        }

        Vector2 inp = Vector2.zero;
        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed) inp.y += 1;
            if (Keyboard.current.sKey.isPressed) inp.y -= 1;
            if (Keyboard.current.aKey.isPressed) inp.x -= 1;
            if (Keyboard.current.dKey.isPressed) inp.x += 1;
        }
        moveInput.value = inp;
        runInput.value = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;

        if (Keyboard.current != null && Keyboard.current.leftCtrlKey.wasPressedThisFrame) dropFlag = true;
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && !jumpFlag)
        {
            jumpFlag = true;
            jumpInput.value = true;
        }
    }

    private void FixedUpdate()
    {
        if (!isOwner && !isServer) return;

        // ── Traversal motor owns all movement when active ──────────────────────
        // Always tick the release cooldown — it runs even when traversal is inactive.
        // If we only tick it inside Tick() (which requires IsActive), after Release()
        // sets State=None the timer freezes at > 0 and CheckLedge is blocked forever.
        traversalMotor.TickCooldowns();

        if (traversalMotor.IsActive)
        {
            // Prevent wall-slide state bleeding into traversal frames
            if (isWallSliding) isWallSliding = false;

            traversalMotor.Tick(moveInput.value, jumpFlag, dropFlag);
            jumpFlag = false;
            dropFlag = false;
            velocity = Vector3.zero;
            return;
        }

        CheckGround();
        CheckWall();
        CheckLedge();
        CheckEdgeWalkOff();

        if (jumpFlag) { HandleJump(); jumpFlag = false; }
        dropFlag = false;

        HandleMovement();
        ApplyGravity();
    }

    // =========================================================================
    // JUMP DISPATCH
    // =========================================================================

    private void HandleJump()
    {
        if (traversalMotor.IsActive) return;

        if (enableWallJump && isWallSliding) { PerformWallJump(); return; }

        bool canJump = isGrounded || (Time.time - lastGroundedTime <= coyoteTime);
        if (canJump && !isJumping)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            isJumping = true;
            jumpAnimHoldTimer = JumpAnimHoldDuration;
            animator.CrossFade(HashJumpStart, 0.05f, 0);
        }
    }

    private void LateUpdate() { UpdateAnimator(); }
    private void OnJumpServer(bool v) { }
    // Do NOT clear jumpFlag here. onSentData fires synchronously inside Update()
    // the moment jumpInput.value is assigned — before FixedUpdate ever runs.
    // Clearing here meant FixedUpdate always received jumpFlag=false, so every
    // traversal jump (hop/hangup/climb) silently never fired.
    // FixedUpdate clears jumpFlag itself after passing it to the traversal motor.
    private void OnJumpSent() { }
    public void OnMove(InputAction.CallbackContext ctx) { if (isOwner) moveInput.value = ctx.ReadValue<Vector2>(); }
    public void OnRun(InputAction.CallbackContext ctx) { if (isOwner) runInput.value = ctx.performed; }

    // =========================================================================
    // GROUND CHECK
    // =========================================================================

    private void CheckGround()
    {
        bool cg = controller.isGrounded;
        bool rg = Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down,
                      groundCheckDistance + 0.1f, groundMask);
        bool sg = Physics.SphereCast(transform.position + Vector3.up * (controller.radius * 0.5f),
                      controller.radius * 0.9f, Vector3.down, out _, groundCheckDistance, groundMask);

        bool wasGrounded = isGrounded;
        isGrounded = cg || rg || sg;

        if (isGrounded)
        {
            lastGroundedTime = Time.time;
            if (velocity.y < 0) velocity.y = -2f;
            if (isJumping && !wasGrounded) isJumping = false;
            if (isWallSliding) isWallSliding = false;
            if (lastWallTransform != null) { lastWallTransform = null; lastWallNormal = Vector3.zero; }

            // Player landed — allow re-grabbing the ledge they last released from.
            traversalMotor.ClearReleaseMemory();
        }
    }

    // =========================================================================
    // WALL SLIDE
    // =========================================================================

    private void CheckWall()
    {
        if (!enableWallJump || isGrounded || traversalMotor.IsActive)
        { isWallSliding = false; return; }

        if (velocity.y > 0.5f) { isWallSliding = false; return; }

        Vector3 origin = transform.position + Vector3.up * (controller.height * 0.5f);
        bool hit = Physics.SphereCast(origin, controller.radius * 0.8f, transform.forward,
                       out wallHit, wallCheckDistance, wallJumpLayers, QueryTriggerInteraction.Ignore);

        if (hit && !string.IsNullOrEmpty(wallJumpTag) && !wallHit.collider.CompareTag(wallJumpTag)) hit = false;

        if (hit && requireWallAlternation && lastWallTransform != null &&
            wallHit.collider.transform == lastWallTransform &&
            Vector3.Dot(wallHit.normal, lastWallNormal) > 0.9f)
            hit = false;

        bool wasSl = isWallSliding;
        isWallSliding = hit;

        if (isWallSliding && !wasSl)
        {
            wallNormal = wallHit.normal;
            currentWallTransform = wallHit.collider.transform;
            Vector3 fd = -wallNormal; fd.y = 0;
            if (fd.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(fd);
            controller.Move(wallNormal * (controller.radius * 0.1f));
        }
    }

    private void PerformWallJump()
    {
        velocity.y = Mathf.Sqrt(wallJumpHeight * -2f * gravity);
        lastWallTransform = currentWallTransform;
        lastWallNormal = wallNormal;
        isWallSliding = false;
        isJumping = true;
        jumpAnimHoldTimer = JumpAnimHoldDuration;
        animator.CrossFade(HashJumpStart, 0.05f, 0);
    }

    // =========================================================================
    // LEDGE DETECTION
    // =========================================================================

    private void CheckLedge()
    {
        // IsInReleaseCooldown: player just did a free drop — don't re-grab the same ledge.
        // Only block the grab here, NOT in CheckWall, so wall-slide still works normally.
        if (!enableLedgeClimb || !isWallSliding || traversalMotor.IsActive || traversalMotor.IsInReleaseCooldown) return;

        Vector3 topCheckOrigin = transform.position + Vector3.up * (controller.height + ledgeDetectionHeight);

        bool wallContinuesAbove = Physics.Raycast(topCheckOrigin, transform.forward,
                                      wallCheckDistance * 0.55f, wallJumpLayers, QueryTriggerInteraction.Ignore);
        if (wallContinuesAbove) return;

        Vector3 ledgeCheckOrigin = topCheckOrigin + transform.forward * ledgeGrabDistance;
        float castDown = controller.height + ledgeDetectionHeight + 0.5f;

        if (Physics.Raycast(ledgeCheckOrigin, Vector3.down, out RaycastHit ledgeHit, castDown, wallJumpLayers))
        {
            isWallSliding = false;
            isGrounded = false;
            traversalMotor.GrabLedge(wallHit, ledgeHit);
        }
    }

    private void CheckEdgeWalkOff()
    {
        if (!enableLedgeClimb || !isGrounded || traversalMotor.IsActive || isWallSliding) return;
        if (runInput.value) return;
        if (moveInput.value.sqrMagnitude < 0.1f) return;

        float edgeDist = controller.radius + 0.25f;
        Vector3 ahead = transform.position + transform.forward * edgeDist + Vector3.up * 0.1f;
        if (Physics.Raycast(ahead, Vector3.down, 0.35f, groundMask)) return;

        Vector3 footOrigin = transform.position + Vector3.up * 0.08f;
        Vector3 footDir = (transform.forward + Vector3.down * 0.2f).normalized;

        if (!Physics.Raycast(footOrigin, footDir, out RaycastHit edgeWall,
                edgeDist + 0.3f, wallJumpLayers, QueryTriggerInteraction.Ignore)) return;
        if (!string.IsNullOrEmpty(wallJumpTag) && !edgeWall.collider.CompareTag(wallJumpTag)) return;

        if (!Physics.Raycast(transform.position + Vector3.up * 0.15f, Vector3.down,
                out RaycastHit topSurf, 0.3f, groundMask)) return;

        wallHit = edgeWall;
        wallNormal = edgeWall.normal;
        isWallSliding = false;
        isGrounded = false;
        traversalMotor.GrabLedge(edgeWall, topSurf);
    }

    // =========================================================================
    // ANIMATOR IK
    // =========================================================================

    private void OnAnimatorMove()
    {
        if (!isOwner && !isServer) return;
        if (traversalMotor.IsActive) return;
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (!isOwner && !isServer) return;

        float target = traversalMotor.WantsIK ? 1f : 0f;
        ikWeight = Mathf.MoveTowards(ikWeight, target, Time.deltaTime * 8f);
        if (ikWeight <= 0f) return;

        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, ikWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, ikWeight);
        animator.SetIKPosition(AvatarIKGoal.LeftHand, traversalMotor.LeftHandTarget);
        animator.SetIKRotation(AvatarIKGoal.LeftHand, traversalMotor.LeftHandRot);

        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, ikWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, ikWeight);
        animator.SetIKPosition(AvatarIKGoal.RightHand, traversalMotor.RightHandTarget);
        animator.SetIKRotation(AvatarIKGoal.RightHand, traversalMotor.RightHandRot);
    }

    // =========================================================================
    // MOVEMENT
    // =========================================================================

    private void HandleMovement()
    {
        Vector2 input = moveInput.value;
        if (input.sqrMagnitude < 0.01f) return;

        Vector3 dir;
        if (useCameraRelativeMovement)
        {
            Vector3 fwd, rgt;
            if (isOwner && cameraTransform != null)
            {
                fwd = cameraTransform.forward; fwd.y = 0; fwd.Normalize();
                rgt = cameraTransform.right; rgt.y = 0; rgt.Normalize();
            }
            else
            {
                fwd = cameraForward.value; fwd.y = 0;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                rgt = cameraRight.value; rgt.y = 0;
                if (rgt.sqrMagnitude < 0.01f) rgt = Vector3.right; rgt.Normalize();
            }
            dir = fwd * input.y + rgt * input.x;
        }
        else
        {
            dir = new Vector3(input.x, 0f, input.y);
        }

        if (dir.sqrMagnitude > 1f) dir.Normalize();

        float speed = runInput.value ? runSpeed : walkSpeed;
        if (isWallSliding) { speed *= 0.25f; dir = Vector3.ProjectOnPlane(dir, wallNormal); }

        controller.Move(dir * speed * Time.fixedDeltaTime);

        if (dir != Vector3.zero && !isWallSliding)
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(dir), rotationSpeed * Time.fixedDeltaTime);
    }

    private void ApplyGravity()
    {
        if (traversalMotor.IsActive || isMushroomBouncing) { velocity = Vector3.zero; return; }

        if (!isGrounded)
        {
            if (isWallSliding)
            {
                velocity.y = wallSlideSpeed;
                if (wallHit.collider != null)
                {
                    Vector3 tgt = wallHit.point + wallNormal * controller.radius;
                    controller.Move(new Vector3(tgt.x - transform.position.x, 0, tgt.z - transform.position.z));
                }
            }
            else velocity.y += gravity * Time.fixedDeltaTime;
        }

        CollisionFlags flags = controller.Move(velocity * Time.fixedDeltaTime);
        if ((flags & CollisionFlags.Above) != 0)
        {
            if (isJumping) isJumping = false;
            if (velocity.y > 0) velocity.y = 0;
        }
    }

    // =========================================================================
    // ANIMATOR
    // =========================================================================

    private void UpdateAnimator()
    {
        Vector2 inp = moveInput.value;
        bool isRunning = runInput.value;

        animator.SetFloat(HashSpeed, inp.magnitude * (isRunning ? runSpeed : walkSpeed));
        animator.SetBool(HashIsGrounded, isGrounded);
        animator.SetBool(HashIsRunning, isRunning && inp.magnitude > 0.1f);
        animator.SetBool(HashIsWallSliding, isWallSliding);

        // During traversal arcs (HangUp, Drop, Hop) IsLedgeHanging is cleared so the
        // AnyState → Ledge Hang transition doesn't yank the animator back to idle hang.
        // But clearing it would let AnyState → Jump Falling fire (requires VelocityY < -1
        // AND IsLedgeHanging = false). Override VelocityY to 0 during traversal so that
        // transition stays blocked. velocity.y is stale during traversal anyway.
        animator.SetFloat(HashVelocityY, traversalMotor.IsActive ? 0f : velocity.y);

        // Hold IsJumping true for a short window so the Animator reliably picks
        // it up, then clear it before Jump Start exits to Jump Falling.
        if (jumpAnimHoldTimer > 0f)
            jumpAnimHoldTimer -= Time.deltaTime;

        animator.SetBool(HashIsJumping, jumpAnimHoldTimer > 0f);

        // Traversal animator params (IsLedgeHanging, IsShimmyLeft/Right, ClimbLedge,
        // HopL/R, DropLedge, HangUp) are driven exclusively by TraversalMotor.
    }

    // =========================================================================
    // MUSHROOM BOUNCE
    // =========================================================================

    public void StartMushroomBounce() { isMushroomBouncing = true; velocity.y = 0f; isJumping = false; }
    public void ApplyMushroomMovement(float delta, bool _) { if (isMushroomBouncing) controller.Move(Vector3.up * delta); }
    public void SetBounceVelocity(float force)
    {
        isMushroomBouncing = false;
        velocity.y = force;
        isJumping = true;
        jumpAnimHoldTimer = JumpAnimHoldDuration;
        lastGroundedTime = -coyoteTime;
        animator.CrossFade(HashJumpStart, 0.05f, 0);
    }

    // =========================================================================
    // DEBUG GIZMOS
    // =========================================================================

    private void OnDrawGizmosSelected()
    {
        if (controller == null) return;

        Gizmos.color = isGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(
            transform.position + Vector3.up * (controller.radius * 0.5f - groundCheckDistance),
            controller.radius * 0.9f);

        if (enableWallJump)
        {
            Vector3 wo = transform.position + Vector3.up * (controller.height * 0.5f);
            Gizmos.color = isWallSliding ? Color.cyan : Color.yellow;
            Gizmos.DrawWireSphere(wo + transform.forward * wallCheckDistance, controller.radius * 0.8f);
            Gizmos.DrawLine(wo, wo + transform.forward * wallCheckDistance);
            if (isWallSliding) { Gizmos.color = Color.magenta; Gizmos.DrawLine(wallHit.point, wallHit.point + wallNormal); }
        }
    }
}