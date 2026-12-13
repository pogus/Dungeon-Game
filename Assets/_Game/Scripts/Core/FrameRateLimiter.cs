using UnityEngine;

/// <summary>
/// Limits frame rate to prevent excessive GPU usage.
/// Add to any GameObject in your first scene.
/// </summary>
public class FrameRateLimiter : MonoBehaviour
{
    [SerializeField] private int targetFrameRate = 60;
    [SerializeField] private bool useVSync = true;
    [SerializeField] private bool showFPS = true;
    
    private float deltaTime = 0.0f;

    private void Awake()
    {
        // Make sure this persists between scenes
        DontDestroyOnLoad(gameObject);
        
        // CRITICAL: Set VSync BEFORE target frame rate
        QualitySettings.vSyncCount = useVSync ? 1 : 0;
        
        // Set target frame rate (only works if VSync is off)
        // If VSync is on, this is ignored but good to set anyway
        Application.targetFrameRate = targetFrameRate;
        
        // Additional optimization: Don't run in background at full speed
        Application.runInBackground = true;
        
        GameSettings.Apply(); // the player's own choices win over these defaults

        Debug.Log($"Frame rate limiter: VSync={useVSync}, Target FPS={targetFrameRate}");
    }
    
    private void Update()
    {
        // Calculate FPS
        deltaTime += (Time.unscaledDeltaTime - deltaTime) * 0.1f;
    }
    
    private void OnGUI()
    {
        if (!showFPS || GameSettings.Get(GameSettings.ShowFps) <= 0) return;
        
        float fps = 1.0f / deltaTime;
        string text = $"FPS: {Mathf.Ceil(fps)}";
        
        // Show FPS in top right corner
        GUIStyle style = new GUIStyle();
        style.fontSize = 24;
        style.normal.textColor = fps < 30 ? Color.red : (fps < 50 ? Color.yellow : Color.green);
        
        Rect rect = new Rect(Screen.width - 120, 10, 100, 30);
        GUI.Label(rect, text, style);
    }
}
