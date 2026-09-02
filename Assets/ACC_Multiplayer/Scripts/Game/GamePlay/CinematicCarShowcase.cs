using UnityEngine;

/// <summary>
/// Cinematic camera controller for car showcase scenes
/// Creates smooth, professional orbiting movements around the car
/// </summary>
public class CinematicCarShowcase : MonoBehaviour
{
    [Header("Target Settings")]
    [SerializeField] private Transform carTarget;
    
    [Header("Multi-Shot Showcase Settings")]
    [Tooltip("Duration of each shot in seconds (8-12 = slow, cinematic)")]
    [SerializeField] private float shotDuration = 18f; // Ultra-slow for maximum cinematic feel
    [Tooltip("Transition time between shots (0.1-0.3 = instant cut, 1+ = smooth blend)")]
    [SerializeField] private float transitionDuration = 0.2f; // Near-instant cut like cinema
    [Tooltip("Enable auto-sequence (shots loop automatically)")]
    [SerializeField] private bool autoSequence = true;
    
    [Header("Shot 1: Front-Left Wheel Diagonal Zoom-In")]
    [SerializeField] private bool shot1Enabled = true; // Enable/disable this shot
    [SerializeField] private float shot1StartDistance = 4.5f; // Start far from wheel
    [SerializeField] private float shot1EndDistance = 1.5f; // End close to wheel
    [SerializeField] private float shot1Height = 0.3f; // Very low angle
    [SerializeField] private Vector3 shot1StartOffset = new Vector3(-2.5f, 0f, 2.5f); // Diagonal far position (front-left)
    [SerializeField] private Vector3 shot1EndOffset = new Vector3(-1.0f, 0f, 1.0f); // Close to front-left wheel
    [Tooltip("Camera rotation offset (X=Pitch up/down, Y=Yaw left/right, Z=Roll)")]
    [SerializeField] private Vector3 shot1CameraRotation = new Vector3(0f, 0f, 0f); // Additional rotation offset
    
    [Header("Shot 2: Side Pan (Front-Right to Mid-Car)")]
    [SerializeField] private bool shot2Enabled = true; // Enable/disable this shot
    [SerializeField] private float shot2Height = 0.35f;
    [SerializeField] private float shot2Distance = 2.5f; // Side distance
    [SerializeField] private Vector3 shot2StartOffset = new Vector3(2.0f, 0f, 1.2f); // Front-right
    [SerializeField] private Vector3 shot2EndOffset = new Vector3(2.0f, 0f, -0.5f); // Mid-car
    [Tooltip("Camera rotation offset (X=Pitch up/down, Y=Yaw left/right, Z=Roll)")]
    [SerializeField] private Vector3 shot2CameraRotation = new Vector3(0f, 0f, 0f); // Additional rotation offset
    
    [Header("Shot 3: Back-Left Wheel Zoom Out")]
    [SerializeField] private bool shot3Enabled = true; // Enable/disable this shot
    [SerializeField] private float shot3StartDistance = 1.5f; // Start close
    [SerializeField] private float shot3EndDistance = 3.5f; // End far
    [SerializeField] private float shot3StartHeight = 0.3f;
    [SerializeField] private float shot3EndHeight = 0.5f;
    [SerializeField] private Vector3 shot3Offset = new Vector3(-1.5f, 0f, -1.5f); // Back-left
    [Tooltip("Camera rotation at start (X=Pitch, Y=Yaw, Z=Roll)")]
    [SerializeField] private Vector3 shot3StartRotation = new Vector3(0f, 0f, 0f); // Start rotation offset
    [Tooltip("Camera rotation at end (X=Pitch, Y=Yaw, Z=Roll)")]
    [SerializeField] private Vector3 shot3EndRotation = new Vector3(0f, 0f, 0f); // End rotation offset
    
    [Header("Shot 4: Front Center to Right Side Pan")]
    [SerializeField] private bool shot4Enabled = true; // Enable/disable this shot
    [SerializeField] private float shot4Distance = 3.0f;
    [SerializeField] private float shot4Height = 0.35f;
    [SerializeField] private Vector3 shot4StartOffset = new Vector3(0f, 0f, 2.5f); // Front center position
    [SerializeField] private Vector3 shot4EndOffset = new Vector3(2.5f, 0f, 1.8f); // Move to right side
    [Tooltip("Camera rotation offset (X=Pitch up/down, Y=Yaw left/right, Z=Roll)")]
    [SerializeField] private Vector3 shot4CameraRotation = new Vector3(0f, 0f, 0f); // Additional rotation offset
    
    [Header("Movement Pattern")]
    [SerializeField] private CinematicMode cinematicMode = CinematicMode.AsphaltGarage;
    [SerializeField] private float movementSpeed = 0.5f; // For wave/figure8 patterns
    
    [Header("Camera Settings")]
    [Tooltip("Field of view (60-70 = wider angle for dramatic low perspective)")]
    [SerializeField] private float fieldOfView = 65f; // Wider FOV for worm's eye drama
    [Tooltip("Smooth time within shot (0.3-0.5 = responsive, 0.8-1.0 = ultra smooth)")]
    [SerializeField] private float smoothTime = 0.4f; // Reduced for more responsive movement
    [Tooltip("Use instant teleport on shot change (no blend transition)")]
    [SerializeField] private bool instantCutBetweenShots = true; // Direct cut like real cinema
    
    // Private state variables
    private Camera cam;
    private ShowcaseShot currentShot = ShowcaseShot.FrontLeftWheelCloseUp;
    private ShowcaseShot previousShot = ShowcaseShot.FrontLeftWheelCloseUp;
    private float shotTimer = 0f;
    private float shotProgress = 0f; // 0 to 1 within current shot
    private Vector3 velocity = Vector3.zero;
    private Vector3 targetPosition;
    private Vector3 targetLookAt;
    private bool justChangedShot = false;
    private Vector3 currentRotationOffset = Vector3.zero; // Current shot's rotation offset
    
    private void Start()
    {
        cam = GetComponent<Camera>();
        if (cam != null)
        {
            cam.fieldOfView = fieldOfView;
        }
        
        // Initialize to first enabled shot
        currentShot = GetFirstEnabledShot();
        previousShot = currentShot;
        
        // Auto-find car if not set
        FindCarTarget();
    }
    
    private void LateUpdate()
    {
        // Keep trying to find car if not yet found
        if (carTarget == null)
        {
            FindCarTarget();
            if (carTarget == null) return;
        }
        
        // Auto-sequence: cycle through shots
        if (autoSequence)
        {
            shotTimer += Time.deltaTime;
            
            if (shotTimer >= shotDuration + transitionDuration)
            {
                // Move to next enabled shot
                shotTimer = 0f;
                previousShot = currentShot;
                currentShot = GetNextShot(currentShot);
                
                // Double-check current shot is enabled
                if (!IsShotEnabled(currentShot))
                {
                    currentShot = GetFirstEnabledShot();
                }
                
                justChangedShot = true; // Flag for instant teleport
            }
            
            // Calculate progress within current shot (0-1)
            shotProgress = Mathf.Clamp01(shotTimer / shotDuration);
        }
        
        // Calculate camera position and look target for current shot
        CalculateCurrentShotFraming();
        
        // Instant teleport on shot change (cinematic cut)
        if (instantCutBetweenShots && justChangedShot)
        {
            transform.position = targetPosition;
            Quaternion baseLook = Quaternion.LookRotation(targetLookAt - transform.position);
            transform.rotation = baseLook * Quaternion.Euler(currentRotationOffset);
            velocity = Vector3.zero; // Reset velocity for clean start
            justChangedShot = false;
        }
        else
        {
            // Smooth camera movement within shot
            transform.position = Vector3.SmoothDamp(transform.position, targetPosition, ref velocity, smoothTime);
            
            // Smooth rotation to look at target point with rotation offset
            Quaternion targetRotation = Quaternion.LookRotation(targetLookAt - transform.position);
            Quaternion finalRotation = targetRotation * Quaternion.Euler(currentRotationOffset);
            transform.rotation = Quaternion.Slerp(transform.rotation, finalRotation, Time.deltaTime * 3f);
        }
    }
    
    private void CalculateCurrentShotFraming()
    {
        // If current shot is disabled, switch to first enabled shot
        if (!IsShotEnabled(currentShot))
        {
            currentShot = GetFirstEnabledShot();
            shotTimer = 0f;
        }
        
        Vector3 carPos = carTarget.position;
        Vector3 carForward = carTarget.forward;
        Vector3 carRight = carTarget.right;
        
        // Ease function for smooth motion within shot
        float easeProgress = EaseInOutCubic(shotProgress);
        
        switch (currentShot)
        {
            case ShowcaseShot.FrontLeftWheelCloseUp:
                // Shot 1: Diagonal zoom-in from far to front-left wheel close-up
                Vector3 startWheelPos = carPos + carForward * shot1StartOffset.z + carRight * shot1StartOffset.x;
                Vector3 endWheelPos = carPos + carForward * shot1EndOffset.z + carRight * shot1EndOffset.x;
                Vector3 wheelPos = Vector3.Lerp(startWheelPos, endWheelPos, easeProgress);
                float distance = Mathf.Lerp(shot1StartDistance, shot1EndDistance, easeProgress);
                Vector3 direction = (wheelPos - carPos).normalized;
                targetPosition = wheelPos + direction * distance + Vector3.up * shot1Height;
                targetLookAt = endWheelPos + Vector3.up * 0.25f;
                // Apply rotation offset
                ApplyRotationOffset(shot1CameraRotation);
                break;
                
            case ShowcaseShot.SidePanFrontToMid:
                // Shot 2: Horizontal pan from front-right wheel to mid-car (side view)
                Vector3 startPos = carPos + carForward * shot2StartOffset.z + carRight * shot2StartOffset.x;
                Vector3 endPos = carPos + carForward * shot2EndOffset.z + carRight * shot2EndOffset.x;
                Vector3 panPosition = Vector3.Lerp(startPos, endPos, easeProgress);
                targetPosition = panPosition + carRight * shot2Distance + Vector3.up * shot2Height;
                targetLookAt = panPosition + Vector3.up * 0.4f;
                // Apply rotation offset
                ApplyRotationOffset(shot2CameraRotation);
                break;
                
            case ShowcaseShot.BackLeftWheelZoomOut:
                // Shot 3: Start close to back-left wheel, slowly zoom out
                Vector3 rearWheelPos = carPos + carForward * shot3Offset.z + carRight * shot3Offset.x;
                float distance3 = Mathf.Lerp(shot3StartDistance, shot3EndDistance, easeProgress);
                float height3 = Mathf.Lerp(shot3StartHeight, shot3EndHeight, easeProgress);
                Vector3 direction3 = (rearWheelPos - carPos).normalized;
                targetPosition = rearWheelPos + direction3 * distance3 + Vector3.up * height3;
                targetLookAt = rearWheelPos + Vector3.up * 0.3f;
                // Apply interpolated rotation offset
                Vector3 currentRotation3 = Vector3.Lerp(shot3StartRotation, shot3EndRotation, easeProgress);
                ApplyRotationOffset(currentRotation3);
                break;
                
            case ShowcaseShot.FrontRightDiagonal:
                // Shot 4: Start from front center, pan towards right side
                Vector3 startDiag = carPos + carForward * shot4StartOffset.z + carRight * shot4StartOffset.x;
                Vector3 endDiag = carPos + carForward * shot4EndOffset.z + carRight * shot4EndOffset.x;
                Vector3 diagPosition = Vector3.Lerp(startDiag, endDiag, easeProgress);
                targetPosition = diagPosition + Vector3.up * shot4Height;
                // Always look at car center as camera moves to the right
                targetLookAt = carPos + Vector3.up * 0.5f;
                // Apply rotation offset
                ApplyRotationOffset(shot4CameraRotation);
                break;
        }
    }
    
    private ShowcaseShot GetNextShot(ShowcaseShot current)
    {
        // Try to get next shot, skip disabled ones
        ShowcaseShot nextShot = current;
        int attempts = 0;
        int maxAttempts = 10; // Prevent infinite loop
        
        do
        {
            switch (nextShot)
            {
                case ShowcaseShot.FrontLeftWheelCloseUp:
                    nextShot = ShowcaseShot.SidePanFrontToMid;
                    break;
                case ShowcaseShot.SidePanFrontToMid:
                    nextShot = ShowcaseShot.BackLeftWheelZoomOut;
                    break;
                case ShowcaseShot.BackLeftWheelZoomOut:
                    nextShot = ShowcaseShot.FrontRightDiagonal;
                    break;
                case ShowcaseShot.FrontRightDiagonal:
                    nextShot = ShowcaseShot.FrontLeftWheelCloseUp; // Loop back
                    break;
                default:
                    nextShot = ShowcaseShot.FrontLeftWheelCloseUp;
                    break;
            }
            attempts++;
        }
        while (!IsShotEnabled(nextShot) && attempts < maxAttempts);
        
        // If all shots disabled or too many attempts, return first enabled shot
        if (attempts >= maxAttempts)
        {
            return GetFirstEnabledShot();
        }
        
        return nextShot;
    }
    
    private float EaseInOutCubic(float t)
    {
        return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
    }
    
    private void ApplyRotationOffset(Vector3 rotationOffset)
    {
        // Store rotation offset to be applied in LateUpdate
        // X = Pitch (up/down), Y = Yaw (left/right), Z = Roll
        currentRotationOffset = rotationOffset;
    }
    
    private bool IsShotEnabled(ShowcaseShot shot)
    {
        switch (shot)
        {
            case ShowcaseShot.FrontLeftWheelCloseUp:
                return shot1Enabled;
            case ShowcaseShot.SidePanFrontToMid:
                return shot2Enabled;
            case ShowcaseShot.BackLeftWheelZoomOut:
                return shot3Enabled;
            case ShowcaseShot.FrontRightDiagonal:
                return shot4Enabled;
            default:
                return true;
        }
    }
    
    private ShowcaseShot GetFirstEnabledShot()
    {
        // Return first enabled shot (fallback)
        if (shot1Enabled) return ShowcaseShot.FrontLeftWheelCloseUp;
        if (shot2Enabled) return ShowcaseShot.SidePanFrontToMid;
        if (shot3Enabled) return ShowcaseShot.BackLeftWheelZoomOut;
        if (shot4Enabled) return ShowcaseShot.FrontRightDiagonal;
        // If all disabled, default to shot 1
        return ShowcaseShot.FrontLeftWheelCloseUp;
    }
    
    private Vector3 CalculateCameraPosition()
    {
        // Legacy orbit modes - simplified (not used in primary multi-shot system)
        Vector3 position = carTarget.position;
        position += Vector3.forward * 3f + Vector3.up * 0.4f;
        return position;
    }
    
    // Manual control methods for multi-shot system
    public void SetCinematicMode(CinematicMode mode)
    {
        cinematicMode = mode;
        shotTimer = 0f;
    }
    
    public void SetCurrentShot(ShowcaseShot shot)
    {
        currentShot = shot;
        shotTimer = 0f;
    }
    
    public void SetShotDuration(float duration)
    {
        shotDuration = duration;
    }
    
    public void SetTarget(Transform target)
    {
        carTarget = target;
    }
    
    public void ToggleAutoSequence()
    {
        autoSequence = !autoSequence;
    }
    
    public void ResetCamera()
    {
        currentShot = ShowcaseShot.FrontLeftWheelCloseUp;
        shotTimer = 0f;
        shotProgress = 0f;
    }
    
    /// <summary>
    /// Force instant camera update to current shot position without smooth transition
    /// Used when switching from free look mode to prevent camera passing through car
    /// </summary>
    public void ForceUpdateCameraPosition()
    {
        if (carTarget == null) return;
        
        // Calculate current shot framing
        CalculateCurrentShotFraming();
        
        // Instantly set position and rotation (no smoothing)
        transform.position = targetPosition;
        Quaternion baseLook = Quaternion.LookRotation(targetLookAt - transform.position);
        transform.rotation = baseLook * Quaternion.Euler(currentRotationOffset);
        
        // Reset velocity for clean start
        velocity = Vector3.zero;
    }
    
    public void NextShot()
    {
        previousShot = currentShot;
        currentShot = GetNextShot(currentShot);
        shotTimer = 0f;
        justChangedShot = true;
    }
    
    public void PreviousShot()
    {
        // Go backwards in sequence
        previousShot = currentShot;
        switch (currentShot)
        {
            case ShowcaseShot.FrontLeftWheelCloseUp:
                currentShot = ShowcaseShot.FrontRightDiagonal;
                break;
            case ShowcaseShot.SidePanFrontToMid:
                currentShot = ShowcaseShot.FrontLeftWheelCloseUp;
                break;
            case ShowcaseShot.BackLeftWheelZoomOut:
                currentShot = ShowcaseShot.SidePanFrontToMid;
                break;
            case ShowcaseShot.FrontRightDiagonal:
                currentShot = ShowcaseShot.BackLeftWheelZoomOut;
                break;
        }
        shotTimer = 0f;
        justChangedShot = true;
    }
    
    // Auto-find car in scene
    private void FindCarTarget()
    {
        if (carTarget != null) return;
        
        // Try to find car with "Car" tag first
        GameObject car = GameObject.FindGameObjectWithTag("Car");
        if (car != null)
        {
            carTarget = car.transform;
            Debug.Log("Cinematic Camera: Found car with tag: " + car.name);
            return;
        }
        
        // Look for car clones (PG86_MK2(Clone), etc.)
        GameObject[] allObjects = FindObjectsOfType<GameObject>();
        foreach (GameObject obj in allObjects)
        {
            if (obj.name.Contains("(Clone)") && obj.GetComponent<CarController>() != null)
            {
                carTarget = obj.transform;
                Debug.Log("Cinematic Camera: Found cloned car: " + obj.name);
                return;
            }
        }
        
        // Try to find any CarController in scene
        CarController carController = FindObjectOfType<CarController>();
        if (carController != null)
        {
            carTarget = carController.transform;
            Debug.Log("Cinematic Camera: Found car with CarController: " + carController.name);
            return;
        }
    }
}

public enum CinematicMode
{
    AsphaltGarage,      // Multi-shot showcase system (NEW - primary mode)
    CircularOrbit,      // Simple 360° rotation around car (legacy)
    Figure8,            // Figure-8 pattern (legacy)
    Elliptical,         // Elliptical orbit (legacy)
    FrontToBack,        // Sweep from front to back (legacy)
    Spiral,             // Spiral up and down while orbiting (legacy)
    Static              // Stay in place (legacy)
}

public enum ShowcaseShot
{
    FrontLeftWheelCloseUp,  // Shot 1: Close-up of front-left wheel
    SidePanFrontToMid,      // Shot 2: Horizontal pan from front-right to mid-car
    BackLeftWheelZoomOut,   // Shot 3: Back-left wheel with slow zoom out
    FrontRightDiagonal      // Shot 4: Front-right diagonal (car on left of screen)
}
