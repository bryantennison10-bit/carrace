using UnityEngine;
using System.Collections;
using Photon.Pun;

/// <summary>
/// Nitro boost powerup - temporarily increases car speed
/// </summary>
[RequireComponent(typeof(CarController))]
public class NitroBoost : MonoBehaviourPunCallbacks
{
    [Header("Boost Settings")]
    [SerializeField] private float boostDuration = 3f;
    [SerializeField] private float boostSpeed = 50f; // Additional speed in m/s
    [SerializeField] private float speedIncreaseRate = 50f; // ✅ FASTER boost ramp (was 20)

    [Header("Visual Effects")]
    [Tooltip("This GameObject will be enabled while boosting and disabled when finished")]
    [SerializeField] private GameObject boostActiveObject; // <--- NEW FIELD ADDED HERE
    [SerializeField] private ParticleSystem[] boostParticles;
    [SerializeField] private Light[] boostLights;
    [SerializeField] private Color boostLightColor = Color.green;
    [SerializeField] private float lightIntensity = 2f;

    [Header("Piloto Fire Effects (Built-in Pipeline)")]
    [Tooltip("Drag: ARPG_Realistic Essentials Fire/Prefabs/Ranged/Red/Projectile_Muzzle_Flash")]
    [SerializeField] private GameObject exhaustFirePrefab;
    [Tooltip("Drag: ARPG_Realistic Essentials Fire/Prefabs/Character_VFX/red/Character_Body_FX_Strong")]
    [SerializeField] private GameObject bodyGlowPrefab;
    [Tooltip("Attach exhaust fire to these transforms (usually rear of car)")]
    [SerializeField] private Transform[] exhaustPoints;
    [SerializeField] private bool useFireEffects = true;

    [Header("Camera Effects")]
    [SerializeField] private float fovIncrease = 25f; // Large FOV change for dramatic speed feeling
    [SerializeField] private float fovTransitionSpeed = 8f; // Moderate speed for visible transition

    [Header("Audio")]
    [SerializeField] private AudioClip boostStartSound;
    [SerializeField] private AudioSource audioSource;

    private CarController carController;
    private bool isBoostActive = false;
    private float boostTimeRemaining = 0f;
    private Camera mainCamera;
    private float originalFOV;
    private bool isLocalPlayer = false;

    // Spawned fire effect instances
    private GameObject[] spawnedExhaustFires;
    private GameObject spawnedBodyGlow;

    private System.Action onBoostComplete;

    private void Awake()
    {
        carController = GetComponent<CarController>();
        
        // Get or create AudioSource
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0.8f;
            }
        }
        
        // Find camera later in Start when we know if this is local player
        
        // Ensure the boost object starts disabled
        if (boostActiveObject != null)
        {
            boostActiveObject.SetActive(false);
        }

        // Setup lights
        if (boostLights != null)
        {
            foreach (var light in boostLights)
            {
                if (light != null)
                {
                    light.color = boostLightColor;
                    light.intensity = 0f;
                    light.enabled = false;
                }
            }
        }
    }

    private void Start()
    {
        // Only setup camera for local player
        if (PhotonNetwork.IsConnected && photonView != null && !photonView.IsMine)
        {
            isLocalPlayer = false;
            return; // Not local player, skip camera setup
        }

        // Mark as local player ONLY if this car has UserControl (human player) OR is photonView.IsMine
        // NOTE: Do NOT use !PhotonNetwork.IsConnected — that would make ALL AI cars pass in offline mode
        isLocalPlayer = GetComponent<UserControl>() != null ||
                        (PhotonNetwork.IsConnected && photonView != null && photonView.IsMine);

        // Find main camera
        mainCamera = Camera.main;
        if (mainCamera != null)
        {
            originalFOV = mainCamera.fieldOfView;
            #if UNITY_EDITOR
            Debug.Log($"NitroBoost: Camera found! Original FOV = {originalFOV}");
            #endif
        }
        else
        {
            #if UNITY_EDITOR
            Debug.LogWarning("NitroBoost: Camera.main not found!");
            #endif
        }
    }

    /// <summary>
    /// Activate the nitro boost
    /// </summary>
    public void ActivateBoost(System.Action callback = null)
    {
        if (isBoostActive)
        {
            // Renew duration and refresh particle effects
            boostTimeRemaining = boostDuration;
            StartBoostEffects();
            onBoostComplete = callback;
            #if UNITY_EDITOR
            Debug.Log("Nitro Boost renewed!");
            #endif
            return;
        }

        onBoostComplete = callback;
        StartCoroutine(BoostCoroutine());

        // Sync visual effects across network for other players
        if (PhotonNetwork.IsConnected && photonView != null)
        {
            photonView.RPC("RPC_StartBoostEffects", RpcTarget.Others);
        }
    }

    private IEnumerator BoostCoroutine()
    {
        isBoostActive = true;

        #if UNITY_EDITOR
        Debug.Log("Nitro Boost Activated!");
        #endif

        // Start visual effects
        StartBoostEffects();

        // Apply speed boost during duration
        boostTimeRemaining = boostDuration;
        while (boostTimeRemaining > 0f)
        {
            // Get current velocity
            Vector3 currentVelocity = carController.RB.velocity;
            
            // Calculate target velocity (add boost speed in forward direction)
            Vector3 forwardDirection = carController.transform.forward;
            Vector3 targetVelocity = currentVelocity + (forwardDirection * boostSpeed);
            
            // Smoothly increase velocity toward target
            carController.RB.velocity = Vector3.Lerp(currentVelocity, targetVelocity, Time.fixedDeltaTime * speedIncreaseRate);
            
            boostTimeRemaining -= Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }

        // End visual effects
        EndBoostEffects();

        isBoostActive = false;
        #if UNITY_EDITOR
        Debug.Log("Nitro Boost Ended!");
        #endif

        // Sync effect end across network for other players
        if (PhotonNetwork.IsConnected && photonView != null)
        {
            photonView.RPC("RPC_EndBoostEffects", RpcTarget.Others);
        }

        // Notify completion
        onBoostComplete?.Invoke();
    }

    /// <summary>
    /// Start visual effects for boost
    /// </summary>
    private void StartBoostEffects()
    {
        // Play boost start sound
        if (boostStartSound != null && audioSource != null)
        {
            GameOptions.PlaySfxOneShot(audioSource, boostStartSound);
        }

        // <--- NEW: Enable the Boost Object
        if (boostActiveObject != null)
        {
            boostActiveObject.SetActive(true);
        }

        // Activate particles
        if (boostParticles != null)
        {
            foreach (var particle in boostParticles)
            {
                if (particle != null)
                {
                    particle.Play();
                }
            }
        }

        // Activate lights INSTANTLY for faster effect
        if (boostLights != null)
        {
            foreach (var light in boostLights)
            {
                if (light != null)
                {
                    light.enabled = true;
                    light.intensity = lightIntensity * 1.5f; // ✅ BRIGHTER instant glow
                }
            }
        }

        // Spawn Piloto fire effects
        if (useFireEffects)
        {
            SpawnFireEffects();
        }

        // Camera/post-process effects only for local player — AI cars must not trigger these
        if (isLocalPlayer)
        {
            // FOV increase
            if (SpeedBasedFOV.instance != null)
            {
                SpeedBasedFOV.instance.ActivateBoost(boostDuration);
            }

            if (CameraController.Instance != null)
            {
                CameraController.Instance.SetNitroFramingActive(true);
            }

            // Vignette pulse
            if (SpeedVignetteEffect.instance != null)
            {
                SpeedVignetteEffect.instance.ActivateBoostVignette();
            }

            // Chromatic aberration burst
            if (BoostChromaticEffect.instance != null)
            {
                BoostChromaticEffect.instance.ActivateBoostEffect();
            }
        }
    }

    /// <summary>
    /// End visual effects for boost
    /// </summary>
    private void EndBoostEffects()
    {
        // <--- NEW: Disable the Boost Object
        if (boostActiveObject != null)
        {
            boostActiveObject.SetActive(false);
        }

        // Stop particles
        if (boostParticles != null)
        {
            foreach (var particle in boostParticles)
            {
                if (particle != null)
                {
                    particle.Stop();
                }
            }
        }

        // Deactivate lights
        if (boostLights != null)
        {
            foreach (var light in boostLights)
            {
                if (light != null)
                {
                    light.intensity = 0f;
                    light.enabled = false;
                }
            }
        }

        // Destroy Piloto fire effects
        if (useFireEffects)
        {
            DestroyFireEffects();
        }

        if (isLocalPlayer && CameraController.Instance != null)
        {
            CameraController.Instance.SetNitroFramingActive(false);
        }
    }

    // ChangeFOV removed - FOV is handled by SpeedBasedFOV.cs

    public bool IsBoostActive()
    {
        return isBoostActive;
    }

    public float GetBoostDuration()
    {
        return boostDuration;
    }

    public float GetBoostSpeed()
    {
        return boostSpeed;
    }

    /// <summary>
    /// RPC to start boost effects on other players' screens
    /// </summary>
    [PunRPC]
    void RPC_StartBoostEffects()
    {
        StartBoostEffectsVisual();
        Invoke(nameof(RPC_EndBoostEffects), boostDuration);
    }

    /// <summary>
    /// RPC to end boost effects on other players' screens
    /// </summary>
    [PunRPC]
    void RPC_EndBoostEffects()
    {
        EndBoostEffectsVisual();
    }

    /// <summary>
    /// Spawn Piloto fire effects
    /// </summary>
    private void SpawnFireEffects()
    {
        // Spawn exhaust flames at each exhaust point
        if (exhaustFirePrefab != null && exhaustPoints != null && exhaustPoints.Length > 0)
        {
            spawnedExhaustFires = new GameObject[exhaustPoints.Length];
            for (int i = 0; i < exhaustPoints.Length; i++)
            {
                if (exhaustPoints[i] != null)
                {
                    spawnedExhaustFires[i] = Instantiate(exhaustFirePrefab, exhaustPoints[i].position, exhaustPoints[i].rotation, exhaustPoints[i]);
                }
            }
        }

        // Spawn body glow effect at car center
        if (bodyGlowPrefab != null)
        {
            spawnedBodyGlow = Instantiate(bodyGlowPrefab, transform.position, Quaternion.identity, transform);
        }
    }

    /// <summary>
    /// Destroy spawned fire effects
    /// </summary>
    private void DestroyFireEffects()
    {
        // Destroy exhaust fires
        if (spawnedExhaustFires != null)
        {
            foreach (var fire in spawnedExhaustFires)
            {
                if (fire != null)
                {
                    Destroy(fire, 1f); // Delay to let particles fade out
                }
            }
            spawnedExhaustFires = null;
        }

        // Destroy body glow
        if (spawnedBodyGlow != null)
        {
            Destroy(spawnedBodyGlow, 1f); // Delay to let particles fade out
            spawnedBodyGlow = null;
        }
    }

    /// <summary>
    /// Start visual effects only (no gameplay changes) - Called by RPC
    /// </summary>
    void StartBoostEffectsVisual()
    {
        // Play boost start sound
        if (boostStartSound != null && audioSource != null)
        {
            GameOptions.PlaySfxOneShot(audioSource, boostStartSound);
        }

        // <--- NEW: Enable the Boost Object for Network Players
        if (boostActiveObject != null)
        {
            boostActiveObject.SetActive(true);
        }

        // Activate particles
        if (boostParticles != null)
        {
            foreach (var particle in boostParticles)
            {
                if (particle != null)
                {
                    particle.Play();
                }
            }
        }

        // Activate lights
        if (boostLights != null)
        {
            foreach (var light in boostLights)
            {
                if (light != null)
                {
                    light.enabled = true;
                    light.intensity = lightIntensity;
                }
            }
        }

        // Spawn fire effects for network players
        if (useFireEffects)
        {
            SpawnFireEffects();
        }
    }

    /// <summary>
    /// End visual effects only (no gameplay changes) - Called by RPC
    /// </summary>
    void EndBoostEffectsVisual()
    {
        // <--- NEW: Disable the Boost Object for Network Players
        if (boostActiveObject != null)
        {
            boostActiveObject.SetActive(false);
        }

        // Stop particles
        if (boostParticles != null)
        {
            foreach (var particle in boostParticles)
            {
                if (particle != null)
                {
                    particle.Stop();
                }
            }
        }

        // Deactivate lights
        if (boostLights != null)
        {
            foreach (var light in boostLights)
            {
                if (light != null)
                {
                    light.intensity = 0f;
                    light.enabled = false;
                }
            }
        }

        // Destroy fire effects for network players
        if (useFireEffects)
        {
            DestroyFireEffects();
        }
    }
}
