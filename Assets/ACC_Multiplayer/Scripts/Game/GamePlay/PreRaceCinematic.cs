using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Pre-race cinematic controller with 3 customizable camera shots
/// Uses a separate cinematic camera for pre-race sequence
/// </summary>
public class PreRaceCinematic : MonoBehaviour
{
    [Header("Skip Button")]
    [Tooltip("UI Button to skip the cinematic (optional)")]
    [SerializeField] private Button skipButton;
    
    [Tooltip("Show skip button during cinematic")]
    [SerializeField] private bool showSkipButton = true;
    
    [Header("Camera Reference")]
    [Tooltip("Cinematic camera (will be auto-found if not set)")]
    [SerializeField] private Camera cinematicCamera;
    
    [Header("Audio Settings")]
    [Tooltip("Background audio source to play during cinematic (optional)")]
    [SerializeField] private AudioSource backgroundAudioSource;
    
    [Tooltip("Start background audio with cinematic")]
    [SerializeField] private bool playBackgroundAudio = true;
    
    [Header("UI Settings")]
    [Tooltip("Hide UI/Regime scene during cinematic")]
    [SerializeField] private bool hideUIDuringCinematic = true;
    
    [Tooltip("Fade in UI during countdown cinematic")]
    [SerializeField] private bool fadeInUIDuringCountdown = true;
    
    [Tooltip("UI fade-in duration (seconds)")]
    [SerializeField] private float uiFadeDuration = 2.0f;
    
    [Tooltip("Name of the regime scene to hide (leave empty to auto-detect)")]
    [SerializeField] private string regimeSceneName = "";
    
    [Header("Cinematic Settings")]
    [Tooltip("Enable auto-play on Start")]
    [SerializeField] private bool autoPlay = false;
    
    [Header("Shot 1 Settings")]
    [Tooltip("Enable Shot 1")]
    [SerializeField] private bool shot1Enabled = true;
    
    [Tooltip("Duration of Shot 1 in seconds")]
    [SerializeField] private float shot1Duration = 4f;
    
    [Tooltip("START Position for Shot 1")]
    [SerializeField] private Vector3 shot1StartPosition = new Vector3(0, 2, -5);
    
    [Tooltip("START Rotation for Shot 1 (Euler angles)")]
    [SerializeField] private Vector3 shot1StartRotation = Vector3.zero;
    
    [Tooltip("END Position for Shot 1")]
    [SerializeField] private Vector3 shot1EndPosition = new Vector3(0, 2, -3);
    
    [Tooltip("END Rotation for Shot 1 (Euler angles)")]
    [SerializeField] private Vector3 shot1EndRotation = Vector3.zero;
    
    [Header("Shot 2 Settings")]
    [Tooltip("Enable Shot 2")]
    [SerializeField] private bool shot2Enabled = true;
    
    [Tooltip("Duration of Shot 2 in seconds")]
    [SerializeField] private float shot2Duration = 4f;
    
    [Tooltip("START Position for Shot 2")]
    [SerializeField] private Vector3 shot2StartPosition = new Vector3(5, 1.5f, 0);
    
    [Tooltip("START Rotation for Shot 2 (Euler angles)")]
    [SerializeField] private Vector3 shot2StartRotation = new Vector3(0, -90, 0);
    
    [Tooltip("END Position for Shot 2")]
    [SerializeField] private Vector3 shot2EndPosition = new Vector3(3, 1.5f, 0);
    
    [Tooltip("END Rotation for Shot 2 (Euler angles)")]
    [SerializeField] private Vector3 shot2EndRotation = new Vector3(0, -90, 0);
    
    [Header("Shot 3 Settings")]
    [Tooltip("Enable Shot 3")]
    [SerializeField] private bool shot3Enabled = true;
    
    [Tooltip("Duration of Shot 3 in seconds")]
    [SerializeField] private float shot3Duration = 4f;
    
    [Tooltip("START Position for Shot 3")]
    [SerializeField] private Vector3 shot3StartPosition = new Vector3(-3, 3, 2);
    
    [Tooltip("START Rotation for Shot 3 (Euler angles)")]
    [SerializeField] private Vector3 shot3StartRotation = new Vector3(15, 45, 0);
    
    [Tooltip("END Position for Shot 3")]
    [SerializeField] private Vector3 shot3EndPosition = new Vector3(-5, 4, 5);
    
    [Tooltip("END Rotation for Shot 3 (Euler angles)")]
    [SerializeField] private Vector3 shot3EndRotation = new Vector3(20, 45, 0);
    
    [Header("=== COUNTDOWN SHOTS (3-2-1) ===")]
    [Header("Countdown Camera Settings")]
    [Tooltip("Use car-relative positioning for countdown shots (camera follows player car)")]
    [SerializeField] private bool useCarRelativePositioning = true;
    
    [Tooltip("Make camera always look at the player car during countdown")]
    [SerializeField] private bool lookAtPlayerCar = true;
    
    [Tooltip("Offset from car center when looking at it (useful for looking at cockpit vs wheels)")]
    [SerializeField] private Vector3 carLookAtOffset = new Vector3(0, 0.5f, 0);
    
    [Header("Shot 4 Settings (Countdown: 3) - BACK VIEW LEFT TO RIGHT")]
    [Tooltip("Enable Shot 4 (plays during '3' countdown)")]
    [SerializeField] private bool shot4Enabled = true;
    
    [Tooltip("Duration of Shot 4 in seconds (recommended: 1.0 to sync with countdown)")]
    [SerializeField] private float shot4Duration = 1f;
    
    [Tooltip("START Position for Shot 4 (car-relative: x=left/right, y=up/down, z=forward/back)")]
    [SerializeField] private Vector3 shot4StartPosition = new Vector3(-2.5f, 1.5f, -3);
    
    [Tooltip("START Rotation for Shot 4 (Euler angles) - ignored if lookAtPlayerCar is enabled")]
    [SerializeField] private Vector3 shot4StartRotation = new Vector3(0, 30, 0);
    
    [Tooltip("END Position for Shot 4 (car-relative: x=left/right, y=up/down, z=forward/back)")]
    [SerializeField] private Vector3 shot4EndPosition = new Vector3(2.5f, 1.5f, -3);
    
    [Tooltip("END Rotation for Shot 4 (Euler angles) - ignored if lookAtPlayerCar is enabled")]
    [SerializeField] private Vector3 shot4EndRotation = new Vector3(0, 35, 0);
    
    [Header("Shot 5 Settings (Countdown: 2) - SIDE VIEW MOVING FORWARD")]
    [Tooltip("Enable Shot 5 (plays during '2' countdown)")]
    [SerializeField] private bool shot5Enabled = true;
    
    [Tooltip("Duration of Shot 5 in seconds (recommended: 1.0 to sync with countdown)")]
    [SerializeField] private float shot5Duration = 1f;
    
    [Tooltip("START Position for Shot 5 (car-relative: x=left/right, y=up/down, z=forward/back)")]
    [SerializeField] private Vector3 shot5StartPosition = new Vector3(-3.5f, 1.2f, 0);
    
    [Tooltip("START Rotation for Shot 5 (Euler angles) - ignored if lookAtPlayerCar is enabled")]
    [SerializeField] private Vector3 shot5StartRotation = new Vector3(5, -45, 0);
    
    [Tooltip("END Position for Shot 5 (car-relative: x=left/right, y=up/down, z=forward/back)")]
    [SerializeField] private Vector3 shot5EndPosition = new Vector3(-3.5f, 1.2f, 3);
    
    [Tooltip("END Rotation for Shot 5 (Euler angles) - ignored if lookAtPlayerCar is enabled")]
    [SerializeField] private Vector3 shot5EndRotation = new Vector3(5, -50, 0);
    
    [Header("Shot 6 Settings (Countdown: 1) - FRONT VIEW LEFT TO RIGHT")]
    [Tooltip("Enable Shot 6 (plays during '1' countdown)")]
    [SerializeField] private bool shot6Enabled = true;
    
    [Tooltip("Duration of Shot 6 in seconds (recommended: 1.0 to sync with countdown)")]
    [SerializeField] private float shot6Duration = 1f;
    
    [Tooltip("START Position for Shot 6 (car-relative: x=left/right, y=up/down, z=forward/back)")]
    [SerializeField] private Vector3 shot6StartPosition = new Vector3(-2f, 1f, 2.5f);
    
    [Tooltip("START Rotation for Shot 6 (Euler angles) - ignored if lookAtPlayerCar is enabled")]
    [SerializeField] private Vector3 shot6StartRotation = new Vector3(5, 0, 0);
    
    [Tooltip("END Position for Shot 6 (car-relative: x=left/right, y=up/down, z=forward/back)")]
    [SerializeField] private Vector3 shot6EndPosition = new Vector3(2f, 1f, 2.5f);
    
    [Tooltip("END Rotation for Shot 6 (Euler angles) - ignored if lookAtPlayerCar is enabled")]
    [SerializeField] private Vector3 shot6EndRotation = new Vector3(10, 0, 0);
    
    [Header("Transition Settings")]
    [Tooltip("Smooth transition between shots (false = instant cut)")]
    [SerializeField] private bool smoothTransition = false;
    
    [Tooltip("Transition time between shots")]
    [SerializeField] private float transitionTime = 0.2f;
    
    [Header("=== MOBILE OPTIMIZATION ===")]
    [Tooltip("Disable heavy effects on mobile (motion blur, depth of field)")]
    [SerializeField] private bool optimizeForMobile = true;
    
    [Tooltip("Use Quaternion.Lerp instead of Slerp for faster mobile performance")]
    [SerializeField] private bool useFastRotationInterpolation = true;
    
    [Header("Camera Settings")]
    [Tooltip("Field of view for cinematic camera")]
    [SerializeField] private float fieldOfView = 60f;
    
    [Header("Cinematic Camera Effects")]
    [Tooltip("Enable depth of field effect (requires Post Processing)")]
    [SerializeField] private bool useDepthOfField = false;
    
    [Tooltip("Enable motion blur effect (requires Post Processing)")]
    [SerializeField] private bool useMotionBlur = false;
    
    [Tooltip("Smooth camera movement (ease in/out)")]
    [SerializeField] private bool useSmoothMovement = true;
    
    [Tooltip("Animation curve for smooth camera movement")]
    [SerializeField] private AnimationCurve movementCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    
    // Private state
    private bool isCinematicPlaying = false;
    private bool isCountdownCinematic = false; // Flag to distinguish countdown vs pre-race cinematic
    private int currentShotIndex = 0;
    private float currentShotTimer = 0f;
    private Vector3 transitionStartPosition;
    private Quaternion transitionStartRotation;
    private Camera mainGameCamera;
    private CameraController cameraController;
    private GameObject uiGameObject;
    private List<GameObject> mobileControlObjects = new List<GameObject>();
    private CarController playerCar; // Reference to player car for car-relative positioning
    private CanvasGroup uiCanvasGroup; // For fading UI in/out
    private bool isFadingUI = false;
    
    // Cached components for mobile optimization
    private MinimapSystem cachedMinimapSystem;
    private PowerUpUIController[] cachedPowerupControllers;
    private bool componentsCached = false;
    
    // Public property to check if cinematic is playing
    public bool IsCinematicPlaying => isCinematicPlaying;
    public bool IsCountdownCinematic => isCountdownCinematic;

    private void OnEnable()
    {
        if (backgroundAudioSource != null)
        {
            GameOptions.RegisterMusicSource(backgroundAudioSource);
        }
    }

    private void OnDisable()
    {
        if (backgroundAudioSource != null)
        {
            GameOptions.UnregisterMusicSource(backgroundAudioSource);
        }
    }
    
    private void Start()
    {
        // MOBILE OPTIMIZATION: Disable heavy effects on mobile
        if (optimizeForMobile)
        {
            useDepthOfField = false;
            useMotionBlur = false;
            useSmoothMovement = true; // Keep smooth movement for quality but disable post-processing
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] Mobile optimization enabled - Heavy effects disabled");
#endif
        }
        
        // IMPORTANT: FORCE UI to be hidden during cinematic for clean visual experience
        // This prevents speedometer, minimap, and other UI from showing during cinematic
        // Override inspector value to ensure this is ALWAYS true
        if (!hideUIDuringCinematic)
        {
#if UNITY_EDITOR
            Debug.LogWarning("[PreRaceCinematic] WARNING: hideUIDuringCinematic was disabled in Inspector! FORCING it to TRUE for clean cinematics.");
#endif
            hideUIDuringCinematic = true; // Force enable
        }
        
        // Ensure fade-in is enabled for smooth countdown UI appearance
        if (!fadeInUIDuringCountdown)
        {
#if UNITY_EDITOR
            Debug.LogWarning("[PreRaceCinematic] WARNING: fadeInUIDuringCountdown was disabled in Inspector! FORCING it to TRUE for smooth countdown UI.");
#endif
            fadeInUIDuringCountdown = true; // Force enable for countdown fade-in
        }
        
#if UNITY_EDITOR
        Debug.Log($"[PreRaceCinematic] ✓ UI Settings - Hide During Cinematic: {hideUIDuringCinematic}, Fade During Countdown: {fadeInUIDuringCountdown}");
#endif
        
        // Find or setup cinematic camera
        if (cinematicCamera == null)
        {
            cinematicCamera = GetComponent<Camera>();
        }
        
        if (cinematicCamera == null)
        {
            cinematicCamera = GetComponentInChildren<Camera>();
        }
        
        if (cinematicCamera != null)
        {
            cinematicCamera.fieldOfView = fieldOfView;
            cinematicCamera.enabled = false; // Disabled by default
            
            // Remove AudioListener from cinematic camera if present
            AudioListener cinematicListener = cinematicCamera.GetComponent<AudioListener>();
            if (cinematicListener != null)
            {
                Destroy(cinematicListener);
#if UNITY_EDITOR
                Debug.Log("[PreRaceCinematic] Removed AudioListener from cinematic camera to avoid conflicts");
#endif
            }
        }
        else
        {
#if UNITY_EDITOR
            Debug.LogWarning("[PreRaceCinematic] No camera found! Please assign or add a Camera component.");
#endif
        }
        
        // Setup skip button
        if (skipButton != null)
        {
            skipButton.onClick.AddListener(OnSkipButtonClicked);
            skipButton.gameObject.SetActive(false); // Hidden by default
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] Skip button listener registered");
#endif
        }
        
        // Auto-play if enabled (ONLY in singleplayer - disabled in multiplayer to avoid sync issues)
        if (autoPlay && !WorldLoading.IsMultiplayer)
        {
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] AutoPlay enabled - Starting pre-race cinematic...");
#endif
            StartCinematic();
        }
        else if (!autoPlay)
        {
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] AutoPlay DISABLED - Cinematic will not start automatically. Enable 'Auto Play' in inspector or call StartCinematic() manually.");
#endif
        }
        else if (WorldLoading.IsMultiplayer)
        {
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] AutoPlay disabled in multiplayer mode");
#endif
        }
    }
    
    /// <summary>
    /// Start the cinematic sequence
    /// </summary>
    public void StartCinematic()
    {
#if UNITY_EDITOR
        Debug.Log("[PreRaceCinematic] ========== StartCinematic() CALLED ==========");
#endif
        
        // DISABLE cinematic in multiplayer to avoid sync issues
        if (WorldLoading.IsMultiplayer)
        {
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] Cinematic disabled in multiplayer mode to avoid timing issues");
#endif
            return;
        }
        
        if (isCinematicPlaying)
        {
#if UNITY_EDITOR
            Debug.LogWarning("[PreRaceCinematic] Cinematic is already playing!");
#endif
            return;
        }
        
        // Find cinematic camera if not set
        if (cinematicCamera == null)
        {
            cinematicCamera = GetComponent<Camera>();
            if (cinematicCamera == null)
            {
                cinematicCamera = GetComponentInChildren<Camera>();
            }
        }
        
        if (cinematicCamera == null)
        {
            Debug.LogError("[PreRaceCinematic] Cinematic camera not found!");
            isCinematicPlaying = false; // Ensure it's false if camera not found
            return;
        }
        
        // Set playing flag FIRST before any async operations
        isCinematicPlaying = true;
        
        // Find and disable main game camera
        if (CameraController.Instance != null)
        {
            cameraController = CameraController.Instance;
            mainGameCamera = cameraController.GetComponentInChildren<Camera>(true);
            
            if (mainGameCamera != null)
            {
                mainGameCamera.enabled = false;
#if UNITY_EDITOR
                Debug.Log("[PreRaceCinematic] Main game camera disabled");
#endif
            }
        }
        
        // Enable cinematic camera
        cinematicCamera.enabled = true;
        cinematicCamera.fieldOfView = fieldOfView;
        
        // Start background audio if configured
        if (playBackgroundAudio && backgroundAudioSource != null && !backgroundAudioSource.isPlaying)
        {
            backgroundAudioSource.Play();
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] Background audio started");
#endif
        }
        
        // Hide UI during cinematic
        if (hideUIDuringCinematic)
        {
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] hideUIDuringCinematic is TRUE - Starting HideRegimeScene() immediately (no delay - minimap will init after cinematic)");
#endif
            HideRegimeScene();
        }
        else
        {
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] hideUIDuringCinematic is FALSE - UI will remain visible during cinematic");
#endif
        }
        
        // Hide Android/Mobile controls during cinematic
        HideMobileControls();
        
        // Show skip button if enabled
        if (showSkipButton && skipButton != null)
        {
            skipButton.gameObject.SetActive(true);
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] Skip button shown");
#endif
        }
        
        // Start from first enabled shot
        currentShotIndex = GetFirstEnabledShotIndex();
        currentShotTimer = 0f;
        
        // Initialize first shot
        SetupShot(currentShotIndex);
        
#if UNITY_EDITOR
        Debug.Log($"[PreRaceCinematic] Cinematic started! Playing shot {currentShotIndex + 1}. IsCinematicPlaying = {isCinematicPlaying}");
#endif
    }
    
    /// <summary>
    /// Start countdown-synchronized cinematic (3 shots, 1 second each for 3-2-1 countdown)
    /// This should be called by GameController when countdown starts
    /// </summary>
    public void StartCountdownCinematic()
    {
        if (isCinematicPlaying)
        {
#if UNITY_EDITOR
            Debug.LogWarning("[PreRaceCinematic] Cinematic is already playing!");
#endif
            return;
        }
        
        // Find cinematic camera if not set
        if (cinematicCamera == null)
        {
            cinematicCamera = GetComponent<Camera>();
            if (cinematicCamera == null)
            {
                cinematicCamera = GetComponentInChildren<Camera>();
            }
        }
        
        if (cinematicCamera == null)
        {
            Debug.LogError("[PreRaceCinematic] Cinematic camera not found for countdown cinematic!");
            return;
        }
        
        // Set playing flags
        isCinematicPlaying = true;
        isCountdownCinematic = true;
        
        // Get player car reference for car-relative positioning
        if (useCarRelativePositioning && GameController.PlayerCar != null)
        {
            playerCar = GameController.PlayerCar;
#if UNITY_EDITOR
            Debug.Log($"[PreRaceCinematic] Player car found at position: {playerCar.transform.position}");
#endif
        }
        else if (useCarRelativePositioning)
        {
#if UNITY_EDITOR
            Debug.LogWarning("[PreRaceCinematic] Car-relative positioning enabled but player car not found!");
#endif
        }
        
        // Find and disable main game camera
        if (CameraController.Instance != null)
        {
            cameraController = CameraController.Instance;
            mainGameCamera = cameraController.GetComponentInChildren<Camera>(true);
            
            if (mainGameCamera != null)
            {
                mainGameCamera.enabled = false;
#if UNITY_EDITOR
                Debug.Log("[PreRaceCinematic] Main game camera disabled for countdown cinematic");
#endif
            }
        }
        
        // Enable cinematic camera
        cinematicCamera.enabled = true;
        cinematicCamera.fieldOfView = fieldOfView;
        
        // Handle UI visibility for countdown cinematic
        if (fadeInUIDuringCountdown && hideUIDuringCinematic)
        {
            // Don't hide UI - instead make it transparent and fade it in
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] Fade-in enabled - UI will remain visible but start transparent");
#endif
            StartCoroutine(PrepareUIForFadeIn());
            // Start UI fade-in during countdown if enabled
            StartCoroutine(FadeInUIDuringCountdown());
        }
        else if (hideUIDuringCinematic)
        {
            // Hide UI during countdown cinematic (traditional approach)
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] Hiding UI during countdown cinematic");
#endif
            HideRegimeScene();
        }
        
        // Hide mobile controls during countdown cinematic
        HideMobileControls();
        
        // NO skip button during countdown cinematic (Option C: countdown always plays)
        if (skipButton != null)
        {
            skipButton.gameObject.SetActive(false);
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] Skip button hidden for countdown cinematic (countdown cannot be skipped)");
#endif
        }
        
        // Start from first enabled countdown shot (shot 4)
        currentShotIndex = GetFirstEnabledCountdownShotIndex();
        currentShotTimer = 0f;
        
        // Initialize first countdown shot
        SetupShot(currentShotIndex);
        
#if UNITY_EDITOR
        Debug.Log($"[PreRaceCinematic] Countdown cinematic started! Playing shot {currentShotIndex + 1} (countdown shot {currentShotIndex - 2})");
#endif
    }
    
    /// <summary>
    /// Called when skip button is clicked
    /// </summary>
    private void OnSkipButtonClicked()
    {
#if UNITY_EDITOR
        Debug.Log("[PreRaceCinematic] Skip button clicked");
#endif
        StopCinematic();
    }
    
    /// <summary>
    /// Stop the cinematic and return to game camera
    /// </summary>
    public void StopCinematic()
    {
        if (!isCinematicPlaying) return;
        
        isCinematicPlaying = false;
        
        // Ensure UI is fully visible if it was being faded
        if (uiCanvasGroup != null)
        {
            uiCanvasGroup.alpha = 1f;
            isFadingUI = false;
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] UI CanvasGroup alpha set to 1 (fully visible)");
#endif
        }
        
        isCountdownCinematic = false;
        
        // Disable cinematic camera
        if (cinematicCamera != null)
        {
            cinematicCamera.enabled = false;
        }
        
        // Re-enable main game camera
        if (mainGameCamera != null)
        {
            mainGameCamera.enabled = true;
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] Main game camera re-enabled, car should follow automatically");
#endif
        }
        
        // ALWAYS show UI back after cinematic (whether it was hidden or faded)
        // This ensures UI is visible after cinematic regardless of settings
        if (uiGameObject != null)
        {
            ShowRegimeScene();
        }
        else if (hideUIDuringCinematic)
        {
            // Fallback: only hide if UI was actually hidden
            ShowRegimeScene();
        }
        
        // Show Android/Mobile controls back after cinematic
        ShowMobileControls();
        
        // Hide skip button
        if (skipButton != null)
        {
            skipButton.gameObject.SetActive(false);
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] Skip button hidden");
#endif
        }
        
#if UNITY_EDITOR
        Debug.Log("[PreRaceCinematic] Cinematic stopped");
#endif
    }
    
    private void Update()
    {
        if (!isCinematicPlaying) return;
        
        // Optimized: Only check skip input for pre-race cinematic
        if (!isCountdownCinematic && (CrossPlatformInput.GetButtonSouth() || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)))
        {
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] Skip key pressed - skipping pre-race cinematic");
#endif
            StopCinematic();
        }
    }
    
    private void LateUpdate()
    {
        if (!isCinematicPlaying || cinematicCamera == null) return;
        
        // Update shot timer
        currentShotTimer += Time.deltaTime;
        
        // Get current shot duration
        float currentDuration = GetShotDuration(currentShotIndex);
        
        // Check if current shot is complete
        if (currentShotTimer >= currentDuration)
        {
            // Move to next shot
            int nextShotIndex = GetNextEnabledShotIndex(currentShotIndex);
            
            if (nextShotIndex == -1)
            {
                // No more shots, end cinematic
                StopCinematic();
                return;
            }
            
            currentShotIndex = nextShotIndex;
            currentShotTimer = 0f;
            SetupShot(currentShotIndex);
        }
        
        // Update camera for current shot (optimized version)
        UpdateCurrentShotOptimized();
    }
    
    private void SetupShot(int shotIndex)
    {
        if (cinematicCamera == null) return;
        
        Vector3 startPos = GetShotStartPosition(shotIndex);
        Quaternion startRot = Quaternion.Euler(GetShotStartRotation(shotIndex));
        
        if (smoothTransition)
        {
            // Store current position for smooth transition
            transitionStartPosition = cinematicCamera.transform.position;
            transitionStartRotation = cinematicCamera.transform.rotation;
        }
        else
        {
            // Instant cut to new position
            cinematicCamera.transform.position = startPos;
            cinematicCamera.transform.rotation = startRot;
        }
        
#if UNITY_EDITOR
        Debug.Log($"[PreRaceCinematic] Setup shot {shotIndex + 1}");
#endif
    }
    
    private void UpdateCurrentShot()
    {
        if (cinematicCamera == null) return;
        
        Vector3 startPos = GetShotStartPosition(currentShotIndex);
        Quaternion startRot = Quaternion.Euler(GetShotStartRotation(currentShotIndex));
        Vector3 endPos = GetShotEndPosition(currentShotIndex);
        Quaternion endRot = Quaternion.Euler(GetShotEndRotation(currentShotIndex));
        float duration = GetShotDuration(currentShotIndex);
        
        // Convert to world space if using car-relative positioning for countdown shots
        if (isCountdownCinematic && useCarRelativePositioning && playerCar != null)
        {
            startPos = TransformCarRelativeToWorld(startPos);
            endPos = TransformCarRelativeToWorld(endPos);
        }
        
        float progress = Mathf.Clamp01(currentShotTimer / duration);
        
        // Apply smooth movement curve if enabled
        if (useSmoothMovement && movementCurve != null)
        {
            progress = movementCurve.Evaluate(progress);
        }
        
        // Handle smooth transition at the start of shot
        if (smoothTransition && currentShotTimer < transitionTime)
        {
            float transitionProgress = currentShotTimer / transitionTime;
            cinematicCamera.transform.position = Vector3.Lerp(transitionStartPosition, startPos, transitionProgress);
            cinematicCamera.transform.rotation = Quaternion.Slerp(transitionStartRotation, startRot, transitionProgress);
        }
        else
        {
            // Interpolate from start to end position/rotation within the shot
            cinematicCamera.transform.position = Vector3.Lerp(startPos, endPos, progress);
            
            // If lookAtPlayerCar is enabled and we're in countdown cinematic, look at car
            if (isCountdownCinematic && lookAtPlayerCar && playerCar != null)
            {
                Vector3 lookAtTarget = playerCar.transform.position + carLookAtOffset;
                cinematicCamera.transform.LookAt(lookAtTarget);
            }
            else
            {
                cinematicCamera.transform.rotation = Quaternion.Slerp(startRot, endRot, progress);
            }
        }
    }
    
    /// <summary>
    /// Optimized camera update for mobile - reduces allocations in hot path
    /// </summary>
    private void UpdateCurrentShotOptimized()
    {
        Vector3 startPos = GetShotStartPosition(currentShotIndex);
        Vector3 startRotEuler = GetShotStartRotation(currentShotIndex);
        Vector3 endPos = GetShotEndPosition(currentShotIndex);
        Vector3 endRotEuler = GetShotEndRotation(currentShotIndex);
        float duration = GetShotDuration(currentShotIndex);
        
        // Convert to world space if using car-relative positioning for countdown shots
        if (isCountdownCinematic && useCarRelativePositioning && playerCar != null)
        {
            startPos = TransformCarRelativeToWorld(startPos);
            endPos = TransformCarRelativeToWorld(endPos);
        }
        
        // Avoid Mathf.Clamp01 call - inline for performance
        float progress = currentShotTimer / duration;
        if (progress > 1f) progress = 1f;
        else if (progress < 0f) progress = 0f;
        
        // Apply smooth movement curve if enabled
        if (useSmoothMovement && movementCurve != null)
        {
            progress = movementCurve.Evaluate(progress);
        }
        
        // Handle smooth transition at the start of shot
        if (smoothTransition && currentShotTimer < transitionTime)
        {
            float transitionProgress = currentShotTimer / transitionTime;
            cinematicCamera.transform.position = Vector3.Lerp(transitionStartPosition, startPos, transitionProgress);
            // Use Lerp instead of Slerp for better mobile performance
            cinematicCamera.transform.rotation = Quaternion.Lerp(transitionStartRotation, Quaternion.Euler(startRotEuler), transitionProgress);
        }
        else
        {
            // Interpolate position
            cinematicCamera.transform.position = Vector3.Lerp(startPos, endPos, progress);
            
            // If lookAtPlayerCar is enabled and we're in countdown cinematic, look at car
            if (isCountdownCinematic && lookAtPlayerCar && playerCar != null)
            {
                Vector3 lookAtTarget = playerCar.transform.position + carLookAtOffset;
                cinematicCamera.transform.LookAt(lookAtTarget);
            }
            else
            {
                // Use Lerp instead of Slerp for faster performance on mobile
                cinematicCamera.transform.rotation = Quaternion.Lerp(Quaternion.Euler(startRotEuler), Quaternion.Euler(endRotEuler), progress);
            }
        }
    }
    
    private int GetFirstEnabledShotIndex()
    {
        if (shot1Enabled) return 0;
        if (shot2Enabled) return 1;
        if (shot3Enabled) return 2;
        return 0; // Default to first shot
    }
    
    private int GetFirstEnabledCountdownShotIndex()
    {
        if (shot4Enabled) return 3; // Shot 4 = index 3
        if (shot5Enabled) return 4; // Shot 5 = index 4
        if (shot6Enabled) return 5; // Shot 6 = index 5
        return 3; // Default to shot 4
    }
    
    private int GetNextEnabledShotIndex(int currentIndex)
    {
        // Determine the max shot index based on whether we're in countdown mode
        int maxShotIndex = isCountdownCinematic ? 6 : 3;
        
        for (int i = currentIndex + 1; i < maxShotIndex; i++)
        {
            if (IsShotEnabled(i))
            {
                return i;
            }
        }
        return -1; // No more enabled shots
    }
    
    private bool IsShotEnabled(int shotIndex)
    {
        switch (shotIndex)
        {
            case 0: return shot1Enabled;
            case 1: return shot2Enabled;
            case 2: return shot3Enabled;
            case 3: return shot4Enabled;
            case 4: return shot5Enabled;
            case 5: return shot6Enabled;
            default: return false;
        }
    }
    
    private float GetShotDuration(int shotIndex)
    {
        switch (shotIndex)
        {
            case 0: return shot1Duration;
            case 1: return shot2Duration;
            case 2: return shot3Duration;
            case 3: return shot4Duration;
            case 4: return shot5Duration;
            case 5: return shot6Duration;
            default: return 1f;
        }
    }
    
    private Vector3 GetShotStartPosition(int shotIndex)
    {
        switch (shotIndex)
        {
            case 0: return shot1StartPosition;
            case 1: return shot2StartPosition;
            case 2: return shot3StartPosition;
            case 3: return shot4StartPosition;
            case 4: return shot5StartPosition;
            case 5: return shot6StartPosition;
            default: return Vector3.zero;
        }
    }
    
    private Vector3 GetShotStartRotation(int shotIndex)
    {
        switch (shotIndex)
        {
            case 0: return shot1StartRotation;
            case 1: return shot2StartRotation;
            case 2: return shot3StartRotation;
            case 3: return shot4StartRotation;
            case 4: return shot5StartRotation;
            case 5: return shot6StartRotation;
            default: return Vector3.zero;
        }
    }
    
    private Vector3 GetShotEndPosition(int shotIndex)
    {
        switch (shotIndex)
        {
            case 0: return shot1EndPosition;
            case 1: return shot2EndPosition;
            case 2: return shot3EndPosition;
            case 3: return shot4EndPosition;
            case 4: return shot5EndPosition;
            case 5: return shot6EndPosition;
            default: return Vector3.zero;
        }
    }
    
    private Vector3 GetShotEndRotation(int shotIndex)
    {
        switch (shotIndex)
        {
            case 0: return shot1EndRotation;
            case 1: return shot2EndRotation;
            case 2: return shot3EndRotation;
            case 3: return shot4EndRotation;
            case 4: return shot5EndRotation;
            case 5: return shot6EndRotation;
            default: return Vector3.zero;
        }
    }
    
    private void OnDrawGizmosSelected()
    {
        // Optimized: Only draw gizmos in editor, skip if scene is not the active one
#if UNITY_EDITOR
        // Draw shot camera positions and paths
        DrawShotGizmos(0, Color.red, shot1Enabled, shot1StartPosition, shot1EndPosition, shot1StartRotation);
        DrawShotGizmos(1, Color.green, shot2Enabled, shot2StartPosition, shot2EndPosition, shot2StartRotation);
        DrawShotGizmos(2, Color.blue, shot3Enabled, shot3StartPosition, shot3EndPosition, shot3StartRotation);
        DrawShotGizmos(3, Color.yellow, shot4Enabled, shot4StartPosition, shot4EndPosition, shot4StartRotation);
        DrawShotGizmos(4, Color.cyan, shot5Enabled, shot5StartPosition, shot5EndPosition, shot5StartRotation);
        DrawShotGizmos(5, Color.magenta, shot6Enabled, shot6StartPosition, shot6EndPosition, shot6StartRotation);
#endif
    }
    
    private void DrawShotGizmos(int shotNum, Color color, bool enabled, Vector3 startPos, Vector3 endPos, Vector3 startRot)
    {
#if UNITY_EDITOR
        if (!enabled) return;
        
        Gizmos.color = color;
        Gizmos.DrawWireSphere(startPos, 0.3f);
        Gizmos.DrawWireSphere(endPos, 0.2f);
        Gizmos.DrawLine(startPos, endPos);
        
        // Draw view direction
        Quaternion rot = Quaternion.Euler(startRot);
        Gizmos.DrawRay(startPos, rot * Vector3.forward * 2f);
#endif
    }
    
    /// <summary>
    /// Transform a car-relative position to world space
    /// Car-relative coordinates: X = left/right, Y = up/down, Z = forward/back
    /// </summary>
    private Vector3 TransformCarRelativeToWorld(Vector3 carRelativePos)
    {
        if (playerCar == null) return carRelativePos;
        
        // Transform the offset based on car's position and rotation
        Vector3 worldPos = playerCar.transform.position;
        worldPos += playerCar.transform.right * carRelativePos.x;      // Left/Right
        worldPos += playerCar.transform.up * carRelativePos.y;         // Up/Down
        worldPos += playerCar.transform.forward * carRelativePos.z;    // Forward/Back
        
        return worldPos;
    }
    
    /// <summary>
    /// Hide all GameObjects in the regime scene during cinematic
    /// </summary>
    private void HideRegimeScene()
    {
        // Start coroutine to hide UI after delay
        StartCoroutine(HideRegimeSceneCoroutine());
    }
    
    /// <summary>
    /// Coroutine to wait for regime scene to load and then hide UI
    /// </summary>
    private IEnumerator HideRegimeSceneCoroutine()
    {
        // Default scene name
        if (string.IsNullOrEmpty(regimeSceneName))
        {
            regimeSceneName = "RaceRegimeScene";
        }
        
        // Wait for regime scene to be loaded (should already be loaded by now)
        Scene regimeScene = SceneManager.GetSceneByName(regimeSceneName);
        
        if (!regimeScene.IsValid() || !regimeScene.isLoaded)
        {
            // Try waiting a bit for scene to load
            int maxAttempts = 30;
            int attempts = 0;
            
            while (attempts < maxAttempts)
            {
                regimeScene = SceneManager.GetSceneByName(regimeSceneName);
                if (regimeScene.IsValid() && regimeScene.isLoaded)
                {
                    break;
                }
                attempts++;
                yield return null;
            }
            
            if (!regimeScene.IsValid() || !regimeScene.isLoaded)
            {
#if UNITY_EDITOR
                Debug.LogWarning($"[PreRaceCinematic] Regime scene '{regimeSceneName}' not found after waiting");
#endif
                yield break;
            }
        }
        
        // No delay needed - minimap won't initialize until after cinematic ends
#if UNITY_EDITOR
        Debug.Log("[PreRaceCinematic] Regime scene loaded, hiding UI immediately...");
#endif
        
        // Find UI GameObject in the scene
        GameObject[] rootObjects = regimeScene.GetRootGameObjects();
        
#if UNITY_EDITOR
        Debug.Log($"[PreRaceCinematic] Searching for UI in '{regimeSceneName}' with {rootObjects.Length} root objects");
#endif
        
        foreach (GameObject obj in rootObjects)
        {
#if UNITY_EDITOR
            Debug.Log($"[PreRaceCinematic]   - Root object: {obj.name}");
#endif
            
            if (obj.name == "UI")
            {
                uiGameObject = obj;
                
                // Log what's in the UI before hiding
                MinimapSystem minimap = uiGameObject.GetComponentInChildren<MinimapSystem>(true);
#if UNITY_EDITOR
                Debug.Log($"[PreRaceCinematic] ========== HIDING UI ==========");
#endif
#if UNITY_EDITOR
                Debug.Log($"[PreRaceCinematic] UI GameObject: '{uiGameObject.name}' found in '{regimeSceneName}'");
#endif
#if UNITY_EDITOR
                Debug.Log($"[PreRaceCinematic] MinimapSystem found: {minimap != null} {(minimap != null ? "at " + minimap.gameObject.name : "")}");
#endif
#if UNITY_EDITOR
                Debug.Log($"[PreRaceCinematic] UI is currently active: {uiGameObject.activeInHierarchy}");
#endif
                
                // Actually hide the UI
                uiGameObject.SetActive(false);
#if UNITY_EDITOR
                Debug.Log($"[PreRaceCinematic] UI GameObject HIDDEN from '{regimeSceneName}'");
#endif
#if UNITY_EDITOR
                Debug.Log($"[PreRaceCinematic] UI is now active: {uiGameObject.activeInHierarchy}");
#endif
                yield break;
            }
        }
        
#if UNITY_EDITOR
        Debug.LogWarning($"[PreRaceCinematic] Could not find 'UI' GameObject in '{regimeSceneName}'!");
#endif
    }
    
    /// <summary>
    /// Show all GameObjects in the regime scene after cinematic
    /// </summary>
    private void ShowRegimeScene()
    {
#if UNITY_EDITOR
        Debug.Log("[PreRaceCinematic] ========== SHOWING UI AFTER CINEMATIC ==========");
#endif
        
        if (uiGameObject != null)
        {
            uiGameObject.SetActive(true);
#if UNITY_EDITOR
            Debug.Log($"[PreRaceCinematic] UI GameObject '{uiGameObject.name}' re-enabled");
#endif
            
            // If fading UI, set initial alpha to 0 (will be faded in by FadeInUIDuringCountdown coroutine)
            if (isCountdownCinematic && fadeInUIDuringCountdown && !isFadingUI)
            {
                uiCanvasGroup = uiGameObject.GetComponent<CanvasGroup>();
                if (uiCanvasGroup == null)
                {
                    uiCanvasGroup = uiGameObject.AddComponent<CanvasGroup>();
                }
                uiCanvasGroup.alpha = 0f; // Start invisible, fade coroutine will handle it
#if UNITY_EDITOR
                Debug.Log("[PreRaceCinematic] UI set to alpha=0 for fade-in");
#endif
            }
            
            // Force enable minimap and its components after a frame
            StartCoroutine(EnsureMinimapEnabled());
        }
        else
        {
            Debug.LogError("[PreRaceCinematic] uiGameObject is NULL! Cannot show UI!");
        }
    }
    
    /// <summary>
    /// Ensure minimap is properly enabled after UI is shown (optimized - caches components)
    /// </summary>
    private System.Collections.IEnumerator EnsureMinimapEnabled()
    {
#if UNITY_EDITOR
        Debug.Log("[PreRaceCinematic] EnsureMinimapEnabled - Starting...");
#endif
        
        // Wait for UI to be fully active
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame(); // Extra frame for safety
        
#if UNITY_EDITOR
        Debug.Log("[PreRaceCinematic] EnsureMinimapEnabled - After initial wait");
#endif
        
        if (uiGameObject != null)
        {
            // Cache minimap search if not already done
            if (cachedMinimapSystem == null)
            {
                cachedMinimapSystem = uiGameObject.GetComponentInChildren<MinimapSystem>(true);
            }
            
            if (cachedMinimapSystem != null)
            {
#if UNITY_EDITOR
                Debug.Log($"[PreRaceCinematic] Found MinimapSystem on GameObject: {cachedMinimapSystem.gameObject.name}");
#endif
                
                // Enable the entire minimap GameObject hierarchy
                Transform current = cachedMinimapSystem.transform;
                int hierarchyCount = 0;
                while (current != null && current != uiGameObject.transform)
                {
                    current.gameObject.SetActive(true);
                    hierarchyCount++;
                    current = current.parent;
                }
#if UNITY_EDITOR
                Debug.Log($"[PreRaceCinematic] Enabled {hierarchyCount} parent GameObjects in hierarchy");
#endif
                
                cachedMinimapSystem.gameObject.SetActive(true);
                cachedMinimapSystem.enabled = true;
                
#if UNITY_EDITOR
                Debug.Log($"[PreRaceCinematic] MinimapSystem GameObject and component enabled");
#endif
                
                // Wait a frame for components to activate
                yield return null;
                
                // Initialize minimap after cinematic (first-time setup)
#if UNITY_EDITOR
                Debug.Log("[PreRaceCinematic] Calling InitializeAfterCinematic() for first-time setup...");
#endif
                cachedMinimapSystem.InitializeAfterCinematic();
                
#if UNITY_EDITOR
                Debug.Log("[PreRaceCinematic] Minimap initialized after cinematic!");
#endif
            }
            else
            {
#if UNITY_EDITOR
                Debug.LogWarning("[PreRaceCinematic] MinimapSystem not found in UI - cannot initialize!");
#endif
            }
            
            // Cache and re-enable PowerUpUIController
            if (cachedPowerupControllers == null)
            {
                cachedPowerupControllers = uiGameObject.GetComponentsInChildren<PowerUpUIController>(true);
            }
            
            foreach (var controller in cachedPowerupControllers)
            {
                if (controller != null)
                {
                    // Enable the entire powerup GameObject hierarchy
                    Transform current = controller.transform;
                    while (current != null && current != uiGameObject.transform)
                    {
                        current.gameObject.SetActive(true);
                        current = current.parent;
                    }
                    
                    controller.gameObject.SetActive(true);
                    controller.enabled = true;
                    
#if UNITY_EDITOR
                    Debug.Log($"[PreRaceCinematic] PowerUpUIController re-enabled: {controller.gameObject.name}");
#endif
                }
            }
            
            if (cachedPowerupControllers.Length > 0)
            {
#if UNITY_EDITOR
                Debug.Log($"[PreRaceCinematic] {cachedPowerupControllers.Length} PowerUpUIController(s) re-enabled");
#endif
            }
        }
    }
    
    /// <summary>
    /// Fade in UI during countdown cinematic (optimized)
    /// </summary>
    private System.Collections.IEnumerator FadeInUIDuringCountdown()
    {
#if UNITY_EDITOR
        Debug.Log("[PreRaceCinematic] ========== FADING IN UI DURING COUNTDOWN ==========");
#endif
        
        // Wait for UI to be available (max 5 seconds)
        float waitTime = 0f;
        while (uiGameObject == null && waitTime < 5f)
        {
            yield return new WaitForSeconds(0.1f);
            waitTime += 0.1f;
        }
        
        if (uiGameObject == null)
        {
#if UNITY_EDITOR
            Debug.LogWarning("[PreRaceCinematic] UI GameObject not found - cannot fade in!");
#endif
            yield break;
        }
        
        // Wait a tiny bit for UI to be ready
        yield return null;
        
#if UNITY_EDITOR
        Debug.Log($"[PreRaceCinematic] Starting UI fade-in over {uiFadeDuration} seconds...");
#endif
        
        // Fade in over specified duration (optimized loop)
        float elapsed = 0f;
        float invDuration = 1f / uiFadeDuration;
        
        while (elapsed < uiFadeDuration)
        {
            if (uiCanvasGroup != null)
            {
                elapsed += Time.deltaTime;
                uiCanvasGroup.alpha = elapsed * invDuration;
                if (uiCanvasGroup.alpha > 1f) uiCanvasGroup.alpha = 1f;
            }
            yield return null;
        }
        
        // Ensure fully visible
        if (uiCanvasGroup != null)
        {
            uiCanvasGroup.alpha = 1f;
        }
        isFadingUI = false;
        
#if UNITY_EDITOR
        Debug.Log("[PreRaceCinematic] UI fade-in complete!");
#endif
    }
    
    /// <summary>
    /// Prepare UI for fade-in by making it transparent (optimized)
    /// </summary>
    private System.Collections.IEnumerator PrepareUIForFadeIn()
    {
#if UNITY_EDITOR
        Debug.Log("[PreRaceCinematic] Preparing UI for fade-in...");
#endif
        
        // Wait for regime scene to load
        if (string.IsNullOrEmpty(regimeSceneName))
        {
            regimeSceneName = "RaceRegimeScene";
        }
        
        Scene regimeScene = default;
        int maxAttempts = 30;
        int attempts = 0;
        
        while (attempts < maxAttempts)
        {
            regimeScene = SceneManager.GetSceneByName(regimeSceneName);
            if (regimeScene.IsValid() && regimeScene.isLoaded)
            {
                break;
            }
            attempts++;
            yield return null;
        }
        
        if (!regimeScene.IsValid() || !regimeScene.isLoaded)
        {
#if UNITY_EDITOR
            Debug.LogWarning($"[PreRaceCinematic] Regime scene '{regimeSceneName}' not found!");
#endif
            yield break;
        }
        
        // Find UI GameObject
        GameObject[] rootObjects = regimeScene.GetRootGameObjects();
        foreach (GameObject obj in rootObjects)
        {
            if (obj.name == "UI")
            {
                uiGameObject = obj;
                break;
            }
        }
        
        if (uiGameObject == null)
        {
#if UNITY_EDITOR
            Debug.LogWarning("[PreRaceCinematic] UI GameObject not found in scene!");
#endif
            yield break;
        }
        
        // Make sure UI is active
        uiGameObject.SetActive(true);
        
        // Get or add CanvasGroup
        uiCanvasGroup = uiGameObject.GetComponent<CanvasGroup>();
        if (uiCanvasGroup == null)
        {
            uiCanvasGroup = uiGameObject.AddComponent<CanvasGroup>();
#if UNITY_EDITOR
            Debug.Log("[PreRaceCinematic] Added CanvasGroup to UI for fading");
#endif
        }
        
        // Start from invisible
        uiCanvasGroup.alpha = 0f;
        isFadingUI = true;
        
#if UNITY_EDITOR
        Debug.Log("[PreRaceCinematic] UI prepared for fade-in (alpha=0, UI active)");
#endif
        
        // Initialize minimap since UI is now active (skip extra delay)
        yield return null;
        StartCoroutine(EnsureMinimapEnabled());
    }
    
    /// <summary>
    /// Hide Android/Mobile controls during cinematic (optimized - caches searches)
    /// </summary>
    private void HideMobileControls()
    {
        // Find all ControlUI objects (mobile controls like joystick, buttons)
        // Only search once, cache the result
        if (!componentsCached)
        {
            ControlUI[] mobileControls = FindObjectsOfType<ControlUI>(true);
            componentsCached = true;

            foreach (ControlUI control in mobileControls)
            {
                if (control.gameObject.activeInHierarchy)
                {
                    mobileControlObjects.Add(control.gameObject);
                    control.gameObject.SetActive(false);
                }
            }

            // Spawner-created canvases (CameraLook / DriftMode) don't inherit ControlUI,
            // so they'd otherwise stay visible during the cinematic.
            CacheAndHideSpawnerCanvas<MobileCameraLookButtonSpawner>("CameraLookCanvas");
            CacheAndHideSpawnerCanvas<MobileDriftModeButtonSpawner>("DriftModeCanvas");

            if (mobileControlObjects.Count > 0)
            {
#if UNITY_EDITOR
                Debug.Log($"[PreRaceCinematic] Hidden {mobileControlObjects.Count} mobile control(s) during cinematic");
#endif
            }
        }
        else
        {
            // Already searched, just hide the cached objects
            foreach (GameObject control in mobileControlObjects)
            {
                if (control != null)
                {
                    control.SetActive(false);
                }
            }
        }
    }

    private void CacheAndHideSpawnerCanvas<T>(string canvasChildName) where T : MonoBehaviour
    {
        T[] spawners = FindObjectsOfType<T>(true);
        foreach (T spawner in spawners)
        {
            Transform canvas = spawner.transform.Find(canvasChildName);
            if (canvas != null && canvas.gameObject.activeInHierarchy)
            {
                mobileControlObjects.Add(canvas.gameObject);
                canvas.gameObject.SetActive(false);
            }
        }
    }
    
    /// <summary>
    /// Show Android/Mobile controls back after cinematic
    /// </summary>
    private void ShowMobileControls()
    {
        // Re-enable all mobile controls that were hidden
        foreach (GameObject control in mobileControlObjects)
        {
            if (control != null)
            {
                control.SetActive(true);
            }
        }
        
        if (mobileControlObjects.Count > 0)
        {
#if UNITY_EDITOR
            Debug.Log($"[PreRaceCinematic] Shown {mobileControlObjects.Count} mobile control(s) after cinematic");
#endif
        }
        
        // Clear the list
        mobileControlObjects.Clear();
        componentsCached = false;
    }
}
