using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameBalance;

/// <summary>
/// Main menu window.
/// Use MenuControllerNavigation component for controller support.
/// </summary>
public class MainMenuUI :WindowWithShowHideAnimators
{
	[Header("Main Buttons")]
	[SerializeField] Button StartMultiplayerButton;
	[SerializeField] Button StartGameButton;
	[SerializeField] Button SettingsButton;
	[SerializeField] Button ResultsButton;
	[SerializeField] Button QuitButton;
	
	[Header("Windows")]
	[SerializeField] Window MultiplayerWindow;
	[SerializeField] Window SelectTrackWindow;
	[SerializeField] Window SettingsWindow;
	[SerializeField] Window ResultsWindow;

	[Header("Quit Confirmation Panel")]
	[SerializeField] GameObject QuitConfirmPanel;
	[SerializeField] Button QuitConfirmButton;
	[SerializeField] Button NoButton;

	[Header("Track Unlock Notification")]
	[Tooltip("Reference to the track unlock notification panel")]
	[SerializeField] TrackPresetUI TrackUnlockNotificationUI;

	private readonly Queue<TrackPreset> pendingTrackUnlockNotifications = new Queue<TrackPreset>();

	// PlayerPrefs key for the snapshot of tracks that were already unlocked the
	// last time the main menu was shown. Comparing against this set lets us
	// detect newly-unlocked tracks regardless of how they got unlocked
	// (ad watch, race completion, top-3 finish, total tracks completed, money).
	private const string SeenUnlockedTracksKey = "MainMenuUI_SeenUnlockedTracks_v1";
	private const string SeenUnlockedTracksInitKey = "MainMenuUI_SeenUnlockedTracks_Init_v1";

	protected override void Awake ()
	{
		if (StartMultiplayerButton != null) StartMultiplayerButton.onClick.AddListener (StartMultiplayer);
		else Debug.LogWarning("MainMenuUI: StartMultiplayerButton is not assigned.", this);

		if (StartGameButton != null) StartGameButton.onClick.AddListener (StartGame);
		else Debug.LogWarning("MainMenuUI: StartGameButton is not assigned.", this);

		if (SettingsButton != null) SettingsButton.onClick.AddListener (Settings);
		else Debug.LogWarning("MainMenuUI: SettingsButton is not assigned.", this);

		if (ResultsButton != null) ResultsButton.onClick.AddListener (Results);
		else Debug.LogWarning("MainMenuUI: ResultsButton is not assigned.", this);

		if (QuitButton != null) QuitButton.onClick.AddListener (ShowQuitPanel);
		else Debug.LogWarning("MainMenuUI: QuitButton is not assigned.", this);

		if (QuitConfirmButton != null) QuitConfirmButton.onClick.AddListener (ConfirmQuit);
		else Debug.LogWarning("MainMenuUI: QuitConfirmButton is not assigned.", this);

		if (NoButton != null) NoButton.onClick.AddListener (HideQuitPanel);
		else Debug.LogWarning("MainMenuUI: NoButton is not assigned.", this);

		if (QuitConfirmPanel != null) QuitConfirmPanel.SetActive (false);

		PlayerProfile.OnAdWatchedForItem -= OnTrackUnlocked;
		PlayerProfile.OnAdWatchedForItem += OnTrackUnlocked;
		Debug.Log("[MainMenuUI] Subscribed to track unlock events");

		// CRITICAL: clear stale Open World session flags. Main menu reach hote hi
		// definitively koi session active nahi hai. Yeh flags Open World entry pe
		// re-set ho jate hain (OpenWorldMpConnector.StartFlow / OpenWorldButton ke
		// OnSelectCarAction closure se). Reset karne se ye scenarios fix hote hain:
		//
		// 1. App minimize karke wapas aana — Photon disconnect timeout → OnDisconnected
		//    → main menu load, par OnLeftRoom reliably fire nahi hota disconnect par,
		//    to IsOpenWorldSession=true stuck rehta tha. Race scene me OpenWorldHud +
		//    OpenWorldTimedInterstitialAd leak ho jate, aur LoadingScreenUI ka
		//    WaitForOpenWorldPlayerSpawn condition (IsMultiplayer && IsOpenWorldSession)
		//    accidentally trigger ho ke loading screen ko hang kar sakti thi.
		// 2. SkipCountdown agar pichli session se carry ho jaye (race start coroutine
		//    consume karne se pehle hi user exit kar de), to next race instantly start
		//    hota — countdown skip + cinematic skip.
		WorldLoading.IsOpenWorldSession = false;
		WorldLoading.SkipCountdown = false;

		base.Awake ();
	}

	private void StartGame ()
	{
		WorldLoading.IsMultiplayer = false;
		WindowsController.Instance.OpenWindow (SelectTrackWindow);
	}

	private void StartMultiplayer ()
	{
		WorldLoading.IsMultiplayer = true;
		WindowsController.Instance.OpenWindow (MultiplayerWindow);
	}

	private void Settings ()
	{
		WindowsController.Instance.OpenWindow (SettingsWindow);
	}

	private void Results ()
	{
		WindowsController.Instance.OpenWindow (ResultsWindow);
	}

	public void ShowQuitPanel ()
	{
		if (QuitConfirmPanel != null)
			QuitConfirmPanel.SetActive (true);
	}

	public bool IsQuitPanelOpen ()
	{
		return QuitConfirmPanel != null && QuitConfirmPanel.activeSelf;
	}

	public void HideQuitPanelPublic () => HideQuitPanel ();

	private void HideQuitPanel ()
	{
		if (QuitConfirmPanel != null)
			QuitConfirmPanel.SetActive (false);
	}

	private void ConfirmQuit ()
	{
#if UNITY_EDITOR
		UnityEditor.EditorApplication.isPlaying = false;
#else
		Application.Quit();
#endif
	}

	private void OnEnable()
	{
		DetectNewlyUnlockedTracks();
		ShowPendingTrackUnlockNotifications();
	}

	/// <summary>
	/// Detects tracks that became unlocked since the last time the main menu
	/// was shown and queues unlock notifications for them. This is needed
	/// because most unlock paths (track completion, top-3, count-based,
	/// money) don't fire <see cref="PlayerProfile.OnAdWatchedForItem"/>, so
	/// the menu would otherwise never know a new track was unlocked.
	/// </summary>
	private void DetectNewlyUnlockedTracks()
	{
		if (B.GameSettings == null || B.GameSettings.Tracks == null)
		{
			return;
		}

		HashSet<string> seenSet = LoadSeenUnlockedTracks();
		bool firstInit = !PlayerPrefs.HasKey(SeenUnlockedTracksInitKey);
		HashSet<string> currentUnlocked = new HashSet<string>();

		foreach (TrackPreset track in B.GameSettings.Tracks)
		{
			if (track == null) continue;
			if (!track.IsUnlocked) continue;

			currentUnlocked.Add(track.name);

			if (!firstInit && !seenSet.Contains(track.name))
			{
				pendingTrackUnlockNotifications.Enqueue(track);
				Debug.Log($"[MainMenuUI] 🎉 Detected newly unlocked track: '{track.TrackName}'");
			}
		}

		SaveSeenUnlockedTracks(currentUnlocked);
		if (firstInit)
		{
			// On the very first run we don't want to show notifications for
			// tracks that ship unlocked by default — just record them.
			PlayerPrefs.SetInt(SeenUnlockedTracksInitKey, 1);
		}
		PlayerPrefs.Save();
	}

	private static HashSet<string> LoadSeenUnlockedTracks()
	{
		HashSet<string> result = new HashSet<string>();
		string raw = PlayerPrefs.GetString(SeenUnlockedTracksKey, string.Empty);
		if (string.IsNullOrEmpty(raw)) return result;
		foreach (string name in raw.Split('|'))
		{
			if (!string.IsNullOrEmpty(name)) result.Add(name);
		}
		return result;
	}

	private static void SaveSeenUnlockedTracks(HashSet<string> set)
	{
		PlayerPrefs.SetString(SeenUnlockedTracksKey, string.Join("|", set));
	}

	private void OnDestroy()
	{
		PlayerProfile.OnAdWatchedForItem -= OnTrackUnlocked;
		Debug.Log("[MainMenuUI] Unsubscribed from track unlock events");
	}

	/// <summary>
	/// Called when an item is unlocked (via ad watch)
	/// Shows the track unlock notification if a track is unlocked
	/// </summary>
	private void OnTrackUnlocked(LockedContent unlockedItem)
	{
		// Check if the unlocked item is a track
		if (unlockedItem is TrackPreset unlockedTrack)
		{
			if (!unlockedTrack.IsUnlocked)
			{
				Debug.Log($"[MainMenuUI] Ad watched for '{unlockedTrack.TrackName}', but track is not fully unlocked yet");
				return;
			}

			Debug.Log($"[MainMenuUI] 🎉 Track UNLOCKED: '{unlockedTrack.TrackName}'");

			if (isActiveAndEnabled && gameObject.activeInHierarchy)
			{
				ShowTrackUnlockNotification(unlockedTrack);
			}
			else
			{
				pendingTrackUnlockNotifications.Enqueue(unlockedTrack);
				Debug.Log($"[MainMenuUI] Queued unlock notification for {unlockedTrack.TrackName} until main menu is visible");
			}
		}
	}

	private void ShowPendingTrackUnlockNotifications()
	{
		while (pendingTrackUnlockNotifications.Count > 0)
		{
			ShowTrackUnlockNotification(pendingTrackUnlockNotifications.Dequeue());
		}
	}

	private void ShowTrackUnlockNotification(TrackPreset unlockedTrack)
	{
		if (TrackUnlockNotificationUI != null)
		{
			Debug.Log($"[MainMenuUI] 📢 Showing unlock notification for {unlockedTrack.TrackName}");
			TrackUnlockNotificationUI.ShowUnlockedTrackNotification(unlockedTrack);
		}
		else
		{
			Debug.LogWarning("[MainMenuUI] ⚠️ TrackUnlockNotificationUI is not assigned!");
		}
	}

}
