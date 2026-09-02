using System.Collections;
using UnityEngine;

/// <summary>
/// Dynamically adjusts camera FOV based on car speed.
/// Attach to Main Camera.
/// On nitro activate, call SpeedBasedFOV.instance.ActivateBoost(duration)
/// </summary>
public class SpeedBasedFOV : MonoBehaviour
{
    [Header("FOV Settings")]
    [SerializeField] private float normalFOV = 60f;
    [SerializeField] private float maxSpeedFOV = 80f;
    [SerializeField] private float boostFOV = 90f;
    [SerializeField] private float fovTransitionSpeed = 3f;

    [Header("Speed Reference")]
    [SerializeField] private float maxSpeed = 200f;
    [SerializeField] private float speedThreshold = 50f;

    [Header("Auto-Find Player (Optional)")]
    [SerializeField] private bool autoFindPlayer = true;

    private Camera mainCamera;
    private Rigidbody carRigidbody;
    private CarController trackedCar;
    private float targetFOV;
    private bool isBoostActive = false;
    private const float MaxFovDeltaTime = 0.05f;

    public static SpeedBasedFOV instance { get; private set; }

    private void Awake()
    {
        instance = this;
    }

    private IEnumerator Start()
    {
        mainCamera = GetComponent<Camera>();
        if (mainCamera == null)
            mainCamera = Camera.main;

        if (mainCamera != null)
            normalFOV = mainCamera.fieldOfView;

        // Wait once for player car instead of polling Update every frame.
        if (autoFindPlayer)
        {
            while (carRigidbody == null)
            {
                FindPlayerCar();
                if (carRigidbody == null)
                    yield return null;
            }
        }
    }

    private void FindPlayerCar()
    {
        if (TrySetTrackedCar(GameController.InGameScene ? GameController.PlayerCar : null))
            return;

        CarController[] allCars = FindObjectsOfType<CarController>();

        foreach (var car in allCars)
        {
            if (car == null) continue;
            if (car.GetComponent<UserControl>() != null && TrySetTrackedCar(car))
                return;
        }

        if (Photon.Pun.PhotonNetwork.IsConnected)
        {
            foreach (var car in allCars)
            {
                if (car == null) continue;
                var pv = car.GetComponent<Photon.Pun.PhotonView>();
                bool ownedByLocalPlayer = pv != null
                    && pv.IsMine
                    && pv.Owner == Photon.Pun.PhotonNetwork.LocalPlayer;

                if (ownedByLocalPlayer && TrySetTrackedCar(car))
                    return;
            }
        }

        GameObject playerCar = GameObject.FindGameObjectWithTag("Player");
        if (playerCar != null)
            TrySetTrackedCar(playerCar.GetComponent<CarController>());
    }

    private bool TrySetTrackedCar(CarController car)
    {
        if (car == null) return false;

        Rigidbody rb = car.GetComponent<Rigidbody>();
        if (rb == null) return false;

        trackedCar = car;
        carRigidbody = rb;
        return true;
    }

    private void Update()
    {
        if (mainCamera == null || carRigidbody == null) return;

        if (autoFindPlayer
            && GameController.InGameScene
            && GameController.PlayerCar != null
            && trackedCar != GameController.PlayerCar)
        {
            TrySetTrackedCar(GameController.PlayerCar);
        }

        float currentSpeed = carRigidbody.velocity.magnitude * 3.6f;

        if (isBoostActive)
        {
            targetFOV = boostFOV;
        }
        else if (currentSpeed > speedThreshold)
        {
            float speedPercent = Mathf.Clamp01((currentSpeed - speedThreshold) / (maxSpeed - speedThreshold));
            targetFOV = Mathf.Lerp(normalFOV, maxSpeedFOV, speedPercent);
        }
        else
        {
            targetFOV = normalFOV;
        }

        // Skip the projection-matrix rebuild when nothing has actually changed.
        float currentFOV = mainCamera.fieldOfView;
        float deltaTime = Mathf.Min(Time.deltaTime, MaxFovDeltaTime);
        float fovT = 1f - Mathf.Exp(-fovTransitionSpeed * deltaTime);
        float newFOV = Mathf.Lerp(currentFOV, targetFOV, fovT);
        if (Mathf.Abs(newFOV - currentFOV) > 0.01f)
            mainCamera.fieldOfView = newFOV;
    }

    public void SetCarRigidbody(Rigidbody rb)
    {
        carRigidbody = rb;
        trackedCar = rb != null ? rb.GetComponent<CarController>() : null;
    }

    public void SetCarController(CarController car)
    {
        TrySetTrackedCar(car);
    }

    /// <summary>
    /// Call this when nitro/boost is activated
    /// </summary>
    public void ActivateBoost(float duration = 2f)
    {
        if (!enabled) return;
        isBoostActive = true;
        CancelInvoke(nameof(DeactivateBoost));
        Invoke(nameof(DeactivateBoost), duration);
    }

    public void BoostFOVInstant()
    {
        if (mainCamera != null)
            mainCamera.fieldOfView = boostFOV;
    }

    private void DeactivateBoost()
    {
        isBoostActive = false;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (normalFOV < 30f) normalFOV = 30f;
        if (normalFOV > 90f) normalFOV = 90f;
        if (maxSpeedFOV < normalFOV) maxSpeedFOV = normalFOV + 5f;
        if (boostFOV < maxSpeedFOV) boostFOV = maxSpeedFOV + 5f;
    }
#endif
}
