using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon;

public class RaceEndGameStatisticsUI :MonoBehaviourPunCallbacks, IOnEventCallback
{
	[SerializeField] string MainMenuSceneName = "MainMenuScene";
	[SerializeField] Animator EndGameStatisticHolder;
	[SerializeField] Button RestartGameButton;
	[SerializeField] Button ExitToMainMenuButton;
	
	[Header("Full Result Panel")]
	[SerializeField] Button FullResultButton;
	[SerializeField] Button HideDetailsButton;
	[SerializeField] GameObject DetailedStatsPanel; // The panel containing Scroll View / Player stats

	[SerializeField] TextMeshProUGUI PositionText;

	[SerializeField] TextMeshProUGUI RaceTimeText;
	[SerializeField] TextMeshProUGUI PrevRaceTimeText;

	[SerializeField] TextMeshProUGUI BestLapText;
	[SerializeField] TextMeshProUGUI PrevBestLapText;

	[SerializeField] TextMeshProUGUI MoneyCaptionText;
	[SerializeField] TextMeshProUGUI CoinsRewardText;  // Display coins earned: "x2000"
	[SerializeField] Button DoubleRewardButton;

	[SerializeField] Color ResultWorseColor;
	[SerializeField] Color ResultBetterColor;

	[SerializeField] List<RaceRatingPlayerUI> Players = new List<RaceRatingPlayerUI>();
	
	[Header("Player Background Styling")]
	[Tooltip("Background image/sprite for human player UI")]
	[SerializeField] Sprite HumanPlayerBackgroundSprite;
	
	[Tooltip("Text color for human player")]
	[SerializeField] Color HumanPlayerTextColor = Color.black;
	
	[Header("GameObjects to Disable on Race End")]
	[Tooltip("These GameObjects will be disabled when race ends")]
	[SerializeField] GameObject[] ObjectsToDisableOnRaceEnd;
	
	private bool isRaceEnded = false;
	private bool endGameAnimationStarted = false;
	private bool playerLeftAfterRace = false; // Track if anyone left the room after race ended
	private bool doubleRewardClaimed = false;
	private bool waitingForDoubleRewardAd = false;
	private int currentRaceReward = 0;

	GameController GameController { get { return GameController.Instance; } }
	RaceEntity RaceEntity { get { return GameController.RaceEntity as RaceEntity; } }
	CarStatistic PlayerStatistics { get { return RaceEntity.PlayerStatistics; } }

	void OnEnable ()
	{
		SetupDoubleRewardButton();
		RefreshDoubleRewardButton();
	}

	public void Init ()
	{
		#if UNITY_EDITOR
		Debug.Log("[RaceEndGame] Init called!");
		#endif
		
		if (ExitToMainMenuButton != null)
		{
			ExitToMainMenuButton.onClick.AddListener (Exit);
			#if UNITY_EDITOR
			Debug.Log("[RaceEndGame] Exit button listener added");
			#endif
		}
		else
		{
			Debug.LogError("[RaceEndGame] ExitToMainMenuButton is NULL!");
		}
		
		GameController.OnEndGameAction += OnEndGame;

	// Enable restart button only for single player
	if (RestartGameButton != null)
	{
		// Hide restart button in multiplayer mode
		if (WorldLoading.IsMultiplayer)
		{
			RestartGameButton.gameObject.SetActive(false);
			#if UNITY_EDITOR
			Debug.Log("[RaceEndGame] Restart button hidden for multiplayer");
			#endif
		}
		else
		{
			RestartGameButton.onClick.AddListener(RestartGame);
			RestartGameButton.interactable = true;
			#if UNITY_EDITOR
			Debug.Log("[RaceEndGame] Restart button enabled for single player");
			#endif
		}
	}
	else
	{
		Debug.LogError("[RaceEndGame] RestartGameButton is NULL!");
	}
	
	// Subscribe to Photon events for multiplayer
	if (WorldLoading.IsMultiplayer)
	{
		PhotonNetwork.AddCallbackTarget(this);
	}
	
	// Setup Full Result button
	if (FullResultButton != null)
	{
		FullResultButton.onClick.AddListener (ShowDetailedStats);
	}
	
	// Setup Hide button
	if (HideDetailsButton != null)
	{
		HideDetailsButton.onClick.AddListener (HideDetailedStats);
	}
	
	// Initially hide detailed stats panel
	if (DetailedStatsPanel != null)
	{
		DetailedStatsPanel.SetActive(false);
	}

	SetupDoubleRewardButton();

	gameObject.SetActive (false);
}

	void SetupDoubleRewardButton ()
	{
		if (DoubleRewardButton == null)
		{
			DoubleRewardButton = FindDoubleRewardButton();
		}

		if (DoubleRewardButton == null)
		{
			Debug.LogWarning("[RaceEndGame] 2X Reward button not found. Assign DoubleRewardButton in Inspector if auto-detect misses it.");
			return;
		}

		DoubleRewardButton.onClick.RemoveListener(OnDoubleRewardClicked);
		DoubleRewardButton.onClick.AddListener(OnDoubleRewardClicked);
		DoubleRewardButton.interactable = false;
	}

	Button FindDoubleRewardButton ()
	{
		var buttons = GetComponentsInChildren<Button>(true);
		foreach (var button in buttons)
		{
			if (button == null)
			{
				continue;
			}

			string buttonName = button.name.ToUpperInvariant();
			if (IsDoubleRewardButtonText(buttonName))
			{
				return button;
			}

			var labels = button.GetComponentsInChildren<TextMeshProUGUI>(true);
			foreach (var label in labels)
			{
				if (label == null || string.IsNullOrEmpty(label.text))
				{
					continue;
				}

				string labelText = label.text.ToUpperInvariant();
				if (IsDoubleRewardButtonText(labelText))
				{
					return button;
				}
			}

			var legacyLabels = button.GetComponentsInChildren<Text>(true);
			foreach (var label in legacyLabels)
			{
				if (label == null || string.IsNullOrEmpty(label.text))
				{
					continue;
				}

				string labelText = label.text.ToUpperInvariant();
				if (IsDoubleRewardButtonText(labelText))
				{
					return button;
				}
			}
		}

		return null;
	}

	bool IsDoubleRewardButtonText (string value)
	{
		if (string.IsNullOrEmpty(value))
		{
			return false;
		}

		bool hasDoubleText = value.Contains("2X") || value.Contains("2 X") || value.Contains("X2") || value.Contains("DOUBLE");
		bool hasRewardText = value.Contains("REWARD") || value.Contains("COIN");
		return hasDoubleText && hasRewardText;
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
		
		return position + "<sup><size=50%>" + suffix + "</size></sup>";
	}
	
	void SetPlayerUITextColor(RaceRatingPlayerUI playerUI, Color textColor)
	{
		if (playerUI == null) return;
		
		// Get all TextMeshProUGUI components in the player UI
		var textComponents = playerUI.GetComponentsInChildren<TextMeshProUGUI>(true);
		foreach (var textComp in textComponents)
		{
			if (textComp != null)
			{
				textComp.color = textColor;
			}
		}
		
		// Also check for regular Text components
		var legacyTextComponents = playerUI.GetComponentsInChildren<Text>(true);
		foreach (var textComp in legacyTextComponents)
		{
			if (textComp != null)
			{
				textComp.color = textColor;
			}
		}
	}

	IEnumerator ShowEndGameCoroutine ()
	{
		if (!WorldLoading.HasLoadingParams)
		{
			yield break;
		}

		// Wait for all cars to finish — null cars are already gone (player disconnected), skip them.
		// Single-player: 20-second grace for stuck AI cars (wall me phans gayi, track se gir gayi).
		// Multiplayer ka apna StartFinishRaceTimer hai (GameController.cs), to wahan no extra timeout.
		float singlePlayerAiDeadline = Time.time + 20f;
		while (GameController.AllCars.Any(c => c != null && !c.PositioningCar.IsFinished))
		{
			if (!WorldLoading.IsMultiplayer && Time.time >= singlePlayerAiDeadline)
			{
				#if UNITY_EDITOR
				Debug.LogWarning ("[RaceEndGame] Single-player: AI cars stuck, force-finishing remaining to show end panel.");
				#endif
				foreach (var c in GameController.AllCars)
				{
					if (c != null && !c.PositioningCar.IsFinished)
					{
						c.PositioningCar.ForceFinish ();
					}
				}
				break;
			}
			yield return null;
		}

		// In multiplayer, PE.FinishRace (RaiseEvent) sets IsFinished immediately, but the
		// RPCOnFinishRace that carries the actual race time travels via PunRPC and may not
		// have been processed yet. Wait a short grace period so all TotalRaceTimes are set.
		if (WorldLoading.IsMultiplayer)
		{
			yield return new WaitForSeconds(0.75f);
		}

		RaceEntity.CheckRatingOfPlayers ();

		// Sort by TotalRaceTime ascending. Guard against TotalRaceTime still being 0 for a
		// remote car (e.g. RPC dropped / player disconnected) by treating 0 as last place.
		// Also exclude stats for cars whose GameObject was destroyed (player disconnected mid-race).
		var orderedCarsStatistics = RaceEntity.CarsStatistics
			.Where(c => c.Car != null)  // skip destroyed (disconnected) cars
			.OrderBy(c => c.TotalRaceTime > 0f ? c.TotalRaceTime : float.MaxValue)
			.ToList();
		// Re-append disconnected players at the very end so they still show in results
		var disconnectedStats = RaceEntity.CarsStatistics.Where(c => c.Car == null).ToList();
		orderedCarsStatistics.AddRange(disconnectedStats);
		float firstPlayerTime = orderedCarsStatistics.Count > 0 ? orderedCarsStatistics[0].TotalRaceTime : 0f;

		// Hide all player UIs first
		foreach (var p in Players)
		{
			if (p != null)
			{
				p.SetActive(false);
			}
		}

		// Assign UI to each player based on race position
		for (int i = 0; i < orderedCarsStatistics.Count; i++)
		{
			var carStat = orderedCarsStatistics[i];
			bool isHumanPlayer = carStat == RaceEntity.PlayerStatistics;
			
			// Check if we have enough player UIs
			if (i >= Players.Count)
			{
				#if UNITY_EDITOR
				Debug.LogWarning($"[RaceEndGame] Not enough player UI slots! Need {orderedCarsStatistics.Count}, have {Players.Count}");
				#endif
				break;
			}
			
			RaceRatingPlayerUI playerUI = Players[i];
			
			if (playerUI == null)
			{
				continue;
			}

			// Activate the UI
			playerUI.SetActive(true);

			// Set background for human player only
			if (isHumanPlayer && HumanPlayerBackgroundSprite != null)
			{
				var bgImage = playerUI.GetComponent<Image>();
				if (bgImage == null)
				{
					// Try to find background image in first child
					if (playerUI.transform.childCount > 0)
					{
						bgImage = playerUI.transform.GetChild(0).GetComponent<Image>();
					}
				}
				
				if (bgImage != null)
				{
					// Human player - set special background sprite
					bgImage.sprite = HumanPlayerBackgroundSprite;
					bgImage.color = Color.white;
				}
			}
			
			// Set text color for human player only
			if (isHumanPlayer)
			{
				SetPlayerUITextColor(playerUI, HumanPlayerTextColor);
			}

			string raceTime = carStat.TotalRaceTime.ToStringTime();
			playerUI.UpdateData(carStat.PlayerName, i + 1, raceTime, carStat.CarName);
		}

		int money = 0;

		if (WorldLoading.HasLoadingParams) {
			var playerStatistics = RaceEntity.PlayerStatistics;
			var playerPosition = orderedCarsStatistics.IndexOf(RaceEntity.PlayerStatistics);
			var positionsCount = orderedCarsStatistics.Count;
			
			// Set player position text
			if (PositionText != null)
			{
				PositionText.text = GetOrdinalSuffix(playerPosition + 1);
			}
			
			money = (((float)(positionsCount - playerPosition) / (float)positionsCount) * WorldLoading.LoadingTrack.MoneyForFirstPlace).ToInt ();

			money = Mathf.RoundToInt(money * 0.01f) * 100; //* 0.01f and * 100, Rounding money to hundreds

			// Apply Boost Token bonus (x2) if player activated it before this race
			if (PlayerPrefs.GetInt(DailyMissionManager.KEY_BOOST_ACTIVE, 0) == 1)
			{
				money = Mathf.RoundToInt(money * 2f * 0.01f) * 100;
				PlayerPrefs.SetInt(DailyMissionManager.KEY_BOOST_ACTIVE, 0);
				PlayerPrefs.Save();
			}

			//If the first place is taken, then mark the track as completed
			if (playerPosition == 0)
			{
				PlayerProfile.SetTrackAsComplited (WorldLoading.LoadingTrack);
			}
			//If the player finishes in top 3 (podium), mark the track as top-3 completed
			if (playerPosition < 3)
			{
				PlayerProfile.SetTrackAsTop3Completed (WorldLoading.LoadingTrack);
			}
			// Always count any race finish for unlock progress
			PlayerProfile.AddTracksPlayed ();
			GameBalance.FreeRewardPanelController.MarkFirstRaceCompleted ();
			
			// Save best position (1-based: 1st, 2nd, 3rd, etc.)
			int currentPosition = playerPosition + 1;
			int previousBestPosition = PlayerProfile.GetBestPositionForTrack(WorldLoading.LoadingTrack);
			// Save if first time playing or if better position achieved
			if (previousBestPosition == -1 || currentPosition < previousBestPosition)
			{
				PlayerProfile.SetBestPositionForTrack(WorldLoading.LoadingTrack, currentPosition);
			}
			#if UNITY_EDITOR
			Debug.Log ($"[RaceStats] Race finished. Total races played: {PlayerProfile.GetTracksPlayedCount()}");
			#endif

			// Notify special event manager directly — most reliable path
			if (SpecialEventManager.Instance != null)
			{
				int pendingIdx = PlayerPrefs.GetInt("SpecialEvent_PendingRaceIdx", -1);
				#if UNITY_EDITOR
				Debug.Log ($"[RaceStats] Notifying SpecialEventManager. PendingRaceIdx={pendingIdx}");
				#endif
				SpecialEventManager.Instance.OnRaceEndedFromUI();
			}

			// Notify daily mission system (playerPosition is 0-indexed: 0 = 1st place)
			DailyMissionManager.Instance?.OnRaceFinished(playerPosition, WorldLoading.IsMultiplayer, WorldLoading.LoadingTrack.SceneName);
		}

		//Inc money
		PlayerProfile.Money += money;
		currentRaceReward = money;
		doubleRewardClaimed = false;
		waitingForDoubleRewardAd = false;
		RefreshDoubleRewardButton();

		var carCaption = WorldLoading.PlayerCar ? WorldLoading.PlayerCar.CarCaption : GameController.PlayerCar.gameObject.name;

		var prevBestRaceTime = PlayerProfile.GetRaceTimeForTrack(WorldLoading.LoadingTrack);
		var prevBestLapTime = PlayerProfile.GetBestLapForTrack(WorldLoading.LoadingTrack);

		float bestRaceTimeDiff = PlayerStatistics.TotalRaceTime - prevBestRaceTime;
		float bestLapTimeDiff = PlayerStatistics.BestLapTime - prevBestLapTime;

		bool prevRaceTimeIsZero = Mathf.Approximately(prevBestRaceTime, 0);
		bool prevLapTimeIsZero = Mathf.Approximately(prevBestLapTime, 0);

		//Get prev best of the race time result and save current if better.
		PrevRaceTimeText.text = string.Format ("{0}\n{1}{2}",
													prevBestRaceTime.ToStringTime (),
													bestRaceTimeDiff > 0 && !prevRaceTimeIsZero ? "+" : "-",
													bestRaceTimeDiff.ToStringTime ()
		);

		if (bestRaceTimeDiff < 0 || prevRaceTimeIsZero)
		{
			PlayerProfile.SetRaceTimeForTrack (WorldLoading.LoadingTrack, PlayerStatistics.TotalRaceTime);
			PrevRaceTimeText.color = ResultBetterColor;
		}
		else
		{
			PrevRaceTimeText.color = ResultWorseColor;
		}

		//Get prev best of the lap time result and save current if better.
		PrevBestLapText.text = string.Format ("{0}\n{1}{2}",
													prevBestLapTime.ToStringTime (),
													bestLapTimeDiff > 0 && !prevLapTimeIsZero ? "+" : "-",
													bestLapTimeDiff.ToStringTime ()
		);

		//Check race time
		if (bestLapTimeDiff < 0 || prevLapTimeIsZero)
		{
			PlayerProfile.SetBestLapForTrack (WorldLoading.LoadingTrack, PlayerStatistics.BestLapTime);
			PrevBestLapText.color = ResultBetterColor;
		}
		else
		{
			PrevBestLapText.color = ResultWorseColor;
		}


		PlayerProfile.RaceTime += Mathf.RoundToInt (PlayerStatistics.TotalRaceTime);

		//Get prev total score best result and save current if better.
		var distance = (int)PositioningSystem.PositioningAndAiPath.Length * WorldLoading.LapsCount;
		PlayerProfile.TotalDistance += distance;

		//Show on screen current statistics
		MoneyCaptionText.text = string.Format("+{0}", money);
		if (CoinsRewardText != null)
		{
			CoinsRewardText.text = string.Format("x{0}", money);
		}
		RaceTimeText.text = PlayerStatistics.TotalRaceTime.ToStringTime ();
		BestLapText.text = PlayerStatistics.BestLapTime.ToStringTime ();
	}

	public void OnDoubleRewardClicked ()
	{
		if (doubleRewardClaimed || waitingForDoubleRewardAd || currentRaceReward <= 0)
		{
			return;
		}

		var adsManager = GoogleAdsManager.instance;
		if (adsManager == null)
		{
			Debug.LogWarning("[RaceEndGame] GoogleAdsManager not found for 2X reward.");
			return;
		}

		waitingForDoubleRewardAd = true;
		RefreshDoubleRewardButton();
		adsManager.ShowRewardedAd(OnDoubleRewardAdCompleted, "RaceEndDoubleReward");
	}

	void OnDoubleRewardAdCompleted ()
	{
		if (doubleRewardClaimed || currentRaceReward <= 0)
		{
			waitingForDoubleRewardAd = false;
			RefreshDoubleRewardButton();
			return;
		}

		PlayerProfile.Money += currentRaceReward;
		currentRaceReward *= 2;
		doubleRewardClaimed = true;
		waitingForDoubleRewardAd = false;

		MoneyCaptionText.text = string.Format("+{0}", currentRaceReward);
		if (CoinsRewardText != null)
		{
			CoinsRewardText.text = string.Format("x{0}", currentRaceReward);
		}

		RefreshDoubleRewardButton();
	}

	void RefreshDoubleRewardButton ()
	{
		if (DoubleRewardButton == null)
		{
			DoubleRewardButton = FindDoubleRewardButton();
		}

		if (DoubleRewardButton != null)
		{
			DoubleRewardButton.interactable = currentRaceReward > 0 && !doubleRewardClaimed && !waitingForDoubleRewardAd;
		}
	}

	void OnEndGame ()
	{
		if (endGameAnimationStarted)
		{
			return;
		}

		isRaceEnded = true;
		gameObject.SetActive (true);
		ForceRaceEndUIVisible ();

		// Disable specified objects right away
		DisableSpecifiedGameObjects();

		ShowEndGamePanelNow ();
		StartCoroutine (ShowEndGameThenAnimate ());
	}

	IEnumerator ShowEndGameThenAnimate ()
	{
		// Fill results after the panel is already visible. Mobile builds can hit rare
		// timing waits here, so the player should never be left without the end panel.
		yield return StartCoroutine (ShowEndGameCoroutine ());
		ForceRaceEndUIVisible ();
		RefreshDoubleRewardButton ();
	}

	void ShowEndGamePanelNow ()
	{
		endGameAnimationStarted = true;
		if (EndGameStatisticHolder != null)
		{
			EndGameStatisticHolder.gameObject.SetActive (true);
			EndGameStatisticHolder.ResetTrigger (C.HideTrigger);
			EndGameStatisticHolder.SetTrigger (C.ShowTrigger);
		}

		if (ExitToMainMenuButton != null)
		{
			ExitToMainMenuButton.gameObject.SetActive (true);
			ExitToMainMenuButton.interactable = true;
			ExitToMainMenuButton.Select ();
		}
	}

	void ForceRaceEndUIVisible ()
	{
		var uiToggle = FindObjectOfType<UIToggleController> ();
		if (uiToggle != null)
		{
			uiToggle.ForceShowAllUI ();
		}

		var canvases = GetComponentsInParent<Canvas> (true);
		foreach (var canvas in canvases)
		{
			if (canvas != null)
			{
				canvas.gameObject.SetActive (true);
				canvas.enabled = true;
			}
		}

		var canvasGroups = GetComponentsInParent<CanvasGroup> (true);
		foreach (var canvasGroup in canvasGroups)
		{
			if (canvasGroup != null)
			{
				canvasGroup.alpha = 1f;
				canvasGroup.interactable = true;
				canvasGroup.blocksRaycasts = true;
			}
		}
	}
	
	void LateUpdate()
	{
		// Keep objects disabled every frame while race is ended
		if (isRaceEnded)
		{
			DisableSpecifiedGameObjects();
		}
	}
	
	void DisableSpecifiedGameObjects()
	{
		if (ObjectsToDisableOnRaceEnd != null && ObjectsToDisableOnRaceEnd.Length > 0)
		{
			foreach (var obj in ObjectsToDisableOnRaceEnd)
			{
				if (obj != null)
				{
					Transform objTransform = obj.transform;
					if (obj == gameObject || transform.IsChildOf (objTransform) || objTransform.IsChildOf (transform))
					{
						continue;
					}

					// Force disable - don't check if already disabled to avoid flicker
					if (obj.activeSelf)
					{
						obj.SetActive(false);
					}
					
					// Disable all components that might show UI
					var animators = obj.GetComponentsInChildren<Animator>(true);
					foreach (var anim in animators)
					{
						if (anim != null && anim.enabled)
						{
							anim.enabled = false;
						}
					}
					
					var canvasGroups = obj.GetComponentsInChildren<CanvasGroup>(true);
					foreach (var cg in canvasGroups)
					{
						if (cg != null)
						{
							cg.alpha = 0;
							cg.interactable = false;
							cg.blocksRaycasts = false;
						}
					}
				}
			}
		}
	}
	
	IEnumerator KeepDisabledCoroutine()
	{
		// Not needed anymore - using LateUpdate instead
		yield break;
	}
	
	IEnumerator DisableGameObjectsCoroutine()
	{
		// This method is now replaced by DisableSpecifiedGameObjects() in LateUpdate
		yield break;
	}

	void RestartGame ()
	{
		#if UNITY_EDITOR
		Debug.Log("[RaceEndGame] Restart button clicked!");
		#endif

		if (!WorldLoading.IsMultiplayer)
		{
			ShowRaceEndInterstitialThen(RestartSinglePlayerRace, "RaceEndRestart");
			return;
		}
		
		// Check if multiplayer mode
		if (WorldLoading.IsMultiplayer)
		{
			// If someone left after the race ended, restart is not possible
			if (playerLeftAfterRace)
			{
				MessageBox.Show("A player has left the room.\nRestart is not possible.", null, null, "", "OK");
				return;
			}

			// Check if player is host
			if (PhotonNetwork.IsMasterClient)
			{
				#if UNITY_EDITOR
				Debug.Log("[RaceEndGame] Host sending restart event to all players");
				#endif
				// Send restart event to all players (including self)
				PhotonNetwork.RaiseEvent(PE.RestartRace, null, 
					new RaiseEventOptions() { Receivers = ReceiverGroup.All }, 
					SendOptions.SendReliable);
			}
			else
			{
				// Show message to non-host players
				#if UNITY_EDITOR
				Debug.Log("[RaceEndGame] Non-host player clicked restart - showing message");
				#endif
				MessageBox.Show("Please ask the room host to restart the race.", null, null, "", "OK");
			}
		}
		else
		{
			// Single player mode - just restart
			RestartSinglePlayerRace();
		}
	}

	void Exit ()
	{
		#if UNITY_EDITOR
		Debug.Log("[RaceEndGame] Exit button clicked!");
		#endif
		ShowRaceEndInterstitialThen(ExitToMainMenu, "RaceEndNext");
	}

	void ShowRaceEndInterstitialThen (System.Action nextAction, string placement)
	{
		var adsManager = GoogleAdsManager.instance;
		if (adsManager == null)
		{
			nextAction?.Invoke();
			return;
		}

		adsManager.ShowInterstitialAd(nextAction, placement);
	}

	void RestartSinglePlayerRace ()
	{
		isRaceEnded = false;
		LoadingScreenUI.ReloadCurrentScene();
	}

	void ExitToMainMenu ()
	{
		isRaceEnded = false; // Stop LateUpdate from disabling

		// For multiplayer: Don't leave the room - just go back to the lobby
		// This keeps players connected and allows them to see the room UI with other players
		if (WorldLoading.IsMultiplayer && PhotonNetwork.InRoom)
		{
			Debug.Log("[RaceEndGame] Multiplayer mode - returning to lobby (staying in room)");
			// Load the main menu scene to show LobbyManager/InRoomUI
			// Players remain in the room and can see other players
		}

		LoadingScreenUI.LoadScene (MainMenuSceneName);
	}
	
	void ShowDetailedStats ()
	{
		if (DetailedStatsPanel != null)
		{
			DetailedStatsPanel.SetActive(true);
			#if UNITY_EDITOR
			Debug.Log("[RaceEndGame] Showing detailed statistics panel");
			#endif
		}
		
		// Optionally hide the Full Result button itself
		if (FullResultButton != null)
		{
			FullResultButton.gameObject.SetActive(false);
		}
	}
	
	void HideDetailedStats ()
	{
		if (DetailedStatsPanel != null)
		{
			DetailedStatsPanel.SetActive(false);
			#if UNITY_EDITOR
			Debug.Log("[RaceEndGame] Hiding detailed statistics panel");
			#endif
		}
		
		// Show Full Result button again
		if (FullResultButton != null)
		{
			FullResultButton.gameObject.SetActive(true);
		}
	}

	public override void OnPlayerLeftRoom (Player otherPlayer)
	{
		// Someone left after the race — mark so host sees the message on restart
		if (isRaceEnded)
		{
			playerLeftAfterRace = true;
		}
	}

	void OnDestroy ()
	{
		if (GameController.Instance != null)
		{
			GameController.OnEndGameAction -= OnEndGame;
		}
		
		// Unsubscribe from Photon events
		if (WorldLoading.IsMultiplayer)
		{
			PhotonNetwork.RemoveCallbackTarget(this);
		}
	}
	
	// IOnEventCallback implementation
	public void OnEvent(EventData photonEvent)
	{
		// Listen for restart event from host
		if (photonEvent.Code == PE.RestartRace)
		{
			#if UNITY_EDITOR
			Debug.Log("[RaceEndGame] Restart event received - reloading scene");
			#endif
			isRaceEnded = false;
			LoadingScreenUI.ReloadCurrentScene();
		}
	}
}
