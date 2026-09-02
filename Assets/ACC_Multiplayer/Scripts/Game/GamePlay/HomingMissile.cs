using UnityEngine;
using Photon.Pun;
using System.Collections;

/// <summary>
/// Homing missile projectile that tracks and impacts a target
/// </summary>
public class HomingMissile : MonoBehaviourPunCallbacks
{
    [Header("Missile Settings")]
    [SerializeField] private float speed = 80f; // Fast but visible
    [SerializeField] private float initialLaunchBoost = 40f; // Launch boost
    [SerializeField] private float turnSpeed = 300f; // Fast turning
    [SerializeField] private float maxLifetime = 15f; // Extended if target found
    [SerializeField] private float noTargetLifetime = 5f; // Destroy after 5s if no target
    [SerializeField] private float minDistanceToHit = 3f;
    [SerializeField] private float acceleration = 12f; // Acceleration
    [SerializeField] private float groundHeight = 3f; // Height above ground to maintain
    [SerializeField] private float maxHeightDeviation = 5f; // Max height above/below ground level

    [Header("Impact Settings")]
    [SerializeField] private float impactForce = 8000f;
    [SerializeField] private float upwardForce = 3000f; // Flips cars into the air
    [SerializeField] private float impactRadius = 2f; // Small radius - hits only direct target
    [SerializeField] private float stunDuration = 2f;

    [Header("Visual Effects")]
    [SerializeField] private GameObject trailEffect;
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private Color missileColor = Color.red;
    [SerializeField] private ParticleSystem[] missileParticles;

    [Header("Audio")]
    [SerializeField] private AudioClip launchSound;
    [SerializeField] private AudioClip flyingSound;
    [SerializeField] private AudioClip explosionSound;
    [SerializeField] private AudioSource audioSource;

    private Transform target;
    private CarController targetCar;
    private CarController ownerCar;
    private PhotonView ownerPhotonView; // Store owner's PhotonView for RPC calls
    private float currentSpeed;
    private float lifetimeTimer;
    private bool hasImpacted = false;
    private bool hasValidTarget = false;
    private Rigidbody rb;
    private Vector3 launchDirection;
    
    // Unique identifier for this missile instance
    private string missileID;
    public string GetMissileID() => missileID;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = false;
        }

        // Setup audio
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1f;
            audioSource.maxDistance = 100f;
        }

        currentSpeed = speed;
    }

    /// <summary>
    /// Initialize the missile with a target, owner, and unique ID
    /// </summary>
    public void Initialize(Transform targetTransform, CarController owner, string uniqueID)
    {
        target = targetTransform;
        ownerCar = owner;
        missileID = uniqueID;
        
        // Store owner's PhotonView for RPC calls
        if (ownerCar != null)
        {
            ownerPhotonView = ownerCar.GetComponent<PhotonView>();
        }
        
        // Check if we have a valid target
        if (target != null)
        {
            targetCar = targetTransform.GetComponent<CarController>();
            hasValidTarget = true;
            #if UNITY_EDITOR
            Debug.Log($"HomingMissile: Locked on to {target.name}!");
            #endif
        }
        else
        {
            hasValidTarget = false;
            maxLifetime = noTargetLifetime; // Destroy after 5 seconds if no target
            #if UNITY_EDITOR
            Debug.Log("HomingMissile: No target found - will self-destruct in 5 seconds");
            #endif
        }

        // Store launch direction and apply initial forward boost
        launchDirection = transform.forward;
        currentSpeed = speed + initialLaunchBoost;
        
        // Apply immediate forward velocity for dramatic launch
        if (rb != null)
        {
            rb.velocity = launchDirection * currentSpeed;
        }

        // Play launch sound
        if (launchSound != null && audioSource != null)
        {
            GameOptions.PlaySfxOneShot(audioSource, launchSound);
        }

        // Play flying sound looped
        if (flyingSound != null && audioSource != null)
        {
            audioSource.clip = flyingSound;
            audioSource.loop = true;
            audioSource.Play();
        }

        // Enable trail
        if (trailEffect != null)
        {
            trailEffect.SetActive(true);
        }

        // Set missile color on particles
        if (missileParticles != null && missileParticles.Length > 0)
        {
            foreach (var particles in missileParticles)
            {
                if (particles != null)
                {
                    var main = particles.main;
                    main.startColor = missileColor;
                }
            }
        }
    }

    private void Update()
    {
        if (hasImpacted) return;

        // Increase lifetime timer
        lifetimeTimer += Time.deltaTime;
        
        // If no valid target, destroy after noTargetLifetime
        if (!hasValidTarget)
        {
            if (lifetimeTimer >= noTargetLifetime)
            {
                #if UNITY_EDITOR
                Debug.Log("HomingMissile: No target - self-destructing");
                #endif
                ExplodeMissile(false);
            }
            return;
        }
        
        // Check max lifetime
        if (lifetimeTimer >= maxLifetime)
        {
            ExplodeMissile(false);
            return;
        }

        // Check if target is still valid
        if (target == null || (targetCar != null && targetCar.gameObject == null))
        {
            #if UNITY_EDITOR
            Debug.Log("HomingMissile: Target destroyed - exploding");
            #endif
            ExplodeMissile(false);
            return;
        }
    }

    private void FixedUpdate()
    {
        if (hasImpacted) return;
        
        // If no valid target, just fly straight
        if (!hasValidTarget || target == null)
        {
            if (rb != null && !hasImpacted)
            {
                rb.velocity = transform.forward * currentSpeed;
            }
            return;
        }

        // Calculate direction to target
        Vector3 targetPosition = target.position + Vector3.up * 2f; // Aim at center/top of car
        Vector3 directionToTarget = (targetPosition - transform.position).normalized;
        
        // Keep missile low to follow road/track surface
        RaycastHit groundHit;
        if (Physics.Raycast(transform.position, Vector3.down, out groundHit, 50f))
        {
            float desiredHeight = groundHit.point.y + groundHeight;
            float currentHeight = transform.position.y;
            
            // Adjust vertical component to maintain ground height
            if (Mathf.Abs(currentHeight - desiredHeight) > 1f)
            {
                float heightCorrection = (desiredHeight - currentHeight) * 0.3f; // Smooth correction
                directionToTarget.y += heightCorrection;
                directionToTarget.Normalize();
            }
            
            // Prevent flying too high above track
            if (currentHeight > desiredHeight + maxHeightDeviation)
            {
                directionToTarget.y -= 0.5f; // Pull down
                directionToTarget.Normalize();
            }
        }

        // Calculate effective turn speed (slower initially for straight launch, faster later)
        float timeFactor = Mathf.Min(lifetimeTimer / 0.3f, 1f); // Ramp up faster over 0.3 seconds
        float effectiveTurnSpeed = Mathf.Lerp(turnSpeed * 0.5f, turnSpeed, timeFactor);

        // Rotate towards target aggressively
        Quaternion targetRotation = Quaternion.LookRotation(directionToTarget);
        rb.rotation = Quaternion.RotateTowards(rb.rotation, targetRotation, effectiveTurnSpeed * Time.fixedDeltaTime);

        // Reduce initial boost over time, then accelerate normally
        if (currentSpeed > speed)
        {
            currentSpeed -= initialLaunchBoost * Time.fixedDeltaTime * 1.5f; // Decay boost faster
            currentSpeed = Mathf.Max(currentSpeed, speed);
        }
        else
        {
            currentSpeed += acceleration * Time.fixedDeltaTime;
        }
        currentSpeed = Mathf.Min(currentSpeed, speed * 2f); // Cap at 2x base speed (160 max)

        // Move forward at high speed
        rb.velocity = transform.forward * currentSpeed;

        // Check distance to target (aim at center of car)
        Vector3 targetCenter = target.position + Vector3.up * 2f;
        float distance = Vector3.Distance(transform.position, targetCenter);
        if (distance <= minDistanceToHit)
        {
            OnImpact();
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (hasImpacted) return;
        hasImpacted = true;

        // Check if we hit the target or any car
        CarController hitCar = collision.gameObject.GetComponent<CarController>();
        if (hitCar != null && hitCar != ownerCar)
        {
            // Sync destruction with all clients FIRST (before local destroy)
            if (PhotonNetwork.IsConnected && ownerPhotonView != null)
            {
                ownerPhotonView.RPC("RPC_DestroyHomingMissile", RpcTarget.All, missileID);
                #if UNITY_EDITOR
                Debug.Log($"📡 Sent RPC to destroy homing missile {missileID} on all clients");
                #endif
            }
            
            // Apply impact effects then destroy immediately
            ApplyImpactToCar(hitCar);
            DestroyMissileImmediately();
        }
        else if (collision.gameObject.layer != LayerMask.NameToLayer("Car"))
        {
            // Hit terrain or obstacle - destroy immediately
            DestroyMissileImmediately();
            
            // Sync destruction with all clients
            if (PhotonNetwork.IsConnected && ownerPhotonView != null)
            {
                ownerPhotonView.RPC("RPC_DestroyHomingMissile", RpcTarget.All, missileID);
            }
        }
    }

    private void OnImpact()
    {
        if (hasImpacted) return;
        hasImpacted = true;

        // Stop missile physics completely
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        #if UNITY_EDITOR
        Debug.Log("HomingMissile: Impact detected!");
        #endif

        // Apply impact to nearby cars (limited radius for single target)
        Collider[] hitColliders = Physics.OverlapSphere(transform.position, impactRadius);
        bool hitEnemy = false;
        
        foreach (var hitCollider in hitColliders)
        {
            CarController car = hitCollider.GetComponent<CarController>();
            if (car != null && car != ownerCar)
            {
                if (hitEnemy) continue; // Only hit first enemy found
                
                hitEnemy = true;
                ApplyImpactToCar(car);
                break; // Exit after hitting first enemy
            }
        }

        // Sync destruction with all clients FIRST (before local destroy)
        if (PhotonNetwork.IsConnected && ownerPhotonView != null)
        {
            ownerPhotonView.RPC("RPC_DestroyHomingMissile", RpcTarget.All, missileID);
            #if UNITY_EDITOR
            Debug.Log($"📡 Sent RPC to destroy homing missile {missileID} on all clients (proximity hit)");
            #endif
        }
        
        // Destroy missile immediately after impact
        DestroyMissileImmediately();
    }

    private void ApplyImpactToCar(CarController car)
    {
        PowerUpUIController.ReportPowerUpHit(ownerCar, car, PowerUpType.Missile);

        // Calculate direction from explosion to car
        Vector3 direction = (car.transform.position - transform.position).normalized;
        
        // Add upward component to flip car
        direction.y = 0.5f;
        direction.Normalize();

        Vector3 hitPosition = transform.position;

        // Get PhotonView of target car
        PhotonView carPhotonView = car.GetComponent<PhotonView>();
        
        // Check if car has active shield
        ShieldPowerUp shield = car.GetComponent<ShieldPowerUp>();
        if (shield != null && shield.IsShieldActive())
        {
            #if UNITY_EDITOR
            Debug.Log($"🛡️ HomingMissile: Blocked by {car.name}'s shield! Shield takes damage.");
            #endif
            
            // Instantly destroy shield with homing missile hit
            #if UNITY_EDITOR
            Debug.Log($"🛡️ LOCAL: Homing missile instantly destroying {car.name}'s shield");
            #endif
            shield.DestroyShield(hitPosition);
            
            // Mark as impacted to prevent double processing
            hasImpacted = true;
            
            // Sync shield hit with network
            if (PhotonNetwork.IsConnected && ownerPhotonView != null && carPhotonView != null)
            {
                ownerPhotonView.RPC("RPC_HomingMissileHitShield", RpcTarget.All, carPhotonView.ViewID, hitPosition);
                #if UNITY_EDITOR
                Debug.Log($"📡 Sent RPC for homing missile shield hit to ALL clients");
                #endif
            }
            
            #if UNITY_EDITOR
            Debug.Log($"✅ Car {car.name} protected! Shield absorbed homing missile.");
            #endif
            
            // Don't apply impact forces - shield protected
            return;
        }
        
        // Check if target is a remote car (not owned by this client)
        bool isRemoteCar = PhotonNetwork.IsConnected && carPhotonView != null && !carPhotonView.IsMine;
        
        if (isRemoteCar)
        {
            // Remote car - ONLY send RPC, don't apply forces locally
            #if UNITY_EDITOR
            Debug.Log($"🌐 Homing Missile hit REMOTE car {car.name} - sending RPC only");
            #endif
            
            if (PhotonNetwork.IsConnected && ownerPhotonView != null)
            {
                ownerPhotonView.RPC("RPC_ApplyHomingMissileImpact", RpcTarget.Others, carPhotonView.ViewID, direction);
                #if UNITY_EDITOR
                Debug.Log($"📡 Sent RPC for homing missile impact");
                #endif
            }
        }
        else
        {
            // Local car - apply forces locally AND sync with network
            #if UNITY_EDITOR
            Debug.Log($"🎯 Homing Missile hit LOCAL car {car.name} - applying forces locally");
            #endif
            
            ApplyForceToRigidbody(car.GetComponent<Rigidbody>(), direction);
            
            // Sync with network if multiplayer
            if (PhotonNetwork.IsConnected && ownerPhotonView != null && carPhotonView != null)
            {
                ownerPhotonView.RPC("RPC_ApplyHomingMissileImpact", RpcTarget.Others, carPhotonView.ViewID, direction);
                #if UNITY_EDITOR
                Debug.Log($"📡 Sent RPC to sync homing missile impact");
                #endif
            }
        }

        // Stun the car (only on local/owned cars)
        if (!isRemoteCar)
        {
            StartCoroutine(StunCar(car));
        }
    }

    private void ApplyForceToRigidbody(Rigidbody carRb, Vector3 direction)
    {
        if (carRb == null) return;

        // Bypass WallDeflectionHandler's downforce/Y-cap so the flip-launch
        // works even when the target is touching a wall or another car.
        var wdh = carRb.GetComponent<WallDeflectionHandler>();
        if (wdh != null) wdh.NotifyPowerUpHit();

        // Apply impact force
        carRb.AddForce(direction * impactForce, ForceMode.Impulse);

        // Apply upward force to flip
        carRb.AddForce(Vector3.up * upwardForce, ForceMode.Impulse);
        
        // Add torque for rotation
        carRb.AddTorque(Random.insideUnitSphere * 500f, ForceMode.Impulse);

        #if UNITY_EDITOR
        Debug.Log($"HomingMissile: Applied forces to car - Flipping into the air!");
        #endif
    }

    private void DestroyMissileImmediately()
    {
        // Play explosion sound if available
        if (explosionSound != null && audioSource != null)
        {
            GameOptions.PlaySfxAtPoint(explosionSound, transform.position);
        }

        // Spawn explosion effect at position
        if (explosionPrefab != null)
        {
            GameObject explosion = Instantiate(explosionPrefab, transform.position, Quaternion.identity);
            Destroy(explosion, 2f);
            
            // Customize explosion color
            if (explosion != null)
            {
                ParticleSystem[] explosionParticles = explosion.GetComponentsInChildren<ParticleSystem>();
                foreach (var particles in explosionParticles)
                {
                    var main = particles.main;
                    main.startColor = missileColor;
                }
            }
        }

        // Destroy missile immediately - no delay
        Destroy(gameObject);
    }

    private IEnumerator StunCar(CarController car)
    {
        // Disable car controls temporarily
        car.enabled = false;
        yield return new WaitForSeconds(stunDuration);
        if (car != null)
        {
            car.enabled = true;
        }
    }

    private void ExplodeMissile(bool impactSuccess)
    {
        // Stop audio
        if (audioSource != null)
        {
            audioSource.Stop();
        }

        // Play explosion sound
        if (explosionSound != null && audioSource != null)
        {
            GameOptions.PlaySfxOneShot(audioSource, explosionSound);
        }

        // Spawn explosion effect
        if (explosionPrefab != null)
        {
            GameObject explosion = Instantiate(explosionPrefab, transform.position, Quaternion.identity);
            Destroy(explosion, 3f);
            
            // Customize explosion color
            if (explosion != null)
            {
                ParticleSystem[] explosionParticles = explosion.GetComponentsInChildren<ParticleSystem>();
                foreach (var particles in explosionParticles)
                {
                    var main = particles.main;
                    main.startColor = missileColor;
                }
            }
        }

        // Disable visual components immediately
        if (trailEffect != null)
        {
            trailEffect.SetActive(false);
        }

        MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>();
        foreach (var renderer in renderers)
        {
            renderer.enabled = false;
        }

        // Destroy the missile after a short delay to let sound play
        Destroy(gameObject, 2f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, impactRadius);
    }
}
