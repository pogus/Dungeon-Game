using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Local-player interaction: press E near an <see cref="IInteractable"/> you are facing and it fires.
/// Created automatically after the scene loads (no scene edit needed). Uses the new Input System like
/// PlayerController does. Interactables only register with the static list; nothing is searched per frame
/// except the owned player, which is re-found twice a second.
/// </summary>
public class DoorInteractor : MonoBehaviour
{
    private static readonly List<IInteractable> all = new List<IInteractable>();
    public static void Register(IInteractable i) { if (!all.Contains(i)) all.Add(i); }
    public static void Unregister(IInteractable i) { all.Remove(i); }

    [SerializeField, Range(-1f, 1f)] private float minFacingDot = 0.3f;

    private Transform player;
    private float nextPlayerSearch;
    private IInteractable current;
    private GUIStyle style;

    /// <summary>The interactable the prompt is currently shown for (editor/test readout).</summary>
    public IInteractable Current => current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (FindFirstObjectByType<DoorInteractor>() != null) return;
        var go = new GameObject("DoorInteractor");
        DontDestroyOnLoad(go);
        go.AddComponent<DoorInteractor>();
    }

    private void Update()
    {
        current = null;
        if (all.Count == 0 || Time.timeScale <= 0f) return;
        // Local pause only (PauseMenuController.GameIsPaused is per-client and never touches timeScale):
        // no prompt and no E while this player is in the pause/options menu. Other players are unaffected.
        if (PauseMenuController.GameIsPaused) return;

        var cam = Camera.main;
        if (Time.unscaledTime >= nextPlayerSearch)
        {
            nextPlayerSearch = Time.unscaledTime + 0.5f;
            player = null;
            foreach (var pc in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
                if (pc.CanDriveLocalInteractions) { player = pc.transform; break; }
        }

        // Offline / editor test with no spawned player: measure from the camera.
        Vector3 origin = player != null ? player.position : (cam != null ? cam.transform.position : Vector3.zero);
        if (player == null && cam == null) return;
        Vector3 facing = cam != null ? cam.transform.forward : player.forward;
        facing.y = 0f;
        if (facing.sqrMagnitude < 1e-4f) return;
        facing.Normalize();

        float bestDist = float.MaxValue;
        foreach (var i in all)
        {
            if (i is GeneratedRoomDoor door && !door.CanReach(origin)) continue;
            Vector3 to = i.InteractPoint - origin;
            if (Mathf.Abs(to.y) > 3f) continue;
            to.y = 0f;
            float d = to.magnitude;
            if (d > i.InteractRange || d >= bestDist) continue;
            if (d > 0.6f && Vector3.Dot(facing, to / d) < minFacingDot) continue;
            bestDist = d;
            current = i;
        }

        if (current != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            current.Interact();
    }

    private void OnGUI()
    {
        if (current == null) return;
        if (style == null)
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 26, fontStyle = FontStyle.Bold };
        var rect = new Rect(0, Screen.height * 0.68f, Screen.width, 50);
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), current.Prompt, style);
        style.normal.textColor = Color.white;
        GUI.Label(rect, current.Prompt, style);
    }
}
