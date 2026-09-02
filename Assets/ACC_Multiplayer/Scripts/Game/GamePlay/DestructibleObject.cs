using UnityEngine;
using System.Collections;

/// <summary>
/// Complete destructible object script with automatic physics setup
/// Just attach this to any object - it will handle all physics and destruction automatically
/// Object will be destroyed 5 seconds after being hit by a car
/// </summary>
public class DestructibleObject : MonoBehaviour
{
    [Header("Destruction Settings")]
    [Tooltip("Time in seconds before object is destroyed after being hit")]
    [SerializeField] private float destroyDelay = 5f;
    
    [Tooltip("Minimum impact force required to trigger destruction")]
    [SerializeField] private float minimumImpactForce = 5f;
    
    [Header("Physics Settings")]
    [Tooltip("Mass of the object")]
    [SerializeField] private float mass = 10f;
    
    [Tooltip("Drag applied to the object")]
    [SerializeField] private float drag = 0.5f;
    
    [Tooltip("Angular drag applied to rotation")]
    [SerializeField] private float angularDrag = 0.5f;
    
    [Tooltip("Object starts frozen until hit")]
    [SerializeField] private bool startKinematic = true;
    
    [Header("Effects (Optional)")]
    [Tooltip("Particle effect spawned when destroyed")]
    [SerializeField] private GameObject destroyEffect;
    
    [Tooltip("Sound played when hit")]
    [SerializeField] private AudioClip hitSound;
    
    [Tooltip("Sound played when destroyed")]
    [SerializeField] private AudioClip destroySound;
    
    private Rigidbody rb;
    private AudioSource audioSource;
    private bool isDestroying = false;
    private bool hasBeenHit = false;
    
    private void Awake()
    {
        SetupPhysics();
        SetupAudio();
    }
    
    /// <summary>
    /// Automatically setup Rigidbody and physics properties
    /// </summary>
    private void SetupPhysics()
    {
        // Add Rigidbody if not present
        rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
        }
        
        // Configure Rigidbody properties
        rb.mass = mass;
        rb.drag = drag;
        rb.angularDrag = angularDrag;
        rb.useGravity = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        
        // Start kinematic if specified (frozen until hit)
        if (startKinematic)
        {
            rb.isKinematic = true;
        }
        
        // Ensure there's a collider and make it a trigger
        Collider col = GetComponent<Collider>();
        if (col == null)
        {
            // Add a box collider as default
            BoxCollider boxCol = gameObject.AddComponent<BoxCollider>();
            Debug.LogWarning($"DestructibleObject on {gameObject.name}: No collider found, added BoxCollider. Adjust collider bounds as needed.");
            col = boxCol;
        }
        
        // Make collider a trigger so it doesn't cause physical collision
        col.isTrigger = true;
    }
    
    /// <summary>
    /// Setup audio source for sound effects
    /// </summary>
    private void SetupAudio()
    {
        if (hitSound != null || destroySound != null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 1f; // 3D sound
            }
        }
    }
    
    private void OnTriggerEnter(Collider other)
    {
        // Check if hit by car
        CarController carController = other.GetComponent<CarController>();
        if (carController == null)
        {
            carController = other.GetComponentInParent<CarController>();
        }
        
        if (carController != null && !isDestroying)
        {
            // Get car's velocity to check if it's moving fast enough
            Rigidbody carRb = carController.GetComponent<Rigidbody>();
            if (carRb != null)
            {
                float carSpeed = carRb.velocity.magnitude;
                
                // Only trigger if car is moving with minimum speed
                if (carSpeed >= minimumImpactForce * 0.5f)
                {
                    OnHitByCar(carController, carRb);
                }
            }
        }
    }
    
    /// <summary>
    /// Called when object is hit by a car with sufficient force
    /// </summary>
    private void OnHitByCar(CarController carController, Rigidbody carRb)
    {
        if (!hasBeenHit)
        {
            hasBeenHit = true;
            
            // Disable trigger and enable physics
            Collider objectCollider = GetComponent<Collider>();
            objectCollider.isTrigger = false;
            
            if (rb.isKinematic)
            {
                rb.isKinematic = false;
            }
            
            // Immediately ignore collision with car to prevent any physics interaction
            Collider[] carColliders = carController.GetComponentsInChildren<Collider>();
            foreach (Collider carCollider in carColliders)
            {
                Physics.IgnoreCollision(objectCollider, carCollider, true);
            }
            
            // Get car's velocity
            Vector3 carVelocity = carRb.velocity;
            
            // Calculate impact direction (away from car)
            Vector3 impactDirection = (transform.position - carController.transform.position).normalized;
            
            // Apply strong force based on car's speed to make object fly away
            float carSpeed = carVelocity.magnitude;
            float forceMultiplier = Mathf.Max(carSpeed * 2f, 10f); // Minimum force even at low speed
            rb.AddForce(impactDirection * forceMultiplier * mass, ForceMode.Impulse);
            
            // Add upward force to make it fly up slightly
            rb.AddForce(Vector3.up * forceMultiplier * mass * 0.3f, ForceMode.Impulse);
            
            // Add random rotation for more dynamic effect
            rb.AddTorque(Random.insideUnitSphere * forceMultiplier * 0.5f, ForceMode.Impulse);
            
            // Play hit sound
            if (audioSource != null && hitSound != null)
            {
                GameOptions.PlaySfxOneShot(audioSource, hitSound);
            }
            
            // Start destroy timer
            StartDestroyTimer();
        }
    }
    
    /// <summary>
    /// Start the destroy countdown
    /// </summary>
    public void StartDestroyTimer()
    {
        if (!isDestroying)
        {
            isDestroying = true;
            StartCoroutine(DestroyAfterDelay());
        }
    }
    
    private IEnumerator DestroyAfterDelay()
    {
        // Wait for specified delay
        yield return new WaitForSeconds(destroyDelay);
        
        // Play destroy sound
        if (audioSource != null && destroySound != null)
        {
            // Play sound at position before destroying object
            GameOptions.PlaySfxAtPoint(destroySound, transform.position);
        }
        
        // Spawn destroy effect if assigned
        if (destroyEffect != null)
        {
            GameObject effect = Instantiate(destroyEffect, transform.position, Quaternion.identity);
            Destroy(effect, 3f); // Auto-destroy effect after 3 seconds
        }
        
        // Destroy this object
        Destroy(gameObject);
    }
    
    /// <summary>
    /// Manually trigger destruction (can be called from other scripts)
    /// </summary>
    public void DestroyImmediate()
    {
        if (!isDestroying)
        {
            isDestroying = true;
            StartCoroutine(DestroyAfterDelay());
        }
    }
    
    /// <summary>
    /// Check if object is currently in destroy countdown
    /// </summary>
    public bool IsDestroying()
    {
        return isDestroying;
    }
}
