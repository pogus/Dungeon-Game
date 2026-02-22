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
    [SerializeField] private float wallCheckDistance = 0.55f;
    [SerializeField] private LayerMask wallJumpLayers = ~0;
    [SerializeField] private string wallJumpTag = "Climbable";

    [Header("Ground Check")]
    [SerializeField] private float groundCheckDistance = 0.3f;
    [SerializeField] private LayerMask groundMask = ~0;

    [Header("Debug")]
    [SerializeField] private bool showDebugLogs = false;

    [Header("Network Input")]
    [SerializeField] private SyncInput<Vector2> moveInput = new SyncInput<Vector2>();
    [SerializeField] private SyncInput<bool> runInput = new SyncInput<bool>();
    [SerializeField] private SyncInput<bool> jumpInput = new SyncInput<bool>();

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
    private Collider lastWallCollider;
    private float lastWallJumpTime;
    private float wallGrabHeight;

    private static readonly int Speed = Animator.StringToHash("Speed");
    private static readonly int IsGrounded = Animator.StringToHash("IsGrounded");
    private static readonly int IsRunning = Animator.StringToHash("IsRunning");
    private static readonly int IsJumping = Animator.StringToHash("IsJumping");
    private static readonly int VelocityY = Animator.StringToHash("VelocityY");
    private static readonly int IsWallSliding = Animator.StringToHash("IsWallSliding");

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
        if (!isServer)
            return;

        CheckGround();
        CheckWall();
        HandleMovement();
        ApplyGravity();
        UpdateAnimator();
    }

    private void OnJumpServer(bool shouldJump)
    {
        if (!shouldJump)
            return;

        // Wall jump takes priority
        if (enableWallJump && isWallSliding)
        {
            PerformWallJump();
            jumpInput.value = false;
            return;
        }

        bool canJump = isGrounded || (Time.time - lastGroundedTime <= coyoteTime);

        if (showDebugLogs)
            Debug.Log($"[Jump] Server received jump. CanJump: {canJump}, isGrounded: {isGrounded}, isJumping: {isJumping}");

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
        
        jumpInput.value = false;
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
        }
    }

    private void CheckWall()
    {
        if (!enableWallJump || isGrounded)
        {
            isWallSliding = false;
            return;
        }

        // Only check when falling
        if (velocity.y > 0.1f)
        {
            isWallSliding = false;
            return;
        }

        // Raycast forward
        Vector3 checkOrigin = transform.position + Vector3.up * (controller.height * 0.5f);
        
        bool hitWall = Physics.Raycast(
            checkOrigin,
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

        bool wasWallSliding = isWallSliding;
        isWallSliding = hitWall;

        if (isWallSliding && !wasWallSliding)
        {
            wallNormal = wallHit.normal;
            
            // Face the wall
            Vector3 faceDir = -wallNormal;
            faceDir.y = 0;
            if (faceDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(faceDir);
            }
            
            if (showDebugLogs)
                Debug.Log($"[Wall] Grabbed '{wallHit.collider.name}'");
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
        
        // Don't reset isJumping - let it continue
        isWallSliding = false;
        
        if (showDebugLogs)
            Debug.Log($"[Wall] Wall jump!");
    }

    private void HandleMovement()
    {
        Vector2 input = moveInput.value;
        
        if (input.sqrMagnitude < 0.01f)
            return;

        Vector3 direction;
        
        if (useCameraRelativeMovement && cameraTransform != null)
        {
            Vector3 cameraForward = cameraTransform.forward;
            Vector3 cameraRight = cameraTransform.right;
            
            cameraForward.y = 0f;
            cameraRight.y = 0f;
            
            cameraForward.Normalize();
            cameraRight.Normalize();
            
            direction = cameraForward * input.y + cameraRight * input.x;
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

        animator.SetFloat(Speed, speed);
        animator.SetBool(IsGrounded, isGrounded);
        animator.SetBool(IsRunning, isRunning && input.magnitude > 0.1f);
        animator.SetBool(IsJumping, isJumping);
        animator.SetBool(IsWallSliding, isWallSliding);
        animator.SetFloat(VelocityY, velocity.y);
        
        if (showDebugLogs && Time.frameCount % 60 == 0)
        {
            Debug.Log($"[Animator] IsJumping: {isJumping}, IsGrounded: {isGrounded}, IsWallSliding: {isWallSliding}, VelocityY: {velocity.y:F2}, Speed: {speed:F2}");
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