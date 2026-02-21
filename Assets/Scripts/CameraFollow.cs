using UnityEngine;
using PurrNet;

public class CameraFollow : MonoBehaviour
{
    [Header("Camera Settings")]
    [SerializeField] private Vector3 offset = new Vector3(0f, 5f, -7f);
    [SerializeField] private float smoothSpeed = 10f;
    [SerializeField] private float lookAtHeight = 1.5f;

    [Header("Rotation Settings")]
    [SerializeField] private bool allowRotation = true;
    [SerializeField] private float rotationSpeed = 5f;

    private Transform target;
    private Vector3 currentVelocity;

    private void Start()
    {
        FindLocalPlayerTarget();
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            FindLocalPlayerTarget();
            return;
        }

        Vector3 desiredPosition = target.position + offset;
        Vector3 smoothedPosition = Vector3.SmoothDamp(transform.position, desiredPosition, ref currentVelocity, 1f / smoothSpeed);
        transform.position = smoothedPosition;

        Vector3 lookAtPosition = target.position + Vector3.up * lookAtHeight;
        
        if (allowRotation)
        {
            Quaternion targetRotation = Quaternion.LookRotation(lookAtPosition - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }
        else
        {
            transform.LookAt(lookAtPosition);
        }
    }

    private void FindLocalPlayerTarget()
    {
        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        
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
    }
}
