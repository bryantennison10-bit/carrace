using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Linq;
using GameBalance;

/// <summary>
/// Select track menu. TODO Add Lock/Unlock tracks logic.
/// </summary>
public class SelectTrackUI :WindowWithShopLogic
{
	[SerializeField] Button NextTrackButton;
	[SerializeField] Button PrevTrackButton;
	[SerializeField] LineRenderer TrackPath;

	[Header("Path settings")]
	[SerializeField] float MaxRadius = 1.5f;
	[SerializeField] Window SelectCarkWindow;
	[SerializeField] float PathStep = 10;

	[Header("Track info")]
	[SerializeField] Image TrackIcon;
	[SerializeField] TextMeshProUGUI TrackNameText;
	[SerializeField] TextMeshProUGUI LapCountText;
	[SerializeField] TextMeshProUGUI RegimeText;
	[SerializeField] Image RegimeImage;
	
	[Header("Track Statistics")]
	[SerializeField] GameObject StatisticsPanel;
	[SerializeField] TextMeshProUGUI BestPositionText;
	[SerializeField] TextMeshProUGUI BestTimeText;
	
	[Header("Download UI")]
	[Tooltip("Panel containing download UI (button, progress bar, etc.)")]
	[SerializeField] GameObject DownloadPanel;
	[Tooltip("Button to start download")]
	[SerializeField] Button DownloadButton;
	[Tooltip("Progress bar slider (0-1)")]
	[SerializeField] UnityEngine.UI.Slider DownloadProgressBar;
	[Tooltip("Text showing download status (Ready/Downloading/Downloaded)")]
	[SerializeField] TextMeshProUGUI DownloadStatusText;
	[Tooltip("Text showing download size")]
	[SerializeField] TextMeshProUGUI DownloadSizeText;

	[Header("Animation")]
	[SerializeField] Vector2 LeftPoint = new Vector2(- 3840, 0);
	[SerializeField] Vector2 RightPoint = new Vector2(3840, 0);
	[SerializeField] float SpeedAnimation = 960;

	[Header("Window Animation")]
	[SerializeField] private Animator windowAnimator;
	[SerializeField] private AnimationClip openAnimationClip;
	[SerializeField] private AnimationClip closeAnimationClip;
	[SerializeField] private string openAnimationTrigger = "Open";
	[SerializeField] private string closeAnimationTrigger = "Close";

	bool IsMultiplayer;
	TrackPreset CurrentTrackPreset;
	int CurrentTrackIndex = 0;
	bool SubmitIsPressed = true;
	float lastHorizontalInput = 0f; // Track previous frame's input for edge detection
	bool WaitingForTrackStartRewardedAd;
	
	// Download state tracking
	private bool isTrackDownloaded = false;
	private bool isDownloading = false;
	private long downloadSize = 0;
	private bool downloadSizeTextInitialized = false;

	const string LapCaption = "Lap";
	const string LapsCaption = "Laps";
	const string LastPlayedTrackKey = "LastPlayedTrackIndex";
	const string RewardedAdGateTrackName = "MTB HIMALAYA";
	const string TrackStartRewardedPlacement = "TrackStartAfterMTB";

	public Action<TrackPreset> OnSelectTrackAction { get; set; }

	// Always show all tracks in selection UI, regardless of multiplayer/singleplayer mode
	List<TrackPreset> Tracks { get { return B.GameSettings.Tracks; } }

	void Awake()
	{
		// Initialize download manager early so OnEnable can subscribe to its events
		if (TrackDownloadManager.Instance == null)
		{
			GameObject downloadManager = new GameObject("TrackDownloadManager");
			downloadManager.AddComponent<TrackDownloadManager>();
			Debug.Log("[SelectTrack] Created new TrackDownloadManager instance");
		}
		
		// Ensure animator is disabled initially to prevent auto-play on Awake
		if (windowAnimator != null)
		{
			windowAnimator.enabled = false;
			Debug.Log("[SelectTrack] Animator disabled on Awake to prevent auto-play");
		}
	}

	// Use this for initialization
	void Start () {
		NextTrackButton.onClick.AddListener (NextTrack);
		PrevTrackButton.onClick.AddListener (PrevTrack);
		
		// Setup download button
		if (DownloadButton != null)
		{
			DownloadButton.onClick.AddListener(OnDownloadButtonClicked);
		}
		
		// Subscribe to events
		SubscribeToDownloadEvents();
	}

	void OnEnable ()
	{
		if (IsMultiplayer != WorldLoading.IsMultiplayer) {
			IsMultiplayer = WorldLoading.IsMultiplayer;
		}
		
		// Always load last played track index from PlayerPrefs
		CurrentTrackIndex = PlayerPrefs.GetInt(LastPlayedTrackKey, 0);
		// Ensure index is within valid range
		if (CurrentTrackIndex < 0 || CurrentTrackIndex >= Tracks.Count)
			CurrentTrackIndex = 0;
		
		Debug.Log($"[SelectTrack] OnEnable - Loaded track index: {CurrentTrackIndex}");
		SelectTrack (Tracks[CurrentTrackIndex]);
		
		// Re-subscribe to download events when window opens
		SubscribeToDownloadEvents();
		
		// Subscribe to ad watch event for instant panel refresh (persistent subscription)
		// First unsubscribe to avoid duplicate subscriptions
		PlayerProfile.OnAdWatchedForItem -= OnAdWatchedForTrack;
		PlayerProfile.OnAdWatchedForItem += OnAdWatchedForTrack;
		Debug.Log("[SelectTrack] ✅ Subscribed to OnAdWatchedForItem event");
		
		// Force refresh download status for current track when window opens
		// This catches any ad watch that happened while this window was inactive
		if (CurrentTrackPreset != null)
		{
			Debug.Log("[SelectTrack] Window opened - Force refreshing download status for " + CurrentTrackPreset.TrackName);
			if (CurrentTrackPreset.IsUnlocked && CurrentTrackPreset.IsDownloadable && !string.IsNullOrEmpty(CurrentTrackPreset.AddressableKey))
			{
				CheckTrackDownloadStatus(CurrentTrackPreset);
			}
			else if (CurrentTrackPreset.IsUnlocked)
			{
				// Non-downloadable but unlocked - just update UI
				UpdateDownloadUI();
			}
		}
	}
	
	void SubscribeToDownloadEvents()
	{
		if (TrackDownloadManager.Instance == null)
		{
			Debug.LogError("[SelectTrack] ❌ Cannot subscribe - TrackDownloadManager.Instance is NULL!");
			return;
		}
		
		// Unsubscribe first to avoid duplicates
		TrackDownloadManager.Instance.OnDownloadProgress -= HandleDownloadProgress;
		TrackDownloadManager.Instance.OnDownloadComplete -= HandleDownloadComplete;
		TrackDownloadManager.Instance.OnDownloadFailed -= HandleDownloadFailed;
		
		// Now subscribe
		TrackDownloadManager.Instance.OnDownloadProgress += HandleDownloadProgress;
		TrackDownloadManager.Instance.OnDownloadComplete += HandleDownloadComplete;
		TrackDownloadManager.Instance.OnDownloadFailed += HandleDownloadFailed;
		
		int progressSubs = TrackDownloadManager.Instance.GetProgressSubscriberCount();
		int completeSubs = TrackDownloadManager.Instance.GetCompleteSubscriberCount();
		Debug.Log($"[SelectTrack] ✅ Events subscribed! Progress: {progressSubs}, Complete: {completeSubs}");
	}
	
	/// <summary>
	/// Called when an ad is watched for unlocking an item.
	/// Refreshes the download panel if the unlocked item is the current track.
	/// (Notification is now shown by MainMenuUI when returning to main menu)
	/// </summary>
	void OnAdWatchedForTrack(LockedContent unlockedItem)
	{
		// Check if it's the currently displayed track
		if (unlockedItem is TrackPreset track && CurrentTrackPreset != null && CurrentTrackPreset == track)
		{
			Debug.Log($"[SelectTrack] 🎉 Ad watched for current track '{track.TrackName}' - Refreshing download panel");
			
			// Re-check the download status for the current track to refresh the UI immediately
			if (track.IsDownloadable && !string.IsNullOrEmpty(track.AddressableKey))
			{
				CheckTrackDownloadStatus(track);
			}
			else
			{
				// Non-downloadable track - ensure UI is correct
				UpdateDownloadUI();
			}
		}
		else if (CurrentTrackPreset != null && unlockedItem is TrackPreset)
		{
			Debug.Log($"[SelectTrack] Ad watched for different item, current track: {CurrentTrackPreset.TrackName}");
		}
	}
	
	void OnDisable()
	{
		// Unsubscribe from download events
		if (TrackDownloadManager.Instance != null)
		{
			TrackDownloadManager.Instance.OnDownloadProgress -= HandleDownloadProgress;
			TrackDownloadManager.Instance.OnDownloadComplete -= HandleDownloadComplete;
			TrackDownloadManager.Instance.OnDownloadFailed -= HandleDownloadFailed;
			Debug.Log("[SelectTrack] Download events unsubscribed");
		}
		
		// NOTE: We DO NOT unsubscribe from OnAdWatchedForItem event here.
		// Keeping the subscription active allows the callback to fire even when SelectTrackUI is inactive.
		// This ensures instant panel refresh when an ad is watched, even if the window is temporarily hidden.
		// The subscription is already guarded with unsubscribe-then-subscribe in OnEnable to prevent duplicates.
	}
	
	void OnApplicationFocus(bool hasFocus)
	{
		// When app regains focus, refresh track download UI
		// This handles the case where an ad was watched while the window was unfocused
		if (hasFocus && CurrentTrackPreset != null && gameObject.activeInHierarchy)
		{
			Debug.Log($"[SelectTrack] App gained focus - Refreshing UI for {CurrentTrackPreset.TrackName}");
			
			// Re-check download status for current track
			if (CurrentTrackPreset.IsDownloadable && !string.IsNullOrEmpty(CurrentTrackPreset.AddressableKey))
			{
				CheckTrackDownloadStatus(CurrentTrackPreset);
			}
			else
			{
				// Non-downloadable track - ensure UI is correct
				UpdateDownloadUI();
			}
		}
	}

	public override void Open ()
	{
		SubmitIsPressed = true;
		OnSelectTrackAction = null;
		
		// Play opening animation
		PlayOpenAnimation();
		
		base.Open ();
	}

	// ─── Animation Methods ────────────────────────────────────────────────────────

	private void PlayOpenAnimation()
	{
		if (windowAnimator == null)
		{
			Debug.LogWarning("[SelectTrack] windowAnimator is not assigned!");
			return;
		}

		// Enable animator only when we need to play animation
		windowAnimator.enabled = true;
		Debug.Log("[SelectTrack] Animator enabled for open animation");

		if (!string.IsNullOrEmpty(openAnimationTrigger))
		{
			windowAnimator.SetTrigger(openAnimationTrigger);
			Debug.Log($"[SelectTrack] Playing open animation: {openAnimationTrigger}");
		}
		else if (openAnimationClip != null)
		{
			windowAnimator.Play(openAnimationClip.name);
			Debug.Log($"[SelectTrack] Playing open animation clip: {openAnimationClip.name}");
		}
	}

	private void PlayCloseAnimation()
	{
		if (windowAnimator == null)
		{
			Debug.LogWarning("[SelectTrack] windowAnimator is not assigned!");
			return;
		}

		// Enable animator only when we need to play animation
		windowAnimator.enabled = true;
		Debug.Log("[SelectTrack] Animator enabled for close animation");

		if (!string.IsNullOrEmpty(closeAnimationTrigger))
		{
			windowAnimator.SetTrigger(closeAnimationTrigger);
			Debug.Log($"[SelectTrack] Playing close animation: {closeAnimationTrigger}");
		}
		else if (closeAnimationClip != null)
		{
			windowAnimator.Play(closeAnimationClip.name);
			Debug.Log($"[SelectTrack] Playing close animation clip: {closeAnimationClip.name}");
		}
	}

	public override void Close()
	{
		// Play closing animation
		PlayCloseAnimation();
		
		base.Close();
	}

	void Update ()
	{
		if (WindowsController.Instance == null || WindowsController.Instance.CurrentWindow != this)
		{
			return;
		}

		// Keyboard input - discrete key presses (one press = one track change)
		bool rightKeyPressed = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
		bool leftKeyPressed = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);

		// Controller input - detect rising edge (when axis crosses from neutral to pressed)
		float currentHorizontal = Input.GetAxis("Horizontal");
		bool controllerRightPressed = (lastHorizontalInput <= 0.5f && currentHorizontal > 0.5f);
		bool controllerLeftPressed = (lastHorizontalInput >= -0.5f && currentHorizontal < -0.5f);
		lastHorizontalInput = currentHorizontal;

		// Handle right input (keyboard or controller)
		if (rightKeyPressed || controllerRightPressed)
		{
			if (NextTrackButton != null && NextTrackButton.interactable)
			{
				NextTrackButton.onClick.Invoke();
				Debug.Log("[SelectTrack] Right pressed - Next track");
			}
		}
		// Handle left input (keyboard or controller)
		else if (leftKeyPressed || controllerLeftPressed)
		{
			if (PrevTrackButton != null && PrevTrackButton.interactable)
			{
				PrevTrackButton.onClick.Invoke();
				Debug.Log("[SelectTrack] Left pressed - Previous track");
			}
		}

		if (!Mathf.Approximately (Input.GetAxis ("Submit"), 0))
		{
			if (!SubmitIsPressed && SelectButton.interactable)
			{
				SelectButton.onClick.Invoke ();
			}
			SubmitIsPressed = true;
		}
		else
		{
			SubmitIsPressed = false;
		}
	}

	protected override void OnSelect ()
	{
		if (WaitingForTrackStartRewardedAd)
			return;

		// Check if downloadable track needs downloading
		if (CurrentTrackPreset != null && CurrentTrackPreset.IsDownloadable)
		{
			Debug.Log($"[SelectTrack] Checking {CurrentTrackPreset.TrackName} - IsDownloadable: {CurrentTrackPreset.IsDownloadable}, isTrackDownloaded: {isTrackDownloaded}");
			
			if (!isTrackDownloaded)
			{
				Debug.LogWarning($"[SelectTrack] Track not downloaded yet: {CurrentTrackPreset.TrackName}");
				// Optionally show a message to user
				if (DownloadStatusText != null)
				{
					DownloadStatusText.text = "Download track first!";
				}
				return;
			}
		}

		if (ShouldShowRewardedAdBeforeTrackStart())
		{
			ShowRewardedAdBeforeTrackStart();
			return;
		}
		
		ContinueTrackSelection();
	}

	bool ShouldShowRewardedAdBeforeTrackStart()
	{
		return false;
	}

	bool IsRewardedAdGateTrack(TrackPreset track)
	{
		if (track == null)
			return false;

		return string.Equals(track.TrackName, RewardedAdGateTrackName, StringComparison.OrdinalIgnoreCase) ||
			string.Equals(track.name, RewardedAdGateTrackName, StringComparison.OrdinalIgnoreCase);
	}

	void ShowRewardedAdBeforeTrackStart()
	{
		var adsManager = GoogleAdsManager.instance;
		if (adsManager == null)
		{
			Debug.LogError("[SelectTrack] GoogleAdsManager instance not found. Continuing without rewarded ad.");
			ContinueTrackSelection();
			return;
		}

		TrackPreset trackForAd = CurrentTrackPreset;
		int trackIndexForAd = CurrentTrackIndex;

		WaitingForTrackStartRewardedAd = true;
		if (SelectButton != null)
			SelectButton.interactable = false;

		Debug.Log($"[SelectTrack] Showing rewarded ad before starting track: {trackForAd.TrackName}");
		adsManager.ShowRewardedAd(() => OnTrackStartRewardedAdCompleted(trackForAd, trackIndexForAd), TrackStartRewardedPlacement);
	}

	void OnTrackStartRewardedAdCompleted(TrackPreset trackForAd, int trackIndexForAd)
	{
		WaitingForTrackStartRewardedAd = false;
		if (SelectButton != null)
			SelectButton.interactable = true;

		if (trackForAd == null)
			return;

		if (CurrentTrackPreset != trackForAd)
		{
			CurrentTrackIndex = trackIndexForAd;
			SelectTrack(trackForAd);
		}

		ContinueTrackSelection();
	}

	void ContinueTrackSelection()
	{
		Debug.Log($"[SelectTrack] Track {CurrentTrackPreset?.TrackName} selected successfully!");
		
		if (OnSelectTrackAction != null)
		{
			OnSelectTrackAction.SafeInvoke (CurrentTrackPreset);
		}
		else
		{
			WorldLoading.LoadingTrack = CurrentTrackPreset;
			WindowsController.Instance.OpenWindow (SelectCarkWindow);
		}
	}

	void NextTrack ()
	{
		int oldIndex = CurrentTrackIndex;
		CurrentTrackIndex = MathExtentions.LoopClamp (CurrentTrackIndex + 1, 0, Tracks.Count);
		Debug.Log($"NextTrack: {oldIndex} -> {CurrentTrackIndex} (Total: {Tracks.Count})");
		SelectTrack (Tracks[CurrentTrackIndex]);
	}

	void PrevTrack ()
	{
		int oldIndex = CurrentTrackIndex;
		CurrentTrackIndex = MathExtentions.LoopClamp (CurrentTrackIndex - 1, 0, Tracks.Count);
		Debug.Log($"PrevTrack: {oldIndex} -> {CurrentTrackIndex} (Total: {Tracks.Count})");
		SelectTrack (Tracks[CurrentTrackIndex]);
	}

	void SelectTrack (GameBalance.TrackPreset track)
	{
		CurrentTrackPreset = track;
		RefreshButtonState (CurrentTrackPreset);

		// Save current track index as last played track
		PlayerPrefs.SetInt(LastPlayedTrackKey, CurrentTrackIndex);
		PlayerPrefs.Save();
		Debug.Log($"[SelectTrack] 💾 Saved last played track index: {CurrentTrackIndex} ({track.TrackName})");

		// Reset download state and UI flags immediately based on track type.
		// Query the manager — a background download for this key may still be
		// running from before we switched tracks, in which case we should land
		// in the "downloading…" UI rather than the idle download button.
		downloadSizeTextInitialized = false; // Reset size calculation for new track
		isDownloading = TrackDownloadManager.Instance != null
			&& !string.IsNullOrEmpty(track.AddressableKey)
			&& TrackDownloadManager.Instance.IsTrackDownloading(track.AddressableKey);
		if (!track.IsUnlocked)
		{
			// Locked track — hide both panels immediately
			isTrackDownloaded = false;
			if (DownloadPanel != null) DownloadPanel.SetActive(false);
			if (StatisticsPanel != null) StatisticsPanel.SetActive(false);
		}
		else if (track.IsDownloadable && !string.IsNullOrEmpty(track.AddressableKey))
		{
			// Will be updated by CheckTrackDownloadStatus — default to false (not downloaded)
			// unless PlayerPrefs already confirms it
			isTrackDownloaded = PlayerPrefs.GetInt($"Track_Downloaded_{track.AddressableKey}", 0) == 1;
		}
		else
		{
			isTrackDownloaded = true; // built-in track
		}

		TrackIcon.sprite = track.TrackIcon;
		TrackNameText.text = track.TrackName;
		LapCountText.text = string.Format("{0} {1}",track.LapsCount.ToString (), (track.LapsCount == 1? LapCaption: LapsCaption));
		RegimeText.text = track.RegimeSettings.RegimeCaption;
		RegimeImage.sprite = track.RegimeSettings.RegimeImage;
		
		// Update track statistics panel (now uses correct isTrackDownloaded state)
		UpdateTrackStatistics(track);

		// Only draw track path if GameController is loaded (track downloaded)
		if (track.GameController != null && track.GameController.PositioningSystem != null)
		{
			var path = track.GameController.PositioningSystem.GetPathForVisual;
			path.Awake ();
			TrackPath.positionCount = (int)(path.Length / PathStep);

			float distance = 0;
			var allPosints = new List<Vector3> ();

			for (int i = 0; i < TrackPath.positionCount && distance < path.Length; i++)
			{
				var pathPoint = path.GetRoutePoint (distance);
				distance += PathStep;
				var position = new Vector3 (pathPoint.position.x, pathPoint.position.z, pathPoint.position.y);
				allPosints.Add (position);
			}

			float maxX = allPosints.Max (p => p.x.Abs ());
			float maxY = allPosints.Max (p => p.y.Abs ());

			float scale = Mathf.Max (maxX, maxY);
			scale = MaxRadius / scale;

			float minX = allPosints.Min (p => p.x);
			float minY = allPosints.Min (p => p.y);

			Vector3 offset = new Vector3 (minX, minY, 0);

			for (int i = 0; i < TrackPath.positionCount; i++)
			{
				TrackPath.SetPosition (i, (allPosints[i] - offset) * scale);
			}
		}
		else
		{
			// Track not loaded yet - hide/clear track path preview
			TrackPath.positionCount = 0;
			Debug.Log($"[SelectTrack] Track {track.TrackName} not yet loaded, skipping path preview");
		}
		
		// Check download status for downloadable tracks
		CheckTrackDownloadStatus(track);
	}
	
	void CheckTrackDownloadStatus(TrackPreset track)
	{
		// isDownloading and isTrackDownloaded already reset in SelectTrack()

		// Locked track — both panels already hidden in SelectTrack(), nothing to do
		if (!track.IsUnlocked)
			return;

		// Hide download panel for non-downloadable tracks
		if (!track.IsDownloadable || string.IsNullOrEmpty(track.AddressableKey))
		{
			if (DownloadPanel != null)
				DownloadPanel.SetActive(false);
			// isTrackDownloaded = true already set in SelectTrack
			return;
		}

		// Show correct UI immediately (isTrackDownloaded already set from PlayerPrefs in SelectTrack)
		UpdateDownloadUI();

		// If a background download for this track is already running (started
		// from a previous open of this window, or while showing a different
		// track), seed the progress bar with the latest value and start the
		// monitor coroutine so the UI tracks it.
		if (isDownloading && TrackDownloadManager.Instance != null)
		{
			float currentProgress = TrackDownloadManager.Instance.GetCurrentProgress(track.AddressableKey);
			if (DownloadProgressBar != null)
			{
				DownloadProgressBar.value = currentProgress;
				DownloadProgressBar.SetValueWithoutNotify(currentProgress);
			}
			if (DownloadStatusText != null)
			{
				SetTextWithoutLayout(DownloadStatusText, $"Downloading... {(currentProgress * 100f):F0}%");
			}
			// Kick the manager so it re-emits the latest progress on the events
			// (HandleDownloadProgress only updates UI if the key matches the
			// current track, so the re-emit is what binds this UI to the job).
			TrackDownloadManager.Instance.DownloadTrack(track.AddressableKey);
			StartCoroutine(MonitorDownloadProgress());
			return;
		}

		// Already confirmed downloaded from PlayerPrefs — no async check needed
		if (isTrackDownloaded)
		{
			Debug.Log($"[SelectTrack] {track.TrackName} - Already downloaded (from cache)");
			return;
		}
		
		// wasPreviouslyDownloaded already handled above — skip if true
		// Check if track is already downloaded via Addressables
		if (TrackDownloadManager.Instance != null)
		{
			// Store current track to compare in callback
			string checkingTrack = track.AddressableKey;
			
			TrackDownloadManager.Instance.CheckDownloadStatus(track.AddressableKey, 
				(isDownloaded, size) => {
					// Only update if we're still looking at the same track
					if (CurrentTrackPreset == null || CurrentTrackPreset.AddressableKey != checkingTrack)
					{
						Debug.Log($"[SelectTrack] Track changed during check, ignoring callback for {checkingTrack}");
						return;
					}
					
					bool playerPrefsConfirmed = PlayerPrefs.GetInt($"Track_Downloaded_{checkingTrack}", 0) == 1;
					
					if (size > 0)
					{
						// Addressables says there IS data to download — reliable, show download button
						isTrackDownloaded = false;
						downloadSize = size;
						// Clear any stale PlayerPrefs flag
						if (playerPrefsConfirmed)
						{
							PlayerPrefs.DeleteKey($"Track_Downloaded_{checkingTrack}");
							PlayerPrefs.Save();
						}
					}
					else
					{
						// size == 0 can mean "cached" OR "editor / Use Asset Database mode where
						// no real download ever existed". We only trust it as downloaded if the
						// per-track PlayerPrefs flag was set by FirstTimeAssetDownloader's
						// back-fill (after a real SharedAssets download) or by an explicit
						// per-track download finishing successfully.
						isTrackDownloaded = playerPrefsConfirmed;
						downloadSize = 0;
					}
					
					Debug.Log($"[SelectTrack] {track.TrackName} - Downloaded: {isTrackDownloaded} (Addressables: {isDownloaded}, Size: {size}, PlayerPrefs: {playerPrefsConfirmed})");
					
					// Reset size text initialization so it recalculates with the new size value
					downloadSizeTextInitialized = false;
					UpdateDownloadUI();
				});
		}
		else
		{
			// Fallback
			isTrackDownloaded = false;
			UpdateDownloadUI();
		}
	}
	
	void UpdateDownloadUI()
	{
		if (DownloadPanel == null)
		{
			Debug.LogWarning("[SelectTrack] UpdateDownloadUI: DownloadPanel is NULL!");
			return;
		}
		
		Debug.Log($"[SelectTrack] 🔄 UpdateDownloadUI: isDownloading={isDownloading}, isTrackDownloaded={isTrackDownloaded}");
		
		// Update based on download state
		if (isDownloading)
		{
			Debug.Log("[SelectTrack] 📥 State: DOWNLOADING");
			// Currently downloading
			DownloadPanel.SetActive(true);
			if (DownloadButton != null)
				DownloadButton.gameObject.SetActive(false);
			if (DownloadProgressBar != null)
			{
				DownloadProgressBar.gameObject.SetActive(true);
				// Ensure slider range is correct (0-1)
				DownloadProgressBar.minValue = 0f;
				DownloadProgressBar.maxValue = 1f;
				// Initialize slider to 0 when starting download
				DownloadProgressBar.value = 0f;
			}
			if (DownloadStatusText != null)
				SetTextWithoutLayout(DownloadStatusText, "Downloading... 0%");
		}
		else if (isTrackDownloaded)
		{
			Debug.Log("[SelectTrack] ✅ State: DOWNLOADED - Hiding panel");
			// Already downloaded - HIDE THE ENTIRE PANEL
			DownloadPanel.SetActive(false);
			Debug.Log($"[SelectTrack] Download panel active state: {DownloadPanel.activeSelf}");
		}
		else
		{
			Debug.Log("[SelectTrack] ⬇️ State: NOT DOWNLOADED - Showing download button");
			// Not downloaded - show download button, hide stats
			if (StatisticsPanel != null)
				StatisticsPanel.SetActive(false);
			DownloadPanel.SetActive(true);
			if (DownloadButton != null)
				DownloadButton.gameObject.SetActive(true);
			if (DownloadProgressBar != null)
				DownloadProgressBar.gameObject.SetActive(false);
			if (DownloadStatusText != null)
				SetTextWithoutLayout(DownloadStatusText, "Download Required");
			if (DownloadSizeText != null)
				SetTextWithoutLayout(DownloadSizeText, downloadSize > 0 ? TrackDownloadManager.FormatFileSize(downloadSize) : "Checking...");
		}
		
		// Force canvas update to ensure UI reflects changes immediately
		Canvas.ForceUpdateCanvases();
	}
	
	void OnDownloadButtonClicked()
	{
		if (CurrentTrackPreset == null || !CurrentTrackPreset.IsDownloadable) return;
		if (string.IsNullOrEmpty(CurrentTrackPreset.AddressableKey)) return;
		
		// Verify events are subscribed BEFORE starting download
		if (TrackDownloadManager.Instance == null)
		{
			Debug.LogError("[SelectTrack] ❌ TrackDownloadManager.Instance is NULL! Cannot download.");
			return;
		}
		
		// Re-subscribe to ensure connection (belt and suspenders)
		SubscribeToDownloadEvents();
		
		int subs = TrackDownloadManager.Instance.GetProgressSubscriberCount();
		Debug.Log($"[SelectTrack] 🚀 Starting download: {CurrentTrackPreset.AddressableKey} (Subscribers: {subs})");
		
		isDownloading = true;
		isTrackDownloaded = false;
		UpdateDownloadUI();
		
		TrackDownloadManager.Instance.DownloadTrack(CurrentTrackPreset.AddressableKey);
		
		// Start coroutine to monitor download progress
		StartCoroutine(MonitorDownloadProgress());
	}
	
	IEnumerator MonitorDownloadProgress()
	{
		Debug.Log("[SelectTrack] 🔍 MonitorDownloadProgress coroutine started");
		int monitorCount = 0;
		
		// Keep updating UI while downloading
		while (isDownloading)
		{
			monitorCount++;
			
			if (DownloadProgressBar != null && DownloadProgressBar.gameObject.activeInHierarchy)
			{
				Debug.Log($"[SelectTrack] 🔍 Monitor #{monitorCount}: isDownloading={isDownloading}, SliderValue={DownloadProgressBar.value:F3}, SliderActive={DownloadProgressBar.gameObject.activeSelf}");
			}
			else if (DownloadProgressBar != null)
			{
				Debug.LogWarning($"[SelectTrack] ⚠️ Monitor #{monitorCount}: ProgressBar exists but not active in hierarchy!");
			}
			else
			{
				Debug.LogError($"[SelectTrack] ❌ Monitor #{monitorCount}: ProgressBar is NULL!");
			}
			
			yield return new WaitForSeconds(0.2f);
			
			// Safety limit - don't monitor forever
			if (monitorCount > 1000)
			{
				Debug.LogError("[SelectTrack] Monitor exceeded 1000 iterations, stopping!");
				break;
			}
		}
		
		Debug.Log($"[SelectTrack] 🔍 Monitor complete after {monitorCount} checks. isTrackDownloaded={isTrackDownloaded}");
	}
	
	void HandleDownloadProgress(string trackKey, float progress)
	{
		Debug.Log($"[SelectTrack] 📨 HandleDownloadProgress called! trackKey={trackKey}, progress={progress:F3}");
		
		// Verify we're on the main thread
		if (!UnityEngine.Application.isPlaying)
		{
			Debug.LogError("[SelectTrack] ⚠️ Not on main thread!");
			return;
		}
		
		// Update progress bar - MUST be on main thread
		if (CurrentTrackPreset != null && CurrentTrackPreset.AddressableKey == trackKey)
		{
			Debug.Log($"[SelectTrack] ✅ Track matches current: {CurrentTrackPreset.TrackName}");
			
			if (DownloadProgressBar != null)
			{
				// Ensure slider is active and visible
				if (!DownloadProgressBar.gameObject.activeInHierarchy)
				{
					Debug.LogWarning("[SelectTrack] ⚠️ ProgressBar is not active! Activating...");
					DownloadProgressBar.gameObject.SetActive(true);
				}
				
				// Ensure slider range is set
				DownloadProgressBar.minValue = 0f;
				DownloadProgressBar.maxValue = 1f;
				
				// Force the value change
				float oldValue = DownloadProgressBar.value;
				DownloadProgressBar.value = progress;
				DownloadProgressBar.SetValueWithoutNotify(progress); // Also try this
				
				Debug.Log($"[SelectTrack] 📊 Slider: {oldValue:F3} -> {progress:F3} (Actual: {DownloadProgressBar.value:F3}) | {(progress * 100f):F1}%");
				
				// Force layout rebuild
				UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(DownloadProgressBar.GetComponent<RectTransform>());
			}
			else
			{
				Debug.LogWarning("[SelectTrack] ⚠️ DownloadProgressBar is NULL!");
			}
			
			if (DownloadStatusText != null)
			{
				SetTextWithoutLayout(DownloadStatusText, $"Downloading... {(progress * 100f):F0}%");
			}
			else
			{
				Debug.LogWarning("[SelectTrack] ⚠️ DownloadStatusText is NULL!");
			}
			
			// Force immediate canvas refresh
			Canvas.ForceUpdateCanvases();
			
			// Also mark for rebuild
			if (DownloadProgressBar != null)
			{
				UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild(DownloadProgressBar.GetComponent<RectTransform>());
			}
		}
		else
		{
			if (CurrentTrackPreset == null)
				Debug.LogWarning("[SelectTrack] CurrentTrackPreset is NULL in HandleDownloadProgress");
			else
				Debug.Log($"[SelectTrack] Track key mismatch: Current={CurrentTrackPreset.AddressableKey}, Event={trackKey}");
		}
	}
	
	void HandleDownloadComplete(string trackKey)
	{
		if (CurrentTrackPreset != null && CurrentTrackPreset.AddressableKey == trackKey)
		{
			Debug.Log($"[SelectTrack] 🎉 Download complete: {trackKey}");
			
			// Start coroutine to handle post-download actions
			StartCoroutine(CompleteDownloadCoroutine(trackKey));
		}
	}
	
	IEnumerator CompleteDownloadCoroutine(string trackKey)
	{
		Debug.Log($"[SelectTrack] 🎯 CompleteDownloadCoroutine started for {trackKey}");
		
		// Set progress bar to 100% first
		if (DownloadProgressBar != null)
		{
			DownloadProgressBar.value = 1f;
			Debug.Log($"[SelectTrack] Progress bar set to 100%: {DownloadProgressBar.value}");
		}
		if (DownloadStatusText != null)
		{
			SetTextWithoutLayout(DownloadStatusText, "Download Complete!");
		}
		
		// Smaller delay - just enough for Addressables to finish
		yield return new WaitForSeconds(0.2f);
		
		Debug.Log($"[SelectTrack] 🎯 Setting flags: isDownloading=false, isTrackDownloaded=true");
		
		// CRITICAL: Update state flags
		isDownloading = false;
		isTrackDownloaded = true;
		
		// Save download status persistently
		PlayerPrefs.SetInt($"Track_Downloaded_{trackKey}", 1);
		PlayerPrefs.Save();
		Debug.Log($"[SelectTrack] PlayerPrefs saved: Track_Downloaded_{trackKey} = 1");
		
		// Force UI refresh multiple times to ensure it updates
		Debug.Log($"[SelectTrack] 🎯 First UpdateDownloadUI call - isTrackDownloaded={isTrackDownloaded}");
		UpdateDownloadUI();
		
		yield return null; // Wait one frame
		
		Debug.Log($"[SelectTrack] 🎯 Second UpdateDownloadUI call");
		UpdateDownloadUI();
		
		yield return null; // Wait another frame
		
		Debug.Log($"[SelectTrack] 🎯 Third UpdateDownloadUI call with Canvas force update");
		UpdateDownloadUI();
		Canvas.ForceUpdateCanvases();
		
		bool panelHidden = DownloadPanel != null && !DownloadPanel.activeSelf;
		Debug.Log($"[SelectTrack] ✅ Complete! Panel exists: {DownloadPanel != null}, Panel hidden: {panelHidden}, isDownloading={isDownloading}, isTrackDownloaded={isTrackDownloaded}");
	}
	
	/// <summary>
	/// Set text value without triggering layout recalculation.
	/// For DownloadSizeText, calculates a fixed width on first actual size and keeps it constant.
	/// </summary>
	void SetTextWithoutLayout(TextMeshProUGUI textComponent, string newText)
	{
		if (textComponent == null) return;
		
		// Special handling for DownloadSizeText to maintain fixed width
		if (textComponent == DownloadSizeText)
		{
			var layoutElement = textComponent.GetComponent<LayoutElement>();
			if (layoutElement == null)
			{
				layoutElement = textComponent.gameObject.AddComponent<LayoutElement>();
			}
			
			// First time with actual size: measure and lock the width
			// Only initialize when we have a real size (not "Checking...")
			if (!downloadSizeTextInitialized && newText != "Checking...")
			{
				downloadSizeTextInitialized = true;
				
				// Measure the text width
				textComponent.text = newText;
				textComponent.ForceMeshUpdate();
				
				float measuredWidth = textComponent.GetPreferredValues(newText).x;
				float measuredHeight = textComponent.GetPreferredValues(newText).y;
				
				// Lock the size with padding
				layoutElement.preferredWidth = measuredWidth + 20;
				layoutElement.preferredHeight = measuredHeight;
				
				Debug.Log($"[SelectTrack] DownloadSizeText locked to width: {layoutElement.preferredWidth} for text: {newText}");
			}
			else if (!downloadSizeTextInitialized && newText == "Checking...")
			{
				// For "Checking..." don't lock yet, wait for actual size
				textComponent.text = newText;
				textComponent.ForceMeshUpdate();
			}
			else
			{
				// Size already locked, just update text
				textComponent.text = newText;
				textComponent.ForceMeshUpdate();
			}
		}
		else
		{
			// For other text elements, simple set without layout rebuild
			var layoutElement = textComponent.GetComponent<LayoutElement>();
			bool hadLayoutElement = layoutElement != null;
			
			if (layoutElement != null)
				layoutElement.enabled = false;
			
			textComponent.text = newText;
			textComponent.ForceMeshUpdate();
			
			if (hadLayoutElement && layoutElement != null)
				layoutElement.enabled = true;
		}
	}
	
	void HandleDownloadFailed(string trackKey, string error)
	{
		if (CurrentTrackPreset != null && CurrentTrackPreset.AddressableKey == trackKey)
		{
			Debug.LogError($"[SelectTrack] Download failed: {error}");
			isDownloading = false;
			UpdateDownloadUI();
			
			// Show error message to user
			if (DownloadStatusText != null)
			{
				SetTextWithoutLayout(DownloadStatusText, "Download Failed!");
			}
		}
	}
	
	void UpdateTrackStatistics(TrackPreset track)
	{
		// Hide stats completely if track is downloadable and not yet downloaded
		if (track.IsDownloadable && !isTrackDownloaded)
		{
			if (StatisticsPanel != null)
				StatisticsPanel.SetActive(false);
			return;
		}

		// Check if player has played this track before
		int bestPosition = PlayerProfile.GetBestPositionForTrack(track);
		float bestTime = PlayerProfile.GetRaceTimeForTrack(track);
		
		bool hasPlayedTrack = (bestPosition != -1) || (!Mathf.Approximately(bestTime, 0));
		
		// Show/hide statistics panel based on whether track has been played
		if (StatisticsPanel != null)
		{
			StatisticsPanel.SetActive(hasPlayedTrack);
		}
		
		if (hasPlayedTrack)
		{
			// Update best position text with ordinal suffix
			if (BestPositionText != null && bestPosition != -1)
			{
				BestPositionText.text = GetOrdinalSuffix(bestPosition);
			}
			else if (BestPositionText != null)
			{
				BestPositionText.text = "-";
			}
			
			// Update best time text
			if (BestTimeText != null && !Mathf.Approximately(bestTime, 0))
			{
				BestTimeText.text = bestTime.ToStringTime();
			}
			else if (BestTimeText != null)
			{
				BestTimeText.text = "-";
			}
		}
	}
	
	string GetOrdinalSuffix(int position)
	{
		if (position <= 0) return position.ToString();
		
		string suffix;
		switch (position % 100)
		{
			case 11:
			case 12:
			case 13:
				suffix = "th";
				break;
			default:
				switch (position % 10)
				{
					case 1:
						suffix = "st";
						break;
					case 2:
						suffix = "nd";
						break;
					case 3:
						suffix = "rd";
						break;
					default:
						suffix = "th";
						break;
				}
				break;
		}
		
		return position.ToString() + suffix;
	}
	
	/// <summary>
	/// Enable a scene in Build Settings (Editor only)
	/// </summary>
	void EnableSceneInBuildSettings(string sceneName)
	{
#if UNITY_EDITOR
		if (string.IsNullOrEmpty(sceneName))
		{
			Debug.LogWarning("[SelectTrack] Cannot enable scene - scene name is empty");
			return;
		}
		
		try
		{
			// Get current build settings scenes
			var scenes = UnityEditor.EditorBuildSettings.scenes;
			
			// Find the scene by name
			bool sceneFound = false;
			for (int i = 0; i < scenes.Length; i++)
			{
				if (scenes[i].path.Contains(sceneName))
				{
					if (!scenes[i].enabled)
					{
						scenes[i].enabled = true;
						sceneFound = true;
						Debug.Log($"[SelectTrack] ✅ Enabled scene in Build Settings: {sceneName}");
					}
					else
					{
						Debug.Log($"[SelectTrack] Scene already enabled in Build Settings: {sceneName}");
					}
					break;
				}
			}
			
			if (sceneFound)
			{
				// Save the modified scenes back to build settings
				UnityEditor.EditorBuildSettings.scenes = scenes;
			}
			else
			{
				Debug.LogWarning($"[SelectTrack] Scene not found in Build Settings: {sceneName}");
			}
		}
		catch (System.Exception e)
		{
			Debug.LogError($"[SelectTrack] Error enabling scene in Build Settings: {e.Message}");
		}
#else
		Debug.Log($"[SelectTrack] Scene enabling only works in Editor. Scene: {sceneName}");
#endif
	}
}
