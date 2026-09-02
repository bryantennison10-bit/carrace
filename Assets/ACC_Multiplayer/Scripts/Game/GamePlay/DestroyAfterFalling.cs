using UnityEngine;
using System.Collections;

/// <summary>
/// Keeps a destructible object fixed until a car hits it, then releases it with
/// momentum from the car and destroys it after a delay.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class DestroyAfterFalling : MonoBehaviour
{
    [Header("Destroy Settings")]
    [Tooltip("Time in seconds before object is destroyed after being hit")]
    [SerializeField] private float destroyDelay = 5f;
    
    [Tooltip("Minimum car speed required before this object is released")]
    [SerializeField] private float minimumHitSpeed = 2f;

    [Header("Physics Settings")]
    [Tooltip("Object stays fixed in place until a car hits it")]
    [SerializeField] private bool freezeUntilHit = true;

    [Tooltip("Use trigger detection before the hit so the car does not lose momentum")]
    [SerializeField] private bool useTriggerBeforeHit = true;

    [Tooltip("Ignore collision with the hitting car after release to avoid slowing the car")]
    [SerializeField] private bool ignoreHittingCarAfterRelease = true;

    [Tooltip("How much of the car velocity is transferred to this object")]
    [SerializeField] private float velocityTransfer = 0.9f;

    [Tooltip("Extra upward velocity added when released")]
    [SerializeField] private float upwardVelocity = 1.5f;

    [Tooltip("Extra spin applied when released")]
    [SerializeField] private float torqueStrength = 8f;

    [Tooltip("Detach from parent on release so parent non-uniform scale does not stretch the falling object")]
    [SerializeField] private bool detachFromParentOnRelease = true;
    
    [Header("Effect (Optional)")]
    [Tooltip("Particle effect when destroyed")]
    [SerializeField] private GameObject destroyEffect;
    
    private Rigidbody rb;
    private Collider[] objectColliders;
    private bool isDestroying = false;
    private bool hasReleased = false;
    private bool[] originalTriggerStates;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        objectColliders = GetComponentsInChildren<Collider>();
        originalTriggerStates = new bool[objectColliders.Length];

        if (objectColliders.Length == 0)
        {
            Debug.LogWarning($"{nameof(DestroyAfterFalling)} on {gameObject.name} needs at least one Collider to detect car hits.");
        }

        for (int i = 0; i < objectColliders.Length; i++)
        {
            originalTriggerStates[i] = objectColliders[i].isTrigger;

            if (useTriggerBeforeHit)
            {
                objectColliders[i].isTrigger = true;
            }
        }

        if (freezeUntilHit)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }
    
    private void OnCollisionEnter(Collision collision)
    {
        if (hasReleased)
        {
            return;
        }

        CarController car = GetCarFrom(collision.gameObject);

        if (car == null)
        {
            return;
        }

        ReleaseFromCar(car);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasReleased)
        {
            return;
        }

        CarController car = GetCarFrom(other.gameObject);

        if (car == null)
        {
            return;
        }

        ReleaseFromCar(car);
    }

    private CarController GetCarFrom(GameObject hitObject)
    {
        CarController car = hitObject.GetComponent<CarController>();

        if (car == null)
        {
            car = hitObject.GetComponentInParent<CarController>();
        }

        return car;
    }

    private void ReleaseFromCar(CarController car)
    {
        Rigidbody carRb = car.RB != null ? car.RB : car.GetComponent<Rigidbody>();

        if (carRb == null || carRb.velocity.magnitude < minimumHitSpeed)
        {
            return;
        }

        hasReleased = true;

        DetachFromScaledParent();
        RestoreColliderStates();

        if (ignoreHittingCarAfterRelease)
        {
            IgnoreCarCollisions(car);
        }

        rb.isKinematic = false;
        rb.useGravity = true;
        rb.WakeUp();

        Vector3 carVelocity = carRb.velocity;
        Vector3 awayFromCar = transform.position - car.transform.position;

        if (awayFromCar.sqrMagnitude < 0.01f)
        {
            awayFromCar = carVelocity;
        }

        awayFromCar.y = 0f;
        awayFromCar.Normalize();

        Vector3 releaseVelocity = carVelocity * velocityTransfer;
        releaseVelocity += awayFromCar * Mathf.Max(carVelocity.magnitude * 0.25f, 1f);
        releaseVelocity.y = Mathf.Max(releaseVelocity.y, upwardVelocity);

        rb.velocity = releaseVelocity;
        rb.angularVelocity = Random.insideUnitSphere * torqueStrength;

        StartDestroyTimer();
    }

    private void RestoreColliderStates()
    {
        for (int i = 0; i < objectColliders.Length; i++)
        {
            if (objectColliders[i] != null)
            {
                objectColliders[i].isTrigger = originalTriggerStates[i];
            }
        }
    }

    private void DetachFromScaledParent()
    {
        if (!detachFromParentOnRelease || transform.parent == null)
        {
            return;
        }

        transform.SetParent(null, true);
    }

    private void IgnoreCarCollisions(CarController car)
    {
        Collider[] carColliders = car.GetComponentsInChildren<Collider>();

        foreach (Collider objectCollider in objectColliders)
        {
            if (objectCollider == null)
            {
                continue;
            }

            foreach (Collider carCollider in carColliders)
            {
                if (carCollider != null)
                {
                    Physics.IgnoreCollision(objectCollider, carCollider, true);
                }
            }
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
        
        // Spawn destroy effect if assigned
        if (destroyEffect != null)
        {
            GameObject effect = Instantiate(destroyEffect, transform.position, Quaternion.identity);
            Destroy(effect, 3f); // Auto-destroy effect after 3 seconds
        }
        
        // Destroy this object
        Destroy(gameObject);
    }
}
