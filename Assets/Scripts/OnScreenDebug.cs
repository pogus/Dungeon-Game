using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class OnScreenDebug : MonoBehaviour
{
    private static OnScreenDebug instance;
    private List<string> logs = new List<string>();
    private const int maxLogs = 20;
    private bool showDebug = true;
    
    // Ignore these spam messages
    private static readonly string[] ignoredMessages = new string[]
    {
        "[Animator",
        "GetKeyDown",
        "Input.GetKey",
        "You are trying to read Input"
    };

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
            Application.logMessageReceived += HandleLog;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void HandleLog(string logString, string stackTrace, LogType type)
    {
        // Filter out spam
        foreach (var ignored in ignoredMessages)
        {
            if (logString.Contains(ignored))
                return;
        }
        
        string prefix = type switch
        {
            LogType.Error => "[ERROR] ",
            LogType.Warning => "[WARN] ",
            LogType.Exception => "[EXCEPT] ",
            _ => ""
        };

        logs.Add($"{prefix}{logString}");
        
        if (logs.Count > maxLogs)
            logs.RemoveAt(0);
    }

    private void Update()
    {
        // Toggle with F1 using new Input System
        if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
        {
            showDebug = !showDebug;
        }
    }

    private void OnGUI()
    {
        if (!showDebug) return;

        float y = 10;
        float lineHeight = 18;
        float width = Screen.width - 20;

        GUI.color = Color.black;
        GUI.Box(new Rect(5, 5, width + 10, (maxLogs + 2) * lineHeight + 10), "");
        
        GUI.color = Color.yellow;
        GUI.Label(new Rect(10, y, width, lineHeight), "=== DEBUG LOG (F1 to toggle) - Filtering spam ===");
        y += lineHeight;

        GUI.color = Color.white;
        foreach (var log in logs)
        {
            if (log.Contains("[ERROR]") || log.Contains("[EXCEPT]"))
                GUI.color = Color.red;
            else if (log.Contains("[WARN]"))
                GUI.color = Color.yellow;
            else if (log.Contains("===") || log.Contains("STARTING AS"))
                GUI.color = Color.green;
            else if (log.Contains("Steam"))
                GUI.color = Color.cyan;
            else
                GUI.color = Color.white;

            // Truncate if too long
            string displayLog = log.Length > 120 ? log.Substring(0, 120) + "..." : log;
            GUI.Label(new Rect(10, y, width, lineHeight), displayLog);
            y += lineHeight;
        }
    }
}

