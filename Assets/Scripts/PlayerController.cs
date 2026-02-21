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

    [Header("Jump")]
    [SerializeField] private float jumpHeight = 1.5f;
    [SerializeField] private float gravity = -15f;
    [SerializeField] private float coyoteTime = 0.1f;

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

    private Vector3 velocity;
    private bool isGrounded;
    private float lastGroundedTime;
    private bool jumpFlag;
    private bool isJumping;

    private static readonly int Speed = Animator.StringToHash("Speed");
    private static readonly int IsGrounded = Animator.StringToHash("IsGrounded");
    private static readonly int IsRunning = Animator.StringToHash("IsRunning");
    private static readonly int IsJumping = Animator.StringToHash("IsJumping");
    private static readonly int VelocityY = Animator.StringToHash("VelocityY");

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();

        jumpInput.onChanged += OnJumpServer;
        jumpInput.onSentData += OnJumpSent;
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
        HandleMovement();
        ApplyGravity();
        UpdateAnimator();
    }

    private void OnJumpServer(bool shouldJump)
    {
        if (!shouldJump)
            return;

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
            Debug.Log($"[Jump] Jump rejected - already jumping (prevents spam while hitting head)");
        }
        
        // Reset the input back to false so we can detect the next jump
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
        }
    }

    private void HandleMovement()
    {
        Vector2 input = moveInput.value;
        Vector3 direction = new Vector3(input.x, 0f, input.y);

        if (direction.sqrMagnitude > 1f)
            direction.Normalize();

        bool isRunning = runInput.value;
        float speed = isRunning ? runSpeed : walkSpeed;

        Vector3 move = direction * speed * Time.fixedDeltaTime;
        controller.Move(move);

        if (direction != Vector3.zero)
        {
            Quaternion targetRot = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.fixedDeltaTime);
        }
    }

    private void ApplyGravity()
    {
        if (!isGrounded)
        {
            velocity.y += gravity * Time.fixedDeltaTime;
        }
        
        CollisionFlags collisionFlags = controller.Move(velocity * Time.fixedDeltaTime);
        
        // Check if we hit our head (ceiling/roof collision)
        if ((collisionFlags & CollisionFlags.Above) != 0)
        {
            if (isJumping)
            {
                // Cancel jump when hitting head
                isJumping = false;
                velocity.y = 0;
                
                if (showDebugLogs)
                    Debug.Log($"[Jump] Hit head! Jump cancelled, isJumping reset to FALSE");
            }
            else if (velocity.y > 0)
            {
                // Stop upward movement when hitting ceiling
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
        animator.SetFloat(VelocityY, velocity.y);
        
        if (showDebugLogs && Time.frameCount % 60 == 0)
        {
            Debug.Log($"[Animator] IsJumping: {isJumping}, IsGrounded: {isGrounded}, VelocityY: {velocity.y:F2}, Speed: {speed:F2}");
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (controller == null) return;

        Vector3 spherePos = transform.position + Vector3.up * (controller.radius * 0.5f);
        Gizmos.color = isGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(spherePos + Vector3.down * groundCheckDistance, controller.radius * 0.9f);
    }
}