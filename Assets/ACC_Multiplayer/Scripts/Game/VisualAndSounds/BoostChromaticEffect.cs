using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

/// <summary>
/// Temporary chromatic aberration burst during boost/nitro activation
/// Attach to GameObject with PostProcessVolume in Track scene
/// Call ActivateBoostEffect() when boost is triggered
/// </summary>
public class BoostChromaticEffect : MonoBehaviour
{
	[Header("Post Process")]
	[Tooltip("PostProcessVolume with Chromatic Aberration effect (auto-finds if empty)")]
	[SerializeField] private PostProcessVolume postProcessVolume;

	[Header("Effect Settings")]
	[SerializeField] private float boostIntensity = 0.5f; // Max intensity during boost
	[SerializeField] private float fadeSpeed = 2f; // How fast effect fades out
	[SerializeField] private bool enableEffect = true;

	[Header("Advanced")]
	[SerializeField] private bool fastMode = true; // Better performance
	[SerializeField] private AnimationCurve fadeOutCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

	private ChromaticAberration chromaticAberration;
	private float currentIntensity = 0f;
	private float fadeTimer = 0f;

	// Singleton for easy access
	public static BoostChromaticEffect instance;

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

		// Get Chromatic Aberration effect
		if (postProcessVolume != null && postProcessVolume.profile != null)
		{
			if (postProcessVolume.profile.TryGetSettings(out chromaticAberration))
			{
				// Enable effect but keep it at 0 initially
				chromaticAberration.enabled.value = true;
				chromaticAberration.intensity.value = 0f;
				
				// Set fast mode for better performance
				if (fastMode)
					chromaticAberration.fastMode.value = true;

#if UNITY_EDITOR
				Debug.Log("[BoostChromaticEffect] Chromatic Aberration initialized");
#endif
			}
			else
			{
#if UNITY_EDITOR
				Debug.LogWarning("[BoostChromaticEffect] Chromatic Aberration not found! Add it: PostProcessVolume → Add override → Unity → Chromatic Aberration");
#endif
			}
		}
		else
		{
#if UNITY_EDITOR
			Debug.LogWarning("[BoostChromaticEffect] PostProcessVolume or Profile not found!");
#endif
		}
	}

	private void Update()
	{
		if (!enableEffect || chromaticAberration == null) return;

		// Fade out effect over time
		if (currentIntensity > 0f)
		{
			fadeTimer += Time.deltaTime * fadeSpeed;
			float curveValue = fadeOutCurve.Evaluate(Mathf.Clamp01(fadeTimer));
			currentIntensity = boostIntensity * curveValue;

			chromaticAberration.intensity.value = currentIntensity;

			// Reset timer when fully faded — disable component so Update stops being called.
			if (currentIntensity <= 0.01f)
			{
				currentIntensity = 0f;
				fadeTimer = 0f;
				enabled = false;
			}
		}
		else
		{
			// Idle — nothing to do this frame, suspend Update calls.
			enabled = false;
		}
	}

	/// <summary>
	/// Activate chromatic aberration burst effect
	/// Call this from NitroBoost or other boost scripts
	/// Example: BoostChromaticEffect.instance.ActivateBoostEffect();
	/// </summary>
	public void ActivateBoostEffect()
	{
		if (!enableEffect || chromaticAberration == null) return;

		currentIntensity = boostIntensity;
		fadeTimer = 0f;
		// Re-enable Update — was disabled when previous effect faded out.
		enabled = true;

#if UNITY_EDITOR
		Debug.Log("[BoostChromaticEffect] Boost effect activated!");
#endif
	}

	/// <summary>
	/// Immediately disable effect
	/// </summary>
	public void DisableEffect()
	{
		if (chromaticAberration != null)
		{
			chromaticAberration.intensity.value = 0f;
			currentIntensity = 0f;
			fadeTimer = 0f;
		}
	}

	/// <summary>
	/// Enable/disable this effect system
	/// </summary>
	public void SetEffectEnabled(bool enabled)
	{
		enableEffect = enabled;
		if (!enabled)
		{
			DisableEffect();
		}
	}

#if UNITY_EDITOR
	private void OnValidate()
	{
		// Ensure sensible values
		boostIntensity = Mathf.Clamp(boostIntensity, 0f, 1f);
		fadeSpeed = Mathf.Max(0.1f, fadeSpeed);
	}
#endif
}
