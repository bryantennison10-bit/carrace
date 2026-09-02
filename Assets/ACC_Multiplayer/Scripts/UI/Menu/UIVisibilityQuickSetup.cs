using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Helper script to quickly configure common UI visibility patterns
/// Attach this to your scene and configure common UI hiding scenarios
/// </summary>
public class UIVisibilityQuickSetup : MonoBehaviour
{
    [Header("Common UI Elements to Control")]
    [Tooltip("Main header UI that might need to be hidden")]
    [SerializeField] GameObject headerUI;
    
    [Tooltip("Footer/Tab system UI that might need to be hidden")]
    [SerializeField] GameObject footerUI;
    
    [Tooltip("Side panel or menu that might need to be hidden")]
    [SerializeField] GameObject sidePanel;
    
    [Header("Quick Setup Options")]
    [Tooltip("Hide header and footer when Settings window opens")]
    [SerializeField] bool hideUIInSettings = true;
    
    [Tooltip("Hide footer when any popup/overlay window opens")]
    [SerializeField] bool hideFooterInPopups = true;
    
    [Header("Custom Windows")]
    [Tooltip("Additional windows where you want to hide UI")]
    [SerializeField] Window[] customWindowsToHideUI;
    
    [Tooltip("What to hide in custom windows")]
    [SerializeField] GameObject[] customUIElementsToHide;

    void Start()
    {
        SetupCommonRules();
        SetupCustomRules();
    }
    
    /// <summary>
    /// Sets up common UI visibility rules
    /// </summary>
    private void SetupCommonRules()
    {
        if (WindowsController.Instance == null)
        {
            Debug.LogWarning("WindowsController not found! Cannot setup UI visibility rules.");
            return;
        }
        
        // Setup for Settings window
        if (hideUIInSettings)
        {
            SetupSettingsWindowRule();
        }
        
        // Setup for popup/overlay windows
        if (hideFooterInPopups)
        {
            SetupPopupWindowRules();
        }
    }
    
    /// <summary>
    /// Hides header and footer when Settings window opens
    /// </summary>
    private void SetupSettingsWindowRule()
    {
        SettingsUI settingsWindow = FindObjectOfType<SettingsUI>(true);
        
        if (settingsWindow == null)
        {
            Debug.LogWarning("SettingsUI not found in scene");
            return;
        }
        
        List<GameObject> uiToHide = new List<GameObject>();
        if (headerUI != null) uiToHide.Add(headerUI);
        if (footerUI != null) uiToHide.Add(footerUI);
        
        if (uiToHide.Count > 0)
        {
            WindowsController.Instance.AddUIVisibilityRule(
                settingsWindow,
                uiToHide.ToArray(),
                hideElements: true
            );
            Debug.Log("✓ Setup: Settings window will hide header/footer");
        }
    }
    
    /// <summary>
    /// Hides footer for common popup/overlay windows
    /// </summary>
    private void SetupPopupWindowRules()
    {
        if (footerUI == null)
        {
            return;
        }
        
        // Find common popup windows and hide footer for them
        // Add more window types here as needed
        
        // Example: If you have a confirmation dialog window
        // ConfirmationDialog confirmDialog = FindObjectOfType<ConfirmationDialog>(true);
        // if (confirmDialog != null)
        // {
        //     WindowsController.Instance.AddUIVisibilityRule(
        //         confirmDialog,
        //         new GameObject[] { footerUI },
        //         hideElements: true
        //     );
        // }
    }
    
    /// <summary>
    /// Sets up rules for custom windows specified in Inspector
    /// </summary>
    private void SetupCustomRules()
    {
        if (WindowsController.Instance == null || 
            customWindowsToHideUI == null || 
            customWindowsToHideUI.Length == 0 ||
            customUIElementsToHide == null || 
            customUIElementsToHide.Length == 0)
        {
            return;
        }
        
        foreach (var window in customWindowsToHideUI)
        {
            if (window != null)
            {
                WindowsController.Instance.AddUIVisibilityRule(
                    window,
                    customUIElementsToHide,
                    hideElements: true
                );
                Debug.Log($"✓ Setup: Custom rule for {window.name}");
            }
        }
    }
    
    /// <summary>
    /// Call this to hide specific UI elements for a window at runtime
    /// </summary>
    public void AddQuickRule(Window window, params GameObject[] uiElements)
    {
        if (WindowsController.Instance != null && window != null && uiElements != null && uiElements.Length > 0)
        {
            WindowsController.Instance.AddUIVisibilityRule(window, uiElements, true);
        }
    }
    
    /// <summary>
    /// Quick method: Hide header for a specific window
    /// </summary>
    public void HideHeaderFor(Window window)
    {
        if (headerUI != null)
        {
            AddQuickRule(window, headerUI);
        }
    }
    
    /// <summary>
    /// Quick method: Hide footer for a specific window
    /// </summary>
    public void HideFooterFor(Window window)
    {
        if (footerUI != null)
        {
            AddQuickRule(window, footerUI);
        }
    }
    
    /// <summary>
    /// Quick method: Hide both header and footer for a specific window
    /// </summary>
    public void HideHeaderAndFooterFor(Window window)
    {
        List<GameObject> uiToHide = new List<GameObject>();
        if (headerUI != null) uiToHide.Add(headerUI);
        if (footerUI != null) uiToHide.Add(footerUI);
        
        if (uiToHide.Count > 0)
        {
            AddQuickRule(window, uiToHide.ToArray());
        }
    }
    
    /// <summary>
    /// Quick method: Hide all common UI (header, footer, side panel) for a window
    /// </summary>
    public void HideAllCommonUIFor(Window window)
    {
        List<GameObject> uiToHide = new List<GameObject>();
        if (headerUI != null) uiToHide.Add(headerUI);
        if (footerUI != null) uiToHide.Add(footerUI);
        if (sidePanel != null) uiToHide.Add(sidePanel);
        
        if (uiToHide.Count > 0)
        {
            AddQuickRule(window, uiToHide.ToArray());
        }
    }
}
