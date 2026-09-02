using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Windows controller to control the game windows with full controller support.
/// </summary>
public class WindowsController :Singleton<WindowsController>
{

	[SerializeField] Window MainWindow;
	[SerializeField] GameObject BackButton;
	[SerializeField] GameObject[] AdditionalObjectsToHideWithWindows;
	[Header("Hide Back Button for Specific Windows")]
	[SerializeField] Window[] WindowsToHideBackButton;

	[Header("Window Open Animation Object")]
	[Tooltip("This GameObject is enabled whenever a window is shown, then disabled after the animation duration.")]
	[SerializeField] GameObject WindowOpenAnimationObject;
	[SerializeField] float WindowOpenAnimationDuration = 1f;

	[Header("Back Navigation")]
	[Tooltip("Footer tab manager used to sync the selected tab when returning to the main window.")]
	[SerializeField] FooterTabManager FooterTabs;
	[Tooltip("Tab selected whenever back/home returns to the main window. Default is Career.")]
	[SerializeField] int BackToMainTabIndex = 4;
	
	[Header("UI Visibility Control")]
	[Tooltip("Configure which UI elements should be hidden for specific windows")]
	[SerializeField] WindowUIVisibilityRule[] windowUIVisibilityRules;

	List<Window> WindowsHistory = new List<Window>();
	Window PreviousWindow;
	bool HasNewWindowInFrame;
	Coroutine WindowOpenAnimationCoroutine;
	public Window CurrentWindow { get; private set; }
	public bool HasWindowsHistory { get { return WindowsHistory.Count > 0; } }

	// Event fired when a window opens
	public static event Action<Window> OnWindowOpened;
	// Event fired when a window closes
	public static event Action<Window> OnWindowClosed;

	protected override void AwakeSingleton ()
	{
		var windows = GameObject.FindObjectsOfType<Window> ();
		foreach (var window in windows)
		{
			// Skip windows that are managed externally (e.g., by FooterTabManager)
			if (!window.IsManagedExternally)
			{
				window.gameObject.SetActive (false);
			}
		}

		if (WindowOpenAnimationObject != null)
		{
			WindowOpenAnimationObject.SetActive(false);
		}
	}

	private void Start ()
	{
		if (MainWindow != null)
		{
			MainWindow.Open ();
			CurrentWindow = MainWindow;
			PlayWindowOpenAnimationObject();
		}
	}

	private void Update ()
	{
		if (HasNewWindowInFrame)
		{
			HasNewWindowInFrame = false;
		}

		bool tutorialActive = TutorialSequenceManager.IsTutorialActive;
		
		// Determine which back buttons are allowed for current window
		bool allowEscapeBack = true;
		bool allowBButtonBack = true;
		bool allowRBBack = true;

		// RB back button should NOT work on these windows (they use RB for other purposes)
		if (CurrentWindow != null && (CurrentWindow is SelectTrackUI || CurrentWindow is SelectCarMenuUI || CurrentWindow is SettingsUI))
		{
			allowRBBack = false;
		}

		// While the player is mid "Change Car" from Open World, lock the SelectCarMenu —
		// only path forward is to confirm a car (which loads back into Open World).
		// ESC, Android-back, B-button and RB all become no-ops here.
		if (OpenWorldReturnState.IsCarSelectActive && CurrentWindow is SelectCarMenuUI)
		{
			allowEscapeBack = false;
			allowBButtonBack = false;
			allowRBBack = false;
		}
		
		// While the main-menu car showcase is in Free Look mode, ESC is owned by
		// the showcase (FreeLookCarShowcase exits free look on ESC). Suppress the
		// normal ESC handling here so it doesn't also open the quit panel.
		// This Update runs before FreeLookCarShowcase.LateUpdate, so returning
		// here just hands the key off to the showcase for this frame.
		if (!tutorialActive && Input.GetKeyDown(KeyCode.Escape) &&
			CarShowcaseManager.Instance != null && CarShowcaseManager.Instance.IsFreeLookActive)
		{
			return;
		}

		// Check back button inputs (cross-platform)
		if (CurrentWindow != null && CurrentWindow != MainWindow)
		{
			bool bButtonPressed = !tutorialActive && allowBButtonBack && CrossPlatformInput.GetButtonEast();
			bool rbPressed = !tutorialActive && allowRBBack && CrossPlatformInput.GetRightShoulder();
			
			// ESC goes straight to Home (main window), not just one step back.
			// Use BackToMainMenu (not GoHome) so window-specific cleanup runs —
			// e.g. SelectCarMenuUI: refreshes the garage car, resets camera blur,
			// disables stray showcase cars so the main-menu showcase doesn't
			// inherit the SelectCar window's enabled state.
			if (!tutorialActive && allowEscapeBack && Input.GetKeyDown(KeyCode.Escape))
			{
				LobbyManager lobbyManager = CurrentWindow as LobbyManager;
				if (lobbyManager != null && lobbyManager.InRoom)
				{
					Debug.Log("[WindowsController] ESC pressed in multiplayer room - confirming leave room");
					lobbyManager.ConfirmLeaveRoomAndGoHome();
					return;
				}

				Debug.Log($"[WindowsController] ESC pressed - going to Home (via BackToMainMenu)");
				BackToMainMenu();
			}
			else if (bButtonPressed || rbPressed)
			{
				Debug.Log($"[WindowsController] Back button pressed - Current Window: {CurrentWindow.name}");
				OnBack();
			}
		}
		else if (!tutorialActive && !HasWindowsHistory && Input.GetKeyDown(KeyCode.Escape))
		{
			if (!IsBackToMainTabSelected())
			{
				SelectBackToMainTab();
				PlayWindowOpenAnimationObject();
				return;
			}

			// No sub-windows open (we are at main menu) — toggle quit confirmation panel
			MainMenuUI mainMenuUI = MainWindow != null ? MainWindow.GetComponent<MainMenuUI>() : null;
			if (mainMenuUI != null)
			{
				if (mainMenuUI.IsQuitPanelOpen())
					mainMenuUI.HideQuitPanelPublic();
				else
					mainMenuUI.ShowQuitPanel();
			}
		}

		// Ensure EventSystem has something selected for controller navigation
		// Only if controller is connected on desktop platform
		if (CrossPlatformInput.ShouldUseControllerUI())
		{
			if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
			{
				// If nothing is selected and user presses any controller button, try to auto-select
				if (IsAnyControllerButtonPressed())
				{
					AutoSelectFirstButton();
				}
			}
		}
		else
		{
			// Clear selected object if controller disconnects or not on desktop platform.
			// IMPORTANT: never clear when a TMP_InputField is focused - that would dismiss the mobile keyboard.
			if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
			{
				GameObject selected = EventSystem.current.currentSelectedGameObject;
				bool inputFieldActive = selected.GetComponent<TMPro.TMP_InputField>() != null ||
				                        selected.GetComponent<InputField>() != null;
				if (!inputFieldActive)
				{
					EventSystem.current.SetSelectedGameObject(null);
				}
			}
		}

		// Check if current window should hide back button
		bool shouldHideBackButton = ShouldHideBackButtonForCurrentWindow();
		
		if (shouldHideBackButton)
		{
			BackButton.SetActive (false);
		}
		else
		{
			BackButton.SetActive (HasWindowsHistory);
			// Ensure back button is interactable when shown
			if (HasWindowsHistory)
			{
				var button = BackButton.GetComponent<UnityEngine.UI.Button>();
				if (button != null)
				{
					button.interactable = true;
				}
			}
		}
		
		// Control additional objects
		if (AdditionalObjectsToHideWithWindows != null)
		{
			foreach (var obj in AdditionalObjectsToHideWithWindows)
			{
				if (obj != null)
				{
					obj.SetActive (HasWindowsHistory);
				}
			}
		}
		
		// Update UI visibility for current window
		UpdateUIVisibilityForCurrentWindow();
	}

	public void OpenWindow (Window window)
	{
		// Don't manage externally controlled windows
		if (window.IsManagedExternally)
		{
			return;
		}

		if (CurrentWindow == window)
			return;

		// Store the current window before hiding it
		PreviousWindow = CurrentWindow;

		// Immediately hide the entire previous window GameObject to prevent overlap
		if (PreviousWindow != null)
		{
			// Force immediate deactivation - no animations
			PreviousWindow.gameObject.SetActive (false);
		}

		WindowsHistory.Add (window);
		CurrentWindow = window;
		
		// Ensure the new window is activated and opened
		CurrentWindow.gameObject.SetActive (true);
		CurrentWindow.Open ();
		PlayWindowOpenAnimationObject();
		HasNewWindowInFrame = true;

		// Fire window opened event
		OnWindowOpened?.Invoke(window);
	}

	/// <summary>
	/// Go directly to the main/home window, closing all windows in history.
	/// Called when ESC is pressed from keyboard.
	/// </summary>
	public void GoHome()
	{
		if (TutorialSequenceManager.IsTutorialActive)
		{
			Debug.Log("[WindowsController] GoHome ignored while tutorial sequence is active.");
			return;
		}

		if (CurrentWindow == MainWindow) return;

		// Set CurrentWindow to MainWindow BEFORE firing close events so listeners
		// (e.g. HeaderManager) see the correct current window when they query it.
		CurrentWindow = MainWindow;

		// Close all windows in history in order
		while (WindowsHistory.Count > 0)
		{
			Window w = WindowsHistory[WindowsHistory.Count - 1];
			WindowsHistory.RemoveAt(WindowsHistory.Count - 1);
			if (w != null)
			{
				OnWindowClosed?.Invoke(w);
				w.Close();
				w.gameObject.SetActive(false);
			}
		}

		if (MainWindow != null && !MainWindow.gameObject.activeSelf)
		{
			MainWindow.gameObject.SetActive(true);
		}

		PlayWindowOpenAnimationObject();
		SelectBackToMainTab();

		Debug.Log("[WindowsController] GoHome — returned to main window");
	}

	/// <summary>
	/// Wrapper method for OnClick events in Inspector (no parameters)
	/// </summary>
	public void OnBack()
	{
		OnBackInternal(false, true);
	}

	public void OnBack (bool ignoreCustomBackAction = false, bool selectBackToMainTabOnMain = true)
	{
		OnBackInternal(ignoreCustomBackAction, selectBackToMainTabOnMain);
	}

	private void OnBackInternal(bool ignoreCustomBackAction, bool selectBackToMainTabOnMain)
	{
		if (TutorialSequenceManager.IsTutorialActive)
		{
			Debug.Log("[WindowsController] Back ignored while tutorial sequence is active.");
			return;
		}

		if (!ignoreCustomBackAction && CurrentWindow != null && CurrentWindow.CustomBackAction != null)
		{
			CurrentWindow.CustomBackAction.SafeInvoke ();
			return;
		}

		// Store the window we're closing
		Window closingWindow = CurrentWindow;

		if (WindowsHistory.Count > 0)
		{
			WindowsHistory.RemoveAt (WindowsHistory.Count - 1);
		}

		// Determine the next window before closing current
		Window nextWindow = null;
		if (WindowsHistory.Count > 0)
		{
			nextWindow = WindowsHistory[WindowsHistory.Count - 1];
		}
		else
		{
			nextWindow = MainWindow;
		}

		// Update CurrentWindow to the next window
		CurrentWindow = nextWindow;

		// Close the old window before hiding it (to avoid coroutine errors)
		if (closingWindow != null)
		{
			// Fire window closed event before closing
			OnWindowClosed?.Invoke(closingWindow);
			
			// Close the window first (while still active)
			// But don't let it do animations - immediately hide after
			closingWindow.gameObject.SetActive (false);
		}

		// Show the previous window
		if (CurrentWindow != null && !CurrentWindow.gameObject.activeSelf)
		{
			CurrentWindow.gameObject.SetActive (true);
		}

		PlayWindowOpenAnimationObject();

		if (CurrentWindow == MainWindow && selectBackToMainTabOnMain)
		{
			SelectBackToMainTab();
		}
	}

	private void CloseCurrent ()
	{
		if (CurrentWindow != null)
		{
			// Fire window closed event before closing
			OnWindowClosed?.Invoke(CurrentWindow);
			
			// Always close the current window, regardless of management type
			CurrentWindow.Close ();
			CurrentWindow = null;
			PlayWindowOpenAnimationObject();
		}
	}

	private bool ShouldHideBackButtonForCurrentWindow()
	{
		if (CurrentWindow == null || WindowsToHideBackButton == null || WindowsToHideBackButton.Length == 0)
		{
			return false;
		}

		foreach (var window in WindowsToHideBackButton)
		{
			if (window == CurrentWindow)
			{
				return true;
			}
		}

		return false;
	}
	
	/// <summary>
	/// Updates the visibility of UI elements based on the current window's visibility rules
	/// </summary>
	public void UpdateUIVisibilityForCurrentWindow()
	{
		if (windowUIVisibilityRules == null || windowUIVisibilityRules.Length == 0)
		{
			return;
		}
		
		// First, reset all UI elements to visible (default state)
		ResetAllUIElementsVisibility();
		
		// Then apply visibility rules for the current window
		foreach (var rule in windowUIVisibilityRules)
		{
			if (rule.MatchesWindow(CurrentWindow))
			{
				rule.ApplyVisibilityRule();
			}
		}
	}
	
	/// <summary>
	/// Updates the visibility of UI elements based on a specific GameObject
	/// </summary>
	public void UpdateUIVisibilityForGameObject(GameObject targetGameObject)
	{
		if (windowUIVisibilityRules == null || windowUIVisibilityRules.Length == 0 || targetGameObject == null)
		{
			return;
		}
		
		// Apply visibility rules for the target GameObject (don't reset first)
		foreach (var rule in windowUIVisibilityRules)
		{
			if (rule.MatchesGameObject(targetGameObject))
			{
				rule.ApplyVisibilityRule();
				Debug.Log($"[WindowsController] Applied UI visibility rule for GameObject: {targetGameObject.name}");
			}
		}
	}
	
	/// <summary>
	/// Resets all UI elements controlled by visibility rules to their default visible state
	/// </summary>
	private void ResetAllUIElementsVisibility()
	{
		if (windowUIVisibilityRules == null)
		{
			return;
		}
		
		foreach (var rule in windowUIVisibilityRules)
		{
			rule.ResetVisibility();
		}
	}
	
	/// <summary>
	/// Manually adds a UI visibility rule at runtime for a Window
	/// </summary>
	public void AddUIVisibilityRule(Window targetWindow, GameObject[] uiElementsToHide, bool hideElements = true)
	{
		if (targetWindow == null || uiElementsToHide == null || uiElementsToHide.Length == 0)
		{
			return;
		}
		
		// Create a new rule
		WindowUIVisibilityRule newRule = new WindowUIVisibilityRule
		{
			targetWindow = targetWindow,
			uiElementsToControl = uiElementsToHide,
			hideElements = hideElements
		};
		
		AddRuleToArray(newRule);
		
		// Apply the rule immediately if this is the current window
		if (CurrentWindow == targetWindow)
		{
			UpdateUIVisibilityForCurrentWindow();
		}
	}
	
	/// <summary>
	/// Manually adds a UI visibility rule at runtime for a GameObject
	/// </summary>
	public void AddUIVisibilityRuleForGameObject(GameObject targetGameObject, GameObject[] uiElementsToHide, bool hideElements = true)
	{
		if (targetGameObject == null || uiElementsToHide == null || uiElementsToHide.Length == 0)
		{
			return;
		}
		
		// Create a new rule
		WindowUIVisibilityRule newRule = new WindowUIVisibilityRule
		{
			targetGameObject = targetGameObject,
			uiElementsToControl = uiElementsToHide,
			hideElements = hideElements
		};
		
		AddRuleToArray(newRule);
		
		// Rule can be applied manually when needed via UpdateUIVisibilityForGameObject
	}
	
	/// <summary>
	/// Helper method to add a rule to the array
	/// </summary>
	private void AddRuleToArray(WindowUIVisibilityRule newRule)
	{
		// Expand the array and add the new rule
		if (windowUIVisibilityRules == null)
		{
			windowUIVisibilityRules = new WindowUIVisibilityRule[] { newRule };
		}
		else
		{
			List<WindowUIVisibilityRule> rulesList = new List<WindowUIVisibilityRule>(windowUIVisibilityRules);
			rulesList.Add(newRule);
			windowUIVisibilityRules = rulesList.ToArray();
		}
	}
	
	/// <summary>
	/// Removes all UI visibility rules for a specific window
	/// </summary>
	public void RemoveUIVisibilityRulesForWindow(Window targetWindow)
	{
		if (windowUIVisibilityRules == null || targetWindow == null)
		{
			return;
		}
		
		List<WindowUIVisibilityRule> rulesList = new List<WindowUIVisibilityRule>(windowUIVisibilityRules);
		rulesList.RemoveAll(rule => rule.targetWindow == targetWindow);
		windowUIVisibilityRules = rulesList.ToArray();
	}
	
	/// <summary>
	/// Removes all UI visibility rules for a specific GameObject
	/// </summary>
	public void RemoveUIVisibilityRulesForGameObject(GameObject targetGameObject)
	{
		if (windowUIVisibilityRules == null || targetGameObject == null)
		{
			return;
		}
		
		List<WindowUIVisibilityRule> rulesList = new List<WindowUIVisibilityRule>(windowUIVisibilityRules);
		rulesList.RemoveAll(rule => rule.targetGameObject == targetGameObject);
		windowUIVisibilityRules = rulesList.ToArray();
	}

	/// <summary>
	/// Returns to the main menu by closing all windows in history
	/// </summary>
	public void BackToMainMenu()
	{
		if (TutorialSequenceManager.IsTutorialActive)
		{
			Debug.Log("[WindowsController] BackToMainMenu ignored while tutorial sequence is active.");
			return;
		}

		// Store the window we're closing
		Window closingWindow = CurrentWindow;
		string closingWindowType = closingWindow != null ? closingWindow.GetType().Name : "";

		// Clear the history first
		WindowsHistory.Clear();

		// Set main window as current before handling cleanup
		CurrentWindow = MainWindow;

		// Handle window-specific cleanup BEFORE closing
		var garageSpawner = FindObjectOfType<GarageCarSpawner>();
		
		// Handle SelectCarMenuUI specific cleanup
		if (closingWindowType == "SelectCarMenuUI")
		{
			// Find and destroy any car spawned in SelectCarMenu position
			var selectCarMenu = closingWindow as SelectCarMenuUI;
			if (selectCarMenu != null)
			{
				// Let the SelectCarMenu's Close() method handle destroying its car
				// It already has logic to destroy CarInScene
				Debug.Log("BackToMainMenu: SelectCarMenuUI will clean up its car via Close()");
			}
			
			// Re-enable the garage car spawner
			if (garageSpawner != null)
			{
				garageSpawner.enabled = true;
				
				// Refresh the spawned car (this will clear old car and spawn the selected one)
				garageSpawner.RefreshSpawnedCar();
				Debug.Log("BackToMainMenu: Refreshed garage car after closing SelectCar window");
			}

			// Reset camera blur
			if (CameraInMainMenu.Instance != null)
			{
				CameraInMainMenu.Instance.SetCarSelectMenu(false);
			}
			
			// Extra safety: Find and disable any remaining cars at SelectCar position
			DisableSelectCarPositionCars();
		}
		// Handle LobbyManager (multiplayer) cleanup
		else if (closingWindowType == "LobbyManager")
		{
			if (garageSpawner != null)
			{
				// Refresh to spawn the newly selected car (if any was selected in multiplayer)
				garageSpawner.RefreshSpawnedCar();
				Debug.Log("BackToMainMenu: Refreshed garage car after closing multiplayer lobby");
			}
		}
		// For any other window, ensure garage car is visible
		else if (garageSpawner != null)
		{
			var spawnedCar = garageSpawner.GetSpawnedCar();
			if (spawnedCar != null && !spawnedCar.activeSelf)
			{
				spawnedCar.SetActive(true);
				Debug.Log("BackToMainMenu: Garage car shown after closing " + closingWindowType);
			}
		}

		// Close the old window
		if (closingWindow != null && closingWindow != MainWindow)
		{
			// Fire window closed event before closing
			OnWindowClosed?.Invoke(closingWindow);
			
			// Close and hide the window
			closingWindow.gameObject.SetActive(false);
		}

		// Show the main window
		if (MainWindow != null && !MainWindow.gameObject.activeSelf)
		{
			MainWindow.gameObject.SetActive(true);
			MainWindow.Open();
		}

		PlayWindowOpenAnimationObject();
		SelectBackToMainTab();
	}

	private void SelectBackToMainTab()
	{
		if (MainWindow == null || CurrentWindow != MainWindow)
		{
			return;
		}

		if (FooterTabs == null)
		{
			FooterTabs = FindObjectOfType<FooterTabManager>();
		}

		if (FooterTabs != null)
		{
			FooterTabs.SelectTab(BackToMainTabIndex);
		}
	}

	private bool IsBackToMainTabSelected()
	{
		if (FooterTabs == null)
		{
			FooterTabs = FindObjectOfType<FooterTabManager>();
		}

		return FooterTabs != null && FooterTabs.GetCurrentTabIndex() == BackToMainTabIndex;
	}

	private void PlayWindowOpenAnimationObject()
	{
		if (WindowOpenAnimationObject == null)
		{
			return;
		}

		if (WindowOpenAnimationCoroutine != null)
		{
			StopCoroutine(WindowOpenAnimationCoroutine);
			WindowOpenAnimationCoroutine = null;
		}

		WindowOpenAnimationCoroutine = StartCoroutine(PlayWindowOpenAnimationObjectRoutine());
	}

	private IEnumerator PlayWindowOpenAnimationObjectRoutine()
	{
		WindowOpenAnimationObject.SetActive(true);

		Animator animator = WindowOpenAnimationObject.GetComponent<Animator>();
		if (animator != null)
		{
			animator.Rebind();
			animator.Update(0f);
		}

		yield return new WaitForSecondsRealtime(Mathf.Max(0f, WindowOpenAnimationDuration));

		WindowOpenAnimationObject.SetActive(false);
		WindowOpenAnimationCoroutine = null;
	}
	
	/// <summary>
	/// Disables any cars that might be at the SelectCar position
	/// </summary>
	private void DisableSelectCarPositionCars()
	{
		// Find the SelectCarMenuUI to get the CarPosition
		var selectCarMenu = FindObjectOfType<SelectCarMenuUI>();
		if (selectCarMenu == null) return;
		
		// Find all CarController components in the scene
		var allCarControllers = FindObjectsOfType<CarController>();
		
		foreach (var carController in allCarControllers)
		{
			GameObject car = carController.gameObject;
			
			// Check if car name suggests it's from SelectCar menu or if it's a child of SelectCarMenu transform
			if (car.transform.parent != null && car.transform.parent.name.Contains("CarPosition"))
			{
				car.SetActive(false);
				Debug.Log($"BackToMainMenu: Disabled SelectCar position car: {car.name}");
			}
		}
	}

	/// <summary>
	/// Check if any controller button is pressed
	/// </summary>
	private bool IsAnyControllerButtonPressed()
	{
		return CrossPlatformInput.IsAnyButtonPressed() ||
		       !Mathf.Approximately(Input.GetAxis("Horizontal"), 0) ||
		       !Mathf.Approximately(Input.GetAxis("Vertical"), 0);
	}

	/// <summary>
	/// Auto-select first available button in current window
	/// </summary>
	private void AutoSelectFirstButton()
	{
		if (CurrentWindow == null || EventSystem.current == null) return;

		// Try to find first button in current window
		UnityEngine.UI.Button[] buttons = CurrentWindow.GetComponentsInChildren<UnityEngine.UI.Button>();
		foreach (var button in buttons)
		{
			if (button.interactable && button.gameObject.activeInHierarchy)
			{
				EventSystem.current.SetSelectedGameObject(button.gameObject);
				Debug.Log($"[WindowsController] Auto-selected button: {button.name}");
				break;
			}
		}
	}
}
