using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Free look camera controller for car showcase
/// Allows user to freely rotate camera around the car by dragging/scrolling
/// </summary>
public class FreeLookCarShowcase : MonoBehaviour
{
    [Header("Target Settings")]
    [SerializeField] private Transform carTarget;
    [Tooltip("Automatically find the car if not set")]
    [SerializeField] private bool autoFindCar = true;
    
    [Header("Camera Settings")]
    [SerializeField] private float distance = 4f;
    [SerializeField] private float height = 1f;
    [SerializeField] private float fieldOfView = 60f;
    
    [Header("Rotation Settings")]
    [Tooltip("Initial horizontal angle when free look starts (0=front, 90=right, 180=back, 270=left)")]
    [SerializeField] private float initialHorizontalAngle = 180f;
    [Tooltip("Horizontal rotation speed (mouse/touch drag)")]
    [SerializeField] private float rotationSpeed = 5f;
    [Tooltip("Lock camera to fixed height (no vertical rotation)")]
    [SerializeField] private bool lockVerticalRotation = true;
    
    [Header("Zoom Settings")]
    [Tooltip("Enable zoom with mouse wheel or pinch")]
    [SerializeField] private bool enableZoom = true;
    [SerializeField] private float zoomSpeed = 2f;
    [SerializeField] private float minDistance = 2f;
    [SerializeField] private float maxDistance = 8f;
    
    [Header("Smoothing")]
    [SerializeField] private float positionSmoothTime = 0.1f;
    [SerializeField] private float rotationSmoothTime = 0.1f;
    
    [Header("Touch Settings")]
    [Tooltip("Minimum drag distance to start rotation")]
    [SerializeField] private float minDragThreshold = 5f;
    
    // Private state
    private Camera cam;
    private float currentHorizontalAngle = 0f;
    private float currentDistance;
    private Vector3 currentVelocity = Vector3.zero;
    private float targetHorizontalAngle = 0f;
    private float targetDistance;
    
    private Vector2 lastMousePosition;
    private bool isDragging = false;
    private Vector2 dragStartPosition;
    
    // Touch handling for mobile
    private int activeTouchId = -1;
    private Vector2 lastTouchPosition;
    
    private void Start()
    {
        cam = GetComponent<Camera>();
        if (cam != null)
        {
            cam.fieldOfView = fieldOfView;
        }
        
        currentDistance = distance;
        targetDistance = distance;
        
        // Auto-find car if not set
        if (autoFindCar && carTarget == null)
        {
            FindCarTarget();
        }
        
        // Initialize angles to the configured initial angle
        currentHorizontalAngle = initialHorizontalAngle;
        targetHorizontalAngle = initialHorizontalAngle;
    }
    
    private void FindCarTarget()
    {
        // Try to find the car in the scene
        var car = GameObject.FindGameObjectWithTag("Player");
        if (car != null)
        {
            carTarget = car.transform;
        }
        else
        {
            // Try finding by name patterns
            car = GameObject.Find("Car") ?? GameObject.Find("Vehicle");
            if (car != null)
            {
                carTarget = car.transform;
            }
            else
            {
                // Find any car in the racing game
                var racingCar = FindObjectOfType<CarController>();
                if (racingCar != null)
                {
                    carTarget = racingCar.transform;
                }
            }
        }
        
        if (carTarget == null)
        {
            Debug.LogWarning("FreeLookCarShowcase: No car target found. Please assign manually.");
        }
    }
    
    private void LateUpdate()
    {
        // ESC (desktop) exits free look, mirroring the on-screen back button.
        // This component is only enabled while in free look mode, so the key
        // press can't leak into cinematic mode.
        if (Input.GetKeyDown(KeyCode.Escape) && CarShowcaseManager.Instance != null)
        {
            CarShowcaseManager.Instance.ExitFreeLookMode();
            return;
        }

        if (carTarget == null) return;

        HandleInput();
        UpdateCamera();
    }
    
    private void HandleInput()
    {
        // Handle desktop mouse input
        if (Application.platform == RuntimePlatform.WindowsEditor || 
            Application.platform == RuntimePlatform.WindowsPlayer ||
            Application.platform == RuntimePlatform.OSXEditor ||
            Application.platform == RuntimePlatform.OSXPlayer ||
            Application.platform == RuntimePlatform.LinuxPlayer)
        {
            HandleMouseInput();
        }
        // Handle mobile touch input
        else
        {
            HandleTouchInput();
        }
        
        // Handle zoom (mouse wheel or pinch)
        if (enableZoom)
        {
            HandleZoomInput();
        }
    }
    
    private void HandleMouseInput()
    {
        // Check if mouse is over UI
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            isDragging = false;
            return;
        }
        
        // Start drag
        if (Input.GetMouseButtonDown(0))
        {
            lastMousePosition = Input.mousePosition;
            dragStartPosition = Input.mousePosition;
            isDragging = false;
        }
        
        // During drag
        if (Input.GetMouseButton(0))
        {
            Vector2 currentMousePosition = Input.mousePosition;
            Vector2 dragDistance = currentMousePosition - dragStartPosition;
            
            // Check if drag threshold met
            if (!isDragging && dragDistance.magnitude > minDragThreshold)
            {
                isDragging = true;
                lastMousePosition = currentMousePosition;
            }
            
            if (isDragging)
            {
                Vector2 delta = currentMousePosition - lastMousePosition;
                
                // Rotate horizontally only
                targetHorizontalAngle += delta.x * rotationSpeed * Time.deltaTime * 10f;
                
                lastMousePosition = currentMousePosition;
            }
        }
        
        // End drag
        if (Input.GetMouseButtonUp(0))
        {
            isDragging = false;
        }
    }
    
    private void HandleTouchInput()
    {
        // No touches
        if (Input.touchCount == 0)
        {
            activeTouchId = -1;
            isDragging = false;
            return;
        }
        
        // Find or track active touch
        Touch? activeTouch = null;
        
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            
            if (activeTouchId == -1 && touch.phase == TouchPhase.Began)
            {
                // Check if touch is not over UI
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId))
                {
                    continue;
                }
                
                activeTouchId = touch.fingerId;
                lastTouchPosition = touch.position;
                dragStartPosition = touch.position;
                isDragging = false;
                activeTouch = touch;
                break;
            }
            else if (touch.fingerId == activeTouchId)
            {
                activeTouch = touch;
                break;
            }
        }
        
        if (!activeTouch.HasValue) return;
        
        Touch t = activeTouch.Value;
        
        // Handle touch phases
        if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
        {
            Vector2 dragDistance = t.position - dragStartPosition;
            
            // Check if drag threshold met
            if (!isDragging && dragDistance.magnitude > minDragThreshold)
            {
                isDragging = true;
                lastTouchPosition = t.position;
            }
            
            if (isDragging && t.phase == TouchPhase.Moved)
            {
                Vector2 delta = t.position - lastTouchPosition;
                
                // Rotate horizontally only
                targetHorizontalAngle += delta.x * rotationSpeed * Time.deltaTime * 10f;
                
                lastTouchPosition = t.position;
            }
        }
        else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
        {
            activeTouchId = -1;
            isDragging = false;
        }
    }
    
    private void HandleZoomInput()
    {
        // Mouse wheel zoom (increased sensitivity)
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (scroll != 0f)
        {
            targetDistance -= scroll * zoomSpeed * 10f; // Increased sensitivity
            targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
            Debug.Log($"Zoom: scroll={scroll}, targetDistance={targetDistance}");
        }
        
        // Touch pinch zoom
        if (Input.touchCount == 2)
        {
            Touch touch0 = Input.GetTouch(0);
            Touch touch1 = Input.GetTouch(1);
            
            // Find previous positions
            Vector2 touch0PrevPos = touch0.position - touch0.deltaPosition;
            Vector2 touch1PrevPos = touch1.position - touch1.deltaPosition;
            
            // Calculate distances
            float prevMagnitude = (touch0PrevPos - touch1PrevPos).magnitude;
            float currentMagnitude = (touch0.position - touch1.position).magnitude;
            
            float difference = prevMagnitude - currentMagnitude;
            
            targetDistance += difference * zoomSpeed * 0.01f;
            targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
        }
    }
    
    private void UpdateCamera()
    {
        // Smooth angle transitions (horizontal only)
        currentHorizontalAngle = Mathf.LerpAngle(currentHorizontalAngle, targetHorizontalAngle, 
            rotationSmoothTime > 0 ? Time.deltaTime / rotationSmoothTime : 1f);
        
        // Smooth distance transition
        currentDistance = Mathf.Lerp(currentDistance, targetDistance, 
            positionSmoothTime > 0 ? Time.deltaTime / positionSmoothTime : 1f);
        
        // Calculate target position (fixed height, horizontal rotation only)
        Vector3 lookAtPosition = carTarget.position + Vector3.up * height;
        
        // Calculate camera position based on horizontal angle only
        Quaternion rotation = Quaternion.Euler(0f, currentHorizontalAngle, 0f);
        Vector3 direction = rotation * Vector3.back;
        
        // Position camera at fixed height and distance
        Vector3 targetPosition = carTarget.position + direction * currentDistance;
        targetPosition.y = carTarget.position.y + height; // Lock to fixed height
        
        // Direct position assignment (no smoothing) to prevent auto zoom during rotation
        transform.position = targetPosition;
        
        // Look at the car
        transform.LookAt(lookAtPosition);
    }
    
    /// <summary>
    /// Set the car target programmatically
    /// </summary>
    public void SetCarTarget(Transform target)
    {
        carTarget = target;
    }
    
    /// <summary>
    /// Reset camera to default position
    /// </summary>
    public void ResetCamera()
    {
        targetHorizontalAngle = 0f;
        targetDistance = distance;
    }
    
    /// <summary>
    /// Enable/disable the free look camera
    /// </summary>
    public void SetActive(bool active)
    {
        enabled = active;
        
        if (active)
        {
            // Always try to find car target when enabled
            if (carTarget == null || !carTarget.gameObject.activeInHierarchy)
            {
                FindCarTarget();
            }
            
            // Reset camera to default distance and angles
            if (carTarget != null)
            {
                currentDistance = distance;
                targetDistance = distance;
                
                // Use the configured initial angle from Inspector
                currentHorizontalAngle = initialHorizontalAngle;
                targetHorizontalAngle = initialHorizontalAngle;
                
                // INSTANT TELEPORT to target position (no smooth transition)
                Vector3 lookAtPosition = carTarget.position + Vector3.up * height;
                Quaternion rotation = Quaternion.Euler(0f, currentHorizontalAngle, 0f);
                Vector3 direction = rotation * Vector3.back;
                Vector3 targetPosition = carTarget.position + direction * currentDistance;
                targetPosition.y = carTarget.position.y + height;
                
                // Direct teleport - no smoothing
                transform.position = targetPosition;
                transform.LookAt(lookAtPosition);
                
                // Reset velocity for smooth damp
                currentVelocity = Vector3.zero;
            }
        }
    }
}
