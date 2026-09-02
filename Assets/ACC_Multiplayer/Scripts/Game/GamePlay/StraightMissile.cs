using UnityEngine;
using Photon.Pun;
using System.Collections;

/// <summary>
/// Straight-flying missile projectile (non-homing)
/// Shoots in a straight line and explodes on impact
/// </summary>
public class StraightMissile : MonoBehaviourPunCallbacks
{
    [Header("Missile Settings")]
    private float speed = 80f;
    private float maxLifetime = 8f;
    private float minDistanceToHit = 4f; // Increased from 2 for better detection
    private float impactForce = 12000f; // Strong force like Barge
    private float upwardForce = 4000f; // Strong lift to knock cars aside
    private float impactRadius = 5f; // Increased from 3 for wider detection
    private float spinForce = 1500f; // Strong rotation for dramatic effect
    private float sideForce = 8000f; // Lateral force to push cars sideways
    private float targetDetectionRange = 100f; // Range to detect nearest car
    private float aimCorrectionTime = 0.5f; // Only correct aim for 0.5 seconds
    private float maxAimCorrectionAngle = 15f; // Max 15 degrees correction per second

    private Vector3 direction;
    private CarController ownerCar;
    private GameObject explosionPrefab;
    private Color missileColor;
    private Rigidbody rb;
    private float lifetimeTimer = 0f;
    private bool hasImpacted = false;
    private CarController targetCar; // Initial target for aim correction
    private bool aimCorrectionActive = true; // Only correct aim briefly
    private bool isVisualOnly = false; // For remote clients (no collision detection)

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
        }
        rb.useGravity = false;
        rb.isKinematic = false;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
    }

    /// <summary>
    /// Initialize the straight missile
    /// </summary>
    public void Initialize(
        Vector3 fireDirection,
        float missileSpeed,
        float lifetime,
        CarController owner,
        GameObject hitEffect,
        Color color,
        float hitDistance,
        float forwardImpact,
        float upwardImpact,
        float radius,
        float spinImpact,
        float sideImpact,
        float detectionRange)
    {
        speed = missileSpeed;
        maxLifetime = lifetime;
        minDistanceToHit = hitDistance;
        impactForce = forwardImpact;
        upwardForce = upwardImpact;
        impactRadius = radius;
        spinForce = spinImpact;
        sideForce = sideImpact;
        targetDetectionRange = detectionRange;
        ownerCar = owner;
        explosionPrefab = hitEffect;
        missileColor = color;

        // Find nearest car for homing
        targetCar = FindNearestCar();
        
        if (targetCar != null)
        {
            // Aim at the nearest car's position (at car center level)
            Vector3 targetPos = targetCar.transform.position + Vector3.up * 0.5f; // Lower aim point
            direction = (targetPos - transform.position).normalized;
            
            // Keep missile very horizontal - minimal vertical movement
            direction.y = Mathf.Clamp(direction.y, -0.05f, 0.05f);
            direction.Normalize();
            
            // Rotate missile to face target
            rb.rotation = Quaternion.LookRotation(direction);
            
            #if UNITY_EDITOR
            Debug.Log($"StraightMissile: Locked onto {targetCar.name}, distance: {Vector3.Distance(transform.position, targetCar.transform.position):F1}m");
            #endif
        }
        else
        {
            // No target found, use forward direction
            direction = fireDirection.normalized;
            #if UNITY_EDITOR
            Debug.Log("StraightMissile: No target found, shooting straight ahead");
            #endif
        }

        // Set initial velocity
        if (rb != null)
        {
            rb.velocity = direction * speed;
        }

        #if UNITY_EDITOR
        Debug.Log($"StraightMissile: Initialized, flying at {speed} m/s");
        #endif
    }

    /// <summary>
    /// Find the nearest enemy car within detection range
    /// </summary>
    private CarController FindNearestCar()
    {
        CarController[] allCars = FindObjectsOfType<CarController>();
        CarController nearestCar = null;
        float nearestDistance = targetDetectionRange;

        foreach (CarController car in allCars)
        {
            if (car == ownerCar) continue; // Skip own car
            if (car == null || car.gameObject == null) continue;

            // Check if car is in front of the OWNER CAR (not just in front of missile)
            // This prevents locking onto cars directly behind the shooter
            Vector3 dirToCarFromOwner = car.transform.position - ownerCar.transform.position;
            float ownerAngle = Vector3.Angle(ownerCar.transform.forward, dirToCarFromOwner);
            if (ownerAngle > 90f) continue; // Must be in front hemisphere of owner

            // Also check if car is in front of the missile
            Vector3 dirToCar = car.transform.position - transform.position;
            float angle = Vector3.Angle(transform.forward, dirToCar);
            
            // Consider cars within 120 degree cone in front
            if (angle > 120f) continue;

            float distance = dirToCar.magnitude;
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestCar = car;
            }
        }

        return nearestCar;
    }

    private void Update()
    {
        if (hasImpacted) return;

        // Update lifetime
        lifetimeTimer += Time.deltaTime;

        // Self-destruct after lifetime
        if (lifetimeTimer >= maxLifetime)
        {
            #if UNITY_EDITOR
            Debug.Log("StraightMissile: Lifetime expired");
            #endif
            ExplodeMissile();
            return;
        }

        // Skip collision detection if visual only (for remote clients)
        if (isVisualOnly) return;

        // Check proximity to target car for manual hit detection
        if (targetCar != null && targetCar.gameObject != null)
        {
            float distanceToCar = Vector3.Distance(transform.position, targetCar.transform.position);
            if (distanceToCar <= minDistanceToHit)
            {
                #if UNITY_EDITOR
                Debug.Log($"StraightMissile: Proximity hit on {targetCar.name} at {distanceToCar:F2}m!");
                #endif
                ApplyImpactToCar(targetCar, null);
                ExplodeMissile();
                return;
            }
        }
    }

    private void FixedUpdate()
    {
        if (hasImpacted) return;

        // Only do slight aim correction in first 0.5 seconds
        if (aimCorrectionActive && lifetimeTimer < aimCorrectionTime && targetCar != null && targetCar.gameObject != null)
        {
            // Calculate direction to target at car level
            Vector3 targetPosition = targetCar.transform.position + Vector3.up * 0.5f;
            Vector3 directionToTarget = (targetPosition - transform.position).normalized;
            
            // Keep it mostly horizontal
            directionToTarget.y = Mathf.Clamp(directionToTarget.y, -0.1f, 0.1f);
            directionToTarget.Normalize();
            
            // Check angle difference
            float angleToTarget = Vector3.Angle(direction, directionToTarget);
            
            // Only correct if target is close to our aim (within reasonable cone)
            if (angleToTarget < 30f)
            {
                // Gently adjust direction towards target (not full homing)
                direction = Vector3.RotateTowards(direction, directionToTarget, maxAimCorrectionAngle * Mathf.Deg2Rad * Time.fixedDeltaTime, 0f);
                rb.rotation = Quaternion.LookRotation(direction);
            }
        }
        else
        {
            // After correction time, just fly straight
            aimCorrectionActive = false;
        }

        // Maintain velocity in current direction
        if (rb != null)
        {
            rb.velocity = direction * speed;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (hasImpacted || isVisualOnly) return; // Skip collision if visual only

        // Check what we hit
        CarController hitCar = collision.gameObject.GetComponent<CarController>();
        
        if (hitCar != null && hitCar != ownerCar)
        {
            // Hit an enemy car
            #if UNITY_EDITOR
            Debug.Log($"StraightMissile: Hit {hitCar.name}!");
            #endif
            
            // FIRST: Send RPC to destroy missile on ALL clients immediately
            if (PhotonNetwork.IsConnected && ownerCar != null)
            {
                TripleMissilePowerUp ownerPowerUp = ownerCar.GetComponent<TripleMissilePowerUp>();
                if (ownerPowerUp != null && ownerPowerUp.photonView != null)
                {
                    ownerPowerUp.photonView.RPC("RPC_DestroyMissileAtPosition", RpcTarget.All, transform.position);
                    #if UNITY_EDITOR
                    Debug.Log($"📡 Sent RPC to destroy missile on ALL clients");
                    #endif
                }
            }
            
            // Apply impact (shield check happens inside)
            ApplyImpactToCar(hitCar, collision);
            
            // Explode locally if not already done
            if (!hasImpacted)
            {
                ExplodeMissile();
            }
        }
        else if (hitCar == ownerCar)
        {
            // Hit own car - ignore collision
            Physics.IgnoreCollision(collision.collider, GetComponent<Collider>());
        }
        else
        {
            // Hit terrain/obstacle
            #if UNITY_EDITOR
            Debug.Log($"StraightMissile: Hit {collision.gameObject.name}");
            #endif
            ExplodeMissile();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasImpacted || isVisualOnly) return; // Skip collision if visual only

        // Check what we hit
        CarController hitCar = other.GetComponent<CarController>();
        
        if (hitCar != null && hitCar != ownerCar)
        {
            // Hit an enemy car
            #if UNITY_EDITOR
            Debug.Log($"StraightMissile: Trigger hit {hitCar.name}!");
            #endif
            
            // FIRST: Send RPC to destroy missile on ALL clients immediately
            if (PhotonNetwork.IsConnected && ownerCar != null)
            {
                TripleMissilePowerUp ownerPowerUp = ownerCar.GetComponent<TripleMissilePowerUp>();
                if (ownerPowerUp != null && ownerPowerUp.photonView != null)
                {
                    ownerPowerUp.photonView.RPC("RPC_DestroyMissileAtPosition", RpcTarget.All, transform.position);
                    #if UNITY_EDITOR
                    Debug.Log($"📡 Sent RPC to destroy missile on ALL clients (trigger)");
                    #endif
                }
            }
            
            // Apply impact (shield check happens inside)
            ApplyImpactToCar(hitCar, null);
            
            // Explode locally if not already done
            if (!hasImpacted)
            {
                ExplodeMissile();
            }
        }
    }

    /// <summary>
    /// Called when missile gets close enough to target for impact
    /// </summary>
    private void OnImpact()
    {
        if (hasImpacted) return;
        hasImpacted = true;

        // Stop physics
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        // Apply impact to nearby cars
        Collider[] hitColliders = Physics.OverlapSphere(transform.position, impactRadius);
        foreach (var hitCollider in hitColliders)
        {
            CarController car = hitCollider.GetComponent<CarController>();
            if (car != null && car != ownerCar)
            {
                Vector3 dummyPoint = transform.position; // Use missile position
                Collision dummyCollision = null; // We don't need collision data for proximity
                ApplyImpactToCar(car, dummyCollision);
            }
        }

        ExplodeMissile();
    }

    /// <summary>
    /// Apply impact force and stun to the hit car
    /// </summary>
    private void ApplyImpactToCar(CarController car, Collision collision)
    {
        PowerUpUIController.ReportPowerUpHit(ownerCar, car, PowerUpType.TripleMissile);

        Vector3 hitPosition = transform.position;
        
        // Get PhotonView once at the start (avoid duplicate declaration)
        PhotonView carPhotonView = car.GetComponent<PhotonView>();
        
        // Check if car has active shield
        ShieldPowerUp shield = car.GetComponent<ShieldPowerUp>();
        if (shield != null && shield.IsShieldActive())
        {
            #if UNITY_EDITOR
            Debug.Log($"🛡️ StraightMissile: Blocked by {car.name}'s shield! Shield takes damage.");
            #endif
            
            // Instantly destroy shield with missile hit
            #if UNITY_EDITOR
            Debug.Log($"🛡️ LOCAL: Triple missile instantly destroying {car.name}'s shield");
            #endif
            shield.DestroyShield(hitPosition);
            
            // Mark as impacted so we don't double-process
            hasImpacted = true;
            
            // Show explosion effects when hitting shield (on local client)
            SpawnExplosionEffect(hitPosition);
            
            // Sync shield hit with network
            if (PhotonNetwork.IsConnected && ownerCar != null)
            {
                if (carPhotonView != null)
                {
                    TripleMissilePowerUp ownerPowerUp = ownerCar.GetComponent<TripleMissilePowerUp>();
                    if (ownerPowerUp != null && ownerPowerUp.photonView != null)
                    {
                        // Send RPC to OTHER clients to instantly destroy shield
                        ownerPowerUp.photonView.RPC("RPC_MissileHitShield", RpcTarget.Others, carPhotonView.ViewID, hitPosition);
                        #if UNITY_EDITOR
                        Debug.Log($"📡 Sent RPC for shield hit to other clients");
                        #endif
                    }
                }
            }
            
            #if UNITY_EDITOR
            Debug.Log($"✅ Car {car.name} protected! Shield absorbed missile with explosion effects.");
            #endif
            
            // Destroy missile after effects
            Destroy(gameObject, 0.1f);
            
            // Don't apply impact forces - shield protected
            return;
        }

        // Calculate main impact direction
        Vector3 impactDirection = direction;
        impactDirection.y = 0.3f; // Upward angle
        impactDirection.Normalize();

        // Calculate perpendicular (side) direction for lateral push
        Vector3 sideDirection = Vector3.Cross(impactDirection, Vector3.up).normalized;
        // Randomly push left or right
        float sidePushMultiplier = Random.Range(-1f, 1f) > 0 ? 1f : -1f;
        sideDirection *= sidePushMultiplier;

        // Check if target is a remote car (not owned by this client)
        bool isRemoteCar = PhotonNetwork.IsConnected && carPhotonView != null && !carPhotonView.IsMine;
        
        if (isRemoteCar)
        {
            // ✅ Remote car - ONLY send RPC, don't apply forces locally
            #if UNITY_EDITOR
            Debug.Log($"🌐 Triple Missile hit REMOTE car {car.name} - sending RPC only, no local forces");
            #endif
            
            if (ownerCar != null)
            {
                TripleMissilePowerUp ownerPowerUp = ownerCar.GetComponent<TripleMissilePowerUp>();
                if (ownerPowerUp != null && ownerPowerUp.photonView != null)
                {
                    ownerPowerUp.photonView.RPC("RPC_ApplyMissileImpact", RpcTarget.Others, carPhotonView.ViewID, impactDirection, sideDirection, impactForce, upwardForce, sideForce, spinForce);
                    #if UNITY_EDITOR
                    Debug.Log($"📡 Sent RPC for remote car impact (missile destroy already sent earlier)");
                    #endif
                }
            }
        }
        else
        {
            // ✅ Local/owned car - apply forces locally AND sync with network
            #if UNITY_EDITOR
            Debug.Log($"🎯 Triple Missile hit LOCAL car {car.name} - applying forces locally");
            #endif
            
            ApplyForceToRigidbody(car.GetComponent<Rigidbody>(), impactDirection, sideDirection);
            
            // Sync with network if multiplayer
            if (PhotonNetwork.IsConnected && ownerCar != null && carPhotonView != null)
            {
                TripleMissilePowerUp ownerPowerUp = ownerCar.GetComponent<TripleMissilePowerUp>();
                if (ownerPowerUp != null && ownerPowerUp.photonView != null)
                {
                    ownerPowerUp.photonView.RPC("RPC_ApplyMissileImpact", RpcTarget.Others, carPhotonView.ViewID, impactDirection, sideDirection, impactForce, upwardForce, sideForce, spinForce);
                    #if UNITY_EDITOR
                    Debug.Log($"📡 Sent RPC to sync with other clients (missile destroy already sent earlier)");
                    #endif
                }
            }
        }

        #if UNITY_EDITOR
        Debug.Log($"StraightMissile: BARGE-STYLE HIT on {car.name} - car knocked aside powerfully!");
        #endif
    }

    /// <summary>
    /// Apply physical forces to rigidbody (used locally and via RPC)
    /// </summary>
    private void ApplyForceToRigidbody(Rigidbody carRb, Vector3 impactDirection, Vector3 sideDirection)
    {
        if (carRb == null) return;

        // Trigger hit vignette effect for player car
        CarController car = carRb.GetComponent<CarController>();
        if (car != null)
        {
            PowerUpSystem carPowerUpSystem = car.GetComponent<PowerUpSystem>();
            if (carPowerUpSystem != null)
            {
                carPowerUpSystem.TriggerHitVignetteEffect();
            }
        }

        // Bypass WallDeflectionHandler's downforce/Y-cap so the launch can throw
        // the car into the air even when it's touching a wall or another car.
        var wdh = carRb.GetComponent<WallDeflectionHandler>();
        if (wdh != null) wdh.NotifyPowerUpHit();

        // Strong forward impact - like being hit by Barge
        carRb.AddForce(impactDirection * impactForce, ForceMode.Impulse);

        // Strong upward force to lift car off ground
        carRb.AddForce(Vector3.up * upwardForce, ForceMode.Impulse);
        
        // Strong sideways force - THIS is what makes cars go to the side like Barge
        carRb.AddForce(sideDirection * sideForce, ForceMode.Impulse);
        
        // Heavy rotation for dramatic tumbling effect
        Vector3 torque = new Vector3(
            Random.Range(-1f, 1f) * spinForce,
            Random.Range(-1f, 1f) * spinForce * 0.7f,
            Random.Range(-1f, 1f) * spinForce
        );
        carRb.AddTorque(torque, ForceMode.Impulse);
    }

    /// <summary>
    /// Explode the missile and destroy it
    /// </summary>
    public void ExplodeMissile()
    {
        if (hasImpacted) return;
        hasImpacted = true;

        // Stop physics
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        // Spawn explosion effect
        SpawnExplosionEffect(transform.position);

        // Destroy missile immediately
        Destroy(gameObject);
    }

    /// <summary>
    /// Spawn explosion effect at specified position
    /// </summary>
    private void SpawnExplosionEffect(Vector3 position)
    {
        if (explosionPrefab != null)
        {
            GameObject explosion = Instantiate(explosionPrefab, position, Quaternion.identity);
            Destroy(explosion, 3f);
            
            // Customize explosion color
            if (explosion != null)
            {
                ParticleSystem[] explosionParticles = explosion.GetComponentsInChildren<ParticleSystem>();
                foreach (var particles in explosionParticles)
                {
                    if (particles != null)
                    {
                        var main = particles.main;
                        main.startColor = missileColor;
                    }
                }
            }
        }
        else
        {
            // Create default explosion effect
            GameObject explosion = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            explosion.transform.position = position;
            explosion.transform.localScale = Vector3.one * 4f;
            
            Renderer renderer = explosion.GetComponent<Renderer>();
            Material mat = new Material(Shader.Find("Standard"));
            mat.color = missileColor;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", missileColor * 5f);
            renderer.material = mat;
            
            Destroy(explosion.GetComponent<Collider>());
            Destroy(explosion, 0.3f);
        }
    }

    /// <summary>
    /// Set missile as visual-only for remote clients (no collision detection)
    /// </summary>
    public void SetVisualOnly(bool visualOnly)
    {
        isVisualOnly = visualOnly;
        if (visualOnly)
        {
            #if UNITY_EDITOR
            Debug.Log("StraightMissile: Set to visual-only mode (remote client)");
            #endif
        }
    }
    
    /// <summary>
    /// Check if missile is visual-only (for remote clients)
    /// </summary>
    public bool IsVisualOnly()
    {
        return isVisualOnly;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, impactRadius);
        
        // Draw direction
        Gizmos.color = Color.red;
        Gizmos.DrawLine(transform.position, transform.position + direction * 5f);
    }
}
