using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using Photon.Pun;

/// <summary>
/// Thunder Shock powerup - Places 3 thunder zones ahead on the track that slow down enemy cars
/// </summary>
[RequireComponent(typeof(CarController))]
public class ThunderShockPowerUp : MonoBehaviourPunCallbacks
{
    [Header("Thunder Settings")]
    [SerializeField] private int numberOfThunders = 3; // Number of thunder zones to spawn
    [SerializeField] private float initialThunderOffset = 120f; // How far ahead to start placing thunders (like Blur game)
    [SerializeField] private float thunderSpacing = 30f; // Distance between each thunder (2 waypoints ~ 30m)
    [SerializeField] private float thunderRadius = 5f; // Detection radius for each thunder
    [SerializeField] private float thunderHeight = 50f; // Height from which thunder strikes down
    [SerializeField] private float thunderLifetime = 8f; // How long each thunder lasts
    [SerializeField] private float spreadRange = 8f; // Random spread on X/Z axis (left/right of waypoint)
    [SerializeField] private float targetSpeedKmh = 40f; // Target speed in km/hr when hit by thunder (30-50 recommended)
    [SerializeField] private float slowdownDuration = 2f; // How long slow effect lasts (increased to 2s for smoother effect)
    [SerializeField] private LayerMask carLayerMask;

    [Header("Visual Effects")]
    [SerializeField] private GameObject thunderEffectPrefab; // Thunder visual effect
    [SerializeField] private Color thunderColor = new Color(0.3f, 0.5f, 1f, 1f); // Blue/Electric
    [SerializeField] private Vector3 effectRotation = new Vector3(-90f, 0f, 0f); // Rotation of thunder effect (Euler angles)
    [SerializeField] private bool useParticleCollision = false; // If true, slow effect triggers on particle collision (default: false, uses trigger colliders)
    [SerializeField] private ParticleSystem thunderParticles;
    
    [Header("Audio")]
    [SerializeField] private AudioClip thunderSound;
    [SerializeField] private AudioClip thunderSpawnSound; // Sound when thunder spawns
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
    }

    public void ActivateThunderShock(System.Action callback = null)
    {
        if (isActive)
        {
            callback?.Invoke();
            return;
        }

        onComplete = callback;
        StartCoroutine(PlaceThunderZones());
    }

    private IEnumerator PlaceThunderZones()
    {
        isActive = true;

        // Get car's current position on circuit
        float carProgress = GetCarProgressDistance();
        
        if (carProgress < 0)
        {
#if UNITY_EDITOR
            Debug.Log("ThunderShock: Could not get car progress on circuit!");
#endif
            isActive = false;
            onComplete?.Invoke();
            yield break;
        }

        WaypointCircuit circuit = PositioningSystem.PositioningAndAiPath;
        
#if UNITY_EDITOR
        Debug.Log($"ThunderShock: Placing {numberOfThunders} thunder zones ahead of car at progress {carProgress:F1}");
#endif

        List<Vector3> thunderPositions = new List<Vector3>();

        // Place thunders ahead on the track (starting from initialThunderOffset)
        for (int i = 0; i < numberOfThunders; i++)
        {
            float targetProgress = carProgress + initialThunderOffset + (thunderSpacing * i);
            
            // Get position on circuit
            WaypointCircuit.RoutePoint routePoint = circuit.GetRoutePoint(targetProgress);
            
            // Add random spread on X and Z axis (perpendicular to track)
            // Ensure minimum spread of 8 and maximum of 10 to avoid center line
            float xSpread = Random.value > 0.5f ? Random.Range(8f, 10f) : Random.Range(-10f, -8f);
            float zSpread = Random.value > 0.5f ? Random.Range(8f, 10f) : Random.Range(-10f, -8f);
            
            Vector3 randomSpread = new Vector3(xSpread, 0, zSpread);
            
            Vector3 thunderPos = routePoint.position + Vector3.up * thunderHeight + randomSpread;
            
            thunderPositions.Add(thunderPos);
            
            // Create thunder zone
            CreateThunderZone(thunderPos, i);
            
            // Play thunder spawn sound at the position where it spawns
            if (thunderSpawnSound != null)
            {
                GameOptions.PlaySfxAtPoint(thunderSpawnSound, thunderPos, 1.0f);
#if UNITY_EDITOR
                Debug.Log($"Thunder spawn sound played at position {thunderPos}");
#endif
            }
        }

        // Play thunder sound
        if (thunderSound != null && audioSource != null)
        {
            GameOptions.PlaySfxOneShot(audioSource, thunderSound);
        }

        // Sync with network if multiplayer
        if (PhotonNetwork.IsConnected && photonView != null)
        {
            photonView.RPC("RPC_PlaceThunderZones", RpcTarget.Others, thunderPositions.ToArray());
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

    private void CreateThunderZone(Vector3 position, int index)
    {
        GameObject thunder;

        // Use assigned prefab if available, otherwise create default
        if (thunderEffectPrefab != null)
        {
            thunder = Instantiate(thunderEffectPrefab, position, Quaternion.identity);
            thunder.name = $"ThunderZone_{index}";
            
            // Apply rotation only to particle effect, not the entire object
            ParticleSystem ps = thunder.GetComponentInChildren<ParticleSystem>();
            if (ps != null)
            {
                ps.transform.localRotation = Quaternion.Euler(effectRotation);
            }
        }
        else
        {
            // Create default thunder visual (cylinder from top to bottom)
            thunder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            thunder.name = $"ThunderZone_{index}";
            thunder.transform.position = position;
            // Make it tall enough to reach ground from height
            thunder.transform.localScale = new Vector3(thunderRadius * 2f, thunderHeight, thunderRadius * 2f); // Top to bottom strike
            thunder.transform.rotation = Quaternion.identity; // Keep vertical

            // Visual setup
            Renderer renderer = thunder.GetComponent<Renderer>();
            Material mat = new Material(Shader.Find("Standard"));
            mat.color = new Color(thunderColor.r, thunderColor.g, thunderColor.b, 0.3f); // Semi-transparent
            mat.SetFloat("_Mode", 3); // Transparent mode
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", thunderColor * 2f);
            renderer.material = mat;

            // Remove physics collider (we'll use trigger)
            Destroy(thunder.GetComponent<Collider>());
        }

        // Create a ground-level trigger zone (since thunder is high up)
        GameObject groundTrigger = new GameObject("ThunderGroundTrigger");
        // Keep on Default layer — traffic-system commit restricted the LayerCollisionMatrix
        // and Ignore Raycast no longer collides with Player/Road layers, breaking trigger detection.
        
        // Position at ground level in world space (not as child to avoid rotation issues)
        Vector3 groundPosition = position - Vector3.up * thunderHeight;
        groundTrigger.transform.position = groundPosition;
        groundTrigger.transform.rotation = Quaternion.identity; // Always upright
        groundTrigger.transform.localScale = Vector3.one; // Ensure scale is 1,1,1
        
        // Add sphere collider at ground level - matched to particle effect size
        SphereCollider triggerCollider = groundTrigger.AddComponent<SphereCollider>();
        triggerCollider.radius = thunderRadius * 0.5f; // Tightly matched to particle effect
        triggerCollider.isTrigger = true; // MUST be trigger to not block physically
        triggerCollider.center = Vector3.zero; // Center at ground level
        
        // Add additional Box Collider as backup (sometimes sphere misses at high speeds)
        BoxCollider backupCollider = groundTrigger.AddComponent<BoxCollider>();
        backupCollider.size = new Vector3(thunderRadius * 1.0f, 5f, thunderRadius * 1.0f); // Same as radius for tight fit
        backupCollider.center = new Vector3(0, 2.5f, 0); // Center vertically
        backupCollider.isTrigger = true;
        
        if (useParticleCollision)
        {
            triggerCollider.enabled = false; // Disable triggers when using particle collision
            backupCollider.enabled = false;
        }
        
        // Add rigidbody to ground trigger (required for triggers to work)
        Rigidbody groundRb = groundTrigger.AddComponent<Rigidbody>();
        groundRb.isKinematic = true;
        groundRb.useGravity = false;
        groundRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // Better detection for fast moving objects

        // Add Rigidbody to main thunder object (kinematic to stay in place)
        Rigidbody rb = thunder.GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = thunder.AddComponent<Rigidbody>();
        }
        rb.isKinematic = true;
        rb.useGravity = false;

        // Add thunder zone component to the ground trigger (so it gets collision events)
        ThunderZone zoneComponent = groundTrigger.AddComponent<ThunderZone>();
        zoneComponent.Initialize(thunderLifetime, carController, hitSound, targetSpeedKmh, slowdownDuration, this, useParticleCollision, carLayerMask);
        
        // Link ground trigger to thunder for cleanup
        groundTrigger.transform.parent = thunder.transform;
        
        // Setup particle collision if using particle system
        if (useParticleCollision)
        {
            SetupParticleCollision(thunder);
        }
    }

    #region Photon RPC

    [PunRPC]
    private void RPC_PlaceThunderZones(Vector3[] positions)
    {
        // Create FUNCTIONAL thunder zones for other players (not visual-only!)
        // Each client needs to detect when their own cars enter these zones
        for (int i = 0; i < positions.Length; i++)
        {
            CreateThunderZone(positions[i], i);
            
            // Play thunder spawn sound at each thunder position
            if (thunderSpawnSound != null)
            {
                GameOptions.PlaySfxAtPoint(thunderSpawnSound, positions[i], 1.0f);
            }
        }
        
        // Play thunder sound
        if (thunderSound != null && audioSource != null)
        {
            GameOptions.PlaySfxOneShot(audioSource, thunderSound);
        }
    }

    private GameObject CreateThunderZoneVisual(Vector3 position, int index)
    {
        GameObject thunder;

        if (thunderEffectPrefab != null)
        {
            thunder = Instantiate(thunderEffectPrefab, position, Quaternion.identity);
            thunder.name = $"ThunderZone_{index}_Visual";
            
            // Apply rotation only to particle effect
            ParticleSystem ps = thunder.GetComponentInChildren<ParticleSystem>();
            if (ps != null)
            {
                ps.transform.localRotation = Quaternion.Euler(effectRotation);
            }
        }
        else
        {
            thunder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            thunder.name = $"ThunderZone_{index}_Visual";
            thunder.transform.position = position;
            // Make it tall enough to reach ground from height
            thunder.transform.localScale = new Vector3(thunderRadius * 2f, thunderHeight, thunderRadius * 2f);
            thunder.transform.rotation = Quaternion.identity;

            Renderer renderer = thunder.GetComponent<Renderer>();
            Material mat = new Material(Shader.Find("Standard"));
            mat.color = new Color(thunderColor.r, thunderColor.g, thunderColor.b, 0.3f);
            mat.SetFloat("_Mode", 3);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", thunderColor * 2f);
            renderer.material = mat;

            Destroy(thunder.GetComponent<Collider>());
        }

        // Create ground-level trigger
        GameObject groundTrigger = new GameObject("GroundTrigger");
        // Keep on Default layer so it collides with cars under the new LayerCollisionMatrix.
        
        // Position at ground level in world space
        Vector3 groundPosition = position - Vector3.up * thunderHeight;
        groundTrigger.transform.position = groundPosition;
        groundTrigger.transform.rotation = Quaternion.identity;
        
        SphereCollider triggerCollider = groundTrigger.AddComponent<SphereCollider>();
        triggerCollider.radius = thunderRadius;
        triggerCollider.isTrigger = true;
        
        if (useParticleCollision)
        {
            triggerCollider.enabled = false;
        }
        
        Rigidbody groundRb = groundTrigger.AddComponent<Rigidbody>();
        groundRb.isKinematic = true;
        groundRb.useGravity = false;

        Rigidbody rb = thunder.GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = thunder.AddComponent<Rigidbody>();
        }
        rb.isKinematic = true;
        rb.useGravity = false;

        // Add thunder zone component to ground trigger
        ThunderZone zoneComponent = groundTrigger.AddComponent<ThunderZone>();
        zoneComponent.Initialize(thunderLifetime, carController, hitSound, targetSpeedKmh, slowdownDuration, this, useParticleCollision, carLayerMask);
        
        // Link for cleanup
        groundTrigger.transform.parent = thunder.transform;
        
        // Setup particle collision if using particle system
        if (useParticleCollision)
        {
            SetupParticleCollision(thunder);
        }

        return thunder;
    }

    /// <summary>
    /// RPC to apply slowdown (DEPRECATED - no longer used)
    /// Thunder zones now handle collisions locally on each client
    /// Keeping this for backwards compatibility
    /// </summary>
    [PunRPC]
    public void RPC_ApplySlowdown(int targetViewID, float slowFactor, float duration)
    {
        // This RPC is no longer called - thunder zones detect collisions locally
#if UNITY_EDITOR
        Debug.Log($"⚡ RPC_ApplySlowdown called (deprecated) - should not happen!");
#endif
    }

    private void SetupParticleCollision(GameObject thunderObject)
    {
        // Find or setup particle system
        ParticleSystem ps = thunderObject.GetComponentInChildren<ParticleSystem>();
        
        if (ps != null)
        {
            // Enable collision module
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.collidesWith = carLayerMask;
            collision.sendCollisionMessages = true;
            collision.maxCollisionShapes = 256;
            
#if UNITY_EDITOR
            Debug.Log($"Thunder Particle Collision enabled on {ps.name}");
#endif
        }
    }

    #endregion
}

/// <summary>
/// Thunder zone component - handles collision and slowdown effect
/// </summary>
public class ThunderZone : MonoBehaviour
{
    private float lifetime;
    private CarController ownerCar;
    private AudioClip hitSound;
    private float slowdownFactor;
    private float slowdownDuration;
    private ThunderShockPowerUp thunderPowerUp;
    private float pulseTimer = 0f;
    private Material zoneMaterial;
    private HashSet<CarController> affectedCars = new HashSet<CarController>(); // Track affected cars
    private bool useParticleCollision = false;
    private LayerMask carLayerMask;
    private List<ParticleCollisionEvent> collisionEvents = new List<ParticleCollisionEvent>();

    public void Initialize(float maxLifetime, CarController owner, AudioClip hit, float targetSpeed, float slowDuration, ThunderShockPowerUp powerUp, bool particleCollision = false, LayerMask layerMask = default)
    {
        lifetime = maxLifetime;
        ownerCar = owner;
        hitSound = hit;
        slowdownFactor = targetSpeed; // Now stores target speed (km/hr)
        slowdownDuration = slowDuration;
        thunderPowerUp = powerUp;
        useParticleCollision = particleCollision;
        carLayerMask = layerMask;

        // Get material for pulsing effect
        Renderer renderer = GetComponent<Renderer>();
        if (renderer != null)
        {
            zoneMaterial = renderer.material;
        }

        // Auto-destroy after lifetime
        Destroy(gameObject, lifetime);
    }

    private void Update()
    {
        // Pulsing electric effect
        if (zoneMaterial != null)
        {
            pulseTimer += Time.deltaTime * 5f; // Fast pulse
            float emission = 2f + Mathf.Sin(pulseTimer) * 2f;
            Color emissionColor = zoneMaterial.color * emission;
            zoneMaterial.SetColor("_EmissionColor", emissionColor);
        }
    }

    private void OnParticleCollision(GameObject other)
    {
        if (!useParticleCollision)
        {
            return;
        }

#if UNITY_EDITOR
        Debug.Log($"⚡ Particle collision detected with {other.name}");
#endif

        // Get particle system that collided
        ParticleSystem ps = GetComponentInChildren<ParticleSystem>();
        if (ps == null)
        {
#if UNITY_EDITOR
            Debug.LogWarning("⚡ No ParticleSystem found!");
#endif
            return;
        }

        // Get collision events
        int numCollisionEvents = ps.GetCollisionEvents(other, collisionEvents);
#if UNITY_EDITOR
        Debug.Log($"⚡ Particle collision events: {numCollisionEvents}");
#endif
        
        if (numCollisionEvents > 0)
        {
            // Check if it's a car
            CarController car = other.GetComponent<CarController>();
            if (car == null)
            {
                car = other.GetComponentInParent<CarController>();
            }

            if (car != null && !affectedCars.Contains(car))
            {
#if UNITY_EDITOR
                Debug.Log($"⚡ Thunder particles collided with CAR: {car.name}!");
#endif
                affectedCars.Add(car);
                ApplySlowdownEffect(car);
            }
            else if (car == null)
            {
#if UNITY_EDITOR
                Debug.Log($"⚡ No CarController found on {other.name}");
#endif
            }
            else
            {
#if UNITY_EDITOR
                Debug.Log($"⚡ Car {car.name} already affected by particles");
#endif
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // Only use trigger collision if not using particle collision
        if (useParticleCollision)
        {
            return;
        }

#if UNITY_EDITOR
        Debug.Log($"⚡ Thunder zone trigger entered by {other.name}");
#endif

        // Check if it's a car
        CarController car = other.GetComponent<CarController>();
        if (car == null)
        {
            car = other.GetComponentInParent<CarController>();
        }

        if (car != null && !affectedCars.Contains(car))
        {
#if UNITY_EDITOR
            Debug.Log($"⚡ Thunder zone triggered by CAR: {car.name}!");
#endif
            affectedCars.Add(car); // Add to set to prevent multiple triggers
            ApplySlowdownEffect(car);
        }
        else if (car == null)
        {
#if UNITY_EDITOR
            Debug.Log($"⚡ No CarController found on {other.name}");
#endif
        }
        else
        {
#if UNITY_EDITOR
            Debug.Log($"⚡ Car {car.name} already affected");
#endif
        }
    }

    private void ApplySlowdownEffect(CarController car)
    {
#if UNITY_EDITOR
        Debug.Log($"⚡ ApplySlowdownEffect called for {car.name}");
#endif
        
        // Get PhotonView
        PhotonView carPhotonView = car.GetComponent<PhotonView>();
        
        // In multiplayer, only apply slowdown to cars owned by this client
        // This prevents duplicate slowdown application across clients
        if (PhotonNetwork.IsConnected && carPhotonView != null && !carPhotonView.IsMine)
        {
#if UNITY_EDITOR
            Debug.Log($"⚡ Skipping slowdown for {car.name} - not owned by this client");
#endif
            return;
        }

        PowerUpUIController.ReportPowerUpHit(ownerCar, car, PowerUpType.ThunderShock);
        
        // Check if car has active shield
        ShieldPowerUp shield = car.GetComponent<ShieldPowerUp>();
        if (shield != null && shield.IsShieldActive())
        {
#if UNITY_EDITOR
            Debug.Log($"🛡️ Thunder blocked by {car.name}'s shield! Shield absorbs the hit.");
#endif
            
            // Damage shield with thunder damage amount (instant break)
            int thunderDamage = shield.GetThunderDamage();
            shield.TakeDamage(transform.position, thunderDamage);
            
            // Play hit sound
            if (hitSound != null)
            {
                GameOptions.PlaySfxAtPoint(hitSound, transform.position);
            }
            
            return; // Don't apply slowdown - shield protected
        }
        
        // Apply slowdown effect locally to our car
        ThunderSlowEffect slowEffect = car.gameObject.GetComponent<ThunderSlowEffect>();
        if (slowEffect == null)
        {
            slowEffect = car.gameObject.AddComponent<ThunderSlowEffect>();
#if UNITY_EDITOR
            Debug.Log($"⚡ Created new ThunderSlowEffect on {car.name}");
#endif
        }
        slowEffect.ApplySlowdown(slowdownFactor, slowdownDuration); // slowdownFactor is now target speed in km/hr
#if UNITY_EDITOR
        Debug.Log($"⚡ Applied slowdown to {car.name}: TargetSpeed={slowdownFactor}km/hr, Duration={slowdownDuration}s");
#endif

        // Trigger hit vignette effect for player car
        PowerUpSystem carPowerUpSystem = car.GetComponent<PowerUpSystem>();
        if (carPowerUpSystem != null)
        {
            carPowerUpSystem.TriggerHitVignetteEffect();
        }

        // Play hit sound
        if (hitSound != null)
        {
            GameOptions.PlaySfxAtPoint(hitSound, transform.position);
        }

        // ❌ NO RPC needed! Each client has thunder zones and detects collisions for their own cars
        // This prevents duplicate slowdown and race conditions
#if UNITY_EDITOR
        Debug.Log($"⚡ Slowdown applied locally - no RPC needed for thunder zones");
#endif
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, 5f); // Thunder radius
    }
}

/// <summary>
/// Component that applies slowdown effect to car by gradually reducing speed to target
/// No brake-like effect - smooth speed reduction
/// </summary>
public class ThunderSlowEffect : MonoBehaviour
{
    private Rigidbody carRigidbody;
    private float slowdownEndTime;
    private bool isSlowed = false;
    private float targetSpeedKmh; // Target speed in km/hr (30-50)
    private float targetSpeedMs; // Target speed in m/s for Unity
    private float originalSpeed; // Speed when thunder hit
    private float slowdownTransitionTime = 0.5f; // Time to transition to target speed (smooth)

    private void Awake()
    {
        CarController carController = GetComponent<CarController>();
        if (carController != null && carController.RB != null)
        {
            carRigidbody = carController.RB;
        }
    }

    public void ApplySlowdown(float targetSpeedKmPerHr, float duration)
    {
        if (carRigidbody == null)
        {
#if UNITY_EDITOR
            Debug.LogWarning("⚡ ThunderSlowEffect: Rigidbody is null! Cannot apply slowdown.");
#endif
            return;
        }

        // If already slowed, extend duration and update target if lower
        if (isSlowed)
        {
            slowdownEndTime = Mathf.Max(slowdownEndTime, Time.time + duration);
            targetSpeedKmh = Mathf.Min(targetSpeedKmh, targetSpeedKmPerHr); // Use lower speed
            targetSpeedMs = targetSpeedKmh * 0.277778f; // Convert km/hr to m/s
#if UNITY_EDITOR
            Debug.Log($"⚡ Slowdown extended to {slowdownEndTime - Time.time:F1}s, target speed updated to {targetSpeedKmh}km/hr");
#endif
            return;
        }

        // Store target speed
        targetSpeedKmh = targetSpeedKmPerHr;
        targetSpeedMs = targetSpeedKmh * 0.277778f; // Convert km/hr to m/s (1 km/hr = 0.277778 m/s)
        
        // Store original speed
        originalSpeed = carRigidbody.velocity.magnitude;
        
        slowdownEndTime = Time.time + duration;
        isSlowed = true;

#if UNITY_EDITOR
        Debug.Log($"⚡ Thunder slowdown ACTIVE on {gameObject.name}: Current={originalSpeed * 3.6f:F1}km/hr → Target={targetSpeedKmh}km/hr, Duration={duration}s");
#endif
    }

    private void FixedUpdate()
    {
        if (isSlowed && carRigidbody != null)
        {
            float currentSpeed = carRigidbody.velocity.magnitude;
            
            // Only apply slowdown if current speed is above target
            if (currentSpeed > targetSpeedMs)
            {
                // Smooth lerp to target speed (no brake-like effect)
                // Calculate how much to reduce this frame
                float slowdownRate = (currentSpeed - targetSpeedMs) / slowdownTransitionTime;
                float newSpeed = Mathf.Max(currentSpeed - slowdownRate * Time.fixedDeltaTime, targetSpeedMs);
                
                // Apply new speed while maintaining direction
                if (currentSpeed > 0.01f)
                {
                    Vector3 direction = carRigidbody.velocity.normalized;
                    carRigidbody.velocity = direction * newSpeed;
                }
            }
            
            // Keep angular velocity stable
            carRigidbody.angularVelocity *= 0.95f;
        }
    }

    private void Update()
    {
        if (isSlowed && Time.time >= slowdownEndTime)
        {
            // Effect duration ended - car can now accelerate normally
#if UNITY_EDITOR
            Debug.Log($"⚡ Thunder slowdown ended on {gameObject.name}");
#endif
            isSlowed = false;
            Destroy(this); // Remove component when done
        }
    }
}
