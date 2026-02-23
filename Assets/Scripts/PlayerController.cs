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
    [SerializeField] private float wallCheckDistance = 0.7f; // Increased for better detection
    [SerializeField] private LayerMask wallJumpLayers = ~0;
    [SerializeField] private string wallJumpTag = "Climbable";
    [SerializeField] private bool requireWallAlternation = true;
    
    [Header("Ledge Climb")]
    [SerializeField] private bool enableLedgeClimb = true;
    [SerializeField] private float ledgeDetectionHeight = 0.5f;
    [SerializeField] private float ledgeGrabDistance = 0.6f;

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

    [Header("Network State Sync (Owner Authority)")]
    [Tooltip("Synced via NetworkAnimator - Do NOT use SyncVar for animator parameters")]
    [SerializeField] private bool useNetworkAnimator = true;

    private CharacterController controller;
    private Animator animator;
    private Transform cameraTransform;

    private Vector3 velocity;
    private bool isGrounded;
    private float lastGroundedTime;
    private bool jumpFlag;
    private bool isJumping;
    
    private bool isWallSliding;
    private Vector3 wallNormal;
    private RaycastHit wallHit;
    private Transform lastWallTransform;
    private Transform currentWallTransform;
    
    private bool isLedgeHanging;
    private bool isClimbingLedge;
    private Vector3 ledgePosition;
    private Vector3 ledgeTopPosition; // Where player should end up after climb
    private float ledgeClimbTimer;

    private static readonly int Speed = Animator.StringToHash("Speed");
    private static readonly int IsGrounded = Animator.StringToHash("IsGrounded");
    private static readonly int IsRunning = Animator.StringToHash("IsRunning");
    private static readonly int IsJumping = Animator.StringToHash("IsJumping");
    private static readonly int VelocityY = Animator.StringToHash("VelocityY");
    private static readonly int IsWallSliding = Animator.StringToHash("IsWallSliding");
    private static readonly int IsLedgeHanging = Animator.StringToHash("IsLedgeHanging");
    private static readonly int ClimbLedge = Animator.StringToHash("ClimbLedge");

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();

        jumpInput.onChanged += OnJumpServer;
        jumpInput.onSentData += OnJumpSent;
        
        // Find main camera for camera-relative movement
        if (Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
    }

    protected override void OnSpawned(bool asServer)
    {
        base.OnSpawned(asServer);
        
        // CRITICAL: Disable PlayerInput for non-owned players
        var playerInput = GetComponent<UnityEngine.InputSystem.PlayerInput>();
        if (playerInput != null)
        {
            playerInput.enabled = isOwner;
            if (!isOwner)
            {
                Debug.Log($"PlayerInput disabled for non-owned player");
            }
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        jumpInput.onChanged -= OnJumpServer;
        jumpInput.onSentData -= OnJumpSent;
    }

    private void Update()
    {
        if (!isOwner)
            return;

        // Update camera reference if needed
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        // Send camera direction to server for camera-relative movement
        if (cameraTransform != null)
        {
            Vector3 forward = cameraTransform.forward;
            Vector3 right = cameraTransform.right;
            
            forward.y = 0f;
            right.y = 0f;
            
            forward.Normalize();
            right.Normalize();
            
            cameraForward.value = forward;
            cameraRight.value = right;
        }

        Vector2 input = Vector2.zero;
        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed) input.y += 1;
            if (Keyboard.current.sKey.isPressed) input.y -= 1;
            if (Keyboard.current.aKey.isPressed) input.x -= 1;
            if (Keyboard.current.dKey.isPressed) input.x += 1;
        }
        moveInput.value = input;

        bool isRunning = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
        runInput.value = isRunning;

        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && !jumpFlag)
        {
            jumpFlag = true;
            jumpInput.value = true;
            
            if (showDebugLogs)
                Debug.Log($"[Jump] Client sending jump input");
        }
    }

    private void FixedUpdate()
    {
        // Owner simulates their own physics for instant response
        // Server also simulates for validation and syncing to other clients
        if (!isOwner && !isServer)
            return;

        CheckGround();
        CheckWall();
        CheckLedge();
        
        // Handle jump for owner (instant) or for server (validation)
        if (jumpInput.value)
        {
            HandleJump();
            jumpInput.value = false;
        }
        
        HandleMovement();
        ApplyGravity();

        // NetworkAnimator handles animation sync automatically when _autoSyncParameters is true
    }

    private void HandleJump()
    {
        // Ledge climb takes priority
        if (isLedgeHanging)
        {
            PerformLedgeClimb();
            return;
        }

        // Wall jump takes priority
        if (enableWallJump && isWallSliding)
        {
            PerformWallJump();
            return;
        }

        bool canJump = isGrounded || (Time.time - lastGroundedTime <= coyoteTime);

        if (showDebugLogs)
            Debug.Log($"[Jump] Handling jump. CanJump: {canJump}, isGrounded: {isGrounded}, isJumping: {isJumping}");

        if (canJump && !isJumping)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            isJumping = true;

            if (showDebugLogs)
                Debug.Log($"[Jump] Jump executed! Velocity.y: {velocity.y:F2}, isJumping set to TRUE");
        }
        else if (showDebugLogs && isJumping)
        {
            Debug.Log($"[Jump] Jump rejected - already jumping");
        }
    }

    private void LateUpdate()
    {
        UpdateAnimator();
    }

    private void OnJumpServer(bool shouldJump)
    {
        // No longer used - jump is handled directly in FixedUpdate for client-authoritative movement
    }

    private void OnJumpSent()
    {
        jumpFlag = false;
        
        if (showDebugLogs)
            Debug.Log($"[Jump] Client jump sent, jumpFlag reset");
    }

    public void OnMove(InputAction.CallbackContext context)
    {
        if (!isOwner) return;
        moveInput.value = context.ReadValue<Vector2>();
    }

    public void OnRun(InputAction.CallbackContext context)
    {
        if (!isOwner) return;
        runInput.value = context.performed;
    }

    private void CheckGround()
    {
        bool controllerGrounded = controller.isGrounded;

        Vector3 rayStart = transform.position + Vector3.up * 0.1f;
        bool raycastGrounded = Physics.Raycast(rayStart, Vector3.down, groundCheckDistance + 0.1f, groundMask);

        Vector3 spherePos = transform.position + Vector3.up * (controller.radius * 0.5f);
        bool sphereGrounded = Physics.SphereCast(spherePos, controller.radius * 0.9f, Vector3.down, out RaycastHit hit, groundCheckDistance, groundMask);

        bool wasGrounded = isGrounded;
        isGrounded = controllerGrounded || raycastGrounded || sphereGrounded;

        if (isGrounded)
        {
            lastGroundedTime = Time.time;
            
            if (velocity.y < 0)
            {
                velocity.y = -2f;
            }
            
            // Reset isJumping when we land
            if (isJumping && !wasGrounded)
            {
                isJumping = false;
                
                if (showDebugLogs)
                    Debug.Log($"[Jump] Landed - isJumping reset to FALSE");
            }
            
            // Reset wall sliding when grounded
            if (isWallSliding)
            {
                isWallSliding = false;
                
                if (showDebugLogs)
                    Debug.Log($"[Wall] Landed from wall slide");
            }
            
            // CRITICAL: Reset wall memory when landing on ground
            // This allows restarting climb from any wall after landing
            if (lastWallTransform != null)
            {
                if (showDebugLogs)
                    Debug.Log($"[Wall] Ground reached - wall memory reset. Can climb any wall now!");
                    
                lastWallTransform = null;
            }
        }
    }

    private void CheckWall()
    {
        if (!enableWallJump || isGrounded)
        {
            isWallSliding = false;
            return;
        }

        // Check when falling (works for both jumping AND falling off ledges)
        // Allow grabbing even when going up slightly to catch walls early
        if (velocity.y > 0.5f) // Only skip if going up fast
        {
            isWallSliding = false;
            return;
        }

        // Raycast forward to detect wall (use larger radius for better detection)
        Vector3 checkOrigin = transform.position + Vector3.up * (controller.height * 0.5f);
        
        // Use SphereCast for more forgiving detection when falling
        bool hitWall = Physics.SphereCast(
            checkOrigin,
            controller.radius * 0.8f, // Wider detection
            transform.forward,
            out wallHit,
            wallCheckDistance,
            wallJumpLayers,
            QueryTriggerInteraction.Ignore
        );

        // Check tag
        if (hitWall && !string.IsNullOrEmpty(wallJumpTag))
        {
            if (!wallHit.collider.CompareTag(wallJumpTag))
            {
                hitWall = false;
            }
        }

        // Check if this is a different wall (Require alternating walls during climb)
        // BUT: Allow re-grabbing same wall if player landed on ground first
        if (hitWall && requireWallAlternation && lastWallTransform != null)
        {
            Transform hitWallTransform = wallHit.collider.transform;
            
            // Block if trying to grab same wall we just jumped from
            if (hitWallTransform == lastWallTransform)
            {
                hitWall = false;
                
                if (showDebugLogs && Time.frameCount % 30 == 0)
                    Debug.Log($"[Wall] Can't grab same wall '{lastWallTransform.name}' - need different wall!");
            }
        }

        bool wasWallSliding = isWallSliding;
        isWallSliding = hitWall;

        if (isWallSliding && !wasWallSliding)
        {
            wallNormal = wallHit.normal;
            currentWallTransform = wallHit.collider.transform;
            
            // Face the wall instantly
            Vector3 faceDir = -wallNormal;
            faceDir.y = 0;
            if (faceDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(faceDir);
            }
            
            // Push player slightly away from wall to prevent clipping
            Vector3 pushAway = wallNormal * (controller.radius * 0.1f);
            controller.Move(pushAway);
            
            if (showDebugLogs)
                Debug.Log($"[Wall] Grabbed wall '{currentWallTransform.name}' while falling (velocity.y: {velocity.y:F2})");
        }
        else if (!isWallSliding && wasWallSliding)
        {
            if (showDebugLogs)
                Debug.Log($"[Wall] Left wall");
        }
    }

    private void PerformWallJump()
    {
        // Vertical jump only
        velocity.y = Mathf.Sqrt(wallJumpHeight * -2f * gravity);
        
        // Remember this wall so we can't grab it again until we grab a different wall
        lastWallTransform = currentWallTransform;
        
        // Leave wall
        isWallSliding = false;
        
        if (showDebugLogs)
            Debug.Log($"[Wall] Wall jump from '{lastWallTransform.name}' - must grab different wall next!");
    }

    private void CheckLedge()
    {
        // Only check for ledge when wall sliding
        if (!enableLedgeClimb || !isWallSliding || isLedgeHanging || isClimbingLedge)
        {
            return;
        }

        // Check if there's a ledge above (empty space above the wall)
        Vector3 checkOrigin = transform.position + Vector3.up * (controller.height + ledgeDetectionHeight);
        
        // Check if there's NO wall above (meaning we found the top)
        bool hasWallAbove = Physics.Raycast(
            checkOrigin,
            transform.forward,
            wallCheckDistance,
            wallJumpLayers,
            QueryTriggerInteraction.Ignore
        );

        // If no wall above, we found a ledge!
        if (!hasWallAbove)
        {
            // Raycast down from above to find the ledge surface
            Vector3 ledgeCheckOrigin = checkOrigin + transform.forward * ledgeGrabDistance;
            
            if (Physics.Raycast(ledgeCheckOrigin, Vector3.down, out RaycastHit ledgeHit, ledgeDetectionHeight + 0.5f, wallJumpLayers))
            {
                // Found the ledge!
                isLedgeHanging = true;
                isWallSliding = false;
                
                // Calculate hanging position (below the ledge)
                ledgePosition = ledgeHit.point - transform.forward * (controller.radius + 0.1f);
                ledgePosition.y = ledgeHit.point.y - controller.height;
                
                // Calculate final position on top of ledge (where player should end up after climb)
                ledgeTopPosition = ledgeHit.point + Vector3.up * 0.1f; // Slightly above surface
                ledgeTopPosition -= transform.forward * controller.radius * 0.5f; // Pull back from edge a bit
                
                transform.position = ledgePosition;
                velocity = Vector3.zero;
                
                if (showDebugLogs)
                    Debug.Log($"[Ledge] Grabbed ledge! Hang position: {ledgePosition}, Top position: {ledgeTopPosition}. Press W or Space to climb!");
            }
        }
    }

    private void PerformLedgeClimb()
    {
        if (!isLedgeHanging || isClimbingLedge)
            return;

        // ONLY trigger on jump input (Space), NOT on forward movement
        // This prevents accidental triggers when player is just moving
        if (jumpInput.value)
        {
            isClimbingLedge = true;
            isLedgeHanging = false;
            isJumping = false; // CRITICAL: Reset isJumping to prevent auto-jump after climb
            ledgeClimbTimer = 0f;
            
            if (showDebugLogs)
                Debug.Log($"[Ledge] Starting climb up animation! isJumping reset to prevent auto-jump.");
        }
    }

    private void HandleMovement()
    {
        // Handle ledge climbing animation
        if (isClimbingLedge)
        {
            ledgeClimbTimer += Time.fixedDeltaTime;
            
            // Climb duration should match "Braced to Crouch" animation length
            float climbDuration = 1.2f;
            float lerpStartTime = climbDuration * 0.70f; // Start moving at 70% (0.84s)
            float lerpEndTime = climbDuration * 0.95f;   // Finish moving at 95% (1.14s)
            
            if (ledgeClimbTimer < lerpStartTime)
            {
                // Phase 1 (0% - 70%): Keep player at ledge position during early animation
                transform.position = ledgePosition;
                velocity = Vector3.zero;
                
                if (showDebugLogs && Time.frameCount % 30 == 0)
                    Debug.Log($"[Ledge] Climbing: {ledgeClimbTimer / climbDuration * 100:F0}% - Animation playing at hang position");
                
                return;
            }
            else if (ledgeClimbTimer < lerpEndTime)
            {
                // Phase 2 (70% - 95%): Smoothly lerp from hang to top position
                float lerpDuration = lerpEndTime - lerpStartTime; // 0.3 seconds
                float lerpProgress = (ledgeClimbTimer - lerpStartTime) / lerpDuration;
                lerpProgress = Mathf.Clamp01(lerpProgress);
                
                // Smooth interpolation
                Vector3 targetPos = Vector3.Lerp(ledgePosition, ledgeTopPosition, lerpProgress);
                transform.position = targetPos;
                velocity = Vector3.zero;
                
                if (showDebugLogs && Time.frameCount % 30 == 0)
                    Debug.Log($"[Ledge] Climbing: {ledgeClimbTimer / climbDuration * 100:F0}% - Lerping to top ({lerpProgress * 100:F0}% lerp)");
                
                return;
            }
            else if (ledgeClimbTimer < climbDuration)
            {
                // Phase 3 (95% - 100%): Hold at top position
                transform.position = ledgeTopPosition;
                velocity = Vector3.zero;
                
                if (showDebugLogs && Time.frameCount % 30 == 0)
                    Debug.Log($"[Ledge] Holding at top position, waiting for state cleanup");
                
                return;
            }
            else
            {
                // Timer complete - clean up state
                isClimbingLedge = false;
                isGrounded = true;
                isJumping = false;
                velocity = Vector3.zero;
                
                if (showDebugLogs)
                    Debug.Log($"[Ledge] Climb state complete! Ready for Idle transition.");
            }
        }
        
        // No movement while hanging on ledge
        if (isLedgeHanging)
        {
            velocity = Vector3.zero;
            return;
        }
        
        Vector2 input = moveInput.value;
        
        if (input.sqrMagnitude < 0.01f)
            return;

        Vector3 direction;
        
        if (useCameraRelativeMovement)
        {
            Vector3 forward, right;
            
            // Owner uses their local camera for instant response
            if (isOwner && cameraTransform != null)
            {
                forward = cameraTransform.forward;
                right = cameraTransform.right;
                
                forward.y = 0f;
                right.y = 0f;
                forward.Normalize();
                right.Normalize();
            }
            else
            {
                // Non-owners (server/other clients) use synced camera directions
                forward = cameraForward.value;
                right = cameraRight.value;
                
                // Ensure they are normalized and flat
                if (forward.sqrMagnitude < 0.01f)
                    forward = Vector3.forward;
                if (right.sqrMagnitude < 0.01f)
                    right = Vector3.right;
                    
                forward.y = 0f;
                right.y = 0f;
                forward.Normalize();
                right.Normalize();
            }
            
            direction = forward * input.y + right * input.x;
        }
        else
        {
            direction = new Vector3(input.x, 0f, input.y);
        }

        if (direction.sqrMagnitude > 1f)
            direction.Normalize();

        bool isRunning = runInput.value;
        float speed = isRunning ? runSpeed : walkSpeed;

        // Reduce speed while wall sliding
        if (isWallSliding)
        {
            speed *= 0.25f;
        }

        Vector3 move = direction * speed * Time.fixedDeltaTime;
        controller.Move(move);

        // Rotate during ground movement (not while wall sliding)
        if (direction != Vector3.zero && !isWallSliding)
        {
            Quaternion targetRot = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.fixedDeltaTime);
        }
    }

    private void ApplyGravity()
    {
        // No gravity during ledge hang or climb
        if (isLedgeHanging || isClimbingLedge)
        {
            velocity = Vector3.zero;
            return;
        }
        
        if (!isGrounded)
        {
            if (isWallSliding)
            {
                velocity.y = wallSlideSpeed;
            }
            else
            {
                velocity.y += gravity * Time.fixedDeltaTime;
            }
        }
        
        CollisionFlags collisionFlags = controller.Move(velocity * Time.fixedDeltaTime);
        
        // Check ceiling collision
        if ((collisionFlags & CollisionFlags.Above) != 0)
        {
            if (isJumping)
            {
                isJumping = false;
                velocity.y = 0;
                
                if (showDebugLogs)
                    Debug.Log($"[Jump] Hit head! Jump cancelled");
            }
            else if (velocity.y > 0)
            {
                velocity.y = 0;
            }
        }
    }

    private void UpdateAnimator()
    {
        Vector2 input = moveInput.value;
        bool isRunning = runInput.value;
        
        float speed = input.magnitude * (isRunning ? runSpeed : walkSpeed);

        // NetworkAnimator handles syncing these parameters automatically
        animator.SetFloat(Speed, speed);
        animator.SetBool(IsGrounded, isGrounded);
        animator.SetBool(IsRunning, isRunning && input.magnitude > 0.1f);
        animator.SetBool(IsJumping, isJumping);
        animator.SetBool(IsWallSliding, isWallSliding);
        animator.SetBool(IsLedgeHanging, isLedgeHanging);
        animator.SetFloat(VelocityY, velocity.y);
        
        if (isOwner && isClimbingLedge && ledgeClimbTimer < 0.1f)
        {
            animator.SetTrigger(ClimbLedge);
        }
        
        if (showDebugLogs && Time.frameCount % 60 == 0)
        {
            string source = isOwner ? "Owner" : "Remote";
            Debug.Log($"[Animator {source}] Speed: {speed:F2}, Input: {input}, IsRunning: {isRunning}, IsGrounded: {isGrounded}, IsJumping: {isJumping}, VelocityY: {velocity.y:F2}");
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (controller == null) return;

        // Ground check visualization
        Vector3 spherePos = transform.position + Vector3.up * (controller.radius * 0.5f);
        Gizmos.color = isGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(spherePos + Vector3.down * groundCheckDistance, controller.radius * 0.9f);
        
        // Wall check visualization
        if (enableWallJump)
        {
            Vector3 checkOrigin = transform.position + Vector3.up * (controller.height * 0.5f);
            Gizmos.color = isWallSliding ? Color.cyan : Color.yellow;
            Gizmos.DrawWireSphere(checkOrigin + transform.forward * wallCheckDistance, controller.radius * 0.9f);
            Gizmos.DrawLine(checkOrigin, checkOrigin + transform.forward * wallCheckDistance);
            
            if (isWallSliding)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawLine(wallHit.point, wallHit.point + wallNormal * 2f);
            }
        }
    }
}