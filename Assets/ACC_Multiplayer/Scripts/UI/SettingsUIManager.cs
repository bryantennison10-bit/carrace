using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Settings UI Manager - Handles tab switching and panel management for Settings UI
/// </summary>
public class SettingsUIManager : MonoBehaviour
{
    [System.Serializable]
    public class TabPanelPair
    {
        public Button tabButton;
        public GameObject panel;
        [Tooltip("Background image of the tab that changes on selection")]
        public Image tabBackground;
        [Tooltip("Text component of the tab (TextMeshProUGUI or Text)")]
        public TextMeshProUGUI tabText;
        [Tooltip("Shine effect container for this tab (enabled when selected)")]
        public GameObject shineContainer;
    }

    [Header("Tab Settings")]
    [SerializeField] List<TabPanelPair> tabPanels = new List<TabPanelPair>();
    
    [Header("Background Sprites")]
    [Tooltip("Sprite for selected tab background")]
    [SerializeField] Sprite selectedTabSprite;
    
    [Tooltip("Sprite for unselected tab background (white)")]
    [SerializeField] Sprite unselectedTabSprite;

    [Header("Background Colors (Optional - if not using sprites)")]
    [SerializeField] Color selectedTabColor = Color.yellow;
    [SerializeField] Color unselectedTabColor = Color.white;

    [Header("Text Colors")]
    [Tooltip("Text color for selected tab")]
    [SerializeField] Color selectedTextColor = Color.black;
    [Tooltip("Text color for unselected tab")]
    [SerializeField] Color unselectedTextColor = Color.white;

    [Header("Options")]
    [SerializeField] bool useSprites = true;
    [SerializeField] int defaultTabIndex = 0;
    
    [Header("Platform-Specific Tabs")]
    [Tooltip("Windows/PC controls panel - will auto-detect tab index")]
    [SerializeField] GameObject windowsControlsPanel;
    
    [Tooltip("Mobile/Android controls panel - will auto-detect tab index")]
    [SerializeField] GameObject mobileControlsPanel;
    
    [Tooltip("Auto-select tab based on current platform")]
    [SerializeField] bool autoDetectPlatform = true;
    
    [Header("Selected Tab Scale")]
    [Tooltip("Scale multiplier for selected tab (e.g., 1.1 for 10% larger)")]
    [SerializeField] float selectedTabScale = 1.1f;
    
    [Tooltip("Y-axis offset for selected tab (moves tab up)")]
    [SerializeField] float selectedTabYOffset = 10f;

    [Header("Controller Navigation - Game Settings")]
    [Tooltip("Quality dropdown component")]
    [SerializeField] TMPro.TMP_Dropdown qualityDropdown;
    
    [Tooltip("Checkmark toggle component")]
    [SerializeField] Toggle checkmarkToggle;
    
    [Tooltip("Change Name button")]
    [SerializeField] Button changeNameButton;
    
    [Tooltip("Input cooldown time between selections (in seconds)")]
    [SerializeField] float inputCooldown = 0.2f;

    private int currentTabIndex = -1;
    private int currentButtonIndex = 0;
    private float lastInputTime = 0f;
    private float lastButtonClickTime = 0f;
    private Dictionary<Button, Vector3> originalTabPositions = new Dictionary<Button, Vector3>();

    void Start()
    {
        // Setup button listeners
        for (int i = 0; i < tabPanels.Count; i++)
        {
            int index = i; // Capture index for closure
            if (tabPanels[i].tabButton != null)
            {
                // Store original position
                originalTabPositions[tabPanels[i].tabButton] = tabPanels[i].tabButton.transform.localPosition;
                
                // Remove all existing listeners first
                tabPanels[i].tabButton.onClick.RemoveAllListeners();
                tabPanels[i].tabButton.onClick.AddListener(() => SelectTab(index));
                #if UNITY_EDITOR
                Debug.Log($"Button listener added for tab {index}: {tabPanels[i].tabButton.name}");
                #endif
            }
            else
            {
                #if UNITY_EDITOR
                Debug.LogWarning($"Tab button at index {i} is null!");
                #endif
            }
        }

        // Auto-detect platform and select appropriate tab
        int tabToSelect = defaultTabIndex;
        
        #if UNITY_EDITOR
        Debug.Log($"[SettingsUIManager] Current Platform: {Application.platform}, Auto-Detect: {autoDetectPlatform}");
        #endif
        
        if (autoDetectPlatform)
        {
            // Check if running on mobile (Android or iOS)
            bool isMobile = Application.platform == RuntimePlatform.Android || 
                           Application.platform == RuntimePlatform.IPhonePlayer;
            
            // Also check if we're in editor but target is mobile
            #if UNITY_EDITOR
            isMobile = isMobile || UnityEditor.EditorUserBuildSettings.activeBuildTarget == UnityEditor.BuildTarget.Android ||
                                  UnityEditor.EditorUserBuildSettings.activeBuildTarget == UnityEditor.BuildTarget.iOS;
            Debug.Log($"[SettingsUIManager] Editor Build Target: {UnityEditor.EditorUserBuildSettings.activeBuildTarget}");
            #endif
            
            if (isMobile)
            {
                // Mobile platform detected - find mobile controls panel tab index
                tabToSelect = GetTabIndexForPanel(mobileControlsPanel);
                if (tabToSelect == -1)
                {
                    #if UNITY_EDITOR
                    Debug.LogWarning("[SettingsUIManager] Mobile controls panel not assigned or not found in tab list!");
                    #endif
                    
                    // Try to hide Windows controls panel if it exists
                    int windowsTabIndex = GetTabIndexForPanel(windowsControlsPanel);
                    if (windowsTabIndex != -1 && windowsControlsPanel != null)
                    {
                        windowsControlsPanel.SetActive(false);
                        #if UNITY_EDITOR
                        Debug.Log("[SettingsUIManager] Hidden Windows controls panel");
                        #endif
                    }
                    
                    tabToSelect = defaultTabIndex;
                }
                else
                {
                    #if UNITY_EDITOR
                    Debug.Log($"[SettingsUIManager] ✓ MOBILE platform detected - selecting mobile controls tab {tabToSelect}");
                    #endif
                    
                    // Force hide Windows controls panel
                    if (windowsControlsPanel != null)
                    {
                        windowsControlsPanel.SetActive(false);
                    }
                }
            }
            else
            {
                // PC/Windows platform detected - find windows controls panel tab index
                tabToSelect = GetTabIndexForPanel(windowsControlsPanel);
                if (tabToSelect == -1)
                {
                    #if UNITY_EDITOR
                    Debug.LogWarning("[SettingsUIManager] Windows controls panel not assigned or not found in tab list!");
                    #endif
                    
                    // Try to hide Mobile controls panel if it exists
                    int mobileTabIndex = GetTabIndexForPanel(mobileControlsPanel);
                    if (mobileTabIndex != -1 && mobileControlsPanel != null)
                    {
                        mobileControlsPanel.SetActive(false);
                        #if UNITY_EDITOR
                        Debug.Log("[SettingsUIManager] Hidden Mobile controls panel");
                        #endif
                    }
                    
                    tabToSelect = defaultTabIndex;
                }
                else
                {
                    #if UNITY_EDITOR
                    Debug.Log($"[SettingsUIManager] ✓ WINDOWS/PC platform detected - selecting windows controls tab {tabToSelect}");
                    #endif
                    
                    // Force hide Mobile controls panel
                    if (mobileControlsPanel != null)
                    {
                        mobileControlsPanel.SetActive(false);
                    }
                }
            }
        }

        // Select the appropriate tab
        SelectTab(tabToSelect);
        
        // Initialize button selection for Game Settings
        currentButtonIndex = 0;
        HighlightSelectedElement();
        
        // Add initial delay to prevent immediate A button presses
        lastButtonClickTime = Time.time + 0.3f;
    }

    void Update()
    {
        // Handle tab switching with LB/RB buttons
        if (Time.time > lastInputTime + inputCooldown)
        {
            if (CrossPlatformInput.GetLeftShoulder())
            {
                lastInputTime = Time.time;
                SelectPreviousTab();
                #if UNITY_EDITOR
                Debug.Log("[SettingsUIManager] LB pressed - previous tab");
                #endif
            }
            else if (CrossPlatformInput.GetRightShoulder())
            {
                lastInputTime = Time.time;
                SelectNextTab();
                #if UNITY_EDITOR
                Debug.Log("[SettingsUIManager] RB pressed - next tab");
                #endif
            }
        }

        // Handle element navigation in Game Settings with vertical joystick
        if (Time.time > lastInputTime + inputCooldown)
        {
            float verticalInput = Input.GetAxis("Vertical");

            if (Mathf.Abs(verticalInput) > 0.5f)
            {
                lastInputTime = Time.time;

                if (verticalInput > 0)
                {
                    // Move up (previous element)
                    currentButtonIndex--;
                    if (currentButtonIndex < 0)
                    {
                        currentButtonIndex = 2; // Wrap to last element (Change Name button)
                    }
                }
                else if (verticalInput < 0)
                {
                    // Move down (next element)
                    currentButtonIndex++;
                    if (currentButtonIndex > 2)
                    {
                        currentButtonIndex = 0; // Wrap to first element (Quality dropdown)
                    }
                }

                // Highlight the selected element
                HighlightSelectedElement();
                #if UNITY_EDITOR
                Debug.Log($"[SettingsUIManager] Selected element {currentButtonIndex}");
                #endif
            }
        }

        // Handle A button to interact with selected element
        if (CrossPlatformInput.GetButtonSouth() && Time.time > lastButtonClickTime + inputCooldown)
        {
            lastButtonClickTime = Time.time;
            InteractWithSelectedElement();
        }
    }

    /// <summary>
    /// Highlight the currently selected element with scale effect
    /// </summary>
    private void HighlightSelectedElement()
    {
        // Reset all elements to normal scale
        if (qualityDropdown != null)
        {
            qualityDropdown.transform.localScale = (currentButtonIndex == 0) ? Vector3.one * 1.1f : Vector3.one;
        }
        
        if (checkmarkToggle != null)
        {
            checkmarkToggle.transform.localScale = (currentButtonIndex == 1) ? Vector3.one * 1.1f : Vector3.one;
        }
        
        if (changeNameButton != null)
        {
            changeNameButton.transform.localScale = (currentButtonIndex == 2) ? Vector3.one * 1.1f : Vector3.one;
        }
    }

    /// <summary>
    /// Interact with the currently selected element (dropdown, toggle, or button)
    /// </summary>
    private void InteractWithSelectedElement()
    {
        switch (currentButtonIndex)
        {
            case 0: // Quality Dropdown
                if (qualityDropdown != null && qualityDropdown.interactable)
                {
                    qualityDropdown.Show();
                    #if UNITY_EDITOR
                    Debug.Log("[SettingsUIManager] A button - opened quality dropdown");
                    #endif
                }
                break;
                
            case 1: // Checkmark Toggle
                if (checkmarkToggle != null && checkmarkToggle.interactable)
                {
                    checkmarkToggle.isOn = !checkmarkToggle.isOn;
                    #if UNITY_EDITOR
                    Debug.Log($"[SettingsUIManager] A button - toggled checkmark to {checkmarkToggle.isOn}");
                    #endif
                }
                break;
                
            case 2: // Change Name Button
                if (changeNameButton != null && changeNameButton.interactable)
                {
                    changeNameButton.onClick.Invoke();
                    #if UNITY_EDITOR
                    Debug.Log("[SettingsUIManager] A button - clicked change name button");
                    #endif
                }
                break;
        }
    }

    /// <summary>
    /// Selects a tab by index and shows its corresponding panel
    /// </summary>
    /// <param name="tabIndex">Index of the tab to select</param>
    public void SelectTab(int tabIndex)
    {
        if (tabIndex < 0 || tabIndex >= tabPanels.Count)
        {
            #if UNITY_EDITOR
            Debug.LogWarning($"Tab index {tabIndex} is out of range!");
            #endif
            return;
        }

        currentTabIndex = tabIndex;
        
        #if UNITY_EDITOR
        Debug.Log($"[SettingsUIManager] Selecting tab index: {tabIndex}");
        #endif
        
        // Platform-specific: Hide the wrong control panel based on platform
        bool isMobile = Application.platform == RuntimePlatform.Android || 
                       Application.platform == RuntimePlatform.IPhonePlayer;
        
        #if UNITY_EDITOR
        isMobile = isMobile || UnityEditor.EditorUserBuildSettings.activeBuildTarget == UnityEditor.BuildTarget.Android ||
                              UnityEditor.EditorUserBuildSettings.activeBuildTarget == UnityEditor.BuildTarget.iOS;
        #endif

        // Update all tabs and panels
        for (int i = 0; i < tabPanels.Count; i++)
        {
            bool isSelected = i == tabIndex;
            
            // Platform check: Don't show wrong platform's controls
            GameObject currentPanel = tabPanels[i].panel;
            bool isPlatformMismatch = false;
            
            if (currentPanel == windowsControlsPanel && isMobile)
            {
                isPlatformMismatch = true;
                currentPanel.SetActive(false);
                #if UNITY_EDITOR
                Debug.Log($"[SettingsUIManager] Hiding Windows controls (mobile platform)");
                #endif
            }
            else if (currentPanel == mobileControlsPanel && !isMobile)
            {
                isPlatformMismatch = true;
                currentPanel.SetActive(false);
                #if UNITY_EDITOR
                Debug.Log($"[SettingsUIManager] Hiding Mobile controls (PC platform)");
                #endif
            }
            else
            {
                // Show/hide panels normally
                if (currentPanel != null)
                {
                    currentPanel.SetActive(isSelected);
                }
            }

            // Update tab backgrounds
            if (tabPanels[i].tabBackground != null)
            {
                if (useSprites)
                {
                    // Use sprite mode
                    tabPanels[i].tabBackground.sprite = isSelected ? selectedTabSprite : unselectedTabSprite;
                }
                else
                {
                    // Use color mode
                    tabPanels[i].tabBackground.color = isSelected ? selectedTabColor : unselectedTabColor;
                }
            }

            // Update tab text colors
            if (tabPanels[i].tabText != null)
            {
                tabPanels[i].tabText.color = isSelected ? selectedTextColor : unselectedTextColor;
            }

            // Update shine container visibility
            if (tabPanels[i].shineContainer != null)
            {
                tabPanels[i].shineContainer.SetActive(isSelected);
            }

            // Update tab scale and hierarchy order
            if (tabPanels[i].tabButton != null)
            {
                // Hide tab button if it's for the wrong platform
                if (isPlatformMismatch)
                {
                    tabPanels[i].tabButton.gameObject.SetActive(false);
                    #if UNITY_EDITOR
                    Debug.Log($"[SettingsUIManager] Hiding tab button {i} (platform mismatch)");
                    #endif
                }
                else
                {
                    tabPanels[i].tabButton.gameObject.SetActive(true);
                    
                    // Scale selected tab up, others to normal size
                    tabPanels[i].tabButton.transform.localScale = isSelected ? 
                        Vector3.one * selectedTabScale : Vector3.one;
                    
                    // Adjust Y position - move selected tab up
                    if (originalTabPositions.ContainsKey(tabPanels[i].tabButton))
                    {
                        Vector3 originalPos = originalTabPositions[tabPanels[i].tabButton];
                        Vector3 newPos = originalPos;
                        
                        if (isSelected)
                        {
                            newPos.y += selectedTabYOffset;
                        }
                        
                        tabPanels[i].tabButton.transform.localPosition = newPos;
                    }
                    
                    // Move selected tab to last sibling (renders on top)
                    if (isSelected)
                    {
                        tabPanels[i].tabButton.transform.SetAsLastSibling();
                    }
                    
                    // Optionally disable the selected button (like in SelectCarMenuUI pattern)
                    tabPanels[i].tabButton.interactable = !isSelected;
                }
            }
        }

        #if UNITY_EDITOR
        Debug.Log($"Tab {tabIndex} selected: {tabPanels[tabIndex].tabButton.name}");
        #endif
    }

    /// <summary>
    /// Public method to select tab by button reference
    /// Can be used directly from Inspector or other scripts
    /// </summary>
    /// <param name="tabButton">The button that was clicked</param>
    public void SelectTabByButton(Button tabButton)
    {
        for (int i = 0; i < tabPanels.Count; i++)
        {
            if (tabPanels[i].tabButton == tabButton)
            {
                SelectTab(i);
                return;
            }
        }
        
        #if UNITY_EDITOR
        Debug.LogWarning("Tab button not found in tab panels list!");
        #endif
    }

    /// <summary>
    /// Get the currently selected tab index
    /// </summary>
    public int GetCurrentTabIndex()
    {
        return currentTabIndex;
    }

    /// <summary>
    /// Select next tab (cycles to first when at end)
    /// </summary>
    public void SelectNextTab()
    {
        int nextIndex = (currentTabIndex + 1) % tabPanels.Count;
        SelectTab(nextIndex);
    }

    /// <summary>
    /// Select previous tab (cycles to last when at start)
    /// </summary>
    public void SelectPreviousTab()
    {
        int prevIndex = currentTabIndex - 1;
        if (prevIndex < 0) prevIndex = tabPanels.Count - 1;
        SelectTab(prevIndex);
    }
    
    /// <summary>
    /// Get tab index for a specific panel GameObject
    /// </summary>
    /// <param name="panel">The panel GameObject to find</param>
    /// <returns>Tab index, or -1 if not found</returns>
    private int GetTabIndexForPanel(GameObject panel)
    {
        if (panel == null) return -1;
        
        for (int i = 0; i < tabPanels.Count; i++)
        {
            if (tabPanels[i].panel == panel)
            {
                return i;
            }
        }
        
        return -1;
    }
    
    /// <summary>
    /// Detect current platform and select appropriate controls tab
    /// </summary>
    public void DetectAndSelectPlatformTab()
    {
        int tabToSelect = defaultTabIndex;
        
        if (Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer)
        {
            tabToSelect = GetTabIndexForPanel(mobileControlsPanel);
            if (tabToSelect != -1)
            {
                SelectTab(tabToSelect);
                #if UNITY_EDITOR
                Debug.Log($"[SettingsUIManager] Mobile controls selected (tab {tabToSelect})");
                #endif
            }
            else
            {
                #if UNITY_EDITOR
                Debug.LogWarning("[SettingsUIManager] Mobile controls panel not assigned!");
                #endif
            }
        }
        else
        {
            tabToSelect = GetTabIndexForPanel(windowsControlsPanel);
            if (tabToSelect != -1)
            {
                SelectTab(tabToSelect);
                #if UNITY_EDITOR
                Debug.Log($"[SettingsUIManager] Windows/PC controls selected (tab {tabToSelect})");
                #endif
            }
            else
            {
                #if UNITY_EDITOR
                Debug.LogWarning("[SettingsUIManager] Windows controls panel not assigned!");
                #endif
            }
        }
    }
    
    /// <summary>
    /// Manually select Windows/PC controls tab
    /// </summary>
    public void SelectWindowsControlsTab()
    {
        int tabIndex = GetTabIndexForPanel(windowsControlsPanel);
        if (tabIndex != -1)
        {
            SelectTab(tabIndex);
        }
        else
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[SettingsUIManager] Windows controls panel not assigned!");
            #endif
        }
    }
    
    /// <summary>
    /// Manually select Mobile controls tab
    /// </summary>
    public void SelectMobileControlsTab()
    {
        int tabIndex = GetTabIndexForPanel(mobileControlsPanel);
        if (tabIndex != -1)
        {
            SelectTab(tabIndex);
        }
        else
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[SettingsUIManager] Mobile controls panel not assigned!");
            #endif
        }
    }
}
