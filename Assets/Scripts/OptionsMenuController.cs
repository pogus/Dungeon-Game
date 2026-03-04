using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>
/// Controls the options panel: tab switching (Graphics / Sound), Back button, and ESC handling.
/// Place this on the OptionsPanel GameObject. Opened and closed by PauseMenuController.
/// </summary>
public class OptionsMenuController : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject graphicsPanel;
    [SerializeField] private GameObject soundPanel;

    [Header("Tab Buttons")]
    [SerializeField] private Button graphicsTabButton;
    [SerializeField] private Button soundTabButton;

    [Header("Navigation")]
    [SerializeField] private Button backButton;

    [Header("Tab Colors")]
    [SerializeField] private Color activeTabColor   = new Color(0.25f, 0.50f, 0.85f);
    [SerializeField] private Color inactiveTabColor = new Color(0.15f, 0.15f, 0.20f);

    private PauseMenuController pauseMenuController;

    private void Awake()
    {
        graphicsTabButton?.onClick.AddListener(() => ShowTab(graphicsPanel));
        soundTabButton?.onClick.AddListener(()   => ShowTab(soundPanel));
        backButton?.onClick.AddListener(GoBack);
    }

    /// <summary>Called by PauseMenuController to open the options panel.</summary>
    public void Open(PauseMenuController caller)
    {
        pauseMenuController = caller;
        gameObject.SetActive(true);
        ShowTab(graphicsPanel);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            // ESC from options closes everything back to gameplay
            pauseMenuController?.ResumeGame();
            gameObject.SetActive(false);
        }
    }

    private void ShowTab(GameObject targetPanel)
    {
        if (graphicsPanel != null) graphicsPanel.SetActive(targetPanel == graphicsPanel);
        if (soundPanel != null)    soundPanel.SetActive(targetPanel == soundPanel);

        SetTabColor(graphicsTabButton, targetPanel == graphicsPanel);
        SetTabColor(soundTabButton,    targetPanel == soundPanel);
    }

    private void SetTabColor(Button tab, bool active)
    {
        if (tab == null) return;
        Image img = tab.GetComponent<Image>();
        if (img != null) img.color = active ? activeTabColor : inactiveTabColor;
    }

    /// <summary>Returns to the pause panel.</summary>
    public void GoBack()
    {
        gameObject.SetActive(false);
        pauseMenuController?.ShowPausePanel();
    }
}
