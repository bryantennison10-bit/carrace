using UnityEngine;
using System.Collections;

/// <summary>
/// Destructible pole that falls when hit by car and destroys after delay
/// Attach this to poles or any breakable objects
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class DestructiblePole : MonoBehaviour
{
    [Header("Destruction Settings")]
    [Tooltip("Time in seconds before object is destroyed after being hit")]
    [SerializeField] private float destroyDelay = 5f;
    
    [Tooltip("Minimum impact force required to break the pole")]
    [SerializeField] private float minimumImpactForce = 5f;
    
    [Tooltip("Apply random torque when hit for realistic falling")]
    [SerializeField] private bool applyRandomTorque = true;
    
    [Tooltip("Random torque strength")]
    [SerializeField] private float torqueStrength = 50f;
    
    [Header("Effects (Optional)")]
    [Tooltip("Particle effect to play when destroyed")]
    [SerializeField] private GameObject destructionEffect;
    
    [Tooltip("Sound to play when hit")]
    [SerializeField] private AudioClip hitSound;
    
    private Rigidbody rb;
    private bool isDestroyed = false;
    private AudioSource audioSource;
    
    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        
        // Make rigidbody kinematic initially so pole doesn't fall on its own
        if (rb != null)
        {
            rb.isKinematic = true;
        }
        
        // Add audio source if hit sound is assigned
        if (hitSound != null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f; // 3D sound
        }
    }
    
    private void OnCollisionEnter(Collision collision)
    {
        // If already destroyed, ignore further collisions
        if (isDestroyed) return;
        
        // Check if hit by a car (you can adjust the tag or layer check)
        CarController car = collision.gameObject.GetComponent<CarController>();
        
        if (car != null)
        {
            // Calculate impact force
            float impactForce = collision.relativeVelocity.magnitude;
            
            // Only break if impact is strong enough
            if (impactForce >= minimumImpactForce)
            {
                BreakPole(collision);
            }
        }
    }
    
    private void BreakPole(Collision collision)
    {
        isDestroyed = true;
        
        // Make the pole fall by disabling kinematic
        if (rb != null)
        {
            rb.isKinematic = false;
            
            // Apply force at collision point for realistic falling
            Vector3 forceDirection = collision.relativeVelocity.normalized;
            rb.AddForceAtPosition(forceDirection * collision.relativeVelocity.magnitude * 100f, 
                                  collision.GetContact(0).point, 
                                  ForceMode.Impulse);
            
            // Add random torque for more realistic falling
            if (applyRandomTorque)
            {
                Vector3 randomTorque = new Vector3(
                    Random.Range(-torqueStrength, torqueStrength),
                    Random.Range(-torqueStrength, torqueStrength),
                    Random.Range(-torqueStrength, torqueStrength)
                );
                rb.AddTorque(randomTorque, ForceMode.Impulse);
            }
        }
        
        // Play hit sound
        if (audioSource != null && hitSound != null)
        {
            GameOptions.PlaySfxOneShot(audioSource, hitSound);
        }
        
        // Start destroy timer
        StartCoroutine(DestroyAfterDelay());
    }
    
    private IEnumerator DestroyAfterDelay()
    {
        // Wait for specified time
        yield return new WaitForSeconds(destroyDelay);
        
        // Spawn destruction effect if assigned
        if (destructionEffect != null)
        {
            GameObject effect = Instantiate(destructionEffect, transform.position, Quaternion.identity);
            
            // Auto-destroy the effect after 3 seconds
            Destroy(effect, 3f);
        }
        
        // Destroy the pole
        Destroy(gameObject);
    }
    
    // Optional: Method to break pole from code (useful for explosions, etc.)
    public void ForceBreak()
    {
        if (!isDestroyed && rb != null)
        {
            isDestroyed = true;
            rb.isKinematic = false;
            StartCoroutine(DestroyAfterDelay());
        }
    }
}
