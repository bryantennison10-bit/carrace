using UnityEngine;

/// <summary>
/// Camera controller that follows the car with smooth movement
/// Configured for low, dynamic racing camera angle like Assoluto Racing
/// </summary>
public class CarCameraController : MonoBehaviour
{
    [Header("Target Settings")]
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 offset = new Vector3(0f, 1.2f, -4f);
    [SerializeField] private Vector3 lookAtOffset = new Vector3(0f, 0.5f, 0f);

    [Header("Camera Settings")]
    [SerializeField] private float fieldOfView = 75f;
    [SerializeField] private float followSpeed = 10f;
    [SerializeField] private float rotationSpeed = 5f;

    [Header("Dynamic Effects")]
    // Speed FOV removed - handled by SpeedBasedFOV.cs


    private Camera cam;
    private CarController carController;
    private float baseFOV;
    private const float MaxCameraDeltaTime = 0.05f;

    private void Start()
    {
        cam = GetComponent<Camera>();
        baseFOV = fieldOfView;
        cam.fieldOfView = fieldOfView;

        // Auto-find player car if target not set
        FindPlayerCar();
    }

    private void FindPlayerCar()
    {
        if (target == null)
        {
            // Try to get player car from GameController
            if (GameController.Instance != null && GameController.PlayerCar != null)
            {
                target = GameController.PlayerCar.transform;
                carController = GameController.PlayerCar;
                #if UNITY_EDITOR
                Debug.Log("Camera auto-locked to player car: " + target.name);
                #endif
            }
        }
        else if (carController == null)
        {
            carController = target.GetComponent<CarController>();
        }
    }

    private void LateUpdate()
    {
        // Keep trying to find player car if not found yet
        if (target == null)
        {
            FindPlayerCar();
            if (target == null) return;
        }

        float deltaTime = Mathf.Min(Time.deltaTime, MaxCameraDeltaTime);

        // Calculate desired position
        Vector3 desiredPosition = target.position + target.rotation * offset;

        // Smoothly move camera
        float followT = 1f - Mathf.Exp(-followSpeed * deltaTime);
        transform.position = Vector3.Lerp(transform.position, desiredPosition, followT);

        // Calculate look at point
        Vector3 lookAtPoint = target.position + target.rotation * lookAtOffset;

        // Smoothly rotate camera
        Quaternion desiredRotation = Quaternion.LookRotation(lookAtPoint - transform.position);
        float rotationT = 1f - Mathf.Exp(-rotationSpeed * deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, rotationT);

        // Dynamic FOV removed - SpeedBasedFOV.cs handles all FOV changes
    }

    // Call this to set the target car
    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        if (newTarget != null)
        {
            carController = newTarget.GetComponent<CarController>();
        }
    }

    // Adjust camera settings at runtime
    public void SetCameraStyle(CameraStyle style)
    {
        switch (style)
        {
            case CameraStyle.Close:
                offset = new Vector3(0f, 1.2f, -3.5f);
                lookAtOffset = new Vector3(0f, 0.5f, 0f);
                baseFOV = 75f;
                break;

            case CameraStyle.Far:
                offset = new Vector3(0f, 2f, -6f);
                lookAtOffset = new Vector3(0f, 0.8f, 0f);
                baseFOV = 65f;
                break;

            case CameraStyle.Hood:
                offset = new Vector3(0f, 0.6f, 0.5f);
                lookAtOffset = new Vector3(0f, 0.5f, 2f);
                baseFOV = 70f;
                break;

            case CameraStyle.Low:
                offset = new Vector3(0f, 0.8f, -4f);
                lookAtOffset = new Vector3(0f, 0.3f, 0f);
                baseFOV = 78f;
                break;
        }
    }
}

public enum CameraStyle
{
    Close,
    Far,
    Hood,
    Low
}
