using UnityEngine;
using GameBalance;
using System.Collections.Generic;

/// <summary>
/// Spawns the last selected car at the garage spawn point in the main menu
/// </summary>
public class GarageCarSpawner : MonoBehaviour
{
    [Header("Spawn Settings")]
    [Tooltip("The transform where the car will be spawned")]
    [SerializeField] private Transform spawnPoint;
    
    [Tooltip("If true, spawns car on Start. If false, call SpawnLastSelectedCar() manually")]
    [SerializeField] private bool spawnOnStart = true;
    
    [Tooltip("If true, disables car physics (Rigidbody and CarController)")]
    [SerializeField] private bool disablePhysics = true;
    
    [Tooltip("If true, notifies CinematicCarShowcase about the spawned car")]
    [SerializeField] private bool notifyCinematicCamera = true;
    
    [Tooltip("If no car was selected, use this prefab as default")]
    [SerializeField] private GameObject defaultCarPrefab;

    [Header("Display Options")]
    [Tooltip("Scale multiplier for the spawned car")]
    [SerializeField] private float carScale = 1f;
    
    [Tooltip("Rotation offset to apply to the spawned car")]
    [SerializeField] private Vector3 rotationOffset = Vector3.zero;

    private GameObject spawnedCar;
    private CarPreset lastSelectedCar;
    private const string SavedCarIndexKey = "SavedCarIndex";

    /// <summary>
    /// Gets the currently spawned car GameObject
    /// </summary>
    public GameObject GetSpawnedCar()
    {
        return spawnedCar;
    }

    private void Start()
    {
        if (spawnOnStart)
        {
            SpawnLastSelectedCar();
        }
    }

    /// <summary>
    /// Spawns the last selected car at the spawn point
    /// </summary>
    public void SpawnLastSelectedCar()
    {
        // Check for duplicate cars before spawning
        CheckAndDisableDefaultCar();
        
        // Clear previous car if any
        ClearSpawnedCar();

        // Get the last selected car
        lastSelectedCar = GetLastSelectedCar();

        if (lastSelectedCar == null)
        {
            Debug.LogWarning("GarageCarSpawner: No car selected, using default car prefab");
            SpawnDefaultCar();
            return;
        }

        // Spawn the car
        SpawnCar(lastSelectedCar);
    }

    /// <summary>
    /// Spawns the default car prefab if assigned
    /// </summary>
    private void SpawnDefaultCar()
    {
        if (defaultCarPrefab == null)
        {
            Debug.LogError("GarageCarSpawner: No car to spawn! Please assign a default car prefab or select a car first.");
            return;
        }

        if (spawnPoint == null)
        {
            Debug.LogError("GarageCarSpawner: Spawn point not assigned!");
            return;
        }

        // Calculate spawn rotation
        Quaternion spawnRotation = spawnPoint.rotation * Quaternion.Euler(rotationOffset);

        // Instantiate the default car
        spawnedCar = Instantiate(defaultCarPrefab, spawnPoint.position, spawnRotation);
        spawnedCar.name = "DefaultCar_GarageDisplay";

        // Apply scale
        if (carScale != 1f)
        {
            spawnedCar.transform.localScale = Vector3.one * carScale;
        }

        // Disable physics if requested
        if (disablePhysics)
        {
            DisableCarPhysics(spawnedCar);
        }

        // Hide the in-car power-up UI so it doesn't show behind the lobby preview car
        HidePowerUpUI(spawnedCar);

        // Notify cinematic camera if requested
        if (notifyCinematicCamera)
        {
            NotifyCinematicCamera(spawnedCar.transform);
        }

        Debug.Log("GarageCarSpawner: Spawned default car at garage spawn point");
    }

    /// <summary>
    /// Gets the last selected car from WorldLoading or the saved player preference
    /// </summary>
    private CarPreset GetLastSelectedCar()
    {
        if (WorldLoading.PlayerCar != null)
        {
            return WorldLoading.PlayerCar;
        }

        var availableCars = WorldLoading.AvailableCars;
        if (availableCars == null || availableCars.Count == 0)
        {
            return null;
        }

        int savedCarIndex = PlayerPrefs.GetInt(SavedCarIndexKey, -1);
        if (savedCarIndex < 0 || savedCarIndex >= availableCars.Count)
        {
            return null;
        }

        WorldLoading.PlayerCar = availableCars[savedCarIndex];
        return WorldLoading.PlayerCar;
    }

    /// <summary>
    /// Spawns the specified car at the spawn point
    /// </summary>
    private void SpawnCar(CarPreset carPreset)
    {
        if (spawnPoint == null)
        {
            Debug.LogError("GarageCarSpawner: Spawn point not assigned!");
            return;
        }

        // Get the prefab to spawn (prefer select menu prefab if available)
        GameObject prefabToSpawn = carPreset.CarPrefabForSelectMenu;
        if (prefabToSpawn == null && carPreset.CarPrefab != null)
        {
            prefabToSpawn = carPreset.CarPrefab.gameObject;
        }

        if (prefabToSpawn == null)
        {
            Debug.LogError($"GarageCarSpawner: No prefab found for car {carPreset.CarCaption}");
            return;
        }

        // Calculate spawn rotation
        Quaternion spawnRotation = spawnPoint.rotation * Quaternion.Euler(rotationOffset);

        // Instantiate the car
        spawnedCar = Instantiate(prefabToSpawn, spawnPoint.position, spawnRotation);
        spawnedCar.name = $"{carPreset.CarCaption}_GarageDisplay";

        // Apply scale
        if (carScale != 1f)
        {
            spawnedCar.transform.localScale = Vector3.one * carScale;
        }

        // Disable physics if requested
        if (disablePhysics)
        {
            DisableCarPhysics(spawnedCar);
        }

        // Hide the in-car power-up UI so it doesn't show behind the lobby preview car
        HidePowerUpUI(spawnedCar);

        // Apply the saved color for this car
        ApplyCarColor(spawnedCar, carPreset);
        
        // Safety check: Disable any other cars that might be in the garage area
        CleanupDuplicateGarageCars();

        // Notify cinematic camera if requested
        if (notifyCinematicCamera)
        {
            NotifyCinematicCamera(spawnedCar.transform);
        }

        Debug.Log($"GarageCarSpawner: Spawned {carPreset.CarCaption} at garage spawn point");
    }

    /// <summary>
    /// Disables physics components on the spawned car
    /// </summary>
    private void DisableCarPhysics(GameObject car)
    {
        // Disable CarController
        var carController = car.GetComponent<CarController>();
        if (carController != null)
        {
            carController.enabled = false;
        }

        // Make Rigidbody kinematic
        var rigidbody = car.GetComponent<Rigidbody>();
        if (rigidbody != null)
        {
            rigidbody.isKinematic = true;
        }

        // Disable any colliders (optional)
        var colliders = car.GetComponentsInChildren<Collider>();
        foreach (var collider in colliders)
        {
            collider.enabled = false;
        }
        
        // Disable all audio sources (engine sounds, etc.)
        var audioSources = car.GetComponentsInChildren<AudioSource>();
        foreach (var audioSource in audioSources)
        {
            audioSource.enabled = false;
        }
    }

    /// <summary>
    /// Hides the in-car power-up UI canvas on the lobby/garage preview car.
    /// Some car prefabs embed a PowerUpUIController canvas as a child (the
    /// "power-ups behind the car" UI). That is only meant for gameplay, so we
    /// deactivate its Canvas root here so nothing renders behind the displayed
    /// car in the lobby. Only this spawned preview instance is affected.
    /// </summary>
    private void HidePowerUpUI(GameObject car)
    {
        if (car == null) return;

        var powerUpUIs = car.GetComponentsInChildren<PowerUpUIController>(true);
        foreach (var powerUpUI in powerUpUIs)
        {
            if (powerUpUI == null) continue;

            // Prefer hiding the whole Canvas root so nothing renders behind the car
            var canvas = powerUpUI.GetComponentInParent<Canvas>();
            GameObject target = canvas != null ? canvas.gameObject : powerUpUI.gameObject;
            target.SetActive(false);
        }
    }

    /// <summary>
    /// Applies the saved color to the spawned car
    /// </summary>
    private void ApplyCarColor(GameObject car, CarPreset carPreset)
    {
        if (car == null || carPreset == null)
        {
            return;
        }

        // Get the ISetColor component
        var setColor = car.GetComponent<ISetColor>();
        if (setColor == null)
        {
            Debug.LogWarning($"GarageCarSpawner: Car {carPreset.CarCaption} does not have ISetColor component");
            return;
        }

        // Get the saved color index for this car
        int colorIndex = PlayerProfile.GetCarColorIndex(carPreset);
        
        // Validate color index
        if (colorIndex < 0 || colorIndex >= carPreset.AvailibleColors.Count)
        {
            Debug.LogWarning($"GarageCarSpawner: Invalid color index {colorIndex} for car {carPreset.CarCaption}, using 0");
            colorIndex = 0;
        }

        // Apply the color
        var colorPreset = carPreset.AvailibleColors[colorIndex];
        setColor.SetColor(colorPreset);
        
        Debug.Log($"GarageCarSpawner: Applied color index {colorIndex} to {carPreset.CarCaption}");
    }

    /// <summary>
    /// Notifies the cinematic camera about the spawned car
    /// </summary>
    private void NotifyCinematicCamera(Transform carTransform)
    {
        var cinematicCamera = FindObjectOfType<CinematicCarShowcase>();
        if (cinematicCamera != null)
        {
            cinematicCamera.SetTarget(carTransform);
        }
    }

    /// <summary>
    /// Clears the currently spawned car
    /// </summary>
    public void ClearSpawnedCar()
    {
        if (spawnedCar != null)
        {
            Destroy(spawnedCar);
            spawnedCar = null;
        }
    }

    /// <summary>
    /// Respawns the car (useful after car selection changes)
    /// </summary>
    public void RefreshSpawnedCar()
    {
        SpawnLastSelectedCar();
    }

    /// <summary>
    /// Spawns a specific car (overrides last selected)
    /// </summary>
    public void SpawnSpecificCar(CarPreset carPreset)
    {
        ClearSpawnedCar();
        if (carPreset != null)
        {
            SpawnCar(carPreset);
        }
    }

    /// <summary>
    /// Gets the CarPreset of the currently spawned car
    /// </summary>
    public CarPreset GetSpawnedCarPreset()
    {
        return lastSelectedCar;
    }

    private void OnDestroy()
    {
        ClearSpawnedCar();
    }
    
    /// <summary>
    /// Cleans up duplicate garage cars - disables all cars except the current spawnedCar
    /// </summary>
    private void CleanupDuplicateGarageCars()
    {
        if (spawnedCar == null) return;
        
        // Find all CarController components in the scene (indicates a car)
        var allCarControllers = FindObjectsOfType<CarController>();
        
        int duplicatesFound = 0;
        foreach (var carController in allCarControllers)
        {
            GameObject car = carController.gameObject;
            
            // Skip the current spawned car
            if (car == spawnedCar) continue;
            
            // Check if this car is near the garage spawn point (within 10 units)
            if (Vector3.Distance(car.transform.position, spawnPoint.position) < 10f)
            {
                // This is likely a duplicate garage car - disable it
                car.SetActive(false);
                duplicatesFound++;
                Debug.LogWarning($"[GarageCarSpawner] Disabled duplicate garage car: {car.name} at position {car.transform.position}");
            }
        }
        
        if (duplicatesFound > 0)
        {
            Debug.Log($"[GarageCarSpawner] Cleaned up {duplicatesFound} duplicate garage car(s)");
        }
    }
    
    /// <summary>
    /// Checks if there are two cars in the garage area and disables the default car
    /// </summary>
    private void CheckAndDisableDefaultCar()
    {
        if (spawnPoint == null) return;
        
        // Find all CarController components in the scene
        var allCarControllers = FindObjectsOfType<CarController>();
        
        // Find cars near the garage spawn point
        var carsInGarage = new List<GameObject>();
        foreach (var carController in allCarControllers)
        {
            GameObject car = carController.gameObject;
            if (Vector3.Distance(car.transform.position, spawnPoint.position) < 10f)
            {
                carsInGarage.Add(car);
            }
        }
        
        // If there are 2 or more cars, find and disable the default car
        if (carsInGarage.Count >= 2)
        {
            foreach (var car in carsInGarage)
            {
                // Check if this is a default car by name
                if (car.name.Contains("DefaultCar") || car.name.Contains("Default"))
                {
                    car.SetActive(false);
                    Debug.Log($"[GarageCarSpawner] Disabled default car: {car.name} (found {carsInGarage.Count} cars in garage)");
                }
            }
        }
    }

    // Draw gizmo for spawn point in editor
    private void OnDrawGizmos()
    {
        if (spawnPoint != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(spawnPoint.position, 0.5f);
            Gizmos.DrawLine(spawnPoint.position, spawnPoint.position + spawnPoint.forward * 2f);
            Gizmos.color = Color.green;
            Gizmos.DrawLine(spawnPoint.position, spawnPoint.position + spawnPoint.up * 1f);
        }
    }
}
