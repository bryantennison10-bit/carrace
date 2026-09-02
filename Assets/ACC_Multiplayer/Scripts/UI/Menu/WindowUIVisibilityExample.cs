using UnityEngine;

/// <summary>
/// Example script demonstrating how to use the WindowsController UI Visibility System
/// This shows how to add UI visibility rules both in the Unity Inspector and at runtime
/// </summary>
public class WindowUIVisibilityExample : MonoBehaviour
{
	[Header("Example: Runtime Configuration")]
	[Tooltip("The window where you want to control UI visibility")]
	[SerializeField] Window targetWindow;
	
	[Tooltip("UI elements you want to hide when the target window opens")]
	[SerializeField] GameObject[] uiElementsToHide;
	
	[Tooltip("If true, adds the rule when this script starts")]
	[SerializeField] bool addRuleOnStart = false;
	
	void Start()
	{
		if (addRuleOnStart && targetWindow != null && uiElementsToHide != null && uiElementsToHide.Length > 0)
		{
			AddUIVisibilityRuleExample();
		}
	}
	
	/// <summary>
	/// Example method showing how to add a UI visibility rule at runtime
	/// Call this method to dynamically add rules during gameplay
	/// </summary>
	public void AddUIVisibilityRuleExample()
	{
		if (WindowsController.Instance == null)
		{
			Debug.LogError("WindowsController instance not found!");
			return;
		}
		
		// Add a rule to hide UI elements when targetWindow opens
		WindowsController.Instance.AddUIVisibilityRule(
			targetWindow: targetWindow,
			uiElementsToHide: uiElementsToHide,
			hideElements: true  // true = hide, false = show
		);
		
		Debug.Log($"Added UI visibility rule for window: {targetWindow.name}");
	}
	
	/// <summary>
	/// Example method showing how to remove all visibility rules for a window
	/// </summary>
	public void RemoveUIVisibilityRuleExample()
	{
		if (WindowsController.Instance == null || targetWindow == null)
		{
			return;
		}
		
		WindowsController.Instance.RemoveUIVisibilityRulesForWindow(targetWindow);
		Debug.Log($"Removed UI visibility rules for window: {targetWindow.name}");
	}
	
	/// <summary>
	/// Example: Hide specific UI elements when Settings window opens
	/// </summary>
	public void HideFooterWhenSettingsOpen()
	{
		// Find the settings window
		SettingsUI settingsWindow = FindObjectOfType<SettingsUI>();
		
		// Find the footer/tab system
		GameObject footer = GameObject.Find("FooterTabs");
		
		if (settingsWindow != null && footer != null)
		{
			// Hide footer when settings opens
			WindowsController.Instance.AddUIVisibilityRule(
				settingsWindow,
				new GameObject[] { footer },
				hideElements: true
			);
		}
	}
	
	/// <summary>
	/// Example: Hide multiple UI elements for a custom window
	/// </summary>
	public void HideMultipleUIElements()
	{
		// Find or assign your custom window
		Window myCustomWindow = targetWindow;
		
		// Find multiple UI elements to hide
		GameObject header = GameObject.Find("Header");
		GameObject footer = GameObject.Find("Footer");
		GameObject sidePanel = GameObject.Find("SidePanel");
		
		if (myCustomWindow != null)
		{
			// Hide all these elements when myCustomWindow opens
			WindowsController.Instance.AddUIVisibilityRule(
				myCustomWindow,
				new GameObject[] { header, footer, sidePanel },
				hideElements: true
			);
		}
	}
}
