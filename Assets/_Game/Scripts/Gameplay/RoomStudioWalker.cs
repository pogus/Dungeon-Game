#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;
using System.IO;

/// <summary>Connects the Studio camera and records traversal for the game player.</summary>
[RequireComponent(typeof(PlayerController))]
public sealed class RoomStudioWalker : MonoBehaviour
{
    private Vector3 start, previous;
    private float distance;
    private bool started;
    [SerializeField] private string reportPath;

    public void SetReportPath(string path) => reportPath = path;

    private void Start()
    {
        start = previous = transform.position;
        started = true;
        var follow = Camera.main.GetComponent<CameraFollow>();
        follow.SetTarget(transform.Find("CameraTarget") ?? transform);
        follow.SnapBehind(transform.eulerAngles.y);
    }

    private void Update()
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        if (Mouse.current?.leftButton.wasPressedThisFrame == true)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        distance += Vector3.ProjectOnPlane(transform.position - previous, Vector3.up).magnitude;
        previous = transform.position;
    }

    private void OnDisable()
    {
        if (!started || string.IsNullOrEmpty(reportPath)) return;
        try
        {
            File.WriteAllText(reportPath, $"Game player traveled {distance:F2} m horizontally. Start {start:F2}, end {transform.position:F2}.");
        }
        catch (IOException error) { Debug.LogWarning(error.Message); }
    }
}
#endif

