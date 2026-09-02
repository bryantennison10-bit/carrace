using UnityEngine;

public class CarLightController : MonoBehaviour
{
    [Header("Light GameObjects")]
    [SerializeField] private GameObject headLightObject;
    [SerializeField] private GameObject[] backLightObjects = new GameObject[2];
    [SerializeField] private GameObject[] reverseLightObjects = new GameObject[2];
    
    [Header("Brake GameObject")]
    [SerializeField] private GameObject[] brakeObjects = new GameObject[2];
    [SerializeField] private GameObject[] brakeOffObjects = new GameObject[2];
    
    [Header("Light Intensities")]
    [SerializeField] private float headLightIntensity = 1.5f;
    [SerializeField] private float brakeLightIntensity = 1.2f;
    [SerializeField] private float reverseLightIntensity = 1.0f;
    
    [Header("Car Movement Detection")]
    [SerializeField] private float minVelocityForHeadlight = 0.5f;
    [SerializeField] private float minVelocityForBraking = 0.1f;
    
    private Light headLight;
    private Light[] backLights = new Light[2];
    private Light[] reverseLights = new Light[2];
    
    private Rigidbody carRigidbody;
    private UserControl userControl;
    private AIControlBase aiControl;
    private CarController carController;
    private float currentSpeed = 0f;
    private bool isMovingForward = false;
    private bool isMovingBackward = false;
    private bool isBraking = false;

    // Forces the brake lights ON without the car actually braking (e.g. while the
    // horn button is held). The car physics never read this flag, so it is purely
    // a visual override on top of the normal brake detection.
    public bool ForceBrakeLight { get; set; }

    private void Start()
    {
        carRigidbody = GetComponent<Rigidbody>();
        userControl = GetComponent<UserControl>();
        aiControl = GetComponent<AIControlBase>();
        carController = GetComponent<CarController>();

        FindLightComponents();
        TurnOffAllLights();
    }

    private void FindLightComponents()
    {
        // Get headlight
        if (headLightObject != null)
        {
            headLight = headLightObject.GetComponent<Light>();
            if (headLight == null)
            {
                headLight = headLightObject.GetComponentInChildren<Light>();
            }
        }

        // Get back lights
        for (int i = 0; i < backLightObjects.Length; i++)
        {
            if (backLightObjects[i] != null)
            {
                backLights[i] = backLightObjects[i].GetComponent<Light>();
                if (backLights[i] == null)
                {
                    backLights[i] = backLightObjects[i].GetComponentInChildren<Light>();
                }
            }
        }

        // Get reverse lights
        for (int i = 0; i < reverseLightObjects.Length; i++)
        {
            if (reverseLightObjects[i] != null)
            {
                reverseLights[i] = reverseLightObjects[i].GetComponent<Light>();
                if (reverseLights[i] == null)
                {
                    reverseLights[i] = reverseLightObjects[i].GetComponentInChildren<Light>();
                }
            }
        }
    }

    private void Update()
    {
        if (carRigidbody == null) return;

        Vector3 velocity = carRigidbody.velocity;
        currentSpeed = velocity.magnitude;

        float localZVelocity = Vector3.Dot(velocity, transform.forward);
        
        isMovingForward = localZVelocity > minVelocityForHeadlight;
        isMovingBackward = localZVelocity < -minVelocityForHeadlight;
        
        // Always show brake lights when NOT in a race (garage, menu, etc)
        // This works independently regardless of whether CarController is enabled
        bool isInRace = (GameController.Instance != null && GameController.RaceIsStarted);
        
        if (!isInRace)
        {
            // Force brake lights ON when NOT in a race
            isBraking = true;
        }
        else
        {
            // Normal brake detection during race
            isBraking = false;
            if (userControl != null && userControl.enabled)
            {
                // UserControl.Vertical handles both keyboard and mobile input
                bool isBrakePressed = userControl.Vertical < -0.1f;
                // UserControl.Brake handles both keyboard (Jump button) and mobile handbrake
                bool isHandbrakePressed = userControl.Brake;

                isBraking = isBrakePressed || isHandbrakePressed;
            }
            else if (aiControl != null && aiControl.enabled)
            {
                bool isBrakePressed = aiControl.Vertical < -0.1f;
                bool isVisualBrakeRequested = aiControl.Brake;

                isBraking = isBrakePressed || isVisualBrakeRequested;
            }
            else if (carController != null)
            {
                // Remote multiplayer cars: no local input component exists on this car.
                // Read the brake/throttle state CarController already received via Photon sync
                // (MultiplayerCarController.OnPhotonSerializeView -> Car.UpdateControls), so other
                // players see the brake light when this car's owner is braking.
                bool isBrakePressed = carController.GetCurrentAcceleration < -0.1f;
                bool isHandbrakePressed = carController.IsHandBrakeActive;

                isBraking = isBrakePressed || isHandbrakePressed;
            }
        }

        // Horn (or any caller) can light the brakes without slowing the car.
        if (ForceBrakeLight)
        {
            isBraking = true;
        }

        UpdateLights();
    }

    private void UpdateLights()
    {
        if (isMovingForward && !isBraking)
        {
            TurnOnHeadLight();
        }
        else
        {
            TurnOffHeadLight();
        }

        // Brake lights: ON when pressing brake (S key) and NOT reversing
        if (isBraking && !isMovingBackward)
        {
            TurnOnBackLight();
        }
        else
        {
            TurnOffBackLight();
        }

        // Reverse lights: ON only when moving backward
        if (isMovingBackward)
        {
            TurnOnReverseLight();
        }
        else
        {
            TurnOffReverseLight();
        }

        // Brake GameObject: Enable when braking, disable when not braking
        if (isBraking)
        {
            EnableBrakeObjects();
            DisableBrakeOffObjects();
        }
        else
        {
            DisableBrakeObjects();
            EnableBrakeOffObjects();
        }
    }

    private void TurnOnHeadLight()
    {
        if (headLight != null && !headLight.enabled)
        {
            headLight.enabled = true;
            headLight.intensity = headLightIntensity;
        }
    }

    private void TurnOffHeadLight()
    {
        if (headLight != null && headLight.enabled)
        {
            headLight.enabled = false;
        }
    }

    private void TurnOnBackLight()
    {
        foreach (Light light in backLights)
        {
            if (light != null && !light.enabled)
            {
                light.enabled = true;
                light.intensity = brakeLightIntensity;
            }
        }
    }

    private void TurnOffBackLight()
    {
        foreach (Light light in backLights)
        {
            if (light != null && light.enabled)
            {
                light.enabled = false;
            }
        }
    }

    private void TurnOnReverseLight()
    {
        foreach (Light light in reverseLights)
        {
            if (light != null && !light.enabled)
            {
                light.enabled = true;
                light.intensity = reverseLightIntensity;
            }
        }
    }

    private void TurnOffReverseLight()
    {
        foreach (Light light in reverseLights)
        {
            if (light != null && light.enabled)
            {
                light.enabled = false;
            }
        }
    }

    private void TurnOffAllLights()
    {
        TurnOffHeadLight();
        TurnOffBackLight();
        TurnOffReverseLight();
    }

    private void EnableBrakeObjects()
    {
        foreach (GameObject obj in brakeObjects)
        {
            if (obj != null && !obj.activeSelf)
            {
                obj.SetActive(true);
            }
        }
    }

    private void DisableBrakeObjects()
    {
        foreach (GameObject obj in brakeObjects)
        {
            if (obj != null && obj.activeSelf)
            {
                obj.SetActive(false);
            }
        }
    }

    private void EnableBrakeOffObjects()
    {
        foreach (GameObject obj in brakeOffObjects)
        {
            if (obj != null && !obj.activeSelf)
            {
                obj.SetActive(true);
            }
        }
    }

    private void DisableBrakeOffObjects()
    {
        foreach (GameObject obj in brakeOffObjects)
        {
            if (obj != null && obj.activeSelf)
            {
                obj.SetActive(false);
            }
        }
    }

    public float GetCurrentSpeed()
    {
        return currentSpeed;
    }

    public bool IsMovingForward()
    {
        return isMovingForward;
    }

    public bool IsMovingBackward()
    {
        return isMovingBackward;
    }

    public bool IsBraking()
    {
        return isBraking;
    }
}
