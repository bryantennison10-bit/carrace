using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using Photon.Pun;

/// <summary>
/// Shunt (Red) powerup - Fires missile that follows waypoints and tracks for cars
/// </summary>
[RequireComponent(typeof(CarController))]
public class ShuntRedPowerUp : MonoBehaviourPunCallbacks
{
    [Header("Missile Settings")]
    [SerializeField] private Transform missileLaunchPoint; // Assign specific launch point on car
    [SerializeField] private GameObject missilePrefab; // Assign custom missile effect
    [SerializeField] private GameObject hitEffectPrefab; // Assign explosion/hit effect
    [SerializeField] private GameObject hitEffectPrefab2; // Assign second hit effect
    [SerializeField] private float missileLaunchHeight = 0.5f; // Launch slightly above car
    [SerializeField] private float missileLaunchForwardOffset = 5f;
    [SerializeField] private float missileSpeed = 60f;
    [SerializeField] private float missileLifetime = 5f; // 5 seconds max
    [SerializeField] private float initialShootDistance = 30f; // Shoot straight for this distance
    [SerializeField] private float carDetectionRadius = 12f; // Check for cars near missile (collision) - increased for better detection
    [SerializeField] private float homingDetectionRange = 35f; // How far to scan for cars to chase (increased)
    [SerializeField] private float homingTurnSpeed = 4f; // How fast missile turns toward target (increased)
    [SerializeField] private LayerMask carLayerMask;

    [Header("Impact Force (when missile hits car)")]
    [Tooltip("Forward push applied to the hit car. Higher = car shoots forward more violently.")]
    [SerializeField] private float impactForwardForce = 18000f;
    [Tooltip("Upward lift applied at the rear of the hit car. Higher = car flies up more.")]
    [SerializeField] private float impactUpwardForce = 12000f;
    [Tooltip("Forward-flip torque applied to the hit car. Higher = car flips/tumbles more.")]
    [SerializeField] private float impactFlipTorque = 8000f;

    [Header("Visual Effects")]
    [SerializeField] private Color shuntRedColor = new Color(1f, 0.2f, 0.2f, 1f);
    [SerializeField] private ParticleSystem[] launchParticles;

    [Header("Audio")]
    [SerializeField] private AudioClip launchSound;
    [SerializeField] private AudioClip hitSound;
    [SerializeField] private AudioSource audioSource;

    private CarController carController;
    private bool isActive = false;
    private System.Action onComplete;

    private void Awake()
    {
        carController = GetComponent<CarController>();

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0.8f;
            audioSource.maxDistance = 100f;
        }

        if (carLayerMask == 0)
        {
            carLayerMask = LayerMask.GetMask("Default", "Car");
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

    public void ActivateShuntRed(System.Action callback = null)
    {
        if (isActive)
        {
            callback?.Invoke();
            return;
        }

        onComplete = callback;
        StartCoroutine(LaunchWaypointMissile());
    }

    private IEnumerator LaunchWaypointMissile()
    {
        isActive = true;

        // Capture car velocity and position immediately to prevent delay issues
        Vector3 carVelocity = carController.RB.velocity;
        float carSpeed = carVelocity.magnitude;
        
        // Capture spawn position immediately before any delays
        Vector3 spawnPos;
        if (missileLaunchPoint != null)
        {
            spawnPos = missileLaunchPoint.position;
        }
        else
        {
            spawnPos = transform.position + transform.forward * missileLaunchForwardOffset + Vector3.up * missileLaunchHeight;
        }

        // Get car's current progress on circuit
        float carProgressDistance = GetCarProgressDistance();
        
        if (carProgressDistance < 0)
        {
#if UNITY_EDITOR
            Debug.Log("ShuntRed: Could not get car progress on circuit!");
#endif
            isActive = false;
            onComplete?.Invoke();
            yield break;
        }

        // Calculate launch distance ahead based on car velocity
        float launchAheadDistance = carProgressDistance + (carSpeed * 0.5f) + missileLaunchForwardOffset;

#if UNITY_EDITOR
        Debug.Log($"ShuntRed: Launching missile at speed {carSpeed:F1}, from position {spawnPos}");
#endif
        
        GameObject missileObj = CreateWaypointMissile(spawnPos, launchAheadDistance, carVelocity);
        
        // Get network info from created missile
        WaypointMissile missileScript = missileObj.GetComponent<WaypointMissile>();
        int ownerViewID = -1;
        int missileSeq = -1;
        
        if (missileScript != null)
        {
            ownerViewID = missileScript.GetOwnerPhotonViewID();
            missileSeq = missileScript.GetMissileSequence();
        }

        // Play effects
        PlayLaunchEffects();

        // Sync with network if multiplayer - pass owner ViewID and sequence!
        if (PhotonNetwork.IsConnected && photonView != null)
        {
            photonView.RPC("RPC_LaunchMissileEffect", RpcTarget.Others, 
                spawnPos, launchAheadDistance, carVelocity, transform.forward, ownerViewID, missileSeq);
#if UNITY_EDITOR
            Debug.Log($"📡 Sent missile launch RPC (ViewID: {ownerViewID}, Seq: {missileSeq})");
#endif
        }

        yield return new WaitForSeconds(0.3f);

        isActive = false;
        onComplete?.Invoke();
    }

    private float GetCarProgressDistance()
    {
        // Get waypoint circuit from positioning system
        if (PositioningSystem.Instance == null || PositioningSystem.PositioningAndAiPath == null)
            return -1f;

        WaypointCircuit circuit = PositioningSystem.PositioningAndAiPath;
        
        // Find closest progress distance by sampling the circuit
        float closestDist = Mathf.Infinity;
        float closestProgress = 0f;
        float searchStep = circuit.Length / 100f; // Sample 100 points

        for (float dist = 0; dist < circuit.Length; dist += searchStep)
        {
            Vector3 routePos = circuit.GetRoutePosition(dist);
            float distToRoute = Vector3.Distance(transform.position, routePos);

            if (distToRoute < closestDist)
            {
                closestDist = distToRoute;
                closestProgress = dist;
            }
        }

        return closestProgress;
    }

    private GameObject CreateWaypointMissile(Vector3 spawnPos, float startProgressDistance, Vector3 carVelocity, int networkOwnerViewID = -1, int networkSequence = -1)
    {
        GameObject missile;

        // Use assigned prefab if available, otherwise create default red orb
        if (missilePrefab != null)
        {
            missile = Instantiate(missilePrefab, spawnPos, Quaternion.identity);
            missile.name = "WaypointMissile";
        }
        else
        {
            // Create default red orb
            missile = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            missile.name = "WaypointMissile";
            missile.transform.position = spawnPos;
            missile.transform.localScale = Vector3.one * 2f;

            // Visual setup
            Renderer renderer = missile.GetComponent<Renderer>();
            Material mat = new Material(Shader.Find("Standard"));
            mat.color = shuntRedColor;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", shuntRedColor * 3f);
            renderer.material = mat;

            // Add trail
            TrailRenderer trail = missile.AddComponent<TrailRenderer>();
            trail.time = 1f;
            trail.startWidth = 1.5f;
            trail.endWidth = 0.2f;
            trail.material = new Material(Shader.Find("Sprites/Default"));
            trail.startColor = shuntRedColor;
            trail.endColor = new Color(shuntRedColor.r, shuntRedColor.g, shuntRedColor.b, 0f);
        }

        // Make sure collider is trigger (for both prefab and default)
        Collider missileCollider = missile.GetComponent<Collider>();
        if (missileCollider != null)
        {
            missileCollider.isTrigger = true; // Avoid physics push
        }

        // Add waypoint follower component with network info
        WaypointMissile waypointMissile = missile.AddComponent<WaypointMissile>();
        waypointMissile.Initialize(startProgressDistance, missileSpeed, missileLifetime, carDetectionRadius, carLayerMask, carController, hitEffectPrefab, hitEffectPrefab2, transform.forward, initialShootDistance, carVelocity, hitSound, homingDetectionRange, homingTurnSpeed, impactForwardForce, impactUpwardForce, impactFlipTorque, networkOwnerViewID, networkSequence);

        return missile;
    }

    private void PlayLaunchEffects()
    {
        if (launchParticles != null)
        {
            foreach (var particles in launchParticles)
            {
                if (particles != null)
                {
                    var main = particles.main;
                    main.startColor = shuntRedColor;
                    particles.Play();
                }
            }
        }

        if (launchSound != null && audioSource != null)
        {
            GameOptions.PlaySfxOneShot(audioSource, launchSound);
        }
    }

    #region Photon RPC

    [PunRPC]
    private void RPC_LaunchMissileEffect(Vector3 spawnPos, float startProgress, Vector3 carVelocity, Vector3 direction, int ownerViewID, int missileSeq)
    {
#if UNITY_EDITOR
        Debug.Log($"📡 RPC: Creating visual missile (ViewID: {ownerViewID}, Seq: {missileSeq})");
#endif
        
        // Create visual-only missile with synced network ID from the start!
        GameObject missileObj = CreateWaypointMissile(spawnPos, startProgress, carVelocity, ownerViewID, missileSeq);
        
        // Set visual-only mode
        WaypointMissile missileScript = missileObj.GetComponent<WaypointMissile>();
        if (missileScript != null)
        {
            missileScript.SetVisualOnly(true);
#if UNITY_EDITOR
            Debug.Log($"✅ RPC: Visual missile created and registered with synced ID: {ownerViewID}_{missileSeq}");
#endif
        }
        else
        {
            Debug.LogError("❌ RPC: Failed to get WaypointMissile component!");
        }
        
        PlayLaunchEffects();
    }

    [PunRPC]
    private void RPC_ApplyHomingMissileImpact(int targetViewID, Vector3 forwardForce, Vector3 upwardForce, Vector3 forcePoint, Vector3 flipTorque)
    {
        PhotonView targetView = PhotonView.Find(targetViewID);
        if (targetView != null)
        {
            CarController targetCar = targetView.GetComponent<CarController>();
            if (targetCar != null)
            {
                PowerUpUIController.ReportPowerUpHit(carController, targetCar, PowerUpType.ShuntRed);

                // Check if car has active shield - shield blocks homing missile
                ShieldPowerUp shield = targetCar.GetComponent<ShieldPowerUp>();
                if (shield != null && shield.IsShieldActive())
                {
#if UNITY_EDITOR
                    Debug.Log($"🛡️ Homing Missile RPC: Blocked by {targetCar.name}'s shield! Shield will be destroyed.");
#endif
                    
                    // Damage shield with homing missile damage (instant break)
                    int homingDamage = shield.GetHomingMissileDamage();
                    shield.TakeDamage(targetCar.transform.position, homingDamage);
                    
#if UNITY_EDITOR
                    Debug.Log($"✅ Car {targetCar.name} protected! Shield sacrificed, NO impact forces applied.");
#endif
                    
                    // Don't apply forces - shield protected the car
                    return;
                }
                
                if (targetCar.RB != null)
                {
                    targetCar.RB.AddForceAtPosition(forwardForce + upwardForce, forcePoint, ForceMode.Impulse);
                    targetCar.RB.AddTorque(flipTorque, ForceMode.Impulse);
                    
                    // Trigger hit vignette effect for player car
                    PowerUpSystem targetPowerUpSystem = targetCar.GetComponent<PowerUpSystem>();
                    if (targetPowerUpSystem != null)
                    {
                        targetPowerUpSystem.TriggerHitVignetteEffect();
                    }
                    
                    // Camera shake only for the player who got hit
                    PhotonView carPhotonView = targetView;
                    if (carPhotonView != null && carPhotonView.IsMine)
                    {
                        CameraShakeUtility.ShakeCamera(0.5f, 0.4f);
                    }
                    
#if UNITY_EDITOR
                    Debug.Log($"RPC: Applied REAR IMPACT to {targetCar.name}");
#endif
                }
            }
        }
    }

    [PunRPC]
    private void RPC_ShowHitEffects(Vector3 hitPosition)
    {
        // Spawn hit effects at specified position
        if (hitEffectPrefab != null)
        {
            GameObject effect = Instantiate(hitEffectPrefab, hitPosition, Quaternion.identity);
            Destroy(effect, 5f);
        }
        
        // Play hit sound
        if (hitSound != null)
        {
            GameOptions.PlaySfxAtPoint(hitSound, hitPosition, 1f);
        }
        
#if UNITY_EDITOR
        Debug.Log($"RPC: Showing hit effects at {hitPosition}");
#endif
    }

    [PunRPC]
    private void RPC_DestroyHomingMissile(string missileID)
    {
        // Find and destroy the specific homing missile by ID on all clients
        HomingMissile[] allMissiles = FindObjectsOfType<HomingMissile>();
        foreach (HomingMissile missile in allMissiles)
        {
            if (missile == null) continue;
            
            if (missile.GetMissileID() == missileID)
            {
#if UNITY_EDITOR
                Debug.Log($"🗑️ RPC: Destroying homing missile with ID: {missileID}");
#endif
                Destroy(missile.gameObject);
                break; // Only destroy the matching missile
            }
        }
    }

    [PunRPC]
    private void RPC_ApplyHomingMissileImpact(int targetViewID, Vector3 direction)
    {
        PhotonView targetView = PhotonView.Find(targetViewID);
        if (targetView != null)
        {
            CarController targetCar = targetView.GetComponent<CarController>();
            if (targetCar != null && targetCar.RB != null)
            {
                PowerUpUIController.ReportPowerUpHit(carController, targetCar, PowerUpType.Missile);

                // Check if car has active shield
                ShieldPowerUp shield = targetCar.GetComponent<ShieldPowerUp>();
                if (shield != null && shield.IsShieldActive())
                {
#if UNITY_EDITOR
                    Debug.Log($"🛡️ Homing Missile RPC: Blocked by {targetCar.name}'s shield!");
#endif
                    return;
                }
                
                // Apply impact forces (using the values from HomingMissile)
                float impactForce = 8000f;
                float upwardForce = 3000f;
                
                targetCar.RB.AddForce(direction * impactForce, ForceMode.Impulse);
                targetCar.RB.AddForce(Vector3.up * upwardForce, ForceMode.Impulse);
                targetCar.RB.AddTorque(Random.insideUnitSphere * 500f, ForceMode.Impulse);
                
                // Trigger hit vignette effect for player car
                PowerUpSystem targetPowerUpSystem = targetCar.GetComponent<PowerUpSystem>();
                if (targetPowerUpSystem != null)
                {
                    targetPowerUpSystem.TriggerHitVignetteEffect();
                }
                
                // Camera shake only for the player who got hit
                if (targetView.IsMine)
                {
                    CameraShakeUtility.ShakeCamera(0.5f, 0.4f);
                }
                
#if UNITY_EDITOR
                Debug.Log($"RPC: Applied homing missile impact to {targetCar.name}");
#endif
            }
        }
    }

    [PunRPC]
    private void RPC_WaypointMissileHitShield(int ownerViewID, int missileSeq)
    {
#if UNITY_EDITOR
        Debug.Log($"📡 RPC: Waypoint missile {ownerViewID}_{missileSeq} hit shield - destroying missile");
#endif
        
        // Only destroy missile on remote clients
        // Shield is already destroyed locally by the owner
        WaypointMissile.DestroyMissileByID(ownerViewID, missileSeq);
    }
    
    [PunRPC]
    private void RPC_DestroyWaypointMissile(int ownerViewID, int missileSeq)
    {
#if UNITY_EDITOR
        Debug.Log($"📡 RPC: Request to destroy waypoint missile {ownerViewID}_{missileSeq}");
#endif
        
        // Destroy missile by ViewID and sequence (exact match, no position search)
        WaypointMissile.DestroyMissileByID(ownerViewID, missileSeq);
    }

    #endregion
}

/// <summary>
/// Waypoint-following missile component
/// </summary>
public class WaypointMissile : MonoBehaviour
{
    // Network identification - use owner's ViewID + sequence number
    private static Dictionary<string, WaypointMissile> allMissiles = new Dictionary<string, WaypointMissile>();
    private static int nextMissileSequence = 0;
    
    private string missileID; // Format: "OwnerViewID_Sequence" e.g. "1001_0"
    private int ownerPhotonViewID = -1; // PhotonView ID of the car that launched this missile
    private int missileSequence = -1; // Sequence number for this missile
    
    private WaypointCircuit circuit;
    private float progressDistance;
    private float speed;
    private float lifetime;
    private float detectionRadius;
    private LayerMask carMask;
    private CarController ownerCar;
    private float elapsedTime;
    private bool hasHit;
    private float heightOffset = 0.5f; // Fly just slightly above ground (was 2f)
    private GameObject hitEffect; // Hit explosion effect
    private GameObject hitEffect2; // Second hit effect
    private AudioClip hitSound; // Hit sound effect
    private float minHitSoundDelay = 0.5f; // Minimum time before playing hit sound (to avoid clash with launch sound)
    
    // Initial shooting phase
    private bool isInShootPhase = true;
    private bool isTransitioning = false;
    private Vector3 shootDirection;
    private Vector3 inheritedVelocity; // Car's velocity at launch
    private float traveledDistance = 0f;
    private float shootStraightDistance;
    private float transitionProgress = 0f;
    private float transitionSpeed = 2f; // Smooth transition to waypoint
    private bool isVisualOnly = false; // For remote clients (no collision/damage)
    
    // Homing tracking
    private bool isHomingMode = false; // True when actively chasing a car
    private CarController targetCar = null; // Current target being chased
    private float homingRange = 25f; // How far to scan for targets
    private float turnSpeed = 3f; // Turn rate toward target

    // Impact forces (set from ShuntRedPowerUp Inspector via Initialize)
    private float impactForwardForce = 18000f;
    private float impactUpwardForce = 12000f;
    private float impactFlipTorque = 8000f;

    public void Initialize(float startProgress, float moveSpeed, float maxLifetime, float detectRadius, LayerMask carLayer, CarController owner, GameObject hitEffectPrefab, GameObject hitEffectPrefab2, Vector3 initialDirection, float straightDistance, Vector3 carVelocity, AudioClip hitSoundClip, float homingDetectionRange, float homingTurnSpeed, float forwardForce, float upwardForce, float flipTorque, int networkOwnerViewID = -1, int networkSequence = -1)
    {
        // Store owner info
        ownerCar = owner;
        
        // Use network-synced values if provided (for visual missiles), otherwise generate new
        if (networkOwnerViewID >= 0 && networkSequence >= 0)
        {
            // Visual missile - use synced network values
            ownerPhotonViewID = networkOwnerViewID;
            missileSequence = networkSequence;
#if UNITY_EDITOR
            Debug.Log($"🌐 Visual missile using synced network ID (ViewID: {networkOwnerViewID}, Seq: {networkSequence})");
#endif
        }
        else
        {
            // Owner missile - generate new ID
            PhotonView ownerView = owner != null ? owner.GetComponent<PhotonView>() : null;
            ownerPhotonViewID = (ownerView != null) ? ownerView.ViewID : -1;
            missileSequence = nextMissileSequence++;
#if UNITY_EDITOR
            Debug.Log($"🎯 Owner missile generating new ID (ViewID: {ownerPhotonViewID}, Seq: {missileSequence})");
#endif
        }
        
        // Generate missile ID
        missileID = $"{ownerPhotonViewID}_{missileSequence}";
        
        // Register in dictionary IMMEDIATELY
        allMissiles[missileID] = this;
        gameObject.name = $"WaypointMissile_{missileID}";
        
#if UNITY_EDITOR
        Debug.Log($"✅ Missile created and registered: {missileID}");
#endif
        
        speed = moveSpeed;
        lifetime = maxLifetime;
        detectionRadius = detectRadius;
        carMask = carLayer;
        elapsedTime = 0f;
        hasHit = false;
        hitEffect = hitEffectPrefab;
        hitEffect2 = hitEffectPrefab2;
        hitSound = hitSoundClip;
        shootDirection = initialDirection;
        shootStraightDistance = straightDistance;
        inheritedVelocity = carVelocity; // Inherit car's velocity
        isInShootPhase = true;
        traveledDistance = 0f;
        homingRange = homingDetectionRange;
        turnSpeed = homingTurnSpeed;
        impactForwardForce = forwardForce;
        impactUpwardForce = upwardForce;
        impactFlipTorque = flipTorque;

        // Get the waypoint circuit
        if (PositioningSystem.Instance != null && PositioningSystem.PositioningAndAiPath != null)
        {
            circuit = PositioningSystem.PositioningAndAiPath;
            
            // Start from provided progress distance (car's position + ahead offset)
            progressDistance = startProgress;
            
#if UNITY_EDITOR
            Debug.Log($"WaypointMissile initialized at progress {progressDistance:F1} on circuit (Length: {circuit.Length:F1})");
#endif
        }
        else
        {
#if UNITY_EDITOR
            Debug.LogWarning("WaypointMissile: No circuit found, will be destroyed");
#endif
            Destroy(gameObject);
        }
    }

    private float FindClosestProgressDistance(Vector3 position)
    {
        if (circuit == null) return 0f;

        float closestDist = Mathf.Infinity;
        float closestProgress = 0f;
        float searchStep = circuit.Length / 100f; // Sample 100 points along circuit

        for (float dist = 0; dist < circuit.Length; dist += searchStep)
        {
            Vector3 routePos = circuit.GetRoutePosition(dist);
            float distToRoute = Vector3.Distance(position, routePos);

            if (distToRoute < closestDist)
            {
                closestDist = distToRoute;
                closestProgress = dist;
            }
        }

        return closestProgress;
    }

    private void Update()
    {
        if (hasHit || (circuit == null && !isInShootPhase)) return;

        elapsedTime += Time.deltaTime;

        // Disappear after lifetime
        if (elapsedTime >= lifetime)
        {
#if UNITY_EDITOR
            Debug.Log($"⏰ Missile {missileID} expired after {lifetime}s");
#endif
            Destroy(gameObject);
            return;
        }

        // Visual-only missiles still need to move (just no collision detection)
        // Remove the early return so missile animates on remote clients

        // Check for cars near current position for collision (only if NOT visual only)
        if (!isVisualOnly)
        {
            CheckForCarsNearby();
            
            // Scan for cars ahead to chase (homing behavior)
            if (!isHomingMode)
            {
                ScanForTargetCar();
            }
            else
            {
                // Update target validity
                if (targetCar == null || !IsValidTarget(targetCar))
                {
#if UNITY_EDITOR
                    Debug.Log("Homing target lost, returning to waypoint mode");
#endif
                    isHomingMode = false;
                    targetCar = null;
                }
            }
        }

        float moveDistance = speed * Time.deltaTime;
        traveledDistance += moveDistance;

        // Phase 0: Homing mode - Chase target car aggressively
        if (isHomingMode && targetCar != null)
        {
            // Calculate direction to target
            Vector3 directionToTarget = (targetCar.transform.position - transform.position).normalized;
            
            // Aggressive turning for better tracking
            float dynamicTurnSpeed = turnSpeed;
            
            // Increase turn speed if target is close (more aggressive tracking)
            float distanceToTarget = Vector3.Distance(transform.position, targetCar.transform.position);
            if (distanceToTarget < 15f) // Close range - turn faster
            {
                dynamicTurnSpeed = turnSpeed * 2f;
            }
            
            // Smooth but aggressive rotation toward target
            Vector3 newDirection = Vector3.Slerp(transform.forward, directionToTarget, dynamicTurnSpeed * Time.deltaTime);
            transform.forward = newDirection;
            
            // Move forward toward target
            transform.position += transform.forward * moveDistance;
            
            Debug.DrawLine(transform.position, targetCar.transform.position, Color.yellow);
        }
        // Phase 1: Shoot straight forward from car
        else if (isInShootPhase)
        {
            // Add car's velocity to missile movement for smooth launch
            Vector3 velocityBoost = inheritedVelocity * Time.deltaTime;
            transform.position += shootDirection * moveDistance + velocityBoost;
            transform.forward = shootDirection;
            
            // Transition to waypoint following after traveling straight distance
            if (traveledDistance >= shootStraightDistance)
            {
                isInShootPhase = false;
                isTransitioning = true;
                transitionProgress = 0f;
                
                // Find nearest waypoint from CURRENT missile position
                progressDistance = FindClosestProgressDistance(transform.position);
                
#if UNITY_EDITOR
                Debug.Log($"WaypointMissile: Transitioning to waypoint following from position {transform.position}, nearest progress: {progressDistance:F1}");
#endif
            }
        }
        // Phase 2: Smooth transition to waypoint circuit
        else if (isTransitioning && circuit != null)
        {
            // Move along circuit
            progressDistance += moveDistance;
            
            WaypointCircuit.RoutePoint routePoint = circuit.GetRoutePoint(progressDistance);
            Vector3 targetPos = routePoint.position + Vector3.up * heightOffset;
            
            // Smoothly interpolate to waypoint position
            transitionProgress += Time.deltaTime * transitionSpeed;
            transitionProgress = Mathf.Clamp01(transitionProgress);
            
            transform.position = Vector3.Lerp(transform.position, targetPos, transitionProgress);
            transform.forward = Vector3.Slerp(transform.forward, routePoint.direction, transitionProgress);
            
            // Finish transition
            if (transitionProgress >= 1f)
            {
                isTransitioning = false;
#if UNITY_EDITOR
                Debug.Log($"WaypointMissile: Transition complete, now following waypoints");
#endif
            }
        }
        // Phase 3: Follow waypoint circuit normally
        else if (circuit != null)
        {
            // Move along the circuit path like AI cars
            progressDistance += moveDistance;
            
            // Get position and direction from circuit
            WaypointCircuit.RoutePoint routePoint = circuit.GetRoutePoint(progressDistance);
            
            // Move to route position with height offset
            transform.position = routePoint.position + Vector3.up * heightOffset;
            transform.forward = routePoint.direction;
        }
    }

    private void ScanForTargetCar()
    {
        // Scan ONLY AHEAD for cars to chase (not behind)
        Collider[] potentialTargets = Physics.OverlapSphere(transform.position, homingRange, carMask);
        
        CarController closestCar = null;
        float closestDistance = Mathf.Infinity;
        float bestScore = -1f;
        
        foreach (Collider col in potentialTargets)
        {
            if (col.CompareTag("Car"))
            {
                CarController car = col.GetComponent<CarController>();
                if (car != null && car != ownerCar && IsValidTarget(car))
                {
                    float distance = Vector3.Distance(transform.position, car.transform.position);
                    
                    // Calculate direction to target
                    Vector3 dirToTarget = (car.transform.position - transform.position).normalized;
                    float dotProduct = Vector3.Dot(transform.forward, dirToTarget);
                    
                    // ONLY target cars in FRONT hemisphere (dotProduct > 0)
                    // This allows side detection but prevents backward targeting
                    // ALSO require the car to be in front of the OWNER CAR (not just missile)
                    Vector3 dirFromOwnerToCar = (car.transform.position - ownerCar.transform.position).normalized;
                    float ownerDot = Vector3.Dot(ownerCar.transform.forward, dirFromOwnerToCar);
                    if (dotProduct > 0.0f && ownerDot > 0.0f)
                    {
                        // Prioritize cars that are:
                        // 1. Closer to missile
                        // 2. More aligned with missile direction
                        float distanceFactor = 1f - (distance / homingRange); // Closer = higher score
                        float alignmentBonus = dotProduct * 0.5f; // Better alignment = higher priority
                        float score = distanceFactor + alignmentBonus;
                        
                        // Pick car with best score (closest + best aligned)
                        if (score > bestScore)
                        {
                            closestCar = car;
                            closestDistance = distance;
                            bestScore = score;
                        }
                    }
                }
            }
        }
        
        // Switch to homing mode if target found
        if (closestCar != null)
        {
            targetCar = closestCar;
            isHomingMode = true;
#if UNITY_EDITOR
            Debug.Log($"🎯 Homing missile locked onto {targetCar.name} at distance {closestDistance:F1}m! (AHEAD only)");
#endif
        }
    }
    
    private bool IsValidTarget(CarController car)
    {
        if (car == null || car == ownerCar) return false;
        
        // Check if car has active shield (don't chase shielded cars as priority)
        ShieldPowerUp shield = car.GetComponent<ShieldPowerUp>();
        if (shield != null && shield.IsShieldActive())
        {
            // Still valid, but we can chase them
            return true;
        }
        
        return true;
    }

    private void CheckForCarsNearby()
    {
        // Helper: returns true only if 'car' is in front of the owner car
        bool IsAheadOfOwner(CarController car)
        {
            if (ownerCar == null) return true; // no owner info, allow
            Vector3 dirFromOwner = (car.transform.position - ownerCar.transform.position).normalized;
            return Vector3.Dot(ownerCar.transform.forward, dirFromOwner) > 0f;
        }

        // First try layer mask detection
        Collider[] nearCars = Physics.OverlapSphere(transform.position, detectionRadius, carMask);
        
        foreach (Collider col in nearCars)
        {
            // Check if this is a car with "Car" tag
            if (col.CompareTag("Car"))
            {
                CarController car = col.GetComponent<CarController>();
                if (car != null && car != ownerCar && IsAheadOfOwner(car))
                {
#if UNITY_EDITOR
                    Debug.Log($"Waypoint Missile detected enemy: {car.name}");
#endif
                    HitCar(car);
                    return;
                }
            }
        }

        // Fallback: Search for any car with "Car" tag in radius (no layer mask)
        Collider[] allColliders = Physics.OverlapSphere(transform.position, detectionRadius);
        foreach (Collider col in allColliders)
        {
            if (col.CompareTag("Car"))
            {
                CarController car = col.GetComponent<CarController>();
                if (car != null && car != ownerCar && IsAheadOfOwner(car))
                {
#if UNITY_EDITOR
                    Debug.Log($"Waypoint Missile detected enemy (fallback): {car.name}");
#endif
                    HitCar(car);
                    return;
                }
            }
        }
    }

    private void HitCar(CarController car)
    {
        hasHit = true;
        PowerUpUIController.ReportPowerUpHit(ownerCar, car, PowerUpType.ShuntRed);

#if UNITY_EDITOR
        Debug.Log($"💥 Waypoint Missile HIT: {car.name}");
#endif

        // Calculate hit position at the BACK of the car (declare once for entire function)
        Vector3 hitBackPos = car.transform.position - car.transform.forward * 2f;

        // Check if car has active shield
        ShieldPowerUp shield = car.GetComponent<ShieldPowerUp>();
        if (shield != null && shield.IsShieldActive())
        {
#if UNITY_EDITOR
            Debug.Log($"🛡️ Homing Missile blocked by {car.name}'s shield! Shield will be destroyed to protect car.");
#endif
            
            Vector3 hitPos = car.transform.position;
            
            // Instantly destroy shield locally (no delay, instant break)
            shield.DestroyShield(hitPos);
            
            // ❌ DON'T show full missile explosion effects when shield blocks
            // Player should only see shield flash/break effects, not missile explosion
            // This ensures attacker (Player 1) doesn't see false impact on shielded car (Player 2)
            
#if UNITY_EDITOR
            Debug.Log($"✅ Car {car.name} protected! Shield destroyed, missile blocked.");
#endif
            
            // Instantly destroy shield locally (no delay, instant break)
            shield.DestroyShield(hitPos);
            
            // IMPORTANT: Send RPC FIRST before destroying locally
            // This ensures RPC reaches other clients before missile is gone
            if (PhotonNetwork.IsConnected && ownerCar != null)
            {
                PhotonView targetPhotonView = car.GetComponent<PhotonView>();
                if (targetPhotonView != null)
                {
                    ShuntRedPowerUp ownerShunt = ownerCar.GetComponent<ShuntRedPowerUp>();
                    if (ownerShunt != null && ownerShunt.photonView != null)
                    {
                        // Tell OTHER clients to destroy the missile (shield already destroyed locally)
                        // Send only owner ViewID and sequence (2 parameters)
                        ownerShunt.photonView.RPC("RPC_WaypointMissileHitShield", RpcTarget.Others, 
                            ownerPhotonViewID, missileSequence);
#if UNITY_EDITOR
                        Debug.Log($"📡 Sent RPC to destroy missile {missileID} on other clients (shield hit)");
#endif
                    }
                }
            }
            
            // Destroy locally AFTER sending RPC
            Destroy(gameObject);
            return;
        }

        // Play hit sound only if enough time has passed since launch (to avoid clash with launch sound)
        if (hitSound != null && elapsedTime >= minHitSoundDelay)
        {
            GameOptions.PlaySfxAtPoint(hitSound, hitBackPos, 1f);
        }
        
        // Spawn hit effects at the back of the car
        if (hitEffect != null)
        {
            GameObject effect = Instantiate(hitEffect, hitBackPos, Quaternion.identity);
            Destroy(effect, 5f); // Auto-cleanup after 5 seconds
        }
        
        if (hitEffect2 != null)
        {
            GameObject effect2 = Instantiate(hitEffect2, hitBackPos, Quaternion.identity);
            Destroy(effect2, 5f); // Auto-cleanup after 5 seconds
        }
        
        // Calculate forces using values from ShuntRedPowerUp Inspector
        Vector3 forwardForce = car.transform.forward * impactForwardForce;
        Vector3 upwardForce = Vector3.up * impactUpwardForce;
        Vector3 forcePoint = car.transform.position - car.transform.forward * 2f; // Rear point
        Vector3 flipTorque = car.transform.right * impactFlipTorque;
        
        // Check if target is a remote car (not owned by this client)
        PhotonView carPhotonView = car.GetComponent<PhotonView>();
        bool isRemoteCar = PhotonNetwork.IsConnected && carPhotonView != null && !carPhotonView.IsMine;
        
        if (isRemoteCar)
        {
            // ✅ Remote car - ONLY send RPC, don't apply forces locally
            // This prevents attacker from seeing false impact on their screen
#if UNITY_EDITOR
            Debug.Log($"🌐 Homing Missile hit REMOTE car {car.name} - sending RPC only, no local forces");
#endif
            
            if (ownerCar != null)
            {
                ShuntRedPowerUp ownerShunt = ownerCar.GetComponent<ShuntRedPowerUp>();
                if (ownerShunt != null && ownerShunt.photonView != null)
                {
                    ownerShunt.photonView.RPC("RPC_ApplyHomingMissileImpact", RpcTarget.Others, carPhotonView.ViewID, forwardForce, upwardForce, forcePoint, flipTorque);
                    ownerShunt.photonView.RPC("RPC_ShowHitEffects", RpcTarget.Others, hitBackPos);
#if UNITY_EDITOR
                    Debug.Log($"📡 Sent RPC for remote car impact");
#endif
                }
            }
        }
        else
        {
            // ✅ Local/owned car - apply forces locally AND sync with network
#if UNITY_EDITOR
            Debug.Log($"🎯 Homing Missile hit LOCAL car {car.name} - applying forces locally");
#endif
            
            ApplyImpactToRigidbody(car, forwardForce, upwardForce, forcePoint, flipTorque);
            
            // Sync with network if multiplayer
            if (PhotonNetwork.IsConnected && carPhotonView != null)
            {
                if (ownerCar != null)
                {
                    ShuntRedPowerUp ownerShunt = ownerCar.GetComponent<ShuntRedPowerUp>();
                    if (ownerShunt != null && ownerShunt.photonView != null)
                    {
                        ownerShunt.photonView.RPC("RPC_ApplyHomingMissileImpact", RpcTarget.Others, carPhotonView.ViewID, forwardForce, upwardForce, forcePoint, flipTorque);
                        ownerShunt.photonView.RPC("RPC_ShowHitEffects", RpcTarget.Others, hitBackPos);
#if UNITY_EDITOR
                        Debug.Log($"📡 Sent RPC to sync with other clients");
#endif
                    }
                }
            }
        }

        // IMPORTANT: Send RPC FIRST before destroying locally
        // Sync missile destruction with ALL clients
        if (PhotonNetwork.IsConnected && ownerCar != null)
        {
            ShuntRedPowerUp ownerShunt = ownerCar.GetComponent<ShuntRedPowerUp>();
            if (ownerShunt != null && ownerShunt.photonView != null)
            {
                // Send to ALL clients (including this one)
                ownerShunt.photonView.RPC("RPC_DestroyWaypointMissile", RpcTarget.All, ownerPhotonViewID, missileSequence);
#if UNITY_EDITOR
                Debug.Log($"📡 Sent RPC to destroy missile {missileID} on ALL clients (car hit)");
#endif
            }
        }
        
        // Destroy locally AFTER sending RPC
#if UNITY_EDITOR
        Debug.Log($"🗑️ Destroying missile {missileID} after hitting {car.name}");
#endif
        Destroy(gameObject);
    }

    /// <summary>
    /// Apply impact force to rigidbody (used locally and via RPC)
    /// </summary>
    private void ApplyImpactToRigidbody(CarController car, Vector3 forwardForce, Vector3 upwardForce, Vector3 forcePoint, Vector3 flipTorque)
    {
        if (car.RB != null)
        {
            car.RB.AddForceAtPosition(forwardForce + upwardForce, forcePoint, ForceMode.Impulse);
            car.RB.AddTorque(flipTorque, ForceMode.Impulse);
            
            // Trigger hit vignette effect for player car
            PowerUpSystem carPowerUpSystem = car.GetComponent<PowerUpSystem>();
            if (carPowerUpSystem != null)
            {
                carPowerUpSystem.TriggerHitVignetteEffect();
            }
            
#if UNITY_EDITOR
            Debug.Log($"Applied REAR IMPACT to {car.name}: Force={forwardForce + upwardForce}, Torque={flipTorque}");
#endif
        }
        else
        {
#if UNITY_EDITOR
            Debug.LogWarning($"Car {car.name} has no Rigidbody!");
#endif
        }
    }

    /// <summary>
    /// Set missile as visual-only for remote clients
    /// </summary>
    public void SetVisualOnly(bool visualOnly)
    {
        isVisualOnly = visualOnly;
        if (visualOnly)
        {
#if UNITY_EDITOR
            Debug.Log($"WaypointMissile {missileID}: Set to visual-only mode (remote client)");
#endif
        }
    }

    /// <summary>
    /// Get the owner car of this missile
    /// </summary>
    public CarController GetOwnerCar()
    {
        return ownerCar;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasHit || isVisualOnly) return; // Skip if visual only

        // Backup collision detection via trigger
        if (other.CompareTag("Car"))
        {
            CarController car = other.GetComponent<CarController>();
            if (car != null && car != ownerCar)
            {
#if UNITY_EDITOR
                Debug.Log($"Waypoint Missile TRIGGER HIT: {car.name}");
#endif
                HitCar(car);
            }
        }
    }

    private void OnDestroy()
    {
        // Unregister from tracking dictionary
        if (!string.IsNullOrEmpty(missileID) && allMissiles.ContainsKey(missileID))
        {
            allMissiles.Remove(missileID);
#if UNITY_EDITOR
            Debug.Log($"🗑️ Missile {missileID} unregistered from tracking");
#endif
        }
    }
    
    /// <summary>
    /// Get missile ID
    /// </summary>
    public string GetMissileID()
    {
        return missileID;
    }
    
    /// <summary>
    /// Get owner PhotonView ID
    /// </summary>
    public int GetOwnerPhotonViewID()
    {
        return ownerPhotonViewID;
    }
    
    /// <summary>
    /// Get missile sequence number
    /// </summary>
    public int GetMissileSequence()
    {
        return missileSequence;
    }
    
    /// <summary>
    /// Static method to destroy missile by owner ViewID and sequence
    /// </summary>
    public static void DestroyMissileByID(int ownerViewID, int sequence)
    {
        string missileID = $"{ownerViewID}_{sequence}";
        
        if (allMissiles.ContainsKey(missileID))
        {
            WaypointMissile missile = allMissiles[missileID];
            if (missile != null && missile.gameObject != null)
            {
#if UNITY_EDITOR
                Debug.Log($"🎯 Destroying missile {missileID} (ViewID: {ownerViewID}, Seq: {sequence})");
#endif
                Destroy(missile.gameObject);
            }
            else
            {
#if UNITY_EDITOR
                Debug.LogWarning($"⚠️ Missile {missileID} found in dictionary but GameObject is null!");
#endif
                allMissiles.Remove(missileID);
            }
        }
        else
        {
#if UNITY_EDITOR
            Debug.LogWarning($"⚠️ Missile {missileID} not found in tracking dictionary! (ViewID: {ownerViewID}, Seq: {sequence})");
#endif
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }
}
