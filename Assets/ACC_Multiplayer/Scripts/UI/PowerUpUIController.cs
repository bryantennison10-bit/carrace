using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using TMPro;
using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon;

/// <summary>
/// Controls the UI that displays and allows activation of power-ups behind the car
/// </summary>
public class PowerUpUIController : MonoBehaviour, IOnEventCallback
{
    public static PowerUpUIController Instance { get; private set; }

    [Header("System Reference")]
    [SerializeField] private PowerUpSystem powerUpSystem; // Assign the car's own PowerUpSystem (or leave empty for auto-detect)
    
    [Header("UI References")]
    [SerializeField] private GameObject powerUpSlotsParent;
    [SerializeField] private Button[] powerUpButtons; // Array of 3 buttons (for max 3 power-ups)
    [SerializeField] private Image[] powerUpIcons; // Icons to show which power-up
    
    [Header("UI Toggle")]
    [SerializeField] private Button toggleUIButton; // Button to hide/show power-up UI
    [SerializeField] private Image toggleButtonIcon; // Icon for toggle button (eye open/closed)
    [SerializeField] private Sprite eyeOpenSprite; // Sprite when UI is visible
    [SerializeField] private Sprite eyeClosedSprite; // Sprite when UI is hidden
    [SerializeField] private KeyCode toggleUIKey = KeyCode.H; // Keyboard shortcut to toggle UI
    [Tooltip("UI elements that should remain visible even when power-up UI is hidden")]
    [SerializeField] private GameObject[] alwaysVisibleElements; // Elements to exclude from hiding
    
    [Header("Tutorial Pointer")]
    [Tooltip("Tutorial pointer that shows when first power-up is collected (with animation)")]
    [SerializeField] private GameObject tutorialPointer;
    [Tooltip("Auto-hide pointer after this many seconds (0 = manual hide only)")]
    [SerializeField] private float tutorialPointerAutoHideDelay = 0f;
    [Tooltip("Enable up/down animation for pointer")]
    [SerializeField] private bool enablePointerAnimation = true;
    [Tooltip("Distance pointer moves up/down (in pixels or units)")]
    [SerializeField] private float pointerAnimationDistance = 20f;
    [Tooltip("Speed of up/down animation")]
    [SerializeField] private float pointerAnimationSpeed = 2f;
    [Tooltip("PlayerPrefs key to track if tutorial was shown")]
    [SerializeField] private string tutorialShownPrefKey = "PowerUpTutorialShown";
    
    [Header("Power-Up Sprites")]
    [SerializeField] private Sprite nitroSprite;
    [SerializeField] private Sprite shieldSprite;
    [SerializeField] private Sprite shockwaveSprite;
    [SerializeField] private Sprite repairSprite;
    [SerializeField] private Sprite shuntRedSprite;
    [SerializeField] private Sprite mineSprite;
    [SerializeField] private Sprite thunderShockSprite;
    [SerializeField] private Sprite tripleMissile3Sprite; // 3 missiles remaining
    [SerializeField] private Sprite tripleMissile2Sprite; // 2 missiles remaining
    [SerializeField] private Sprite tripleMissile1Sprite; // 1 missile remaining
    [SerializeField] private Sprite emptySlotSprite;

    [Header("Power-Up Hit Feed")]
    [Tooltip("Optional parent panel for the hit feed. If assigned, it will be shown/hidden with the feed.")]
    [SerializeField] private GameObject hitFeedPanel;
    [Tooltip("TMP text where the name of the player who fired the power-up will be shown.")]
    [SerializeField] private TextMeshProUGUI hitFeedFiredByTMPText;
    [Tooltip("TMP text where the name of the player hit by the power-up will be shown.")]
    [SerializeField] private TextMeshProUGUI hitFeedHitPlayerTMPText;
    [Tooltip("Fallback GameObject containing Text/TMP text for the player who fired the power-up.")]
    [SerializeField] private GameObject hitFeedFiredByObject;
    [Tooltip("Fallback GameObject containing Text/TMP text for the player hit by the power-up.")]
    [SerializeField] private GameObject hitFeedHitPlayerObject;
    [Tooltip("GameObject containing Image for the power-up icon.")]
    [SerializeField] private GameObject hitFeedPowerUpImageObject;
    [SerializeField] private float hitFeedShowSeconds = 2f;
    [SerializeField] private float hitFeedDelayBetweenHits = 0.5f;
    [SerializeField] private Color localPlayerHitFeedNameColor = new Color(1f, 0.85f, 0.2f, 1f);
    [SerializeField] private bool boldLocalPlayerHitFeedName = true;

    [Header("Open World")]
    [Tooltip("If false, the whole power-up UI canvas is hidden while driving in Open World / free-roam. Turn ON in future to show power-ups in open world.")]
    [SerializeField] private bool showInOpenWorld = false;

    [Header("Visual Settings")]
    [SerializeField] private Color activeColor = Color.white;
    [SerializeField] private Color inactiveColor = new Color(1, 1, 1, 0.3f);
    [SerializeField] private float buttonScaleOnPress = 0.9f;
    [SerializeField] private bool allowSelectAnySlot = false; // If true, can click any slot. If false, only first slot works
    [SerializeField] private bool enableButtonClicks = true; // Enable/disable button clicking functionality

    private Queue<PowerUpType> displayedPowerUps = new Queue<PowerUpType>();
    private Dictionary<int, int> tripleMissileRemainingCount = new Dictionary<int, int>(); // Track remaining missiles per slot
    private bool isUIVisible = true; // Track UI visibility state
    private bool tutorialPointerShown = false; // Track if tutorial pointer has been shown already
    private Vector3 pointerOriginalPosition; // Store original position for animation
    private Coroutine pointerAnimationCoroutine; // Track animation coroutine
    private readonly Queue<PowerUpHitFeedEntry> hitFeedQueue = new Queue<PowerUpHitFeedEntry>();
    private Coroutine hitFeedCoroutine;
    private TextMeshProUGUI hitFeedFiredByTMP;
    private TextMeshProUGUI hitFeedHitPlayerTMP;
    private Text hitFeedFiredByText;
    private Text hitFeedHitPlayerText;
    private Image hitFeedPowerUpImage;
    private readonly Dictionary<string, float> recentHitFeedEvents = new Dictionary<string, float>();
    private const float HitFeedDuplicateSuppressSeconds = 0.75f;
    private Color defaultFiredByTMPColor;
    private Color defaultHitPlayerTMPColor;
    private Color defaultFiredByTextColor;
    private Color defaultHitPlayerTextColor;
    private FontStyles defaultFiredByTMPStyle;
    private FontStyles defaultHitPlayerTMPStyle;
    private FontStyle defaultFiredByTextStyle;
    private FontStyle defaultHitPlayerTextStyle;
    private bool defaultFiredByTMPStyleCached;
    private bool defaultHitPlayerTMPStyleCached;
    private bool defaultFiredByTextStyleCached;
    private bool defaultHitPlayerTextStyleCached;

    private struct PowerUpHitFeedEntry
    {
        public string firedByName;
        public string hitPlayerName;
        public PowerUpType powerUpType;

        public PowerUpHitFeedEntry(string firedByName, string hitPlayerName, PowerUpType powerUpType)
        {
            this.firedByName = firedByName;
            this.hitPlayerName = hitPlayerName;
            this.powerUpType = powerUpType;
        }
    }

    private void OnEnable()
    {
        PhotonNetwork.AddCallbackTarget(this);
    }

    private void OnDisable()
    {
        PhotonNetwork.RemoveCallbackTarget(this);
    }

    private void Start()
    {
        // In Open World / free-roam the car is just driving around — hide the whole
        // power-up UI canvas. Flip 'showInOpenWorld' ON in the inspector to bring it
        // back in the future without any code change.
        if (!showInOpenWorld && IsOpenWorldRegime())
        {
            HideEntirePowerUpUICanvas();
            return;
        }

        Instance = this;
        CacheHitFeedReferences();
        SetHitFeedVisible(false);

        // Check if tutorial was already shown - if yes, destroy the pointer GameObject
        if (tutorialPointer != null)
        {
            if (!string.IsNullOrEmpty(tutorialShownPrefKey) && PlayerPrefs.GetInt(tutorialShownPrefKey, 0) == 1)
            {
                // Tutorial already shown before - destroy the pointer GameObject completely
                Destroy(tutorialPointer);
                tutorialPointer = null;
                tutorialPointerShown = true;
            }
            else
            {
                // Hide tutorial pointer initially and save original position
                tutorialPointer.SetActive(false);
                pointerOriginalPosition = tutorialPointer.transform.localPosition;
            }
        }
        
        // Setup toggle button listener
        if (toggleUIButton != null)
        {
            toggleUIButton.onClick.AddListener(TogglePowerUpUI);
        }
        
        // Setup button listeners for mobile
        if (powerUpButtons != null)
        {
            for (int i = 0; i < powerUpButtons.Length; i++)
            {
                int index = i; // Capture index for closure
                if (powerUpButtons[i] != null)
                {
                    powerUpButtons[i].onClick.AddListener(() => OnPowerUpButtonClicked(index));
                }
            }
        }
        
        // Initialize UI visibility
        UpdateUIVisibility();
        
        // If powerUpSystem not assigned, try to find it on this car (for car-based UI)
        if (powerUpSystem == null)
        {
            // Try to find PowerUpSystem on parent car (if this UI is child of car)
            powerUpSystem = GetComponentInParent<PowerUpSystem>();
            
            if (powerUpSystem != null)
            {
                Debug.Log($"PowerUpUIController: Auto-found PowerUpSystem on car: {powerUpSystem.gameObject.name}");
                SubscribeToPowerUpEvents();
                UpdateUI();
            }
            else
            {
                // Fallback: Find player car from GameController (for global UI)
                FindPowerUpSystem();
            }
        }
        else
        {
            // PowerUpSystem was assigned in inspector
            SubscribeToPowerUpEvents();
            UpdateUI();
        }
    }

    private void Update()
    {
        // Power-up UI ke liye controller button removed
        // LB (Joystick1Button4) is now used by UIToggleController for general UI
        // This controller just manages power-up slots display
    }
    
    private void LateUpdate()
    {
        bool isRaceEnded = GameController.InGameScene && GameController.RaceIsEnded;
        // If race has ended, show all UI and hide toggle button
        if (isRaceEnded)
        {
            // Force show all power-up UI
            if (!isUIVisible)
            {
                isUIVisible = true;
                UpdateUIVisibility();
            }
            
            // CRITICAL: Find UIToggleController and force show ALL UI EVERY FRAME
            // This must run to counteract RaceEndGameStatisticsUI hiding things
            UIToggleController uiToggle = FindObjectOfType<UIToggleController>();
            if (uiToggle != null)
            {
                uiToggle.ForceShowAllUI();
            }
            
            // Keep toggle button hidden during race end screen
            if (toggleUIButton != null && toggleUIButton.gameObject.activeSelf)
            {
                toggleUIButton.gameObject.SetActive(false);
            }
            return;
        }
        
        // Force toggle button to ALWAYS stay visible (even if parent is hidden)
        if (toggleUIButton != null && !toggleUIButton.gameObject.activeSelf)
        {
            toggleUIButton.gameObject.SetActive(true);
        }
        
        // FORCE SHOW all always visible elements EVERY FRAME (in case other scripts hide them)
        if (alwaysVisibleElements != null)
        {
            foreach (GameObject alwaysVisible in alwaysVisibleElements)
            {
                if (alwaysVisible != null && !alwaysVisible.activeSelf)
                {
                    alwaysVisible.SetActive(true);
                }
            }
        }
    }

    private void FindPowerUpSystem()
    {
        // Wait for player car to be spawned
        StartCoroutine(FindPlayerCar());
    }

    private System.Collections.IEnumerator FindPlayerCar()
    {
        // Wait for GameController to be available
        while (GameController.Instance == null)
        {
            yield return null;
        }

        // Wait for player car to be spawned
        while (GameController.PlayerCar == null)
        {
            yield return null;
        }

        // Use player car's system (for global UI)
        powerUpSystem = GameController.PlayerCar.GetComponent<PowerUpSystem>();
        
        if (powerUpSystem != null)
        {
            Debug.Log($"PowerUpUIController: Connected to player car's PowerUpSystem: {GameController.PlayerCar.name}");
            SubscribeToPowerUpEvents();
        }
        else
        {
            Debug.LogError("PowerUpSystem not found on player car!");
        }
        
        UpdateUI();
    }

    private void SubscribeToPowerUpEvents()
    {
        if (powerUpSystem != null)
        {
            // Subscribe to power-up events
            powerUpSystem.PowerUpCollectedEvent += OnPowerUpCollected;
            powerUpSystem.PowerUpUsedEvent += OnPowerUpUsed;
            powerUpSystem.TripleMissileUpdateEvent += OnTripleMissileUpdate;
            powerUpSystem.PowerUpSlotChangedEvent += OnPowerUpSlotChanged;
            
            // Sync initial state from PowerUpSystem (important for race regime scene UI)
            SyncFromPowerUpSystem();
        }
        else
        {
            Debug.LogError("PowerUpSystem not found on player car!");
        }
        
        UpdateUI();
    }

    private void OnPowerUpCollected(PowerUpType type, int count)
    {
        // Show tutorial pointer on FIRST power-up collection
        if (!tutorialPointerShown && tutorialPointer != null)
        {
            tutorialPointer.SetActive(true);
            tutorialPointerShown = true;
            
            // Save to PlayerPrefs permanently so it never shows again
            if (!string.IsNullOrEmpty(tutorialShownPrefKey))
            {
                PlayerPrefs.SetInt(tutorialShownPrefKey, 1);
                PlayerPrefs.Save();
            }
            
            // Start up/down animation
            if (enablePointerAnimation)
            {
                pointerAnimationCoroutine = StartCoroutine(AnimatePointerUpDown());
            }
            
            Debug.Log("[PowerUpUIController] Tutorial pointer shown - first power-up collected!");
            
            // Auto-hide after delay if configured
            if (tutorialPointerAutoHideDelay > 0)
            {
                StartCoroutine(HideTutorialPointerAfterDelay(tutorialPointerAutoHideDelay));
            }
        }
        
        // Sync from PowerUpSystem to keep in sync
        SyncFromPowerUpSystem();
        UpdateUI();
    }

    private void OnPowerUpUsed(PowerUpType type, int remainingCount)
    {
        // Destroy tutorial pointer when power-up is used (first time only)
        if (tutorialPointer != null && tutorialPointer.activeSelf)
        {
            // Stop animation
            if (pointerAnimationCoroutine != null)
            {
                StopCoroutine(pointerAnimationCoroutine);
                pointerAnimationCoroutine = null;
            }
            
            Debug.Log("[PowerUpUIController] Tutorial pointer destroyed - power-up used!");
            
            // Destroy the GameObject completely
            Destroy(tutorialPointer);
            tutorialPointer = null;
        }
        
        // Sync from PowerUpSystem to keep in sync
        SyncFromPowerUpSystem();
        UpdateUI();
    }
    
    private void OnTripleMissileUpdate(int slotIndex, int remainingMissiles)
    {
        // Update the remaining missile count for this slot
        tripleMissileRemainingCount[slotIndex] = remainingMissiles;
        UpdateUI();
    }

    private void OnPowerUpSlotChanged(int selectedSlot)
    {
        // Update visual indicator to show which slot is selected
        UpdateUI();
    }

    /// <summary>
    /// Sync the displayed power-ups from the actual PowerUpSystem inventory
    /// </summary>
    private void SyncFromPowerUpSystem()
    {
        if (powerUpSystem == null) return;

        // Get the current inventory from PowerUpSystem
        PowerUpType[] currentInventory = powerUpSystem.GetPowerUpInventory();
        
        // Rebuild our display queue
        displayedPowerUps.Clear();
        
        // Reset triple missile tracking for slots that no longer exist
        List<int> slotsToRemove = new List<int>();
        foreach (var slot in tripleMissileRemainingCount.Keys)
        {
            if (slot >= currentInventory.Length)
            {
                slotsToRemove.Add(slot);
            }
        }
        foreach (var slot in slotsToRemove)
        {
            tripleMissileRemainingCount.Remove(slot);
        }
        
        // Initialize triple missile counts (3 missiles by default)
        for (int i = 0; i < currentInventory.Length; i++)
        {
            displayedPowerUps.Enqueue(currentInventory[i]);
            
            // If it's a new triple missile slot, initialize with 3
            if (currentInventory[i] == PowerUpType.TripleMissile && !tripleMissileRemainingCount.ContainsKey(i))
            {
                tripleMissileRemainingCount[i] = 3;
            }
        }
    }

    private void OnPowerUpButtonClicked(int slotIndex)
    {
        if (!enableButtonClicks || powerUpSystem == null) return;

        // Convert queue to list to check if slot has a power-up
        PowerUpType[] powerUpsArray = displayedPowerUps.ToArray();
        
        if (slotIndex >= powerUpsArray.Length) return; // No power-up in this slot

        if (allowSelectAnySlot)
        {
            // Allow clicking any slot - use that specific power at that index
            powerUpSystem.UsePowerUpAtIndex(slotIndex);
        }
        else
        {
            // Only first slot is clickable (next power-up to use)
            if (slotIndex == 0)
            {
                powerUpSystem.UsePowerUp();
            }
        }
    }

    private void UpdateUI()
    {
        if (powerUpIcons == null || powerUpButtons == null) return;

        // Convert queue to array for display
        PowerUpType[] powerUpsArray = displayedPowerUps.ToArray();
        
        // Get selected slot from PowerUpSystem
        int selectedSlot = (powerUpSystem != null) ? powerUpSystem.SelectedSlot : 0;

        // Update each slot
        for (int i = 0; i < powerUpIcons.Length; i++)
        {
            if (powerUpIcons[i] == null) continue;

            if (i < powerUpsArray.Length)
            {
                // Show power-up icon (with special handling for triple missile)
                powerUpIcons[i].sprite = GetSpriteForPowerUp(powerUpsArray[i], i);
                
                // Highlight selected slot with brighter color
                if (i == selectedSlot)
                {
                    powerUpIcons[i].color = Color.white; // Fully bright for selected
                    // Scale up the selected slot slightly for visual feedback
                    if (powerUpButtons[i] != null)
                    {
                        powerUpButtons[i].transform.localScale = Vector3.one * 1.15f;
                    }
                }
                else
                {
                    powerUpIcons[i].color = activeColor; // Normal color for non-selected
                    if (powerUpButtons[i] != null)
                    {
                        powerUpButtons[i].transform.localScale = Vector3.one;
                    }
                }
                
                // Enable button based on settings
                if (powerUpButtons[i] != null)
                {
                    if (enableButtonClicks)
                    {
                        if (allowSelectAnySlot)
                        {
                            // All slots with power-ups are clickable
                            powerUpButtons[i].interactable = true;
                        }
                        else
                        {
                            // Only first slot is clickable
                            powerUpButtons[i].interactable = (i == 0);
                        }
                    }
                    else
                    {
                        // Buttons disabled - display only
                        powerUpButtons[i].interactable = false;
                    }
                }
            }
            else
            {
                // Show empty slot
                powerUpIcons[i].sprite = emptySlotSprite;
                powerUpIcons[i].color = inactiveColor;
                
                if (powerUpButtons[i] != null)
                {
                    powerUpButtons[i].interactable = false;
                    powerUpButtons[i].transform.localScale = Vector3.one; // Reset scale
                }
            }
        }
    }

    private Sprite GetSpriteForPowerUp(PowerUpType type, int slotIndex = -1)
    {
        switch (type)
        {
            case PowerUpType.Nitro: return nitroSprite;
            case PowerUpType.Shield: return shieldSprite;
            case PowerUpType.Missile: // Map Missile to TripleMissile
            case PowerUpType.TripleMissile:
                // Return different sprite based on remaining missiles
                if (slotIndex >= 0 && tripleMissileRemainingCount.ContainsKey(slotIndex))
                {
                    int remaining = tripleMissileRemainingCount[slotIndex];
                    if (remaining == 3) return tripleMissile3Sprite != null ? tripleMissile3Sprite : shockwaveSprite;
                    if (remaining == 2) return tripleMissile2Sprite != null ? tripleMissile2Sprite : shockwaveSprite;
                    if (remaining == 1) return tripleMissile1Sprite != null ? tripleMissile1Sprite : shockwaveSprite;
                }
                return tripleMissile3Sprite != null ? tripleMissile3Sprite : shockwaveSprite; // Default to 3
            case PowerUpType.Shockwave: return shockwaveSprite;
            case PowerUpType.Barge: return shockwaveSprite; // Map Barge to Shockwave
            case PowerUpType.Repair: return repairSprite;
            case PowerUpType.ShuntRed: return shuntRedSprite;
            case PowerUpType.Mine: return mineSprite;
            case PowerUpType.ThunderShock: return thunderShockSprite;
            default: return emptySlotSprite;
        }
    }

    public static void ReportPowerUpHit(CarController firedByCar, CarController hitCar, PowerUpType powerUpType)
    {
        if (Instance != null)
        {
            Instance.ReportPowerUpHitInternal(firedByCar, hitCar, powerUpType);
        }
    }

    private void ReportPowerUpHitInternal(CarController firedByCar, CarController hitCar, PowerUpType powerUpType)
    {
        string firedByName = GetPlayerName(firedByCar);
        string hitPlayerName = GetPlayerName(hitCar);

        if (PhotonNetwork.InRoom)
        {
            object[] content =
            {
                firedByName,
                hitPlayerName,
                (int)powerUpType
            };

            PhotonNetwork.RaiseEvent(
                PE.PowerUpHitFeed,
                content,
                new RaiseEventOptions { Receivers = ReceiverGroup.All },
                SendOptions.SendReliable);
            return;
        }

        ShowPowerUpHit(firedByName, hitPlayerName, powerUpType);
    }

    public void ShowPowerUpHit(CarController firedByCar, CarController hitCar, PowerUpType powerUpType)
    {
        ShowPowerUpHit(GetPlayerName(firedByCar), GetPlayerName(hitCar), powerUpType);
    }

    public void ShowPowerUpHit(string firedByName, string hitPlayerName, PowerUpType powerUpType)
    {
        if (string.IsNullOrEmpty(firedByName))
        {
            firedByName = "Player";
        }
        if (string.IsNullOrEmpty(hitPlayerName))
        {
            hitPlayerName = "Player";
        }

        if (ShouldSuppressDuplicateHitFeed(firedByName, hitPlayerName, powerUpType))
        {
            return;
        }

        hitFeedQueue.Enqueue(new PowerUpHitFeedEntry(firedByName, hitPlayerName, powerUpType));
        if (hitFeedCoroutine == null)
        {
            hitFeedCoroutine = StartCoroutine(ProcessHitFeedQueue());
        }
    }

    public void OnEvent(EventData photonEvent)
    {
        if (photonEvent.Code != PE.PowerUpHitFeed)
        {
            return;
        }

        object[] content = photonEvent.CustomData as object[];
        if (content == null || content.Length < 3)
        {
            return;
        }

        string firedByName = content[0] as string;
        string hitPlayerName = content[1] as string;
        int powerUpTypeValue = content[2] is int ? (int)content[2] : 0;

        ShowPowerUpHit(firedByName, hitPlayerName, (PowerUpType)powerUpTypeValue);
    }

    private bool ShouldSuppressDuplicateHitFeed(string firedByName, string hitPlayerName, PowerUpType powerUpType)
    {
        string key = string.Format("{0}|{1}|{2}", firedByName, hitPlayerName, powerUpType);
        float now = Time.realtimeSinceStartup;

        float lastTime;
        if (recentHitFeedEvents.TryGetValue(key, out lastTime) && now - lastTime < HitFeedDuplicateSuppressSeconds)
        {
            return true;
        }

        recentHitFeedEvents[key] = now;
        return false;
    }

    private void CacheHitFeedReferences()
    {
        hitFeedFiredByTMP = hitFeedFiredByTMPText != null ? hitFeedFiredByTMPText : hitFeedFiredByObject != null ? hitFeedFiredByObject.GetComponentInChildren<TextMeshProUGUI>(true) : null;
        hitFeedHitPlayerTMP = hitFeedHitPlayerTMPText != null ? hitFeedHitPlayerTMPText : hitFeedHitPlayerObject != null ? hitFeedHitPlayerObject.GetComponentInChildren<TextMeshProUGUI>(true) : null;
        hitFeedFiredByText = hitFeedFiredByObject != null ? hitFeedFiredByObject.GetComponentInChildren<Text>(true) : null;
        hitFeedHitPlayerText = hitFeedHitPlayerObject != null ? hitFeedHitPlayerObject.GetComponentInChildren<Text>(true) : null;
        hitFeedPowerUpImage = hitFeedPowerUpImageObject != null ? hitFeedPowerUpImageObject.GetComponentInChildren<Image>(true) : null;
        CacheHitFeedDefaultStyles();
    }

    private System.Collections.IEnumerator ProcessHitFeedQueue()
    {
        CacheHitFeedReferences();

        while (hitFeedQueue.Count > 0)
        {
            PowerUpHitFeedEntry entry = hitFeedQueue.Dequeue();
            SetHitFeedText(hitFeedFiredByTMP, hitFeedFiredByText, entry.firedByName, IsLocalPlayerName(entry.firedByName));
            SetHitFeedText(hitFeedHitPlayerTMP, hitFeedHitPlayerText, entry.hitPlayerName, IsLocalPlayerName(entry.hitPlayerName));
            if (hitFeedPowerUpImage != null)
            {
                hitFeedPowerUpImage.sprite = GetSpriteForPowerUp(entry.powerUpType);
                hitFeedPowerUpImage.color = Color.white;
            }

            SetHitFeedVisible(true);
            yield return new WaitForSeconds(hitFeedShowSeconds);
            SetHitFeedVisible(false);

            if (hitFeedQueue.Count > 0)
            {
                yield return new WaitForSeconds(hitFeedDelayBetweenHits);
            }
        }

        hitFeedCoroutine = null;
    }

    private void SetHitFeedText(TextMeshProUGUI tmpText, Text uiText, string value, bool highlightLocalPlayer)
    {
        if (tmpText != null)
        {
            tmpText.text = value;
        }
        if (uiText != null)
        {
            uiText.text = value;
        }

        SetHitFeedTextStyle(tmpText, uiText, highlightLocalPlayer);
    }

    private void SetHitFeedTextStyle(TextMeshProUGUI tmpText, Text uiText, bool highlightLocalPlayer)
    {
        if (tmpText == hitFeedFiredByTMP)
        {
            ApplyTMPHitFeedStyle(tmpText, highlightLocalPlayer, defaultFiredByTMPColor, defaultFiredByTMPStyle);
        }
        else if (tmpText == hitFeedHitPlayerTMP)
        {
            ApplyTMPHitFeedStyle(tmpText, highlightLocalPlayer, defaultHitPlayerTMPColor, defaultHitPlayerTMPStyle);
        }

        if (uiText == hitFeedFiredByText)
        {
            ApplyLegacyHitFeedStyle(uiText, highlightLocalPlayer, defaultFiredByTextColor, defaultFiredByTextStyle);
        }
        else if (uiText == hitFeedHitPlayerText)
        {
            ApplyLegacyHitFeedStyle(uiText, highlightLocalPlayer, defaultHitPlayerTextColor, defaultHitPlayerTextStyle);
        }
    }

    private void ApplyTMPHitFeedStyle(TextMeshProUGUI tmpText, bool highlightLocalPlayer, Color defaultColor, FontStyles defaultStyle)
    {
        if (tmpText == null)
        {
            return;
        }

        tmpText.color = highlightLocalPlayer ? localPlayerHitFeedNameColor : defaultColor;
        tmpText.fontStyle = highlightLocalPlayer && boldLocalPlayerHitFeedName ? defaultStyle | FontStyles.Bold : defaultStyle;
    }

    private void ApplyLegacyHitFeedStyle(Text uiText, bool highlightLocalPlayer, Color defaultColor, FontStyle defaultStyle)
    {
        if (uiText == null)
        {
            return;
        }

        uiText.color = highlightLocalPlayer ? localPlayerHitFeedNameColor : defaultColor;
        uiText.fontStyle = highlightLocalPlayer && boldLocalPlayerHitFeedName ? FontStyle.Bold : defaultStyle;
    }

    private bool IsLocalPlayerName(string playerName)
    {
        if (string.IsNullOrEmpty(playerName))
        {
            return false;
        }

        if (PhotonNetwork.LocalPlayer != null && NameMatches(playerName, PhotonNetwork.LocalPlayer.NickName))
        {
            return true;
        }

        if (NameMatches(playerName, PhotonNetwork.NickName))
        {
            return true;
        }

        return NameMatches(playerName, WorldLoading.PlayerName);
    }

    private bool NameMatches(string playerName, string localName)
    {
        return !string.IsNullOrEmpty(localName) &&
            string.Equals(playerName.Trim(), localName.Trim(), System.StringComparison.OrdinalIgnoreCase);
    }

    private void CacheHitFeedDefaultStyles()
    {
        if (hitFeedFiredByTMP != null && !defaultFiredByTMPStyleCached)
        {
            defaultFiredByTMPColor = hitFeedFiredByTMP.color;
            defaultFiredByTMPStyle = hitFeedFiredByTMP.fontStyle;
            defaultFiredByTMPStyleCached = true;
        }

        if (hitFeedHitPlayerTMP != null && !defaultHitPlayerTMPStyleCached)
        {
            defaultHitPlayerTMPColor = hitFeedHitPlayerTMP.color;
            defaultHitPlayerTMPStyle = hitFeedHitPlayerTMP.fontStyle;
            defaultHitPlayerTMPStyleCached = true;
        }

        if (hitFeedFiredByText != null && !defaultFiredByTextStyleCached)
        {
            defaultFiredByTextColor = hitFeedFiredByText.color;
            defaultFiredByTextStyle = hitFeedFiredByText.fontStyle;
            defaultFiredByTextStyleCached = true;
        }

        if (hitFeedHitPlayerText != null && !defaultHitPlayerTextStyleCached)
        {
            defaultHitPlayerTextColor = hitFeedHitPlayerText.color;
            defaultHitPlayerTextStyle = hitFeedHitPlayerText.fontStyle;
            defaultHitPlayerTextStyleCached = true;
        }
    }

    private void SetHitFeedVisible(bool visible)
    {
        if (hitFeedPanel != null)
        {
            hitFeedPanel.SetActive(visible);
            return;
        }

        if (hitFeedFiredByObject != null) hitFeedFiredByObject.SetActive(visible);
        if (hitFeedHitPlayerObject != null) hitFeedHitPlayerObject.SetActive(visible);
        if (hitFeedFiredByTMPText != null) hitFeedFiredByTMPText.gameObject.SetActive(visible);
        if (hitFeedHitPlayerTMPText != null) hitFeedHitPlayerTMPText.gameObject.SetActive(visible);
        if (hitFeedPowerUpImageObject != null) hitFeedPowerUpImageObject.SetActive(visible);
    }

    private string GetPlayerName(CarController car)
    {
        if (car == null)
        {
            return "Player";
        }

        MultiplayerCarController multiplayerCar = car.GetComponent<MultiplayerCarController>();
        if (multiplayerCar != null && !string.IsNullOrEmpty(multiplayerCar.NickName))
        {
            return multiplayerCar.NickName;
        }

        PhotonView photonView = car.GetComponent<PhotonView>();
        if (photonView != null && photonView.Owner != null && !string.IsNullOrEmpty(photonView.Owner.NickName))
        {
            return photonView.Owner.NickName;
        }

        string raceEntityName = GetRaceEntityPlayerName(car);
        if (!string.IsNullOrEmpty(raceEntityName))
        {
            return raceEntityName;
        }

        return car == GameController.PlayerCar ? WorldLoading.PlayerName : "Player";
    }

    private string GetRaceEntityPlayerName(CarController car)
    {
        RaceEntity raceEntity = GameController.RaceEntity as RaceEntity;
        if (raceEntity != null && raceEntity.CarsStatistics != null)
        {
            foreach (CarStatistic statistic in raceEntity.CarsStatistics)
            {
                if (statistic != null && statistic.Car == car && !string.IsNullOrEmpty(statistic.PlayerName))
                {
                    return statistic.PlayerName;
                }
            }
        }

        DriftRaceEntity driftRaceEntity = GameController.RaceEntity as DriftRaceEntity;
        if (driftRaceEntity != null && driftRaceEntity.DriftStatistics != null)
        {
            foreach (CarStatisticsDriftRegime statistic in driftRaceEntity.DriftStatistics)
            {
                if (statistic != null && statistic.Car == car && !string.IsNullOrEmpty(statistic.PlayerName))
                {
                    return statistic.PlayerName;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// True when we are driving in the Open World / free-roam regime.
    /// </summary>
    private bool IsOpenWorldRegime()
    {
        return WorldLoading.IsOpenWorldSession ||
            WorldLoading.RegimeSettings is GameBalance.OpenWorldRegimeSettings;
    }

    /// <summary>
    /// Hides the entire power-up UI by deactivating its Canvas root (falls back to
    /// this GameObject if no Canvas is found). Used to remove the power-up UI in
    /// Open World while keeping the option to re-enable it via 'showInOpenWorld'.
    /// </summary>
    private void HideEntirePowerUpUICanvas()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        GameObject target = canvas != null ? canvas.gameObject : gameObject;
        target.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        if (powerUpSystem != null)
        {
            powerUpSystem.PowerUpCollectedEvent -= OnPowerUpCollected;
            powerUpSystem.PowerUpUsedEvent -= OnPowerUpUsed;
            powerUpSystem.TripleMissileUpdateEvent -= OnTripleMissileUpdate;
            powerUpSystem.PowerUpSlotChangedEvent -= OnPowerUpSlotChanged;
        }
    }

    // Public method to manually trigger power-up usage (can be called from other scripts)
    public void UseFirstPowerUp()
    {
        if (powerUpSystem != null)
        {
            powerUpSystem.UsePowerUp();
        }
    }

    // Get current power-up count for external reference
    public int GetPowerUpCount()
    {
        return displayedPowerUps.Count;
    }

    /// <summary>
    /// Toggle power-up UI visibility (hide/show)
    /// </summary>
    public void TogglePowerUpUI()
    {
        // Don't allow hiding UI when race has ended
        if (GameController.InGameScene && GameController.RaceIsEnded)
        {
            Debug.Log("Cannot toggle Power-Up UI - race has ended");
            return;
        }
        
        isUIVisible = !isUIVisible;
        UpdateUIVisibility();
        Debug.Log($"Power-Up UI {(isUIVisible ? "shown" : "hidden")}");
    }

    /// <summary>
    /// Update UI visibility based on current state
    /// </summary>
    private void UpdateUIVisibility()
    {
        // Hide/Show power-up slot buttons individually (so toggle button stays visible)
        if (powerUpButtons != null)
        {
            foreach (Button btn in powerUpButtons)
            {
                if (btn != null && !IsAlwaysVisible(btn.gameObject))
                {
                    btn.gameObject.SetActive(isUIVisible);
                }
            }
        }
        
        // If powerUpSlotsParent exists and toggle button is NOT its child, hide the parent
        if (powerUpSlotsParent != null && !IsAlwaysVisible(powerUpSlotsParent))
        {
            bool toggleIsChild = (toggleUIButton != null && toggleUIButton.transform.IsChildOf(powerUpSlotsParent.transform));
            
            if (!toggleIsChild)
            {
                // Safe to hide parent - toggle button is not a child
                powerUpSlotsParent.SetActive(isUIVisible);
            }
            // If toggle IS a child, we already hid individual buttons above
        }
        
        // FORCE SHOW all elements in alwaysVisibleElements array (after everything else is toggled)
        if (alwaysVisibleElements != null)
        {
            foreach (GameObject alwaysVisible in alwaysVisibleElements)
            {
                if (alwaysVisible != null)
                {
                    alwaysVisible.SetActive(true);
                }
            }
        }
        
        // ALWAYS keep toggle button visible
        if (toggleUIButton != null)
        {
            toggleUIButton.gameObject.SetActive(true);
        }

        // Update toggle button icon
        if (toggleButtonIcon != null)
        {
            if (isUIVisible && eyeOpenSprite != null)
            {
                toggleButtonIcon.sprite = eyeOpenSprite;
            }
            else if (!isUIVisible && eyeClosedSprite != null)
            {
                toggleButtonIcon.sprite = eyeClosedSprite;
            }
        }
    }
    
    /// <summary>
    /// Check if a GameObject should always remain visible (not affected by toggle)
    /// </summary>
    private bool IsAlwaysVisible(GameObject obj)
    {
        if (obj == null || alwaysVisibleElements == null) return false;
        
        foreach (GameObject alwaysVisible in alwaysVisibleElements)
        {
            if (alwaysVisible == obj)
            {
                return true;
            }
        }
        
        return false;
    }

    /// <summary>
    /// Coroutine to auto-hide tutorial pointer after delay
    /// </summary>
    private System.Collections.IEnumerator HideTutorialPointerAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        
        if (tutorialPointer != null && tutorialPointer.activeSelf)
        {
            // Stop animation
            if (pointerAnimationCoroutine != null)
            {
                StopCoroutine(pointerAnimationCoroutine);
                pointerAnimationCoroutine = null;
            }
            
            // Reset to original position
            tutorialPointer.transform.localPosition = pointerOriginalPosition;
            
            tutorialPointer.SetActive(false);
            Debug.Log("[PowerUpUIController] Tutorial pointer auto-hidden after delay");
        }
    }
    
    /// <summary>
    /// Animate pointer up and down continuously
    /// </summary>
    private System.Collections.IEnumerator AnimatePointerUpDown()
    {
        if (tutorialPointer == null) yield break;
        
        float elapsed = 0f;
        
        while (true)
        {
            elapsed += Time.deltaTime * pointerAnimationSpeed;
            
            // Use sine wave for smooth up/down motion
            float offset = Mathf.Sin(elapsed) * pointerAnimationDistance;
            
            // Apply offset to Y position (up/down)
            Vector3 newPosition = pointerOriginalPosition;
            newPosition.y += offset;
            tutorialPointer.transform.localPosition = newPosition;
            
            yield return null;
        }
    }
    
    /// <summary>
    /// Show power-up UI (public method)
    /// </summary>
    public void ShowPowerUpUI()
    {
        if (!isUIVisible)
        {
            isUIVisible = true;
            UpdateUIVisibility();
        }
    }

    /// <summary>
    /// Hide power-up UI (public method)
    /// </summary>
    public void HidePowerUpUI()
    {
        if (isUIVisible)
        {
            isUIVisible = false;
            UpdateUIVisibility();
        }
    }
}
