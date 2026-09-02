using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;

/// <summary>
/// Rear-view mirror system for racing games with custom shape masking
/// Shows what's behind the car like a real mirror
/// SETUP INSTRUCTIONS:
/// 1. Attach this script to a parent GameObject (e.g., "RearViewMirror")
/// 2. Add Image component to this GameObject and assign your BackMirror sprite
/// 3. Add Mask component to this GameObject and check "Show Mask Graphic"
/// 4. Create a child RawImage GameObject under this parent
/// 5. Assign the child RawImage to "Mirror Display" field in inspector
/// 6. Optional: Create a sibling "Frame" GameObject for border decoration
/// </summary>
public class RearViewMirror : MonoBehaviour
{
    [Header("Mirror Settings")]
    [Tooltip("The child RawImage that will display the mirror view")]
    [SerializeField] private RawImage mirrorDisplay;
    
    [Tooltip("Mirror frame/border GameObject (optional - will toggle with mirror)")]
    [SerializeField] private GameObject mirrorFrame;
    
    [Tooltip("Resolution of mirror texture")]
    [SerializeField] private int textureWidth = 512;
    [SerializeField] private int textureHeight = 256;
    
    [Tooltip("Field of view for mirror camera")]
    [SerializeField] private float mirrorFOV = 60f;
    
    [Header("Camera Settings")]
    [Tooltip("The player car to attach mirror to (auto-detected if not set)")]
    [SerializeField] private Transform playerCar;
    
    [Tooltip("Camera position offset relative to car")]
    [SerializeField] private Vector3 cameraOffset = new Vector3(0, 1.5f, -2f);
    
    [SerializeField] private float cameraDistance = 10f;
    
    [Header("Quality Settings")]
    [Tooltip("Enable/Disable mirror initially (default: OFF)")]
    [SerializeField] private bool enableMirror = false;
    
    [Header("Layer Exclusions")]
    [Tooltip("Exclude minimap layer from mirror rendering (auto-detected if not set)")]
    [SerializeField] private LayerMask minimapLayerToExclude;
    
    [Tooltip("Mirror update rate (lower = better performance)")]
    [SerializeField] private int targetFrameRate = 30;
    
    [Header("Mobile Optimization")]
    [SerializeField] private bool enableOnMobile = false; // Disable by default on mobile
    [SerializeField] private int mobileTextureWidth = 256;  // Half resolution
    [SerializeField] private int mobileTextureHeight = 128;
    [SerializeField] private int mobileTargetFrameRate = 15; // Reduce to 15 FPS
    
    // Internal
    private Camera mirrorCamera;
    private RenderTexture mirrorTexture;
    private GameObject mirrorCameraObject;
    private float frameTimer = 0f;
    private float frameInterval;

    private void Start()
    {
#if UNITY_ANDROID || UNITY_IOS
        // Mobile optimization
        if (!enableOnMobile)
        {
            Debug.Log("[RearViewMirror] Disabled on mobile for performance");
            gameObject.SetActive(false);
            return;
        }
        
        // Use mobile-optimized settings
        textureWidth = mobileTextureWidth;
        textureHeight = mobileTextureHeight;
        targetFrameRate = mobileTargetFrameRate;
        Debug.Log($"[RearViewMirror] Using mobile settings: {textureWidth}x{textureHeight} @ {targetFrameRate}fps");
#endif
        
        frameInterval = 1f / targetFrameRate;
        
        // Ensure entire UI hierarchy is on UI layer
        SetUILayer(this.gameObject);
        
        // Validate setup before proceeding
        if (!ValidateSetup())
        {
            Debug.LogError("[RearViewMirror] Setup validation failed! Check inspector setup.");
            return;
        }
        
        // Delay finding player in multiplayer
        Invoke(nameof(DelayedSetup), 0.5f);
        
        // Set initial mirror state (OFF by default)
        SetMirrorVisibility(enableMirror);
    }
    
    /// <summary>
    /// Validate that the mirror is set up correctly in the inspector
    /// </summary>
    private bool ValidateSetup()
    {
        bool isValid = true;
        
        if (mirrorDisplay == null)
        {
            Debug.LogError("[RearViewMirror] ✗ Mirror Display (RawImage) is not assigned!");
            isValid = false;
        }
        
        // Check if this GameObject has Image component for masking
        Image maskImage = GetComponent<Image>();
        if (maskImage == null)
        {
            Debug.LogWarning("[RearViewMirror] ⚠ No Image component found. Add Image component and assign BackMirror sprite for masking.");
        }
        else if (maskImage.sprite == null)
        {
            Debug.LogWarning("[RearViewMirror] ⚠ Image component has no sprite. Assign BackMirror sprite for proper masking.");
        }
        
        // Check if this GameObject has Mask component
        Mask mask = GetComponent<Mask>();
        if (mask == null)
        {
            Debug.LogWarning("[RearViewMirror] ⚠ No Mask component found. Add Mask component for shape masking.");
        }
        
        // Check if RawImage is a child of this GameObject
        if (mirrorDisplay != null && mirrorDisplay.transform.parent != this.transform)
        {
            Debug.LogWarning("[RearViewMirror] ⚠ RawImage should be a child of this GameObject for masking to work!");
        }
        
        return isValid;
    }
    
    /// <summary>
    /// Ensure GameObject and all parents are on UI layer
    /// </summary>
    private void SetUILayer(GameObject obj)
    {
        int uiLayer = LayerMask.NameToLayer("UI");
        
        // Set this object to UI layer
        if (obj.layer != uiLayer)
        {
            obj.layer = uiLayer;
            Debug.Log($"[RearViewMirror] Set {obj.name} to UI layer");
        }
        
        // Also set all parents to UI layer (Canvas, etc.)
        Transform parent = obj.transform.parent;
        while (parent != null)
        {
            if (parent.gameObject.layer != uiLayer)
            {
                parent.gameObject.layer = uiLayer;
                Debug.Log($"[RearViewMirror] Set parent {parent.name} to UI layer");
            }
            parent = parent.parent;
        }
    }

    private void DelayedSetup()
    {
        // Find player car if not assigned
        if (playerCar == null)
        {
            FindPlayerCar();
        }

        if (playerCar != null && enableMirror)
        {
            SetupMirrorCamera();
            SetupMirrorDisplay();
            Debug.Log("[RearViewMirror] Mirror setup complete for: " + playerCar.name);
        }
        else
        {
            Debug.LogWarning("[RearViewMirror] Player car not found! Retrying...");
            Invoke(nameof(DelayedSetup), 1f);
        }
    }

    [Header("Keyboard Toggle (Windows/Standalone)")]
    [Tooltip("Press this key during race to toggle the rear-view mirror.")]
    [SerializeField] private KeyCode toggleKey = KeyCode.B;

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            ToggleMirror(!enableMirror);
        }
    }

    private void LateUpdate()
    {
        if (!enableMirror || mirrorCamera == null || playerCar == null) return;

        // Update camera position to follow car
        UpdateCameraPosition();
        
        // EXTRA: Ensure RawImage stays stretched (in case something modifies it)
        if (Time.frameCount % 60 == 0) // Check every 60 frames
        {
            EnsureRawImageStretched();
        }

        // Control update frequency for performance
        frameTimer += Time.deltaTime;
        if (frameTimer >= frameInterval)
        {
            frameTimer = 0f;
            mirrorCamera.enabled = true;
        }
        else
        {
            mirrorCamera.enabled = false;
        }
    }
    
    /// <summary>
    /// Ensure RawImage maintains stretched layout
    /// </summary>
    private void EnsureRawImageStretched()
    {
        if (mirrorDisplay == null) return;
        
        RectTransform rectTransform = mirrorDisplay.GetComponent<RectTransform>();
        if (rectTransform == null) return;
        
        // Check if ANY offset is not zero (means it's not fully stretched)
        bool needsRestretch = rectTransform.offsetMin.x != 0 || rectTransform.offsetMin.y != 0 || 
                              rectTransform.offsetMax.x != 0 || rectTransform.offsetMax.y != 0 ||
                              rectTransform.sizeDelta != Vector2.zero;
        
        if (needsRestretch)
        {
            Debug.LogWarning($"[RearViewMirror] RawImage lost stretch! offsetMin={rectTransform.offsetMin}, offsetMax={rectTransform.offsetMax}, sizeDelta={rectTransform.sizeDelta} - Fixing now...");
            SetRawImageStretchToFill();
        }
    }

    /// <summary>
    /// Find the player's car in the scene
    /// </summary>
    private void FindPlayerCar()
    {
        Debug.Log("[RearViewMirror] Searching for player car...");

        // Method 1: Find local player with PhotonView (MULTIPLAYER)
        if (PhotonNetwork.IsConnected)
        {
            CarController[] allCars = FindObjectsOfType<CarController>();
            Debug.Log($"[RearViewMirror] Found {allCars.Length} cars in scene");
            
            foreach (CarController car in allCars)
            {
                PhotonView pv = car.GetComponent<PhotonView>();
                if (pv != null)
                {
                    Debug.Log($"[RearViewMirror] Car: {car.name}, IsMine: {pv.IsMine}, ViewID: {pv.ViewID}");
                    
                    if (pv.IsMine)
                    {
                        playerCar = car.transform;
                        Debug.Log("[RearViewMirror] ✓ Found LOCAL player car (multiplayer): " + playerCar.name);
                        return;
                    }
                }
            }
        }

        // Method 2: Try GameController (SINGLEPLAYER)
        if (GameController.Instance != null && GameController.PlayerCar != null)
        {
            playerCar = GameController.PlayerCar.transform;
            Debug.Log("[RearViewMirror] ✓ Found player from GameController: " + playerCar.name);
            return;
        }

        // Method 3: Try to find by tag
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null)
        {
            playerCar = playerObject.transform;
            Debug.Log("[RearViewMirror] ✓ Found player by tag: " + playerCar.name);
            return;
        }

        Debug.LogWarning("[RearViewMirror] ✗ Player car not found!");
    }

    /// <summary>
    /// Setup the rear-view camera
    /// </summary>
    private void SetupMirrorCamera()
    {
        // Get frame size if possible for proper aspect ratio
        if (mirrorDisplay != null)
        {
            RectTransform rectTransform = mirrorDisplay.GetComponent<RectTransform>();
            if (rectTransform != null)
            {
                // Match texture size to frame aspect ratio
                float frameWidth = rectTransform.rect.width;
                float frameHeight = rectTransform.rect.height;
                
                if (frameWidth > 0 && frameHeight > 0)
                {
                    float aspectRatio = frameWidth / frameHeight;
                    textureHeight = 256; // Fixed height
                    textureWidth = Mathf.RoundToInt(textureHeight * aspectRatio);
                    Debug.Log($"[RearViewMirror] Adjusted texture size: {textureWidth}x{textureHeight} for aspect {aspectRatio:F2}");
                }
            }
        }
        
        // Create render texture with mobile-friendly settings
        RenderTextureFormat format = RenderTextureFormat.RGB565; // Mobile-friendly format
        
        #if UNITY_ANDROID || UNITY_IOS
        // For Android/iOS: Use lower quality but better compatibility
        mirrorTexture = new RenderTexture(textureWidth, textureHeight, 16, format);
        mirrorTexture.antiAliasing = 1; // Disable AA on mobile for performance
        Debug.Log("[RearViewMirror] Created mobile-optimized render texture");
        #else
        // For PC/Editor: Use higher quality
        mirrorTexture = new RenderTexture(textureWidth, textureHeight, 24);
        mirrorTexture.antiAliasing = 2;
        Debug.Log("[RearViewMirror] Created PC render texture");
        #endif
        
        mirrorTexture.name = "RearViewMirrorTexture";
        mirrorTexture.filterMode = FilterMode.Bilinear;
        mirrorTexture.wrapMode = TextureWrapMode.Clamp;

        // Create camera object
        mirrorCameraObject = new GameObject("RearViewMirrorCamera");
        mirrorCameraObject.transform.SetParent(playerCar);
        
        // Add camera component
        mirrorCamera = mirrorCameraObject.AddComponent<Camera>();
        mirrorCamera.targetTexture = mirrorTexture;
        mirrorCamera.fieldOfView = mirrorFOV;
        mirrorCamera.depth = -10; // Render before main camera
        
        // Set camera rect to full texture (no cropping)
        mirrorCamera.rect = new Rect(0, 0, 1, 1);
        
        // Mobile-specific camera settings
        #if UNITY_ANDROID || UNITY_IOS
        mirrorCamera.allowHDR = false;
        mirrorCamera.allowMSAA = false;
        mirrorCamera.allowDynamicResolution = false;
        #endif
        
        // IMPORTANT: Exclude UI and Minimap layers to prevent mirror frame and waypoints from appearing
        // This fixes issues where mirror frame and minimap waypoints appear inside the mirror
        int uiLayer = LayerMask.NameToLayer("UI");
        int minimapLayer = DetectMinimapLayer();
        
        // Start with all layers visible
        mirrorCamera.cullingMask = ~0;
        
        // Exclude UI layer
        mirrorCamera.cullingMask &= ~(1 << uiLayer);
        
        // Exclude minimap layer if found
        if (minimapLayer != -1)
        {
            mirrorCamera.cullingMask &= ~(1 << minimapLayer);
            Debug.Log($"[RearViewMirror] Excluded minimap layer {minimapLayer} from mirror camera");
        }
        
        // SKYBOX FIX: Change clear flags to render skybox
        mirrorCamera.clearFlags = CameraClearFlags.Skybox; // Render skybox instead of solid color
        
        // Copy main camera settings for consistent look
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            mirrorCamera.farClipPlane = mainCamera.farClipPlane;
            mirrorCamera.nearClipPlane = mainCamera.nearClipPlane;
            
            // Copy skybox material
            Skybox mainSkybox = mainCamera.GetComponent<Skybox>();
            if (mainSkybox != null && mainSkybox.material != null)
            {
                Skybox mirrorSkybox = mirrorCameraObject.AddComponent<Skybox>();
                mirrorSkybox.material = mainSkybox.material;
            }
        }
        
        mirrorCamera.enabled = false; // We'll enable it manually for performance

        Debug.Log("[RearViewMirror] Mirror camera created with skybox");
    }

    /// <summary>
    /// Setup the UI display for the mirror
    /// </summary>
    private void SetupMirrorDisplay()
    {
        if (mirrorDisplay == null || mirrorTexture == null)
        {
            Debug.LogError("[RearViewMirror] Cannot setup display - RawImage or texture is null!");
            return;
        }
        
        // FIRST: Ensure RawImage is properly stretched to parent
        SetRawImageStretchToFill();
        
        // THEN: Assign texture and settings
        mirrorDisplay.texture = mirrorTexture;
        
        // Flip horizontally to act like a real mirror
        mirrorDisplay.uvRect = new Rect(1, 0, -1, 1);
        
        // IMPORTANT: Ensure RawImage is fully visible (not transparent)
        Color rawImageColor = mirrorDisplay.color;
        rawImageColor.a = 1f; // Fully opaque
        mirrorDisplay.color = rawImageColor;
        
        // CRITICAL: Ensure RawImage material doesn't bypass masking
        if (mirrorDisplay.material != null && mirrorDisplay.material.shader.name != "UI/Default")
        {
            Debug.LogWarning("[RearViewMirror] Custom material detected. Switching to UI/Default for proper masking.");
            mirrorDisplay.material = null; // Use default UI material
        }
        
        Debug.Log($"[RearViewMirror] RawImage color: {mirrorDisplay.color}, Texture: {mirrorDisplay.texture != null}");
        
        // Verify masking components
        VerifyMaskingSetup();
        
        Debug.Log("[RearViewMirror] ✓ Mirror display setup complete!");
    }
    
    /// <summary>
    /// Force RawImage to stretch and fill parent completely
    /// </summary>
    private void SetRawImageStretchToFill()
    {
        RectTransform rectTransform = mirrorDisplay.GetComponent<RectTransform>();
        if (rectTransform == null)
        {
            Debug.LogError("[RearViewMirror] RawImage has no RectTransform!");
            return;
        }
        
        // CRITICAL: Set anchors first to stretch mode
        rectTransform.anchorMin = new Vector2(0, 0);
        rectTransform.anchorMax = new Vector2(1, 1);
        
        // IMPORTANT: Reset pivot to center
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        
        // Reset position/rotation/scale
        rectTransform.localPosition = Vector3.zero;
        rectTransform.localRotation = Quaternion.identity;
        rectTransform.localScale = Vector3.one;
        
        // CRITICAL: Set sizeDelta to zero (for stretched anchors)
        rectTransform.sizeDelta = Vector2.zero;
        
        // CRITICAL: Force offsets to zero explicitly
        rectTransform.anchoredPosition = Vector2.zero;
        rectTransform.offsetMin = new Vector2(0, 0);  // Left, Bottom
        rectTransform.offsetMax = new Vector2(0, 0);  // Right, Top
        
        // Force immediate layout update
        LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
        Canvas.ForceUpdateCanvases();
        
        Debug.Log($"[RearViewMirror] RawImage FORCED to stretch: offsetMin={rectTransform.offsetMin}, offsetMax={rectTransform.offsetMax}, sizeDelta={rectTransform.sizeDelta}");
    }
    
    /// <summary>
    /// Verify that masking is properly set up and configure mask appearance
    /// </summary>
    private void VerifyMaskingSetup()
    {
        Image maskImage = GetComponent<Image>();
        Mask maskComponent = GetComponent<Mask>();
        
        if (maskImage != null && maskImage.sprite != null)
        {
            // Set mask image to NEARLY invisible (0.01 alpha)
            // Can't be fully transparent (0) or masking won't work in Unity
            Color maskColor = maskImage.color;
            maskColor.a = 0.01f; // Almost invisible but masking still works
            maskImage.color = maskColor;
            
            Debug.Log($"[RearViewMirror] ✓ Mask Image set to nearly transparent (alpha=0.01): {maskImage.sprite.name}");
        }
        
        if (maskComponent != null)
        {
            // IMPORTANT: showMaskGraphic must be TRUE for masking to work properly
            // Even with low alpha, this ensures the mask shape is used
            maskComponent.showMaskGraphic = true;
            
            Debug.Log($"[RearViewMirror] ✓ Mask component configured (showMaskGraphic=true)");
        }
        
        if (maskImage == null || maskComponent == null)
        {
            Debug.LogWarning("[RearViewMirror] ⚠ Masking not properly configured. Add Image + Mask components to this GameObject.");
        }
        
        // Verify RawImage is visible
        if (mirrorDisplay != null)
        {
            Debug.Log($"[RearViewMirror] RawImage visible: {mirrorDisplay.enabled}, Alpha: {mirrorDisplay.color.a}");
        }
    }



    /// <summary>
    /// Update camera position to look behind the car
    /// </summary>
    private void UpdateCameraPosition()
    {
        // Position camera behind the car
        Vector3 localOffset = playerCar.TransformPoint(cameraOffset);
        mirrorCameraObject.transform.position = localOffset;

        // Look backwards (opposite of car's forward direction)
        Vector3 lookDirection = -playerCar.forward;
        mirrorCameraObject.transform.rotation = Quaternion.LookRotation(lookDirection, playerCar.up);
    }

    /// <summary>
    /// Toggle mirror on/off (includes frame)
    /// </summary>
    public void ToggleMirror(bool enabled)
    {
        enableMirror = enabled;
        
        // Refresh culling mask when toggling to ensure minimap layer is excluded
        if (mirrorCamera != null)
        {
            RefreshCullingMask();
        }
        
        SetMirrorVisibility(enabled);
    }
    
    /// <summary>
    /// Set mirror and frame visibility
    /// </summary>
    private void SetMirrorVisibility(bool visible)
    {
        // Toggle mirror display
        if (mirrorDisplay != null)
        {
            mirrorDisplay.gameObject.SetActive(visible);
        }

        // Toggle mirror camera
        if (mirrorCamera != null)
        {
            mirrorCamera.enabled = visible;
            
            // Refresh culling mask when enabling to ensure layers are properly excluded
            if (visible)
            {
                RefreshCullingMask();
            }
        }
        
        // Toggle mirror frame (border)
        if (mirrorFrame != null)
        {
            mirrorFrame.SetActive(visible);
        }
        
        Debug.Log($"[RearViewMirror] Mirror {(visible ? "Enabled" : "Disabled")}");
    }

    /// <summary>
    /// Set mirror quality (resolution)
    /// </summary>
    public void SetMirrorQuality(int width, int height)
    {
        textureWidth = width;
        textureHeight = height;

        // Recreate render texture with new resolution
        if (mirrorTexture != null)
        {
            mirrorTexture.Release();
            Destroy(mirrorTexture);
        }

        mirrorTexture = new RenderTexture(textureWidth, textureHeight, 16);
        
        if (mirrorCamera != null)
        {
            mirrorCamera.targetTexture = mirrorTexture;
        }

        if (mirrorDisplay != null)
        {
            mirrorDisplay.texture = mirrorTexture;
        }
    }

    /// <summary>
    /// Set mirror update rate (FPS)
    /// </summary>
    public void SetMirrorFPS(int fps)
    {
        targetFrameRate = Mathf.Clamp(fps, 10, 60);
        frameInterval = 1f / targetFrameRate;
    }

    /// <summary>
    /// Manually set player car
    /// </summary>
    public void SetPlayerCar(Transform car)
    {
        playerCar = car;
        
        if (mirrorCameraObject != null)
        {
            mirrorCameraObject.transform.SetParent(playerCar);
        }
    }

    private void OnDestroy()
    {
        // Cleanup
        if (mirrorTexture != null)
        {
            mirrorTexture.Release();
            Destroy(mirrorTexture);
        }

        if (mirrorCameraObject != null)
        {
            Destroy(mirrorCameraObject);
        }
    }

    /// <summary>
    /// Detect minimap layer from scene (checks for MinimapSystem or by layer name)
    /// </summary>
    private int DetectMinimapLayer()
    {
        // First try to find by common layer names
        int layer = LayerMask.NameToLayer("Minimap");
        if (layer != -1)
        {
            Debug.Log($"[RearViewMirror] Found minimap layer by name: {layer}");
            return layer;
        }
        
        layer = LayerMask.NameToLayer("MiniMap");
        if (layer != -1)
        {
            Debug.Log($"[RearViewMirror] Found minimap layer by name: {layer}");
            return layer;
        }
        
        // Try to get from MinimapSystem component
        MinimapSystem minimapSystem = FindObjectOfType<MinimapSystem>();
        if (minimapSystem != null)
        {
            // Use reflection to get the private minimapLayer field
            var field = typeof(MinimapSystem).GetField("minimapLayer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null)
            {
                LayerMask minimapLayerMask = (LayerMask)field.GetValue(minimapSystem);
                layer = LayerFromMask(minimapLayerMask);
                Debug.Log($"[RearViewMirror] Found minimap layer from MinimapSystem: {layer}");
                return layer;
            }
        }
        
        Debug.LogWarning("[RearViewMirror] Could not detect minimap layer - waypoints may appear in mirror");
        return -1;
    }
    
    /// <summary>
    /// Convert LayerMask to layer index
    /// </summary>
    private int LayerFromMask(LayerMask mask)
    {
        int layerNumber = 0;
        int layer = mask.value;
        while (layer > 1)
        {
            layer = layer >> 1;
            layerNumber++;
        }
        return layerNumber;
    }
    
    /// <summary>
    /// Refresh the culling mask to exclude UI and minimap layers
    /// Call this when toggling the mirror or when layers change
    /// </summary>
    private void RefreshCullingMask()
    {
        if (mirrorCamera == null) return;
        
        // Start with all layers visible
        mirrorCamera.cullingMask = ~0;
        
        // Exclude UI layer
        int uiLayer = LayerMask.NameToLayer("UI");
        mirrorCamera.cullingMask &= ~(1 << uiLayer);
        
        // Exclude minimap layer
        int minimapLayer = DetectMinimapLayer();
        if (minimapLayer != -1)
        {
            mirrorCamera.cullingMask &= ~(1 << minimapLayer);
        }
        
        Debug.Log($"[RearViewMirror] Culling mask refreshed. Excluded layers: UI={uiLayer}, Minimap={minimapLayer}");
    }

    // Public getters
    public bool IsMirrorEnabled() => enableMirror;
    public Camera GetMirrorCamera() => mirrorCamera;
}
