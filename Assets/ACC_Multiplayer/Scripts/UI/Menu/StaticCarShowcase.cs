using UnityEngine;

/// <summary>
/// Static camera showcase for car selection menu
/// Shows all cars from a fixed angle and position without any movement
/// </summary>
public class StaticCarShowcase : MonoBehaviour
{
    [Header("Target Settings")]
    [SerializeField] private Transform carTarget;
    [Tooltip("Automatically find the car if not set")]
    [SerializeField] private bool autoFindCar = true;
    
    [Header("Camera Settings")]
    [Tooltip("Distance from car")]
    [SerializeField] private float distance = 4f;
    [Tooltip("Height offset from car")]
    [SerializeField] private float height = 1f;
    [Tooltip("Horizontal angle around car (0 = front, 90 = right side, 180 = back, -90 = left side)")]
    [SerializeField] private float horizontalAngle = 45f;
    [Tooltip("Camera field of view")]
    [SerializeField] private float fieldOfView = 60f;
    [Tooltip("Look at offset height (to look slightly higher on the car)")]
    [SerializeField] private float lookAtHeightOffset = 0.5f;
    
    [Header("Position Offset")]
    [Tooltip("Additional position offset X (left/right)")]
    [SerializeField] private float offsetX = 0f;
    [Tooltip("Additional position offset Y (up/down)")]
    [SerializeField] private float offsetY = 0f;
    [Tooltip("Additional position offset Z (forward/back)")]
    [SerializeField] private float offsetZ = 0f;
    
    private Camera cam;
    private bool isInitialized = false;
    
    private void Start()
    {
        cam = GetComponent<Camera>();
        if (cam != null)
        {
            cam.fieldOfView = fieldOfView;
        }
        
        isInitialized = true;
        
        // Start disabled - only enable in select car menu
        Debug.Log("[StaticCarShowcase] Start - disabling component");
        enabled = false;
    }
    
    private void OnEnable()
    {
        Debug.Log("[StaticCarShowcase] OnEnable called");
        
        // Auto-find car if not set when enabled
        if (autoFindCar && carTarget == null)
        {
            FindCarTarget();
        }
        
        UpdateCameraPosition();
    }
    
    private void OnDisable()
    {
        Debug.Log("[StaticCarShowcase] OnDisable called");
        
        // When static mode turns off, automatically enable cinematic mode as default
        var cinematicShowcase = FindObjectOfType<CinematicCarShowcase>();
        if (cinematicShowcase != null && !cinematicShowcase.enabled)
        {
            Debug.Log("[StaticCarShowcase] Auto-enabling CinematicCarShowcase as default");
            cinematicShowcase.enabled = true;
            
            // Also update via manager if available
            var showcaseManager = FindObjectOfType<CarShowcaseManager>();
            if (showcaseManager != null)
            {
                showcaseManager.SetMode(CarShowcaseManager.ShowcaseMode.Cinematic);
            }
        }
    }
    
    private void LateUpdate()
    {
        // Safety check - should not run when disabled
        if (!enabled) return;
        
        // Keep camera locked at fixed position
        if (carTarget != null)
        {
            UpdateCameraPosition();
        }
        else if (autoFindCar)
        {
            FindCarTarget();
        }
    }
    
    private void UpdateCameraPosition()
    {
        if (carTarget == null) return;
        
        // Calculate fixed position based on angle
        Vector3 carPos = carTarget.position;
        
        // Calculate position using horizontal angle
        Quaternion rotation = Quaternion.Euler(0f, horizontalAngle, 0f);
        Vector3 direction = rotation * Vector3.back; // back = forward in camera space
        
        Vector3 targetPosition = carPos + direction * distance;
        targetPosition.y = carPos.y + height;
        
        // Apply position offset
        targetPosition += new Vector3(offsetX, offsetY, offsetZ);
        
        // Set camera position (no smoothing - instant)
        transform.position = targetPosition;
        
        // Look at car with height offset
        Vector3 lookAtPosition = carPos + Vector3.up * lookAtHeightOffset;
        transform.LookAt(lookAtPosition);
    }
    
    private void FindCarTarget()
    {
        // Try to find the car in the scene
        var car = GameObject.FindGameObjectWithTag("Player");
        if (car != null)
        {
            SetCarTarget(car.transform);
            return;
        }
        
        // Try finding by name patterns
        car = GameObject.Find("Car") ?? GameObject.Find("Vehicle");
        if (car != null)
        {
            SetCarTarget(car.transform);
            return;
        }
        
        // Find any car controller in scene
        var racingCar = FindObjectOfType<CarController>();
        if (racingCar != null)
        {
            SetCarTarget(racingCar.transform);
            return;
        }
        
        var multiplayerCar = FindObjectOfType<MultiplayerCarController>();
        if (multiplayerCar != null)
        {
            SetCarTarget(multiplayerCar.transform);
            return;
        }
    }
    
    /// <summary>
    /// Set the car target to showcase
    /// </summary>
    public void SetCarTarget(Transform target)
    {
        carTarget = target;
        if (isInitialized)
        {
            UpdateCameraPosition();
        }
    }
    
    /// <summary>
    /// Set camera angle dynamically
    /// </summary>
    public void SetAngle(float angle)
    {
        horizontalAngle = angle;
        UpdateCameraPosition();
    }
    
    /// <summary>
    /// Set camera distance dynamically
    /// </summary>
    public void SetDistance(float dist)
    {
        distance = dist;
        UpdateCameraPosition();
    }
    
    /// <summary>
    /// Set camera height dynamically
    /// </summary>
    public void SetHeight(float h)
    {
        height = h;
        UpdateCameraPosition();
    }
    
    /// <summary>
    /// Force immediate camera update
    /// </summary>
    public void ForceUpdateCameraPosition()
    {
        UpdateCameraPosition();
    }
}
