using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using System.Collections;

/// <summary>
/// Simple test script to verify Addressables download & load functionality
/// Attach this to an empty GameObject and press Play to test
/// </summary>
public class AddressableTestScript : MonoBehaviour
{
    [Header("Test Settings")]
    [Tooltip("Enter your track's Addressable key here (e.g., 'Tracks/Track1' or just 'Track1')")]
    [SerializeField] private string trackAddressKey = "Track1";
    
    [Header("Test Options")]
    [SerializeField] private bool autoStartOnPlay = true;
    [SerializeField] private bool clearCacheBeforeTest = false;

    void Start()
    {
        if (autoStartOnPlay)
        {
            if (clearCacheBeforeTest)
            {
                #if UNITY_EDITOR
                Debug.Log("🗑️ Clearing cache for fresh test...");
                #endif
                Caching.ClearCache();
            }
            
            StartCoroutine(TestDownloadAndLoad());
        }
    }

    [ContextMenu("Run Test")]
    public void RunTest()
    {
        StartCoroutine(TestDownloadAndLoad());
    }

    [ContextMenu("Clear Cache")]
    public void ClearCache()
    {
        Caching.ClearCache();
        #if UNITY_EDITOR
        Debug.Log("✅ Cache cleared! Run test again to re-download.");
        #endif
    }

    IEnumerator TestDownloadAndLoad()
    {
        #if UNITY_EDITOR
        Debug.Log("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
        #endif
        #if UNITY_EDITOR
        Debug.Log($"🎮 ADDRESSABLES TEST START");
        #endif
        #if UNITY_EDITOR
        Debug.Log($"📍 Testing Key: '{trackAddressKey}'");
        #endif
        #if UNITY_EDITOR
        Debug.Log("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
        #endif

        // Step 1: Check download size
        #if UNITY_EDITOR
        Debug.Log("🔍 Step 1: Checking download size...");
        #endif
        
        var sizeHandle = Addressables.GetDownloadSizeAsync(trackAddressKey);
        yield return sizeHandle;

        if (sizeHandle.Status == AsyncOperationStatus.Failed)
        {
            Debug.LogError($"❌ ERROR: Could not get download size!");
            Debug.LogError($"   Reason: {sizeHandle.OperationException}");
            Debug.LogError($"   → Check if '{trackAddressKey}' exists in Addressables Groups window");
            Addressables.Release(sizeHandle);
            yield break;
        }

        long downloadSize = sizeHandle.Result;
        #if UNITY_EDITOR
        Debug.Log($"📦 Download size: {(downloadSize / 1024f / 1024f):F2} MB ({downloadSize} bytes)");
        #endif
        Addressables.Release(sizeHandle);

        // Step 2: Download if needed
        if (downloadSize > 0)
        {
            #if UNITY_EDITOR
            Debug.Log("⬇️ Step 2: Downloading content...");
            #endif
            
            var downloadHandle = Addressables.DownloadDependenciesAsync(trackAddressKey);
            
            float lastProgress = 0f;
            while (!downloadHandle.IsDone)
            {
                float progress = downloadHandle.PercentComplete;
                
                // Log every 10% progress
                if (progress - lastProgress >= 0.1f || progress >= 1f)
                {
                    #if UNITY_EDITOR
                    Debug.Log($"📊 Progress: {progress * 100:F1}%");
                    #endif
                    lastProgress = progress;
                }
                
                yield return null;
            }

            if (downloadHandle.Status == AsyncOperationStatus.Succeeded)
            {
                #if UNITY_EDITOR
                Debug.Log("✅ Download complete! Content cached successfully.");
                #endif
            }
            else
            {
                Debug.LogError($"❌ Download failed: {downloadHandle.OperationException}");
                Addressables.Release(downloadHandle);
                yield break;
            }

            Addressables.Release(downloadHandle);
        }
        else
        {
            #if UNITY_EDITOR
            Debug.Log("✅ Step 2: Already downloaded/cached! (No download needed)");
            #endif
        }

        // Step 3: Load the scene
        #if UNITY_EDITOR
        Debug.Log("🎮 Step 3: Loading track scene...");
        #endif
        
        var sceneHandle = Addressables.LoadSceneAsync(trackAddressKey, UnityEngine.SceneManagement.LoadSceneMode.Single);
        
        float loadProgress = 0f;
        while (!sceneHandle.IsDone)
        {
            float progress = sceneHandle.PercentComplete;
            if (progress - loadProgress >= 0.1f)
            {
                #if UNITY_EDITOR
                Debug.Log($"🔄 Loading: {progress * 100:F1}%");
                #endif
                loadProgress = progress;
            }
            yield return null;
        }

        if (sceneHandle.Status == AsyncOperationStatus.Succeeded)
        {
            #if UNITY_EDITOR
            Debug.Log("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            #endif
            #if UNITY_EDITOR
            Debug.Log("✅ SUCCESS! Track loaded successfully!");
            #endif
            #if UNITY_EDITOR
            Debug.Log("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            #endif
        }
        else
        {
            Debug.LogError($"❌ Scene load failed: {sceneHandle.OperationException}");
        }
    }
}
