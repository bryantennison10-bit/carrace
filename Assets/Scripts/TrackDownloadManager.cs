using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

/// <summary>
/// Manages downloading of track assets from Firebase via Addressables.
///
/// Persistence model: the manager lives on a DontDestroyOnLoad GameObject so any
/// download started here keeps running across scene loads and UI window
/// open/close cycles. UI scripts (SelectTrackUI, OpenWorldDownloadPanel) attach
/// and detach as listeners — they never own the download. Closing the window
/// only unsubscribes from events; the underlying Addressables operation keeps
/// going on this manager's coroutine.
///
/// Multiple concurrent downloads are supported: each key gets its own
/// <see cref="DownloadJob"/> in <see cref="activeDownloads"/>, so the user can
/// queue up several tracks at once.
/// </summary>
public class TrackDownloadManager : MonoBehaviour
{
    public static TrackDownloadManager Instance { get; private set; }

    // Events — payload is (trackKey, …) so listeners can filter for the key they
    // care about. Multiple jobs can fire OnDownloadProgress interleaved.
    public event Action<string, float> OnDownloadProgress;     // trackKey, progress (0-1)
    public event Action<string> OnDownloadComplete;            // trackKey
    public event Action<string, string> OnDownloadFailed;      // trackKey, error message

    /// <summary>
    /// Get subscriber count for download progress event (for debugging)
    /// </summary>
    public int GetProgressSubscriberCount()
    {
        return OnDownloadProgress?.GetInvocationList().Length ?? 0;
    }

    /// <summary>
    /// Get subscriber count for download complete event (for debugging)
    /// </summary>
    public int GetCompleteSubscriberCount()
    {
        return OnDownloadComplete?.GetInvocationList().Length ?? 0;
    }

    // This runs BEFORE any scene loads, guaranteeing transform is set first
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void SetFirebaseUrlTransform()
    {
        // Fix 1: InternalIdTransformFunc - modifies location ID before request
        Addressables.InternalIdTransformFunc = (location) =>
        {
            return FixFirebaseUrl(location.InternalId);
        };

        // Fix 2: WebRequestOverride - intercepts the ACTUAL web request
        // This catches retry requests that bypass InternalIdTransformFunc
        Addressables.WebRequestOverride = (webRequest) =>
        {
            string fixedUrl = FixFirebaseUrl(webRequest.url);
            if (fixedUrl != webRequest.url)
            {
                Debug.Log($"[Firebase] WebRequest URL fixed: {fixedUrl}");
                webRequest.url = fixedUrl;
            }
        };

        Debug.Log("[Firebase] URL hooks registered (BeforeSceneLoad)");
    }

    static string FixFirebaseUrl(string url)
    {
        if (!url.Contains("firebasestorage.googleapis.com"))
            return url;

        int oIndex = url.IndexOf("/o/");
        if (oIndex < 0)
        {
            if (!url.Contains("?alt=media"))
                return url + "?alt=media";
            return url;
        }

        string baseUrl = url.Substring(0, oIndex + 3);
        string objectPath = url.Substring(oIndex + 3);

        // Strip existing query string
        int queryIndex = objectPath.IndexOf('?');
        if (queryIndex >= 0)
            objectPath = objectPath.Substring(0, queryIndex);

        // Encode all slashes and append ?alt=media
        objectPath = objectPath.Replace("%2F", "/").Replace("/", "%2F");
        return baseUrl + objectPath + "?alt=media";
    }

    /// <summary>
    /// One in-flight Addressables download. Stored per key so multiple tracks
    /// can download concurrently and a re-opening UI can query the latest
    /// progress without waiting for the next tick.
    /// </summary>
    class DownloadJob
    {
        public AsyncOperationHandle Handle;
        public float LastProgress;
    }

    private readonly Dictionary<string, DownloadJob> activeDownloads = new Dictionary<string, DownloadJob>();

    /// <summary>
    /// PlayerPrefs key prefix used by all UI scripts to detect "this track is
    /// already downloaded". Keep in sync with the prefix UI scripts use when
    /// reading the flag (SelectTrackUI, OpenWorldDownloadPanel both use this).
    /// </summary>
    public const string DownloadedPlayerPrefsPrefix = "Track_Downloaded_";

    public string LastStatusError { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>
    /// True if a download for this key is currently running. Used by UI scripts
    /// on re-open to restore the "downloading…" state instead of showing the
    /// idle download button.
    /// </summary>
    public bool IsTrackDownloading(string addressableKey)
    {
        return !string.IsNullOrEmpty(addressableKey) && activeDownloads.ContainsKey(addressableKey);
    }

    /// <summary>
    /// Latest progress (0–1) for an in-flight download, or 0 if no such job is
    /// running. Lets a re-opening UI seed its slider before the next progress
    /// tick fires.
    /// </summary>
    public float GetCurrentProgress(string addressableKey)
    {
        if (!string.IsNullOrEmpty(addressableKey) && activeDownloads.TryGetValue(addressableKey, out var job))
            return job.LastProgress;
        return 0f;
    }

    /// <summary>
    /// Number of downloads currently in flight (for debugging / status).
    /// </summary>
    public int ActiveDownloadCount { get { return activeDownloads.Count; } }

    /// <summary>
    /// Clear all Addressables cache (useful when bundles are corrupted)
    /// </summary>
    public void ClearCache()
    {
        Debug.Log("[TrackDownload] Clearing Addressables cache...");
        UnityEngine.Caching.ClearCache();
        Debug.Log("[TrackDownload] Cache cleared!");
    }

    /// <summary>
    /// Clear all track download flags from PlayerPrefs (for testing)
    /// </summary>
    public void ClearAllDownloadFlags()
    {
        Debug.Log("[TrackDownload] Clearing all track download flags from PlayerPrefs...");

        // Common track keys to clear - add more as needed
        string[] commonKeys = new string[]
        {
            "Track_Downloaded_Assets/ACC_Multiplayer/Scenes/Marina Beach.unity",
            "Track_Downloaded_Track1Scene",
            "Track_Downloaded_MarinaBeach",
            // Add more track keys here as you add more downloadable tracks
        };

        foreach (var key in commonKeys)
        {
            if (PlayerPrefs.HasKey(key))
            {
                PlayerPrefs.DeleteKey(key);
                Debug.Log($"[TrackDownload] Cleared flag: {key}");
            }
        }

        PlayerPrefs.Save();
        Debug.Log("[TrackDownload] All download flags cleared!");
    }

    /// <summary>
    /// Check if a track is already downloaded and cached
    /// </summary>
    public void CheckDownloadStatus(string addressableKey, Action<bool, long> callback)
    {
        StartCoroutine(CheckDownloadStatusCoroutine(addressableKey, callback));
    }

    private IEnumerator CheckDownloadStatusCoroutine(string addressableKey, Action<bool, long> callback)
    {
        LastStatusError = null;
        var sizeHandle = Addressables.GetDownloadSizeAsync(addressableKey);
        yield return sizeHandle;

        if (sizeHandle.Status == AsyncOperationStatus.Succeeded)
        {
            long downloadSize = sizeHandle.Result;
            bool isDownloaded = (downloadSize == 0); // 0 means already cached
            callback?.Invoke(isDownloaded, downloadSize);
        }
        else
        {
            LastStatusError = sizeHandle.OperationException?.Message ?? "Unknown Addressables status error";
            Debug.LogError($"[TrackDownload] Failed to check download status for '{addressableKey}': {LastStatusError}");
            callback?.Invoke(false, 0);
        }

        Addressables.Release(sizeHandle);
    }

    /// <summary>
    /// Start downloading a track with progress tracking. Idempotent: calling
    /// this for a key that is already downloading re-emits the latest progress
    /// (so a UI that just subscribed can sync) and returns true. Multiple
    /// distinct keys can download concurrently.
    /// </summary>
    public bool DownloadTrack(string addressableKey)
    {
        if (string.IsNullOrEmpty(addressableKey))
        {
            Debug.LogWarning("[TrackDownload] DownloadTrack called with empty key");
            return false;
        }

        if (activeDownloads.TryGetValue(addressableKey, out var existing))
        {
            Debug.Log($"[TrackDownload] {addressableKey} already downloading at {(existing.LastProgress * 100f):F0}% — re-emitting progress for late subscriber");
            // Fire current progress immediately so a newly attached UI can paint
            // the right state without waiting for the next 0.1s tick.
            SafeInvokeProgress(addressableKey, existing.LastProgress);
            return true;
        }

        Debug.Log($"[TrackDownload] Starting download: {addressableKey} (active downloads now: {activeDownloads.Count + 1})");
        var job = new DownloadJob();
        activeDownloads[addressableKey] = job;
        StartCoroutine(DownloadTrackCoroutine(addressableKey, job));
        return true;
    }

    private IEnumerator DownloadTrackCoroutine(string addressableKey, DownloadJob job)
    {
        Debug.Log($"[TrackDownload] 🚀 DownloadTrackCoroutine starting for {addressableKey}");

        // Step 1: Download dependencies (actual download happens here)
        job.Handle = Addressables.DownloadDependenciesAsync(addressableKey);

        // Initial progress report
        int subscriberCount = GetProgressSubscriberCount();
        Debug.Log($"[TrackDownload] OnDownloadProgress has {subscriberCount} subscribers");

        SafeInvokeProgress(addressableKey, 0f);

        // Track progress
        int updateCount = 0;
        float lastReported = 0f;

        while (!job.Handle.IsDone)
        {
            float progress = job.Handle.PercentComplete;
            job.LastProgress = progress;

            // Only invoke if progress changed significantly (reduce spam)
            if (progress > lastReported + 0.01f || updateCount < 5)
            {
                SafeInvokeProgress(addressableKey, progress);
                updateCount++;
                Debug.Log($"[TrackDownload] {addressableKey} progress #{updateCount}: {(progress * 100f):F1}%");
                lastReported = progress;
            }

            // Wait a bit before next update (gives UI time to refresh)
            yield return new WaitForSeconds(0.1f);
        }

        // Final progress update
        job.LastProgress = 1f;
        SafeInvokeProgress(addressableKey, 1f);

        // Check result
        bool succeeded = job.Handle.Status == AsyncOperationStatus.Succeeded;
        string failureMessage = succeeded ? null : (job.Handle.OperationException?.Message ?? "Unknown error");

        // Release the handle and remove the job BEFORE firing terminal events so
        // listeners that immediately re-query IsTrackDownloading see the correct
        // (false) state.
        if (job.Handle.IsValid())
            Addressables.Release(job.Handle);
        activeDownloads.Remove(addressableKey);

        if (succeeded)
        {
            Debug.Log($"[TrackDownload] ✅ Download complete: {addressableKey}");
            // Persist the "downloaded" flag here, not in the UI. Otherwise a
            // download that finishes while its UI is hidden (different track
            // selected, window closed, etc.) would never flag itself — defeating
            // the whole point of background downloads.
            PlayerPrefs.SetInt(DownloadedPlayerPrefsPrefix + addressableKey, 1);
            PlayerPrefs.Save();
            try { OnDownloadComplete?.Invoke(addressableKey); }
            catch (Exception e) { Debug.LogError($"[TrackDownload] ❌ Error invoking complete event: {e.Message}"); }
        }
        else
        {
            Debug.LogError($"[TrackDownload] ❌ Download failed for {addressableKey}: {failureMessage}");
            try { OnDownloadFailed?.Invoke(addressableKey, failureMessage); }
            catch (Exception e) { Debug.LogError($"[TrackDownload] ❌ Error invoking failed event: {e.Message}"); }
        }

        Debug.Log($"[TrackDownload] Cleanup complete for {addressableKey}, remaining active downloads: {activeDownloads.Count}");
    }

    void SafeInvokeProgress(string addressableKey, float progress)
    {
        try { OnDownloadProgress?.Invoke(addressableKey, progress); }
        catch (Exception e) { Debug.LogError($"[TrackDownload] ❌ Error invoking progress event: {e.Message}"); }
    }

    /// <summary>
    /// Cancel an in-flight download by key. Without an argument this is a no-op
    /// because we no longer have a single "current" download — pass the
    /// specific key you want to abort.
    /// </summary>
    public void CancelDownload(string addressableKey)
    {
        if (string.IsNullOrEmpty(addressableKey)) return;
        if (!activeDownloads.TryGetValue(addressableKey, out var job)) return;

        Debug.Log($"[TrackDownload] Cancelling download: {addressableKey}");
        if (job.Handle.IsValid())
            Addressables.Release(job.Handle);
        activeDownloads.Remove(addressableKey);
    }

    /// <summary>
    /// Get formatted file size string
    /// </summary>
    public static string FormatFileSize(long bytes)
    {
        if (bytes >= 1073741824) // GB
            return $"{bytes / 1073741824f:F2} GB";
        if (bytes >= 1048576) // MB
            return $"{bytes / 1048576f:F1} MB";
        if (bytes >= 1024) // KB
            return $"{bytes / 1024f:F0} KB";
        return $"{bytes} B";
    }

    // No OnDestroy cancellation — the manager is DontDestroyOnLoad, so OnDestroy
    // only fires at app quit, at which point cancelling in-flight handles is
    // both unnecessary and racy (other systems are tearing down too). Letting
    // OnDestroy run plain means the rule "downloads keep running as long as
    // the app is alive" is enforced by the absence of teardown code, not by a
    // careful balance of when to skip cancellation.
}
