using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using PurrNet;

/// <summary>
/// Scene-level pause menu controller. Place this on a scene GameObject (NOT on the player prefab).
/// Finds the local player at runtime via PurrNet isOwner. Uses Keyboard.current from
/// the new Input System so it never conflicts with the EventSystem.
/// </summary>
public class PauseMenuController : MonoBehaviour
{
    [Header("UI")]
    [Tooltip("Assign the pause menu panel that is shown/hidden.")]
    public GameObject pauseMenuUI;

    [Header("Scene")]
    [SerializeField] private string mainMenuSceneName = "LobbySample";

    [Header("Options Menu")]
    [SerializeField] private OptionsMenuController optionsMenu;

    public static bool GameIsPaused = false;

    private PlayerController localPlayerController;
    private CameraFollow cameraFollow;
    private Animator localAnimator;

    private bool wasPlayerControllerEnabled;

    private static readonly int AnimSpeed = Animator.StringToHash("Speed");

    private void Start()
    {
        if (pauseMenuUI != null)
            pauseMenuUI.SetActive(false);

        cameraFollow = FindFirstObjectByType<CameraFollow>();
        if (cameraFollow == null)
            Debug.LogWarning("[PauseMenu] CameraFollow not found in scene.");
    }

    private void Update()
    {
        // Let OptionsMenuController handle ESC while options are open
        if (optionsMenu != null && optionsMenu.gameObject.activeSelf)
            return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (GameIsPaused)
                ResumeGame();
            else
                PauseGame();
        }
    }

    /// <summary>
    /// Finds the local player (PurrNet owner) at the moment of pausing.
    /// </summary>
    private void FindLocalPlayer()
    {
        if (localPlayerController != null)
            return;

        var allControllers = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (var controller in allControllers)
        {
            if (controller.isOwner)
            {
                localPlayerController = controller;
                localAnimator = controller.GetComponent<Animator>();
                Debug.Log($"[PauseMenu] Linked to local player: {controller.name}");
                return;
            }
        }

        Debug.LogWarning("[PauseMenu] No local player (owner) found yet.");
    }

    /// <summary>Opens the pause menu and disables player controls.</summary>
    public void PauseGame()
    {
        FindLocalPlayer();

        if (pauseMenuUI != null)
            pauseMenuUI.SetActive(true);

        GameIsPaused = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (localPlayerController != null)
        {
            wasPlayerControllerEnabled = localPlayerController.enabled;
            localPlayerController.enabled = false;
        }

        if (localAnimator != null)
            localAnimator.SetFloat(AnimSpeed, 0f);

        if (cameraFollow != null)
            cameraFollow.enabled = false;
    }

    /// <summary>Closes the pause menu and restores player controls.</summary>
    public void ResumeGame()
    {
        if (pauseMenuUI != null)
            pauseMenuUI.SetActive(false);

        GameIsPaused = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (localPlayerController != null)
            localPlayerController.enabled = wasPlayerControllerEnabled;

        if (cameraFollow != null)
            cameraFollow.enabled = true;
    }

    /// <summary>Returns to the main menu scene.</summary>
    public void GoToMainMenu()
    {
        GameIsPaused = false;
        SceneManager.LoadScene(mainMenuSceneName);
    }

    /// <summary>Quits the application.</summary>
    public void ExitGame()
    {
        #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
        #else
        Application.Quit();
        #endif
    }

    /// <summary>Opens the options panel and hides the pause panel.</summary>
    public void OpenOptions()
    {
        if (pauseMenuUI != null)
            pauseMenuUI.SetActive(false);

        if (optionsMenu != null)
            optionsMenu.Open(this);
        else
            Debug.LogWarning("[PauseMenu] OptionsMenuController not assigned.");
    }

    /// <summary>Restores the pause panel. Called by OptionsMenuController on Back.</summary>
    public void ShowPausePanel()
    {
        if (pauseMenuUI != null)
            pauseMenuUI.SetActive(true);
    }
}
