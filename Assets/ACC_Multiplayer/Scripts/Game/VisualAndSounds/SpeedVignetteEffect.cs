using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

/// <summary>
/// Dynamic vignette intensity based on car speed (tunnel vision effect)
/// Attach to GameObject with PostProcessVolume in Track scene
/// Setup: Assign PostProcessVolume and car Rigidbody
/// </summary>
public class SpeedVignetteEffect : MonoBehaviour
{
	[Header("Post Process")]
	[Tooltip("PostProcessVolume with Vignette effect (auto-finds if empty)")]
	[SerializeField] private PostProcessVolume postProcessVolume;

	[Header("Speed Settings")]
	[Tooltip("Player car's Rigidbody (auto-finds if empty)")]
	[SerializeField] private Rigidbody carRigidbody;
	[SerializeField] private float minSpeed = 100f; // Speed when vignette starts increasing
	[SerializeField] private float maxSpeed = 200f; // Speed for max vignette

	[Header("Vignette Settings")]
	[SerializeField] private float normalIntensity = 0.3f; // Low/no speed intensity
	[SerializeField] private float maxIntensity = 0.5f; // High speed intensity
	[SerializeField] private float transitionSpeed = 3f;

	[Header("Boost Settings")]
	[SerializeField] private float boostIntensityBonus = 0.15f; // Extra vignette during boost
	[SerializeField] private bool enableBoostEffect = true;

	private Vignette vignette;
	private bool isBoostActive = false;
	private float currentBoostIntensity = 0f;

	// Singleton for easy access
	public static SpeedVignetteEffect instance;

	private void Awake()
	{
		if (instance == null)
			instance = this;
	}

	private void Start()
	{
		// Auto-find PostProcessVolume
		if (postProcessVolume == null)
		{
			postProcessVolume = GetComponent<PostProcessVolume>();
			if (postProcessVolume == null)
				postProcessVolume = FindObjectOfType<PostProcessVolume>();
		}

		// Get Vignette effect
		if (postProcessVolume != null && postProcessVolume.profile != null)
		{
			if (postProcessVolume.profile.TryGetSettings(out vignette))
			{
				// Ensure vignette is enabled
				vignette.enabled.value = true;
				vignette.intensity.value = normalIntensity;
#if UNITY_EDITOR
				Debug.Log("[SpeedVignetteEffect] Vignette effect initialized");
#endif
			}
			else
			{
#if UNITY_EDITOR
				Debug.LogWarning("[SpeedVignetteEffect] Vignette not found in PostProcessVolume profile! Add it: Add override → Unity → Vignette");
#endif
			}
		}
		else
		{
#if UNITY_EDITOR
			Debug.LogWarning("[SpeedVignetteEffect] PostProcessVolume or Profile not found!");
#endif
		}

		// Auto-find player car
		if (carRigidbody == null)
		{
			AutoFindPlayerCar();
		}
	}

	private void Update()
	{
		if (vignette == null) { enabled = false; return; }
		if (carRigidbody == null) return;

		// Calculate speed
		float currentSpeed = carRigidbody.velocity.magnitude * 3.6f; // m/s to km/h

		// Calculate base target intensity from speed
		float targetIntensity = normalIntensity;
		if (currentSpeed > minSpeed)
		{
			float speedPercent = (currentSpeed - minSpeed) / (maxSpeed - minSpeed);
			targetIntensity = Mathf.Lerp(normalIntensity, maxIntensity, Mathf.Clamp01(speedPercent));
		}

		// Add boost intensity bonus
		if (enableBoostEffect && isBoostActive)
		{
			// Fade out boost intensity
			currentBoostIntensity = Mathf.Lerp(currentBoostIntensity, 0f, Time.deltaTime * 2f);
			targetIntensity += currentBoostIntensity;
			// Deactivate once the extra intensity is negligible
			if (currentBoostIntensity < 0.001f)
			{
				currentBoostIntensity = 0f;
				isBoostActive = false;
			}
		}

		// Skip the post-process override write when intensity already matches target.
		float currentVal = vignette.intensity.value;
		float newVal = Mathf.Lerp(currentVal, targetIntensity, Time.deltaTime * transitionSpeed);
		if (Mathf.Abs(newVal - currentVal) > 0.001f)
			vignette.intensity.value = newVal;
	}

	/// <summary>
	/// Call this when boost/nitro is activated for extra vignette pulse
	/// Example: SpeedVignetteEffect.instance.ActivateBoostVignette();
	/// </summary>
	public void ActivateBoostVignette()
	{
		if (enableBoostEffect)
		{
			isBoostActive = true;
			currentBoostIntensity = boostIntensityBonus;
		}
	}

	/// <summary>
	/// Auto-find player car in scene
	/// </summary>
	private void AutoFindPlayerCar()
	{
		// Try finding by tag
		GameObject playerCar = GameObject.FindGameObjectWithTag("Player");
		if (playerCar != null)
		{
			carRigidbody = playerCar.GetComponent<Rigidbody>();
			if (carRigidbody != null)
			{
#if UNITY_EDITOR
				Debug.Log($"[SpeedVignetteEffect] Auto-found player car: {playerCar.name}");
#endif
				return;
			}
		}

		// Fallback: Find CarController with local player
		CarController[] allCars = FindObjectsOfType<CarController>();
		foreach (var car in allCars)
		{
			var photonView = car.GetComponent<Photon.Pun.PhotonView>();
			if (photonView != null && photonView.IsMine)
			{
				carRigidbody = car.GetComponent<Rigidbody>();
#if UNITY_EDITOR
				Debug.Log($"[SpeedVignetteEffect] Auto-found local player car: {car.name}");
#endif
				return;
			}
		}

		// If multiplayer not active, just take first car
		if (allCars.Length > 0)
		{
			carRigidbody = allCars[0].GetComponent<Rigidbody>();
#if UNITY_EDITOR
			Debug.Log($"[SpeedVignetteEffect] Using first car found: {allCars[0].name}");
#endif
		}
		else
		{
#if UNITY_EDITOR
			Debug.LogWarning("[SpeedVignetteEffect] No player car found! Assign manually in Inspector.");
#endif
		}
	}

	/// <summary>
	/// Manually assign car rigidbody at runtime
	/// </summary>
	public void SetCarRigidbody(Rigidbody rb)
	{
		carRigidbody = rb;
	}
}
