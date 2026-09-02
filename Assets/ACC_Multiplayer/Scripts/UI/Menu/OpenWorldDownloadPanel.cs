using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Owns the "Download Open World" full-screen panel and gates the Open World
/// entry flow on Addressables having been downloaded once.
///
/// Flow:
///   OpenWorldButton.OnClick → RequestDownload(addressableKey, onReady)
///     - already downloaded (PlayerPrefs flag + Addressables size==0): onReady fires
///       immediately, panel never shows
///     - not downloaded: panel opens, fetches size, waits for the user to tap
///       DOWNLOAD; runs the download via TrackDownloadManager; on success sets
///       the persistent flag, hides itself, fires onReady so the original flow
///       (SelectCarMenu / Multiplayer lobby) continues
///
/// All references are optional except Panel and DownloadButton — the script
/// degrades gracefully if a progress bar / status text isn't wired.
/// </summary>
public class OpenWorldDownloadPanel : MonoBehaviour
{
	static OpenWorldDownloadPanel _instance;

	/// <summary>
	/// Lazy-resolved singleton. Falls back to a scene-wide search that includes
	/// inactive GameObjects, so the panel works even when its root starts disabled
	/// in the scene (which is the common setup — the panel is hidden until needed).
	/// </summary>
	public static OpenWorldDownloadPanel Instance
	{
		get
		{
			if (_instance == null)
			{
				_instance = FindObjectOfType<OpenWorldDownloadPanel> (true);
			}
			return _instance;
		}
	}

	[Header("Panel")]
	[Tooltip("Root GameObject for the download UI. Toggled on when a download is needed.")]
	[SerializeField] GameObject Panel;

	[Header("Idle state")]
	[Tooltip("Tap to start the download.")]
	[SerializeField] Button DownloadButton;
	[Tooltip("Shows the formatted download size (e.g. '150 MB'). Optional.")]
	[SerializeField] TextMeshProUGUI DownloadSizeText;
	[Tooltip("Shows status messages like 'Download Required' / 'Downloading… 30%' / 'Download Failed'. Optional.")]
	[SerializeField] TextMeshProUGUI DownloadStatusText;

	[Header("Progress (optional)")]
	[SerializeField] Slider DownloadProgressBar;
	[Tooltip("Standalone percentage label (e.g. '30%'). Updated each progress tick. Optional — use alongside or instead of DownloadStatusText.")]
	[SerializeField] TextMeshProUGUI DownloadPercentageText;

	[Header("Behaviour")]
	[Tooltip("Addressable key for the Open World scene. Used when the panel runs standalone (the user taps DOWNLOAD directly on the panel). Should match OpenWorldButton.OpenWorldAddressableKey.")]
	[SerializeField] string DefaultAddressableKey = "Assets/ACC_Multiplayer/Scenes/India.unity";
	[Tooltip("PlayerPrefs key prefix. The Addressable key is appended.")]
	[SerializeField] string PlayerPrefsPrefix = "Track_Downloaded_";

	string _currentKey;
	Action _onReady;
	bool _isDownloading;

	// Layout lock — captured once in Awake from the inspector-wired RectTransforms
	// so we can defensively re-apply the user's authored anchoredPosition / sizeDelta
	// if anything in the hierarchy (LayoutGroup, ContentSizeFitter, sibling script)
	// tries to reflow these elements at runtime. Each tracked element also gets a
	// LayoutElement with ignoreLayout = true so parent LayoutGroups skip it entirely.
	RectTransform[] _lockedRects;
	Vector2[] _lockedAnchoredPositions;
	Vector2[] _lockedSizeDeltas;
	bool _layoutCaptured;

	void Awake ()
	{
		if (_instance != null && _instance != this)
		{
			Debug.Log ($"[OpenWorldDownload] Duplicate instance — destroying '{gameObject.name}'.");
			Destroy (gameObject);
			return;
		}
		_instance = this;

		Debug.Log ($"[OpenWorldDownload] Awake on '{gameObject.name}'. Panel ref = {(Panel != null ? Panel.name : "<null>")}, Panel.activeSelf = {(Panel != null ? Panel.activeSelf.ToString () : "n/a")}, scriptGO.activeInHierarchy = {gameObject.activeInHierarchy}");

		EnsureDownloadManager ();

		// Do NOT auto-hide the panel here. The scene's authored visibility decides
		// the initial state — typically active on the Open World tab so first-time
		// players see the download UI. Start() will hide it only if PlayerPrefs
		// confirms the asset was already downloaded in a prior session.
		if (DownloadButton != null) DownloadButton.onClick.AddListener (OnDownloadButtonClicked);

		CaptureAuthoredLayout ();
	}

	/// <summary>
	/// Snapshot each wired UI element's authored RectTransform layout (anchoredPosition
	/// + sizeDelta) and opt it out of any parent LayoutGroup. This is what makes the
	/// "positions set in the Inspector are the positions that show up at runtime"
	/// guarantee hold — without it, a HorizontalLayoutGroup / VerticalLayoutGroup /
	/// ContentSizeFitter on a parent can silently stack the status + size texts on
	/// top of each other.
	/// </summary>
	void CaptureAuthoredLayout ()
	{
		if (_layoutCaptured) return;

		Transform[] candidates =
		{
			DownloadButton != null ? DownloadButton.transform : null,
			DownloadSizeText != null ? DownloadSizeText.transform : null,
			DownloadStatusText != null ? DownloadStatusText.transform : null,
			DownloadPercentageText != null ? DownloadPercentageText.transform : null,
			DownloadProgressBar != null ? DownloadProgressBar.transform : null,
		};

		int count = 0;
		for (int i = 0; i < candidates.Length; i++)
		{
			if (candidates[i] is RectTransform) count++;
		}

		_lockedRects = new RectTransform[count];
		_lockedAnchoredPositions = new Vector2[count];
		_lockedSizeDeltas = new Vector2[count];

		int j = 0;
		for (int i = 0; i < candidates.Length; i++)
		{
			RectTransform rt = candidates[i] as RectTransform;
			if (rt == null) continue;

			_lockedRects[j] = rt;
			_lockedAnchoredPositions[j] = rt.anchoredPosition;
			_lockedSizeDeltas[j] = rt.sizeDelta;
			j++;

			if (!rt.TryGetComponent (out LayoutElement le))
			{
				le = rt.gameObject.AddComponent<LayoutElement> ();
			}
			le.ignoreLayout = true;
		}

		_layoutCaptured = true;
	}

	/// <summary>
	/// Re-apply the snapshot taken in <see cref="CaptureAuthoredLayout"/>. Called
	/// after any visibility / text mutation so a content-size fitter or layout
	/// rebuild can't drag these elements out of the inspector-authored slots.
	/// </summary>
	void RestoreAuthoredLayout ()
	{
		if (!_layoutCaptured || _lockedRects == null) return;
		for (int i = 0; i < _lockedRects.Length; i++)
		{
			RectTransform rt = _lockedRects[i];
			if (rt == null) continue;
			rt.anchoredPosition = _lockedAnchoredPositions[i];
			rt.sizeDelta = _lockedSizeDeltas[i];
		}
	}

	void Start ()
	{
		// Standalone mode: if the panel is on-screen by itself (no OpenWorldButton
		// gate triggering RequestDownload), seed _currentKey from the inspector
		// so the DOWNLOAD button has something to act on.
		if (string.IsNullOrEmpty (_currentKey) && !string.IsNullOrEmpty (DefaultAddressableKey))
		{
			_currentKey = DefaultAddressableKey;
		}

		if (string.IsNullOrEmpty (_currentKey))
		{
			Debug.LogWarning ("[OpenWorldDownload] Start: no addressable key (DefaultAddressableKey is empty). Panel will sit idle — wire DefaultAddressableKey in the inspector.");
			return;
		}

		string prefsKey = PlayerPrefsPrefix + _currentKey;
		int flag = PlayerPrefs.GetInt (prefsKey, 0);
		Debug.Log ($"[OpenWorldDownload] Start: key='{_currentKey}', PlayerPrefs['{prefsKey}']={flag}, Panel.activeSelf={(Panel != null ? Panel.activeSelf.ToString () : "n/a")}");

		// Already downloaded in a prior session → hide the panel and we're done.
		if (flag == 1)
		{
			Debug.Log ("[OpenWorldDownload] Start: PlayerPrefs flag set — hiding panel. Use ClearDownloadedFlag() to reset for testing.");
			if (Panel != null) Panel.SetActive (false);
			return;
		}

		// If a download for this key is already in flight (started before this
		// scene/panel reloaded), reattach to it so the user sees live progress.
		if (EnsureDownloadManager () && TrackDownloadManager.Instance.IsTrackDownloading (_currentKey))
		{
			AttachToInFlightDownload (_currentKey);
			return;
		}

		// Not yet downloaded — leave the panel visible (scene state) and ask
		// Addressables for the actual size so DownloadSizeText shows real bytes
		// instead of placeholder text.
		SetStatus ("Download Required");
		SetIdleControlsVisible (true);
		SetProgress (0f, false);
		if (DownloadButton != null) DownloadButton.interactable = true;
		if (TrackDownloadManager.Instance != null)
		{
			TrackDownloadManager.Instance.CheckDownloadStatus (_currentKey, OnStatusChecked);
		}
		else
		{
			Debug.LogWarning ("[OpenWorldDownload] Start: TrackDownloadManager.Instance is null — can't pre-fetch size.");
		}
	}

	/// <summary>
	/// Editor / debug helper. Wipes the persistent "downloaded" flag for the
	/// current addressable key so the panel re-appears on next scene load.
	/// Hook this to a debug button or call from a context menu while testing.
	/// </summary>
	[ContextMenu("Clear Downloaded Flag (testing)")]
	public void ClearDownloadedFlag ()
	{
		string key = !string.IsNullOrEmpty (_currentKey) ? _currentKey : DefaultAddressableKey;
		if (string.IsNullOrEmpty (key))
		{
			Debug.LogWarning ("[OpenWorldDownload] ClearDownloadedFlag: no key to clear.");
			return;
		}
		PlayerPrefs.DeleteKey (PlayerPrefsPrefix + key);
		PlayerPrefs.Save ();
		Debug.Log ($"[OpenWorldDownload] Cleared PlayerPrefs flag for '{key}'.");
	}

	void OnDestroy ()
	{
		Unsubscribe ();
		if (_instance == this) _instance = null;
	}

	/// <summary>
	/// Entry point. If <paramref name="addressableKey"/> is empty or the asset is
	/// already cached, <paramref name="onReady"/> is invoked synchronously and the
	/// panel never appears. Otherwise the panel takes over and onReady fires only
	/// after a successful download.
	/// </summary>
	public void RequestDownload (string addressableKey, Action onReady)
	{
		if (string.IsNullOrEmpty (addressableKey))
		{
			onReady?.Invoke ();
			return;
		}

		// The script's GameObject may have been disabled in the scene (panel
		// hidden until needed). Activate it so coroutines can run and the UI
		// becomes visible. This also fires Awake if it hasn't run yet.
		if (!gameObject.activeSelf)
		{
			gameObject.SetActive (true);
		}

		_currentKey = addressableKey;
		_onReady = onReady;

		bool flagged = PlayerPrefs.GetInt (PlayerPrefsPrefix + addressableKey, 0) == 1;
		if (Panel != null) Panel.SetActive (!flagged);
		SetStatus (flagged ? "Verifying..." : "Checking...");
		SetSize ("");
		SetProgress (0f, false);
		if (DownloadButton != null) DownloadButton.interactable = false;

		if (!EnsureDownloadManager ())
		{
			Debug.LogError ("[OpenWorldDownload] TrackDownloadManager.Instance is null. Cannot check status.");
			if (Panel != null) Panel.SetActive (true);
			SetStatus ("Download unavailable");
			SetIdleControlsVisible (true);
			if (DownloadButton != null) DownloadButton.interactable = true;
			return;
		}

		// If this key is already downloading from a previous open of the panel
		// (or because another part of the UI started it), jump straight to the
		// in-progress state and re-attach to the live job instead of running a
		// fresh status check.
		if (TrackDownloadManager.Instance.IsTrackDownloading (addressableKey))
		{
			AttachToInFlightDownload (addressableKey);
			return;
		}

		TrackDownloadManager.Instance.CheckDownloadStatus (addressableKey, OnStatusChecked);
	}

	/// <summary>
	/// Bind the panel to a download that is already in flight on the manager.
	/// Used when the panel re-opens while a previously started download is
	/// still running, so the user sees live progress instead of the idle
	/// download button.
	/// </summary>
	void AttachToInFlightDownload (string addressableKey)
	{
		Debug.Log ($"[OpenWorldDownload] Re-attaching to in-flight download for '{addressableKey}'.");
		_isDownloading = true;
		Subscribe ();
		if (Panel != null) Panel.SetActive (true);
		SetIdleControlsVisible (false);
		if (DownloadButton != null) DownloadButton.interactable = false;
		float currentProgress = TrackDownloadManager.Instance.GetCurrentProgress (addressableKey);
		SetProgress (currentProgress, true);
		SetStatus ("Downloading...");
		// Idempotent — the manager just re-emits the latest progress so the
		// slider syncs immediately rather than waiting for the next tick.
		TrackDownloadManager.Instance.DownloadTrack (addressableKey);
		StartCoroutine (MonitorDownloadProgress ());
	}

	void OnStatusChecked (bool isDownloaded, long size)
	{
		if (string.IsNullOrEmpty (_currentKey)) return;

		// Size==0 from Addressables can mean "cached" OR "key unresolved in editor /
		// Use Asset Database play mode where no real download ever existed".
		// Only trust the cached interpretation if our PlayerPrefs flag agrees —
		// the flag is set after a real download (per-track) or back-filled by
		// FirstTimeAssetDownloader after the SharedAssets bulk download succeeds.
		bool flagged = PlayerPrefs.GetInt (PlayerPrefsPrefix + _currentKey, 0) == 1;
		if (size == 0 && flagged && isDownloaded)
		{
			MarkComplete (announce: false);
			return;
		}

		if (size > 0 && flagged)
		{
			Debug.LogWarning ($"[OpenWorldDownload] Stale PlayerPrefs flag for '{_currentKey}'. Addressables still needs {TrackDownloadManager.FormatFileSize (size)}, so the flag is being cleared.");
			PlayerPrefs.DeleteKey (PlayerPrefsPrefix + _currentKey);
			PlayerPrefs.Save ();
			flagged = false;
		}

		string statusError = TrackDownloadManager.Instance != null ? TrackDownloadManager.Instance.LastStatusError : null;
		if (!string.IsNullOrEmpty (statusError))
		{
			Debug.LogError ($"[OpenWorldDownload] Addressables status check failed for '{_currentKey}': {statusError}");
			if (Panel != null) Panel.SetActive (true);
			SetSize ("");
			SetStatus ("Download unavailable");
			SetIdleControlsVisible (true);
			if (DownloadButton != null) DownloadButton.interactable = false;
			SetProgress (0f, false);
			return;
		}

		if (size > 0)
		{
			SetSize (TrackDownloadManager.FormatFileSize (size));
		}
		else
		{
			SetSize ("");
		}

		if (Panel != null) Panel.SetActive (true);
		SetStatus ("Download Required");
		SetIdleControlsVisible (true);
		if (DownloadButton != null) DownloadButton.interactable = true;
		SetProgress (0f, false);
	}

	void OnDownloadButtonClicked ()
	{
		if (_isDownloading) return;
		if (string.IsNullOrEmpty (_currentKey)) return;
		if (!EnsureDownloadManager ())
		{
			Debug.LogError ("[OpenWorldDownload] TrackDownloadManager.Instance is null. Cannot start download.");
			SetStatus ("Download unavailable");
			SetIdleControlsVisible (true);
			if (DownloadButton != null) DownloadButton.interactable = true;
			return;
		}

		_isDownloading = true;
		Subscribe ();
		// Hide the idle controls — only the progress slider (and percentage text)
		// remain visible while downloading. Re-shown if the download fails so the
		// user can retry. The button is also forced non-interactable as a belt-
		// and-braces guard in case the scene keeps the button GameObject visible
		// (e.g. it's wired up at a parent level).
		SetIdleControlsVisible (false);
		if (DownloadButton != null) DownloadButton.interactable = false;
		SetProgress (0f, true);
		SetStatus ("Downloading...");

		if (!TrackDownloadManager.Instance.DownloadTrack (_currentKey))
		{
			_isDownloading = false;
			Unsubscribe ();
			SetStatus ("Download busy - Tap to retry");
			SetProgress (0f, false);
			SetIdleControlsVisible (true);
			if (DownloadButton != null) DownloadButton.interactable = true;
			return;
		}

		StartCoroutine (MonitorDownloadProgress ());
	}

	bool EnsureDownloadManager ()
	{
		if (TrackDownloadManager.Instance != null) return true;

		GameObject downloadManager = new GameObject ("TrackDownloadManager");
		downloadManager.AddComponent<TrackDownloadManager> ();
		Debug.Log ("[OpenWorldDownload] Created new TrackDownloadManager instance");

		return TrackDownloadManager.Instance != null;
	}

	IEnumerator MonitorDownloadProgress ()
	{
		int monitorCount = 0;
		while (_isDownloading)
		{
			monitorCount++;
			if (DownloadProgressBar != null && DownloadProgressBar.gameObject.activeInHierarchy)
			{
				Debug.Log ($"[OpenWorldDownload] Monitor #{monitorCount}: progress={DownloadProgressBar.value:F3}");
			}

			yield return new WaitForSeconds (0.2f);

			if (monitorCount > 1000)
			{
				Debug.LogError ("[OpenWorldDownload] Monitor exceeded 1000 checks. Resetting download UI.");
				_isDownloading = false;
				Unsubscribe ();
				SetStatus ("Download Failed - Tap to retry");
				SetProgress (0f, false);
				SetIdleControlsVisible (true);
				if (DownloadButton != null) DownloadButton.interactable = true;
				break;
			}
		}
	}

	void SetIdleControlsVisible (bool visible)
	{
		if (DownloadButton != null) DownloadButton.gameObject.SetActive (visible);
		if (DownloadSizeText != null) DownloadSizeText.gameObject.SetActive (visible);
		// SetActive toggles can re-run layout passes on parents; reapply the
		// authored positions so the status / size texts don't drift on top of
		// each other.
		RestoreAuthoredLayout ();
	}

	void Subscribe ()
	{
		Unsubscribe ();
		if (TrackDownloadManager.Instance == null) return;
		TrackDownloadManager.Instance.OnDownloadProgress += OnProgress;
		TrackDownloadManager.Instance.OnDownloadComplete += OnComplete;
		TrackDownloadManager.Instance.OnDownloadFailed += OnFailed;
	}

	void Unsubscribe ()
	{
		if (TrackDownloadManager.Instance == null) return;
		TrackDownloadManager.Instance.OnDownloadProgress -= OnProgress;
		TrackDownloadManager.Instance.OnDownloadComplete -= OnComplete;
		TrackDownloadManager.Instance.OnDownloadFailed -= OnFailed;
	}

	void OnProgress (string key, float progress)
	{
		if (key != _currentKey) return;
		SetProgress (progress, true);
		SetStatus ("Downloading...");
	}

	void OnComplete (string key)
	{
		if (key != _currentKey) return;
		StartCoroutine (CompleteCoroutine ());
	}

	IEnumerator CompleteCoroutine ()
	{
		SetProgress (1f, true);
		SetStatus ("Download Complete");
		// Brief pause so the user actually sees 100% before the panel disappears.
		yield return new WaitForSeconds (0.3f);
		MarkComplete (announce: true);
	}

	void MarkComplete (bool announce)
	{
		PlayerPrefs.SetInt (PlayerPrefsPrefix + _currentKey, 1);
		PlayerPrefs.Save ();
		if (announce) Debug.Log ($"[OpenWorldDownload] {_currentKey} download complete and flagged.");

		_isDownloading = false;
		Unsubscribe ();
		if (Panel != null) Panel.SetActive (false);

		Action ready = _onReady;
		_onReady = null;
		_currentKey = null;
		ready?.Invoke ();
	}

	void OnFailed (string key, string error)
	{
		if (key != _currentKey) return;
		Debug.LogError ($"[OpenWorldDownload] Download failed for {key}: {error}");
		_isDownloading = false;
		Unsubscribe ();
		SetStatus ("Download Failed - Tap to retry");
		SetProgress (0f, false);
		// Bring back the button + size so the user can retry from idle state.
		SetIdleControlsVisible (true);
		if (DownloadButton != null) DownloadButton.interactable = true;
	}

	void SetStatus (string text)
	{
		if (DownloadStatusText != null) DownloadStatusText.text = text;
	}

	void SetSize (string text)
	{
		if (DownloadSizeText != null) DownloadSizeText.text = text;
	}

	void SetProgress (float value, bool visible)
	{
		float clamped = Mathf.Clamp01 (value);
		if (DownloadProgressBar != null)
		{
			DownloadProgressBar.gameObject.SetActive (visible);
			DownloadProgressBar.minValue = 0f;
			DownloadProgressBar.maxValue = 1f;
			DownloadProgressBar.value = clamped;
			DownloadProgressBar.SetValueWithoutNotify (clamped);
			RectTransform rect = DownloadProgressBar.GetComponent<RectTransform> ();
			if (rect != null)
			{
				UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild (rect);
			}
		}
		if (DownloadPercentageText != null)
		{
			DownloadPercentageText.text = visible ? $"{(clamped * 100f):F0}%" : "";
		}
		RestoreAuthoredLayout ();
		Canvas.ForceUpdateCanvases ();
	}
}
