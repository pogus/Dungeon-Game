using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PurrNet;

public class PauseMenuController : NetworkBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject pauseMenuPanel;
    
    [Header("Settings")]
    [SerializeField] private bool pauseGameTimeScale = false;
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    
    private bool isPaused = false;
    private PlayerInput playerInput;
    private PlayerController playerController;
    private CameraFollow cameraFollow;
    private Animator animator;
    
    private static readonly int Speed = Animator.StringToHash("Speed");

    private void Awake()
    {
        if (pauseMenuPanel != null)
        {
            pauseMenuPanel.SetActive(false);
        }
        
        playerInput = GetComponent<PlayerInput>();
        playerController = GetComponent<PlayerController>();
        animator = GetComponent<Animator>();
        
        cameraFollow = FindObjectOfType<CameraFollow>();
        if (cameraFollow == null)
        {
            Debug.LogWarning("CameraFollow script not found in scene");
        }
        
        if (playerInput != null)
        {
            var pauseAction = playerInput.actions.FindAction("Pause");
            if (pauseAction != null)
            {
                pauseAction.performed += OnPause;
                Debug.Log("Pause action subscribed successfully");
            }
            else
            {
                Debug.LogWarning("Pause action not found in Player Input actions");
            }
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        
        if (playerInput != null)
        {
            var pauseAction = playerInput.actions.FindAction("Pause");
            if (pauseAction != null)
            {
                pauseAction.performed -= OnPause;
            }
        }
    }

    protected override void OnSpawned(bool asServer)
    {
        base.OnSpawned(asServer);
        
        if (!isOwner && pauseMenuPanel != null)
        {
            Debug.Log("Player spawned as non-owner - disabling pause menu");
            pauseMenuPanel.SetActive(false);
        }
    }

    public void OnPause(InputAction.CallbackContext context)
    {
        if (!isOwner)
            return;
            
        if (context.performed)
        {
            TogglePauseMenu();
        }
    }

    public void TogglePauseMenu()
    {
        if (!isOwner)
            return;

        isPaused = !isPaused;
        
        Debug.Log($"Pause menu toggled. isPaused: {isPaused}");
        
        if (pauseMenuPanel != null)
        {
            pauseMenuPanel.SetActive(isPaused);
        }

        if (pauseGameTimeScale)
        {
            Time.timeScale = isPaused ? 0f : 1f;
        }

        SetPlayerControlsEnabled(!isPaused);

        Cursor.visible = isPaused;
        Cursor.lockState = isPaused ? CursorLockMode.None : CursorLockMode.Locked;
        
        Debug.Log($"Cursor visible: {Cursor.visible}, Cursor lock state: {Cursor.lockState}");
        Debug.Log($"Player controls enabled: {!isPaused}");
    }

    private void SetPlayerControlsEnabled(bool enabled)
    {
        if (playerController != null)
        {
            playerController.enabled = enabled;
            Debug.Log($"PlayerController enabled: {enabled}");
        }

        if (cameraFollow != null)
        {
            cameraFollow.enabled = enabled;
            Debug.Log($"CameraFollow enabled: {enabled}");
        }

        if (animator != null)
        {
            if (!enabled)
            {
                animator.SetFloat(Speed, 0f);
                Debug.Log("Animator speed set to 0 (idle)");
            }
        }
    }

    public void ResumeGame()
    {
        Debug.Log("=================================");
        Debug.Log("RESUMEGAME() CALLED!!!");
        Debug.Log("=================================");
        
        if (!isOwner)
            return;

        Debug.Log("ResumeGame() executing");
        
        isPaused = false;
        
        if (pauseMenuPanel != null)
        {
            pauseMenuPanel.SetActive(false);
        }

        if (pauseGameTimeScale)
        {
            Time.timeScale = 1f;
        }

        SetPlayerControlsEnabled(true);

        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    public void OpenOptions()
    {
        Debug.Log("=================================");
        Debug.Log("OPENOPTIONS() CALLED!!!");
        Debug.Log("=================================");
    }

    public void ReturnToMainMenu()
    {
        Debug.Log("=================================");
        Debug.Log("RETURNTOMAINMENU() CALLED!!!");
        Debug.Log("=================================");
        
        if (!isOwner)
            return;

        Debug.Log("ReturnToMainMenu() executing");

        if (pauseGameTimeScale)
        {
            Time.timeScale = 1f;
        }

        if (!string.IsNullOrEmpty(mainMenuSceneName))
        {
            SceneManager.LoadScene(mainMenuSceneName);
        }
        else
        {
            Debug.LogWarning("Main menu scene name not set in PauseMenuController");
        }
    }

    public void ExitGame()
    {
        Debug.Log("=================================");
        Debug.Log("EXITGAME() CALLED!!!");
        Debug.Log("=================================");
        
        if (!isOwner)
            return;

        Debug.Log("ExitGame() executing - Stopping play mode");
        
        #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
        #else
        Application.Quit();
        #endif
    }
}
