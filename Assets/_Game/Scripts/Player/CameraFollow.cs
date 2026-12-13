using UnityEngine;
using UnityEngine.InputSystem;
using PurrNet;

public class CameraFollow : MonoBehaviour
{
    [Header("Target Settings")]
    [SerializeField] private float lookAtHeight = 1.5f;
    
    [Header("Camera Distance")]
    [SerializeField] private float defaultDistance = 7f;
    [SerializeField] private float minDistance = 2f;
    [SerializeField] private float maxDistance = 12f;
    [SerializeField] private float zoomSpeed = 10f;
    [SerializeField] private float zoomSmoothTime = 0.1f;
    
    [Header("Camera Rotation")]
    [SerializeField] private float mouseSensitivityX = 3f;
    [SerializeField] private float mouseSensitivityY = 3f;
    [SerializeField] private float minVerticalAngle = -20f;
    [SerializeField] private float maxVerticalAngle = 70f;
    [SerializeField] private bool invertY = false;
    
    [Header("Camera Smoothing")]
    [SerializeField] private float positionSmoothTime = 0.2f;
    [SerializeField] private float verticalSmoothTime = 0.35f;
    [SerializeField] private float rotationSmoothing = 1f;
    [Tooltip("Maximum speed (m/s) the camera can move vertically. " +
             "Caps sudden Y snaps (e.g. ledge climb) so the camera rises smoothly " +
             "rather than lurching. Set higher if camera lags too much during jumps.")]
    [SerializeField] private float maxVerticalSpeed = 6f;
    [Tooltip("While the player is in the air the camera height stays put until they rise this far above " +
             "where they left the ground, so small hops don't bob the camera. Follows normally on the " +
             "ground, on ledges, and when falling below the take-off height.")]
    [SerializeField] private float airDeadZone = 1.0f;
    
    [Header("Collision Detection")]
    [SerializeField] private float collisionRadius = 0.3f;
    [SerializeField] private float collisionBuffer = 0.2f;
    [SerializeField] private LayerMask collisionLayers = ~0;

    private Transform target;
    private float currentDistance;
    private float targetDistance;
    private float rotationX = 0f;
    private float rotationY = 0f;
    private Vector3 positionVelocity;
    private float zoomVelocity;
    private PlayerController player;
    private Camera viewCamera;
    private float anchorY;        // height the camera wants to follow (dead zone applied)
    private float followY;        // smoothed anchorY - used for BOTH position and look-at
    private float followYVelocity;
    private bool followInit;

    // Editor play-test hook: scripted runs must not be steered by the mouse.
    public static bool TestLockLook;
    public void TestSetLook(float yaw, float pitch) { rotationY = yaw; rotationX = pitch; }

    private bool snapNext;
#if UNITY_EDITOR
    public void ConfigureStudioDistance(float distance)
    {
        defaultDistance = distance;
        minDistance = .35f;
        lookAtHeight = 0f;
    }
#endif
    /// <summary>
    /// Level travel: the next frame places the camera behind the target at once (no smoothing across a 1 km
    /// teleport), looking along <paramref name="yaw"/>.
    /// </summary>
    public void SnapBehind(float yaw, float pitch = 12f)
    {
        rotationY = yaw; rotationX = pitch;
        snapNext = true;
        followInit = false;
        positionVelocity = Vector3.zero;
        followYVelocity = 0f;
    }

    private void Start()
    {
        viewCamera = GetComponent<Camera>();
        // Echo Realms per-room sky/ambient/fog for this view; it does nothing outside an Echo room's camera volume.
        if (viewCamera && !TryGetComponent<Shirel.EchoRealms.EchoCameraLook>(out _))
            gameObject.AddComponent<Shirel.EchoRealms.EchoCameraLook>();
        currentDistance = defaultDistance;
        targetDistance = defaultDistance;
        
        // Lock and hide cursor
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        
        FindLocalPlayerTarget();
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            FindLocalPlayerTarget();
            return;
        }

        if (!TestLockLook)
        {
            HandleMouseInput();
            HandleZoomInput();
        }
        bool revealPlayer = PurrLobby.TempleLoadingCurtain.IsWaitingForPlayer(gameObject.scene)
            && player != null && player.isSpawned && player.isOwner
            && player.TryGetComponent<PlayerCharacter>(out var character)
            && !string.IsNullOrEmpty(character.CharacterId)
            && character.transform.Find(CharacterModel.ModelChildName) != null;
        if (revealPlayer) snapNext = true;
        UpdateCameraPosition();
        if (revealPlayer) PurrLobby.TempleLoadingCurtain.LocalPlayerReady(gameObject.scene);
    }

    private void HandleMouseInput()
    {
        if (Mouse.current == null)
            return;

        // Get mouse delta (raw pixel movement)
        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        
        // Apply sensitivity (much more direct control)
        float mouseX = mouseDelta.x * mouseSensitivityX * 0.1f;
        float mouseY = mouseDelta.y * mouseSensitivityY * 0.1f;
        
        // Invert Y if needed
        if (invertY)
            mouseY = -mouseY;
        
        // Update rotation directly (no Time.deltaTime needed for mouse delta)
        rotationX -= mouseY;
        rotationY += mouseX;
        
        // Clamp vertical rotation
        rotationX = Mathf.Clamp(rotationX, minVerticalAngle, maxVerticalAngle);
    }

    private void HandleZoomInput()
    {
        if (Mouse.current == null)
            return;

        // Mouse scroll wheel zoom (faster response)
        float scroll = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.1f)
        {
            targetDistance -= scroll * zoomSpeed * 0.1f;
            targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
        }
    }

    private void UpdateCameraPosition()
    {
        // Calculate desired rotation
        Quaternion desiredRotation = Quaternion.Euler(rotationX, rotationY, 0f);
        
        // Apply rotation smoothing (very light smoothing for responsive feel)
        if (rotationSmoothing > 0.01f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, rotationSmoothing * 60f * Time.deltaTime);
        }
        else
        {
            transform.rotation = desiredRotation;
        }
        
        // One smoothed follow height for both where the camera sits and where it looks. Looking
        // at the live position while the position lagged made the view nod on every small hop.
        UpdateFollowHeight();
        Vector3 lookAtPosition = new Vector3(target.position.x, followY, target.position.z) + Vector3.up * lookAtHeight;
        Vector3 cameraDirection = transform.rotation * Vector3.back;
        
        // Smooth zoom distance
        currentDistance = Mathf.SmoothDamp(currentDistance, targetDistance, ref zoomVelocity, zoomSmoothTime);
        
        // Where the camera wants to be, then pull it in if something is between it and the player.
        // The check starts at the player's live head, not the smoothed look-at point: that point
        // lags below the player on a climb, can sit inside the ledge, and a cast that starts inside
        // a collider ignores it - the camera briefly clipped through walls.
        Vector3 desiredPosition = lookAtPosition + cameraDirection * currentDistance;
        Vector3 head = target.position + Vector3.up * lookAtHeight;
        desiredPosition = ConstrainPosition(head, desiredPosition);
        
        // Split into horizontal and vertical components for separate smoothing
        Vector3 currentPos = transform.position;
        
        // Smooth horizontal position (following player)
        Vector3 smoothedHorizontal = Vector3.SmoothDamp(
            new Vector3(currentPos.x, 0, currentPos.z),
            new Vector3(desiredPosition.x, 0, desiredPosition.z),
            ref positionVelocity,
            positionSmoothTime
        );
        
        // Vertical is already smoothed through followY (verticalSmoothTime + maxVerticalSpeed).
        Vector3 smoothedPosition = new Vector3(smoothedHorizontal.x, desiredPosition.y, smoothedHorizontal.z);
        Vector3 safePosition = ConstrainPosition(head, smoothedPosition);
        if (safePosition != smoothedPosition) positionVelocity = Vector3.zero;
        transform.position = safePosition;
        if (snapNext)
        {
            snapNext = false;
            transform.position = desiredPosition;
            positionVelocity = Vector3.zero;
        }
        
        // Always look at target
        transform.LookAt(lookAtPosition);
    }

    private void UpdateFollowHeight()
    {
        float y = target.position.y;
        if (!followInit) { anchorY = followY = y; followInit = true; }

        bool airborne = player != null && !player.IsGrounded && !player.IsTraversing;
        if (!airborne) anchorY = y;
        else if (y > anchorY + airDeadZone) anchorY = y - airDeadZone;  // high jump: follow above the dead zone
        else if (y < anchorY) anchorY = y;                               // falling below take-off: follow down

        followY = Mathf.SmoothDamp(followY, anchorY, ref followYVelocity, verticalSmoothTime, maxVerticalSpeed);
    }

    private Vector3 ConstrainPosition(Vector3 origin, Vector3 position)
    {
        Vector3 offset = position - origin;
        float distance = offset.magnitude;
        if (distance < .001f) return position;
        Vector3 direction = offset / distance;
        float clearance = collisionRadius;
        if (viewCamera != null)
        {
            float halfHeight = viewCamera.nearClipPlane * Mathf.Tan(viewCamera.fieldOfView * Mathf.Deg2Rad * .5f);
            clearance = Mathf.Max(clearance, halfHeight * Mathf.Sqrt(1f + viewCamera.aspect * viewCamera.aspect));
        }

        if (NearestWall(Physics.SphereCastNonAlloc(origin, clearance, direction, castHits, distance, collisionLayers, QueryTriggerInteraction.Ignore), out var hit))
            distance = Mathf.Max(0f, hit.distance - collisionBuffer);
        // The sphere can start overlapping a nearby wall even when the pivot itself is clear.
        if (NearestWall(Physics.RaycastNonAlloc(origin, direction, castHits, distance, collisionLayers, QueryTriggerInteraction.Ignore), out hit))
            distance = Mathf.Max(0f, hit.distance - clearance - collisionBuffer);
        return origin + direction * distance;
    }

    private readonly RaycastHit[] castHits = new RaycastHit[64];

    // Nearest hit that is level geometry. Players are not walls; hits at distance 0 are colliders the cast
    // started inside, which the single-hit casts ignored too.
    private bool NearestWall(int count, out RaycastHit nearest)
    {
        nearest = default;
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var h = castHits[i];
            if (h.distance <= 0f || h.distance >= best || h.collider.GetComponentInParent<PlayerController>()) continue;
            best = h.distance;
            nearest = h;
        }
        return best < float.MaxValue;
    }

    private void FindLocalPlayerTarget()
    {
        PlayerController[] players = FindObjectsByType<PlayerController>();
        
        foreach (var player in players)
        {
            if (player.isOwner)
            {
                Transform cameraTarget = player.transform.Find("CameraTarget");
                if (cameraTarget != null)
                {
                    SetTarget(cameraTarget);
                    return;
                }
                
                SetTarget(player.transform);
                return;
            }
        }
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        player = target != null ? target.GetComponentInParent<PlayerController>() : null;
        followInit = false;
        
        if (target != null)
        {
            // Initialize rotation to look at target from behind
            Vector3 direction = target.position - transform.position;
            if (direction.sqrMagnitude > 0.01f)
            {
                rotationY = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                rotationX = Mathf.Asin(-direction.normalized.y) * Mathf.Rad2Deg;
            }
        }
    }
    
    private void OnDrawGizmosSelected()
    {
        if (target == null) return;
        
        // Draw collision sphere
        Gizmos.color = Color.yellow;
        Vector3 lookAtPosition = target.position + Vector3.up * lookAtHeight;
        Gizmos.DrawWireSphere(transform.position, collisionRadius);
        
        // Draw line to target
        Gizmos.color = Color.green;
        Gizmos.DrawLine(transform.position, lookAtPosition);
    }
}
