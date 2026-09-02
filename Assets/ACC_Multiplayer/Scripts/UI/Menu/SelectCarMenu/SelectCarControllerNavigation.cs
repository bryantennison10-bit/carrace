using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Controller navigation for Select Car menu.
/// Handles car switching (LB/RB) and button navigation (Joystick).
/// Auto-triggers Description and Color buttons on navigation (like tabs).
/// Select button requires A button press.
/// When on Color button, Up/Down navigates colors.
/// </summary>
public class SelectCarControllerNavigation : MonoBehaviour
{
	[Header("Car Navigation Buttons")]
	[Tooltip("Button to switch to previous car (triggered by LB)")]
	[SerializeField] private Button previousCarButton;
	[Tooltip("Button to switch to next car (triggered by RB)")]
	[SerializeField] private Button nextCarButton;
	
	[Header("UI Navigation Buttons")]
	[Tooltip("Buttons to navigate with joystick (Up/Down or Left/Right). Order: Description, Color, Select")]
	[SerializeField] private Button[] navigationButtons;
	
	[Header("Color Panel Reference")]
	[Tooltip("Reference to CarSetColorUI for color navigation")]
	[SerializeField] private CarSetColorUI colorPanel;
	
	[Header("Visual Feedback")]
	[Tooltip("Highlight color for selected button")]
	[SerializeField] private Color selectedColor = Color.white;
	[Tooltip("Normal color for unselected buttons")]
	[SerializeField] private Color normalColor = new Color(0.7f, 0.7f, 0.7f, 1f);
	[Tooltip("Scale multiplier for selected button")]
	[SerializeField] private float selectedScale = 1.1f;
	
	[Header("Settings")]
	[Tooltip("Linear navigation (no wrap around) or circular")]
	[SerializeField] private bool linearNavigation = true;
	[Tooltip("Cooldown between button presses to prevent double-clicking")]
	[SerializeField] private float buttonPressCooldown = 0.3f;
	
	// Private state
	private int currentButtonIndex = 0;
	private float lastHorizontalInput = 0f;
	private float lastVerticalInput = 0f;
	private float cooldownTimer = 0f;
	
	private Dictionary<Button, Vector3> originalScales = new Dictionary<Button, Vector3>();
	private Dictionary<Button, ColorBlock> originalColors = new Dictionary<Button, ColorBlock>();
	
	private SelectCarMenuUI selectCarMenu;
	
	private void OnEnable()
	{
		// Get reference to SelectCarMenuUI
		selectCarMenu = GetComponent<SelectCarMenuUI>();
		
		// Reset to first button
		currentButtonIndex = 0;
		
		// Store original properties
		StoreOriginalButtonProperties();
		
		// Select first button and auto-trigger it (Description panel)
		if (navigationButtons != null && navigationButtons.Length > 0 && navigationButtons[0] != null)
		{
			ApplyVisualFeedback(navigationButtons[0], true);
			// Auto-trigger first button (Description) on enable
			navigationButtons[0].onClick.Invoke();
			Debug.Log("[SelectCarController] Auto-triggered Description button on enable");
		}
		
		// Log setup
		Debug.Log($"[SelectCarController] OnEnable - {navigationButtons?.Length ?? 0} navigation buttons assigned");
	}
	
	private void OnDisable()
	{
		// Reset all button visuals
		ResetAllButtons();
	}
	
	private void Update()
	{
		// Only process if this window is active
		if (WindowsController.Instance.CurrentWindow != selectCarMenu)
		{
			return;
		}
		
		// Update cooldown
		if (cooldownTimer > 0)
		{
			cooldownTimer -= Time.deltaTime;
		}
		
		// Handle car navigation with LB/RB and keyboard arrow/WASD keys
		HandleCarNavigation();
		
		// Handle color panel shortcut with C key
		HandleColorPanelKey();
		
		// Handle button navigation with joystick
		HandleButtonNavigation();
		
		// Handle button press with A button
		HandleButtonPress();
	}
	
	private void HandleCarNavigation()
	{
		bool lbPressed = CrossPlatformInput.GetLeftShoulder(); // LB/L1
		bool rbPressed = CrossPlatformInput.GetRightShoulder(); // RB/R1
		
		// Keyboard: Left Arrow / A = previous car, Right Arrow / D = next car
		bool prevKeyPressed = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
		bool nextKeyPressed = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
		
		if ((rbPressed || nextKeyPressed) && nextCarButton != null && nextCarButton.interactable)
		{
			nextCarButton.onClick.Invoke();
			Debug.Log("[SelectCarController] Next car - RB/Right Arrow/D pressed");
		}
		else if ((lbPressed || prevKeyPressed) && previousCarButton != null && previousCarButton.interactable)
		{
			previousCarButton.onClick.Invoke();
			Debug.Log("[SelectCarController] Previous car - LB/Left Arrow/A pressed");
		}
	}
	
	private void HandleColorPanelKey()
	{
		// C key opens the Color panel (navigation button at index 1)
		if (Input.GetKeyDown(KeyCode.C))
		{
			if (navigationButtons != null && navigationButtons.Length > 1 && navigationButtons[1] != null)
			{
				int previousIndex = currentButtonIndex;
				if (previousIndex != 1 && previousIndex >= 0 && previousIndex < navigationButtons.Length)
				{
					ApplyVisualFeedback(navigationButtons[previousIndex], false);
				}
				currentButtonIndex = 1;
				ApplyVisualFeedback(navigationButtons[1], true);
				navigationButtons[1].onClick.Invoke();
				Debug.Log("[SelectCarController] Color panel opened - C key pressed");
			}
		}
	}
	
	private void HandleButtonNavigation()
	{
		if (navigationButtons == null || navigationButtons.Length == 0) return;
		
		// Get joystick input
		float currentHorizontal = Input.GetAxis("Horizontal");
		float currentVertical = Input.GetAxis("Vertical");
		
		// Skip axis-based navigation when keyboard car nav keys are held (prevents conflict)
		bool keyboardCarNavHeld = Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow) ||
		                          Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.D);
		if (keyboardCarNavHeld)
		{
			lastHorizontalInput = currentHorizontal;
			lastVerticalInput = currentVertical;
			return;
		}
		
		// Rising edge detection
		bool leftPressed = (lastHorizontalInput >= -0.5f && currentHorizontal < -0.5f);
		bool rightPressed = (lastHorizontalInput <= 0.5f && currentHorizontal > 0.5f);
		bool upPressed = (lastVerticalInput <= 0.5f && currentVertical > 0.5f);
		bool downPressed = (lastVerticalInput >= -0.5f && currentVertical < -0.5f);
		
		// Special handling when on Color button (index 1)
		if (currentButtonIndex == 1 && colorPanel != null)
		{
			// Up/Down navigates colors
			if (upPressed)
			{
				colorPanel.SelectPreviousColor();
			}
			else if (downPressed)
			{
				colorPanel.SelectNextColor();
			}
			
			// Left/Right navigates buttons (Description <- Color -> Select)
			if (leftPressed)
			{
				// Go to Description (index 0)
				int previousIndex = currentButtonIndex;
				currentButtonIndex = 0;
				ApplyVisualFeedback(navigationButtons[previousIndex], false);
				ApplyVisualFeedback(navigationButtons[currentButtonIndex], true);
				navigationButtons[currentButtonIndex].onClick.Invoke();
				Debug.Log($"[SelectCarController] Navigate LEFT from Color to Description");
			}
			else if (rightPressed)
			{
				// Go to Select (index 2)
				int previousIndex = currentButtonIndex;
				currentButtonIndex = 2;
				ApplyVisualFeedback(navigationButtons[previousIndex], false);
				ApplyVisualFeedback(navigationButtons[currentButtonIndex], true);
				Debug.Log($"[SelectCarController] Navigate RIGHT from Color to Select");
			}
		}
		else
		{
			// Normal button navigation (all directions)
			// Navigate to previous button (Up or Left)
			if (upPressed || leftPressed)
			{
				int previousIndex = currentButtonIndex;
				if (linearNavigation)
				{
					// Linear: Stop at first
					if (currentButtonIndex > 0)
					{
						currentButtonIndex--;
					}
				}
				else
				{
					// Circular: Wrap to last
					currentButtonIndex--;
					if (currentButtonIndex < 0) currentButtonIndex = navigationButtons.Length - 1;
				}
				
				if (previousIndex != currentButtonIndex)
				{
					ApplyVisualFeedback(navigationButtons[previousIndex], false);
					ApplyVisualFeedback(navigationButtons[currentButtonIndex], true);
					Debug.Log($"[SelectCarController] Navigate UP/LEFT - Index: {currentButtonIndex}, Button: {navigationButtons[currentButtonIndex].name}");
					
					// Auto-trigger Description (index 0) and Color (index 1) buttons like tabs
					if (currentButtonIndex < 2 && navigationButtons[currentButtonIndex] != null)
					{
						navigationButtons[currentButtonIndex].onClick.Invoke();
						Debug.Log($"[SelectCarController] Auto-triggered button at index {currentButtonIndex}");
					}
				}
			}
			// Navigate to next button (Down or Right)
			else if (downPressed || rightPressed)
			{
				int previousIndex = currentButtonIndex;
				if (linearNavigation)
				{
					// Linear: Stop at last
					if (currentButtonIndex < navigationButtons.Length - 1)
					{
						currentButtonIndex++;
					}
				}
				else
				{
					// Circular: Wrap to first
					currentButtonIndex++;
					if (currentButtonIndex >= navigationButtons.Length) currentButtonIndex = 0;
				}
				
				if (previousIndex != currentButtonIndex)
				{
					ApplyVisualFeedback(navigationButtons[previousIndex], false);
					ApplyVisualFeedback(navigationButtons[currentButtonIndex], true);
					Debug.Log($"[SelectCarController] Navigate DOWN/RIGHT - Index: {currentButtonIndex}, Button: {navigationButtons[currentButtonIndex].name}");
					
					// Auto-trigger Description (index 0) and Color (index 1) buttons like tabs
					if (currentButtonIndex < 2 && navigationButtons[currentButtonIndex] != null)
					{
						navigationButtons[currentButtonIndex].onClick.Invoke();
						Debug.Log($"[SelectCarController] Auto-triggered button at index {currentButtonIndex}");
					}
				}
			}
		}
		
		// Store input for next frame
		lastHorizontalInput = currentHorizontal;
		lastVerticalInput = currentVertical;
	}
	
	private void HandleButtonPress()
	{
		if (navigationButtons == null || navigationButtons.Length == 0) return;
		if (cooldownTimer > 0) return;
		
		// A button (cross-platform) or Enter/Space key - ONLY for Select button (index 2)
		if (CrossPlatformInput.GetButtonSouth() || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
		{
			// Only trigger if we're on the Select button (index 2)
			// Do NOT trigger on Description (0) or Colors (1)
			if (currentButtonIndex == 2)
			{
				if (currentButtonIndex < navigationButtons.Length)
				{
					Button currentButton = navigationButtons[currentButtonIndex];
					
					if (currentButton != null && currentButton.interactable)
					{
						Debug.Log($"[SelectCarController] Select button pressed - Starting game");
						currentButton.onClick.Invoke();
						cooldownTimer = buttonPressCooldown;
					}
				}
			}
			else
			{
				// A button does nothing on Description or Colors panels
				Debug.Log($"[SelectCarController] A button ignored - not on Select button (current index: {currentButtonIndex})");
			}
		}
	}
	
	// Visual Feedback Methods
	private void StoreOriginalButtonProperties()
	{
		originalScales.Clear();
		originalColors.Clear();
		
		if (navigationButtons == null) return;
		
		foreach (var button in navigationButtons)
		{
			if (button != null)
			{
				originalScales[button] = button.transform.localScale;
				originalColors[button] = button.colors;
			}
		}
	}
	
	private void ApplyVisualFeedback(Button button, bool selected)
	{
		if (button == null) return;
		
		// Apply scale
		if (originalScales.ContainsKey(button))
		{
			button.transform.localScale = selected ? originalScales[button] * selectedScale : originalScales[button];
		}
		
		// Apply color
		if (originalColors.ContainsKey(button))
		{
			ColorBlock colors = button.colors;
			colors.normalColor = selected ? selectedColor : normalColor;
			button.colors = colors;
		}
	}
	
	private void ResetAllButtons()
	{
		if (navigationButtons == null) return;
		
		foreach (var button in navigationButtons)
		{
			if (button != null)
			{
				if (originalScales.ContainsKey(button))
				{
					button.transform.localScale = originalScales[button];
				}
				if (originalColors.ContainsKey(button))
				{
					button.colors = originalColors[button];
				}
			}
		}
	}
	
	// Public method to programmatically set button index
	public void SetCurrentButtonIndex(int index)
	{
		if (navigationButtons == null || index < 0 || index >= navigationButtons.Length) return;
		
		// Deselect old button
		if (currentButtonIndex >= 0 && currentButtonIndex < navigationButtons.Length)
		{
			ApplyVisualFeedback(navigationButtons[currentButtonIndex], false);
		}
		
		// Select new button
		currentButtonIndex = index;
		ApplyVisualFeedback(navigationButtons[currentButtonIndex], true);
	}
}
