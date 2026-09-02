using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameBalance;
using TMPro;

/// <summary>
/// Select car menu.
/// </summary>
public class SelectCarMenuUI :WindowWithShopLogic
{
	[SerializeField] Button SetNextCarButton;
	[SerializeField] Button SetPrevCarButton;
	[SerializeField] TextMeshProUGUI CarCaptionText;
	[SerializeField] Transform CarPosition;
	[SerializeField] CarParamsUI CarParammsPanel;
	[SerializeField] CarSetColorUI CarSetColorPanel;
	[SerializeField] Button SelectParamsPanelButton;
	[SerializeField] Button SelectColorPanelButton;

	[Header("Booster & Powerup Toggles")]
	[SerializeField] Button  coinBoosterButton;
	[SerializeField] GameObject coinBoosterTick;   // checkmark shown when active
	[SerializeField] Button  randomPowerupButton;
	[SerializeField] GameObject randomPowerupTick; // checkmark shown when active

	[Header("Booster & Powerup Ad Offer")]
	[SerializeField] GameObject powerupAdPanel;
	[SerializeField] TextMeshProUGUI powerupAdTitleText;
	[SerializeField] TextMeshProUGUI powerupAdMessageText;
	[SerializeField] Button powerupAdYesButton;
	[SerializeField] Button powerupAdNoButton;
	[SerializeField] string coinBoosterAdTitle = "2X COIN REWARD ACTIVATION";
	[SerializeField] string coinBoosterAdMessage = "Do you want to get 2x coins for your next race?";
	[SerializeField] string randomPowerupAdTitle = "FREE POWERUP ACTIVATION";
	[SerializeField] string randomPowerupAdMessage = "Do you want to get a random powerup for your next race?";

	[SerializeField] Transform SelectedButtonBackground;
	[SerializeField] RectTransform ShownPanelPos;
	[SerializeField] RectTransform HiddenPanelPos;
	[SerializeField] float MovePanelsSpeed;

	bool IsMultiplayer;
	int CurrentCarIndex;
	CarPreset SelectedCar;
	GameObject CarInScene;
	Coroutine MovePanelsCoroutine;
	Coroutine AdUnlockTimeoutCoroutine;
	bool SubmitIsPressed = true;
	bool AdUnlockInProgress;
	PendingPowerupAdReward PendingPowerupReward = PendingPowerupAdReward.None;
	bool PowerupRewardAdInProgress;

	List<CarPreset> Cars { get { return WorldLoading.IsMultiplayer? B.MultiplayerSettings.AvailableCarsForMultiplayer: WorldLoading.AvailableCars; } }
	public Action<CarPreset> OnSelectCarAction { get; set; }

	// Set by OpenWorldButton before opening this menu. When true, the booster /
	// random-powerup buttons next to Select are hidden because Open World mode
	// does not run a normal race with those rewards. Reset in OnDisable so the
	// next normal-race opening shows the buttons again.
	public bool IsOpenWorldFlow { get; set; }

	private const string SAVED_CAR_INDEX_KEY = "SavedCarIndex";

	enum PendingPowerupAdReward
	{
		None,
		CoinBooster,
		RandomPowerup
	}

	protected override void Awake ()
	{
		// Setup button listeners
		SetNextCarButton.onClick.AddListener (NextCar);
		SetPrevCarButton.onClick.AddListener (PrevCar);
		SelectParamsPanelButton.onClick.AddListener (OnSelectParamsPanel);
		SelectColorPanelButton.onClick.AddListener (OnSelectColorPanel);

		if (coinBoosterButton   != null) coinBoosterButton.onClick.AddListener(OnCoinBoosterToggle);
		if (randomPowerupButton != null) randomPowerupButton.onClick.AddListener(OnRandomPowerupToggle);
		SetupPowerupAdPanel();
		
		// NOTE: SelectButton's onClick is managed by RefreshButtonState() in parent class
	}

	private void OnEnable()
	{
		SetupPowerupAdPanel();
		HidePowerupAdPanel();

		if (IsMultiplayer != WorldLoading.IsMultiplayer)
		{
			IsMultiplayer = WorldLoading.IsMultiplayer;
			// Try to load saved car index, default to 0 if not found
			CurrentCarIndex = PlayerPrefs.GetInt(SAVED_CAR_INDEX_KEY, 0);
			// Ensure the index is valid for the current car list
			if (CurrentCarIndex >= Cars.Count)
			{
				CurrentCarIndex = 0;
			}
		}
		else
		{
			// Load saved car index even if multiplayer mode hasn't changed
			int savedIndex = PlayerPrefs.GetInt(SAVED_CAR_INDEX_KEY, 0);
			if (savedIndex < Cars.Count)
			{
				CurrentCarIndex = savedIndex;
			}
		}

		RefreshToggleVisuals();
		ApplyOpenWorldButtonVisibility();
		SelectCar (Cars[CurrentCarIndex]);
	}

	void ApplyOpenWorldButtonVisibility()
	{
		bool show = !IsOpenWorldFlow;
		if (coinBoosterButton   != null) coinBoosterButton.gameObject.SetActive(show);
		if (randomPowerupButton != null) randomPowerupButton.gameObject.SetActive(show);
	}

	private IEnumerator Start ()
	{
		yield return null;
		OnSelectParamsPanel ();
	}

	// Navigation is now handled by SelectCarControllerNavigation component

	void SelectCar (CarPreset newCar)
	{
		if (CarInScene)
		{
			Destroy (CarInScene.gameObject);
		}

		CarCaptionText.text = newCar.CarCaption;
		SelectedCar = newCar;
		
		// Save the selected car index to PlayerPrefs
		if (CurrentCarIndex >= 0 && CurrentCarIndex < Cars.Count)
		{
			PlayerPrefs.SetInt(SAVED_CAR_INDEX_KEY, CurrentCarIndex);
			PlayerPrefs.Save();
			Debug.Log($"[SelectCarMenuUI] Saved car selection: {newCar.CarCaption} (Index: {CurrentCarIndex})");
		}
		
		RefreshButtonState (newCar);

		var prefabRef = newCar.CarPrefabForSelectMenu;

		if (prefabRef == null)
		{
			prefabRef = newCar.CarPrefab.gameObject;
		}

		CarInScene = GameObject.Instantiate (prefabRef, CarPosition.position, CarPosition.rotation);
		CarInScene.transform.SetParent(CarPosition, true); // Parent to CarPosition

		// Hide the in-car power-up UI so it doesn't show behind the preview car
		HidePowerUpUI(CarInScene);

		Debug.Log($"[SelectCarMenu] Spawned car: {newCar.CarCaption} at position: {CarInScene.transform.position}");

		// Disable physics on preview car so it doesn't sink
		var carController = CarInScene.GetComponent<CarController>();
		if (carController != null)
		{
			carController.enabled = false;
		}

		var rigidbody = CarInScene.GetComponent<Rigidbody>();
		if (rigidbody != null)
		{
			rigidbody.isKinematic = true;
		}

		// Ensure car is on visible layer
		SetLayerRecursively(CarInScene, 0); // Set to Default layer (0)

	// Notify static camera about the new car
	var staticCamera = FindObjectOfType<StaticCarShowcase>();
	if (staticCamera != null)
	{
		staticCamera.SetCarTarget(CarInScene.transform);
		Debug.Log($"[SelectCarMenu] Static camera updated with car: {newCar.CarCaption}");
	}
	else
	{
		Debug.LogWarning($"[SelectCarMenu] StaticCarShowcase not found in scene!");
	}

	CarParammsPanel.SelectCar (newCar);
	CarSetColorPanel.SelectCar (newCar, CarInScene.GetComponent<ISetColor> ());
}

	protected override void OnSelect ()
	{
	// Set the selected car for WorldLoading before loading the race scene
	WorldLoading.PlayerCar = SelectedCar;
		
		// Save the selected car index to PlayerPrefs for persistence
		if (CurrentCarIndex >= 0 && CurrentCarIndex < Cars.Count)
		{
			PlayerPrefs.SetInt(SAVED_CAR_INDEX_KEY, CurrentCarIndex);
			PlayerPrefs.Save();
			Debug.Log($"[SelectCarMenu] OnSelect - Saving car selection: {SelectedCar.CarCaption} (Index: {CurrentCarIndex})");
		}
		

		// Consume Free Powerup if player activated it
		if (PlayerPrefs.GetInt(DailyMissionManager.KEY_FREE_ACTIVE, 0) == 1)
		{
			int fp = PlayerPrefs.GetInt(DailyMissionManager.KEY_FREE_POWERUPS, 0);
			if (fp > 0)
			{
				PlayerPrefs.SetInt(DailyMissionManager.KEY_FREE_POWERUPS, fp - 1);
				PlayerPrefs.SetInt(DailyMissionManager.KEY_PENDING_FREE, 1);
			}
			PlayerPrefs.SetInt(DailyMissionManager.KEY_FREE_ACTIVE, 0);
			PlayerPrefs.Save();
		}

		// Consume Boost Token if player activated it (reward applied at race end)
		if (PlayerPrefs.GetInt(DailyMissionManager.KEY_BOOST_ACTIVE, 0) == 1)
		{
			int bt = PlayerPrefs.GetInt(DailyMissionManager.KEY_BOOST_TOKENS, 0);
			if (bt > 0)
			{
				PlayerPrefs.SetInt(DailyMissionManager.KEY_BOOST_TOKENS, bt - 1);
				PlayerPrefs.Save();
			}
			else
			{
				// No tokens left — deactivate silently
				PlayerPrefs.SetInt(DailyMissionManager.KEY_BOOST_ACTIVE, 0);
				PlayerPrefs.Save();
			}
		}

	if (OnSelectCarAction != null)
	{
		OnSelectCarAction.SafeInvoke (SelectedCar);
	}
	else
	{
		WorldLoading.IsMultiplayer = false;
		LoadingScreenUI.LoadScene (WorldLoading.LoadingTrack.SceneName, WorldLoading.RegimeSettings.RegimeSceneName);
	}
	}

	protected override void RefreshButtonState (LockedContent lockContent)
	{
		base.RefreshButtonState (lockContent);
		StopAdUnlockTimeout ();
		SetCarNavigationInteractable (true);

		if (!IsLockedAdUnlockCar (lockContent))
		{
			AdUnlockInProgress = false;
			return;
		}

		AdUnlockInProgress = false;
		SelectButton.interactable = true;
		SelectButton.onClick.RemoveAllListeners ();
		SelectButton.onClick.AddListener (OnSelectAdUnlock);
	}

	void OnSelectAdUnlock ()
	{
		if (AdUnlockInProgress)
		{
			return;
		}

		if (!IsLockedAdUnlockCar (SelectedCar))
		{
			OnSelect ();
			return;
		}

		AdUnlockInProgress = true;
		SelectButton.interactable = false;
		SetCarNavigationInteractable (false);
		AdUnlockTimeoutCoroutine = StartCoroutine (RestoreAdUnlockButtonAfterTimeout ());
		ShowAdForUnlock ();
	}

	IEnumerator RestoreAdUnlockButtonAfterTimeout ()
	{
		// 15s safety net — GoogleAdsManager.ShowRewardedWhenReady ka load timeout 12s hai,
		// to button thoda zyada disabled rakho taaki user concurrent click na kare jab ad
		// load ho raha ho. Successful callback aane par ye coroutine StopAdUnlockTimeout
		// se cancel ho jata hai, to sirf failure path me ye actually fire hota hai.
		yield return new WaitForSeconds (15f);

		AdUnlockTimeoutCoroutine = null;
		if (!AdUnlockInProgress)
		{
			yield break;
		}

		AdUnlockInProgress = false;
		SetCarNavigationInteractable (true);

		if (IsLockedAdUnlockCar (SelectedCar))
		{
			SelectButton.interactable = true;
		}
	}

	void StopAdUnlockTimeout ()
	{
		if (AdUnlockTimeoutCoroutine == null)
		{
			return;
		}

		StopCoroutine (AdUnlockTimeoutCoroutine);
		AdUnlockTimeoutCoroutine = null;
	}

	void SetCarNavigationInteractable (bool interactable)
	{
		if (SetNextCarButton != null)
		{
			SetNextCarButton.interactable = interactable;
		}

		if (SetPrevCarButton != null)
		{
			SetPrevCarButton.interactable = interactable;
		}
	}

	bool IsLockedAdUnlockCar (LockedContent lockContent)
	{
		return lockContent != null &&
			!lockContent.IsUnlocked &&
			lockContent.GetUnlockType == LockedContent.UnlockType.UnlockByAds;
	}

	void NextCar ()
	{
	CurrentCarIndex = MathExtentions.LoopClamp (CurrentCarIndex + 1, 0, (Cars.Count));
	SelectCar (Cars[CurrentCarIndex]);
}

void PrevCar ()
{
	CurrentCarIndex = MathExtentions.LoopClamp (CurrentCarIndex - 1, 0, (Cars.Count));
	SelectCar (Cars[CurrentCarIndex]);
}

	// ─── Booster / Powerup Toggles ────────────────────────────────────────────

	private void OnCoinBoosterToggle()
	{
		int current = PlayerPrefs.GetInt(DailyMissionManager.KEY_BOOST_ACTIVE, 0);
		int tokens = PlayerPrefs.GetInt(DailyMissionManager.KEY_BOOST_TOKENS, 0);

		if (current == 0 && tokens <= 0)
		{
			ShowPowerupAdPanel(PendingPowerupAdReward.CoinBooster);
			return;
		}

		PlayerPrefs.SetInt(DailyMissionManager.KEY_BOOST_ACTIVE, current == 0 ? 1 : 0);
		PlayerPrefs.Save();
		DailyMissionManager.NotifyUpdated();
		RefreshToggleVisuals();
	}

	private void OnRandomPowerupToggle()
	{
		int current = PlayerPrefs.GetInt(DailyMissionManager.KEY_FREE_ACTIVE, 0);
		int fp = PlayerPrefs.GetInt(DailyMissionManager.KEY_FREE_POWERUPS, 0);

		if (current == 0 && fp <= 0)
		{
			ShowPowerupAdPanel(PendingPowerupAdReward.RandomPowerup);
			return;
		}

		PlayerPrefs.SetInt(DailyMissionManager.KEY_FREE_ACTIVE, current == 0 ? 1 : 0);
		PlayerPrefs.Save();
		DailyMissionManager.NotifyUpdated();
		RefreshToggleVisuals();
	}

	private void RefreshToggleVisuals()
	{
		bool boostOn = PlayerPrefs.GetInt(DailyMissionManager.KEY_BOOST_ACTIVE, 0) == 1
		              && PlayerPrefs.GetInt(DailyMissionManager.KEY_BOOST_TOKENS, 0) > 0;
		bool fpOn    = PlayerPrefs.GetInt(DailyMissionManager.KEY_FREE_ACTIVE,   0) == 1
		              && PlayerPrefs.GetInt(DailyMissionManager.KEY_FREE_POWERUPS, 0) > 0;

		if (coinBoosterTick   != null) coinBoosterTick.SetActive(boostOn);
		if (randomPowerupTick != null) randomPowerupTick.SetActive(fpOn);
	}

	void SetupPowerupAdPanel()
	{
		if (powerupAdPanel == null)
		{
			powerupAdPanel = FindPowerupAdPanel();
		}

		if (powerupAdPanel == null)
		{
			return;
		}

		AutoAssignPowerupAdPanelParts();

		if (powerupAdYesButton != null)
		{
			powerupAdYesButton.onClick.RemoveListener(OnPowerupAdYesClicked);
			powerupAdYesButton.onClick.AddListener(OnPowerupAdYesClicked);
		}

		if (powerupAdNoButton != null)
		{
			powerupAdNoButton.onClick.RemoveListener(OnPowerupAdNoClicked);
			powerupAdNoButton.onClick.AddListener(OnPowerupAdNoClicked);
		}
	}

	GameObject FindPowerupAdPanel()
	{
		var childTransforms = GetComponentsInChildren<Transform>(true);
		foreach (var childTransform in childTransforms)
		{
			if (childTransform == null || childTransform == transform)
			{
				continue;
			}

			var child = childTransform.gameObject;
			if (!child.name.ToLowerInvariant().Contains("panel"))
			{
				continue;
			}

			var labels = child.GetComponentsInChildren<TextMeshProUGUI>(true);
			bool looksLikeOfferPanel = labels.Any(label =>
				label != null &&
				!string.IsNullOrEmpty(label.text) &&
				(label.text.IndexOf("next race", StringComparison.OrdinalIgnoreCase) >= 0 ||
				label.text.IndexOf("activation", StringComparison.OrdinalIgnoreCase) >= 0));

			if (looksLikeOfferPanel && child.GetComponentsInChildren<Button>(true).Length >= 2)
			{
				return child;
			}
		}

		return null;
	}

	void AutoAssignPowerupAdPanelParts()
	{
		if (powerupAdPanel == null)
		{
			return;
		}

		var labels = powerupAdPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
		foreach (var label in labels)
		{
			if (label == null || string.IsNullOrEmpty(label.text))
			{
				continue;
			}

			if (powerupAdTitleText == null &&
				label.text.IndexOf("activation", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				powerupAdTitleText = label;
				continue;
			}

			if (powerupAdMessageText == null &&
				(label.text.IndexOf("do you", StringComparison.OrdinalIgnoreCase) >= 0 ||
				label.text.IndexOf("next race", StringComparison.OrdinalIgnoreCase) >= 0))
			{
				powerupAdMessageText = label;
			}
		}

		if (powerupAdYesButton == null)
		{
			powerupAdYesButton = FindPanelButtonByTextOrName("yes");
		}

		if (powerupAdNoButton == null)
		{
			powerupAdNoButton = FindPanelButtonByTextOrName("no");
		}
	}

	Button FindPanelButtonByTextOrName(string expected)
	{
		if (powerupAdPanel == null)
		{
			return null;
		}

		var buttons = powerupAdPanel.GetComponentsInChildren<Button>(true);
		foreach (var button in buttons)
		{
			if (button == null)
			{
				continue;
			}

			if (string.Equals(button.name, expected, StringComparison.OrdinalIgnoreCase))
			{
				return button;
			}

			var labels = button.GetComponentsInChildren<TextMeshProUGUI>(true);
			foreach (var label in labels)
			{
				if (label != null && string.Equals(label.text.Trim(), expected, StringComparison.OrdinalIgnoreCase))
				{
					return button;
				}
			}
		}

		return null;
	}

	void ShowPowerupAdPanel(PendingPowerupAdReward rewardType)
	{
		SetupPowerupAdPanel();

		if (powerupAdPanel == null)
		{
			Debug.LogWarning("[SelectCarMenu] Powerup ad offer panel not found. Assign powerupAdPanel in Inspector.");
			return;
		}

		PendingPowerupReward = rewardType;
		PowerupRewardAdInProgress = false;

		if (powerupAdTitleText != null)
		{
			powerupAdTitleText.text = rewardType == PendingPowerupAdReward.CoinBooster ?
				coinBoosterAdTitle :
				randomPowerupAdTitle;
		}

		if (powerupAdMessageText != null)
		{
			powerupAdMessageText.text = rewardType == PendingPowerupAdReward.CoinBooster ?
				coinBoosterAdMessage :
				randomPowerupAdMessage;
		}

		SetPowerupAdPanelButtonsInteractable(true);

		powerupAdPanel.SetActive(true);
	}

	void HidePowerupAdPanel()
	{
		if (powerupAdPanel != null)
		{
			powerupAdPanel.SetActive(false);
		}

		PendingPowerupReward = PendingPowerupAdReward.None;
		PowerupRewardAdInProgress = false;
		SetPowerupAdPanelButtonsInteractable(true);
	}

	void OnPowerupAdNoClicked()
	{
		HidePowerupAdPanel();
	}

	void OnPowerupAdYesClicked()
	{
		if (PowerupRewardAdInProgress || PendingPowerupReward == PendingPowerupAdReward.None)
		{
			return;
		}

		var adsManager = GoogleAdsManager.instance;
		if (adsManager == null)
		{
			Debug.LogWarning("[SelectCarMenu] GoogleAdsManager not found for powerup reward ad.");
			return;
		}

		PowerupRewardAdInProgress = true;
		SetPowerupAdPanelButtonsInteractable(false);
		adsManager.ShowRewardedAd(OnPowerupRewardAdCompleted, "PreRacePowerupReward");
	}

	void OnPowerupRewardAdCompleted()
	{
		var rewardType = PendingPowerupReward;
		if (rewardType == PendingPowerupAdReward.None)
		{
			HidePowerupAdPanel();
			return;
		}

		if (rewardType == PendingPowerupAdReward.CoinBooster)
		{
			PlayerPrefs.SetInt(DailyMissionManager.KEY_BOOST_TOKENS,
				PlayerPrefs.GetInt(DailyMissionManager.KEY_BOOST_TOKENS, 0) + 1);
			PlayerPrefs.SetInt(DailyMissionManager.KEY_BOOST_ACTIVE, 1);
		}
		else
		{
			PlayerPrefs.SetInt(DailyMissionManager.KEY_FREE_POWERUPS,
				PlayerPrefs.GetInt(DailyMissionManager.KEY_FREE_POWERUPS, 0) + 1);
			PlayerPrefs.SetInt(DailyMissionManager.KEY_FREE_ACTIVE, 1);
		}

		PlayerPrefs.Save();
		DailyMissionManager.NotifyUpdated();
		HidePowerupAdPanel();
		RefreshToggleVisuals();
	}

	void SetPowerupAdPanelButtonsInteractable(bool interactable)
	{
		if (powerupAdYesButton != null)
		{
			powerupAdYesButton.interactable = interactable;
		}

		if (powerupAdNoButton != null)
		{
			powerupAdNoButton.interactable = interactable;
		}
	}

	// ─── End Booster / Powerup Toggles ───────────────────────────────────────

	public override void Open ()
	{
	var garageSpawner = FindObjectOfType<GarageCarSpawner>();
	if (garageSpawner != null)
	{
		var spawnedCar = garageSpawner.GetSpawnedCar();
		if (spawnedCar != null)
		{
			spawnedCar.SetActive(false);
		}
	}
	
	// Use static showcase for select car menu (fixed angle, no movement)
	var staticShowcase = FindObjectOfType<StaticCarShowcase>();
	var freeLookShowcase = FindObjectOfType<FreeLookCarShowcase>();
	var cinematicShowcase = FindObjectOfType<CinematicCarShowcase>();
	
	if (staticShowcase != null)
	{
		staticShowcase.enabled = true;
	}
	if (freeLookShowcase != null)
	{
		freeLookShowcase.enabled = false;
	}
	if (cinematicShowcase != null)
	{
		cinematicShowcase.enabled = false;
	}
	
	base.Open ();
}

	public override void Close ()
	{
	Debug.Log("[SelectCarMenu] Close() method called");
	
	// FIRST: Destroy the car that was spawned in SelectCarMenu
	if (CarInScene != null)
	{
		Debug.Log($"[SelectCarMenu Close] Destroying CarInScene: {CarInScene.name}");
		Destroy(CarInScene);
		CarInScene = null;
	}
		
	// FORCE return to cinematic mode when closing select car menu
	// Disable static and free look showcases
	var staticShowcase = FindObjectOfType<StaticCarShowcase>();
	var freeLookShowcase = FindObjectOfType<FreeLookCarShowcase>();
	var cinematicShowcase = FindObjectOfType<CinematicCarShowcase>();
	var garageSpawner = FindObjectOfType<GarageCarSpawner>();
	
	Debug.Log($"[SelectCarMenu Close] StaticShowcase found: {staticShowcase != null}, FreeLook found: {freeLookShowcase != null}, Cinematic found: {cinematicShowcase != null}");
	
	if (staticShowcase != null)
	{
		Debug.Log($"[SelectCarMenu Close] Disabling StaticCarShowcase - currently enabled: {staticShowcase.enabled}");
		staticShowcase.enabled = false;
		Debug.Log($"[SelectCarMenu Close] StaticCarShowcase disabled - now enabled: {staticShowcase.enabled}");
	}
	else
	{
		Debug.LogWarning("[SelectCarMenu Close] StaticCarShowcase not found!");
	}
	
	if (freeLookShowcase != null)
	{
		freeLookShowcase.enabled = false;
	}
	
	// Use CarShowcaseManager to properly handle mode switching
	var showcaseManager = FindObjectOfType<CarShowcaseManager>();
	
	// Ensure cinematic showcase has proper car target before switching mode
	if (cinematicShowcase != null)
	{
		// For single player, wait for garage car refresh then update target
		if (!WorldLoading.IsMultiplayer && garageSpawner != null)
		{
			// First refresh the garage car
			garageSpawner.RefreshSpawnedCar();
			
			// Then set it as target for cinematic camera
			var spawnedCar = garageSpawner.GetSpawnedCar();
			if (spawnedCar != null)
			{
				cinematicShowcase.SetTarget(spawnedCar.transform);
			}
		}
	}
	
	// Now set cinematic mode via manager (this will enable cinematic showcase)
	if (showcaseManager != null)
	{
		showcaseManager.SetMode(CarShowcaseManager.ShowcaseMode.Cinematic);
		Debug.Log("[SelectCarMenu Close] CarShowcaseManager.SetMode(Cinematic) called");
	}
	else
	{
		// Fallback: manually enable cinematic if no manager found
		if (cinematicShowcase != null)
		{
			cinematicShowcase.enabled = true;
			Debug.Log($"[SelectCarMenu Close] CinematicCarShowcase manually enabled - now enabled: {cinematicShowcase.enabled}");
		}
		else
		{
			Debug.LogWarning("[SelectCarMenu Close] CinematicCarShowcase not found!");
		}
	}
	
	// Show/refresh the garage car based on mode
	if (!WorldLoading.IsMultiplayer)
	{
		// Single player: Already refreshed above before enabling cinematic
		// No need to refresh again
	}
	else
	{
		// Multiplayer: Keep the garage car (don't clear it)
		// The InRoomUI.OnSelectCar already refreshed it with the selected car
		Debug.Log("[SelectCarMenu Close] Multiplayer mode - keeping garage car visible");
	}
	
	base.Close ();
}

public void OnSelectParamsPanel ()
{
	Debug.Log("[SelectCarMenu] OnSelectParamsPanel called");
	SelectParamsPanelButton.interactable = false;
	SelectColorPanelButton.interactable = true;

	// Panel animation disabled for manual UI editing
	/*
		if (MovePanelsCoroutine != null)
		{
			StopCoroutine (MovePanelsCoroutine);
			MovePanelsCoroutine = null;
		}

		MovePanelsCoroutine = StartCoroutine (DoShowPanel (CarParammsPanel.transform, CarSetColorPanel.transform, SelectParamsPanelButton.transform.localPosition));
		*/
		
		// Simple show/hide instead
		if (CarParammsPanel != null) CarParammsPanel.gameObject.SetActive(true);
		if (CarSetColorPanel != null) CarSetColorPanel.gameObject.SetActive(false);
		
	Debug.Log("[SelectCarMenu] OnSelectParamsPanel completed - Panel switched");
	}

	public void OnSelectColorPanel ()
	{
		Debug.Log("[SelectCarMenu] OnSelectColorPanel called");
		SelectParamsPanelButton.interactable = true;
		SelectColorPanelButton.interactable = false;

		// Panel animation disabled for manual UI editing
		/*
		if (MovePanelsCoroutine != null)
		{
			StopCoroutine (MovePanelsCoroutine);
			MovePanelsCoroutine = null;
		}

		MovePanelsCoroutine = StartCoroutine (DoShowPanel (CarSetColorPanel.transform, CarParammsPanel.transform, SelectColorPanelButton.transform.localPosition));
		*/
		
		// Simple show/hide instead
		if (CarSetColorPanel != null) CarSetColorPanel.gameObject.SetActive(true);
		if (CarParammsPanel != null) CarParammsPanel.gameObject.SetActive(false);
		
		Debug.Log("[SelectCarMenu] OnSelectColorPanel completed - Panel switched");
	}

	IEnumerator DoShowPanel (Transform showPanel, Transform hidePanel, Vector3 newSelectedBackgroundPos)
	{
		while (!Mathf.Approximately (showPanel.position.y, ShownPanelPos.position.y) ||
				!Mathf.Approximately (hidePanel.position.y, HiddenPanelPos.position.y) ||
				!Mathf.Approximately (SelectedButtonBackground.transform.position.x, newSelectedBackgroundPos.x)
		)
		{
			yield return null;
			showPanel.position = Vector3.Lerp (showPanel.position, ShownPanelPos.position, Time.deltaTime * MovePanelsSpeed);
			hidePanel.position = Vector3.Lerp (hidePanel.position, HiddenPanelPos.position, Time.deltaTime * MovePanelsSpeed);
			SelectedButtonBackground.localPosition = Vector3.Lerp (SelectedButtonBackground.localPosition, newSelectedBackgroundPos, Time.deltaTime * MovePanelsSpeed);
		}
	}

	private void OnDisable ()
	{
		Debug.Log("[SelectCarMenu] OnDisable() called");
		StopAdUnlockTimeout ();
		AdUnlockInProgress = false;
		HidePowerupAdPanel();
		SetCarNavigationInteractable (true);

		// CRITICAL: clear stale OnSelectCarAction closure. OpenWorldButton / InRoomUI
		// set this closure BEFORE opening the window, and the closure captures
		// Open World scene + regime names. Agar user pick kiye bina cancel kare to
		// stale closure next normal-race flow me fire ho jata tha → Open World scene
		// load → race regime me finish line nahi → race never ends, panel never shows.
		// Same pattern jo SelectTrackUI.Open() OnSelectTrackAction ke liye karta hai.
		OnSelectCarAction = null;

		// Reset so next normal-race opening re-shows the booster / powerup buttons.
		IsOpenWorldFlow = false;
		if (coinBoosterButton   != null) coinBoosterButton.gameObject.SetActive(true);
		if (randomPowerupButton != null) randomPowerupButton.gameObject.SetActive(true);
		
		// Force disable StaticCarShowcase when this window is disabled
		var staticShowcase = FindObjectOfType<StaticCarShowcase>();
		if (staticShowcase != null && staticShowcase.enabled)
		{
			Debug.Log("[SelectCarMenu OnDisable] Force disabling StaticCarShowcase");
			staticShowcase.enabled = false;
		}
		
		StopAllCoroutines ();
	}

// Hides the in-car power-up UI canvas on the select-menu preview car so the
// "power-ups behind the car" UI (embedded in some car prefabs) doesn't show
// behind the displayed car. Only this spawned preview instance is affected.
void HidePowerUpUI(GameObject car)
{
	if (car == null) return;

	var powerUpUIs = car.GetComponentsInChildren<PowerUpUIController>(true);
	foreach (var powerUpUI in powerUpUIs)
	{
		if (powerUpUI == null) continue;

		var canvas = powerUpUI.GetComponentInParent<Canvas>();
		GameObject target = canvas != null ? canvas.gameObject : powerUpUI.gameObject;
		target.SetActive(false);
	}
}

// Helper method to set layer recursively
void SetLayerRecursively(GameObject obj, int layer)
{
	if (obj == null) return;
	
	obj.layer = layer;
	foreach (Transform child in obj.transform)
	{
		SetLayerRecursively(child.gameObject, layer);
	}
}
}
