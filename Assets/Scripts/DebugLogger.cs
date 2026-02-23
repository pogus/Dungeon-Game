using UnityEngine;
using System.IO;
using System;

public class DebugLogger : MonoBehaviour
{
    private static StreamWriter logWriter;
    private static string logFilePath;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        logFilePath = Path.Combine(Application.persistentDataPath, "debug_log.txt");
        
        try
        {
            logWriter = new StreamWriter(logFilePath, false);
            logWriter.AutoFlush = true;
            
            Application.logMessageReceived += HandleLog;
            
            Log($"=== DEBUG LOG STARTED ===");
            Log($"Time: {DateTime.Now}");
            Log($"Application.dataPath: {Application.dataPath}");
            Log($"Application.persistentDataPath: {Application.persistentDataPath}");
            Log($"Log file: {logFilePath}");
            Log($"=========================");
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to create log file: {e.Message}");
        }
    }

    private static void HandleLog(string logString, string stackTrace, LogType type)
    {
        if (logWriter != null)
        {
            string timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
            logWriter.WriteLine($"[{timestamp}] [{type}] {logString}");
            
            if (type == LogType.Error || type == LogType.Exception)
            {
                logWriter.WriteLine(stackTrace);
            }
        }
    }

    public static void Log(string message)
    {
        Debug.Log(message);
    }

    private void OnApplicationQuit()
    {
        if (logWriter != null)
        {
            logWriter.WriteLine("=== APPLICATION QUIT ===");
            logWriter.Close();
            logWriter = null;
        }
    }
}
