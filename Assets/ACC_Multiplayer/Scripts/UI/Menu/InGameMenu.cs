using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Main menu in game.
/// </summary>
public class InGameMenu :MonoBehaviour
{

	[SerializeField] Transform BlockerImage;                //For block all buttons in game UI.
	[SerializeField] Button SetNextCameraButton;            //Set next camera button available from the game UI.
	[SerializeField] Button RestartCarButton;               //Reset car button available from the game UI.
	/// <summary>
	/// Public read-only access to the in-game restart-car button so other systems
	/// (e.g. TutorialManager) can attach transient onClick listeners without
	/// owning the wiring. Don't store the reference long-term — the InGameMenu
	/// is destroyed on scene unload.
	/// </summary>
	public Button RestartCarButtonRef => RestartCarButton;
	[SerializeField] Button PauseButton;					//Pause button available from the game UI.
	[SerializeField] Button ContinueButton;                 //Main button for countinue game after close winodw.
	[SerializeField] Button RestartButton;                  //Reset current scene button.
	[SerializeField] Button SettingsButton;                 //Open settings button.
	[SerializeField] Button ExitButton;                     //Exit to main menu button.
	[SerializeField] Button ChangeCarButton;                //Open World only: go to main menu and jump straight to car select.

	[SerializeField] Window InGameMainMenu;                 //Link to main menu Window in game scene.
	[SerializeField] Window InGameSettings;                 //Link to settings Window in game scene.

	bool _panelActiveLastFrame = false; // Captured in LateUpdate to avoid WindowsController race condition

	// Free-look (eye) and Drift toggle buttons live on their own ScreenSpaceOverlay
	// canvases (sortingOrder 100) created at runtime, so they render ON TOP of the
	// pause menu and visually overlap it. We hide them while the pause menu is open
	// and restore them (to their previous state) on resume.
	GameObject _cameraLookCanvas;
	GameObject _driftCanvas;
	bool _cameraLookWasActive;
	bool _driftWasActive;
	bool _raceHudOverlayHidden = false;

	WindowsController Windows { get { return WindowsController.Instance; } }

	private void Start ()
	{
		BlockerImage.SetActive (false);
		
		// Hide and disable the change camera button completely
		if (SetNextCameraButton != null)
		{
			Debug.Log("[InGameMenu] Hiding camera button: " + SetNextCameraButton.name);
			SetNextCameraButton.gameObject.SetActive(false);
			SetNextCameraButton.interactable = false;
		}
		
		RestartCarButton.onClick.AddListener (() => GameController.PlayerCar.ResetPosition ());
		PauseButton.onClick.AddListener (Show);
		ContinueButton.onClick.AddListener (() => Windows.OnBack());
		SettingsButton.onClick.AddListener (Settings);
		ExitButton.onClick.AddListener (Exit);
		InGameMainMenu.OnDisableAction += OnDisableMainMenu;

		// Change Car: only meaningful in open-world free roam. Hide elsewhere.
		bool isFreeRoam = WorldLoading.RegimeSettings is GameBalance.OpenWorldRegimeSettings;
		if (ChangeCarButton != null)
		{
			ChangeCarButton.gameObject.SetActive (isFreeRoam);
			if (isFreeRoam) ChangeCarButton.onClick.AddListener (ChangeCar);
		}

		if (WorldLoading.IsMultiplayer)
		{
			RestartButton.interactable = false;
		}
		else
		{
			RestartButton.onClick.AddListener (RestartScene);
		}
	}

	private void Update ()
	{
		// Note: Start button pause is now handled in GameController.Update()

		if (Input.GetKeyDown(KeyCode.Escape))
		{
			if (_panelActiveLastFrame)
			{
				// Panel was open at the start of this frame — close/unpause.
				// If WindowsController already closed it this frame, activeInHierarchy
				// will be false and we skip to avoid double-triggering.
				if (InGameMainMenu.gameObject.activeInHierarchy)
				{
					if (Windows != null)
						Windows.OnBack();
					else
						OnDisableMainMenu();
				}
			}
			else if (!GameController.RaceIsEnded &&
			         (Windows == null || !Windows.HasWindowsHistory))
			{
				// Panel was closed — open/pause
				UIToggleController uiToggle = FindObjectOfType<UIToggleController>();
				if (uiToggle != null && !uiToggle.IsUIVisible())
				{
					uiToggle.ForceShowAllUI();
					Debug.Log("[InGameMenu] UI was hidden - showing UI before pause");
				}

				Show();
				ContinueButton.Select();
			}
		}
	}
	
	private void LateUpdate()
	{
		// Capture panel state at end of frame — used next frame in Update()
		// to avoid race condition with WindowsController.Update()
		_panelActiveLastFrame = InGameMainMenu.gameObject.activeInHierarchy;

		// Force camera button to stay hidden - runs every frame AFTER all Update methods
		if (SetNextCameraButton != null)
		{
			if (SetNextCameraButton.gameObject.activeSelf)
			{
				SetNextCameraButton.gameObject.SetActive(false);
			}

			if (SetNextCameraButton.interactable)
			{
				SetNextCameraButton.interactable = false;
			}
		}

		// Hide the floating free-look / drift overlay buttons while the pause menu
		// is open (any open path: pause button, Escape, controller). Restore on close.
		bool pauseMenuOpen = InGameMainMenu.gameObject.activeInHierarchy;
		if (pauseMenuOpen != _raceHudOverlayHidden)
		{
			_raceHudOverlayHidden = pauseMenuOpen;
			if (pauseMenuOpen)
				HideRaceHudOverlayButtons();
			else
				RestoreRaceHudOverlayButtons();
		}
	}

	/// <summary>
	/// Caches the free-look and drift overlay canvas roots (created at runtime by the
	/// mobile button spawners) so we can toggle them when pausing.
	/// </summary>
	void EnsureOverlayCanvasRefs ()
	{
		if (_cameraLookCanvas == null)
		{
			var lookPad = FindObjectOfType<MobileCameraLookPad> (true);
			if (lookPad != null) _cameraLookCanvas = GetOverlayCanvasRoot (lookPad.gameObject);
		}

		if (_driftCanvas == null)
		{
			var driftButton = FindObjectOfType<DriftModeToggleButton> (true);
			if (driftButton != null) _driftCanvas = GetOverlayCanvasRoot (driftButton.gameObject);
		}
	}

	static GameObject GetOverlayCanvasRoot (GameObject go)
	{
		var canvas = go.GetComponentInParent<Canvas> (true);
		return canvas != null ? canvas.gameObject : go;
	}

	void HideRaceHudOverlayButtons ()
	{
		EnsureOverlayCanvasRefs ();

		if (_cameraLookCanvas != null)
		{
			_cameraLookWasActive = _cameraLookCanvas.activeSelf;
			if (_cameraLookWasActive) _cameraLookCanvas.SetActive (false);
		}

		if (_driftCanvas != null)
		{
			_driftWasActive = _driftCanvas.activeSelf;
			if (_driftWasActive) _driftCanvas.SetActive (false);
		}
	}

	void RestoreRaceHudOverlayButtons ()
	{
		// Only restore buttons that were actually visible before pausing, so we
		// don't accidentally show them on platforms where they stay hidden.
		if (_cameraLookCanvas != null && _cameraLookWasActive)
			_cameraLookCanvas.SetActive (true);

		if (_driftCanvas != null && _driftWasActive)
			_driftCanvas.SetActive (true);
	}

	private void OnDestroy ()
	{
		StopAllCoroutines ();
		InGameMainMenu.OnDisableAction -= OnDisableMainMenu;
	}

	void SetTimeScale (float scale)
	{
		if (!WorldLoading.IsMultiplayer)
		{
			Time.timeScale = scale;
			GameOptions.UpdateAudioMixer ();
		}
	}

	void Show ()
	{
		BlockerImage.SetActive (true);
		Windows.OpenWindow (InGameMainMenu);
		SetTimeScale (0);
		
		// Mute all audio on pause
		AudioListener.pause = true;
	}

	void OnDisableMainMenu ()
	{
		if (Windows.HasWindowsHistory)
			return;

		BlockerImage.SetActive (false);
		SetTimeScale (1);
		
		// Unmute all audio on resume
		AudioListener.pause = false;
	}


	void RestartScene ()
	{
		AudioListener.pause = false;
		SetTimeScale (1);
		LoadingScreenUI.ReloadCurrentScene();
	}

	void Settings ()
	{
		Windows.OpenWindow (InGameSettings);
	}

	void Exit ()
	{
		AudioListener.pause = false;
		SetTimeScale (1);
		GameController.LeaveRoom();
		LoadingScreenUI.LoadScene (B.GameSettings.MainMenuSceneName);
	}

	/// <summary>
	/// Open world: leave to main menu but skip past it — OpenWorldButton picks up
	/// OpenWorldReturnState.IsPending in its Start and opens SelectCarMenu directly.
	/// PositioningCar.OnDisable already persists the last waypoint, so picking a
	/// new car and confirming reloads the same scene at the same position.
	/// </summary>
	void ChangeCar ()
	{
		AudioListener.pause = false;
		SetTimeScale (1);

		// Force-save current open-world position before unloading the scene.
		// PositioningCar.OnDisable also saves, but order is unreliable across
		// scene unloads — saving here guarantees the resume distance is current.
		if (GameController.PlayerCar != null)
		{
			var posCar = GameController.PlayerCar.GetComponent<PositioningCar> ();
			if (posCar != null) posCar.ForceSavePosition ();
		}

		OpenWorldReturnState.IsPending = true;
		OpenWorldReturnState.IsMultiplayer = WorldLoading.IsMultiplayer;
		OpenWorldReturnState.IsCarSelectActive = true;
		LoadingScreenUI.LoadScene (B.GameSettings.MainMenuSceneName);
	}

	public void ResetCar ()
	{
		GameController.PlayerCar.ResetPosition();
	}
}
