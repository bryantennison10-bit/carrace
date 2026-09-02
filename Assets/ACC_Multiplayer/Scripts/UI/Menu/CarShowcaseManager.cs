using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Manages the car showcase mode toggle between Cinematic and Free Look
/// Allows tap/click on screen to switch between modes
/// </summary>
public class CarShowcaseManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CinematicCarShowcase cinematicShowcase;
    [SerializeField] private FreeLookCarShowcase freeLookShowcase;
    [SerializeField] private Camera showcaseCamera;
    [Tooltip("Optional: Car target for showcase (auto-finds if not set)")]
    [SerializeField] private Transform carTarget;
    
    [Header("Mode Settings")]
    [Tooltip("Initial showcase mode (Cinematic or FreeLook)")]
    [SerializeField] private ShowcaseMode initialMode = ShowcaseMode.Cinematic;
    
    [Header("Toggle Settings")]
    [Tooltip("Enable tap/click anywhere to toggle modes")]
    [SerializeField] private bool enableTapToToggle = true;
    [Tooltip("Panel where taps are detected (e.g., Career Page panel). Leave empty to detect taps anywhere.")]
    [SerializeField] private RectTransform tapDetectionPanel;
    [Tooltip("Career page panel (will be shown in cinematic mode)")]
    [SerializeField] private GameObject careerPagePanel;
    [Tooltip("Free look panel (will be shown in free look mode, hides career panel)")]
    [SerializeField] private GameObject freeLookPanel;
    [Tooltip("Tap threshold in pixels (to distinguish from drag)")]
    [SerializeField] private float tapThreshold = 10f;
    
    [Header("UI Panels to Hide in Free Look")]
    [Tooltip("Header panel to hide when entering free look mode")]
    [SerializeField] private GameObject headerPanel;
    [Tooltip("Footer panel to hide when entering free look mode")]
    [SerializeField] private GameObject footerPanel;
    [Tooltip("Back button to show in free look mode (exits back to main menu)")]
    [SerializeField] private Button backButton;
    
    [Header("UI Feedback (Optional)")]
    [Tooltip("Text to show current mode")]
    [SerializeField] private Text modeIndicatorText;
    [Tooltip("Button to manually toggle modes")]
    [SerializeField] private Button toggleButton;
    [Tooltip("Icon to show for free look mode")]
    [SerializeField] private GameObject freeLookIcon;
    [Tooltip("Icon to show for cinematic mode")]
    [SerializeField] private GameObject cinematicIcon;
    
    // State
    private ShowcaseMode currentMode;
    private Vector2 touchStartPosition;
    private bool isTapping = false;
    private float touchStartTime;

    public enum ShowcaseMode
    {
        Cinematic,
        FreeLook
    }

    /// <summary>
    /// Active instance (set in Awake) so other systems (e.g. WindowsController's
    /// ESC handling) can reach the showcase without a scene lookup.
    /// </summary>
    public static CarShowcaseManager Instance { get; private set; }

    /// <summary>True while the showcase is in Free Look mode.</summary>
    public bool IsFreeLookActive => currentMode == ShowcaseMode.FreeLook;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        // Auto-find components if not assigned
        if (cinematicShowcase == null)
        {
            cinematicShowcase = FindObjectOfType<CinematicCarShowcase>();
        }
        
        if (freeLookShowcase == null)
        {
            freeLookShowcase = FindObjectOfType<FreeLookCarShowcase>();
        }
        
        if (showcaseCamera == null && cinematicShowcase != null)
        {
            showcaseCamera = cinematicShowcase.GetComponent<Camera>();
        }
        
        // Setup toggle button if exists
        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveAllListeners();
            toggleButton.onClick.AddListener(ToggleMode);
        }
        
        // Back button listener will be managed dynamically in SetMode()
        // Don't add it here to avoid conflicts with WindowsController
        
        // Set initial mode
        SetMode(initialMode);
    }
    
    private void Update()
    {
        // Don't allow tap toggle during tutorial
        if (TutorialSequenceManager.IsTutorialActive)
        {
            return;
        }
        
        // Handle tap toggle in both career panel (to enter free look) and free look panel (to exit)
        if (enableTapToToggle && IsValidPanelActive())
        {
            HandleTapInput();
        }
        
        // Force footer to stay hidden in free look mode
        if (currentMode == ShowcaseMode.FreeLook && footerPanel != null)
        {
            if (footerPanel.activeSelf)
            {
                Debug.LogWarning("[CarShowcaseManager] Footer was re-enabled! Forcing it to stay hidden.");
                footerPanel.SetActive(false);
                
                var canvasGroup = footerPanel.GetComponent<CanvasGroup>();
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 0;
                    canvasGroup.interactable = false;
                    canvasGroup.blocksRaycasts = false;
                }
            }
        }
    }
    
    private bool IsValidPanelActive()
    {
        // Don't allow tap toggle if any window is open (like Settings)
        if (WindowsController.Instance != null && WindowsController.Instance.HasWindowsHistory)
        {
            return false;
        }
        
        // Allow tap toggle when career panel is active (to enter free look mode)
        if (careerPagePanel != null && careerPagePanel.activeInHierarchy)
        {
            return true;
        }
        
        // Allow tap toggle when free look panel is active (to interact with free look controls)
        if (freeLookPanel != null && freeLookPanel.activeInHierarchy)
        {
            return true;
        }
        
        // If no panels assigned, don't allow tap toggle
        return false;
    }
    
    /// <summary>
    /// Check if the tap position is within the tap detection panel bounds
    /// </summary>
    private bool IsTapWithinDetectionPanel(Vector2 screenPosition)
    {
        // If no tap detection panel assigned, allow taps anywhere
        if (tapDetectionPanel == null)
        {
            Debug.Log("[CarShowcaseManager] No tap detection panel assigned - allowing taps anywhere");
            return true;
        }
        
        // Get the canvas to determine if we need a camera
        Canvas canvas = tapDetectionPanel.GetComponentInParent<Canvas>();
        Camera cam = null;
        
        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            cam = canvas.worldCamera;
            if (cam == null)
            {
                cam = Camera.main;
            }
        }
        
        // Check if the tap is within the RectTransform bounds
        bool isWithinBounds = RectTransformUtility.RectangleContainsScreenPoint(tapDetectionPanel, screenPosition, cam);
        Debug.Log($"[CarShowcaseManager] Tap at {screenPosition} - Within detection panel '{tapDetectionPanel.name}': {isWithinBounds}");
        
        return isWithinBounds;
    }
    
    private void HandleTapInput()
    {
        // Desktop input
        if (Application.platform == RuntimePlatform.WindowsEditor || 
            Application.platform == RuntimePlatform.WindowsPlayer ||
            Application.platform == RuntimePlatform.OSXEditor ||
            Application.platform == RuntimePlatform.OSXPlayer ||
            Application.platform == RuntimePlatform.LinuxPlayer)
        {
            HandleMouseTap();
        }
        // Mobile input
        else
        {
            HandleTouchTap();
        }
    }
    
    private void HandleMouseTap()
    {
        // Start tap
        if (Input.GetMouseButtonDown(0))
        {
            Vector2 mousePos = Input.mousePosition;
            Debug.Log($"[CarShowcaseManager] Mouse down at: {mousePos}");
            
            // Check if tap is within detection panel bounds
            if (!IsTapWithinDetectionPanel(mousePos))
            {
                Debug.Log("[CarShowcaseManager] Tap outside detection panel - ignoring");
                return; // Ignore taps outside the detection panel
            }
            
            // Check if clicked on UI (skip if clicking on buttons, etc.)
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                // Allow if clicking on the career page panel itself, but not on interactive UI
                if (!IsClickOnInteractiveUI())
                {
                    touchStartPosition = mousePos;
                    isTapping = true;
                    touchStartTime = Time.time;
                    Debug.Log("[CarShowcaseManager] Tap started on UI (non-interactive)");
                }
                else
                {
                    Debug.Log("[CarShowcaseManager] Tap on interactive UI - ignoring");
                    return;
                }
            }
            else
            {
                touchStartPosition = mousePos;
                isTapping = true;
                touchStartTime = Time.time;
                Debug.Log("[CarShowcaseManager] Tap started (not on UI)");
            }
        }
        
        // Complete tap
        if (Input.GetMouseButtonUp(0) && isTapping)
        {
            Vector2 touchEndPosition = Input.mousePosition;
            float touchDuration = Time.time - touchStartTime;
            float distance = Vector2.Distance(touchStartPosition, touchEndPosition);
            
            Debug.Log($"[CarShowcaseManager] Tap ended - Distance: {distance}, Duration: {touchDuration}, Threshold: {tapThreshold}");
            
            // Check if it's a tap (not a drag) and quick enough
            if (distance < tapThreshold && touchDuration < 0.5f)
            {
                Debug.Log("[CarShowcaseManager] Valid tap detected - toggling mode");
                OnTapDetected();
            }
            else
            {
                Debug.Log($"[CarShowcaseManager] Invalid tap - too much movement or too slow");
            }
            
            isTapping = false;
        }
        
        // Cancel tap if dragging too far
        if (isTapping && Input.GetMouseButton(0))
        {
            Vector2 currentPosition = Input.mousePosition;
            if (Vector2.Distance(touchStartPosition, currentPosition) > tapThreshold)
            {
                isTapping = false;
            }
        }
    }
    
    private void HandleTouchTap()
    {
        if (Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);
            
            switch (touch.phase)
            {
                case TouchPhase.Began:
                    // Check if touch is within detection panel bounds
                    if (!IsTapWithinDetectionPanel(touch.position))
                    {
                        break; // Ignore touches outside the detection panel
                    }
                    
                    // Check if touched on UI
                    if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId))
                    {
                        if (!IsClickOnInteractiveUI())
                        {
                            touchStartPosition = touch.position;
                            isTapping = true;
                            touchStartTime = Time.time;
                        }
                    }
                    else
                    {
                        touchStartPosition = touch.position;
                        isTapping = true;
                        touchStartTime = Time.time;
                    }
                    break;
                
                case TouchPhase.Ended:
                    if (isTapping)
                    {
                        float touchDuration = Time.time - touchStartTime;
                        
                        // Check if it's a tap (not a swipe)
                        if (Vector2.Distance(touchStartPosition, touch.position) < tapThreshold && 
                            touchDuration < 0.5f)
                        {
                            OnTapDetected();
                        }
                        
                        isTapping = false;
                    }
                    break;
                
                case TouchPhase.Moved:
                    // Cancel tap if moved too far
                    if (isTapping && Vector2.Distance(touchStartPosition, touch.position) > tapThreshold)
                    {
                        isTapping = false;
                    }
                    break;
                
                case TouchPhase.Canceled:
                    isTapping = false;
                    break;
            }
        }
    }
    
    private bool IsClickOnInteractiveUI()
    {
        // Check if click is on button, scrollview, or other interactive element
        if (EventSystem.current == null) return false;
        
        PointerEventData pointerData = new PointerEventData(EventSystem.current)
        {
            position = Input.mousePosition
        };
        
        var results = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(pointerData, results);
        
        foreach (var result in results)
        {
            // Ignore the tap detection panel itself and career/free look panels
            if (tapDetectionPanel != null && result.gameObject.transform.IsChildOf(tapDetectionPanel))
            {
                continue;
            }
            if (careerPagePanel != null && result.gameObject == careerPagePanel)
            {
                continue;
            }
            if (freeLookPanel != null && result.gameObject == freeLookPanel)
            {
                continue;
            }
            
            // Check if any UI element is interactive or is a blocking panel
            if (result.gameObject.GetComponent<Button>() != null ||
                result.gameObject.GetComponent<Toggle>() != null ||
                result.gameObject.GetComponent<InputField>() != null ||
                result.gameObject.GetComponent<Scrollbar>() != null ||
                result.gameObject.GetComponent<Slider>() != null)
            {
                Debug.Log($"[CarShowcaseManager] Click on interactive UI component: {result.gameObject.name}");
                return true;
            }
            
            // Check if this is a popup/overlay panel (has Canvas or Image that blocks raycasts)
            var image = result.gameObject.GetComponent<Image>();
            if (image != null && image.raycastTarget)
            {
                // Check if this object or any parent has "Panel", "Window", "Popup" in name (common naming)
                Transform current = result.gameObject.transform;
                while (current != null)
                {
                    string name = current.name.ToLower();
                    if (name.Contains("panel") || name.Contains("window") || name.Contains("popup") || 
                        name.Contains("dialog") || name.Contains("overlay") || name.Contains("nickname"))
                    {
                        Debug.Log($"[CarShowcaseManager] Click on blocking panel: {current.name}");
                        return true;
                    }
                    current = current.parent;
                }
            }
        }
        
        return false;
    }
    
    private void OnTapDetected()
    {
        // Toggle between modes
        ToggleMode();
    }
    
    /// <summary>
    /// Toggle between Cinematic and Free Look modes
    /// </summary>
    public void ToggleMode()
    {
        if (currentMode == ShowcaseMode.Cinematic)
        {
            SetMode(ShowcaseMode.FreeLook);
        }
        else
        {
            SetMode(ShowcaseMode.Cinematic);
        }
    }
    
    /// <summary>
    /// Set specific showcase mode
    /// </summary>
    public void SetMode(ShowcaseMode mode)
    {
        Debug.Log($"SetMode called: {mode}, Current mode: {currentMode}");
        
        currentMode = mode;
        
        if (mode == ShowcaseMode.Cinematic)
        {
            // Enable cinematic, disable free look
            if (cinematicShowcase != null)
            {
                // Force instant camera position update before enabling
                cinematicShowcase.enabled = false; // Disable first
                cinematicShowcase.ForceUpdateCameraPosition(); // Teleport to current shot position
                cinematicShowcase.enabled = true; // Then enable
            }
            if (freeLookShowcase != null)
            {
                freeLookShowcase.enabled = false;
            }
            
            // Show header and footer, restore back button to WindowsController control
            if (headerPanel != null)
            {
                headerPanel.SetActive(true);
                Debug.Log("[CarShowcaseManager] Header panel shown");
            }
            
            if (footerPanel != null)
            {
                // Method 1: Re-enable the GameObject first
                footerPanel.SetActive(true);
                
                // Method 2: Restore CanvasGroup visibility
                var canvasGroup = footerPanel.GetComponent<CanvasGroup>();
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 1;
                    canvasGroup.interactable = true;
                    canvasGroup.blocksRaycasts = true;
                    Debug.Log("[CarShowcaseManager] Footer CanvasGroup restored");
                }
                
                // Method 3: Re-enable FooterTabManager
                var footerTabManager = footerPanel.GetComponent<FooterTabManager>();
                if (footerTabManager != null)
                {
                    footerTabManager.enabled = true;
                    Debug.Log("[CarShowcaseManager] FooterTabManager component re-enabled");
                }
                
                Debug.Log("[CarShowcaseManager] Footer panel fully restored");
            }
            if (backButton != null)
            {
                // Don't interfere with WindowsController's back button control in cinematic mode
                // Just ensure it's active - let WindowsController manage interactable state
                backButton.gameObject.SetActive(true);
                // Remove our custom listener to let WindowsController handle it
                backButton.onClick.RemoveListener(ExitFreeLookMode);
            }
            
            // Show career panel, hide free look panel
            if (careerPagePanel != null) careerPagePanel.SetActive(true);
            if (freeLookPanel != null) freeLookPanel.SetActive(false);
            
            // Update UI
            UpdateModeUI("Cinematic Mode");
            
            Debug.Log("Cinematic mode activated successfully");
            if (freeLookIcon != null) freeLookIcon.SetActive(false);
            if (cinematicIcon != null) cinematicIcon.SetActive(true);
        }
        else // FreeLook
        {
            // Enable free look, disable cinematic
            if (cinematicShowcase != null)
            {
                cinematicShowcase.enabled = false;
            }
            if (freeLookShowcase != null)
            {
                freeLookShowcase.enabled = true;
                
                // Ensure FreeLookCarShowcase has the correct car target
                if (carTarget == null)
                {
                    // Try to find garage car or any car in scene
                    var garageSpawner = FindObjectOfType<GarageCarSpawner>();
                    if (garageSpawner != null)
                    {
                        var spawnedCar = garageSpawner.GetSpawnedCar();
                        if (spawnedCar != null)
                        {
                            freeLookShowcase.SetCarTarget(spawnedCar.transform);
                        }
                    }
                }
                else
                {
                    freeLookShowcase.SetCarTarget(carTarget);
                }
            }
            
            // Hide header and footer, enable back button for free look exit
            if (headerPanel != null)
            {
                headerPanel.SetActive(false);
                Debug.Log("[CarShowcaseManager] Header panel hidden");
            }
            else
            {
                Debug.LogWarning("[CarShowcaseManager] Header panel reference is NULL!");
            }
            
            if (footerPanel != null)
            {
                Debug.Log($"[CarShowcaseManager] Attempting to hide footer panel: {footerPanel.name}, Current state: {footerPanel.activeSelf}");
                
                // Method 1: Disable FooterTabManager first to prevent re-enabling
                var footerTabManager = footerPanel.GetComponent<FooterTabManager>();
                if (footerTabManager != null)
                {
                    footerTabManager.DismissLockWarning();
                    footerTabManager.enabled = false;
                    Debug.Log("[CarShowcaseManager] FooterTabManager component disabled");
                }
                
                // Method 2: Use CanvasGroup to make it invisible and non-interactable
                var canvasGroup = footerPanel.GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                {
                    canvasGroup = footerPanel.AddComponent<CanvasGroup>();
                }
                canvasGroup.alpha = 0;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
                Debug.Log("[CarShowcaseManager] Footer CanvasGroup set to invisible and non-interactable");
                
                // Method 3: Disable the GameObject
                footerPanel.SetActive(false);
                
                Debug.Log($"[CarShowcaseManager] Footer panel forcefully hidden, New state: {footerPanel.activeSelf}");
            }
            else
            {
                Debug.LogWarning("[CarShowcaseManager] Footer panel reference is NULL!");
            }
            if (backButton != null)
            {
                backButton.gameObject.SetActive(true);
                backButton.interactable = true;
                // Add our custom listener for free look mode exit
                backButton.onClick.RemoveAllListeners();
                backButton.onClick.AddListener(ExitFreeLookMode);
                Debug.Log("Free Look mode: Back button listener set to exit free look");
            }
            
            // Hide career panel, show free look panel
            if (careerPagePanel != null)
            {
                careerPagePanel.SetActive(false);
                Debug.Log("[CarShowcaseManager] Career panel disabled for Free Look mode");
            }
            else
            {
                Debug.LogWarning("[CarShowcaseManager] Career panel reference is NULL - cannot disable it!");
            }
            
            if (freeLookPanel != null)
            {
                freeLookPanel.SetActive(true);
                Debug.Log("[CarShowcaseManager] Free Look panel enabled");
            }
            else
            {
                Debug.LogWarning("[CarShowcaseManager] Free Look panel reference is NULL!");
            }
            
            // Update UI
            UpdateModeUI("Free Look Mode");
            if (freeLookIcon != null) freeLookIcon.SetActive(true);
            if (cinematicIcon != null) cinematicIcon.SetActive(false);
        }
    }
    
    private void UpdateModeUI(string modeText)
    {
        if (modeIndicatorText != null)
        {
            modeIndicatorText.text = modeText;
        }
    }
    
    /// <summary>
    /// Set the career page panel reference
    /// </summary>
    public void SetCareerPagePanel(GameObject panel)
    {
        careerPagePanel = panel;
    }
    
    /// <summary>
    /// Enable or disable tap to toggle
    /// </summary>
    public void SetTapToToggleEnabled(bool enabled)
    {
        enableTapToToggle = enabled;
    }
    
    /// <summary>
    /// Exit free look mode and return to cinematic (main menu)
    /// </summary>
    public void ExitFreeLookMode()
    {
        Debug.Log("ExitFreeLookMode called - switching to Cinematic mode");
        
        // Always return to cinematic mode when exiting
        SetMode(ShowcaseMode.Cinematic);
        
        Debug.Log("ExitFreeLookMode completed");
    }
    
    /// <summary>
    /// Get current showcase mode
    /// </summary>
    public ShowcaseMode GetCurrentMode()
    {
        return currentMode;
    }
}