using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Manages footer tabs and their associated panels
/// Handles tab selection, panel visibility, and hover effects
/// </summary>
[DefaultExecutionOrder(-10)] // Must run before WindowsController so LB/RB tab+back is handled atomically
public class FooterTabManager : MonoBehaviour
{
    [System.Serializable]
    public class QuickSwitchEntry
    {
        [Tooltip("Button to assign")]
        public Button button;
        [Tooltip("Tab index to switch to on click")]
        public int targetTabIndex;
        [Tooltip("(Optional) Panel to hide on click")]
        public GameObject panelToHide;
    }

    [System.Serializable]
    public class TabData
    {
        [Tooltip("The tab button (should have FooterTab component)")]
        public FooterTab tab;
        
        [Tooltip("The panel to show when this tab is selected")]
        public GameObject panel;
        
        [Tooltip("Tab name for debugging")]
        public string tabName;
        
        [Tooltip("If true, this panel won't be hidden when switching tabs (always visible)")]
        public bool keepPanelAlwaysActive = false;
        
        [Header("Lock Settings")]
        [Tooltip("If true, this tab will be locked and cannot be selected")]
        public bool isLocked = false;
        
        [Tooltip("If > 0, tab auto-unlocks when this many races are played (any position). 0 = use static isLocked only.")]
        public int unlockAfterTracksCompleted = 0;

        [Tooltip("The GameObject to show/hide as lock icon. Assign the lock icon's root GameObject here.")]
        public GameObject lockIconObject;

        [Tooltip("Tab logo/icon Image. Alpha will be reduced when locked and restored to 1 when unlocked.")]
        public UnityEngine.UI.Image tabLogoImage;

        [Tooltip("Alpha of the logo when this tab is locked (0 = invisible, 1 = full).")]
        [Range(0f, 1f)]
        public float lockedAlpha = 0.4f;

        [Header("Notification Panels")]
        [Tooltip("Panel shown for 2 seconds when a player taps this locked tab.")]
        public GameObject lockWarningPanel;

        [Tooltip("Panel shown once on the Career tab the first time the player visits after this tab unlocks.")]
        public GameObject unlockedAnnouncementPanel;

        [Header("Notification Icon")]
        [Tooltip("Icon/image to show when there are claimable rewards on this tab.")]
        public GameObject notificationIcon;
    }

    [Header("Tab Configuration")]
    [SerializeField] private List<TabData> tabs = new List<TabData>();
    
    [Header("Default Tab")]
    [Tooltip("Index of the tab to be selected at start (0-based)")]
    [SerializeField] private int defaultTabIndex = 4; // Career tab (5th tab)

    [Header("Quick Switch Buttons")]
    [Tooltip("Button that switches to a specific tab. Assign button + target index per entry.")]
    [SerializeField] private List<QuickSwitchEntry> quickSwitchButtons = new List<QuickSwitchEntry>();

    [Header("Footer Visibility")]
    [Tooltip("Windows where the footer should be hidden (e.g., SelectTrack, SelectCar)")]
    [SerializeField] private List<string> hideFooterForWindowTypes = new List<string> { "SelectTrackUI", "SelectCarMenuUI" };

    [Header("Daily Events Notification")]
    [Tooltip("Tab index for Daily Events notification icon. -1 = auto-detect by tab name.")]
    [SerializeField] private int dailyEventsNotificationTabIndex = -1;
    [SerializeField] private bool autoRefreshDailyEventsNotification = true;

    // Fires whenever any footer tab is selected — passes the selected tab index
    public static event System.Action<int> OnTabSelected;

    private FooterTab currentSelectedTab;
    private GameObject footerRoot;
    private Coroutine _lockWarningCoroutine;
    private GameObject _activeLockWarningPanel; // currently visible warning panel
    private readonly HashSet<int> _pendingUnlockAnnouncements = new HashSet<int>();
    private readonly List<System.Collections.IEnumerator> _activeUnlockCoroutines = new List<System.Collections.IEnumerator>();
    private readonly List<GameObject> _activeUnlockPanels = new List<GameObject>();
    private const string UNLOCK_NOTIF_KEY = "TabUnlockShown_";

    // Controller footer-tab navigation (active even when a sub-window is open)
    private float _tabNavCooldown = 0f;
    private const float TAB_NAV_DELAY = 0.25f;

    private void Awake()
    {
        // Get reference to the footer GameObject (this component's GameObject)
        footerRoot = gameObject;

        // Wire up quick switch buttons
        foreach (var entry in quickSwitchButtons)
        {
            if (entry.button == null) continue;
            var captured = entry;
            entry.button.onClick.AddListener(() =>
            {
                SelectTab(captured.targetTabIndex);
                if (captured.panelToHide != null)
                    captured.panelToHide.SetActive(false);
            });
        }

        // Subscribe to window events
        WindowsController.OnWindowOpened += OnWindowOpened;
        WindowsController.OnWindowClosed += OnWindowClosed;
        DailyMissionManager.OnMissionsUpdated += RefreshDailyEventsNotificationIcon;
        WeeklyRewardManager.OnWeeklyUpdated += RefreshDailyEventsNotificationIcon;

        // Initialize all tabs
        for (int i = 0; i < tabs.Count; i++)
        {
            if (tabs[i].tab != null)
            {
                // Set the tab manager reference and lock state
                tabs[i].tab.Initialize(this, i);
                tabs[i].tab.SetLocked(tabs[i].isLocked);
                
                // Show/hide lock icon GameObject
                if (tabs[i].lockIconObject != null)
                    tabs[i].lockIconObject.SetActive(tabs[i].isLocked);

                // Set logo alpha based on lock state
                if (tabs[i].tabLogoImage != null)
                {
                    var c = tabs[i].tabLogoImage.color;
                    c.a = tabs[i].isLocked ? tabs[i].lockedAlpha : 1f;
                    tabs[i].tabLogoImage.color = c;
                }
                
                // Hide all panels initially (except those marked as always active)
                if (tabs[i].panel != null)
                {
                    if (tabs[i].keepPanelAlwaysActive)
                    {
                        tabs[i].panel.SetActive(true); // Keep always-active panels visible
                    }
                    else
                    {
                        tabs[i].panel.SetActive(false);
                    }
                }
            }
        }

        // Refresh lock states based on track completion progress
        RefreshTabLockStates();

        // Select the default tab after initialization
        if (defaultTabIndex >= 0 && defaultTabIndex < tabs.Count)
        {
            SelectTab(defaultTabIndex);
        }
        else
        {
            Debug.LogWarning($"Invalid default tab index: {defaultTabIndex}. Total tabs: {tabs.Count}");
        }

        RefreshDailyEventsNotificationIcon();
        StartCoroutine(DeferredRefreshDailyEventsNotificationIcon());
    }

    private IEnumerator DeferredRefreshDailyEventsNotificationIcon()
    {
        yield return null;
        RefreshDailyEventsNotificationIcon();
        yield return new WaitForSeconds(0.25f);
        RefreshDailyEventsNotificationIcon();
    }

    /// <summary>
    /// Registers a panel for a tab at runtime (called by SpecialEventUI auto-registration).
    /// The panel will be immediately hidden unless it is the currently selected tab.
    /// </summary>
    public void RegisterTabPanel(int tabIndex, GameObject panel)
    {
        if (tabIndex < 0 || tabIndex >= tabs.Count) return;
        tabs[tabIndex].panel = panel;

        // Hide it unless it is the currently selected tab
        bool isCurrentTab = (currentSelectedTab != null && tabs[tabIndex].tab == currentSelectedTab);
        if (!tabs[tabIndex].keepPanelAlwaysActive)
            panel.SetActive(isCurrentTab);

        Debug.Log($"[FooterTabManager] Panel registered for tab '{tabs[tabIndex].tabName}' at index {tabIndex}");
    }

    /// <summary>
    /// Checks track completion progress and unlocks tabs dynamically.
    /// Call this after any race completion or on Awake.
    /// </summary>
    public void RefreshTabLockStates()
    {
        int tracksPlayed   = PlayerProfile.GetTracksPlayedCount();
        int tracksWon      = PlayerProfile.GetCompletedTracksCount();
        Debug.Log($"[FooterTabManager] RefreshTabLockStates — Races played: {tracksPlayed}, Tracks won (1st): {tracksWon}");

        for (int i = 0; i < tabs.Count; i++)
        {
            TabData tabData = tabs[i];

            if (tabData.unlockAfterTracksCompleted <= 0)
                continue;

            bool shouldUnlock = tracksPlayed >= tabData.unlockAfterTracksCompleted;
            bool wasLocked = tabData.isLocked;

            if (shouldUnlock)
            {
                tabData.isLocked = false;

                if (tabData.tab != null)
                    tabData.tab.SetLocked(false);

                if (tabData.lockIconObject != null)
                    tabData.lockIconObject.SetActive(false);

                if (tabData.tabLogoImage != null)
                {
                    var c = tabData.tabLogoImage.color;
                    c.a = 1f;
                    tabData.tabLogoImage.color = c;
                }

                if (tracksPlayed == tabData.unlockAfterTracksCompleted)
                    Debug.Log($"[FooterTabManager] Tab '{tabData.tabName}' just unlocked! Races played: {tracksPlayed}");

                // Queue first-time unlock announcement
                if (wasLocked && PlayerPrefs.GetInt(UNLOCK_NOTIF_KEY + i, 0) == 0)
                    _pendingUnlockAnnouncements.Add(i);
            }
            else
            {
                tabData.isLocked = true;

                if (tabData.tab != null)
                    tabData.tab.SetLocked(true);

                if (tabData.lockIconObject != null)
                    tabData.lockIconObject.SetActive(true);

                if (tabData.tabLogoImage != null)
                {
                    var c = tabData.tabLogoImage.color;
                    c.a = tabData.lockedAlpha;
                    tabData.tabLogoImage.color = c;
                }
            }
        }

        RefreshDailyEventsNotificationIcon();
    }

    public void RefreshDailyEventsNotificationIcon()
    {
        if (!autoRefreshDailyEventsNotification) return;

        int tabIndex = GetDailyEventsNotificationTabIndex();
        if (tabIndex < 0 || tabIndex >= tabs.Count) return;

        bool shouldShow = !tabs[tabIndex].isLocked && HasClaimableDailyEventReward();
        SetTabNotificationActive(tabIndex, shouldShow);
    }

    int GetDailyEventsNotificationTabIndex()
    {
        if (dailyEventsNotificationTabIndex >= 0 && dailyEventsNotificationTabIndex < tabs.Count)
            return dailyEventsNotificationTabIndex;

        int eventTabIndex = -1;
        for (int i = 0; i < tabs.Count; i++)
        {
            string tabName = tabs[i].tabName;
            if (string.IsNullOrEmpty(tabName)) continue;

            string lower = tabName.ToLowerInvariant();
            if (lower.Contains("daily"))
                return i;

            if (eventTabIndex < 0 && lower.Contains("event"))
                eventTabIndex = i;
        }

        return eventTabIndex;
    }

    bool HasClaimableDailyEventReward()
    {
        if (DailyMissionManager.Instance != null)
        {
            for (int i = 0; i < 3; i++)
            {
                if (DailyMissionManager.Instance.IsMissionComplete(i) &&
                    !DailyMissionManager.Instance.IsMissionClaimed(i))
                {
                    return true;
                }
            }
        }

        if (WeeklyRewardManager.Instance != null &&
            WeeklyRewardManager.Instance.IsWeeklyComplete() &&
            !WeeklyRewardManager.Instance.IsWeeklyClaimed())
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Selects a tab by index
    /// </summary>
    public void SelectTab(int index, bool closeOpenWindows = true)
    {
        if (index < 0 || index >= tabs.Count)
        {
            Debug.LogWarning($"Invalid tab index: {index}");
            return;
        }

        OnTabSelected?.Invoke (index);

        // Check if tab is locked
        if (tabs[index].isLocked)
        {
            Debug.Log($"Tab '{tabs[index].tabName}' is locked and cannot be selected.");
            return;
        }

        // Clear every footer tab first. Some delayed window/controller paths can leave
        // a non-current tab visually hovered/selected, so do not trust only currentSelectedTab.
        for (int i = 0; i < tabs.Count; i++)
        {
            if (tabs[i].tab != null)
            {
                tabs[i].tab.Deselect(true);
            }
        }

        // Update selected tab reference BEFORE closing windows so OnWindowClosed
        // handlers see the NEW selected tab, not the old one
        currentSelectedTab = tabs[index].tab;

        // Close any open WindowsController windows (like multiplayer lobby) when switching tabs.
        // Do not let WindowsController auto-select the back-to-main Career tab here;
        // this SelectTab call is already choosing the destination tab.
        if (closeOpenWindows && WindowsController.Instance != null && WindowsController.Instance.HasWindowsHistory)
        {
            WindowsController.Instance.OnBack(false, false);
        }

        // Hide all panels (except those marked as always active)
        foreach (var tabData in tabs)
        {
            if (tabData.panel != null && !tabData.keepPanelAlwaysActive)
            {
                tabData.panel.SetActive(false);
            }
        }

        // Select new tab
        TabData selectedTabData = tabs[index];
        if (selectedTabData.tab != null)
        {
            selectedTabData.tab.Select();
            currentSelectedTab = selectedTabData.tab;

            var selectedButton = selectedTabData.tab.GetComponent<Button>();
            if (EventSystem.current != null && selectedButton != null)
            {
                EventSystem.current.SetSelectedGameObject(selectedButton.gameObject);
            }
        }

        // Show selected panel
        if (selectedTabData.panel != null)
        {
            selectedTabData.panel.SetActive(true);
        }

        // When arriving on the career/default tab, show any pending unlock announcements
        if (index == defaultTabIndex && _pendingUnlockAnnouncements.Count > 0)
            ShowPendingUnlockAnnouncements();

        Debug.Log($"Tab selected: {selectedTabData.tabName}");
    }

    /// <summary>
    /// Shows the lock warning panel for the given tab for 2 seconds.
    /// Called by FooterTab when a locked tab is tapped.
    /// </summary>
    public void ShowLockWarning(int tabIndex)
    {
        if (tabIndex < 0 || tabIndex >= tabs.Count) return;
        var panel = tabs[tabIndex].lockWarningPanel;
        if (panel == null) return;

        // Hide the previously shown warning panel before showing the new one
        if (_lockWarningCoroutine != null) StopCoroutine(_lockWarningCoroutine);
        if (_activeLockWarningPanel != null)
            _activeLockWarningPanel.SetActive(false);

        _activeLockWarningPanel = panel;
        _lockWarningCoroutine = StartCoroutine(ShowThenHide(panel, 2f));
    }

    public void DismissLockWarning()
    {
        if (_lockWarningCoroutine != null) { StopCoroutine(_lockWarningCoroutine); _lockWarningCoroutine = null; }
        if (_activeLockWarningPanel != null) { _activeLockWarningPanel.SetActive(false); _activeLockWarningPanel = null; }
    }

    /// <summary>
    /// Sets the notification icon active/inactive for a specific tab.
    /// Called when rewards become available or are claimed.
    /// </summary>
    public void SetTabNotificationActive(int tabIndex, bool active)
    {
        if (tabIndex < 0 || tabIndex >= tabs.Count) return;
        var notifIcon = tabs[tabIndex].notificationIcon;
        if (notifIcon != null)
            notifIcon.SetActive(active);
    }

    /// <summary>
    /// Dismisses all active unlock announcement panels immediately.
    /// Called when windows open to prevent overlapping UI.
    /// </summary>
    public void DismissUnlockAnnouncements()
    {
        // Stop all active unlock coroutines
        foreach (var coroutine in _activeUnlockCoroutines)
        {
            if (coroutine != null)
                StopCoroutine(coroutine);
        }
        _activeUnlockCoroutines.Clear();

        // Hide all active unlock panels
        foreach (var panel in _activeUnlockPanels)
        {
            if (panel != null)
                panel.SetActive(false);
        }
        _activeUnlockPanels.Clear();
    }

    private void ShowPendingUnlockAnnouncements()
    {
        foreach (int i in _pendingUnlockAnnouncements)
        {
            if (i >= 0 && i < tabs.Count && tabs[i].unlockedAnnouncementPanel != null)
            {
                var panel = tabs[i].unlockedAnnouncementPanel;
                var coroutine = ShowThenHideUnlock(panel, 3f);
                StartCoroutine(coroutine);
                _activeUnlockCoroutines.Add(coroutine);
                _activeUnlockPanels.Add(panel);
            }
            PlayerPrefs.SetInt(UNLOCK_NOTIF_KEY + i, 1);
        }
        PlayerPrefs.Save();
        _pendingUnlockAnnouncements.Clear();
    }

    private System.Collections.IEnumerator ShowThenHide(GameObject panel, float duration)
    {
        panel.SetActive(true);
        yield return new WaitForSeconds(duration);
        if (panel != null) panel.SetActive(false);
    }

    private System.Collections.IEnumerator ShowThenHideUnlock(GameObject panel, float duration)
    {
        panel.SetActive(true);
        yield return new WaitForSeconds(duration);
        if (panel != null) panel.SetActive(false);
        
        // Clean up from tracking lists
        _activeUnlockPanels.Remove(panel);
    }

    /// <summary>
    /// Gets the currently selected tab
    /// </summary>
    public FooterTab GetCurrentTab()
    {
        return currentSelectedTab;
    }

    /// <summary>
    /// Called when a window is opened
    /// </summary>
    private void OnWindowOpened(Window window)
    {
        if (window == null) return;

        string windowType = window.GetType().Name;
        
        // Dismiss any active unlock announcement panels when a window opens
        DismissUnlockAnnouncements();
        
        // Check if this window type should hide the footer
        if (hideFooterForWindowTypes.Contains(windowType))
        {
            footerRoot.SetActive(false);
            
            // Also hide all tab panels (except those marked as always active)
            foreach (var tabData in tabs)
            {
                if (tabData.panel != null && !tabData.keepPanelAlwaysActive)
                {
                    tabData.panel.SetActive(false);
                }
            }
            
            Debug.Log($"Footer and tab panels hidden for window: {windowType}");
        }

        // Disable GarageCarSpawner when SelectCar window opens
        if (windowType == "SelectCarMenuUI")
        {
            var garageSpawner = FindObjectOfType<GarageCarSpawner>();
            if (garageSpawner != null)
            {
                garageSpawner.enabled = false;
                
                // Hide the spawned garage car
                var spawnedCar = garageSpawner.GetSpawnedCar();
                if (spawnedCar != null)
                {
                    spawnedCar.SetActive(false);
                    Debug.Log("Garage car hidden for SelectCar window");
                }
            }
        }
    }

    /// <summary>
    /// Called when a window is closed
    /// </summary>
    private void OnWindowClosed(Window window)
    {
        if (window == null) return;

        string closedWindowType = window.GetType().Name;
        
        // Check what window we're going back to
        Window currentWindow = WindowsController.Instance != null ? WindowsController.Instance.CurrentWindow : null;
        string currentWindowType = currentWindow != null ? currentWindow.GetType().Name : "";
        
        Debug.Log($"[FooterTabManager] Window closed: {closedWindowType}, returning to: {currentWindowType}");
        
        // Only show footer if the window we're returning to doesn't hide footer
        if (hideFooterForWindowTypes.Contains(closedWindowType))
        {
            // Check if current window (the one we're going back to) should also hide footer
            if (!hideFooterForWindowTypes.Contains(currentWindowType) && !string.IsNullOrEmpty(currentWindowType))
            {
                // Refresh unlock states in case the player completed tracks
                RefreshTabLockStates();
                RefreshDailyEventsNotificationIcon();

                footerRoot.SetActive(true);
                
                // Restore the selected tab's panel
                if (currentSelectedTab != null)
                {
                    for (int i = 0; i < tabs.Count; i++)
                    {
                        if (tabs[i].tab == currentSelectedTab && tabs[i].panel != null)
                        {
                            tabs[i].panel.SetActive(true);
                            Debug.Log($"[FooterTabManager] Restored panel for tab: {tabs[i].tabName}");
                            break;
                        }
                    }
                }
                
                Debug.Log($"[FooterTabManager] Footer shown, returning to: {currentWindowType}");
                
                // Reset camera blur when returning to main menu
                if (CameraInMainMenu.Instance != null)
                {
                    CameraInMainMenu.Instance.SetCarSelectMenu(false);
                }
            }
            else
            {
                Debug.Log($"[FooterTabManager] Footer stays hidden for window: {currentWindowType}");
            }
        }

        // Re-enable GarageCarSpawner only when going back to main menu (not SelectTrack or multiplayer)
        if (closedWindowType == "SelectCarMenuUI")
        {
            // Only show garage car if we're going back to MainMenuUI (NOT SelectTrack, NOT multiplayer lobby)
            bool shouldShowGarageCar = currentWindowType == "MainMenuUI";
            
            if (shouldShowGarageCar)
            {
                var garageSpawner = FindObjectOfType<GarageCarSpawner>();
                if (garageSpawner != null)
                {
                    garageSpawner.enabled = true;
                    
                    // Show the spawned garage car again
                    var spawnedCar = garageSpawner.GetSpawnedCar();
                    if (spawnedCar != null)
                    {
                        spawnedCar.SetActive(true);
                        Debug.Log("[FooterTabManager] Garage car shown after SelectCar window closed - going to MainMenu");
                    }
                }
            }
            else
            {
                Debug.Log($"[FooterTabManager] Keeping garage car hidden, going to: {currentWindowType}");
            }
        }
    }

    /// <summary>
    /// Force-unlocks a specific tab index immediately. Use for testing in Editor.
    /// </summary>
    [ContextMenu("DEBUG: Force Unlock Special Events Tab")]
    private void DebugForceUnlockSpecialEvents()
    {
        // Find first tab that has unlockAfterTracksCompleted > 0
        for (int i = 0; i < tabs.Count; i++)
        {
            if (tabs[i].unlockAfterTracksCompleted > 0)
            {
                tabs[i].isLocked = false;
                if (tabs[i].tab != null) tabs[i].tab.SetLocked(false);
                if (tabs[i].lockIconObject != null) tabs[i].lockIconObject.SetActive(false);
                Debug.Log($"[FooterTabManager] DEBUG: Force unlocked tab '{tabs[i].tabName}'");
            }
        }
    }

    [ContextMenu("DEBUG: Print Races Played Count")]
    private void DebugPrintRacesPlayed()
    {
        Debug.Log($"[FooterTabManager] Races played: {PlayerProfile.GetTracksPlayedCount()}, Tracks won: {PlayerProfile.GetCompletedTracksCount()}");
    }

    /// <summary>
    /// Controller input for footer-tab switching.
    /// Handles LB/RB + joystick left/right + arrow keys.
    /// Runs ONLY when a sub-window is active (multiplayer lobby, etc.).
    /// When no sub-window is open, MenuControllerNavigation on the main-menu window handles it.
    /// Because DefaultExecutionOrder(-10) runs this before WindowsController,
    /// SelectTab() closes the sub-window via OnBack() FIRST — so WindowsController
    /// sees CurrentWindow == MainWindow and skips its own RB-back action.
    /// </summary>
    private void Update()
    {
        if (TutorialSequenceManager.IsTutorialActive)
        {
            return;
        }

        if (_tabNavCooldown > 0f)
        {
            _tabNavCooldown -= Time.deltaTime;
            return;
        }

        // Only run when a controller is connected on desktop AND a sub-window is open
        if (!CrossPlatformInput.ShouldUseControllerUI()) return;
        if (WindowsController.Instance == null || !WindowsController.Instance.HasWindowsHistory) return;

        // Settings manages its own LB/RB tab switching — don't interfere
        if (WindowsController.Instance.CurrentWindow != null &&
            WindowsController.Instance.CurrentWindow.GetComponent<SettingsUIManager>() != null)
            return;

        float horizontal = Input.GetAxis("Horizontal");
        bool leftPressed  = (horizontal < -0.5f) || CrossPlatformInput.GetLeftShoulder()  || Input.GetKeyDown(KeyCode.LeftArrow);
        bool rightPressed = (horizontal >  0.5f) || CrossPlatformInput.GetRightShoulder() || Input.GetKeyDown(KeyCode.RightArrow);

        if (leftPressed && !rightPressed)
        {
            int current = GetCurrentTabIndex();
            int next = GetNextUnlockedTabIndex(current, -1);
            if (next != current)
            {
                SelectTab(next);
                _tabNavCooldown = TAB_NAV_DELAY;
                Debug.Log($"[FooterTabManager] Controller tab LEFT: {tabs[current].tabName} → {tabs[next].tabName}");
            }
        }
        else if (rightPressed && !leftPressed)
        {
            int current = GetCurrentTabIndex();
            int next = GetNextUnlockedTabIndex(current, 1);
            if (next != current)
            {
                SelectTab(next);
                _tabNavCooldown = TAB_NAV_DELAY;
                Debug.Log($"[FooterTabManager] Controller tab RIGHT: {tabs[current].tabName} → {tabs[next].tabName}");
            }
        }
    }

    /// <summary>Returns the index of the currently selected tab, or 0 if not found.</summary>
    public int GetCurrentTabIndex()
    {
        for (int i = 0; i < tabs.Count; i++)
        {
            if (tabs[i].tab == currentSelectedTab)
                return i;
        }
        return 0;
    }

    /// <summary>
    /// Returns the next unlocked tab index in the given direction (+1 right, -1 left).
    /// Wraps around. Returns <paramref name="from"/> if no other unlocked tab exists.
    /// </summary>
    public int GetNextUnlockedTabIndex(int from, int direction)
    {
        int len = tabs.Count;
        for (int step = 1; step < len; step++)
        {
            int idx = ((from + direction * step) % len + len) % len;
            if (!tabs[idx].isLocked)
                return idx;
        }
        return from;
    }

    private void OnDestroy()
    {
        // Unsubscribe from events to prevent memory leaks
        WindowsController.OnWindowOpened -= OnWindowOpened;
        WindowsController.OnWindowClosed -= OnWindowClosed;
        DailyMissionManager.OnMissionsUpdated -= RefreshDailyEventsNotificationIcon;
        WeeklyRewardManager.OnWeeklyUpdated -= RefreshDailyEventsNotificationIcon;
    }
}
