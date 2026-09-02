using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

/// <summary>
/// Minimal first-time asset downloader.
///
/// One Addressables label is used as the download key (default "SharedAssets").
/// Every entry tagged with that label is fetched the first time the game runs,
/// then cached on disk so subsequent launches skip the download.
///
/// Wire the UI references in the Inspector and call <see cref="StartDownload"/>
/// from your scene flow. The callback fires only when the assets are confirmed
/// available (cached or freshly downloaded). On offline / catalog error /
/// download error the panel shows a RETRY button and the callback is withheld,
/// so the launch flow stays gated until a retry succeeds.
/// </summary>
public class FirstTimeAssetDownloader : MonoBehaviour
{
    private const string PlayerPrefsKey = "HasDownloadedSharedAssets";
    // Set once the per-track flag back-fill has done a full pass, so it doesn't
    // re-run (and re-query Addressables) on every subsequent launch.
    private const string BackfillMarkerKey = "SharedAssetsTrackFlagsBackfilled";
    private const string OpenWorldAddressableKey = "Assets/ACC_Multiplayer/Scenes/India.unity";

    [Header("Addressables")]
    [Tooltip("Label assigned to every entry that should be pre-downloaded. Must match the label string registered in Addressables → Tools → Labels.")]
    [SerializeField] private string addressableLabel = "SharedAssets";

    [Header("UI")]
    [Tooltip("Root GameObject of the download panel. Hidden in Awake, shown only while downloading.")]
    [SerializeField] private GameObject downloadPanel;
    [SerializeField] private Slider progressSlider;
    [SerializeField] private TextMeshProUGUI progressText;
    [SerializeField] private TextMeshProUGUI statusText;
    [Tooltip("Shown when the download fails or the device is offline. Tapping it re-runs the download. Wire a Button in the panel.")]
    [SerializeField] private Button retryButton;

    [Header("Timings")]
    [Tooltip("Tiny delay after the download completes before hiding the panel — keeps the 100% state visible briefly.")]
    [SerializeField] private float settleDelay = 0.4f;

    private bool isRunning;
    private Action pendingCallback;

    public bool IsCurrentlyDownloading => isRunning;

    public static bool IsDownloadNeeded()
    {
        return !PlayerPrefs.HasKey(PlayerPrefsKey);
    }

    public static void ResetFlag()
    {
        PlayerPrefs.DeleteKey(PlayerPrefsKey);
        PlayerPrefs.DeleteKey(BackfillMarkerKey);
        PlayerPrefs.Save();
        Debug.Log("[FirstTimeDownloader] PlayerPrefs flag cleared");
    }

    private static bool IsOnline()
    {
        return Application.internetReachability != NetworkReachability.NotReachable;
    }

    private void Awake()
    {
        // Panel hidden by default — only the download path turns it on.
        if (downloadPanel != null)
            downloadPanel.SetActive(false);

        if (progressSlider != null)
        {
            progressSlider.interactable = false;
            progressSlider.value = 0f;
        }

        if (progressText != null) progressText.text = "0%";

        // If the retry button wasn't wired in the Inspector, build a basic one
        // at runtime so the failure path always has something to tap. Authored
        // buttons (assigned in the Inspector) take precedence — this only runs
        // when retryButton is null.
        if (retryButton == null && downloadPanel != null)
        {
            retryButton = BuildRuntimeRetryButton(downloadPanel.transform);
        }

        if (retryButton != null)
        {
            retryButton.gameObject.SetActive(false);
            retryButton.onClick.AddListener(OnRetryClicked);
        }
    }

    // Builds a minimal RETRY button as a child of the download panel. Plain
    // dark background + white TMP label, anchored bottom-center of the panel.
    // Replace with an authored prefab via the Inspector if you want custom art.
    private Button BuildRuntimeRetryButton(Transform parent)
    {
        GameObject buttonGO = new GameObject("RuntimeRetryButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonGO.transform.SetParent(parent, false);

        RectTransform rt = (RectTransform)buttonGO.transform;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 60f);
        rt.sizeDelta = new Vector2(320f, 90f);

        Image bg = buttonGO.GetComponent<Image>();
        bg.color = new Color(0.05f, 0.05f, 0.05f, 0.92f);
        bg.raycastTarget = true;

        Button btn = buttonGO.GetComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        cb.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
        cb.disabledColor = new Color(0.4f, 0.4f, 0.4f, 1f);
        btn.colors = cb;

        GameObject labelGO = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer));
        labelGO.transform.SetParent(buttonGO.transform, false);
        RectTransform lrt = (RectTransform)labelGO.transform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = Vector2.zero;
        lrt.offsetMax = Vector2.zero;

        TextMeshProUGUI label = labelGO.AddComponent<TextMeshProUGUI>();
        label.text = "RETRY";
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 40f;
        label.fontStyle = FontStyles.Bold;
        label.color = Color.white;
        label.raycastTarget = false;

        Debug.Log("[FirstTimeDownloader] Built runtime retry button (no Inspector reference was wired).");
        return btn;
    }

    /// <summary>
    /// Run the download. <paramref name="onComplete"/> fires only on success
    /// (download succeeded, or assets were already cached / flag already set).
    /// On failure (offline, catalog unreachable, download error) the panel stays
    /// up with the retry button and the callback is held until a retry succeeds —
    /// the launch flow stays gated until then.
    /// </summary>
    public void StartDownload(Action onComplete)
    {
        if (isRunning)
        {
            Debug.LogWarning("[FirstTimeDownloader] Already running — ignoring StartDownload");
            return;
        }

        // Hold onto the callback so the retry button can re-run the coroutine
        // without the caller having to re-invoke StartDownload.
        pendingCallback = onComplete;
        StartCoroutine(RunDownload(onComplete));
    }

    private void OnRetryClicked()
    {
        if (isRunning) return;
        Debug.Log("[FirstTimeDownloader] Retry tapped — re-running download");
        if (retryButton != null) retryButton.gameObject.SetActive(false);
        SetProgress(0f);
        SetStatus("Retrying...");
        StartCoroutine(RunDownload(pendingCallback));
    }

    // Failure path: keep the panel up, surface the reason, show the retry
    // button, and DO NOT invoke the completion callback. The launch flow stays
    // gated on the download succeeding (or the assets already being cached).
    private void ShowRetry(string statusMessage)
    {
        isRunning = false;
        SetStatus(statusMessage);
        SetProgress(0f);
        if (downloadPanel != null) downloadPanel.SetActive(true);
        if (retryButton != null)
        {
            retryButton.gameObject.SetActive(true);
            retryButton.interactable = true;
        }
        else
        {
            Debug.LogError("[FirstTimeDownloader] Download failed but no retryButton wired — player will be stuck. Wire the retry button in the Inspector.");
        }
    }

    private IEnumerator RunDownload(Action onComplete)
    {
        isRunning = true;
        Debug.Log($"[FirstTimeDownloader] StartDownload label='{addressableLabel}'");

        // Path 1: already done previously → still run the per-track flag back-fill
        // in case it never happened on the original SharedAssets download (e.g. flag
        // was set by an older build, or per-track flags were cleared). This is a
        // no-op when every downloadable track already has its flag.
        if (!IsDownloadNeeded())
        {
            Debug.Log("[FirstTimeDownloader] Skip — PlayerPrefs flag already set");
            yield return StartCoroutine(BackfillDownloadedTrackFlags());
            Finish(onComplete);
            yield break;
        }

        // Path 2: device offline → block. The first-time assets are required,
        // so surface the reason and wait for the player to retry once they're
        // back online. The launch flow stays paused until the download succeeds.
        if (!IsOnline())
        {
            Debug.LogWarning("[FirstTimeDownloader] Offline — blocking until retry");
            ShowRetry("No internet connection. Tap RETRY when online.");
            yield break;
        }

        // Show the panel before any awaits so the user sees something happening.
        if (downloadPanel != null) downloadPanel.SetActive(true);
        if (retryButton != null) retryButton.gameObject.SetActive(false);
        SetStatus("Checking content...");
        SetProgress(0f);

        // Probe the download size for entries tagged with the label.
        var sizeHandle = Addressables.GetDownloadSizeAsync(addressableLabel);
        yield return sizeHandle;

        long totalBytes = 0;
        bool sizeOk = sizeHandle.Status == AsyncOperationStatus.Succeeded;
        if (sizeOk)
        {
            totalBytes = sizeHandle.Result;
        }
        else
        {
            Debug.LogError($"[FirstTimeDownloader] GetDownloadSize failed: {sizeHandle.OperationException?.Message}");
        }
        Addressables.Release(sizeHandle);

        // Couldn't even reach the catalog → can't safely say "nothing to do".
        // Block and let the player retry rather than dropping them into a game
        // that's missing the bundles.
        if (!sizeOk)
        {
            ShowRetry("Could not reach server. Tap RETRY.");
            yield break;
        }

        // Path 3: everything already cached → done. Back-fill per-track flags
        // before finishing so SharedAssets-tagged tracks don't show the panel.
        if (totalBytes == 0)
        {
            Debug.Log("[FirstTimeDownloader] Nothing to download (size = 0). Marking complete.");
            MarkComplete();
            if (downloadPanel != null) downloadPanel.SetActive(false);
            yield return StartCoroutine(BackfillDownloadedTrackFlags());
            Finish(onComplete);
            yield break;
        }

        float totalMb = totalBytes / 1024f / 1024f;
        Debug.Log($"[FirstTimeDownloader] Will download ~{totalMb:F2} MB");
        SetStatus($"Downloading {totalMb:F1} MB...");

        // Path 4: real download.
        var dl = Addressables.DownloadDependenciesAsync(addressableLabel);
        while (!dl.IsDone)
        {
            SetProgress(dl.PercentComplete);
            yield return null;
        }

        if (dl.Status == AsyncOperationStatus.Succeeded)
        {
            Debug.Log("[FirstTimeDownloader] Download succeeded");
            SetProgress(1f);
            SetStatus("Done");
            MarkComplete();

            // Back-fill the per-track PlayerPrefs flag for every downloadable
            // track whose bundles are now cached. The SharedAssets label may have
            // pre-fetched some track scenes — without this, the per-track download
            // panels (SelectTrackUI, OpenWorldDownloadPanel) would still appear
            // because they require the explicit Track_Downloaded_{key} flag.
            // Tracks NOT covered by SharedAssets still report size > 0 and stay
            // un-flagged, so their panels show correctly.
            yield return StartCoroutine(BackfillDownloadedTrackFlags());
        }
        else
        {
            string err = dl.OperationException?.Message ?? "unknown";
            Debug.LogError($"[FirstTimeDownloader] Download failed: {err}");
            Addressables.Release(dl);
            // Block the launch flow — the player taps RETRY to attempt again.
            ShowRetry("Download failed. Tap RETRY.");
            yield break;
        }
        Addressables.Release(dl);

        if (settleDelay > 0f) yield return new WaitForSeconds(settleDelay);

        if (downloadPanel != null) downloadPanel.SetActive(false);
        Finish(onComplete);
    }

    /// <summary>
    /// Walk every downloadable TrackPreset and set its
    /// "Track_Downloaded_{addressableKey}" PlayerPrefs flag IF Addressables reports
    /// the track's bundles as already cached (size==0) — i.e. the SharedAssets bulk
    /// download already pulled that track's scene in.
    ///
    /// Why this is needed: the per-track download check (SelectTrackUI /
    /// OpenWorldDownloadPanel) deliberately doesn't trust a size==0 result alone —
    /// it could mean "cached" OR "editor / Use Asset Database mode with no remote
    /// catalog". This back-fill is the trusted source that sets the flag.
    ///
    /// Runs at most once per install (guarded by <see cref="BackfillMarkerKey"/>):
    /// after a full pass, SharedAssets-cached tracks stay flagged and tracks not
    /// covered by SharedAssets stay un-flagged (they get flagged later by their own
    /// per-track download completing).
    /// </summary>
    private IEnumerator BackfillDownloadedTrackFlags()
    {
        // Open World India is part of the first-time SharedAssets download now.
        // Keep this one key self-healing even if the generic back-fill marker was
        // already written by an older build before India was added to SharedAssets.
        yield return StartCoroutine(BackfillTrackFlagIfCached(OpenWorldAddressableKey));
        // Already done a full pass — don't re-query Addressables every launch.
        if (PlayerPrefs.GetInt(BackfillMarkerKey, 0) == 1) yield break;

        if (B.GameSettings == null || B.GameSettings.Tracks == null) yield break;

        int flagged = 0;
        foreach (var track in B.GameSettings.Tracks)
        {
            if (track == null) continue;
            if (!track.IsDownloadable) continue;
            if (string.IsNullOrEmpty(track.AddressableKey)) continue;

            string prefsKey = $"Track_Downloaded_{track.AddressableKey}";
            if (PlayerPrefs.GetInt(prefsKey, 0) == 1) continue; // already flagged

            var sizeHandle = Addressables.GetDownloadSizeAsync(track.AddressableKey);
            yield return sizeHandle;

            if (sizeHandle.Status == AsyncOperationStatus.Succeeded && sizeHandle.Result == 0)
            {
                PlayerPrefs.SetInt(prefsKey, 1);
                flagged++;
                Debug.Log($"[FirstTimeDownloader] Backfilled flag for cached track '{track.AddressableKey}'");
            }
            Addressables.Release(sizeHandle);
        }

        PlayerPrefs.SetInt(BackfillMarkerKey, 1);
        PlayerPrefs.Save();
        Debug.Log($"[FirstTimeDownloader] Per-track flag back-fill done. Flagged: {flagged}");
    }

    private IEnumerator BackfillTrackFlagIfCached(string addressableKey)
    {
        if (string.IsNullOrEmpty(addressableKey)) yield break;

        string prefsKey = $"Track_Downloaded_{addressableKey}";
        if (PlayerPrefs.GetInt(prefsKey, 0) == 1) yield break;

        var sizeHandle = Addressables.GetDownloadSizeAsync(addressableKey);
        yield return sizeHandle;

        if (sizeHandle.Status == AsyncOperationStatus.Succeeded && sizeHandle.Result == 0)
        {
            PlayerPrefs.SetInt(prefsKey, 1);
            PlayerPrefs.Save();
            Debug.Log($"[FirstTimeDownloader] Backfilled flag for cached track '{addressableKey}'");
        }
        else if (sizeHandle.Status != AsyncOperationStatus.Succeeded)
        {
            Debug.LogWarning($"[FirstTimeDownloader] Could not backfill '{addressableKey}': {sizeHandle.OperationException?.Message}");
        }

        Addressables.Release(sizeHandle);
    }

    private void Finish(Action onComplete)
    {
        isRunning = false;
        Debug.Log("[FirstTimeDownloader] Finished — invoking callback");
        try { onComplete?.Invoke(); }
        catch (Exception ex) { Debug.LogException(ex); }
    }

    private static void MarkComplete()
    {
        PlayerPrefs.SetInt(PlayerPrefsKey, 1);
        PlayerPrefs.Save();
        Debug.Log("[FirstTimeDownloader] PlayerPrefs flag set");
    }

    private void SetProgress(float p)
    {
        p = Mathf.Clamp01(p);
        if (progressSlider != null) progressSlider.value = p;
        if (progressText != null) progressText.text = $"{(p * 100f):F0}%";
    }

    private void SetStatus(string s)
    {
        if (statusText != null) statusText.text = s;
    }
}
