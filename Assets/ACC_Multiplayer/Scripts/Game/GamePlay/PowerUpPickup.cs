using UnityEngine;
using Photon.Pun;

/// <summary>
/// Collectible powerup object that players can pick up during the race
/// </summary>
public class PowerUpPickup : MonoBehaviourPunCallbacks
{
    [Header("Powerup Settings")]
    [SerializeField] private PowerUpType powerUpType = PowerUpType.Nitro;
    [SerializeField] private float respawnTime = 10f;
    [SerializeField] private bool autoRespawn = true;

    [Header("Visual Settings")]
    [SerializeField] private GameObject visualObject;
    [SerializeField] private float rotationSpeed = 50f;
    [SerializeField] private float bobSpeed = 2f;
    [SerializeField] private float bobHeight = 0.5f;

    private Vector3 initialPosition;
    private bool isActive = true;
    private float bobTimer;
    private Vector3 _bobPos;  // Cached to avoid repeated struct copy

    private void Start()
    {
        if (visualObject == null)
        {
            Renderer renderer = GetComponentInChildren<Renderer>(true);
            visualObject = renderer != null ? renderer.gameObject : transform.GetChild(0).gameObject;
        }

        Animator animator = visualObject.GetComponent<Animator>();
        if (animator != null) animator.enabled = false;

        initialPosition = visualObject.transform.localPosition;
    }

    private void Update()
    {
        if (!isActive) return;

        // Rotate powerup
        visualObject.transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);

        // Bob up and down animation
        bobTimer += Time.deltaTime * bobSpeed;
        _bobPos = initialPosition;
        _bobPos.y += Mathf.Sin(bobTimer) * bobHeight;
        visualObject.transform.localPosition = _bobPos;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isActive) return;

        // Check if it's a car
        CarController car = other.GetComponent<CarController>();
        if (car != null)
        {
            // In multiplayer, only let the car owner collect (to avoid duplicate collection)
            PhotonView carPhotonView = car.GetComponent<PhotonView>();
            if (PhotonNetwork.IsConnected && carPhotonView != null)
            {
                // Only process on the car owner's client
                if (!carPhotonView.IsMine)
                {
                    return; // Not our car, ignore
                }
            }
            
            // Try to add powerup to the car
            PowerUpSystem powerUpSystem = car.GetComponent<PowerUpSystem>();
            if (powerUpSystem != null)
            {
                powerUpSystem.CollectPowerUp(powerUpType);
                
                // Sync collection with all clients using car's PhotonView
                if (PhotonNetwork.IsConnected && carPhotonView != null)
                {
                    // Send RPC through car's PhotonView with power-up position as identifier
                    carPhotonView.RPC("RPC_PowerUpCollectedAtPosition", RpcTarget.All, transform.position);
                }
                else
                {
                    // Singleplayer - just collect locally
                    CollectPowerUp();
                }
            }
        }
    }

    private void CollectPowerUp()
    {
        isActive = false;
        visualObject.SetActive(false);

        // Respawn after delay
        if (autoRespawn)
        {
            Invoke(nameof(Respawn), respawnTime);
        }
    }

    private void Respawn()
    {
        isActive = true;
        visualObject.SetActive(true);
        bobTimer = 0f;
        visualObject.transform.localPosition = initialPosition;
    }

    /// <summary>
    /// Public method to collect this power-up (called via RPC from car)
    /// </summary>
    public void CollectFromNetwork()
    {
        if (isActive)
        {
            CollectPowerUp();
            #if UNITY_EDITOR
            Debug.Log($"🎁 Power-up collected and synced across network at {transform.position}!");
            #endif
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, 2f);
    }
}

/// <summary>
/// Types of powerups available in the game
/// </summary>
public enum PowerUpType
{
    Nitro,
    Shield,
    Missile,
    Shockwave,
    Barge,
    Repair,
    ShuntRed,
    TripleMissile,
    Mine,
    ThunderShock
}
