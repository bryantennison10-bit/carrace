using UnityEngine;
using System.Collections;
using Photon.Pun;

/// <summary>
/// Triple Missile powerup - Fire 3 straight-shooting missiles from the front of the car
/// Each tap fires one missile. Power-up stays active until all 3 are used.
/// </summary>
[RequireComponent(typeof(CarController))]
public class TripleMissilePowerUp : MonoBehaviourPunCallbacks
{
    [Header("Missile Settings")]
    [SerializeField] private Transform missileLaunchPoint; // Assign specific launch point on car (front)
    [SerializeField] private GameObject missilePrefab; // Assign custom missile effect
    [SerializeField] private GameObject explosionPrefab; // Assign explosion/hit effect
    [SerializeField] private int maxMissiles = 3; // Number of missiles per power-up
    [SerializeField] private float missileLaunchHeight = 1f; // Launch height above car
    [SerializeField] private float missileLaunchForwardOffset = 3f; // Launch distance in front
    [Tooltip("Speed of the missile projectile in m/s")]
    [SerializeField] private float missileSpeed = 80f; // Speed of straight-flying missile
    [SerializeField] private float missileLifetime = 8f; // Max lifetime before auto-destruct
    [SerializeField] private float fireCooldown = 0.3f; // Minimum time between shots

    [Header("Impact Settings")]
    [Tooltip("Distance from missile to car at which hit is counted.")]
    [SerializeField] private float minDistanceToHit = 4f;
    [Tooltip("Forward impact force applied to hit car.")]
    [SerializeField] private float impactForce = 12000f;
    [Tooltip("Upward lift applied to hit car.")]
    [SerializeField] private float upwardForce = 4000f;
    [Tooltip("Area around impact that can affect cars.")]
    [SerializeField] private float impactRadius = 5f;
    [Tooltip("Spin torque applied to hit car.")]
    [SerializeField] private float spinForce = 1500f;
    [Tooltip("Side push force applied to hit car.")]
    [SerializeField] private float sideForce = 8000f;
    [Tooltip("Range used to find an initial target for slight aim correction.")]
    [SerializeField] private float targetDetectionRange = 100f;

    [Header("Visual Effects")]
    [SerializeField] private Color missileColor = new Color(1f, 0.5f, 0f, 1f); // Orange color
    [SerializeField] private ParticleSystem[] launchParticles;

    [Header("Audio")]
    [SerializeField] private AudioClip launchSound;
    [SerializeField] private AudioSource audioSource;

    private CarController carController;
    private bool isActive = false;
    private int remainingMissiles = 0;
    private float lastFireTime = 0f;
    private System.Action onComplete;
    private bool isEnding = false; // Prevent multiple end calls
    
    // Event for UI update when missile is fired
    public delegate void OnMissileFired(int remainingCount);
    public event OnMissileFired MissileFiredEvent;

    private void Awake()
    {
        carController = GetComponent<CarController>();

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0.8f;
            audioSource.maxDistance = 100f;
        }

        if (launchParticles != null)
        {
            foreach (var particles in launchParticles)
            {
                if (particles != null)
                    particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }

    private void Update()
    {
        // Only allow local player to fire
        if (PhotonNetwork.IsConnected && photonView != null && !photonView.IsMine) return;

        // If power-up is active and not ending, listen for fire input
        if (isActive && !isEnding && remainingMissiles > 0)
        {
            // Check for fire input (Tab key only for PC)
            // Mobile uses UI button clicks, not mouse clicks
            if (Input.GetKeyDown(KeyCode.Tab) && CanFire())
            {
                FireMissile();
            }
        }
    }

    /// <summary>
    /// Activate the triple missile power-up
    /// </summary>
    public void ActivateTripleMissile(System.Action callback = null)
    {
        if (isActive || isEnding)
        {
            #if UNITY_EDITOR
            Debug.Log("Triple Missile already active or ending! New one will be queued.");
            #endif
            // Don't consume the callback - it should wait for this powerup to finish naturally
            return;
        }

        onComplete = callback;
        isActive = true;
        isEnding = false;
        remainingMissiles = maxMissiles;
        lastFireTime = Time.time; // Set to current time to allow immediate firing

        // Fire the first missile immediately on activation
        FireMissile();

        #if UNITY_EDITOR
        Debug.Log($"Triple Missile activated! First missile fired. Tap P or Tab to fire remaining missiles.");
        #endif
    }

    /// <summary>
    /// Try to fire a missile (called from UI button or keyboard)
    /// </summary>
    public void TryFireMissile()
    {
        if (isActive && !isEnding && remainingMissiles > 0 && CanFire())
        {
            FireMissile();
        }
    }

    /// <summary>
    /// Check if we can fire another missile
    /// </summary>
    private bool CanFire()
    {
        return Time.time - lastFireTime >= fireCooldown;
    }

    /// <summary>
    /// Fire a single missile
    /// </summary>
    private void FireMissile()
    {
        if (remainingMissiles <= 0)
        {
            #if UNITY_EDITOR
            Debug.Log("No missiles remaining!");
            #endif
            return;
        }

        // Update fire timing
        lastFireTime = Time.time;
        remainingMissiles--;

        // Calculate spawn position (front of car)
        Vector3 spawnPos;
        if (missileLaunchPoint != null)
        {
            spawnPos = missileLaunchPoint.position;
        }
        else
        {
            spawnPos = transform.position + transform.forward * missileLaunchForwardOffset + Vector3.up * missileLaunchHeight;
        }

        // Get launch direction (forward from car)
        Vector3 launchDirection = transform.forward;

        // Create the missile
        CreateStraightMissile(spawnPos, launchDirection);

        // Play effects
        PlayLaunchEffects();

        #if UNITY_EDITOR
        Debug.Log($"Fired missile! Remaining: {remainingMissiles}");
        #endif
        
        // Trigger event for UI update
        MissileFiredEvent?.Invoke(remainingMissiles);

        // Check if all missiles are used
        if (remainingMissiles <= 0)
        {
            // Use coroutine to delay ending slightly
            StartCoroutine(DelayedEndPowerUp());
        }

        // Sync with network if multiplayer
        if (PhotonNetwork.IsConnected && photonView != null && photonView.IsMine)
        {
            photonView.RPC("RPC_FireMissileEffect", RpcTarget.Others, spawnPos, launchDirection);
            photonView.RPC("RPC_UpdateMissileCount", RpcTarget.Others, remainingMissiles);
        }
    }

    /// <summary>
    /// Create the straight-flying missile
    /// </summary>
    private GameObject CreateStraightMissile(Vector3 spawnPos, Vector3 direction)
    {
        GameObject missile;

        // Use assigned prefab if available, otherwise create default projectile
        if (missilePrefab != null)
        {
            missile = Instantiate(missilePrefab, spawnPos, Quaternion.LookRotation(direction));
            missile.name = "StraightMissile";
        }
        else
        {
            // Create default missile (sphere)
            missile = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            missile.name = "StraightMissile";
            missile.transform.position = spawnPos;
            missile.transform.rotation = Quaternion.LookRotation(direction);
            missile.transform.localScale = Vector3.one * 1.5f;

            // Visual setup
            Renderer renderer = missile.GetComponent<Renderer>();
            Material mat = new Material(Shader.Find("Standard"));
            mat.color = missileColor;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", missileColor * 3f);
            renderer.material = mat;

            // Add trail
            TrailRenderer trail = missile.AddComponent<TrailRenderer>();
            trail.time = 0.5f;
            trail.startWidth = 1f;
            trail.endWidth = 0.1f;
            trail.material = new Material(Shader.Find("Sprites/Default"));
            trail.startColor = missileColor;
            trail.endColor = new Color(missileColor.r, missileColor.g, missileColor.b, 0f);
        }

        // Make sure collider is not trigger (for physics collisions)
        Collider missileCollider = missile.GetComponent<Collider>();
        if (missileCollider != null)
        {
            missileCollider.isTrigger = true; // Set as trigger for better detection
        }

        // Add Rigidbody for physics
        Rigidbody rb = missile.GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = missile.AddComponent<Rigidbody>();
        }
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        // Add the straight missile component
        StraightMissile straightMissile = missile.AddComponent<StraightMissile>();
        straightMissile.Initialize(direction, missileSpeed, missileLifetime, carController, explosionPrefab, missileColor,
            minDistanceToHit, impactForce, upwardForce, impactRadius, spinForce, sideForce, targetDetectionRange);

        return missile;
    }

    /// <summary>
    /// Play launch effects
    /// </summary>
    private void PlayLaunchEffects()
    {
        if (launchParticles != null)
        {
            foreach (var particles in launchParticles)
            {
                if (particles != null)
                {
                    var main = particles.main;
                    main.startColor = missileColor;
                    particles.Play();
                }
            }
        }

        if (launchSound != null && audioSource != null)
        {
            GameOptions.PlaySfxOneShot(audioSource, launchSound);
        }
    }

    /// <summary>
    /// Delay ending to prevent double activation
    /// </summary>
    private System.Collections.IEnumerator DelayedEndPowerUp()
    {
        isEnding = true;
        yield return new WaitForSeconds(0.2f); // Small delay
        EndPowerUp();
    }

    /// <summary>
    /// End the power-up after all missiles are used
    /// </summary>
    private void EndPowerUp()
    {
        if (!isActive && !isEnding) return; // Already ended
        
        isActive = false;
        isEnding = false;
        remainingMissiles = 0;
        #if UNITY_EDITOR
        Debug.Log("Triple Missile power-up ended!");
        #endif

        // Call completion callback
        onComplete?.Invoke();
    }

    /// <summary>
    /// Get remaining missiles count
    /// </summary>
    public int GetRemainingMissiles()
    {
        return remainingMissiles;
    }

    /// <summary>
    /// Check if power-up is currently active
    /// </summary>
    public bool IsActive()
    {
        return isActive;
    }

    #region Photon RPC

    [PunRPC]
    private void RPC_FireMissileEffect(Vector3 spawnPos, Vector3 direction)
    {
        // Create visual-only missile for other players
        GameObject missile = CreateStraightMissile(spawnPos, direction);
        
        // Disable collision detection for remote missiles (visual only)
        StraightMissile missileScript = missile.GetComponent<StraightMissile>();
        if (missileScript != null)
        {
            missileScript.SetVisualOnly(true);
        }
        
        PlayLaunchEffects();
    }

    [PunRPC]
    private void RPC_MissileHitShield(int targetViewID, Vector3 hitPosition)
    {
        PhotonView targetView = PhotonView.Find(targetViewID);
        if (targetView != null)
        {
            CarController targetCar = targetView.GetComponent<CarController>();
            if (targetCar != null)
            {
                ShieldPowerUp shield = targetCar.GetComponent<ShieldPowerUp>();
                if (shield != null)
                {
                    // Don't check IsShieldActive() - just destroy it
                    // The sender already confirmed shield was active when missile hit
                    // Pass syncNetwork=false to avoid duplicate RPC from DestroyShield
                    #if UNITY_EDITOR
                    Debug.Log($"🛡️ TripleMissile RPC: Destroying shield on {targetCar.name}");
                    #endif
                    shield.DestroyShield(hitPosition, syncNetwork: false);
                }
            }
        }
        
        // Destroy ALL nearby missiles at this position on all clients
        StraightMissile[] allMissiles = FindObjectsOfType<StraightMissile>();
        foreach (StraightMissile missile in allMissiles)
        {
            if (missile == null) continue;
            
            float distance = Vector3.Distance(missile.transform.position, hitPosition);
            if (distance < 5f) // Within 5 meters
            {
                // Destroy ALL missiles (both local and visual-only)
                missile.ExplodeMissile();
                #if UNITY_EDITOR
                Debug.Log($"🗑️ RPC: Destroying missile at shield hit position, distance: {distance:F2}m");
                #endif
                break; // Only destroy the closest one
            }
        }
    }
    
    [PunRPC]
    private void RPC_ApplyMissileImpact(int targetViewID, Vector3 impactDirection, Vector3 sideDirection, float impactForce, float upwardForce, float sideForce, float spinForce)
    {
        PhotonView targetView = PhotonView.Find(targetViewID);
        if (targetView != null)
        {
            CarController targetCar = targetView.GetComponent<CarController>();
            if (targetCar != null)
            {
                PowerUpUIController.ReportPowerUpHit(carController, targetCar, PowerUpType.TripleMissile);

                // Check if car has active shield - shield blocks triple missile
                ShieldPowerUp shield = targetCar.GetComponent<ShieldPowerUp>();
                if (shield != null && shield.IsShieldActive())
                {
                    #if UNITY_EDITOR
                    Debug.Log($"🛡️ TripleMissile RPC: Blocked by {targetCar.name}'s shield! Destroying shield instead.");
                    #endif
                    
                    // Instantly destroy shield (syncNetwork=false to avoid duplicate RPC)
                    Vector3 hitPosition = targetCar.transform.position;
                    shield.DestroyShield(hitPosition, syncNetwork: false);
                    
                    #if UNITY_EDITOR
                    Debug.Log($"✅ Shield destroyed by triple missile in RPC");
                    #endif
                    return;
                }
                
                Rigidbody targetRb = targetCar.RB;
                if (targetRb != null)
                {
                    // Apply forces
                    targetRb.AddForce(impactDirection * impactForce, ForceMode.Impulse);
                    targetRb.AddForce(Vector3.up * upwardForce, ForceMode.Impulse);
                    targetRb.AddForce(sideDirection * sideForce, ForceMode.Impulse);
                    
                    // Trigger hit vignette effect for player car
                    PowerUpSystem targetPowerUpSystem = targetCar.GetComponent<PowerUpSystem>();
                    if (targetPowerUpSystem != null)
                    {
                        targetPowerUpSystem.TriggerHitVignetteEffect();
                    }
                    
                    Vector3 torque = new Vector3(
                        Random.Range(-1f, 1f) * spinForce,
                        Random.Range(-1f, 1f) * spinForce * 0.7f,
                        Random.Range(-1f, 1f) * spinForce
                    );
                    targetRb.AddTorque(torque, ForceMode.Impulse);
                    
                    // Camera shake only for the player who got hit
                    if (targetView.IsMine)
                    {
                        CameraShakeUtility.ShakeCamera(0.5f, 0.4f);
                    }
                    
                    #if UNITY_EDITOR
                    Debug.Log($"TripleMissile RPC: Applied impact to {targetCar.name}");
                    #endif
                }
            }
        }
    }

    [PunRPC]
    private void RPC_DestroyMissileAtPosition(Vector3 missilePosition)
    {
        // Find and destroy all missiles near this position on all clients
        StraightMissile[] allMissiles = FindObjectsOfType<StraightMissile>();
        foreach (StraightMissile missile in allMissiles)
        {
            if (missile == null) continue;
            
            float distance = Vector3.Distance(missile.transform.position, missilePosition);
            if (distance < 10f) // Within 10 meters to account for fast-moving missiles
            {
                #if UNITY_EDITOR
                Debug.Log($"🗑️ RPC: Destroying missile at position {missilePosition}, distance: {distance:F2}m");
                #endif
                missile.ExplodeMissile();
                break; // Only destroy the closest one
            }
        }
    }

    [PunRPC]
    private void RPC_UpdateMissileCount(int remaining)
    {
        // Update remaining missile count on remote clients
        remainingMissiles = remaining;
        
        // Trigger event for UI update on remote clients
        MissileFiredEvent?.Invoke(remainingMissiles);
        
        #if UNITY_EDITOR
        Debug.Log($"🚀 [RPC] Other player fired missile! Remaining: {remainingMissiles}");
        #endif
        
        // Check if all missiles used
        if (remainingMissiles <= 0 && isActive)
        {
            StartCoroutine(DelayedEndPowerUp());
        }
    }

    #endregion
}
