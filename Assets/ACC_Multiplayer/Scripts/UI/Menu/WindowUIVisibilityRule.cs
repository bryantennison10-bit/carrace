using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Defines a rule for controlling UI element visibility when a specific window is opened
/// This allows you to hide or show specific UI components for different windows
/// </summary>
[System.Serializable]
public class WindowUIVisibilityRule
{
	[Tooltip("The window this visibility rule applies to")]
	public Window targetWindow;
	
	[Tooltip("Alternative: GameObject this visibility rule applies to (if not using Window)")]
	public GameObject targetGameObject;
	
	[Tooltip("UI elements (GameObjects) to control visibility for")]
	public GameObject[] uiElementsToControl;
	
	[Tooltip("If true, hides the UI elements. If false, shows them")]
	public bool hideElements = true;
	
	[Tooltip("Optional: Custom name for this rule (for organization in Inspector)")]
	public string ruleName = "UI Visibility Rule";
	
	// Store original visibility state to restore later
	private Dictionary<GameObject, bool> originalStates = new Dictionary<GameObject, bool>();
	
	/// <summary>
	/// Checks if this rule matches the given window
	/// </summary>
	public bool MatchesWindow(Window window)
	{
		if (targetWindow != null)
		{
			return targetWindow == window;
		}
		return false;
	}
	
	/// <summary>
	/// Checks if this rule matches the given GameObject
	/// </summary>
	public bool MatchesGameObject(GameObject gameObject)
	{
		if (targetGameObject != null)
		{
			return targetGameObject == gameObject;
		}
		return false;
	}
	
	/// <summary>
	/// Checks if this rule has a valid target (either Window or GameObject)
	/// </summary>
	public bool HasValidTarget()
	{
		return targetWindow != null || targetGameObject != null;
	}
	
	/// <summary>
	/// Applies the visibility rule to the UI elements
	/// </summary>
	public void ApplyVisibilityRule()
	{
		if (uiElementsToControl == null || uiElementsToControl.Length == 0)
		{
			return;
		}
		
		foreach (var uiElement in uiElementsToControl)
		{
			if (uiElement != null)
			{
				// Store the original state before changing it
				if (!originalStates.ContainsKey(uiElement))
				{
					originalStates[uiElement] = uiElement.activeSelf;
				}
				
				// Apply the visibility rule
				uiElement.SetActive(!hideElements);
			}
		}
	}
	
	/// <summary>
	/// Resets UI elements to their original visibility state
	/// </summary>
	public void ResetVisibility()
	{
		if (uiElementsToControl == null || uiElementsToControl.Length == 0)
		{
			return;
		}
		
		foreach (var uiElement in uiElementsToControl)
		{
			if (uiElement != null)
			{
				// Restore original state if we have it stored
				if (originalStates.ContainsKey(uiElement))
				{
					uiElement.SetActive(originalStates[uiElement]);
				}
				else
				{
					// Default to visible if we don't have the original state
					uiElement.SetActive(true);
				}
			}
		}
	}
	
	/// <summary>
	/// Clears the stored original states
	/// </summary>
	public void ClearStoredStates()
	{
		originalStates.Clear();
	}
}
