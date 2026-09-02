using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using TMPro;
using GameBalance;

/// <summary>
/// Tutorial Manager - Handles tutorial mode for the game with step-by-step cases
/// Disables cinematics, countdown, and shows tutorial UI with progressive lessons.
///
/// Runs at execution order -1000 so that its Awake fires BEFORE GameController.Awake.
/// This is required because GameController.Awake (when there are no loading params)
/// reads its serialized RegimeForDebug field and tries to additively load that
/// regime's scene. If the field still points to a regime whose scene is not in
/// Build Settings (e.g. DriftRegimeScene), the load fails with a chain of NREs.
/// We override RegimeForDebug here, before GameController gets a chance to use it.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class TutorialManager : MonoBehaviour
{
    [Header("Tutorial Settings")]
    [Tooltip("Enable tutorial mode - disables cinematics and hides UI")]
    [SerializeField] private bool isTutorialMode = false;
    
    [Header("Cinematic Settings")]
    [Tooltip("Auto-detect and disable cinematics continuously during tutorial")]
    [SerializeField] private bool autoDisableCinematics = true;
    
    [Tooltip("Check interval for new cinematics (seconds)")]
    [SerializeField] private float cinematicCheckInterval = 0.5f;
    
    [Header("Countdown Settings")]
    [Tooltip("Disable countdown animation during tutorial")]
    [SerializeField] private bool disableCountdown = true;
    
    [Tooltip("Check interval for countdown objects (seconds)")]
    [SerializeField] private float countdownCheckInterval = 0.3f;
    
    [Header("UI Settings")]
    [Tooltip("Name of the regime scene containing UI (default: RaceRegimeScene)")]
    [SerializeField] private string regimeSceneName = "RaceRegimeScene";

    [Tooltip("Scene loaded after tutorial completes.")]
    [FormerlySerializedAs("AttentionSceneName")]
    [SerializeField] private string postTutorialSceneName = "MainMenuScene 1";

    // PlayerPrefs key — set to 1 once the player completes the tutorial. On
    // subsequent launches the tutorial scene auto-forwards to the main menu
    // so returning players don't have to redo the tutorial.
    public const string KEY_TUTORIAL_STARTED = "TutorialStarted";
    public const string KEY_TUTORIAL_COMPLETED = "TutorialCompleted";
    
    [Header("Tutorial UI Components")]
    [Tooltip("Text component for tutorial instructions")]
    [SerializeField] private TextMeshProUGUI tutorialText;
    
    [Tooltip("Tutorial UI panel")]
    [SerializeField] private GameObject tutorialPanel;

    [Tooltip("Optional UI button to skip the tutorial. Drag your Skip button here; its onClick will route to SkipTutorial().")]
    [SerializeField] private Button tutorialSkipButton;

    [Header("Tutorial Rear Mirror")]
    [Tooltip("Rear mirror UI object to show only while the mine tutorial is being used.")]
    [SerializeField] private GameObject tutorialRearMirrorObject;

    [Tooltip("Fallback object name used when the rear mirror is not assigned.")]
    [SerializeField] private string tutorialRearMirrorObjectName = "Rear_mirror";

    [Tooltip("Extra time to keep the rear mirror visible after the mine has dropped.")]
    [SerializeField] private float mineRearMirrorLingerSeconds = 0.4f;
    
    [Header("Tutorial Cases Settings")]
    [Tooltip("Distance player must travel for movement tutorial (meters)")]
    [SerializeField] private float movementDistance = 100f;
    
    [Header("Power-Up Prefabs")]
    [Tooltip("Nitro/Boost power-up prefab")]
    [SerializeField] private GameObject nitroPowerUpPrefab;
    
    [Tooltip("Shield power-up prefab")]
    [SerializeField] private GameObject shieldPowerUpPrefab;
    
    [Tooltip("Missile power-up prefab")]
    [SerializeField] private GameObject missilePowerUpPrefab;
    
    [Tooltip("Mine power-up prefab")]
    [SerializeField] private GameObject minePowerUpPrefab;
    
    [Tooltip("Shunt Red power-up prefab")]
    [SerializeField] private GameObject shuntPowerUpPrefab;
    
    [Tooltip("Barge power-up prefab")]
    [SerializeField] private GameObject bargePowerUpPrefab;
    
    [Tooltip("Thunder Shock power-up prefab")]
    [SerializeField] private GameObject thunderShockPowerUpPrefab;
    
    [Header("Dummy Car Settings")]
    [Tooltip("AI car prefab to spawn as target for attacking power-ups")]
    [SerializeField] private GameObject dummyCarPrefab;
    
    [Tooltip("Distance the dummy car spawns AHEAD of the power-up (meters). Higher = player has more time to fire missile after collecting.")]
    [SerializeField] private float dummyCarSpawnDistance = 100f;

    [Tooltip("Moves the dummy car this many meters closer during only the Barge tutorial.")]
    [SerializeField] private float bargeDummyCarBackOffset = 25f;
    
    [Header("Default Player Car Settings")]
    [Tooltip("Default player car preset (CarPreset ScriptableObject) for first-time tutorial. " +
             "Its CarPrefab (a CarController) is instantiated exactly the same way GameController spawns race cars.")]
    [SerializeField] private CarPreset defaultPlayerCarPreset;

    [Tooltip("Regime to force on the scene's GameController BEFORE its Awake runs. " +
             "Use this to override a stale RegimeForDebug Inspector value (e.g. DriftRegimeSettings " +
             "whose DriftRegimeScene isn't in Build Settings). Assign RaceRegimeSettings.")]
    [SerializeField] private RegimeSettings tutorialRegimeOverride;
    
    // Private state
    private GameObject uiGameObject;
    private static TutorialManager instance;
    private Coroutine cinematicMonitorCoroutine;
    private Coroutine countdownMonitorCoroutine;
    private RearViewMirror tutorialRearViewMirror;
    
    // Tutorial case tracking
    private int currentCaseIndex = 0;
    private float playerStartPosition = 0f;
    private float powerUpUsagePosition = 0f; // Track position where power-up was used
    private float powerUpSpawnPosition = 0f; // Track position where power-up was spawned
    private float powerUpCollectionPosition = 0f; // Track position where power-up was collected
    private GameObject currentPowerUpObject;
    private PowerUpType currentPowerUpType;
    private int initialPowerUpCount = 0;
    private GameObject currentDummyCar;
    private bool currentCaseNeedsTarget;   // True when the active power-up case requires a dummy car target
    private Vector3 startingCarPosition = Vector3.zero;
    private Quaternion startingCarRotation = Quaternion.identity;
    
    [Tooltip("Distance ahead to spawn power-ups from player position (meters)")]
    [SerializeField] private float powerUpSpawnDistance = 60f;

    [Tooltip("Height above the track/player position where tutorial power-ups spawn.")]
    [SerializeField] private float tutorialPowerUpHeightOffset = 1.2f;

    [Tooltip("Spawn tutorial power-ups in the player's current lane instead of directly on the waypoint spline.")]
    [SerializeField] private bool alignPowerUpsToPlayerLane = true;

    [Tooltip("Maximum sideways lane offset applied when aligning tutorial power-ups to the player.")]
    [SerializeField] private float maxPowerUpLaneOffset = 8f;

    private const int TutorialPowerUpSpawnCount = 4;

    [Tooltip("Sideways spacing between tutorial power-up pickups.")]
    [SerializeField] private float tutorialPowerUpLaneSpacing = 6f;
    
    [Tooltip("Distance to travel after using power-up before showing completion (meters)")]
    [SerializeField] private float postPowerUpTravelDistance = 100f;

    [Header("Respawn Lesson (final case)")]
    [Tooltip("Optional Android/UI respawn button to show only during the respawn lesson. Assign your respawn button here.")]
    [SerializeField] private Button tutorialRespawnButton;
    [Tooltip("Forward impulse applied to the player by the staged shunt that teaches respawn.")]
    [SerializeField] private float respawnLessonForwardForce = 18000f;
    [Tooltip("Upward impulse applied to the player by the staged shunt (sends the car into the air).")]
    [SerializeField] private float respawnLessonUpwardForce = 12000f;
    [Tooltip("Sideways flip torque applied to the player by the staged shunt.")]
    [SerializeField] private float respawnLessonFlipTorque = 8000f;
    [Tooltip("Real-time seconds the car is left airborne before the pause + respawn prompt appears.")]
    [SerializeField] private float respawnLessonAirborneSeconds = 1.5f;

    // Tutorial case definitions
    public enum TutorialCase
    {
        Welcome,
        Movement,
        PowerUp_Boost,
        PowerUp_Shield,
        PowerUp_Missile,
        PowerUp_Mine,
        PowerUp_Shunt,
        PowerUp_Barge,
        PowerUp_ThunderShock,
        RespawnLesson,
        Completed
    }
    
    private TutorialCase CurrentCase => (TutorialCase)currentCaseIndex;
    
    /// <summary>
    /// Static property to check if tutorial mode is active from anywhere
    /// </summary>
    public static bool IsTutorialMode => instance != null && instance.isTutorialMode;
    
    public static TutorialManager Instance => instance;
    
    private void Awake()
    {
        instance = this;

        // CRITICAL: must run BEFORE GameController.Awake (DefaultExecutionOrder = -1000).
        // Override the scene's GameController RegimeForDebug field so it doesn't try to
        // additively load a regime scene that isn't in Build Settings (e.g. DriftRegimeScene).
        if (isTutorialMode && tutorialRegimeOverride != null)
        {
            var gc = FindObjectOfType<GameController>(true);
            if (gc != null)
            {
                var field = typeof(GameController).GetField("RegimeForDebug",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (field != null)
                {
                    field.SetValue(gc, tutorialRegimeOverride);
                    #if UNITY_EDITOR
                    Debug.Log($"[TutorialManager] Overrode GameController.RegimeForDebug with '{tutorialRegimeOverride.name}'");
                    #endif
                }
            }
        }

        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Tutorial Mode: {(isTutorialMode ? "ENABLED" : "DISABLED")}");
        #endif
    }
    
    private void Start()
    {
        if (isTutorialMode)
        {
            // Tutorial is the destination scene; the loading-screen overlay (kept around
            // in DontDestroyOnLoad by AttentionUI.LoadingScreenUI.LoadScene) sometimes
            // sticks at "Loading: 90%" and overlaps the tutorial UI. Force-clean any
            // leftover LoadingScreenUI instances now that the tutorial scene is alive.
            DestroyLeftoverLoadingScreens();

            // Skip tutorial entirely if the player has already completed it once.
            // Forward straight to the main menu so returning
            // players don't have to redo the whole onboarding every launch.
            if (PlayerPrefs.GetInt(KEY_TUTORIAL_COMPLETED, 0) == 1)
            {
                PlayerPrefs.DeleteKey(KEY_TUTORIAL_STARTED);
                PlayerPrefs.Save();

                #if UNITY_EDITOR
                Debug.Log("[TutorialManager] Tutorial already completed — forwarding to " + postTutorialSceneName);
                #endif
                SceneManager.LoadScene(postTutorialSceneName);
                return;
            }

            PlayerPrefs.SetInt(KEY_TUTORIAL_STARTED, 1);
            PlayerPrefs.Save();
            FirebaseCloudSaveManager.Instance?.QueueUpload();

            #if UNITY_EDITOR
            Debug.Log("[TutorialManager] ========== TUTORIAL MODE ACTIVE ==========");
            #endif
            
            // 0. Load regime scene additively if not already loaded (provides camera and UI)
            // DISABLED: RaceRegimeScene should NOT load during tutorial start
            /*
            if (!IsSceneLoaded(regimeSceneName))
            {
                #if UNITY_EDITOR
                Debug.Log($"[TutorialManager] Loading regime scene '{regimeSceneName}' additively...");
                #endif
                SceneManager.LoadScene(regimeSceneName, LoadSceneMode.Additive);
            }
            else
            {
                #if UNITY_EDITOR
                Debug.Log($"[TutorialManager] Regime scene '{regimeSceneName}' already loaded");
                #endif
            }
            */
            
            // 1. Spawn default player car if needed (for first-time tutorial)
            SpawnDefaultPlayerCarIfNeeded();
            
            // 2. Start continuous cinematic monitoring
            if (autoDisableCinematics)
            {
                cinematicMonitorCoroutine = StartCoroutine(MonitorAndDisableCinematicsCoroutine());
            }
            
            // 3. Start countdown monitoring
            if (disableCountdown)
            {
                countdownMonitorCoroutine = StartCoroutine(MonitorAndDisableCountdownCoroutine());
            }
            
            // 4. Hide game UI
            StartCoroutine(HideUICoroutine());
            
            // 5. Setup tutorial UI
            SetupTutorialUI();
            
            // 6. Start tutorial sequence
            StartCoroutine(TutorialSequence());
        }
    }
    
    private void Update()
    {
        if (ICR.UpdateSystem.UpdateChecker.IsBlockingGame) return;
        if (!isTutorialMode) return;

        // Update tutorial case logic
        UpdateCurrentCase();
    }
    
    /// <summary>
    /// Setup tutorial UI components
    /// </summary>
    private void SetupTutorialUI()
    {
        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(false);
        }

        if (tutorialSkipButton != null)
        {
            tutorialSkipButton.onClick.RemoveListener(SkipTutorial);
            tutorialSkipButton.onClick.AddListener(SkipTutorial);
            tutorialSkipButton.gameObject.SetActive(true);
        }

        SetTutorialRearMirror(false);
        
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Tutorial UI setup complete");
        #endif
        
        // Block power-up usage initially in tutorial
        PowerUpSystem.AllowPowerUpUsage = false;
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Power-up usage BLOCKED for tutorial");
        #endif
    }
    
    /// <summary>
    /// Main tutorial sequence coroutine
    /// </summary>
    private IEnumerator TutorialSequence()
    {
        // Wait for race to start
        yield return new WaitUntil(() => GameController.RaceIsStarted);
        
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Race started, beginning tutorial sequence");
        #endif
        
        // Store starting position for respawning (in case car wasn't spawned by us)
        if (GameController.PlayerCar != null && startingCarPosition == Vector3.zero)
        {
            startingCarPosition = GameController.PlayerCar.transform.position;
            startingCarRotation = GameController.PlayerCar.transform.rotation;
            #if UNITY_EDITOR
            Debug.Log($"[TutorialManager] Starting position stored from existing car: {startingCarPosition}");
            #endif
        }
        
        // Show tutorial panel
        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(true);
        }
        
        // Execute tutorial cases in order
        while (CurrentCase != TutorialCase.Completed)
        {
            yield return StartCoroutine(ExecuteCurrentCase());
            
            // Move to next case
            currentCaseIndex++;
            
            #if UNITY_EDITOR
            Debug.Log($"[TutorialManager] Advancing to case: {CurrentCase}");
            #endif
        }
        
        // Tutorial completed
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] ========== TUTORIAL COMPLETED ==========");
        #endif
        CompleteTutorial();
    }
    
    /// <summary>
    /// Execute the current tutorial case
    /// </summary>
    private IEnumerator ExecuteCurrentCase()
    {
        switch (CurrentCase)
        {
            case TutorialCase.Welcome:
                yield return StartCoroutine(Case_Welcome());
                break;
                
            case TutorialCase.Movement:
                yield return StartCoroutine(Case_Movement());
                break;
                
            case TutorialCase.PowerUp_Boost:
                yield return StartCoroutine(Case_PowerUp(PowerUpType.Nitro, "NITRO BOOST", false));
                break;
                
            case TutorialCase.PowerUp_Shield:
                yield return StartCoroutine(Case_PowerUp(PowerUpType.Shield, "SHIELD", false));
                break;
                
            case TutorialCase.PowerUp_Missile:
                yield return StartCoroutine(Case_PowerUp(PowerUpType.Missile, "MISSILE", true));
                break;
                
            case TutorialCase.PowerUp_Mine:
                yield return StartCoroutine(Case_PowerUp(PowerUpType.Mine, "MINE", false));
                break;
                
            case TutorialCase.PowerUp_Shunt:
                yield return StartCoroutine(Case_PowerUp(PowerUpType.ShuntRed, "SHUNT RED", true));
                break;
                
            case TutorialCase.PowerUp_Barge:
                yield return StartCoroutine(Case_PowerUp(PowerUpType.Barge, "BARGE", true));
                break;
                
            case TutorialCase.PowerUp_ThunderShock:
                yield return StartCoroutine(Case_PowerUp(PowerUpType.ThunderShock, "THUNDER SHOCK", false));
                break;

            case TutorialCase.RespawnLesson:
                yield return StartCoroutine(Case_RespawnLesson());
                break;
        }
    }
    
    /// <summary>
    /// Update logic for current case (called every frame)
    /// </summary>
    private void UpdateCurrentCase()
    {
        switch (CurrentCase)
        {
            case TutorialCase.Movement:
                UpdateCase_Movement();
                break;
        }
    }
    
    // ==================== TUTORIAL CASES ====================
    
    /// <summary>
    /// Case 1: Welcome the player, then auto-advance into the tutorial.
    /// </summary>
    private IEnumerator Case_Welcome()
    {
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Case: Welcome");
        #endif

        // Pause the car (Time.timeScale = 0) so the player can read.
        FreezePlayerCar();

        SetTutorialText("Welcome to ICR!");

        yield return StartCoroutine(WaitForReadOrTap(0.8f));

        UnfreezePlayerCar();

        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Welcome case completed");
        #endif
    }
    
    /// <summary>
    /// Case 2: Teach player to move the car
    /// </summary>
    private IEnumerator Case_Movement()
    {
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Case: Movement");
        #endif
        
        if (GameController.PlayerCar != null)
        {
            playerStartPosition = GameController.PlayerCar.PositioningCar.ProgressDistance;
        }
        
        // Freeze and show instruction
        FreezePlayerCar();
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Car FROZEN for movement instruction");
        #endif
        
        SetTutorialText($"Use controls to drive your car forward! Travel {movementDistance:F0} meters.");

        // Paused, tap to skip
        yield return StartCoroutine(WaitForReadOrTap(1.5f));
        
        // Unfreeze car
        UnfreezePlayerCar();
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Car UNFROZEN - player can drive");
        #endif
        
        // Wait for player to travel required distance (checked in Update)
        yield return new WaitUntil(() => HasTraveledRequiredDistance());
        
        // Freeze car to show completion message
        FreezePlayerCar();
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Car FROZEN for movement completion message");
        #endif
        
        SetTutorialText($"Great job! You've mastered driving!");

        yield return StartCoroutine(WaitForReadOrTap(1f));
        
        // Unfreeze car for next tutorial case
        UnfreezePlayerCar();
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Car UNFROZEN after movement completion");
        
        Debug.Log("[TutorialManager] Movement case completed");
        #endif
    }
    
    /// <summary>
    /// Generic power-up tutorial case
    /// </summary>
    private IEnumerator Case_PowerUp(PowerUpType powerUpType, string powerUpName, bool needsTarget)
    {
        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Case: PowerUp - {powerUpName} (Needs Target: {needsTarget})");
        #endif

        SetTutorialRearMirror(false);

        currentPowerUpType = powerUpType;
        // Remember if this case has a dummy target so the respawn flows know whether
        // to recreate it after the player misses and is teleported back.
        currentCaseNeedsTarget = needsTarget;
        
        // Step 1: Introduce power-up (FROZEN)
        FreezePlayerCar();
        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Car FROZEN for {powerUpName} introduction");
        #endif
        
        SetTutorialText($"Now let's learn about the {powerUpName} power-up!");
        yield return StartCoroutine(WaitForReadOrTap(1.5f));
        
        // Spawn dummy car if this power-up needs a target
        if (needsTarget)
        {
            currentDummyCar = SpawnDummyCar();
            if (currentDummyCar != null)
            {
                #if UNITY_EDITOR
                Debug.Log($"[TutorialManager] Dummy car spawned for {powerUpName} target");
                #endif
            }
        }
        
        // Step 2: Spawn power-up on track (UNFROZEN)
        UnfreezePlayerCar();
        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Car UNFROZEN - collect {powerUpName}");
        #endif
        
        // Wait a moment for car to start moving, then spawn power-up ahead
        yield return new WaitForSeconds(1f);
        
        // Clean up any previous power-up object
        if (currentPowerUpObject != null)
        {
            Destroy(currentPowerUpObject);
            #if UNITY_EDITOR
            Debug.Log("[TutorialManager] Cleaned up previous power-up object");
            #endif
        }
        
        string targetText = needsTarget ? " Use it on the car ahead!" : "";
        SetTutorialText($"Drive forward to collect the {powerUpName}!{targetText}");
        
        currentPowerUpObject = SpawnPowerUpAhead(powerUpType);
        
        // Store power-up spawn position and initial count
        if (GameController.PlayerCar != null)
        {
            powerUpSpawnPosition = GameController.PlayerCar.PositioningCar.ProgressDistance + powerUpSpawnDistance;
            PowerUpSystem powerUpSystem = GameController.PlayerCar.GetComponent<PowerUpSystem>();
            if (powerUpSystem != null)
            {
                initialPowerUpCount = powerUpSystem.GetPowerUpCount();
            }
            #if UNITY_EDITOR
            Debug.Log($"[TutorialManager] Power-up spawned at position {powerUpSpawnPosition:F1}m");
            #endif
        }
        
        // Wait for player to collect power-up (with respawn if they miss it)
        yield return StartCoroutine(WaitForPowerUpCollection());

        if (powerUpType == PowerUpType.Mine)
        {
            SetTutorialRearMirror(true);
        }
        
        // Clean up the collected power-up object
        if (currentPowerUpObject != null)
        {
            Destroy(currentPowerUpObject);
            currentPowerUpObject = null;
            #if UNITY_EDITOR
            Debug.Log("[TutorialManager] Cleaned up collected power-up object");
            #endif
        }
        
        // FREEZE to show collection success message
        FreezePlayerCar();
        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Car FROZEN for {powerUpName} collection message");
        #endif
        
        SetTutorialText($"Perfect! You collected {powerUpName}!");
        yield return StartCoroutine(WaitForReadOrTap(1f));

        // Step 3: Instruct to use power-up (already PAUSED, just update message)
        string usageText = needsTarget
            ? $"Now press the power-up button to use {powerUpName} on the car ahead!"
            : $"Now press the power-up button to activate {powerUpName}!";
        SetTutorialText(usageText);

        yield return StartCoroutine(WaitForReadOrTap(1.5f));
        
        // ENABLE power-up usage only now
        PowerUpSystem.AllowPowerUpUsage = true;
        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Power-up usage ENABLED for {powerUpName}");
        #endif
        
        // Unfreeze for usage
        UnfreezePlayerCar();
        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Car UNFROZEN - use {powerUpName}");
        #endif
        
        // Store collection position
        if (GameController.PlayerCar != null)
        {
            powerUpCollectionPosition = GameController.PlayerCar.PositioningCar.ProgressDistance;
        }
        
        // Wait for player to use power-up. Triple Missile is special — fire 3 missiles
        // with a pause + "fire next" instruction between each shot.
        if (powerUpType == PowerUpType.TripleMissile)
        {
            yield return StartCoroutine(WaitForTripleMissileSequence());
        }
        else
        {
            yield return StartCoroutine(WaitForPowerUpUsage());
        }

        if (powerUpType == PowerUpType.Mine)
        {
            yield return StartCoroutine(WaitForMineDropMirrorMoment());
            SetTutorialRearMirror(false);
        }
        
        // Store position where power-up was used
        if (GameController.PlayerCar != null)
        {
            powerUpUsagePosition = GameController.PlayerCar.PositioningCar.ProgressDistance;
            #if UNITY_EDITOR
            Debug.Log($"[TutorialManager] Power-up used at position {powerUpUsagePosition:F1}m");
            #endif
        }
        
        // DISABLE power-up usage after it's used
        PowerUpSystem.AllowPowerUpUsage = false;
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Power-up usage BLOCKED again after usage");
        #endif
        
        // Let player travel 100m after using power-up before showing completion
        SetTutorialText($"Good! Now drive forward...");
        yield return StartCoroutine(WaitForPostPowerUpTravel());
        
        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Player traveled {postPowerUpTravelDistance}m after power-up usage");
        #endif
        
        // Special handling for Nitro: Gradually slow down after boost ends
        if (powerUpType == PowerUpType.Nitro)
        {
            #if UNITY_EDITOR
            Debug.Log("[TutorialManager] NITRO ended - applying gradual slowdown");
            #endif
            SetTutorialText($"Nitro boost ending...");
            yield return StartCoroutine(NitroSlowDownEffect());
        }
        
        // Clean up dummy car if spawned
        if (currentDummyCar != null)
        {
            Destroy(currentDummyCar);
            currentDummyCar = null;
            #if UNITY_EDITOR
            Debug.Log($"[TutorialManager] Dummy car removed after {powerUpName} tutorial");
            #endif
        }
        
        // Step 4: Completion (FREEZE to read completion message)
        FreezePlayerCar();
        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Car FROZEN for {powerUpName} completion message");
        #endif
        
        SetTutorialText($"Excellent! You've mastered the {powerUpName}!");
        yield return StartCoroutine(WaitForReadOrTap(1f));
        
        // Unfreeze for next case
        UnfreezePlayerCar();
        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Car UNFROZEN - moving to next tutorial");
        
        Debug.Log($"[TutorialManager] PowerUp case completed: {powerUpName}");
        #endif
        
        // Keep power-up usage blocked for next tutorial case
        PowerUpSystem.AllowPowerUpUsage = false;
        SetTutorialRearMirror(false);
    }

    /// <summary>
    /// Final case: stage a shunt hit on the player so they fly into the air, then
    /// pause and prompt for "Press R to respawn". Teaches the recovery key before
    /// the tutorial completes.
    /// </summary>
    private IEnumerator Case_RespawnLesson()
    {
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Case: Respawn Lesson");
        #endif

        SetTutorialRearMirror(false);

        // Intro freeze.
        FreezePlayerCar();
        SetTutorialText("One last thing — power-ups can hit YOU too!");
        yield return StartCoroutine(WaitForReadOrTap(1.5f));

        // Capture progress BEFORE the impact so we respawn at this spot.
        float preHitProgress = 0f;
        if (GameController.PlayerCar != null && GameController.PlayerCar.PositioningCar != null)
        {
            preHitProgress = GameController.PlayerCar.PositioningCar.ProgressDistance;
        }

        // Resume so physics can launch the car.
        UnfreezePlayerCar();

        // Apply the same impulse profile that ShuntRedPowerUp/WaypointMissile uses
        // when it hits a car (rear-applied forward + up + flip torque).
        ApplyShuntImpactToPlayer();

        // Let the car arc through the air for a moment before the prompt freezes
        // everything mid-flight. WaitForSecondsRealtime keeps timing predictable
        // even though Time.timeScale is currently 1.
        yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, respawnLessonAirborneSeconds));

        // Hard pause mid-air and prompt for R.
        FreezePlayerCar();
        SetTutorialText("You've been hit!\nPress R to respawn.");

        // Wait for R (works during Time.timeScale = 0 because Input still polls).
        yield return StartCoroutine(WaitForRespawnKey());

        // Respawn at the spot just before the impact (not race start).
        RespawnPlayerCar(preHitProgress);

        SetTutorialText("Nice — you respawned! Use respawn any time you crash.");
        yield return StartCoroutine(WaitForReadOrTap(1.5f));

        UnfreezePlayerCar();

        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Respawn lesson completed");
        #endif
    }

    /// <summary>
    /// Apply the shunt impulse (forward + up at the rear, plus a flip torque) to
    /// the player car. Mirrors WaypointMissile.ApplyImpactToRigidbody so the
    /// staged hit feels identical to a real Shunt Red impact.
    /// </summary>
    private void ApplyShuntImpactToPlayer()
    {
        CarController car = GameController.PlayerCar;
        if (car == null || car.RB == null)
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[TutorialManager] Cannot stage shunt: PlayerCar / Rigidbody missing");
            #endif
            return;
        }

        Vector3 forwardForce = car.transform.forward * respawnLessonForwardForce;
        Vector3 upwardForce = Vector3.up * respawnLessonUpwardForce;
        Vector3 forcePoint = car.transform.position - car.transform.forward * 2f;
        Vector3 flipTorque = car.transform.right * respawnLessonFlipTorque;

        car.RB.AddForceAtPosition(forwardForce + upwardForce, forcePoint, ForceMode.Impulse);
        car.RB.AddTorque(flipTorque, ForceMode.Impulse);

        PowerUpSystem ps = car.GetComponent<PowerUpSystem>();
        if (ps != null)
        {
            ps.TriggerHitVignetteEffect();
        }

        CameraShakeUtility.ShakeCamera(0.5f, 0.4f);

        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Staged shunt applied to player car");
        #endif
    }

    /// <summary>
    /// Wait until the player presses R, the controller north-face button, or
    /// taps the on-screen Restart-Car UI button (Android). Polls on unscaled
    /// time so it works while the world is paused for the prompt.
    /// </summary>
    private IEnumerator WaitForRespawnKey()
    {
        bool uiButtonTapped = false;
        Button restartButton = tutorialRespawnButton;
        UnityEngine.Events.UnityAction listener = null;
        bool hadAssignedButton = restartButton != null;
        bool previousActiveSelf = false;
        bool previousInteractable = false;

        if (restartButton == null)
        {
            InGameMenu menu = FindObjectOfType<InGameMenu>(true);
            if (menu != null) restartButton = menu.RestartCarButtonRef;
        }

        if (restartButton != null)
        {
            previousActiveSelf = restartButton.gameObject.activeSelf;
            previousInteractable = restartButton.interactable;
            restartButton.gameObject.SetActive(true);
            restartButton.interactable = true;
            listener = () => uiButtonTapped = true;
            restartButton.onClick.AddListener(listener);
        }

        // Skip the first frame so a stale tap/click from the previous prompt
        // ("One last thing…") can't bleed through and dismiss this one.
        yield return null;

        try
        {
            while (true)
            {
                if (Input.GetKeyDown(KeyCode.R) || CrossPlatformInput.GetButtonNorth() || uiButtonTapped)
                {
                    yield break;
                }

                // Mobile fallback: if a UI overlay (tutorial panel raycast target,
                // wheel-control area, blocker image) is sitting on top of the
                // on-screen Restart-Car button, the button's onClick never fires.
                // Accept any fresh tap/click on the screen as the respawn signal —
                // same pattern WaitForReadOrTap uses for the other prompts.
                if (DetectFreshTap())
                {
                    yield break;
                }

                yield return null;
            }
        }
        finally
        {
            if (restartButton != null && listener != null)
            {
                restartButton.onClick.RemoveListener(listener);
            }

            if (restartButton != null && hadAssignedButton)
            {
                restartButton.interactable = previousInteractable;
                restartButton.gameObject.SetActive(previousActiveSelf);
            }
        }
    }

    // ==================== HELPER METHODS ====================

    private void SetTutorialRearMirror(bool active)
    {
        ResolveTutorialRearMirror();

        if (tutorialRearMirrorObject == null && tutorialRearViewMirror == null)
        {
            return;
        }

        if (tutorialRearMirrorObject != null && tutorialRearMirrorObject.activeSelf != active)
        {
            tutorialRearMirrorObject.SetActive(active);
        }

        if (active && tutorialRearViewMirror != null && !tutorialRearViewMirror.gameObject.activeSelf)
        {
            tutorialRearViewMirror.gameObject.SetActive(true);
        }

        if (tutorialRearViewMirror != null)
        {
            tutorialRearViewMirror.ToggleMirror(active);
        }

        if (!active && tutorialRearMirrorObject != null && tutorialRearMirrorObject.activeSelf)
        {
            tutorialRearMirrorObject.SetActive(false);
        }
    }

    private void ResolveTutorialRearMirror()
    {
        if (tutorialRearMirrorObject != null)
        {
            if (tutorialRearViewMirror == null)
            {
                tutorialRearViewMirror = tutorialRearMirrorObject.GetComponentInChildren<RearViewMirror>(true);
            }

            return;
        }

        if (!string.IsNullOrEmpty(tutorialRearMirrorObjectName))
        {
            GameObject[] allObjects = FindObjectsOfType<GameObject>(true);
            foreach (GameObject obj in allObjects)
            {
                if (obj.name == tutorialRearMirrorObjectName)
                {
                    tutorialRearMirrorObject = obj;
                    tutorialRearViewMirror = obj.GetComponentInChildren<RearViewMirror>(true);
                    return;
                }
            }
        }

        tutorialRearViewMirror = FindObjectOfType<RearViewMirror>(true);
        if (tutorialRearViewMirror != null)
        {
            tutorialRearMirrorObject = tutorialRearViewMirror.gameObject;
        }
    }

    private IEnumerator WaitForMineDropMirrorMoment()
    {
        PowerUpSystem powerUpSystem = GameController.PlayerCar != null
            ? GameController.PlayerCar.GetComponent<PowerUpSystem>()
            : null;

        if (powerUpSystem != null)
        {
            float timeout = Time.time + 1.5f;
            while (powerUpSystem.IsPowerUpActive() && Time.time < timeout)
            {
                yield return null;
            }
        }

        if (mineRearMirrorLingerSeconds > 0f)
        {
            yield return new WaitForSeconds(mineRearMirrorLingerSeconds);
        }
    }
    
    /// <summary>
    /// Spawn the tutorial player car using EXACTLY the same flow that GameController
    /// uses for normal-race player cars: instantiate the CarPreset's CarPrefab
    /// (a CarController), add UserControl, set color, apply regime drift + wheel
    /// friction config, register with GameController. The only deviation is that
    /// car audio is muted — tutorial doesn't play engine sounds.
    /// </summary>
    private void SpawnDefaultPlayerCarIfNeeded()
    {
        // Check if player car already exists
        if (GameController.PlayerCar != null)
        {
            #if UNITY_EDITOR
            Debug.Log("[TutorialManager] Player car already exists, no need to spawn default car");
            #endif
            return;
        }

        // Need a CarPreset with a valid CarPrefab — same data the race flow uses.
        if (defaultPlayerCarPreset == null || defaultPlayerCarPreset.CarPrefab == null)
        {
            Debug.LogError("[TutorialManager] defaultPlayerCarPreset (or its CarPrefab) is not assigned. Tutorial cannot spawn a car.");
            return;
        }

        // Get spawn position from GameController's CarPositions[0]
        Vector3 spawnPosition = Vector3.zero;
        Quaternion spawnRotation = Quaternion.identity;

        if (GameController.Instance != null)
        {
            var carPositionsField = typeof(GameController).GetField("CarPositions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (carPositionsField != null)
            {
                var carPositions = carPositionsField.GetValue(GameController.Instance) as System.Collections.Generic.List<Transform>;
                if (carPositions != null && carPositions.Count > 0 && carPositions[0] != null)
                {
                    spawnPosition = carPositions[0].position;
                    spawnRotation = carPositions[0].rotation;
                    #if UNITY_EDITOR
                    Debug.Log($"[TutorialManager] Using GameController CarPositions[0]: {spawnPosition}");
                    #endif
                }
                else
                {
                    Debug.LogWarning("[TutorialManager] CarPositions is empty or null, spawning at origin");
                }
            }
        }

        // Required for race loading after tutorial.
        WorldLoading.PlayerCar = defaultPlayerCarPreset;
        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Set WorldLoading.PlayerCar to: {defaultPlayerCarPreset.CarCaption}");
        #endif

        // === Mirror GameController.Awake's player-car spawn ===
        CarController playerCar = Instantiate(defaultPlayerCarPreset.CarPrefab, spawnPosition, spawnRotation);

        // UserControl for input
        if (playerCar.GetComponent<UserControl>() == null)
        {
            playerCar.gameObject.AddComponent<UserControl>();
        }

        // Color from preset (same as GameController.Awake)
        playerCar.SetColor(WorldLoading.SelectedColor);

        // Apply regime's drift + wheel friction configs (same as SetDriftConfigForCar)
        ApplyDriftConfigToCar(playerCar);

        // AudioListener so other game sounds (powerup pickup, UI) still work — but
        // mute the car's own AudioSources so engine / exhaust loops don't play
        // during tutorial (per design).
        if (playerCar.GetComponent<AudioListener>() == null)
        {
            playerCar.gameObject.AddComponent<AudioListener>();
        }
        MuteCarAudio(playerCar);

        // Register with GameController via reflection (private fields)
        if (GameController.Instance != null)
        {
            var playerCarField = typeof(GameController).GetField("m_PlayerCar", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allCarsField = typeof(GameController).GetField("m_AllCars", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            if (playerCarField != null)
            {
                playerCarField.SetValue(GameController.Instance, playerCar);
            }

            if (allCarsField != null)
            {
                var allCars = allCarsField.GetValue(GameController.Instance) as System.Collections.Generic.List<CarController>;
                if (allCars != null && !allCars.Contains(playerCar))
                {
                    allCars.Add(playerCar);
                }
            }

            #if UNITY_EDITOR
            Debug.Log($"[TutorialManager] ✓ Spawned + registered tutorial car '{playerCar.name}' at {spawnPosition}");
            #endif

            // Store starting position for respawning
            startingCarPosition = spawnPosition;
            startingCarRotation = spawnRotation;
        }
    }

    /// <summary>
    /// Mute every AudioSource attached to the car (engine loop, exhaust, etc.)
    /// so the tutorial scene stays quiet on the car-sound side. UI / powerup
    /// pickup sounds are unaffected because they live elsewhere.
    /// </summary>
    /// <summary>
    /// Destroy any leftover LoadingScreenUI(Clone) sitting in DontDestroyOnLoad.
    /// AttentionUI.ProceedToNextScene calls LoadingScreenUI.LoadScene which keeps
    /// the loading panel alive across the scene swap so it can fade out — but the
    /// fade can stall at 90% (depending on async-op timing) and overlap the
    /// tutorial UI. We force-clean here on tutorial scene start.
    ///
    /// Also clears the static LoadingScreenUI.Instance reference (private field)
    /// via reflection so the next LoadingScreenUI.LoadScene call (e.g. when
    /// transitioning out of the tutorial) isn't blocked by "Loading in process!".
    /// </summary>
    private void DestroyLeftoverLoadingScreens()
    {
        var screens = FindObjectsOfType<LoadingScreenUI>(true);
        for (int i = 0; i < screens.Length; i++)
        {
            if (screens[i] != null)
            {
                // Each LoadingScreenUI was created with SetInteractionSuspended(true).
                // Destroying it aborts the coroutine that would have called false — release manually.
                DriveZoneChatBootstrap.SetInteractionSuspended(false);
                Destroy(screens[i].gameObject);
            }
        }

        // Reflection: clear the private static `Instance` field on LoadingScreenUI.
        var instanceField = typeof(LoadingScreenUI).GetField("Instance",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        if (instanceField != null)
        {
            instanceField.SetValue(null, null);
        }

        // Also force IsLoaded = true so any coroutine still waiting on it can finish.
        var isLoadedProp = typeof(LoadingScreenUI).GetProperty("IsLoaded",
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        if (isLoadedProp != null && isLoadedProp.CanWrite)
        {
            isLoadedProp.SetValue(null, true);
        }
        else
        {
            // Fallback: auto-property backing field.
            var backing = typeof(LoadingScreenUI).GetField("<IsLoaded>k__BackingField",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            if (backing != null) backing.SetValue(null, true);
        }

        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Cleaned up {screens.Length} leftover LoadingScreenUI clone(s)");
        #endif
    }

    private void MuteCarAudio(CarController car)
    {
        if (car == null) return;
        var sources = car.GetComponentsInChildren<AudioSource>(true);
        for (int i = 0; i < sources.Length; i++)
        {
            if (sources[i] == null) continue;
            sources[i].mute = true;
            sources[i].playOnAwake = false;
            if (sources[i].isPlaying) sources[i].Stop();
        }

        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Muted {sources.Length} car AudioSource(s) for tutorial");
        #endif
    }
    
    /// <summary>
    /// Apply RegimeSettings.CarDriftConfig + wheel friction configs to the car
    /// (mirrors GameController.SetDriftConfigForCar). The tutorial spawns its own
    /// player car so this normally-implicit step has to be done explicitly here.
    /// </summary>
    private void ApplyDriftConfigToCar(CarController car)
    {
        if (car == null) return;
        var regime = WorldLoading.RegimeSettings;
        if (regime == null)
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[TutorialManager] No RegimeSettings to apply; car will use prefab defaults (may drift too much).");
            #endif
            return;
        }

        // Configs and Wheel are value-type structs — no null check needed (and not allowed).
        // Mirror GameController.SetDriftConfigForCar exactly.
        car.SetCarDriftConfig(regime.CarDriftConfig);
        car.GetFrontLeftWheel.UpdateFrictionConfig(regime.FrontWheelsConfig);
        car.GetFrontRightWheel.UpdateFrictionConfig(regime.FrontWheelsConfig);
        car.GetRearLeftWheel.UpdateFrictionConfig(regime.RearWheelsConfig);
        car.GetRearRightWheel.UpdateFrictionConfig(regime.RearWheelsConfig);

        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Applied drift+friction config from regime '{regime.name}' to tutorial car");
        #endif
    }

    /// <summary>
    /// Respawn player car. Without arguments, respawns at the original race start
    /// position. Pass a track progress (meters along the waypoint circuit) to respawn
    /// just before that point — e.g. the missed power-up.
    /// </summary>
    private void RespawnPlayerCar(float trackProgressOverride = -1f)
    {
        if (GameController.PlayerCar == null)
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[TutorialManager] Cannot respawn: PlayerCar is null");
            #endif
            return;
        }

        // Default: race start position.
        Vector3 spawnPos = startingCarPosition;
        Quaternion spawnRot = startingCarRotation;
        float resetProgress = playerStartPosition;

        // Override: spawn near a specific track progress (e.g. 20m before the missed power-up).
        if (trackProgressOverride >= 0f)
        {
            WaypointCircuit circuit = PositioningSystem.PositioningAndAiPath;
            if (circuit != null)
            {
                WaypointCircuit.RoutePoint rp = circuit.GetRoutePoint(trackProgressOverride);
                spawnPos = rp.position;
                spawnPos.y = startingCarPosition.y; // keep ground height stable
                spawnRot = Quaternion.LookRotation(rp.direction);
                resetProgress = trackProgressOverride;
                #if UNITY_EDITOR
                Debug.Log($"[TutorialManager] Respawn override at track progress {trackProgressOverride:F1}m");
                #endif
            }
        }

        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] 🔄 RESPAWNING player car at {spawnPos}");
        #endif

        // Reset position and rotation
        GameController.PlayerCar.RB.MovePosition(spawnPos);
        GameController.PlayerCar.RB.MoveRotation(spawnRot);

        // Reset velocity
        GameController.PlayerCar.RB.velocity = Vector3.zero;
        GameController.PlayerCar.RB.angularVelocity = Vector3.zero;

        // Reset progress distance using reflection
        var positioningCar = GameController.PlayerCar.PositioningCar;
        if (positioningCar != null)
        {
            var progressDistanceProperty = typeof(PositioningCar).GetProperty("ProgressDistance");
            if (progressDistanceProperty != null)
            {
                progressDistanceProperty.SetValue(positioningCar, resetProgress);
                #if UNITY_EDITOR
                Debug.Log($"[TutorialManager] Reset ProgressDistance to {resetProgress:F1}m");
                #endif
            }
        }
        
        // Clear any collected power-ups from inventory
        PowerUpSystem powerUpSystem = GameController.PlayerCar.GetComponent<PowerUpSystem>();
        if (powerUpSystem != null)
        {
            powerUpSystem.ClearPowerUpInventory();
            #if UNITY_EDITOR
            Debug.Log("[TutorialManager] Cleared collected power-ups from inventory");
            #endif
        }
        
        // Clean up any active power-ups
        if (currentPowerUpObject != null)
        {
            Destroy(currentPowerUpObject);
            currentPowerUpObject = null;
        }
        
        // Clean up dummy car
        if (currentDummyCar != null)
        {
            Destroy(currentDummyCar);
            currentDummyCar = null;
        }
        
        // Disable power-up usage when respawning (will be re-enabled when tutorial allows it)
        PowerUpSystem.AllowPowerUpUsage = false;
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Power-up usage BLOCKED after respawn");
        
        Debug.Log("[TutorialManager] ✓ Car respawned successfully");
        #endif
    }
    
    /// <summary>
    /// Wait for player to collect power-up, respawn if they miss it
    /// </summary>
    private IEnumerator WaitForPowerUpCollection()
    {
        float maxMissDistance = 30f; // Max distance beyond power-up before respawn

        while (!HasCollectedPowerUp())
        {
            yield return null;

            // Re-check after yield — collection may have happened on the trigger
            // event during the Update phase that just ran.
            if (HasCollectedPowerUp()) break;

            // Check if player went too far past the power-up without collecting
            if (GameController.PlayerCar != null)
            {
                float currentDistance = GameController.PlayerCar.PositioningCar.ProgressDistance;
                float distancePastPowerUp = currentDistance - powerUpSpawnPosition;
                
                if (distancePastPowerUp > maxMissDistance)
                {
                    #if UNITY_EDITOR
                    Debug.LogWarning($"[TutorialManager] Player missed power-up! Went {distancePastPowerUp:F1}m past it. Respawning...");
                    #endif
                    SetTutorialText("You missed the power-up! Respawning...");
                    yield return StartCoroutine(WaitForReadOrTap(1f));

                    // Respawn 20m before where the power-up is — not at race start.
                    float collectRetryProgress = Mathf.Max(0f, powerUpSpawnPosition - 20f);
                    RespawnPlayerCar(collectRetryProgress);

                    // Re-spawn power-up at the same track location (powerUpSpawnPosition is unchanged).
                    if (currentPowerUpObject != null)
                    {
                        Destroy(currentPowerUpObject);
                    }
                    currentPowerUpObject = SpawnPowerUpAhead(currentPowerUpType);

                    // Re-spawn dummy car for attack power-ups (Missile / Shunt / Barge).
                    // RespawnPlayerCar already destroyed the old one; we just need a fresh one
                    // ahead of the new player position.
                    if (currentCaseNeedsTarget)
                    {
                        currentDummyCar = SpawnDummyCar();
                    }

                    // Update spawn position relative to the new player position.
                    powerUpSpawnPosition = GameController.PlayerCar.PositioningCar.ProgressDistance + powerUpSpawnDistance;

                    SetTutorialText("Try again! Drive forward to collect the power-up!");
                    yield return StartCoroutine(WaitForReadOrTap(0.8f));
                }
            }
        }
    }
    
    /// <summary>
    /// Wait for player to use power-up, respawn if they don't use it
    /// </summary>
    private IEnumerator WaitForPowerUpUsage()
    {
        float maxDistanceWithoutUsing = 80f; // Max distance to travel without using power-up

        while (!HasUsedPowerUp())
        {
            yield return null;

            // CRITICAL: re-check immediately after the yield. If the player pressed
            // the use button during this frame's Update, the count has already dropped.
            // Without this we'd run the distance check below and possibly trigger a
            // respawn for a player who actually DID use the power-up (e.g. nitro
            // boost shot the car past 80m in the very frame it activated).
            if (HasUsedPowerUp()) break;

            // Check if player traveled too far without using power-up
            if (GameController.PlayerCar != null)
            {
                float currentDistance = GameController.PlayerCar.PositioningCar.ProgressDistance;
                float distanceSinceCollection = currentDistance - powerUpCollectionPosition;

                if (distanceSinceCollection > maxDistanceWithoutUsing)
                {
                    #if UNITY_EDITOR
                    Debug.LogWarning($"[TutorialManager] Player didn't use power-up! Traveled {distanceSinceCollection:F1}m. Respawning...");
                    #endif
                    SetTutorialText("You need to use the power-up! Respawning...");
                    yield return StartCoroutine(WaitForReadOrTap(1f));

                    // Respawn near the previous power-up spawn point, not at race start.
                    float useRetryProgress = Mathf.Max(0f, powerUpSpawnPosition - 20f);
                    RespawnPlayerCar(useRetryProgress);

                    // Re-spawn power-up
                    if (currentPowerUpObject != null)
                    {
                        Destroy(currentPowerUpObject);
                    }
                    currentPowerUpObject = SpawnPowerUpAhead(currentPowerUpType);

                    // Re-spawn dummy car for attack power-ups (Missile / Shunt / Barge).
                    // The earlier dummy was destroyed by RespawnPlayerCar; recreate ahead
                    // of the new player position so the player has a target on retry.
                    if (currentCaseNeedsTarget)
                    {
                        currentDummyCar = SpawnDummyCar();
                    }

                    // Update positions
                    powerUpSpawnPosition = GameController.PlayerCar.PositioningCar.ProgressDistance + powerUpSpawnDistance;

                    SetTutorialText("Try again! Collect and use the power-up!");
                    yield return StartCoroutine(WaitForReadOrTap(0.8f));

                    // Wait for collection again
                    yield return StartCoroutine(WaitForPowerUpCollection());

                    // Show collected message
                    FreezePlayerCar();
                    SetTutorialText("Perfect! You collected the power-up!");
                    yield return StartCoroutine(WaitForReadOrTap(1f));

                    SetTutorialText("Now press the power-up button to use it!");
                    yield return StartCoroutine(WaitForReadOrTap(1.5f));
                    
                    // Re-enable power-up usage for this attempt
                    PowerUpSystem.AllowPowerUpUsage = true;
                    #if UNITY_EDITOR
                    Debug.Log("[TutorialManager] Power-up usage RE-ENABLED after respawn");
                    #endif
                    
                    UnfreezePlayerCar();
                    powerUpCollectionPosition = GameController.PlayerCar.PositioningCar.ProgressDistance;
                }
            }
        }
    }
    
    /// <summary>
    /// Triple Missile sequence — pause + instruct between each of the 3 shots.
    /// If the player drives too far without firing the next missile, the
    /// remaining missiles are ejected from the inventory and the player respawns
    /// behind the powerup to retry from scratch.
    /// </summary>
    private IEnumerator WaitForTripleMissileSequence()
    {
        var ps = GameController.PlayerCar != null
            ? GameController.PlayerCar.GetComponent<PowerUpSystem>()
            : null;
        if (ps == null)
        {
            yield break;
        }

        const float maxDistanceBetweenShots = 80f;

        int firedCount = 0;
        int lastRemaining = 3;
        bool shotJustFired = false;

        // Subscribe to per-missile fire events.
        PowerUpSystem.OnTripleMissileUpdate handler = (slotIndex, remaining) =>
        {
            if (remaining < lastRemaining)
            {
                firedCount += (lastRemaining - remaining);
                lastRemaining = remaining;
                shotJustFired = true;
            }
        };
        ps.TripleMissileUpdateEvent += handler;

        // The "anchor" position is reset after each shot so the 80m budget
        // applies to "since last fire" not "since collection".
        float anchorProgress = GameController.PlayerCar.PositioningCar.ProgressDistance;

        while (firedCount < 3)
        {
            yield return null;

            // Player just fired one of the missiles this frame — pause and prompt.
            if (shotJustFired)
            {
                shotJustFired = false;

                if (firedCount < 3)
                {
                    int remaining = 3 - firedCount;
                    FreezePlayerCar();
                    SetTutorialText(remaining == 1
                        ? "Good shot!\nNow fire the LAST missile."
                        : $"Good shot!\nNow fire the next missile ({remaining} left).");

                    yield return StartCoroutine(WaitForTap());
                    UnfreezePlayerCar();

                    // Reset budget for the next fire window.
                    if (GameController.PlayerCar != null)
                    {
                        anchorProgress = GameController.PlayerCar.PositioningCar.ProgressDistance;
                    }
                }
                continue;
            }

            // Distance budget — if player drove past without firing the next shot,
            // eject the remaining triple missile and run a full retry.
            if (GameController.PlayerCar != null)
            {
                float traveled = GameController.PlayerCar.PositioningCar.ProgressDistance - anchorProgress;
                if (traveled > maxDistanceBetweenShots)
                {
                    #if UNITY_EDITOR
                    Debug.LogWarning($"[TutorialManager] Triple Missile abandoned after {firedCount} shot(s). Respawning.");
                    #endif

                    // Stop receiving fire events while we tear down the state.
                    ps.TripleMissileUpdateEvent -= handler;
                    handler = null;

                    SetTutorialText("You missed! Respawning...");
                    yield return StartCoroutine(WaitForReadOrTap(1f));

                    // Eject all triple-missile entries from the inventory.
                    ClearAllPowerUpsFromInventory(ps);

                    // Respawn before the powerup, recreate it and the dummy.
                    float retry = Mathf.Max(0f, powerUpSpawnPosition - 20f);
                    RespawnPlayerCar(retry);

                    if (currentPowerUpObject != null)
                    {
                        Destroy(currentPowerUpObject);
                    }
                    currentPowerUpObject = SpawnPowerUpAhead(currentPowerUpType);

                    if (currentCaseNeedsTarget)
                    {
                        currentDummyCar = SpawnDummyCar();
                    }

                    powerUpSpawnPosition = GameController.PlayerCar.PositioningCar.ProgressDistance + powerUpSpawnDistance;

                    SetTutorialText("Try again! Collect and fire all 3 missiles.");
                    yield return StartCoroutine(WaitForReadOrTap(0.8f));

                    // Reset state for fresh attempt.
                    firedCount = 0;
                    lastRemaining = 3;
                    shotJustFired = false;

                    // Wait for the player to collect the new triple missile.
                    yield return StartCoroutine(WaitForPowerUpCollection());

                    FreezePlayerCar();
                    SetTutorialText("Perfect! You collected the Triple Missile!");
                    yield return StartCoroutine(WaitForReadOrTap(1f));

                    SetTutorialText("Press the power-up button to fire the FIRST missile.");
                    yield return StartCoroutine(WaitForReadOrTap(1.5f));

                    PowerUpSystem.AllowPowerUpUsage = true;
                    UnfreezePlayerCar();

                    // Re-subscribe and reset anchor.
                    handler = (slotIndex, remaining) =>
                    {
                        if (remaining < lastRemaining)
                        {
                            firedCount += (lastRemaining - remaining);
                            lastRemaining = remaining;
                            shotJustFired = true;
                        }
                    };
                    ps.TripleMissileUpdateEvent += handler;
                    anchorProgress = GameController.PlayerCar.PositioningCar.ProgressDistance;
                }
            }
        }

        if (handler != null)
        {
            ps.TripleMissileUpdateEvent -= handler;
        }
    }

    /// <summary>
    /// Force-clear every power-up in the player's inventory. Used by the Triple
    /// Missile retry to discard any partially-used triple missile entries before
    /// a fresh collection.
    /// </summary>
    private void ClearAllPowerUpsFromInventory(PowerUpSystem ps)
    {
        if (ps == null) return;
        ps.ClearPowerUpInventory();
    }

    /// <summary>
    /// Wait for player to travel required distance after using power-up
    /// </summary>
    private IEnumerator WaitForPostPowerUpTravel()
    {
        // This should always complete naturally, but we keep it as coroutine for consistency
        yield return new WaitUntil(() => HasTraveledSincePowerUpUsage());
    }
    
    /// <summary>
    /// Pause the game while showing tutorial instructions (Time.timeScale = 0).
    /// Physics, animations, and AI all stop. Tutorial coroutines must use
    /// WaitForSecondsRealtime so messages keep advancing on real time.
    /// </summary>
    private void FreezePlayerCar()
    {
        if (GameController.PlayerCar == null)
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[TutorialManager] Cannot pause: PlayerCar is null");
            #endif
            return;
        }

        // Disable user control so input doesn't queue up while paused.
        UserControl userControl = GameController.PlayerCar.GetComponent<UserControl>();
        if (userControl != null)
        {
            userControl.enabled = false;
        }

        // Hard pause — better UX than the old slow-motion (which felt like braking).
        Time.timeScale = 0f;

        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] ⏸ Game PAUSED for instruction (Time.timeScale = 0)");
        #endif
    }

    /// <summary>
    /// Resume the game after the player has read the instruction.
    /// </summary>
    private void UnfreezePlayerCar()
    {
        if (GameController.PlayerCar == null)
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[TutorialManager] Cannot resume: PlayerCar is null");
            #endif
            return;
        }

        UserControl userControl = GameController.PlayerCar.GetComponent<UserControl>();
        if (userControl != null)
        {
            userControl.enabled = true;
        }

        Time.timeScale = 1f;

        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] ▶ Game RESUMED (Time.timeScale = 1)");
        #endif
    }

    /// <summary>
    /// Wait for `seconds` real-time, OR until the player taps the screen / clicks
    /// to dismiss the instruction early. Works correctly during Time.timeScale = 0
    /// because it uses unscaled time.
    /// </summary>
    private IEnumerator WaitForReadOrTap(float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            if (DetectFreshTap()) yield break;
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    /// <summary>
    /// Wait indefinitely until the player taps. Used for screens that should
    /// not auto-advance (e.g. the welcome screen).
    /// </summary>
    private IEnumerator WaitForTap()
    {
        while (true)
        {
            if (DetectFreshTap()) yield break;
            yield return null;
        }
    }

    /// <summary>
    /// True only on the frame the player produces a fresh primary tap (mouse
    /// click or touch began). Held powerup buttons / wheel inputs are ignored
    /// so they can't accidentally dismiss instruction screens.
    /// </summary>
    private bool DetectFreshTap()
    {
        if (Input.GetMouseButtonDown(0)) return true;
        for (int i = 0; i < Input.touchCount; i++)
        {
            if (Input.GetTouch(i).phase == TouchPhase.Began) return true;
        }
        return false;
    }
    
    /// <summary>
    /// Nitro slowdown effect - gradually reduce speed after nitro boost ends
    /// </summary>
    private IEnumerator NitroSlowDownEffect()
    {
        if (GameController.PlayerCar == null) yield break;
        
        Rigidbody rb = GameController.PlayerCar.RB;
        if (rb == null) yield break;
        
        // Store initial velocity magnitude
        float initialSpeed = rb.velocity.magnitude;
        float targetSpeed = initialSpeed * 0.5f; // Slow down to 50% of nitro speed
        float duration = 2.5f; // Gradual slowdown over 2.5 seconds
        float elapsed = 0f;
        
        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Nitro slowdown: {initialSpeed:F1} → {targetSpeed:F1} over {duration}s");
        #endif
        
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            
            // Smooth deceleration curve (ease out)
            t = 1f - Mathf.Pow(1f - t, 2f);
            
            float currentSpeed = Mathf.Lerp(initialSpeed, targetSpeed, t);
            
            // Apply the speed while maintaining direction
            if (rb.velocity.magnitude > 0.1f)
            {
                rb.velocity = rb.velocity.normalized * currentSpeed;
            }
            
            yield return null;
        }
        
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Nitro slowdown complete");
        #endif
    }
    
    /// <summary>
    /// Set tutorial instruction text
    /// </summary>
    private void SetTutorialText(string text)
    {
        if (tutorialText != null)
        {
            tutorialText.text = text;
            #if UNITY_EDITOR
            Debug.Log($"[TutorialManager] Tutorial Text: {text}");
            #endif
        }
    }
    

    
    /// <summary>
    /// Check if player has traveled required distance
    /// </summary>
    private bool HasTraveledRequiredDistance()
    {
        if (GameController.PlayerCar == null) return false;
        
        float currentDistance = GameController.PlayerCar.PositioningCar.ProgressDistance;
        float traveled = currentDistance - playerStartPosition;
        
        return traveled >= movementDistance;
    }
    
    /// <summary>
    /// Update movement case - show progress
    /// </summary>
    private void UpdateCase_Movement()
    {
        if (GameController.PlayerCar == null) return;
        
        float currentDistance = GameController.PlayerCar.PositioningCar.ProgressDistance;
        float traveled = currentDistance - playerStartPosition;
        float remaining = Mathf.Max(0, movementDistance - traveled);
        
        if (remaining > 0 && tutorialText != null)
        {
            tutorialText.text = $"Keep driving! {remaining:F0}m remaining";
        }
    }
    
    /// <summary>
    /// Spawn a power-up ahead of the player using waypoint circuit
    /// </summary>
    private GameObject SpawnPowerUpAhead(PowerUpType powerUpType)
    {
        if (GameController.PlayerCar == null)
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[TutorialManager] Cannot spawn power-up: PlayerCar missing");
            #endif
            return null;
        }
        
        // Select appropriate prefab based on power-up type
        GameObject prefabToSpawn = null;
        
        switch (powerUpType)
        {
            case PowerUpType.Nitro:
                prefabToSpawn = nitroPowerUpPrefab;
                #if UNITY_EDITOR
                Debug.Log("[TutorialManager] Selected NITRO prefab");
                #endif
                break;
            case PowerUpType.Shield:
                prefabToSpawn = shieldPowerUpPrefab;
                #if UNITY_EDITOR
                Debug.Log("[TutorialManager] Selected SHIELD prefab");
                #endif
                break;
            case PowerUpType.Missile:
                prefabToSpawn = missilePowerUpPrefab;
                #if UNITY_EDITOR
                Debug.Log("[TutorialManager] Selected MISSILE prefab");
                #endif
                break;
            case PowerUpType.Mine:
                prefabToSpawn = minePowerUpPrefab;
                #if UNITY_EDITOR
                Debug.Log("[TutorialManager] Selected MINE prefab");
                #endif
                break;
            case PowerUpType.ShuntRed:
                prefabToSpawn = shuntPowerUpPrefab;
                #if UNITY_EDITOR
                Debug.Log("[TutorialManager] Selected SHUNT RED prefab");
                #endif
                break;
            case PowerUpType.Barge:
                prefabToSpawn = bargePowerUpPrefab;
                #if UNITY_EDITOR
                Debug.Log("[TutorialManager] Selected BARGE prefab");
                #endif
                break;
            case PowerUpType.ThunderShock:
                prefabToSpawn = thunderShockPowerUpPrefab;
                #if UNITY_EDITOR
                Debug.Log("[TutorialManager] Selected THUNDER SHOCK prefab");
                #endif
                break;
            default:
                #if UNITY_EDITOR
                Debug.LogWarning($"[TutorialManager] No prefab assigned for {powerUpType}");
                #endif
                break;
        }
        
        if (prefabToSpawn == null)
        {
            Debug.LogError($"[TutorialManager] Power-up prefab for {powerUpType} is NULL! Please assign it in the inspector.");
            return null;
        }
        
        // Get waypoint circuit for proper track positioning
        WaypointCircuit circuit = PositioningSystem.PositioningAndAiPath;
        Vector3 spawnPosition;
        Vector3 spawnRight;
        Vector3 routeCenterPosition;
        
        if (circuit != null)
        {
            // Get player's current track progress
            float playerProgress = GameController.PlayerCar.PositioningCar.ProgressDistance;
            
            // Calculate spawn position ahead on the track
            float spawnProgress = playerProgress + powerUpSpawnDistance;
            
            // Get the waypoint position at that distance and preserve the player's
            // current lateral offset so the pickup appears in the same lane.
            WaypointCircuit.RoutePoint routePoint = circuit.GetRoutePoint(spawnProgress);
            spawnPosition = GetLaneAlignedPosition(circuit, routePoint, playerProgress);
            spawnPosition.y += tutorialPowerUpHeightOffset;
            spawnRight = Vector3.Cross(Vector3.up, routePoint.direction).normalized;
            routeCenterPosition = routePoint.position;
            
            #if UNITY_EDITOR
            Debug.Log($"[TutorialManager] Spawning {powerUpType} at waypoint (progress: {spawnProgress:F1}m, position: {spawnPosition})");
            #endif
        }
        else
        {
            // Fallback: spawn ahead of player using forward direction
            #if UNITY_EDITOR
            Debug.LogWarning("[TutorialManager] WaypointCircuit not found, using fallback spawn method");
            #endif
            spawnPosition = GameController.PlayerCar.transform.position + 
                            GameController.PlayerCar.transform.forward * powerUpSpawnDistance;
            spawnPosition.y += tutorialPowerUpHeightOffset;
            spawnRight = GameController.PlayerCar.transform.right;
            spawnRight.y = 0f;
            spawnRight.Normalize();
            routeCenterPosition = spawnPosition;
        }
        
        if (spawnRight.sqrMagnitude < 0.001f)
        {
            spawnRight = Vector3.right;
        }

        GameObject powerUp = SpawnPowerUpGroup(prefabToSpawn, powerUpType, spawnPosition, spawnRight, routeCenterPosition);
        
        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] ✓ Spawned {powerUpType} power-up at {spawnPosition}");
        #endif
        
        return powerUp;
    }

    private GameObject SpawnPowerUpGroup(GameObject prefabToSpawn, PowerUpType powerUpType, Vector3 centerPosition, Vector3 rightDirection, Vector3 routeCenterPosition)
    {
        int spawnCount = TutorialPowerUpSpawnCount;
        float laneSpacing;
        Vector3 groupCenterPosition = GetPowerUpGroupCenterPosition(centerPosition, routeCenterPosition, rightDirection, spawnCount, out laneSpacing);

        GameObject group = new GameObject($"TutorialPowerUps_{powerUpType}");
        group.transform.position = groupCenterPosition;

        float startOffset = -((spawnCount - 1) * laneSpacing) * 0.5f;

        for (int i = 0; i < spawnCount; i++)
        {
            float lateralOffset = startOffset + (i * laneSpacing);
            Vector3 pickupPosition = groupCenterPosition + rightDirection * lateralOffset;

            GameObject pickup = Instantiate(prefabToSpawn, pickupPosition, Quaternion.identity);
            pickup.transform.SetParent(group.transform, true);
        }

        return group;
    }

    private Vector3 GetPowerUpGroupCenterPosition(Vector3 desiredCenterPosition, Vector3 routeCenterPosition, Vector3 rightDirection, int spawnCount, out float laneSpacing)
    {
        laneSpacing = Mathf.Max(0f, tutorialPowerUpLaneSpacing);

        if (!alignPowerUpsToPlayerLane || rightDirection.sqrMagnitude < 0.001f || spawnCount <= 1)
        {
            return desiredCenterPosition;
        }

        float maxLaneOffset = Mathf.Max(0f, maxPowerUpLaneOffset);
        if (maxLaneOffset <= 0f)
        {
            return desiredCenterPosition;
        }

        float maxSpacingInsideLane = (maxLaneOffset * 2f) / (spawnCount - 1);
        laneSpacing = Mathf.Min(laneSpacing, maxSpacingInsideLane);

        float originalY = desiredCenterPosition.y;
        float halfGroupWidth = ((spawnCount - 1) * laneSpacing) * 0.5f;
        float desiredLateralOffset = Vector3.Dot(desiredCenterPosition - routeCenterPosition, rightDirection);
        float minCenterOffset = -maxLaneOffset + halfGroupWidth;
        float maxCenterOffset = maxLaneOffset - halfGroupWidth;
        float centerOffset = minCenterOffset <= maxCenterOffset
            ? Mathf.Clamp(desiredLateralOffset, minCenterOffset, maxCenterOffset)
            : 0f;

        Vector3 adjustedCenterPosition = routeCenterPosition + rightDirection * centerOffset;
        adjustedCenterPosition.y = originalY;
        return adjustedCenterPosition;
    }

    private Vector3 GetLaneAlignedPosition(WaypointCircuit circuit, WaypointCircuit.RoutePoint routePoint, float playerProgress)
    {
        if (!alignPowerUpsToPlayerLane || circuit == null || GameController.PlayerCar == null)
        {
            return routePoint.position;
        }

        WaypointCircuit.RoutePoint playerRoutePoint = circuit.GetRoutePoint(playerProgress);
        Vector3 playerRight = Vector3.Cross(Vector3.up, playerRoutePoint.direction).normalized;
        Vector3 spawnRight = Vector3.Cross(Vector3.up, routePoint.direction).normalized;

        if (playerRight.sqrMagnitude < 0.001f || spawnRight.sqrMagnitude < 0.001f)
        {
            return routePoint.position;
        }

        float lateralOffset = Vector3.Dot(GameController.PlayerCar.transform.position - playerRoutePoint.position, playerRight);
        lateralOffset = Mathf.Clamp(lateralOffset, -maxPowerUpLaneOffset, maxPowerUpLaneOffset);
        return routePoint.position + spawnRight * lateralOffset;
    }
    
    /// <summary>
    /// Spawn a dummy AI car ahead of the power-up for attacking power-up tutorials
    /// Spawns ahead of where the power-up will be spawned.
    /// </summary>
    private GameObject SpawnDummyCar()
    {
        if (GameController.PlayerCar == null)
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[TutorialManager] Cannot spawn dummy car: PlayerCar missing");
            #endif
            return null;
        }
        
        if (dummyCarPrefab == null)
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[TutorialManager] Dummy car prefab not assigned!");
            #endif
            return null;
        }
        
        // Get waypoint circuit for proper track positioning
        WaypointCircuit circuit = PositioningSystem.PositioningAndAiPath;
        Vector3 spawnPosition;
        Quaternion spawnRotation;
        float targetDummySpawnDistance = currentPowerUpType == PowerUpType.Barge
            ? Mathf.Max(0f, dummyCarSpawnDistance - bargeDummyCarBackOffset)
            : dummyCarSpawnDistance;
        
        if (circuit != null)
        {
            // Get player's current track progress
            float playerProgress = GameController.PlayerCar.PositioningCar.ProgressDistance;
            
            // Calculate spawn position: power-up distance + dummy car distance ahead.
            float dummySpawnProgress = playerProgress + powerUpSpawnDistance + targetDummySpawnDistance;
            
            // Get the waypoint position at that distance
            WaypointCircuit.RoutePoint routePoint = circuit.GetRoutePoint(dummySpawnProgress);
            spawnPosition = routePoint.position;
            spawnPosition.y = GameController.PlayerCar.transform.position.y; // Same height as player
            
            // Align rotation with track direction
            spawnRotation = Quaternion.LookRotation(routePoint.direction);
            
            #if UNITY_EDITOR
            Debug.Log($"[TutorialManager] Spawning dummy car at waypoint (progress: {dummySpawnProgress:F1}m, {targetDummySpawnDistance}m ahead of power-up)");
            #endif
        }
        else
        {
            // Fallback: spawn ahead of player using forward direction
            #if UNITY_EDITOR
            Debug.LogWarning("[TutorialManager] WaypointCircuit not found, using fallback spawn method for dummy car");
            #endif
            spawnPosition = GameController.PlayerCar.transform.position + 
                            GameController.PlayerCar.transform.forward * (powerUpSpawnDistance + targetDummySpawnDistance);
            spawnPosition.y = GameController.PlayerCar.transform.position.y;
            spawnRotation = GameController.PlayerCar.transform.rotation;
        }
        
        GameObject dummyCar = Instantiate(dummyCarPrefab, spawnPosition, spawnRotation);
        
        // Disable AI control on dummy car (make it stationary)
        DriftAIControl aiControl = dummyCar.GetComponent<DriftAIControl>();
        if (aiControl != null)
        {
            aiControl.enabled = false;
            #if UNITY_EDITOR
            Debug.Log("[TutorialManager] Dummy car AI disabled (stationary target)");
            #endif
        }
        
        // Also disable any other AI components
        MonoBehaviour[] aiComponents = dummyCar.GetComponents<MonoBehaviour>();
        foreach (var component in aiComponents)
        {
            if (component.GetType().Name.Contains("AI"))
            {
                component.enabled = false;
            }
        }
        
        #if UNITY_EDITOR
        Debug.Log($"[TutorialManager] Dummy car spawned at {spawnPosition}");
        #endif
        
        return dummyCar;
    }
    
    /// <summary>
    /// Check if player has collected the power-up
    /// </summary>
    private bool HasCollectedPowerUp()
    {
        if (GameController.PlayerCar == null) return false;
        
        PowerUpSystem powerUpSystem = GameController.PlayerCar.GetComponent<PowerUpSystem>();
        if (powerUpSystem == null) return false;
        
        // Check if power-up count increased
        int currentCount = powerUpSystem.GetPowerUpCount();
        return currentCount > initialPowerUpCount;
    }
    
    /// <summary>
    /// Check if player has used the power-up
    /// </summary>
    private bool HasUsedPowerUp()
    {
        if (GameController.PlayerCar == null) return false;
        
        PowerUpSystem powerUpSystem = GameController.PlayerCar.GetComponent<PowerUpSystem>();
        if (powerUpSystem == null) return false;
        
        // Check if power-up was used (count decreased back to or below initial)
        int currentCount = powerUpSystem.GetPowerUpCount();
        return currentCount <= initialPowerUpCount;
    }
    
    /// <summary>
    /// Check if player has traveled the required distance after using power-up
    /// </summary>
    private bool HasTraveledSincePowerUpUsage()
    {
        if (GameController.PlayerCar == null) return false;
        
        float currentDistance = GameController.PlayerCar.PositioningCar.ProgressDistance;
        float traveled = currentDistance - powerUpUsagePosition;
        
        return traveled >= postPowerUpTravelDistance;
    }
    
    /// <summary>
    /// Public entry point for skipping the tutorial mid-flow (used by the SKIP cheat).
    /// Halts any in-flight tutorial coroutines (waiting for taps, drives, etc.) and
    /// routes through the normal completion path so PlayerPrefs, UI, time scale,
    /// power-ups, and scene hand-off all get cleaned up exactly as if the player
    /// had finished naturally.
    /// </summary>
    public void SkipTutorial()
    {
        if (!isTutorialMode)
        {
            Debug.Log("[TutorialManager] SkipTutorial ignored — not in tutorial mode.");
            return;
        }

        Debug.Log("[TutorialManager] ========== TUTORIAL SKIPPED VIA CHEAT ==========");

        // Kill anything currently waiting on input/distance/timers so we don't
        // race with the completion path.
        StopAllCoroutines();

        CompleteTutorial();
    }

    /// <summary>
    /// Complete tutorial and load main menu
    /// </summary>
    private void CompleteTutorial()
    {
        // Always restore time scale before leaving the tutorial — defensive in case
        // the sequence ended while the world was paused.
        Time.timeScale = 1f;
        SetTutorialRearMirror(false);

        // Mark tutorial as done so it won't run again on next launch.
        PlayerPrefs.DeleteKey(KEY_TUTORIAL_STARTED);
        PlayerPrefs.SetInt(KEY_TUTORIAL_COMPLETED, 1);
        PlayerPrefs.Save();
        FirebaseCloudSaveManager.Instance?.SaveNow();

        // Hide tutorial panel
        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(false);
        }

        if (tutorialSkipButton != null)
        {
            tutorialSkipButton.onClick.RemoveListener(SkipTutorial);
            tutorialSkipButton.gameObject.SetActive(false);
        }

        SetTutorialText("Tutorial Complete!");
        
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Tutorial completed successfully - Loading Race");
        #endif
        
        // Re-enable power-up usage for the actual race
        PowerUpSystem.AllowPowerUpUsage = true;
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Power-up usage RE-ENABLED for race");
        #endif
        
        // Wait a moment then load race track
        StartCoroutine(LoadRaceAfterDelay());
    }
    
    /// <summary>
    /// Load the main menu after a short delay.
    /// </summary>
    private IEnumerator LoadRaceAfterDelay()
    {
        yield return new WaitForSeconds(2f);

        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Tutorial done — loading " + postTutorialSceneName);
        #endif

        // Tutorial finishes the boot sequence. Hand off directly to the main menu.
        WorldLoading.IsMultiplayer = false;
        LoadingScreenUI.LoadScene(postTutorialSceneName);
    }
    
    // ==================== CINEMATIC & COUNTDOWN MONITORING ====================
    
    /// <summary>
    /// Continuously monitor for cinematics and disable them
    /// </summary>
    private IEnumerator MonitorAndDisableCinematicsCoroutine()
    {
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Starting cinematic monitoring...");
        #endif
        
        while (isTutorialMode)
        {
            // Find all PreRaceCinematic components in the scene
            PreRaceCinematic[] cinematics = FindObjectsOfType<PreRaceCinematic>(true);
            
            if (cinematics.Length > 0)
            {
                foreach (PreRaceCinematic cinematic in cinematics)
                {
                    if (cinematic.enabled)
                    {
                        cinematic.enabled = false;
                        #if UNITY_EDITOR
                        Debug.Log($"[TutorialManager] ✓ AUTO-DISABLED cinematic: {cinematic.gameObject.name}");
                        #endif
                    }
                }
            }
            
            yield return new WaitForSeconds(cinematicCheckInterval);
        }
    }
    
    /// <summary>
    /// Continuously monitor for countdown objects and disable them
    /// </summary>
    private IEnumerator MonitorAndDisableCountdownCoroutine()
    {
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Starting countdown monitoring...");
        #endif
        
        while (isTutorialMode)
        {
            // Method 1: Try to get countdown from GameController
            if (GameController.Instance != null && GameController.Instance.GetCountdownObject != null)
            {
                GameObject countdownObj = GameController.Instance.GetCountdownObject;
                
                if (countdownObj.activeInHierarchy)
                {
                    countdownObj.SetActive(false);
                    #if UNITY_EDITOR
                    Debug.Log($"[TutorialManager] ✓ AUTO-DISABLED GameController.CountdownObject: {countdownObj.name}");
                    #endif
                }
            }
            
            // Method 2: Search for countdown objects by name
            GameObject[] allObjects = FindObjectsOfType<GameObject>(true);
            foreach (GameObject obj in allObjects)
            {
                string objName = obj.name.ToLower();
                if ((objName.Contains("countdown") || objName.Contains("counter")) && obj.activeInHierarchy)
                {
                    obj.SetActive(false);
                    #if UNITY_EDITOR
                    Debug.Log($"[TutorialManager] ✓ AUTO-DISABLED countdown object: {obj.name}");
                    #endif
                }
            }
            
            yield return new WaitForSeconds(countdownCheckInterval);
        }
    }
    
    /// <summary>
    /// Locate the regime UI root and store a reference. We do NOT prune /
    /// disable anything — earlier attempts broke the mobile-controls hierarchy
    /// (input layer / canvas raycaster / control-type prefabs are interlinked
    /// in non-obvious ways, and aggressive pruning ends up disabling the very
    /// arrows / steer wheel we want visible). For now the entire race-regime
    /// UI stays active. Tutorial instructions are layered on top via the
    /// tutorialPanel/tutorialText overlay.
    /// </summary>
    private IEnumerator HideUICoroutine()
    {
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] HideUICoroutine — leaving regime UI alone (mobile controls must stay functional)");
        #endif

        yield return new WaitUntil(() => IsSceneLoaded(regimeSceneName));

        Scene regimeScene = SceneManager.GetSceneByName(regimeSceneName);
        if (regimeScene.isLoaded)
        {
            GameObject[] rootObjects = regimeScene.GetRootGameObjects();

            foreach (GameObject rootObj in rootObjects)
            {
                if (rootObj.name == "UI")
                {
                    uiGameObject = rootObj;
                    yield break;
                }
            }

            #if UNITY_EDITOR
            Debug.LogWarning($"[TutorialManager] Could not find UI GameObject in '{regimeSceneName}'");
            #endif
        }
    }
    
    /// <summary>
    /// Recursively walks a UI subtree. If neither the GameObject nor any of its
    /// descendants holds a ControlUI component, the GameObject is SetActive(false).
    /// Subtrees that contain a ControlUI are left active so mobile controls render.
    /// Returns true if this subtree contains a ControlUI.
    /// </summary>
    private bool PruneSubtreeWithoutMobileControls(Transform t)
    {
        bool hasMobileControl = t.GetComponent<ControlUI>() != null;

        // Recurse into children (depth-first) before deciding on this node.
        for (int i = 0; i < t.childCount; i++)
        {
            if (PruneSubtreeWithoutMobileControls(t.GetChild(i)))
            {
                hasMobileControl = true;
            }
        }

        if (!hasMobileControl)
        {
            // No mobile control in this subtree — hide it.
            if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
        }
        else
        {
            // Subtree contains a ControlUI — make sure this ancestor is active so
            // it actually renders (subtree might have been disabled by a prior tutorial).
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        }

        return hasMobileControl;
    }
    
    /// <summary>
    /// Show all UI elements back (restore after tutorial)
    /// </summary>
    private void ShowAllUIElements()
    {
        if (uiGameObject == null) return;
        
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Restoring all UI elements...");
        #endif
        
        // First, enable the UI GameObject itself
        if (!uiGameObject.activeInHierarchy)
        {
            uiGameObject.SetActive(true);
            #if UNITY_EDITOR
            Debug.Log("[TutorialManager] UI GameObject re-enabled");
            #endif
        }
        
        // Re-enable all children of UI
        Transform uiTransform = uiGameObject.transform;
        for (int i = 0; i < uiTransform.childCount; i++)
        {
            Transform child = uiTransform.GetChild(i);
            if (!child.gameObject.activeInHierarchy)
            {
                child.gameObject.SetActive(true);
                #if UNITY_EDITOR
                Debug.Log($"[TutorialManager] Restored UI element: {child.name}");
                #endif
            }
        }
        
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] All UI elements restored");
        #endif
    }
    
    /// <summary>
    /// Check if a scene is loaded
    /// </summary>
    private bool IsSceneLoaded(string sceneName)
    {
        Scene scene = SceneManager.GetSceneByName(sceneName);
        return scene.isLoaded;
    }
    
    // ==================== PUBLIC CONTROL METHODS ====================
    
    /// <summary>
    /// Enable tutorial mode at runtime
    /// </summary>
    public void EnableTutorialMode()
    {
        if (isTutorialMode) return;
        
        isTutorialMode = true;
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Tutorial mode ENABLED");
        #endif
        
        // Start monitoring
        if (autoDisableCinematics && cinematicMonitorCoroutine == null)
        {
            cinematicMonitorCoroutine = StartCoroutine(MonitorAndDisableCinematicsCoroutine());
        }
        
        if (disableCountdown && countdownMonitorCoroutine == null)
        {
            countdownMonitorCoroutine = StartCoroutine(MonitorAndDisableCountdownCoroutine());
        }
    }
    
    /// <summary>
    /// Disable tutorial mode at runtime
    /// </summary>
    public void DisableTutorialMode()
    {
        if (!isTutorialMode) return;

        // Defensive: if tutorial was paused, restore time before exiting.
        Time.timeScale = 1f;
        SetTutorialRearMirror(false);

        isTutorialMode = false;
        #if UNITY_EDITOR
        Debug.Log("[TutorialManager] Tutorial mode DISABLED");
        #endif
        
        // Stop monitoring
        if (cinematicMonitorCoroutine != null)
        {
            StopCoroutine(cinematicMonitorCoroutine);
            cinematicMonitorCoroutine = null;
        }
        
        if (countdownMonitorCoroutine != null)
        {
            StopCoroutine(countdownMonitorCoroutine);
            countdownMonitorCoroutine = null;
        }
        
        // Re-show UI if it was hidden
        ShowAllUIElements();
    }
}
