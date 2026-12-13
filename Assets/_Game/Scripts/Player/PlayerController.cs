using UnityEngine;
using UnityEngine.InputSystem;
using PurrNet;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(Animator))]
public class PlayerController : NetworkBehaviour
{
    [Header("Movement")]
    [SerializeField] private float walkSpeed = 1.5f;
    [SerializeField] private float runSpeed = 4.9f;
    [SerializeField] private float rotationSpeed = 10f;
    [SerializeField] private bool useCameraRelativeMovement = true;
    [Tooltip("m/s² towards the input speed on the ground; lower = more weight when starting.")]
    [SerializeField] private float groundAcceleration = 14f;
    [Tooltip("m/s² when stopping or turning against the current direction on the ground.")]
    [SerializeField] private float groundDeceleration = 20f;
    [Tooltip("m/s² of steering in the air.")]
    [SerializeField] private float airAcceleration = 7f;

    [Header("Jump")]
    [Tooltip("Height of a full jump (jump held). A quick tap gives about 60% of it.")]
    [SerializeField] private float jumpHeight = 2.35f;
    [Tooltip("Gravity while rising with jump held.")]
    [SerializeField] private float gravity = -16f;
    [Tooltip("Gravity multiplier while falling: a quick drop reads less floaty than a symmetric arc.")]
    [SerializeField] private float fallGravityMultiplier = 1.4f;
    [Tooltip("Gravity multiplier while rising after jump is released: tap = small hop, hold = full jump.")]
    [SerializeField] private float jumpReleaseGravityMultiplier = 2.2f;
    [SerializeField] private float maxFallSpeed = 20f;
    [SerializeField] private float coyoteTime = 0.12f;
    [Tooltip("Seconds a jump press is remembered before landing.")]
    [SerializeField] private float jumpBufferTime = 0.12f;

    [Header("Ground")]
    [Tooltip("Keeps the feet on the ground walking down slopes and over small bumps instead of " +
             "going briefly airborne (which flashes the fall animation).")]
    [SerializeField] private float groundSnapDistance = 0.45f;
    [Tooltip("Air time (s) after which landing plays the landing clip instead of blending straight to the run.")]
    [SerializeField] private float landingClipMinAirTime = 0.8f;

    [Header("Ledge Fit")]
    [Tooltip("The hang and climb clips were made for a taller body. While hanging/climbing, the model " +
             "is shifted so the hands sit this far below the ledge top, and the feet land on it at the end of the climb.")]
    [SerializeField] private bool fitModelToLedge = true;
    [SerializeField] private float ledgeHandGrip = 0.06f;
    [Tooltip("Outside ledge moves, never draw the feet below the capsule bottom. Catches clips imported " +
             "with the wrong root height (Based Upon: Center of Mass) - F2 shows how much it had to lift.")]
    [SerializeField] private bool keepFeetAboveFloor = true;

    [Header("Head")]
    [Tooltip("Look-at IK weight that keeps the head level against the run cycle's nodding (0 = off).")]
    [Range(0f, 1f)] [SerializeField] private float headSteadyWeight = 0.6f;

    [Header("Wall Jump")]
    [SerializeField] private bool enableWallJump = true;
    [SerializeField] private float wallJumpHeight = 2.0f;
    [SerializeField] private float wallSlideSpeed = -1.2f;
    [SerializeField] private float wallCheckDistance = 0.7f;
    [SerializeField] private LayerMask wallJumpLayers = ~0;
    [SerializeField] private string wallJumpTag = "Climbable";
    [SerializeField] private bool requireWallAlternation = true;
    [Tooltip("Speed a wall jump pushes away from the wall. Steering is too slow in the air to cross a gap " +
             "in time, so without this you reach the next wall having gained no height.")]
    [SerializeField] private float wallJumpPushSpeed = 4.9f;
    [Tooltip("Seconds after a wall jump when input can't steer back into the wall just left (sideways still works).")]
    [SerializeField] private float wallJumpSteerLock = 0.6f;

    [Header("Ledge Detection")]
    [SerializeField] private bool enableLedgeClimb = true;
    [SerializeField] private float ledgeDetectionHeight = 0.5f;
    [SerializeField] private float ledgeGrabDistance = 0.6f;
    [Tooltip("While falling past a wall, only grab tops at least this far above the feet (about chest " +
             "height). Lower ones used to snap the player down into a hang at knee height.")]
    [SerializeField] private float minGrabHeight = 1.0f;
    [Tooltip("Walking slowly off a climbable edge only turns into a hang if the drop below is at least this deep.")]
    [SerializeField] private float minHangDrop = 1.4f;
    // Shimmy speed, hop, drop, hang-up, corner wrap, and climb curve settings
    // are on the TraversalMotor component.

    [Header("Ground Check")]
    [SerializeField] private float groundCheckDistance = 0.3f;
    [SerializeField] private LayerMask groundMask = ~0;

    [Header("Debug")]
    [SerializeField] private bool showDebugLogs = false;
    [Tooltip("F2 in play mode: clip, state, jump height and visual corrections on screen. F3 resets the maxima.")]
    [SerializeField] private bool showAnimationHud = false;

    [Header("Network Input")]
    [SerializeField] private SyncInput<Vector2> moveInput = new SyncInput<Vector2>();
    [SerializeField] private SyncInput<bool> runInput = new SyncInput<bool>();
    [SerializeField] private SyncInput<bool> superSprintInput = new SyncInput<bool>();
    [SerializeField] private SyncInput<bool> jumpInput = new SyncInput<bool>();
    [SerializeField] private SyncInput<bool> jumpHeldInput = new SyncInput<bool>();
    // SyncInput resets every network tick, so physics steps after a reset would read "released";
    // the owner keeps its own copy from Update.
    private bool jumpHeld;
    private bool superSprintOn;
    // Only a jump the player makes is cut short by letting go; a bounce pad launch is not.
    private bool jumpCanCut;
    [SerializeField] private SyncInput<Vector3> cameraForward = new SyncInput<Vector3>(Vector3.forward);
    [SerializeField] private SyncInput<Vector3> cameraRight = new SyncInput<Vector3>(Vector3.right);

    [Header("Network")]
    [SerializeField] private bool useNetworkAnimator = true;

    [Header("Visuals")]
    [Tooltip("Movement runs at the physics rate (50 Hz) but frames render faster, so the root moves in " +
             "steps. When on, the model and CameraTarget are drawn between the last two physics steps.")]
    [SerializeField] private bool interpolateVisuals = true;
    [Tooltip("The CharacterController rests skinWidth above the ground; lower the model by that much " +
             "so the feet touch the floor.")]
    [SerializeField] private bool compensateSkinWidth = true;

    [Header("Foot Sync")]
    [Tooltip("Ground speed (m/s) the walk clip covers at playback speed 1 on the elves. Walk plays " +
             "faster or slower to match the real speed so the planted foot doesn't slide.")]
    [SerializeField] private float walkClipSpeed = 1.2f;
    [Tooltip("Ground speed (m/s) the run clip covers at playback speed 1 on the elves.")]
    [SerializeField] private float runClipSpeed = 1.91f;
    [Tooltip("Upper limit on the walk/run playback speed; past this the legs look frantic and the feet slide instead.")]
    [SerializeField] private float maxClipSpeedup = 1.8f;

    [Header("Super Sprint")]
    [Tooltip("Replaces the run speed while super sprint is on. For testing, key 1 toggles it; a power-up can call SetSuperSprint.")]
    [SerializeField] private float superSprintSpeed = 9.8f;
    [Tooltip("Ground speed (m/s) the sprint clip covers at playback speed 1 on the elves.")]
    [SerializeField] private float sprintClipSpeed = 2.98f;
    [Tooltip("Upper limit on the sprint's playback speed. The real speed is far beyond what the legs can cover, so the feet slide past this.")]
    [SerializeField] private float maxSprintClipSpeedup = 2f;

    // Editor play-test hook: when set, replaces keyboard move/run input (scripts can't focus the Game view).
    public static Vector2? TestMoveOverride;
    public static bool TestRunOverride;
    public static bool TestSuperSprintPressed; // one-shot, consumed in Update; same path as pressing the key
    public static bool TestJumpHeld;
    public static bool TestJumpPressed;   // one-shot, consumed in Update
    public static bool TestDropPressed;   // one-shot, consumed in Update

    /// <summary>Editor play-test hook: puts the player somewhere at rest, without interpolating there.</summary>
    public void TestTeleport(Vector3 position, float yaw)
    {
        if (traversalMotor.IsActive) traversalMotor.Release();
        if(ropeMotor)ropeMotor.Release();
        if(swimMotor)swimMotor.Release();
        controller.enabled = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        controller.enabled = true;
        velocity = Vector3.zero;
        moveVelocity = Vector3.zero;
        prevFixedPos = currFixedPos = position;
        prevFixedRot = currFixedRot = transform.rotation;
    }

    /// <summary>
    /// Owner-side level travel: teleport like <see cref="TestTeleport"/>, then throw the player with a velocity
    /// (the arrival portal spits the player out). Horizontal speed fades through normal air control.
    /// </summary>
    public void TeleportAndLaunch(Vector3 position, float yaw, Vector3 launch)
    {
        TestTeleport(position, yaw);
        velocity.y = launch.y;
        moveVelocity = new Vector3(launch.x, 0f, launch.z);
        if (launch.y > 0f)
        {
            isJumping = true;
            lastGroundedTime = -coyoteTime;
            jumpCanCut = false;
        }
    }

    /// <summary>On the ground this physics step (read by CameraFollow).</summary>
    public bool IsGrounded => isGrounded;
    /// <summary>Hanging, shimmying or climbing (read by CameraFollow).</summary>
    public bool IsTraversing => (traversalMotor != null && traversalMotor.IsActive)||(ropeMotor&&ropeMotor.IsActive);

    // ─── Components ───────────────────────────────────────────────────────────
    private CharacterController controller;
    private Animator animator;
    private NetworkAnimator netAnimator;
    private Transform cameraTransform;
    private TraversalMotor traversalMotor;
    private PlayerRopeMotor ropeMotor;
    private PlayerSwimMotor swimMotor;

    // ─── Core physics ─────────────────────────────────────────────────────────
    private Vector3 velocity;          // only .y is used; horizontal motion lives in moveVelocity
    private Vector3 moveVelocity;      // horizontal, accelerates towards the input
    private bool isGrounded;
    private float lastGroundedTime;
    private float airTime;
    private bool hardLanding;
    private float landedTime;
    private const float HardLandingFlagDuration = 0.5f;
    private float jumpBufferTimer;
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
    private float wallJumpLockTimer;
    private Vector2 ledgeMoveInput;
    private Vector3 wallJumpPushDir;
    private Vector3 wallNormal;
    private RaycastHit wallHit;
    private Transform lastWallTransform;
    private Vector3 lastWallNormal;
    private Transform currentWallTransform;

    // ─── IK fade (IK targets come from TraversalMotor) ────────────────────────
    private float ikWeight;
    private float headWeight;

    // ─── Render interpolation ─────────────────────────────────────────────────
    private Vector3 prevFixedPos, currFixedPos;
    private Quaternion prevFixedRot, currFixedRot;
    private bool hasFixedPose;
    private Transform cameraTarget;
    private Vector3 cameraTargetLocalPos;
    private const float TeleportDistance = 2f;
    private Vector3 lastDrawPos;
    private float groundSpeed;
    private float ledgeOffset;
    private float visualBaseY;          // height the model is drawn at, before ledge fit and feet guard
    private float ledgeMoveHoldTimer;
    private float hangHandRel = 1.44f;  // hands above the model origin while hanging still (measured)
    private float ledgeFitWeight;
    private float footLift;

    // ─── HUD measurements ─────────────────────────────────────────────────────
    private float jumpTakeoffY, jumpPeakY, lastJumpHeight;
    private bool trackingJump;
    private float maxFootLift, maxLedgeOffset;

    // ─── Animator hashes ──────────────────────────────────────────────────────
    private static readonly int HashSpeed = Animator.StringToHash("Speed");
    private static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");
    private static readonly int HashIsRunning = Animator.StringToHash("IsRunning");
    private static readonly int HashIsJumping = Animator.StringToHash("IsJumping");
    private static readonly int HashVelocityY = Animator.StringToHash("VelocityY");
    private static readonly int HashIsWallSliding = Animator.StringToHash("IsWallSliding");
    private static readonly int HashJumpStart = Animator.StringToHash("Jump Start");
    private static readonly int HashHardLanding = Animator.StringToHash("HardLanding");
    private static readonly int HashLocomotionState = Animator.StringToHash("Walk");

    // =========================================================================
    // LIFECYCLE
    // =========================================================================

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();
        netAnimator = GetComponent<NetworkAnimator>();
        traversalMotor = GetComponent<TraversalMotor>();
        traversalMotor.Initialize(controller, animator, wallJumpLayers, wallJumpTag);
        ropeMotor=GetComponent<PlayerRopeMotor>(); if(!ropeMotor)ropeMotor=gameObject.AddComponent<PlayerRopeMotor>(); ropeMotor.Initialize(controller,animator);
        swimMotor=GetComponent<PlayerSwimMotor>(); if(!swimMotor)swimMotor=gameObject.AddComponent<PlayerSwimMotor>(); swimMotor.Initialize(controller,animator);

        jumpInput.onChanged += OnJumpServer;
        jumpInput.onSentData += OnJumpSent;

        if (Camera.main != null) cameraTransform = Camera.main.transform;

        cameraTarget = transform.Find("CameraTarget");
        if (cameraTarget != null) cameraTargetLocalPos = cameraTarget.localPosition;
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

    #if UNITY_EDITOR
    [SerializeField, HideInInspector] private bool studioLocalPlay;
    public void EnableStudioLocalPlay() => studioLocalPlay = true;
    #else
    private const bool studioLocalPlay = false;
    #endif
    private bool HasLocalInput => studioLocalPlay || isOwner;
    internal bool CanDriveLocalInteractions => HasLocalInput;
    // Movement is owner-authoritative (NetworkTransform and NetworkAnimator). A second simulation on the host
    // grabbed ledges on its own copy of a remote player and left their arms stuck up.
    private bool CanSimulate => HasLocalInput;
    private bool studioRun;

    private void Update()
    {
        // Runs before every LateUpdate, so CameraFollow already sees this frame's target.
        ApplyVisualPose();

        if (!HasLocalInput) return;

        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;

        if (cameraTransform != null && !studioLocalPlay)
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
        if (TestMoveOverride.HasValue) inp = TestMoveOverride.Value;
        ledgeMoveInput = inp; // SyncInput can reset before the physics step, turning A+Space into Space alone
        bool run = TestMoveOverride.HasValue ? TestRunOverride
                       : Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
        if (studioLocalPlay) studioRun = run;
        else
        {
            moveInput.value = inp;
            runInput.value = run;
        }

        if (TestSuperSprintPressed || (Keyboard.current != null && Keyboard.current.digit1Key.wasPressedThisFrame))
        {
            TestSuperSprintPressed = false;
            superSprintOn = !superSprintOn;
        }
        if (!studioLocalPlay) superSprintInput.value = superSprintOn; // SyncInput resets each tick

        if (Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame) showAnimationHud = !showAnimationHud;
        if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame) { maxFootLift = 0f; maxLedgeOffset = 0f; }

        jumpHeld = TestJumpHeld || (Keyboard.current != null && Keyboard.current.spaceKey.isPressed);
        if (!studioLocalPlay) jumpHeldInput.value = jumpHeld;
        if (TestDropPressed) { TestDropPressed = false; dropFlag = true; }
        if (TestJumpPressed && !jumpFlag) { TestJumpPressed = false; jumpFlag = true; if (!studioLocalPlay) jumpInput.value = true; }
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && !jumpFlag)
        {
            jumpFlag = true;
            if (!studioLocalPlay) jumpInput.value = true;
        }
    }

    private void FixedUpdate()
    {
        if (!CanSimulate) return;

        Simulate();
        RecordFixedPose();
    }

    private void Simulate()
    {
        // ── Traversal motor owns all movement when active ──────────────────────
        // Always tick the release cooldown — it runs even when traversal is inactive.
        // If we only tick it inside Tick() (which requires IsActive), after Release()
        // sets State=None the timer freezes at > 0 and CheckLedge is blocked forever.
        traversalMotor.TickCooldowns();

        if (traversalMotor.IsActive)
        {
            swimMotor.Release();
            // Prevent wall-slide state bleeding into traversal frames
            if (isWallSliding) isWallSliding = false;

            traversalMotor.Tick(HasLocalInput ? ledgeMoveInput : moveInput.value, jumpFlag, dropFlag);
            jumpFlag = false;
            dropFlag = false;
            velocity = Vector3.zero;
            return;
        }

        Vector2 ropeInput=HasLocalInput?ledgeMoveInput:moveInput.value;
        Vector3 ropeForward=cameraForward.value;ropeForward.y=0;ropeForward.Normalize();
        if(HasLocalInput&&cameraTransform){ropeForward=cameraTransform.forward;ropeForward.y=0;ropeForward.Normalize();}
        Vector3 ropeDirection=ropeForward*ropeInput.y+Vector3.Cross(Vector3.up,ropeForward)*ropeInput.x;
        Vector3 ropeLaunch=Vector3.zero;
        if(ropeMotor.Tick(ropeInput,ropeDirection,velocity.y,jumpFlag,ref ropeLaunch))
        {
            swimMotor.Release();
            jumpFlag=false;dropFlag=false;jumpBufferTimer=0;isGrounded=false;isWallSliding=false;isJumping=false;
            velocity=Vector3.up*ropeLaunch.y;moveVelocity=new Vector3(ropeLaunch.x,0,ropeLaunch.z);
            return;
        }
        if (swimMotor.TickWaterfall(ropeDirection))
        {
            jumpFlag=false;dropFlag=false;jumpBufferTimer=0;isGrounded=false;isWallSliding=false;isJumping=false;
            velocity=Vector3.zero;moveVelocity=Vector3.zero;
            return;
        }
        bool wadingAtSurface = SurfaceWaterVolume.Find(transform.position, out float swimSurface)
            && transform.position.y < swimSurface && transform.position.y > swimSurface - 1.3f;
        if (swimMotor.IsActive || wadingAtSurface)
        {
            CheckWall();
            CheckLedge();
            // A swimmer's chest can already be below the thin deck's underside. Probe at
            // shoulder height and place the down-ray beyond the actual wall contact.
            if (!traversalMotor.IsActive && Physics.SphereCast(transform.position + Vector3.up * controller.height * .85f,
                controller.radius * .7f, transform.forward, out var swimWall, .9f, wallJumpLayers, QueryTriggerInteraction.Ignore)
                && (string.IsNullOrEmpty(wallJumpTag) || swimWall.collider.CompareTag(wallJumpTag)))
            {
                var above = swimWall.point - swimWall.normal * .25f;
                above.y = transform.position.y + controller.height + ledgeDetectionHeight;
                if (Physics.Raycast(above, Vector3.down, out var swimTop, controller.height + .5f, wallJumpLayers, QueryTriggerInteraction.Ignore)
                    && swimTop.point.y >= transform.position.y + minGrabHeight)
                    traversalMotor.GrabLedge(swimWall, swimTop);
            }
            if (traversalMotor.IsActive) { swimMotor.Release(); velocity=Vector3.zero; return; }
        }
        if (!traversalMotor.IsActive && swimMotor.Tick(ropeDirection))
        {
            jumpFlag=false;dropFlag=false;jumpBufferTimer=0;isGrounded=false;isWallSliding=false;isJumping=false;
            velocity=Vector3.zero;moveVelocity=Vector3.zero;
            return;
        }
        CheckGround();
        CheckWall();
        CheckLedge();
        CheckEdgeWalkOff(ropeInput);

        // Buffer the press: a jump hit just before touching down still fires on landing.
        if (jumpFlag) { jumpBufferTimer = jumpBufferTime; jumpFlag = false; }
        if (jumpBufferTimer > 0f)
        {
            if (HandleJump()) jumpBufferTimer = 0f;
            else jumpBufferTimer -= Time.fixedDeltaTime;
        }
        dropFlag = false;

        HandleMovement();
        ApplyGravity();

        if (trackingJump)
        {
            jumpPeakY = Mathf.Max(jumpPeakY, transform.position.y);
            if (velocity.y <= 0f) { lastJumpHeight = jumpPeakY - jumpTakeoffY; trackingJump = false; }
        }
    }

    // =========================================================================
    // RENDER INTERPOLATION
    // =========================================================================

    private void RecordFixedPose()
    {
        prevFixedPos = currFixedPos;
        prevFixedRot = currFixedRot;
        currFixedPos = transform.position;
        currFixedRot = transform.rotation;

        // First step, or a snap (spawn, respawn): don't draw a slide across the gap.
        if (!hasFixedPose || (currFixedPos - prevFixedPos).sqrMagnitude > TeleportDistance * TeleportDistance)
        {
            prevFixedPos = currFixedPos;
            prevFixedRot = currFixedRot;
            hasFixedPose = true;
        }
    }

    private void ApplyVisualPose()
    {
        Vector3 rootPos = transform.position;
        Quaternion rootRot = transform.rotation;
        Vector3 drawPos = rootPos;
        Quaternion drawRot = rootRot;

        // Only where this machine simulates; remote players are smoothed by NetworkTransform.
        // Skip if something moved the root outside FixedUpdate since the last step.
        if (interpolateVisuals && HasLocalInput && hasFixedPose && (rootPos - currFixedPos).sqrMagnitude < 1e-6f)
        {
            float t = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            drawPos = Vector3.Lerp(prevFixedPos, currFixedPos, t);
            drawRot = Quaternion.Slerp(prevFixedRot, currFixedRot, t);
        }

        Quaternion toLocal = Quaternion.Inverse(rootRot);
        Vector3 offset = toLocal * (drawPos - rootPos);
        Quaternion localRot = toLocal * drawRot;

        Transform model = transform.Find(CharacterModel.ModelChildName);
        if (model != null)
        {
            float sink = compensateSkinWidth ? controller.skinWidth : 0f;
            visualBaseY = drawPos.y - sink;
            UpdateFootFloor(model);
            model.localPosition = offset + Vector3.down * sink + toLocal * Vector3.up * (ledgeOffset + footLift);
            model.localRotation = localRot;
        }

        // The camera follows the drawn body, so the climb's quick root lift doesn't jolt it.
        if (cameraTarget != null)
            cameraTarget.localPosition = offset + localRot * cameraTargetLocalPos + toLocal * Vector3.up * ledgeOffset;

        SyncLocomotionPlayback(drawPos);
    }

    // Runs after the Animator, so the correction uses this frame's pose. Measured in Update it was a
    // frame late, and the fast start of a ledge clip showed as a pop.
    private void ApplyLedgeFitAfterAnimation()
    {
        Transform model = transform.Find(CharacterModel.ModelChildName);
        if (model == null) return;

        float before = ledgeOffset;
        UpdateLedgeFit(model, visualBaseY);
        Vector3 change = Vector3.up * (ledgeOffset - before);
        model.position += change;
        if (cameraTarget != null) cameraTarget.position += change;
    }

    // Climbing up: hands on the ledge first, then the feet onto the top, also through the blend out
    // to Idle (the clip's baked rise and the root's own lift don't line up on the shorter elves).
    // Measured from the pose itself, so it fits every character. Hanging needs no shift: the hang
    // position already comes from the hand reach (TraversalMotor.hangHandHeight).
    private void UpdateLedgeFit(Transform model, float modelBaseY)
    {
        float target = 0f;
        bool active = false;
        if (fitModelToLedge && CanSimulate)
        {
            var state = animator.GetCurrentAnimatorStateInfo(0);
            bool climbing = state.IsTag("LedgeClimb");
            // The blend in from the hang drops the body (and the hand IK lets go), so start holding
            // the hands as soon as the climb begins, not when the climb state becomes current.
            bool entering = !climbing && traversalMotor.State == TraversalMotor.TraversalState.Climb;
            var motorState = traversalMotor.State;
            bool arc = motorState == TraversalMotor.TraversalState.Shimmy
                    || motorState == TraversalMotor.TraversalState.CornerWrap
                    || motorState == TraversalMotor.TraversalState.Hop
                    || motorState == TraversalMotor.TraversalState.Drop
                    || motorState == TraversalMotor.TraversalState.HangUp;
            Transform lh = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform rh = animator.GetBoneTransform(HumanBodyBones.RightHand);

            // Remember where the hands sit while hanging still.
            if (motorState == TraversalMotor.TraversalState.LedgeHang && lh != null && rh != null
                && ledgeMoveHoldTimer <= 0f && !animator.IsInTransition(0) && Mathf.Abs(ledgeOffset) < 0.01f)
                hangHandRel = (lh.position.y + rh.position.y) * 0.5f - model.position.y;

            // Keep holding through the blend back to the hang. Not after a grab from the air: the air
            // pose's raised hands would pop the body. A timer, because the blend only starts a frame
            // or two after the move ends.
            const float holdAfterMove = 0.3f;
            if (arc) ledgeMoveHoldTimer = holdAfterMove;
            else if (motorState != TraversalMotor.TraversalState.LedgeHang) ledgeMoveHoldTimer = 0f;
            else ledgeMoveHoldTimer -= Time.deltaTime;

            if (ledgeMoveHoldTimer > 0f && lh != null && rh != null)
            {
                // The capsule already follows the arc from ledge to ledge. Each clip also has its own
                // body height, which popped the body (a drop first went 0.55 m UP, a shimmy lifted the
                // hands 0.35 m off the ledge). Holding the hands
                // at their hanging height above the capsule removes that, and is 0 at both ends.
                target = hangHandRel - ((lh.position.y + rh.position.y) * 0.5f - model.position.y);
                active = true;
            }
            else if (climbing || entering)
            {
                Transform lf = animator.GetBoneTransform(HumanBodyBones.LeftToes) ?? animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform rf = animator.GetBoneTransform(HumanBodyBones.RightToes) ?? animator.GetBoneTransform(HumanBodyBones.RightFoot);
                if (lh != null && rh != null && lf != null && rf != null)
                {
                    // Pose heights relative to the model origin (last evaluated frame).
                    float handRel = (lh.position.y + rh.position.y) * 0.5f - model.position.y;
                    float footRel = Mathf.Min(lf.position.y, rf.position.y) - model.position.y;
                    float ledgeY = traversalMotor.LedgeSurfaceY;
                    float handFit = ledgeY - ledgeHandGrip - handRel - modelBaseY;
                    float footFit = ledgeY - footRel - modelBaseY;
                    float w = entering ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.8f, state.normalizedTime));
                    if (climbing && animator.IsInTransition(0)) w = 1f; // blending out to Idle: feet on top
                    target = Mathf.Lerp(handFit, footFit, w);
                    active = true;
                }
            }
        }
        // Follow the target exactly while it applies (the climb's root lift is fast and any lag pops
        // the body; it starts at ~0 since the hang already holds the hands on the ledge). Only the
        // hand-over after the climb is eased.
        ledgeFitWeight = active ? 1f : Mathf.MoveTowards(ledgeFitWeight, 0f, Time.deltaTime / 0.15f);
        if (active) ledgeOffset = target * ledgeFitWeight;
        else ledgeOffset = Mathf.Lerp(ledgeOffset, 0f, 1f - Mathf.Exp(-Time.deltaTime * 15f));
    }

    // The capsule bottom is the floor: lift the model if the pose puts a foot below it. Only lifts,
    // so a correct clip is untouched; a big lift means the clip's import settings are wrong (see
    // Docs/ANIMATION_SYSTEM.md). Off during ledge moves, where UpdateLedgeFit places the body.
    private void UpdateFootFloor(Transform model)
    {
        float target = 0f;
        if (keepFeetAboveFloor && !traversalMotor.IsActive && ledgeFitWeight <= 0f)
        {
            Transform lf = animator.GetBoneTransform(HumanBodyBones.LeftToes) ?? animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rf = animator.GetBoneTransform(HumanBodyBones.RightToes) ?? animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (lf != null && rf != null)
            {
                // Lowest foot relative to the model origin (the floor) in the last evaluated pose.
                float footRel = Mathf.Min(lf.position.y, rf.position.y) - model.position.y;
                target = Mathf.Max(0f, -footRel);
            }
        }
        // Up at once (no frame inside the floor), down eased (no jitter).
        footLift = target > footLift ? target : Mathf.Lerp(footLift, target, 1f - Mathf.Exp(-Time.deltaTime * 15f));
        maxFootLift = Mathf.Max(maxFootLift, footLift);
        maxLedgeOffset = Mathf.Max(maxLedgeOffset, Mathf.Abs(ledgeOffset));
    }

    // Walk/run clips are in place, so the feet only stay planted when the clip plays at the speed
    // the body really moves. Measured from what is drawn, so it works for remote players too.
    // Sets animator.speed directly (not NetworkAnimator.speed), so every machine does its own.
    private void SyncLocomotionPlayback(Vector3 drawPos)
    {
        Vector3 d = drawPos - lastDrawPos; d.y = 0f;
        lastDrawPos = drawPos;
        if (Time.deltaTime <= 0f) return;
        float frameSpeed = d.magnitude / Time.deltaTime;
        if (frameSpeed > 20f) frameSpeed = groundSpeed; // teleport/spawn
        groundSpeed = Mathf.Lerp(groundSpeed, frameSpeed, 1f - Mathf.Exp(-Time.deltaTime * 15f));

        // TraversalMotor times its climb arcs through animator.speed.
        if (traversalMotor.IsActive || (ropeMotor&&ropeMotor.IsActive)) return;

        // The Walk state is a walk->run blend tree on Speed, so the clip's ground speed blends too.
        var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0)
                                               : animator.GetCurrentAnimatorStateInfo(0);
        if (state.shortNameHash != HashLocomotionState) { animator.speed = 1f; return; }
        float blend = Mathf.InverseLerp(walkSpeed, runSpeed, groundSpeed);
        float clipSpeed = Mathf.Lerp(walkClipSpeed, runClipSpeed, blend);
        float cap = maxClipSpeedup;
        if (groundSpeed > runSpeed)
        {
            float sprint = Mathf.InverseLerp(runSpeed, superSprintSpeed, groundSpeed);
            clipSpeed = Mathf.Lerp(runClipSpeed, sprintClipSpeed, sprint);
            cap = Mathf.Lerp(maxClipSpeedup, maxSprintClipSpeedup, sprint);
        }
        animator.speed = Mathf.Clamp(groundSpeed / clipSpeed, 0.5f, cap);
    }

    // =========================================================================
    // JUMP DISPATCH
    // =========================================================================

    private bool HandleJump()
    {
        if (traversalMotor.IsActive) return false;

        if (enableWallJump && isWallSliding) { PerformWallJump(); return true; }

        bool canJump = isGrounded || (Time.time - lastGroundedTime <= coyoteTime);
        if (!canJump || isJumping) return false;

        velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        isJumping = true;
        isGrounded = false;
        lastGroundedTime = -coyoteTime; // no second coyote jump
        jumpAnimHoldTimer = JumpAnimHoldDuration;
        jumpCanCut = true;
        PlayJumpStart();
        StartJumpMeasure();
        return true;
    }

    private void LateUpdate()
    {
        UpdateAnimator();
        ApplyLedgeFitAfterAnimation();
    }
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
        // The probes reach below the feet; while rising they would still see the ground just left.
        isGrounded = (cg || rg || sg) && velocity.y <= 0.1f;

        if (!isGrounded) airTime += Time.fixedDeltaTime;

        if (isGrounded)
        {
            // A long fall plays the landing clip; a hop blends straight back into the run.
            if (!wasGrounded) { hardLanding = airTime >= landingClipMinAirTime; landedTime = Time.time; }
            airTime = 0f;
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
        if (hit) wallJumpLockTimer = 0f;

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
        jumpCanCut = false; // always the full height, a tap must climb as well as a hold

        Vector3 away = wallNormal; away.y = 0f;
        if (wallJumpPushSpeed > 0f && away.sqrMagnitude > 0.01f)
        {
            wallJumpPushDir = away.normalized;
            moveVelocity = wallJumpPushDir * wallJumpPushSpeed;
            wallJumpLockTimer = wallJumpSteerLock;
            transform.rotation = Quaternion.LookRotation(wallJumpPushDir); // the wall check looks forward
        }

        PlayJumpStart();
        StartJumpMeasure();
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
        if (wallContinuesAbove)
        {
            if (traversalMotor.TryGrabAtHands(wallHit)) { isWallSliding = false; isGrounded = false; }
            return;
        }

        Vector3 ledgeCheckOrigin = topCheckOrigin + transform.forward * ledgeGrabDistance;
        float castDown = controller.height + ledgeDetectionHeight + 0.5f;

        if (Physics.Raycast(ledgeCheckOrigin, Vector3.down, out RaycastHit ledgeHit, castDown, wallJumpLayers)
            && ledgeHit.point.y >= transform.position.y + minGrabHeight)
        {
            isWallSliding = false;
            isGrounded = false;
            traversalMotor.GrabLedge(wallHit, ledgeHit);
        }
    }

    private void CheckEdgeWalkOff(Vector2 input)
    {
        if (!enableLedgeClimb || !isGrounded || traversalMotor.IsActive || isWallSliding
            || traversalMotor.IsInReleaseCooldown) return;
        if (runInput.value) return;
        if (input.sqrMagnitude < 0.1f) return;

        float edgeDist = controller.radius + 0.25f;
        Vector3 ahead = transform.position + transform.forward * edgeDist + Vector3.up * 0.1f;
        // Ground close below the edge: just step down, don't hang (hanging there put the feet in the floor).
        if (Physics.Raycast(ahead, Vector3.down, minHangDrop, groundMask)) return;

        Vector3 footOrigin = transform.position + Vector3.up * 0.08f;
        Vector3 footDir = (transform.forward + Vector3.down * 0.2f).normalized;

        if (!Physics.Raycast(footOrigin, footDir, out RaycastHit edgeWall,
                edgeDist + 0.3f, wallJumpLayers, QueryTriggerInteraction.Ignore)) return;
        if (!string.IsNullOrEmpty(wallJumpTag) && !edgeWall.collider.CompareTag(wallJumpTag)) return;

        if (!Physics.Raycast(transform.position + Vector3.up * 0.15f, Vector3.down,
                out RaycastHit topSurf, 0.3f, groundMask, QueryTriggerInteraction.Ignore)) return;
        // Walking off a platform can catch its lip. Sliding off a pitched roof should fall.
        if (topSurf.normal.y < .94f) return;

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
        if (!CanSimulate) return;
        if (traversalMotor.IsActive || (ropeMotor&&ropeMotor.IsActive)) return;
    }

    private void OnAnimatorIK(int layerIndex)
    {
        SteadyHead();

        if (!CanSimulate) return;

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

    // The big chibi head turns the run cycle's small neck nods into a visible bobble. A look-at
    // straight ahead at the head's own height keeps it level; the body still bounces underneath.
    private void SteadyHead()
    {
        bool onFeet = animator.GetCurrentAnimatorStateInfo(0).shortNameHash == HashLocomotionState;
        headWeight = Mathf.MoveTowards(headWeight, onFeet ? headSteadyWeight : 0f, Time.deltaTime * 4f);
        if (headWeight <= 0f) return;

        Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
        if (head == null) return;
        Vector3 forward = transform.forward; forward.y = 0f;
        animator.SetLookAtWeight(headWeight, 0f, 1f, 0f, 0.5f);
        animator.SetLookAtPosition(head.position + forward.normalized * 10f);
    }

    // =========================================================================
    // MOVEMENT
    // =========================================================================

    // Steers moveVelocity towards the input; ApplyGravity does the actual Move.
    private void HandleMovement()
    {
        Vector2 input = studioLocalPlay ? ledgeMoveInput : moveInput.value;
        Vector3 dir = Vector3.zero;
        if (input.sqrMagnitude >= 0.01f) dir = InputDirection(input);

        bool run = studioLocalPlay ? studioRun : runInput.value;
        bool sprint = studioLocalPlay ? superSprintOn : superSprintInput.value;
        float speed = !run ? walkSpeed : sprint ? superSprintSpeed : runSpeed;

        if (wallJumpLockTimer > 0f)
        {
            wallJumpLockTimer = isGrounded ? 0f : wallJumpLockTimer - Time.fixedDeltaTime;
            Vector3 side = Vector3.ProjectOnPlane(dir, wallJumpPushDir);
            Vector3 pushed = wallJumpPushDir * wallJumpPushSpeed + side * speed;
            moveVelocity = Vector3.MoveTowards(moveVelocity, pushed, airAcceleration * Time.fixedDeltaTime);
            return;
        }

        if (isWallSliding) { speed *= 0.25f; dir = Vector3.ProjectOnPlane(dir, wallNormal); }

        Vector3 targetVelocity = dir * speed;
        float accel;
        if (!isGrounded) accel = airAcceleration;
        else if (Vector3.Dot(targetVelocity, moveVelocity) <= 0f || targetVelocity.sqrMagnitude < moveVelocity.sqrMagnitude)
            accel = groundDeceleration;
        else accel = groundAcceleration;
        moveVelocity = Vector3.MoveTowards(moveVelocity, targetVelocity, accel * Time.fixedDeltaTime);

        if (dir != Vector3.zero && !isWallSliding)
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(dir), rotationSpeed * Time.fixedDeltaTime);
    }

    private Vector3 InputDirection(Vector2 input)
    {
        Vector3 dir;
        if (useCameraRelativeMovement)
        {
            Vector3 fwd, rgt;
            if (HasLocalInput && cameraTransform != null)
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
        return dir;
    }

    private void ApplyGravity()
    {
        if (traversalMotor.IsActive || isMushroomBouncing) { velocity = Vector3.zero; moveVelocity = Vector3.zero; return; }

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
            else
            {
                float g = gravity;
                if (velocity.y < 0f) g *= fallGravityMultiplier;
                else if (jumpCanCut && !(HasLocalInput ? jumpHeld : jumpHeldInput.value)) g *= jumpReleaseGravityMultiplier;
                velocity.y = Mathf.Max(velocity.y + g * Time.fixedDeltaTime, -maxFallSpeed);
            }
        }

        Vector3 start = transform.position;
        CollisionFlags flags = controller.Move((moveVelocity + Vector3.up * velocity.y) * Time.fixedDeltaTime);
        if ((flags & CollisionFlags.Above) != 0)
        {
            if (isJumping) isJumping = false;
            if (velocity.y > 0) velocity.y = 0;
        }

        // Walls and slopes eat speed: carry on from what was really moved, not what was asked for.
        Vector3 moved = transform.position - start; moved.y = 0f;
        float movedSpeed = moved.magnitude / Time.fixedDeltaTime;
        if (movedSpeed < moveVelocity.magnitude) moveVelocity = moveVelocity.normalized * movedSpeed;

        SnapToGround();
    }

    // Running down a slope or off a small step leaves the capsule a few cm in the air for a frame;
    // pull it back down if there's walkable ground just below and we didn't jump.
    private void SnapToGround()
    {
        if (!isGrounded || isJumping || velocity.y > 0f || controller.isGrounded) return;

        Vector3 origin = transform.position + Vector3.up * (controller.radius + controller.skinWidth);
        if (!Physics.SphereCast(origin, controller.radius * 0.95f, Vector3.down, out RaycastHit hit,
                groundSnapDistance + controller.skinWidth, groundMask, QueryTriggerInteraction.Ignore)) return;
        if (Vector3.Angle(hit.normal, Vector3.up) > controller.slopeLimit) return;

        controller.Move(Vector3.down * hit.distance);
    }

    // =========================================================================
    // ANIMATOR
    // =========================================================================

    private void UpdateAnimator()
    {
        // NetworkAnimator (owner-auth) carries these to everyone else; writing them on a remote
        // copy would fight the synced values.
        if (!HasLocalInput) return;

        float speed = moveVelocity.magnitude;
        animator.SetFloat(HashSpeed, speed, 0.05f, Time.deltaTime);
        animator.SetBool(HashIsGrounded, isGrounded);
        animator.SetBool(HashIsRunning, speed > (walkSpeed + runSpeed) * 0.5f);
        animator.SetBool(HashIsWallSliding, isWallSliding);
        // Only around the moment of landing, so it never blocks AnyState -> Idle for long.
        animator.SetBool(HashHardLanding, hardLanding && Time.time - landedTime < HardLandingFlagDuration);

        // During traversal arcs (HangUp, Drop, Hop) IsLedgeHanging is cleared so the
        // AnyState → Ledge Hang transition doesn't yank the animator back to idle hang.
        // But clearing it would let AnyState → Jump Falling fire (requires VelocityY < -1
        // AND IsLedgeHanging = false). Override VelocityY to 0 during traversal so that
        // transition stays blocked. velocity.y is stale during traversal anyway.
        animator.SetFloat(HashVelocityY, IsTraversing ? 0f : velocity.y);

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

    private void PlayJumpStart()
    {
        if (netAnimator && netAnimator.isSpawned) netAnimator.CrossFadeInFixedTime(HashJumpStart, 0.08f, 0);
        else animator.CrossFadeInFixedTime(HashJumpStart, 0.08f, 0);
    }

    // Bounce pads fire for every player on every machine; only the owner moves.
    public void StartMushroomBounce() { if (isSpawned && !CanSimulate) return; isMushroomBouncing = true; velocity.y = 0f; isJumping = false; }
    public void ApplyMushroomMovement(float delta, bool _) { if (isMushroomBouncing && (!isSpawned || CanSimulate)) controller.Move(Vector3.up * delta); }
    public void SetBounceVelocity(float force)
    {
        if (isSpawned && !CanSimulate) return;
        isMushroomBouncing = false;
        // Pad forces were set for gravity -30; this keeps every pad at the height it was tuned for.
        velocity.y = force * Mathf.Sqrt(gravity / -30f);
        isJumping = true;
        jumpAnimHoldTimer = JumpAnimHoldDuration;
        lastGroundedTime = -coyoteTime;
        jumpCanCut = false;
        PlayJumpStart();
        StartJumpMeasure();
    }

    private void StartJumpMeasure()
    {
        jumpTakeoffY = jumpPeakY = transform.position.y;
        trackingJump = true;
    }

    // =========================================================================
    // ANIMATION HUD (F2) — numbers to report instead of "it looks off"
    // =========================================================================

    private void OnGUI()
    {
        if (!isOwner || !showAnimationHud) return;

        var sb = new System.Text.StringBuilder("ANIMATION HUD   F2 hide, F3 reset max\n");
        var state = animator.GetCurrentAnimatorStateInfo(0);
        sb.Append($"State t={state.normalizedTime:F2}{(animator.IsInTransition(0) ? "  (blending)" : "")}  clips: ");
        foreach (var c in animator.GetCurrentAnimatorClipInfo(0))
            if (c.weight > 0.05f) sb.Append($"{c.clip.name} {c.weight:F1}  ");
        sb.Append('\n');
        sb.Append($"Traversal: {traversalMotor.State}   Grounded: {isGrounded}   VelY: {velocity.y:+0.0;-0.0}\n");
        sb.Append($"Jump: full {jumpHeight:F2} m, last apex {lastJumpHeight:F2} m (tap is lower)\n");
        sb.Append($"Feet lifted off floor: {footLift:F2} m (max {maxFootLift:F2})   should stay ~0\n");
        sb.Append($"Ledge fit offset: {ledgeOffset:+0.00;-0.00} m (max {maxLedgeOffset:F2})\n");
        sb.Append($"Last ledge refused: {traversalMotor.LastLedgeRejection}");

        GUI.color = new Color(0f, 0f, 0f, 0.75f);
        GUI.Box(new Rect(Screen.width - 470, 10, 460, 130), "");
        GUI.color = Color.white;
        GUI.Label(new Rect(Screen.width - 462, 14, 450, 126), sb.ToString());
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
