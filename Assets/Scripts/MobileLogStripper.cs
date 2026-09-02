using UnityEngine;

/// <summary>
/// Disables Debug.Log/LogWarning in non-editor builds to save GC allocations on mobile.
/// Debug.LogError is kept enabled for critical error tracking.
/// Runs automatically before any scene loads.
/// </summary>
public static class MobileLogStripper
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void StripLogsInBuild()
    {
#if !UNITY_EDITOR
        Debug.unityLogger.filterLogType = LogType.Error;
#endif
    }
}
