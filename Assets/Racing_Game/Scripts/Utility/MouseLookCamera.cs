using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// MouseLookCamera - Car Orbit / Free-Look Camera
/// Desktop: Right mouse hold = camera ghumao. Chodo = resetDelay baad smoothly peeche.
/// Mobile : Camera toggle ON ho to non-UI screen par drag = free-look. Buttons (accelerator/brake/steer)
///          ko bilkul disturb nahi karta. Camera rotation se car ki direction par koi farak nahi padta.
/// </summary>
[DefaultExecutionOrder(100)]
public class MouseLookCamera : MonoBehaviour
{
    [Header("Mouse Sensitivity")]
    [Tooltip("Mouse left-right speed. (Recommended: 1-3)")]
    public float sensitivityX = 1.5f;
    [Tooltip("Mouse upar-neeche speed. (Recommended: 0.8-2)")]
    public float sensitivityY = 1.0f;

    [Header("Vertical Clamp (Pitch)")]
    [Tooltip("Camera kitna upar dekh sakta hai. Chhota = camera neeche nahi jaayega. (Recommended: 5-15)")]
    public float minPitch = 8f;
    [Tooltip("Camera kitna neeche dekh sakta hai. Kam value = neeche jaane ka limit upar rahega. (Recommended: 30-40)")]
    public float maxPitch = 35f;
    [Tooltip("Hard limit: Inspector me maxPitch zyada ho tab bhi camera isse neeche nahi jaayega.")]
    public float hardMaxPitch = 25f;

    [Header("Auto Reset (Jab Touch / Mouse Chodo)")]
    [Tooltip("Kitne seconds baad camera peeche aane lagega. (Recommended: 1-2)")]
    public float resetDelay = 1.5f;
    [Tooltip("Reset speed - kam = fast, zyada = slow. (Recommended: 0.4-0.8)")]
    public float resetSmoothTime = 0.6f;

    [Header("Default Position")]
    [Tooltip("Reset hone ke baad camera ka upar/neeche angle. (Recommended: 15-20)")]
    public float defaultPitch = 18f;

    [Header("Smoothing")]
    [Tooltip("Camera rotation kitni smoothly ho. Zyada = tight/fast, Kam = zyada smooth. (Recommended: 6-12)")]
    public float rotationSmoothing = 8f;

    [Header("Touch (Mobile)")]
    public bool enableTouchLook = true;
    [Tooltip("Mobile par free-look toggle button ON hoga tabhi screen swipe camera ghumayega. PC mouse input unaffected rahega.")]
    public bool mobileLookToggleEnabled = false;
    [Tooltip("Mobile touch left-right speed. (Recommended: 0.05-0.12)")]
    public float touchSensitivityX = 0.08f;
    [Tooltip("Mobile touch upar-neeche speed. (Recommended: 0.04-0.1)")]
    public float touchSensitivityY = 0.06f;
    [Tooltip("Touch jo UI button ke upar ho usse free-look ke liye ignore karo.")]
    public bool ignoreTouchOverUI = true;

    [Header("Mobile - Free-Look Activation (Anti-Disturb)")]
    [Tooltip("Touch itne pixels drag karne ke baad hi camera ghumega. Chhote tap ya button press se camera disturb nahi hoga. (Recommended: 10-20)")]
    public float touchActivationDistance = 14f;
    [Tooltip("Free-look touch sirf is screen-area mein start ho sakta hai (0-1 normalized). Default = full screen, UI buttons excluded. Width ya Height = 0 karke full screen rakho.")]
    public Rect lookZoneNormalized = new Rect(0f, 0f, 1f, 1f);

    // Internal
    private float currentYaw   = 0f;
    private float currentPitch = 18f;

    private float yawVelocity   = 0f;
    private float pitchVelocity = 0f;

    private float timeSinceRelease = 99f;
    private bool  isRightMouseHeld = false;
    private bool  hasLookOverride = false;
    private CameraController.CameraPreset lookOverridePreset;
    private bool lookOverridePresetRotationEnabled;

    private int     activeTouchId = -1;
    private Vector2 lastTouchPos;
    private Vector2 touchStartPos;
    private bool    touchActivated;

    // Fingers that have EVER been detected over a UI button during their touch lifetime.
    // EventSystem.IsPointerOverGameObject(fingerId) is unreliable on TouchPhase.Began
    // (EventSystem hasn't processed the touch yet), so we keep checking every frame
    // and once a finger touches a button it's locked out for the rest of that touch.
    private readonly HashSet<int> _uiExcludedFingers = new HashSet<int>();

    private CameraController camController;
    private Transform carTransform;
    private CarController carController;
    // Speed (m/s) above which the camera is allowed to auto-reset behind the car.
    // Parked car shouldn't snap the camera — user picks an angle to inspect their ride,
    // it stays put. As soon as they drive off (> ~3.6 km/h), the reset chases them.
    private const float AutoResetMinSpeed = 1f;

    // Compatibility stubs
    public void BeginVirtualLook()
    {
        ActivateLookOverride();
    }
    public void AddVirtualLookDelta(Vector2 delta)
    {
        ActivateLookOverride();
        currentYaw   += delta.x * touchSensitivityX;
        currentPitch -= delta.y * touchSensitivityY;
        currentPitch  = ClampPitch(currentPitch);
        timeSinceRelease = 0f;
    }
    public void EndVirtualLook() { timeSinceRelease = 0f; }
    public void SetAutoOrbit(bool enabled) { }
    public bool IsMobileLookEnabled() { return mobileLookToggleEnabled; }
    public void SetMobileLookEnabled(bool enabled)
    {
        mobileLookToggleEnabled = enabled;
        if (!mobileLookToggleEnabled)
        {
            ClearActiveTouch();
            _uiExcludedFingers.Clear();
        }
    }
    public void ToggleMobileLookEnabled()
    {
        SetMobileLookEnabled(!mobileLookToggleEnabled);
    }

    private void Awake()
    {
        camController = GetComponent<CameraController>();
        currentPitch  = defaultPitch;
    }

    private void OnDisable()
    {
        DeactivateLookOverride();
    }

    private void Update()
    {
        if (carTransform == null && GameController.PlayerCar != null)
        {
            carTransform = GameController.PlayerCar.transform;
            carController = GameController.PlayerCar;
        }

        // Right mouse (desktop only). Mobile par Unity kabhi-kabhi touch ko mouse
        // events ki tarah expose kar deta hai (GetMouseButton / Mouse X axis) —
        // jis se accelerator + screen-tap ki combo camera ko ghuma deti thi.
        // Mobile par yeh poora block skip — wahan sirf toggle-based touch path chalega.
        bool desktopInputAllowed = !Application.isMobilePlatform;

        isRightMouseHeld = desktopInputAllowed
            && Input.GetMouseButton(1)
            && !IsPointerOverUI();

        if (isRightMouseHeld)
        {
            ActivateLookOverride();
            currentYaw   += Input.GetAxis("Mouse X") * sensitivityX;
            currentPitch -= Input.GetAxis("Mouse Y") * sensitivityY;
            currentPitch  = ClampPitch(currentPitch);
            timeSinceRelease = 0f;
            yawVelocity   = 0f;
            pitchVelocity = 0f;
        }
        else
        {
            timeSinceRelease += Time.deltaTime;
        }

        HandleTouchInput();

        // Auto reset: resetDelay baad car ke peeche smoothly aa jao.
        // Gate on car speed — a parked car shouldn't yank the camera; user wants
        // to admire their ride at the angle they chose. Reset fires the moment
        // they drive off above AutoResetMinSpeed.
        bool touchEngaged = (activeTouchId != -1 && touchActivated);
        bool carMoving    = (carController != null && carController.CurrentSpeed >= AutoResetMinSpeed);
        if (hasLookOverride && !isRightMouseHeld && !touchEngaged && timeSinceRelease >= resetDelay && carMoving)
        {
            float carYaw    = carTransform != null ? carTransform.eulerAngles.y : currentYaw;
            float targetYaw = carYaw;

            currentYaw   = Mathf.SmoothDampAngle(currentYaw,   targetYaw,    ref yawVelocity,   resetSmoothTime);
            currentPitch = Mathf.SmoothDamp     (currentPitch, defaultPitch, ref pitchVelocity, resetSmoothTime);

            float yawError = Mathf.Abs(Mathf.DeltaAngle(currentYaw, targetYaw));
            float pitchError = Mathf.Abs(currentPitch - defaultPitch);
            if (yawError <= 0.2f && pitchError <= 0.2f)
            {
                DeactivateLookOverride();
            }
        }
    }

    private void LateUpdate()
    {
        if (camController == null || camController.ActivePreset == null) return;
        if (carTransform == null) return;

        Transform holder = camController.ActivePreset.CameraHolder;
        if (holder == null) return;
        if (!hasLookOverride) return;

        // Camera rotation poori tarah independent hai - car ke transform ko touch nahi karta.
        Quaternion targetRot = Quaternion.Euler(currentPitch, currentYaw, 0f);

        holder.rotation = Quaternion.Slerp(
            holder.rotation,
            targetRot,
            rotationSmoothing * Time.deltaTime
        );
    }

    private void HandleTouchInput()
    {
        if (!enableTouchLook || !mobileLookToggleEnabled || Input.touchCount == 0)
        {
            ClearActiveTouch();
            _uiExcludedFingers.Clear();
            return;
        }

        // Single-finger only. Two-finger / multi-touch gestures (driving with one
        // thumb on accelerator + brushing the screen with another) were rotating
        // the camera unintentionally. Abort any in-flight rotation and skip new
        // activation while more than one finger is on the screen.
        if (Input.touchCount > 1)
        {
            ClearActiveTouch();
            return;
        }

        bool foundActive = false;

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);

            // First: flag this finger if it's currently over a UI button. We re-check
            // every frame because IsPointerOverGameObject(fingerId) is unreliable on
            // TouchPhase.Began — once flagged the finger stays excluded for this touch.
            if (ignoreTouchOverUI && IsTouchOverUI(t.fingerId))
            {
                _uiExcludedFingers.Add(t.fingerId);
            }

            bool fingerOnUI = _uiExcludedFingers.Contains(t.fingerId);

            // Clean up exclusion when the touch ends.
            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                _uiExcludedFingers.Remove(t.fingerId);
                if (t.fingerId == activeTouchId) ClearActiveTouch();
                continue;
            }

            // Acquire a candidate touch — but DO NOT activate free-look yet.
            // Multi-button play safe: tap-accelerator + tap-elsewhere won't move the camera
            // unless the second touch is in the look-zone AND drags > touchActivationDistance
            // AND never overlaps a UI button at any point.
            if (activeTouchId == -1 && t.phase == TouchPhase.Began)
            {
                if (fingerOnUI) continue;
                if (!IsTouchInLookZone(t.position)) continue;

                activeTouchId  = t.fingerId;
                touchStartPos  = t.position;
                lastTouchPos   = t.position;
                touchActivated = false;
            }

            if (t.fingerId != activeTouchId) continue;
            foundActive = true;

            // The active candidate later turned out to be on a UI button — drop it
            // so the button gets clean input and the camera stays still.
            if (fingerOnUI)
            {
                ClearActiveTouch();
                continue;
            }

            if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
            {
                if (!touchActivated)
                {
                    float distFromStart = (t.position - touchStartPos).magnitude;
                    if (distFromStart >= touchActivationDistance)
                    {
                        ActivateLookOverride();
                        touchActivated = true;
                        lastTouchPos   = t.position;
                        yawVelocity    = 0f;
                        pitchVelocity  = 0f;
                    }
                }

                if (touchActivated)
                {
                    Vector2 delta = t.position - lastTouchPos;
                    currentYaw   += delta.x * touchSensitivityX;
                    currentPitch -= delta.y * touchSensitivityY;
                    currentPitch  = ClampPitch(currentPitch);
                    timeSinceRelease = 0f;
                }

                lastTouchPos = t.position;
            }
        }

        // Touch ID disappeared without an End phase (e.g., off-screen) — clean up.
        if (activeTouchId != -1 && !foundActive)
        {
            ClearActiveTouch();
        }

        // Prune stale finger IDs from the exclusion set (e.g., touch ended off-screen).
        if (_uiExcludedFingers.Count > 0)
        {
            _uiExcludedFingers.RemoveWhere(fid =>
            {
                for (int i = 0; i < Input.touchCount; i++)
                    if (Input.GetTouch(i).fingerId == fid) return false;
                return true;
            });
        }
    }

    private void ClearActiveTouch()
    {
        if (activeTouchId == -1) return;
        activeTouchId   = -1;
        touchActivated  = false;
        timeSinceRelease = 0f;
    }

    private void ActivateLookOverride()
    {
        if (hasLookOverride) return;

        Transform holder = GetActiveCameraHolder();
        if (holder != null)
        {
            Vector3 euler = holder.rotation.eulerAngles;
            currentYaw = euler.y;
            currentPitch = NormalizePitch(euler.x);
        }
        else if (carTransform != null)
        {
            currentYaw = carTransform.eulerAngles.y;
            currentPitch = defaultPitch;
        }

        currentPitch = ClampPitch(currentPitch);
        yawVelocity = 0f;
        pitchVelocity = 0f;
        hasLookOverride = true;

        if (camController != null && camController.ActivePreset != null)
        {
            lookOverridePreset = camController.ActivePreset;
            lookOverridePresetRotationEnabled = lookOverridePreset.EnableRotation;
            lookOverridePreset.EnableRotation = false;
        }
    }

    private void DeactivateLookOverride()
    {
        if (!hasLookOverride) return;

        hasLookOverride = false;
        yawVelocity = 0f;
        pitchVelocity = 0f;

        if (lookOverridePreset != null)
        {
            lookOverridePreset.EnableRotation = lookOverridePresetRotationEnabled;
            lookOverridePreset = null;
        }
    }

    private Transform GetActiveCameraHolder()
    {
        if (camController == null || camController.ActivePreset == null) return null;
        return camController.ActivePreset.CameraHolder;
    }

    private float NormalizePitch(float pitch)
    {
        if (pitch > 180f) pitch -= 360f;
        return pitch;
    }

    private float ClampPitch(float pitch)
    {
        return Mathf.Clamp(pitch, minPitch, Mathf.Min(maxPitch, hardMaxPitch));
    }

    private bool IsTouchInLookZone(Vector2 screenPos)
    {
        if (lookZoneNormalized.width <= 0f || lookZoneNormalized.height <= 0f) return true;
        float nx = screenPos.x / Mathf.Max(1f, Screen.width);
        float ny = screenPos.y / Mathf.Max(1f, Screen.height);
        return lookZoneNormalized.Contains(new Vector2(nx, ny));
    }

    private bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private bool IsTouchOverUI(int fingerId)
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(fingerId);
    }
}
