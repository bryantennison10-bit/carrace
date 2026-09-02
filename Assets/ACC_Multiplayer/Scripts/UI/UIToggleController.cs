using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>
/// Auto-hides ALL UI at runtime - Speedometer, Mirror, Minimap, Everything!
/// Just attach to any GameObject and press H key
/// </summary>
public class UIToggleController : MonoBehaviour
{
    [Header("Toggle Settings")]
    [SerializeField] private KeyCode toggleKey = KeyCode.H;
    [SerializeField] private float fadeSpeed = 10f;
    
    [Header("Don't Hide These")]
    [SerializeField] private bool keepPowerUpIconsVisible = true; // Power-up icons visible rahen
    
    [Header("Optional Eye Button")]
    [SerializeField] private Button toggleButton;
    [SerializeField] private Image toggleButtonIcon;
    [SerializeField] private Sprite eyeOpenSprite;
    [SerializeField] private Sprite eyeClosedSprite;
    
    private bool isUIVisible = true;
    private List<CanvasGroup> allUICanvasGroups = new List<CanvasGroup>();
    private CanvasGroup toggleButtonCanvasGroup;

    private void Start()
    {
        // Setup toggle button
        if (toggleButton != null)
        {
            toggleButton.onClick.AddListener(ToggleUI);
            toggleButtonCanvasGroup = toggleButton.GetComponentInParent<CanvasGroup>();
            if (toggleButtonCanvasGroup == null)
            {
                toggleButtonCanvasGroup = toggleButton.gameObject.AddComponent<CanvasGroup>();
            }
        }
        
        // Find ALL UI automatically
        FindAndSetupAllUI();
        UpdateToggleButtonIcon();
    }
    
    private void Update()
    {
        // Keyboard toggle — skip if player is typing in chat
        if ((Input.GetKeyDown(toggleKey) && !DriveZoneChatBootstrap.IsTypingInChat) || CrossPlatformInput.GetRightShoulder())
        {
            #if UNITY_EDITOR
            Debug.Log("RB BUTTON PRESSED - Toggling UI");
            #endif
            ToggleUI();
        }
        
        // Smooth fade for ALL UI except toggle button
        float targetAlpha = isUIVisible ? 1f : 0f;
        foreach (CanvasGroup cg in allUICanvasGroups)
        {
            if (cg != null && cg != toggleButtonCanvasGroup)
            {
                // DOUBLE CHECK: Make sure this isn't toggle button's canvas group
                if (toggleButton != null && cg.transform.IsChildOf(toggleButton.transform))
                {
                    continue; // Skip toggle button hierarchy
                }
                if (toggleButton != null && toggleButton.transform.IsChildOf(cg.transform))
                {
                    continue; // Skip if toggle button is child of this canvas group
                }
                
                cg.alpha = Mathf.Lerp(cg.alpha, targetAlpha, Time.deltaTime * fadeSpeed);
                cg.interactable = isUIVisible;
                cg.blocksRaycasts = isUIVisible;
            }
        }
    }
    
    private void LateUpdate()
    {
        // FORCE toggle button to ALWAYS stay visible (runs after Update)
        if (toggleButton != null && toggleButtonCanvasGroup != null)
        {
            toggleButtonCanvasGroup.alpha = 1f;
            toggleButtonCanvasGroup.interactable = true;
            toggleButtonCanvasGroup.blocksRaycasts = true;
        }
        
        // Also force the button itself visible and interactable
        if (toggleButton != null)
        {
            toggleButton.gameObject.SetActive(true);
            toggleButton.interactable = true;
            
            if (toggleButtonIcon != null)
            {
                toggleButtonIcon.gameObject.SetActive(true);
                toggleButtonIcon.enabled = true;
            }
        }
    }
    
    /// <summary>
    /// Find ALL UI in scene automatically - EVERYTHING!
    /// </summary>
    private void FindAndSetupAllUI()
    {
        allUICanvasGroups.Clear();
        
        #if UNITY_EDITOR
        Debug.Log("🔍 AUTO-DETECTING ALL UI (PAUSE, MIRROR, SPEEDOMETER, EVERYTHING!)...");
        #endif
        
        // Method 1: Find ALL Canvas objects
        Canvas[] canvases = FindObjectsOfType<Canvas>(true);
        #if UNITY_EDITOR
        Debug.Log($"Found {canvases.Length} Canvas objects");
        #endif
        
        foreach (Canvas canvas in canvases)
        {
            // Skip toggle button's canvas/hierarchy
            if (toggleButton != null)
            {
                // Check if this canvas contains toggle button
                bool containsToggleButton = toggleButton.transform.IsChildOf(canvas.transform) ||
                                           canvas.transform.IsChildOf(toggleButton.transform);
                
                if (containsToggleButton)
                {
                    #if UNITY_EDITOR
                    Debug.Log($"⏭️ SKIPPING: {canvas.name} (contains toggle button - will stay visible!)");
                    #endif
                    continue;
                }
            }
            
            // Skip Mobile Controls UI
            string canvasNameLower = canvas.name.ToLower();
            if (canvasNameLower.Contains("mobilecontrol") || 
                canvasNameLower.Contains("mobile_control") ||
                canvasNameLower.Contains("mobileui") ||
                canvasNameLower.Contains("touchcontrol") ||
                canvasNameLower.Contains("joystick") ||
                canvasNameLower.Contains("mobileinput") ||
                canvasNameLower.Contains("steerwheel") ||
                canvasNameLower.Contains("arrows") ||
                canvasNameLower.Contains("accelerometer") ||
                canvasNameLower.Contains("gasbtn") ||
                canvasNameLower.Contains("brakebtn") ||
                canvasNameLower.Contains("steering"))
            {
                #if UNITY_EDITOR
                Debug.Log($"⏭️📱 SKIPPING: {canvas.name} (mobile controls - STAYS VISIBLE!)");
                #endif
                continue;
            }
            
            // Skip Power-up UI if enabled - EXPANDED CHECK
            if (keepPowerUpIconsVisible)
            {
                // Check for PowerUpUIController component on canvas itself or children
                PowerUpUIController powerUpUI = canvas.GetComponent<PowerUpUIController>();
                if (powerUpUI == null)
                {
                    powerUpUI = canvas.GetComponentInChildren<PowerUpUIController>(true);
                }
                if (powerUpUI != null)
                {
                    #if UNITY_EDITOR
                    Debug.Log($"⏭️⚡ SKIPPING: {canvas.name} (has PowerUpUIController - POWER-UP ICONS STAY VISIBLE!)");
                    #endif
                    continue;
                }
                
                // Check for PowerUpSystem (car-based power-up UI)
                PowerUpSystem powerUpSystem = canvas.GetComponentInChildren<PowerUpSystem>(true);
                if (powerUpSystem != null)
                {
                    #if UNITY_EDITOR
                    Debug.Log($"⏭️⚡ SKIPPING: {canvas.name} (has PowerUpSystem - POWER-UP ICONS STAY VISIBLE!)");
                    #endif
                    continue;
                }
                
                // Check by name - expanded list (reuse canvasNameLower from above)
                if (canvasNameLower.Contains("powerup") || 
                    canvasNameLower.Contains("power-up") ||
                    canvasNameLower.Contains("power_up") ||
                    canvasNameLower.Contains("powerupui") ||
                    canvasNameLower.Contains("powerupslot") ||
                    canvasNameLower.Contains("powerupbutton") ||
                    canvasNameLower.Contains("poweruppanel"))
                {
                    #if UNITY_EDITOR
                    Debug.Log($"⏭️⚡ SKIPPING: {canvas.name} (name contains 'powerup' - POWER-UP ICONS STAY VISIBLE!)");
                    #endif
                    continue;
                }
                
                // Check if canvas has ANY Button/Image with PowerUpUIController as parent
                Button[] canvasButtons = canvas.GetComponentsInChildren<Button>(true);
                foreach (Button btn in canvasButtons)
                {
                    if (btn.GetComponentInParent<PowerUpUIController>() != null)
                    {
                        #if UNITY_EDITOR
                        Debug.Log($"⏭️⚡ SKIPPING: {canvas.name} (contains power-up buttons - LEFT SIDE BUTTONS STAY VISIBLE!)");
                        #endif
                        goto skipCanvas; // Exit both foreach loops and continue outer loop
                    }
                }
                
                // Check if canvas has children with "powerup" in name
                Transform[] allChildren = canvas.GetComponentsInChildren<Transform>(true);
                bool hasPowerUpChildren = false;
                foreach (Transform child in allChildren)
                {
                    string childNameLower = child.name.ToLower();
                    if (childNameLower.Contains("powerup") || childNameLower.Contains("power-up"))
                    {
                        hasPowerUpChildren = true;
                        break;
                    }
                }
                if (hasPowerUpChildren)
                {
                    #if UNITY_EDITOR
                    Debug.Log($"⏭️⚡ SKIPPING: {canvas.name} (has power-up UI children - POWER-UP BUTTONS STAY VISIBLE!)");
                    #endif
                    continue;
                }
                
                skipCanvas:; // Label for goto
                if (canvasButtons.Length > 0 && canvasButtons[0].GetComponentInParent<PowerUpUIController>() != null)
                {
                    continue; // Skip this canvas
                }
                
                // Check if canvas is World Space (car ke peeche wale UI)
                if (canvas.renderMode == RenderMode.WorldSpace)
                {
                    // Check if attached to a car
                    CarController car = canvas.GetComponentInParent<CarController>();
                    if (car != null)
                    {
                        #if UNITY_EDITOR
                        Debug.Log($"⏭️🚗 SKIPPING: {canvas.name} (World Space UI on car - POWER-UP ICONS STAY VISIBLE!)");
                        #endif
                        continue;
                    }
                }
            }
            
            // Add CanvasGroup to this canvas
            CanvasGroup cg = canvas.GetComponent<CanvasGroup>();
            if (cg == null)
            {
                cg = canvas.gameObject.AddComponent<CanvasGroup>();
            }
            
            // Don't add toggle button's CanvasGroup
            if (toggleButtonCanvasGroup != null && cg == toggleButtonCanvasGroup)
            {
                #if UNITY_EDITOR
                Debug.Log($"⏭️ SKIPPING CanvasGroup: {canvas.name} (toggle button's canvas group)");
                #endif
                continue;
            }
            
            if (!allUICanvasGroups.Contains(cg))
            {
                allUICanvasGroups.Add(cg);
                #if UNITY_EDITOR
                Debug.Log($"✅ Added Canvas: {canvas.name}");
                #endif
            }
        }
        
        // Method 2: Find individual UI components (Button, Image, Text, RawImage)
        // This catches UI elements that might be in different hierarchies
        
        // Buttons (Pause, Camera, etc.)
        Button[] allButtons = FindObjectsOfType<Button>(true);
        foreach (Button btn in allButtons)
        {
            if (toggleButton != null && btn == toggleButton) continue;
            
            // Get button name once for all checks
            string btnNameLower = btn.name.ToLower();
            
            // Skip mobile control buttons
            if (btnNameLower.Contains("mobilecontrol") || 
                btnNameLower.Contains("mobile_control") ||
                btnNameLower.Contains("touchcontrol") ||
                btnNameLower.Contains("joystick") ||
                btnNameLower.Contains("gasbtn") ||
                btnNameLower.Contains("brakebtn") ||
                btnNameLower.Contains("steering") ||
                btnNameLower.Contains("accelerometer") ||
                btnNameLower.Contains("arrows") ||
                btnNameLower.Contains("steerwheel"))
            {
                #if UNITY_EDITOR
                Debug.Log($"⏭️📱 SKIPPING Button: {btn.name} (mobile control button)");
                #endif
                continue;
            }
            
            // Skip power-up buttons
            if (keepPowerUpIconsVisible)
            {
                // Check parent for PowerUpUIController
                PowerUpUIController powerUpUI = btn.GetComponentInParent<PowerUpUIController>();
                if (powerUpUI != null)
                {
                    #if UNITY_EDITOR
                    Debug.Log($"⏭️⚡ SKIPPING Button: {btn.name} (power-up button)");
                    #endif
                    continue;
                }
                
                // Check by name (reuse btnNameLower from above)
                if (btnNameLower.Contains("powerup") || btnNameLower.Contains("power-up"))
                {
                    #if UNITY_EDITOR
                    Debug.Log($"⏭️⚡ SKIPPING Button: {btn.name} (power-up button by name)");
                    #endif
                    continue;
                }
            }
            
            AddUIElement(btn.gameObject, "Button: " + btn.name);
        }
        
        // Raw Images (Mirror uses RawImage!)
        RawImage[] rawImages = FindObjectsOfType<RawImage>(true);
        foreach (RawImage img in rawImages)
        {
            if (toggleButton != null && img.transform.IsChildOf(toggleButton.transform)) continue;
            
            // Skip power-up images
            if (keepPowerUpIconsVisible)
            {
                PowerUpUIController powerUpUI = img.GetComponentInParent<PowerUpUIController>();
                if (powerUpUI != null)
                {
                    #if UNITY_EDITOR
                    Debug.Log($"⏭️⚡ SKIPPING RawImage: {img.name} (power-up)");
                    #endif
                    continue;
                }
            }
            
            AddUIElement(img.gameObject, "RawImage (Mirror?): " + img.name);
        }
        
        // Images (Speedometer, icons, etc.)
        Image[] images = FindObjectsOfType<Image>(true);
        foreach (Image img in images)
        {
            // Skip toggle button and its children (including icon)
            if (toggleButton != null && (img.transform.IsChildOf(toggleButton.transform) || img == toggleButtonIcon))
            {
                continue;
            }
            
            // Skip power-up images
            if (keepPowerUpIconsVisible)
            {
                PowerUpUIController powerUpUI = img.GetComponentInParent<PowerUpUIController>();
                if (powerUpUI != null)
                {
                    #if UNITY_EDITOR
                    Debug.Log($"⏭️⚡ SKIPPING Image: {img.name} (power-up icon)");
                    #endif
                    continue;
                }
                
                // Check by name
                string imgNameLower = img.name.ToLower();
                if (imgNameLower.Contains("powerup") || imgNameLower.Contains("power-up"))
                {
                    #if UNITY_EDITOR
                    Debug.Log($"⏭️⚡ SKIPPING Image: {img.name} (power-up icon by name)");
                    #endif
                    continue;
                }
            }
            
            AddUIElement(img.gameObject, "Image: " + img.name);
        }
        
        // Text elements
        UnityEngine.UI.Text[] texts = FindObjectsOfType<UnityEngine.UI.Text>(true);
        foreach (UnityEngine.UI.Text txt in texts)
        {
            if (toggleButton != null && txt.transform.IsChildOf(toggleButton.transform)) continue;
            
            // Skip power-up text
            if (keepPowerUpIconsVisible)
            {
                PowerUpUIController powerUpUI = txt.GetComponentInParent<PowerUpUIController>();
                if (powerUpUI != null) continue;
            }
            
            AddUIElement(txt.gameObject, "Text: " + txt.name);
        }
        
        #if UNITY_EDITOR
        Debug.Log($"🎯 TOTAL UI ELEMENTS TO HIDE: {allUICanvasGroups.Count}");
        #endif
        #if UNITY_EDITOR
        Debug.Log($"✅ SAB KUCH READY! Press '{toggleKey}' to hide EVERYTHING!");
        #endif
    }
    
    /// <summary>
    /// Add UI element with CanvasGroup
    /// </summary>
    private void AddUIElement(GameObject obj, string debugName)
    {
        if (obj == null) return;
        
        // Skip toggle button and its children
        if (toggleButton != null)
        {
            if (obj == toggleButton.gameObject || obj.transform.IsChildOf(toggleButton.transform))
            {
                #if UNITY_EDITOR
                Debug.Log($"⏭️ SKIPPING {debugName} (toggle button or its child)");
                #endif
                return;
            }
        }
        
        // ADDITIONAL CHECK: Skip if this is part of power-up UI
        if (keepPowerUpIconsVisible)
        {
            // Check for PowerUpUIController in parents
            PowerUpUIController powerUpUI = obj.GetComponentInParent<PowerUpUIController>();
            if (powerUpUI != null)
            {
                #if UNITY_EDITOR
                Debug.Log($"⏭️⚡ SKIPPING {debugName} (part of PowerUpUIController)");
                #endif
                return;
            }
            
            // Check for PowerUpSystem in parents (car-based UI)
            PowerUpSystem powerUpSystem = obj.GetComponentInParent<PowerUpSystem>();
            if (powerUpSystem != null)
            {
                #if UNITY_EDITOR
                Debug.Log($"⏭️⚡ SKIPPING {debugName} (part of PowerUpSystem on car)");
                #endif
                return;
            }
            
            // Check if on a car (world space power-up UI)
            CarController car = obj.GetComponentInParent<CarController>();
            if (car != null)
            {
                Canvas canvas = obj.GetComponentInParent<Canvas>();
                if (canvas != null && canvas.renderMode == RenderMode.WorldSpace)
                {
                    #if UNITY_EDITOR
                    Debug.Log($"⏭️🚗 SKIPPING {debugName} (on car in world space)");
                    #endif
                    return;
                }
            }
        }
        
        // Check if parent already has CanvasGroup
        Transform current = obj.transform;
        while (current != null)
        {
            CanvasGroup existingCG = current.GetComponent<CanvasGroup>();
            if (existingCG != null)
            {
                if (!allUICanvasGroups.Contains(existingCG) && existingCG != toggleButtonCanvasGroup)
                {
                    allUICanvasGroups.Add(existingCG);
                    #if UNITY_EDITOR
                    Debug.Log($"✅ {debugName}");
                    #endif
                }
                return;
            }
            current = current.parent;
        }
        
        // No CanvasGroup found, add to root
        CanvasGroup cg = obj.transform.root.GetComponent<CanvasGroup>();
        if (cg == null)
        {
            cg = obj.transform.root.gameObject.AddComponent<CanvasGroup>();
        }
        
        if (!allUICanvasGroups.Contains(cg) && cg != toggleButtonCanvasGroup)
        {
            allUICanvasGroups.Add(cg);
            #if UNITY_EDITOR
            Debug.Log($"✅ {debugName}");
            #endif
        }
    }
    
    /// <summary>
    /// Toggle UI visibility
    /// </summary>
    public void ToggleUI()
    {
        isUIVisible = !isUIVisible;
        #if UNITY_EDITOR
        Debug.Log($"🎮 UI {(isUIVisible ? "SHOWING" : "HIDING")} - Pause will be {(isUIVisible ? "ENABLED" : "DISABLED")}");
        #endif
        UpdateToggleButtonIcon();
    }
    
    /// <summary>
    /// Force show all UI (called on race end)
    /// </summary>
    public void ForceShowAllUI()
    {
        if (!isUIVisible)
        {
            isUIVisible = true;
            #if UNITY_EDITOR
            Debug.Log("🎮 FORCE SHOWING ALL UI (Race End)");
            #endif
            UpdateToggleButtonIcon();
        }
        
        // IMMEDIATELY set all alpha to 1 (don't wait for lerp)
        foreach (CanvasGroup cg in allUICanvasGroups)
        {
            if (cg != null && cg != toggleButtonCanvasGroup)
            {
                cg.alpha = 1f;
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }
        }
    }
    
    /// <summary>
    /// Update eye icon
    /// </summary>
    private void UpdateToggleButtonIcon()
    {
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
    
    // Public methods
    public void ShowUI()
    {
        isUIVisible = true;
        UpdateToggleButtonIcon();
    }
    
    public void HideUI()
    {
        isUIVisible = false;
        UpdateToggleButtonIcon();
    }
    
    public bool IsUIVisible()
    {
        return isUIVisible;
    }
}
