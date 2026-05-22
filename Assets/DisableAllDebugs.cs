using UnityEngine;

public class DisableAllDebugs : MonoBehaviour
{
    void Awake()
    {
        // ✅ Disable all Debug.Log, Debug.LogWarning, Debug.LogError messages
        Debug.unityLogger.logEnabled = false;

        // Optional: confirm once in the console (will only show if logs are still on)
        Debug.Log("All Debug Logs have been disabled.");
    }
}
