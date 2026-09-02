using UnityEngine;
using Photon.Pun;
using System.Collections.Generic;

/// <summary>
/// Manages powerups on the car - collecting, storing, and using them
/// </summary>
[RequireComponent(typeof(CarController))]
public class PowerUpSystem : MonoBehaviourPunCallbacks
{
    [Header("Powerup Settings")]
    [SerializeField] private int maxPowerUps = 3;
    [SerializeField] private KeyCode usePowerUpKey = KeyCode.P;          // P key = use powerup
    [SerializeField] private KeyCode alternateUsePowerUpKey = KeyCode.Tab; // Tab key = alternate powerup

    [Header("References")]
    [SerializeField] private CarController carController;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private PowerupVignetteController vignetteController;
    [SerializeField] private PowerupCameraEffects cameraEffects;

    [Header("Audio")]
    [SerializeField] private AudioClip powerUpPickupSound;

    // Current powerups in inventory
    private Queue<PowerUpType> powerUpInventory = new Queue<PowerUpType>();
    private bool isPowerUpActive = false;

    // Cached player-car check — computed once in Start, avoids per-frame work
    private bool isPlayerCar = false;
    private bool isPlayerCarCached = false;
    
    // Tutorial mode control - prevents power-up usage until allowed
    public static bool AllowPowerUpUsage { get; set; } = true;

    // Powerup components
    private NitroBoost nitroBoost;
    private ShieldPowerUp shieldPowerUp;
    private ShockwavePowerUp shockwavePowerUp;
    private ShuntRedPowerUp shuntRedPowerUp;
    private TripleMissilePowerUp tripleMissilePowerUp;
    private MinePowerUp minePowerUp;
    private ThunderShockPowerUp thunderShockPowerUp;

    // Events for UI updates
    public delegate void OnPowerUpCollected(PowerUpType type, int count);
    public event OnPowerUpCollected PowerUpCollectedEvent;

    public delegate void OnPowerUpUsed(PowerUpType type, int remainingCount);
    public event OnPowerUpUsed PowerUpUsedEvent;
    
    public delegate void OnTripleMissileUpdate(int slotIndex, int remainingMissiles);
    public event OnTripleMissileUpdate TripleMissileUpdateEvent;
    
    private int activeTripleMissileSlot = -1; // Track which slot has active triple missile
    private int selectedPowerUpSlot = 0; // Currently selected power-up slot (0-2)

    // Event for UI to update selected slot visual
    public delegate void OnPowerUpSlotChanged(int slotIndex);
    public event OnPowerUpSlotChanged PowerUpSlotChangedEvent;

    public int SelectedSlot { get { return selectedPowerUpSlot; } }

    private void Awake()
    {
        // Always reset at race start — any stale 'false' from a previous tutorial/session
        // is cleared here. TutorialManager.SetupTutorialUI() will set it to false again
        // after Awake completes if this is actually a tutorial race.
        AllowPowerUpUsage = true;

        if (carController == null)
        {
            carController = GetComponent<CarController>();
        }

        // Get or create AudioSource
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 1f; // 3D sound
            }
        }

        // Get or create powerup components
        nitroBoost = GetComponent<NitroBoost>();
        if (nitroBoost == null)
        {
            nitroBoost = gameObject.AddComponent<NitroBoost>();
        }

        shieldPowerUp = GetComponent<ShieldPowerUp>();
        if (shieldPowerUp == null)
        {
            shieldPowerUp = gameObject.AddComponent<ShieldPowerUp>();
        }

        shockwavePowerUp = GetComponent<ShockwavePowerUp>();
        if (shockwavePowerUp == null)
        {
            shockwavePowerUp = gameObject.AddComponent<ShockwavePowerUp>();
        }

        // ShuntRedPowerUp - auto-create like other powerups
        shuntRedPowerUp = GetComponent<ShuntRedPowerUp>();
        if (shuntRedPowerUp == null)
        {
            shuntRedPowerUp = gameObject.AddComponent<ShuntRedPowerUp>();
        }

        // TripleMissilePowerUp - get component (user adds manually to configure)
        tripleMissilePowerUp = GetComponent<TripleMissilePowerUp>();

        // MinePowerUp - auto-create like other powerups
        minePowerUp = GetComponent<MinePowerUp>();
        if (minePowerUp == null)
        {
            minePowerUp = gameObject.AddComponent<MinePowerUp>();
        }

        // ThunderShockPowerUp - auto-create like other powerups
        thunderShockPowerUp = GetComponent<ThunderShockPowerUp>();
        if (thunderShockPowerUp == null)
        {
            thunderShockPowerUp = gameObject.AddComponent<ThunderShockPowerUp>();
        }

        // Get or find PowerupVignetteController
        if (vignetteController == null)
        {
            // Try to find it in scene (should be on Global Volume)
            vignetteController = FindObjectOfType<PowerupVignetteController>();
            if (vignetteController != null)
            {
#if UNITY_EDITOR
                Debug.Log($"✅ [{gameObject.name}] Found PowerupVignetteController in scene!");
#endif
            }
            else
            {
#if UNITY_EDITOR
                Debug.LogWarning($"⚠️ [{gameObject.name}] PowerupVignetteController not found! Vignette effects will be disabled.");
#endif
            }
        }

        // Get or find PowerupCameraEffects (should be on main camera)
        if (cameraEffects == null)
        {
            // Try to find it in scene (should be on Camera)
            cameraEffects = FindObjectOfType<PowerupCameraEffects>();
            if (cameraEffects != null)
            {
#if UNITY_EDITOR
                Debug.Log($"✅ [{gameObject.name}] Found PowerupCameraEffects in scene!");
#endif
            }
            else
            {
#if UNITY_EDITOR
                Debug.LogWarning($"⚠️ [{gameObject.name}] PowerupCameraEffects not found! Camera effects will be disabled.");
#endif
            }
        }
    }

    private System.Collections.IEnumerator Start()
    {
        // Wait until the player-car flag is resolved, then apply any pending free powerup
        yield return new WaitUntil(() => isPlayerCarCached);
        if (isPlayerCar && PlayerPrefs.GetInt(DailyMissionManager.KEY_PENDING_FREE, 0) == 1)
        {
            PlayerPrefs.SetInt(DailyMissionManager.KEY_PENDING_FREE, 0);
            PlayerPrefs.Save();
            // Random powerup — all types except Shield and Repair
            PowerUpType[] pool = new PowerUpType[]
            {
                PowerUpType.Nitro, PowerUpType.Shockwave,
                PowerUpType.ShuntRed, PowerUpType.TripleMissile, 
                PowerUpType.Mine, PowerUpType.ThunderShock
            };
            PowerUpType random = pool[UnityEngine.Random.Range(0, pool.Length)];
            CollectPowerUp(random);
        }
    }

    private void Update()
    {
        // --- Cached player-car check (runs once or until GameController is ready) ---
        if (!isPlayerCarCached)
        {
            // Multiplayer: resolved immediately once PhotonView is available
            if (PhotonNetwork.IsConnected && photonView != null)
            {
                isPlayerCar = photonView.IsMine;
                isPlayerCarCached = true;
            }
            // Singleplayer: player car always has UserControl component, AI cars never do.
            // Check entire hierarchy so it works regardless of which child the component is on.
            else if (!PhotonNetwork.IsConnected)
            {
                isPlayerCar = GetComponent<UserControl>() != null
                           || GetComponentInParent<UserControl>() != null
                           || GetComponentInChildren<UserControl>() != null;
                isPlayerCarCached = true;
#if UNITY_EDITOR
                Debug.Log($"[PowerUpSystem] {gameObject.name} isPlayerCar={isPlayerCar} (UserControl check)");
#endif
            }
            else
            {
                // Photon is connected but PhotonView not found on this GameObject.
                // Fall back to UserControl detection so the flag isn't stuck unset forever.
                isPlayerCar = GetComponent<UserControl>() != null
                           || GetComponentInParent<UserControl>() != null
                           || GetComponentInChildren<UserControl>() != null;
                isPlayerCarCached = true;
            }
        }

        // Only the player car processes input
        if (!isPlayerCar) return;

        // X/Square button or E/O key to cycle through power-up slots
        if (CrossPlatformInput.GetButtonWest() || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.O))
        {
            CycleSelectedPowerUp();
        }

        // P key, Tab key, or B/Circle button — uses SELECTED slot
        // NOTE: Space is reserved for handbrake only
        if (Input.GetKeyDown(usePowerUpKey) || Input.GetKeyDown(alternateUsePowerUpKey) || CrossPlatformInput.GetButtonEast())
        {
            if (!AllowPowerUpUsage) return;
            UseSelectedPowerUp();
        }
    }

    /// <summary>
    /// Check if the car can collect more powerups
    /// Now always returns true - we use FIFO (remove oldest when full)
    /// </summary>
    public bool CanCollectPowerUp()
    {
        return true; // Always allow collection, FIFO handles overflow
    }

    /// <summary>
    /// Collect a powerup and add it to inventory
    /// FIFO: If inventory is full, removes the oldest powerup
    /// </summary>
    public void CollectPowerUp(PowerUpType type)
    {
        if (TutorialManager.IsTutorialMode && powerUpInventory.Count >= 1)
        {
#if UNITY_EDITOR
            Debug.Log($"[{gameObject.name}] Tutorial inventory already has a power-up. Ignoring extra {type} pickup.");
#endif
            return;
        }

        // FIFO: If inventory is full, remove the first (oldest) powerup
        if (powerUpInventory.Count >= maxPowerUps)
        {
            PowerUpType removedPowerUp = powerUpInventory.Dequeue();
#if UNITY_EDITOR
            Debug.Log($"[{gameObject.name}] PowerUp inventory full! Removed oldest: {removedPowerUp}");
#endif
        }

        powerUpInventory.Enqueue(type);
#if UNITY_EDITOR
        Debug.Log($"[{gameObject.name}] Collected {type} powerup! Total: {powerUpInventory.Count}");
#endif

        // Play pickup sound
        if (powerUpPickupSound != null && audioSource != null)
        {
            GameOptions.PlaySfxOneShot(audioSource, powerUpPickupSound);
        }

        // Trigger event for UI update
        PowerUpCollectedEvent?.Invoke(type, powerUpInventory.Count);

        // Track for daily missions (local player only)
        if (isPlayerCarCached && isPlayerCar)
            DailyMissionManager.Instance?.TrackPowerUpCollected(type);

        // Sync with network if multiplayer AND if this is our car (not AI in singleplayer)
        if (PhotonNetwork.IsConnected && photonView != null && photonView.IsMine)
        {
            photonView.RPC("RPC_PowerUpCollected", RpcTarget.Others, (int)type, powerUpInventory.Count);
        }
    }

    /// <summary>
    /// Use the next powerup in the queue
    /// </summary>
    public void UsePowerUp()
    {
        if (powerUpInventory.Count == 0)
        {
#if UNITY_EDITOR
            Debug.Log("No powerups available!");
#endif
            return;
        }

        // Allow multiple power-ups to be active simultaneously
        // Removed isPowerUpActive check to allow rapid fire

        PowerUpType type = powerUpInventory.Peek(); // Peek instead of Dequeue
        
        // For TripleMissile, check if already active
        if (type == PowerUpType.TripleMissile)
        {
            // If triple missile is already active, fire next missile
            if (tripleMissilePowerUp != null && tripleMissilePowerUp.IsActive())
            {
#if UNITY_EDITOR
                Debug.Log("Triple Missile active - firing next missile!");
#endif
                tripleMissilePowerUp.TryFireMissile();
                return; // Don't dequeue or activate
            }
            // If not active, keep in queue and activate normally
        }
        else
        {
            powerUpInventory.Dequeue(); // Remove immediately for instant powerups
        }
        
        ActivatePowerUp(type);

#if UNITY_EDITOR
        Debug.Log($"[{gameObject.name}] Used {type} powerup! Remaining: {powerUpInventory.Count}");
#endif

        // Only trigger UI event for non-TripleMissile (TripleMissile handles its own event when finished)
        if (type != PowerUpType.TripleMissile)
        {
            PowerUpUsedEvent?.Invoke(type, powerUpInventory.Count);
        }

        // Track for daily missions (local player only)
        if (isPlayerCarCached && isPlayerCar)
            DailyMissionManager.Instance?.TrackPowerUpUsed(type);

        // Sync with network if multiplayer AND if this is our car
        if (PhotonNetwork.IsConnected && photonView != null && photonView.IsMine)
        {
            photonView.RPC("RPC_PowerUpUsed", RpcTarget.Others, (int)type, powerUpInventory.Count);
        }
    }

    /// <summary>
    /// Use a powerup at a specific index in the queue
    /// </summary>
    public void UsePowerUpAtIndex(int index)
    {
        if (powerUpInventory.Count == 0)
        {
#if UNITY_EDITOR
            Debug.Log("No powerups available!");
#endif
            return;
        }

        if (index < 0 || index >= powerUpInventory.Count)
        {
#if UNITY_EDITOR
            Debug.Log($"Invalid index {index}! Only {powerUpInventory.Count} powerups available.");
#endif
            return;
        }

        // Allow multiple power-ups to be active simultaneously
        // Removed isPowerUpActive check to allow rapid fire

        // Convert queue to list to access by index
        List<PowerUpType> powerUpsList = new List<PowerUpType>(powerUpInventory);
        PowerUpType type = powerUpsList[index];
        
        // For TripleMissile, check if one is already active
        if (type == PowerUpType.TripleMissile)
        {
            // Check if triple missile is already being used
            if (tripleMissilePowerUp != null && tripleMissilePowerUp.IsActive())
            {
                // Triple Missile already active - fire next missile instead of activating new one
#if UNITY_EDITOR
                Debug.Log("Triple Missile active - firing next missile!");
#endif
                tripleMissilePowerUp.TryFireMissile();
                return;
            }
            
            // Keep it in queue until all missiles are used
            // Pass the index to ActivateTripleMissile so it knows which slot to remove from
            ActivateTripleMissile(index);
        }
        else
        {
            // Remove the used powerup immediately for instant powerups
            powerUpsList.RemoveAt(index);
            
            // Rebuild the queue
            powerUpInventory.Clear();
            foreach (var powerUp in powerUpsList)
            {
                powerUpInventory.Enqueue(powerUp);
            }
            
            // Activate the powerup
            ActivatePowerUp(type);
        }

#if UNITY_EDITOR
        Debug.Log($"Used {type} powerup at slot {index + 1}! Remaining: {powerUpInventory.Count}");
#endif

        // Only trigger UI event for non-TripleMissile (TripleMissile handles its own event when finished)
        if (type != PowerUpType.TripleMissile)
        {
            PowerUpUsedEvent?.Invoke(type, powerUpInventory.Count);
        }

        // Track for daily missions (local player only)
        if (isPlayerCarCached && isPlayerCar)
            DailyMissionManager.Instance?.TrackPowerUpUsed(type);

        // Sync with network if multiplayer AND if this is our car
        if (PhotonNetwork.IsConnected && photonView != null && photonView.IsMine)
        {
            photonView.RPC("RPC_PowerUpUsed", RpcTarget.Others, (int)type, powerUpInventory.Count);
        }
    }

    /// <summary>
    /// Cycle through available power-up slots (X button)
    /// </summary>
    public void CycleSelectedPowerUp()
    {
        if (powerUpInventory.Count == 0)
        {
#if UNITY_EDITOR
            Debug.Log("No powerups to cycle through!");
#endif
            return;
        }

        selectedPowerUpSlot = (selectedPowerUpSlot + 1) % powerUpInventory.Count;
#if UNITY_EDITOR
        Debug.Log($"Selected power-up slot: {selectedPowerUpSlot + 1}/{powerUpInventory.Count}");
#endif
        
        // Notify UI to update visual indicator
        PowerUpSlotChangedEvent?.Invoke(selectedPowerUpSlot);
    }

    /// <summary>
    /// Use the currently selected power-up slot (B button)
    /// </summary>
    public void UseSelectedPowerUp()
    {
        if (powerUpInventory.Count == 0)
        {
#if UNITY_EDITOR
            Debug.Log("No powerups available!");
#endif
            return;
        }

        // Clamp selected slot to valid range
        if (selectedPowerUpSlot >= powerUpInventory.Count)
        {
            selectedPowerUpSlot = 0;
        }

        UsePowerUpAtIndex(selectedPowerUpSlot);
    }

    /// <summary>
    /// Activate the specific powerup effect
    /// </summary>
    private void ActivatePowerUp(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Nitro:
                ActivateNitro();
                break;
            case PowerUpType.Shield:
                ActivateShield();
                break;
            case PowerUpType.Shockwave:
            case PowerUpType.Barge:
                ActivateShockwave(); // Barge and Shockwave use same system
                break;
            case PowerUpType.Missile:
                ActivateShuntRed(); // Fire homing missile
                break;
            case PowerUpType.Repair:
                // TODO: Implement repair
#if UNITY_EDITOR
                Debug.Log("Repair not implemented yet");
#endif
                break;
            case PowerUpType.ShuntRed:
                ActivateShuntRed();
                break;
            case PowerUpType.TripleMissile:
                ActivateTripleMissile();
                break;
            case PowerUpType.Mine:
                ActivateMine();
                break;
            case PowerUpType.ThunderShock:
                ActivateThunderShock();
                break;
        }
    }

    /// <summary>
    /// Activate nitro boost
    /// </summary>
    private void ActivateNitro()
    {
        if (nitroBoost == null)
        {
#if UNITY_EDITOR
            Debug.LogWarning("NitroBoost component not found!");
#endif
            return;
        }

        // Trigger vignette and camera effects ONLY for local player
        if (IsLocalPlayerCar())
        {
            if (vignetteController != null)
            {
                vignetteController.ActivateNitroEffect();
#if UNITY_EDITOR
                Debug.Log($"🎨 [{gameObject.name}] Nitro vignette effect activated!");
#endif
            }
            
            if (cameraEffects != null)
            {
                cameraEffects.ActivateSpeedBoost();
#if UNITY_EDITOR
                Debug.Log($"📷 [{gameObject.name}] Nitro camera effects activated!");
#endif
            }
        }

        isPowerUpActive = true;
        nitroBoost.ActivateBoost(() => {
            isPowerUpActive = false;
            
            // Deactivate camera effects when nitro ends
            if (IsLocalPlayerCar() && cameraEffects != null)
            {
                cameraEffects.DeactivateSpeedBoost();
            }
        });
    }

    /// <summary>
    /// Activate shield
    /// </summary>
    private void ActivateShield()
    {
        if (shieldPowerUp == null)
        {
#if UNITY_EDITOR
            Debug.LogWarning("ShieldPowerUp component not found!");
#endif
            return;
        }

        // Trigger vignette and camera effects ONLY for local player
        if (IsLocalPlayerCar())
        {
            if (vignetteController != null)
            {
                vignetteController.ActivateShieldEffect();
#if UNITY_EDITOR
                Debug.Log($"🎨 [{gameObject.name}] Shield vignette effect activated!");
#endif
            }
            
            if (cameraEffects != null)
            {
                cameraEffects.ActivateShieldEffect();
#if UNITY_EDITOR
                Debug.Log($"📷 [{gameObject.name}] Shield camera effects activated!");
#endif
            }
        }

        isPowerUpActive = true;
        shieldPowerUp.ActivateShield(() => {
            isPowerUpActive = false;
            
            // Deactivate camera effects when shield ends
            if (IsLocalPlayerCar() && cameraEffects != null)
            {
                cameraEffects.DeactivateShieldEffect();
            }
        });
    }

    /// <summary>
    /// Activate shockwave/barge
    /// </summary>
    private void ActivateShockwave()
    {
        if (shockwavePowerUp == null)
        {
#if UNITY_EDITOR
            Debug.LogWarning("ShockwavePowerUp component not found!");
#endif
            return;
        }

        // Trigger vignette effect ONLY for local player
        if (IsLocalPlayerCar() && vignetteController != null)
        {
            vignetteController.ActivateBargeEffect();
#if UNITY_EDITOR
            Debug.Log($"🎨 [{gameObject.name}] Barge/Shockwave vignette effect activated!");
#endif
        }

        isPowerUpActive = true;
        shockwavePowerUp.ActivateShockwave(() => {
            isPowerUpActive = false;
        });
    }

    /// <summary>
    /// Activate Shunt Red homing missile
    /// </summary>
    private void ActivateShuntRed()
    {
        if (shuntRedPowerUp == null)
        {
#if UNITY_EDITOR
            Debug.LogWarning("ShuntRedPowerUp component not found!");
#endif
            return;
        }

        // Trigger vignette effect ONLY for local player
        if (IsLocalPlayerCar() && vignetteController != null)
        {
            vignetteController.ActivateShuntEffect();
#if UNITY_EDITOR
            Debug.Log($"🎨 [{gameObject.name}] Shunt Red vignette effect activated!");
#endif
        }

        isPowerUpActive = true;
        shuntRedPowerUp.ActivateShuntRed(() => {
            isPowerUpActive = false;
        });
    }

    /// <summary>
    /// Activate Triple Missile (3 shots) - from first slot (using UsePowerUp)
    /// </summary>
    private void ActivateTripleMissile()
    {
        ActivateTripleMissile(0); // First slot by default
    }

    /// <summary>
    /// Activate Triple Missile (3 shots) - from specific slot index
    /// </summary>
    private void ActivateTripleMissile(int slotIndex)
    {
        if (tripleMissilePowerUp == null)
        {
#if UNITY_EDITOR
            Debug.LogWarning("TripleMissilePowerUp component not found!");
#endif
            return;
        }

        // Check if a triple missile is already active - must finish it first!
        if (tripleMissilePowerUp.IsActive())
        {
#if UNITY_EDITOR
            Debug.Log("⚠️ Triple Missile already active! Complete all 3 missiles first before using another.");
#endif
            return;
        }

        isPowerUpActive = true;
        activeTripleMissileSlot = slotIndex; // Track which slot is active
        
        // Trigger vignette effect ONLY for local player
        if (IsLocalPlayerCar() && vignetteController != null)
        {
            vignetteController.ActivateTripleMissileEffect();
#if UNITY_EDITOR
            Debug.Log($"🎨 [{gameObject.name}] Triple Missile vignette effect activated!");
#endif
        }
        
        // Subscribe to missile fired event
        tripleMissilePowerUp.MissileFiredEvent += OnTripleMissileFired;
        
        tripleMissilePowerUp.ActivateTripleMissile(() => {
            isPowerUpActive = false;
            
            // Remove TripleMissile from inventory after all missiles are used
            // IMPORTANT: Find the FIRST occurrence of TripleMissile in current inventory
            // (inventory may have shifted if other powerups were used in between)
            List<PowerUpType> powerUpsList = new List<PowerUpType>(powerUpInventory);
            
            // Find first TripleMissile in current inventory
            int currentTripleMissileIndex = powerUpsList.FindIndex(p => p == PowerUpType.TripleMissile);
            
            if (currentTripleMissileIndex >= 0)
            {
                // Update the tracked slot to current position
                activeTripleMissileSlot = currentTripleMissileIndex;
                
                powerUpsList.RemoveAt(currentTripleMissileIndex);
                
                // Rebuild the queue
                powerUpInventory.Clear();
                foreach (var powerUp in powerUpsList)
                {
                    powerUpInventory.Enqueue(powerUp);
                }
                
                // Trigger event for UI update
                PowerUpUsedEvent?.Invoke(PowerUpType.TripleMissile, powerUpInventory.Count);
#if UNITY_EDITOR
                Debug.Log($"Triple Missile completed! Removed from inventory. Remaining: {powerUpInventory.Count}");
#endif
                
                // Unsubscribe from event and reset tracking
                tripleMissilePowerUp.MissileFiredEvent -= OnTripleMissileFired;
                activeTripleMissileSlot = -1;
            }
            else
            {
#if UNITY_EDITOR
                Debug.LogWarning($"Triple Missile not found in inventory after completion!");
#endif
                // Still clean up
                tripleMissilePowerUp.MissileFiredEvent -= OnTripleMissileFired;
                activeTripleMissileSlot = -1;
            }
        });
    }

    /// <summary>
    /// Handle when a missile is fired from Triple Missile
    /// </summary>
    private void OnTripleMissileFired(int remainingMissiles)
    {
        // Find current position of Triple Missile in inventory (it may have shifted)
        List<PowerUpType> powerUpsList = new List<PowerUpType>(powerUpInventory);
        int currentIndex = powerUpsList.FindIndex(p => p == PowerUpType.TripleMissile);
        
        if (currentIndex >= 0)
        {
            // Update tracked slot to current position
            activeTripleMissileSlot = currentIndex;
            
            // Notify UI to update sprite for the current slot
            TripleMissileUpdateEvent?.Invoke(currentIndex, remainingMissiles);
#if UNITY_EDITOR
            Debug.Log($"Triple Missile in slot {currentIndex + 1} fired! Remaining: {remainingMissiles}");
#endif
        }
        else
        {
#if UNITY_EDITOR
            Debug.LogWarning("Triple Missile not found in inventory when missile fired!");
#endif
        }
    }
    
    /// <summary>
    /// Activate Mine (drop behind car)
    /// </summary>
    private void ActivateMine()
    {
        if (minePowerUp == null)
        {
#if UNITY_EDITOR
            Debug.LogWarning("MinePowerUp component not found!");
#endif
            return;
        }

        // Trigger vignette effect ONLY for local player
        if (IsLocalPlayerCar() && vignetteController != null)
        {
            vignetteController.ActivateMineEffect();
#if UNITY_EDITOR
            Debug.Log($"🎨 [{gameObject.name}] Mine vignette effect activated!");
#endif
        }

        isPowerUpActive = true;
        minePowerUp.ActivateMine(() => {
            isPowerUpActive = false;
        });
    }

    /// <summary>
    /// Activate Thunder Shock (place thunder zones ahead)
    /// </summary>
    private void ActivateThunderShock()
    {
        if (thunderShockPowerUp == null)
        {
#if UNITY_EDITOR
            Debug.LogWarning("ThunderShockPowerUp component not found!");
#endif
            return;
        }

        // Trigger vignette effect ONLY for local player
        if (IsLocalPlayerCar() && vignetteController != null)
        {
            vignetteController.ActivateThunderEffect();
#if UNITY_EDITOR
            Debug.Log($"🎨 [{gameObject.name}] Thunder Shock vignette effect activated!");
#endif
        }

        isPowerUpActive = true;
        thunderShockPowerUp.ActivateThunderShock(() => {
            isPowerUpActive = false;
        });
    }

    // Public getters
    public int GetPowerUpCount()
    {
        return powerUpInventory.Count;
    }

    public int GetMaxPowerUps()
    {
        return maxPowerUps;
    }

    public bool IsPowerUpActive()
    {
        return isPowerUpActive;
    }

    /// <summary>
    /// Force-clear stored power-ups and notify UI so tutorial retries start empty.
    /// </summary>
    public void ClearPowerUpInventory()
    {
        if (powerUpInventory.Count == 0)
        {
            selectedPowerUpSlot = 0;
            activeTripleMissileSlot = -1;
            PowerUpSlotChangedEvent?.Invoke(selectedPowerUpSlot);
            return;
        }

        PowerUpType clearedType = powerUpInventory.Peek();
        powerUpInventory.Clear();
        selectedPowerUpSlot = 0;
        activeTripleMissileSlot = -1;

        PowerUpUsedEvent?.Invoke(clearedType, powerUpInventory.Count);
        PowerUpSlotChangedEvent?.Invoke(selectedPowerUpSlot);

#if UNITY_EDITOR
        Debug.Log($"[{gameObject.name}] Power-up inventory cleared.");
#endif
    }

    /// <summary>
    /// Get a copy of the current power-up inventory as an array
    /// </summary>
    public PowerUpType[] GetPowerUpInventory()
    {
        return powerUpInventory.ToArray();
    }

    /// <summary>
    /// Check if this is the local player's car (for vignette effects)
    /// </summary>
    private bool IsLocalPlayerCar()
    {
        // In multiplayer: Check if this is local player's car
        if (PhotonNetwork.IsConnected && photonView != null)
        {
            return photonView.IsMine;
        }
        
        // In singleplayer: Check if this is THE player car (not AI)
        if (GameController.Instance != null && GameController.PlayerCar != null)
        {
            GameObject playerCarObject = GameController.PlayerCar.gameObject;
            GameObject thisCarRoot = transform.root.gameObject;
            
            return (thisCarRoot == playerCarObject || gameObject == playerCarObject);
        }
        
        // Fallback - assume true if can't determine
        return true;
    }

    /// <summary>
    /// Trigger hit vignette effect (called when car gets hit by powerup)
    /// PUBLIC method so other scripts can call it
    /// </summary>
    public void TriggerHitVignetteEffect()
    {
        // Only trigger effects for local player
        if (IsLocalPlayerCar())
        {
            if (vignetteController != null)
            {
                vignetteController.ActivateHitEffect();
#if UNITY_EDITOR
                Debug.Log($"💔 [{gameObject.name}] Hit vignette effect activated!");
#endif
            }
            
            if (cameraEffects != null)
            {
                cameraEffects.TriggerHitEffect();
#if UNITY_EDITOR
                Debug.Log($"📷 [{gameObject.name}] Hit camera effects activated!");
#endif
            }
        }
    }

    #region Photon RPC

    [PunRPC]
    private void RPC_PowerUpCollected(int typeInt, int count)
    {
        PowerUpType type = (PowerUpType)typeInt;
        
        // Only add to inventory on remote clients, not on the sender
        // Local player already added via CollectPowerUp()
        if (photonView != null && !photonView.IsMine)
        {
            // Add to inventory on remote client
            powerUpInventory.Enqueue(type);
            
            // Trigger event for UI update with the ACTUAL local inventory count
            PowerUpCollectedEvent?.Invoke(type, powerUpInventory.Count);
            
#if UNITY_EDITOR
            Debug.Log($"[RPC] Other player collected {type} powerup! Their total: {count}, Our display count: {powerUpInventory.Count}");
#endif
        }
    }

    [PunRPC]
    private void RPC_PowerUpUsed(int typeInt, int count)
    {
        PowerUpType type = (PowerUpType)typeInt;
        
        // Only modify inventory on remote clients, not on the sender
        if (photonView != null && !photonView.IsMine)
        {
            // Remove from inventory on remote client
            if (powerUpInventory.Count > 0)
            {
                // Try to remove the matching power-up type
                List<PowerUpType> tempList = new List<PowerUpType>(powerUpInventory);
                if (tempList.Contains(type))
                {
                    tempList.Remove(type);
                    powerUpInventory.Clear();
                    foreach (var powerUp in tempList)
                    {
                        powerUpInventory.Enqueue(powerUp);
                    }
                }
                else if (powerUpInventory.Count > 0)
                {
                    // If specific type not found, just remove first one
                    powerUpInventory.Dequeue();
                }
            }
            
            // Trigger event for UI update on remote client
            PowerUpUsedEvent?.Invoke(type, count);
            
#if UNITY_EDITOR
            Debug.Log($"[RPC] Other player used {type} powerup! Their remaining: {count}");
#endif
        }
    }

    [PunRPC]
    private void RPC_PowerUpCollectedAtPosition(Vector3 powerUpPosition)
    {
        // Find power-up at this position and collect it on all clients
        PowerUpPickup[] allPowerUps = FindObjectsOfType<PowerUpPickup>();
        
        foreach (PowerUpPickup powerUp in allPowerUps)
        {
            // Check if this is the power-up at the specified position (with small tolerance)
            if (Vector3.Distance(powerUp.transform.position, powerUpPosition) < 0.5f)
            {
                powerUp.CollectFromNetwork();
#if UNITY_EDITOR
                Debug.Log($"🎁 [RPC] Power-up destroyed at position {powerUpPosition} on all clients!");
#endif
                break;
            }
        }
    }

    #endregion
}
