using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Universal controller navigation system for all menus.
/// Attach this to any menu GameObject to enable controller support.
/// </summary>
public class MenuControllerNavigation : MonoBehaviour
{
	[Header("Tab Navigation (LB/RB or Left/Right)")]
	[Tooltip("Buttons that switch with LB/RB or joystick Left/Right")]
	[SerializeField] private Button[] tabButtons;
	[Tooltip("Auto-click tab buttons when navigated to")]
	[SerializeField] private bool autoClickTabs = true;
	[Tooltip("Only allow tab navigation on main/root menu (prevents RB conflicts with back button)")]
	[SerializeField] private bool onlyTabsOnMainMenu = true;
	
	[Header("Vertical Navigation (Up/Down)")]
	[Tooltip("Buttons that switch with D-pad or joystick Up/Down")]
	[SerializeField] private Button[] verticalButtons;
	
	[Header("Visual Feedback")]
	[Tooltip("Highlight color for selected button")]
	[SerializeField] private Color selectedColor = Color.white;
	[Tooltip("Normal color for unselected buttons")]
	[SerializeField] private Color normalColor = new Color(0.7f, 0.7f, 0.7f, 1f);
	[Tooltip("Scale multiplier for selected button")]
	[SerializeField] private float selectedScale = 1.1f;
	
	[Tooltip("UI GameObject to show when controller is on Play button (first vertical button)")]
	[SerializeField] private GameObject playButtonIndicatorUI;
	
	[Header("Settings")]
	[SerializeField] private float navigationDelay = 0.2f;
	[SerializeField] private bool startWithFirstButton = true;
	
	private int currentTabIndex = 0;
	private int currentVerticalIndex = 0;
	private float navigationCooldown = 0f;
	private float buttonPressCooldown = 0f;
	private const float BUTTON_PRESS_DELAY = 0.3f;
	private static int enableCount = 0;
	
	private Dictionary<Button, Vector3> originalScales = new Dictionary<Button, Vector3>();
	private Dictionary<Button, ColorBlock> originalColors = new Dictionary<Button, ColorBlock>();
	
	private void OnEnable()
	{
		// Reset tab index to 0 (Career/first tab)
		currentTabIndex = 0;
		currentVerticalIndex = 0;
		
		// Initially hide play button indicator UI (will show when play button is selected)
		if (playButtonIndicatorUI != null)
		{
			playButtonIndicatorUI.SetActive(false);
		}
		
		// Store original scales and colors
		StoreOriginalProperties();
		
		// Reset all button scales to original before applying any visual feedback
		ResetAllButtonScales();
		
		// Increment enable count
		enableCount++;
		
		// Check if we should auto-click first tab
		// Only do this when:
		// 1. Not first time (enableCount > 1)
		// 2. No windows in history (we're on main menu now, not opening another window)
		// 3. Tab buttons exist
		bool shouldAutoClick = enableCount > 1 
			&& WindowsController.Instance != null 
			&& !WindowsController.Instance.HasWindowsHistory 
			&& autoClickTabs 
			&& tabButtons != null 
			&& tabButtons.Length > 0 
			&& tabButtons[0] != null;
			
		// Guard StartCoroutine — Window switching can synchronously deactivate this GO
		// between OnEnable firing and the coroutine starting, producing a warning spam.
		if (shouldAutoClick && gameObject.activeInHierarchy && isActiveAndEnabled)
		{
			StartCoroutine(ClickFirstTabOnReturn());
		}

		if (startWithFirstButton && gameObject.activeInHierarchy && isActiveAndEnabled)
		{
			StartCoroutine(SelectFirstButtonDelayed());
		}
	}
	
	private IEnumerator ClickFirstTabOnReturn()
	{
		yield return new WaitForSeconds(0.15f);
		
		// Only click if this component is still active and enabled
		// This prevents clicking when Settings window has already taken over
		if (!this.isActiveAndEnabled)
		{
			Debug.Log("[MenuController] Component disabled, skipping tab click");
			yield break;
		}

		// Don't override if user intentionally navigated to a different footer tab
		// (e.g. clicked Special Events from Multiplayer — SelectTab already set the new tab)
		var footerTabManager = FindObjectOfType<FooterTabManager>();
		if (footerTabManager != null && tabButtons != null && tabButtons.Length > 0)
		{
			FooterTab currentTab = footerTabManager.GetCurrentTab();
			if (currentTab != null)
			{
				Button currentTabButton = currentTab.GetComponent<Button>();
				if (currentTabButton != null && currentTabButton != tabButtons[0])
				{
					Debug.Log($"[MenuController] User already on non-default tab, skipping Career auto-click");
					yield break;
				}
			}
		}

		if (tabButtons != null && tabButtons.Length > 0 && tabButtons[0] != null)
		{
			tabButtons[0].onClick.Invoke();
			Debug.Log($"[MenuController] Career tab auto-clicked on return: {tabButtons[0].name}");
		}
	}
	
	private void OnDisable()
	{
		// Reset all button scales when menu is closed
		ResetAllButtonScales();
		
		// Hide play button indicator UI
		if (playButtonIndicatorUI != null)
		{
			playButtonIndicatorUI.SetActive(false);
		}
	}
	
	private void StoreOriginalProperties()
	{
		originalScales.Clear();
		originalColors.Clear();
		
		// Store tab buttons
		if (tabButtons != null)
		{
			foreach (var btn in tabButtons)
			{
				if (btn != null)
				{
					if (!originalScales.ContainsKey(btn))
					{
						originalScales[btn] = btn.transform.localScale;
					}
					if (!originalColors.ContainsKey(btn))
					{
						originalColors[btn] = btn.colors;
					}
				}
			}
		}
		
		// Store vertical buttons
		if (verticalButtons != null)
		{
			foreach (var btn in verticalButtons)
			{
				if (btn != null)
				{
					if (!originalScales.ContainsKey(btn))
					{
						originalScales[btn] = btn.transform.localScale;
					}
					if (!originalColors.ContainsKey(btn))
					{
						originalColors[btn] = btn.colors;
					}
				}
			}
		}
	}
	
	private void ResetAllButtonScales()
	{
		// Reset all tab buttons to original scale and colors
		if (tabButtons != null)
		{
			foreach (var btn in tabButtons)
			{
				if (btn != null)
				{
					if (originalScales.ContainsKey(btn))
					{
						btn.transform.localScale = originalScales[btn];
					}
					
					// Restore original colors (inspector values)
					if (originalColors.ContainsKey(btn))
					{
						btn.colors = originalColors[btn];
					}
				}
			}
		}
		
		// Reset all vertical buttons to original scale and colors
		if (verticalButtons != null)
		{
			foreach (var btn in verticalButtons)
			{
				if (btn != null)
				{
					if (originalScales.ContainsKey(btn))
					{
						btn.transform.localScale = originalScales[btn];
					}
					
					// Restore original colors (inspector values) - NOT normalColor!
					if (originalColors.ContainsKey(btn))
					{
						btn.colors = originalColors[btn];
					}
				}
			}
		}
	}
	
	private IEnumerator SelectFirstButtonDelayed()
	{
		yield return new WaitForSeconds(0.1f);
		
		// Don't auto-select if a window has been opened (e.g., settings)
		if (WindowsController.Instance != null && WindowsController.Instance.HasWindowsHistory)
		{
			Debug.Log("[MenuController] Window opened, skipping auto-select");
			yield break;
		}
		
		// Only auto-select and apply visual feedback if controller is connected on desktop platform
		if (!CrossPlatformInput.ShouldUseControllerUI())
		{
			Debug.Log("[MenuController] Controller not connected or not on desktop platform, skipping auto-select");
			yield break;
		}
		
		Debug.Log($"[MenuController] Initializing - Tab Index: {currentTabIndex}, Vertical Index: {currentVerticalIndex}");
		
		// Try to select first vertical button, then tab button
		if (verticalButtons != null && verticalButtons.Length > 0 && verticalButtons[0] != null)
		{
			SelectButton(verticalButtons[0]);
		}
		else if (tabButtons != null && tabButtons.Length > 0 && tabButtons[0] != null)
		{
			SelectButton(tabButtons[0]);
		}
	}
	
	private void Update()
	{
		// Only process controller input if controller is connected on desktop platform
		if (!CrossPlatformInput.ShouldUseControllerUI())
		{
			// Ensure all buttons are reset if controller disconnects
			ResetAllButtonScales();
			return;
		}
		
		// Decrease navigation cooldown always — even when a sub-window is open
		if (navigationCooldown > 0)
			navigationCooldown -= Time.deltaTime;
		
		// Tab navigation (LB/RB + joystick + arrows) always runs regardless of which
		// sub-window is active. This lets the user switch footer tabs from anywhere
		// (multiplayer lobby, etc.). FooterTabManager.SelectTab() calls OnBack() internally
		// so the sub-window also closes in the same action.
		if (navigationCooldown <= 0)
			HandleTabNavigation();
		
		// Vertical navigation and button press only work when THIS window is the active one
		Window windowComponent = GetComponent<Window>();
		if (windowComponent != null && WindowsController.Instance != null)
		{
			if (WindowsController.Instance.CurrentWindow != windowComponent)
			{
				// Sub-window is active — tab nav already handled above, skip the rest
				return;
			}
		}
		
		if (navigationCooldown > 0)
			return;
		
		if (buttonPressCooldown > 0)
		{
			buttonPressCooldown -= Time.deltaTime;
		}
		
		HandleVerticalNavigation();
		HandleButtonPress();
	}
	
	private void HandleTabNavigation()
	{
		if (TutorialSequenceManager.IsTutorialActive) return;

		if (tabButtons == null || tabButtons.Length == 0) return;
		
		// If Settings is open, it handles its own LB/RB tab switching — don't interfere
		if (WindowsController.Instance != null && WindowsController.Instance.HasWindowsHistory &&
		    WindowsController.Instance.CurrentWindow != null &&
		    WindowsController.Instance.CurrentWindow.GetComponent<SettingsUIManager>() != null)
		{
			return;
		}
		
		float horizontal = Input.GetAxis("Horizontal");
		bool leftPressed  = (horizontal < -0.5f) || CrossPlatformInput.GetLeftShoulder()  || Input.GetKeyDown(KeyCode.LeftArrow);
		bool rightPressed = (horizontal >  0.5f) || CrossPlatformInput.GetRightShoulder() || Input.GetKeyDown(KeyCode.RightArrow);
		
		if (!leftPressed && !rightPressed) return;
		if (leftPressed && rightPressed) return;
		
		// Delegate direction entirely to FooterTabManager (visual L→R order).
		// This avoids any index-mismatch between the tabButtons Inspector array
		// (which can be in any order) and the actual on-screen tab sequence.
		var ftm = FindObjectOfType<FooterTabManager>();
		if (ftm == null) return;
		
		// LB / left arrow / joystick-left  → move LEFT  = visual direction -1
		// RB / right arrow / joystick-right → move RIGHT = visual direction +1
		int direction  = leftPressed ? -1 : 1;
		int currentIdx = ftm.GetCurrentTabIndex();
		int nextIdx    = ftm.GetNextUnlockedTabIndex(currentIdx, direction);
		
		if (nextIdx == currentIdx) return; // no unlocked tab in that direction
		
		// Switch the tab
		ftm.SelectTab(nextIdx);
		navigationCooldown = navigationDelay;
		
		// Update visual feedback on the matching tabButton (if any)
		FooterTab newFooterTab = ftm.GetCurrentTab();
		if (newFooterTab != null)
		{
			for (int i = 0; i < tabButtons.Length; i++)
			{
				if (tabButtons[i] != null && tabButtons[i].GetComponent<FooterTab>() == newFooterTab)
				{
					currentTabIndex = i;
					SelectButton(tabButtons[i]);
					break;
				}
			}
		}
		
		Debug.Log($"[MenuController] Tab {(leftPressed ? "LEFT" : "RIGHT")} → footer index {nextIdx}");
	}
	
	private void HandleVerticalNavigation()
	{
		if (verticalButtons == null || verticalButtons.Length == 0) return;
		
		float vertical = Input.GetAxis("Vertical");
		bool upPressed = (vertical > 0.5f) || Input.GetKeyDown(KeyCode.UpArrow);
		bool downPressed = (vertical < -0.5f) || Input.GetKeyDown(KeyCode.DownArrow);
		
		// Only process one direction at a time
		if (upPressed && !downPressed)
		{
			currentVerticalIndex--;
			if (currentVerticalIndex < 0) currentVerticalIndex = verticalButtons.Length - 1;
			
			if (verticalButtons[currentVerticalIndex] != null)
			{
				SelectButton(verticalButtons[currentVerticalIndex]);
				navigationCooldown = navigationDelay;
				buttonPressCooldown = 0.1f; // Small cooldown to prevent accidental press during navigation
				Debug.Log($"[MenuController] Vertical UP to: {verticalButtons[currentVerticalIndex].name} (Index: {currentVerticalIndex})");
			}
		}
		else if (downPressed && !upPressed)
		{
			currentVerticalIndex++;
			if (currentVerticalIndex >= verticalButtons.Length) currentVerticalIndex = 0;
			
			if (verticalButtons[currentVerticalIndex] != null)
			{
				SelectButton(verticalButtons[currentVerticalIndex]);
				navigationCooldown = navigationDelay;
				buttonPressCooldown = 0.1f; // Small cooldown to prevent accidental press during navigation
				Debug.Log($"[MenuController] Vertical DOWN to: {verticalButtons[currentVerticalIndex].name} (Index: {currentVerticalIndex})");
			}
		}
	}
	
	private void HandleButtonPress()
	{
		// Check cooldown to prevent double-clicking
		if (buttonPressCooldown > 0) return;
		
		// A button (cross-platform) - Submit/Click
		if (CrossPlatformInput.GetButtonSouth() || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
		{
			if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
			{
				Button selectedButton = EventSystem.current.currentSelectedGameObject.GetComponent<Button>();
				if (selectedButton != null && selectedButton.interactable)
				{
					selectedButton.onClick.Invoke();
					buttonPressCooldown = BUTTON_PRESS_DELAY;
					Debug.Log($"[MenuController] Button clicked: {selectedButton.name}");
				}
			}
		}
	}
	
	private void SelectButton(Button button)
	{
		if (button == null || !button.gameObject.activeInHierarchy || !button.interactable)
			return;
			
		if (EventSystem.current != null)
		{
			EventSystem.current.SetSelectedGameObject(button.gameObject);
		}
		
		// Apply visual feedback
		ApplyVisualFeedback(button);
	}
	
	private void ApplyVisualFeedback(Button selectedButton)
	{
		// Only apply visual feedback if controller is connected on desktop platform
		if (!CrossPlatformInput.ShouldUseControllerUI())
		{
			// Ensure all buttons are restored to original scale and colors when controller is not active
			ResetAllButtonScales();
			
			// Hide play button indicator UI
			if (playButtonIndicatorUI != null)
			{
				playButtonIndicatorUI.SetActive(false);
			}
			return;
		}
		
		// Reset all buttons in vertical array to controller's unselected state
		if (verticalButtons != null)
		{
			foreach (var btn in verticalButtons)
			{
				if (btn != null && originalScales.ContainsKey(btn))
				{
					// Reset scale to original
					btn.transform.localScale = originalScales[btn];
					
					// Set to unselected color (for controller mode)
					ColorBlock colors = btn.colors;
					colors.normalColor = normalColor;
					colors.highlightedColor = normalColor;
					btn.colors = colors;
				}
			}
		}
		
		// Check if selected button is the play button (first vertical button)
		bool isPlayButton = false;
		if (verticalButtons != null && verticalButtons.Length > 0 && selectedButton == verticalButtons[0])
		{
			isPlayButton = true;
		}
		
		// Show/hide play button indicator UI
		if (playButtonIndicatorUI != null)
		{
			playButtonIndicatorUI.SetActive(isPlayButton);
			if (isPlayButton)
			{
				Debug.Log("[MenuController] Play button indicator UI enabled");
			}
		}
		
		// Highlight selected button ONLY if it's in vertical buttons (not tab buttons)
		bool isVerticalButton = false;
		if (verticalButtons != null)
		{
			foreach (var btn in verticalButtons)
			{
				if (btn == selectedButton)
				{
					isVerticalButton = true;
					break;
				}
			}
		}
		
		if (isVerticalButton && selectedButton != null && originalScales.ContainsKey(selectedButton))
		{
			// Scale up
			selectedButton.transform.localScale = originalScales[selectedButton] * selectedScale;
			
			// Change color
			ColorBlock colors = selectedButton.colors;
			colors.normalColor = selectedColor;
			colors.highlightedColor = selectedColor;
			selectedButton.colors = colors;
			
			Debug.Log($"[MenuController] Visual feedback applied to: {selectedButton.name}");
		}
	}
	
	// Public methods to control programmatically

	public void SelectTabByIndex(int index)
	{
		if (tabButtons != null && index >= 0 && index < tabButtons.Length)
		{
			currentTabIndex = index;
			SelectButton(tabButtons[index]);
		}
	}
	
	public void SelectVerticalByIndex(int index)
	{
		if (verticalButtons != null && index >= 0 && index < verticalButtons.Length)
		{
			currentVerticalIndex = index;
			SelectButton(verticalButtons[index]);
		}
	}
}
