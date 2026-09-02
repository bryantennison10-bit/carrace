using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using System.Collections;

/// <summary>
/// Controls Post-Process effects based on quality settings.
/// Attach this to the GameObject that has PostProcessVolume in the Track scene.
///
/// isWindows = true  → All effects always ON; only parameter values change per quality level.
/// isWindows = false → Mobile mode; heavy effects disabled on Low quality.
/// </summary>
public class PostProcessQualityController : MonoBehaviour
{
	[Header("Post Process Volume")]
	[SerializeField] private PostProcessVolume postProcessVolume;

	[Header("Platform")]
	[Tooltip("Auto-overridden at runtime by Application.isMobilePlatform. Inspector value is ignored in builds — kept only as a manual editor override (see useEditorOverride below).")]
	[SerializeField] private bool isWindows = false;
	[Tooltip("If true the inspector value above is honored even at runtime. Leave OFF for normal cross-platform behavior.")]
	[SerializeField] private bool useEditorOverride = false;

	[Header("Special Scene Settings")]
	[Tooltip("Scene names where Auto Exposure should be ON at high quality settings (e.g., 'MainMenu', 'Garage'). Enter scene names separated by commas if multiple.")]
	[SerializeField] private string sceneWithAutoExposureOn = "Garage";

	// Effect references
	private ColorGrading            colorGrading;
	private Vignette                vignette;
	private Bloom                   bloom;
	private ScreenSpaceReflections  screenSpaceReflections;
	private AmbientOcclusion        ambientOcclusion;
	private MotionBlur              motionBlur;
	private ChromaticAberration     chromaticAberration;
	private Grain                   grain;
	private AutoExposure            autoExposure;

	private void Start()
	{
		// Auto-resolve platform unless designer wants to force the inspector value.
		// Android + iOS = mobile (heavy effects gated). Windows + Mac + Linux = desktop (full effects).
		if (!useEditorOverride)
			isWindows = !Application.isMobilePlatform;

		if (postProcessVolume == null)
			postProcessVolume = GetComponent<PostProcessVolume>();

		if (postProcessVolume == null)
			postProcessVolume = FindObjectOfType<PostProcessVolume>();

		if (postProcessVolume != null && postProcessVolume.profile != null)
		{
			// Instance copy — never mutate the shared profile asset
			postProcessVolume.profile = Instantiate(postProcessVolume.profile);

			postProcessVolume.profile.TryGetSettings(out colorGrading);
			postProcessVolume.profile.TryGetSettings(out vignette);
			postProcessVolume.profile.TryGetSettings(out bloom);
			postProcessVolume.profile.TryGetSettings(out screenSpaceReflections);
			postProcessVolume.profile.TryGetSettings(out ambientOcclusion);
			postProcessVolume.profile.TryGetSettings(out motionBlur);
			postProcessVolume.profile.TryGetSettings(out chromaticAberration);
			postProcessVolume.profile.TryGetSettings(out grain);
			postProcessVolume.profile.TryGetSettings(out autoExposure);

			// Single source of truth. GameOptions is the canonical setter; QualitySettingsManager fires
			// its own event but we don't subscribe — that prevented the double-apply on every change.
			GameOptions.OnQualityChanged            += OnGameOptionsQualityChanged;

			ApplyPostProcessQuality(QualitySettingsManager.GetCurrentQualityLevel());
		}
		else
		{
			Debug.LogWarning("[PostProcessQualityController] PostProcessVolume or Profile not found!");
		}
	}

	private void OnDestroy()
	{
		GameOptions.OnQualityChanged -= OnGameOptionsQualityChanged;
	}

	private void OnGameOptionsQualityChanged()
	{
		ApplyPostProcessQuality(QualitySettingsManager.GetCurrentQualityLevel());
	}

	private void ApplyPostProcessQuality(int qualityLevel)
	{
		EnsureCameraSupportsBloom();

		string currentSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
		bool isSpecialScene = IsSpecialScene(currentSceneName);

		// 3-tier mapping: 0=Low, 1=Medium, 2=Ultra.
		// Frame-rate cap comes from GameOptions.GetTargetFrameRate — the single source of truth.
		// Mobile Medium/Ultra are capped at 60 (NOT panel Hz): sustained 90/120/144 FPS 3D
		// rendering overheats phones and thermally throttles, ending up slower than a steady 60.
		Application.targetFrameRate = GameOptions.GetTargetFrameRate(qualityLevel);

		if (qualityLevel <= 0)
		{
			ApplyLowQualityEffects();
		}
		else if (qualityLevel >= 2)
		{
			if (isSpecialScene)
				ApplyUltraQualityEffectsWithAutoExposure();
			else
				ApplyUltraQualityEffects();
		}
		else
		{
			if (isSpecialScene)
				ApplyHighQualityEffectsWithAutoExposure();
			else
				ApplyHighQualityEffects();
		}
	}

	private bool IsSpecialScene(string sceneName)
	{
		if (string.IsNullOrEmpty(sceneWithAutoExposureOn))
			return false;

		// Split by comma and check if current scene matches any
		string[] sceneNames = sceneWithAutoExposureOn.Split(',');
		foreach (string scene in sceneNames)
		{
			string trimmedScene = scene.Trim();
			if (sceneName == trimmedScene || sceneName.Contains(trimmedScene))
				return true;
		}
		return false;
	}

	// -----------------------------------------------------------------------
	// LOW QUALITY
	// Windows : All effects ON, lighter values
	// Mobile  : Heavy effects disabled to save performance
	// -----------------------------------------------------------------------
	private void ApplyLowQualityEffects()
	{
		// --- Color Grading (SAME for both) ---
		if (colorGrading != null)
		{
			colorGrading.active = true;
			colorGrading.gradingMode.value  = GradingMode.LowDefinitionRange;  // Low Definition Range
			colorGrading.tonemapper.value   = isWindows ? Tonemapper.Neutral : Tonemapper.Neutral;  // Neutral for mobile (lighter)
			colorGrading.temperature.value  = 0f;
			colorGrading.postExposure.value = 0.1f;
			colorGrading.contrast.value     = 15f;     // Low definition range
			colorGrading.saturation.value   = 10f;
		}

		// --- Vignette (Mobile: lighter) ---
		if (vignette != null)
		{
			vignette.active            = true;
			vignette.intensity.value   = isWindows ? 0.25f : 0.15f;  // Mobile: lighter
			vignette.smoothness.value  = 0.5f;
		}

		// --- Bloom (ON for both, lighter on mobile) ---
		if (bloom != null)
		{
			bloom.active          = true;
			bloom.fastMode.value  = true;
			bloom.intensity.value = isWindows ? 0.4f : 0.2f;
			bloom.threshold.value = isWindows ? 1.2f : 1.5f;
			bloom.softKnee.value  = 0.5f;
		}

		// --- Screen Space Reflections (OFF) ---
		if (screenSpaceReflections != null)
			screenSpaceReflections.active = false;

		// --- Ambient Occlusion (OFF on Mobile) ---
		if (ambientOcclusion != null)
			ambientOcclusion.active = false;

		// --- Motion Blur (OFF) ---
		if (motionBlur != null)
			motionBlur.active = false;

		// --- Chromatic Aberration (OFF on Mobile) ---
		if (chromaticAberration != null)
			chromaticAberration.active = false;

		// --- Grain (OFF — film noise unwanted in racing game) ---
		if (grain != null)
			grain.active = false;

		// --- Auto Exposure (OFF — causes brightness flicker in tunnels/shadows) ---
		if (autoExposure != null)
			autoExposure.active = false;
	}

	// -----------------------------------------------------------------------
	// HIGH QUALITY
	// Windows : All effects ON with full/rich values
	// Mobile  : Selective effects ON but optimized for mobile GPU
	// -----------------------------------------------------------------------
	private void ApplyHighQualityEffects()
	{
		// --- Color Grading (SAME for both) ---
		if (colorGrading != null)
		{
			colorGrading.active = true;
			colorGrading.gradingMode.value  = GradingMode.HighDefinitionRange;  // High Definition Range
			colorGrading.tonemapper.value   = isWindows ? Tonemapper.ACES : Tonemapper.Neutral;  // ACES for Windows, Neutral for mobile
			colorGrading.temperature.value  = 5f;      // warm but not too hot
			colorGrading.postExposure.value = 0.05f;   // barely boosted — stops the bright/washed look
			colorGrading.contrast.value     = 45f;     // High definition range
			colorGrading.saturation.value   = 10f;     // rich colours, not oversaturated
		}

		// --- Vignette (Mobile: lighter) ---
		if (vignette != null)
		{
			vignette.active            = true;
			vignette.intensity.value   = isWindows ? 0.38f : 0.22f;  // Mobile: lighter
			vignette.smoothness.value  = 0.4f;
		}

		// --- Bloom (Mobile: reduced) ---
		if (bloom != null)
		{
			bloom.active              = true;
			bloom.fastMode.value      = true;  // Always fast mode for performance
			bloom.intensity.value     = 0.3f;
			bloom.threshold.value     = isWindows ? 0.95f : 1.05f;
			bloom.softKnee.value      = 0.65f;
		}

		// --- Screen Space Reflections: OFF on Medium — too heavy even on PC. Reserved for Ultra.
		if (screenSpaceReflections != null)
			screenSpaceReflections.active = false;

		// --- Ambient Occlusion (OFF on Medium — Ultra-only) ---
		if (ambientOcclusion != null)
			ambientOcclusion.active = false;

		// --- Motion Blur: ON for Windows Medium, light samples for laptop / iGPU friendliness ---
		if (motionBlur != null)
		{
			motionBlur.active = isWindows;
			if (isWindows)
			{
				motionBlur.shutterAngle.value = 135f;
				motionBlur.sampleCount.value  = 4; // was 8 — halve the cost
			}
		}

		// --- Chromatic Aberration: OFF everywhere — was causing scene-load lighting lag.
		if (chromaticAberration != null)
			chromaticAberration.active = false;

		// --- Grain (OFF — film noise unwanted in racing game) ---
		if (grain != null)
			grain.active = false;

		// --- Auto Exposure (OFF — causes brightness flicker in tunnels/shadows) ---
		if (autoExposure != null)
			autoExposure.active = false;
	}

	// -----------------------------------------------------------------------
	// GARAGE HIGH QUALITY (Auto Exposure ON)
	// -----------------------------------------------------------------------
	private void ApplyHighQualityEffectsWithAutoExposure()
	{
		ApplyHighQualityEffects();

		// --- Auto Exposure ON for configured scenes ---
		if (autoExposure != null)
			autoExposure.active = true;
	}

	// -----------------------------------------------------------------------
	// ULTRA QUALITY (Top-tier flagship phones / Desktop premium)
	//
	// Mobile Ultra: heavy effects ON but tuned (no SSR — TBR-GPUs hate it).
	//               AO + MotionBlur + ChromaticAberration enabled.
	// Windows Ultra: every effect ON at full quality including SSR.
	// -----------------------------------------------------------------------
	private void ApplyUltraQualityEffects()
	{
		// --- Color Grading: HDR + ACES on Windows, HDR + Neutral on mobile flagship ---
		if (colorGrading != null)
		{
			colorGrading.active             = true;
			colorGrading.gradingMode.value  = GradingMode.HighDefinitionRange;
			colorGrading.tonemapper.value   = isWindows ? Tonemapper.ACES : Tonemapper.Neutral;
			colorGrading.temperature.value  = 5f;
			colorGrading.postExposure.value = 0.05f;
			colorGrading.contrast.value     = 50f;
			colorGrading.saturation.value   = 12f;
		}

		// --- Vignette ---
		if (vignette != null)
		{
			vignette.active           = true;
			vignette.intensity.value  = isWindows ? 0.42f : 0.3f;
			vignette.smoothness.value = 0.4f;
		}

		// --- Bloom: richer than High; mobile uses fastMode ---
		if (bloom != null)
		{
			bloom.active           = true;
			bloom.fastMode.value   = !isWindows;
			bloom.intensity.value  = 0.3f;
			bloom.threshold.value  = isWindows ? 0.75f : 0.9f;
			bloom.softKnee.value   = 0.75f;
		}

		// --- Screen Space Reflections: Windows only (TBR phones suffer) ---
		if (screenSpaceReflections != null)
			screenSpaceReflections.active = isWindows;

		// --- Ambient Occlusion: OFF everywhere — was hammering scene-load lighting on
		//     all quality tiers / all platforms. Speed feel doesn't need it in racing.
		if (ambientOcclusion != null)
			ambientOcclusion.active = false;

		// --- Motion Blur: stays ON for Windows Ultra (cinematic feel). Mobile OFF.
		//     Sample count 6 so laptop iGPU / older dGPU still hold framerate.
		if (motionBlur != null)
		{
			motionBlur.active = isWindows;
			if (isWindows)
			{
				motionBlur.shutterAngle.value = 180f;
				motionBlur.sampleCount.value  = 6;
			}
		}

		// --- Chromatic Aberration: OFF everywhere — was causing scene-load lighting lag.
		if (chromaticAberration != null)
			chromaticAberration.active = false;

		// --- Grain: stays off in racing ---
		if (grain != null)
			grain.active = false;

		// --- Auto Exposure: off (race scenes) — flicker risk in tunnels ---
		if (autoExposure != null)
			autoExposure.active = false;
	}

	// -----------------------------------------------------------------------
	// GARAGE ULTRA QUALITY (Auto Exposure ON)
	// -----------------------------------------------------------------------
	private void ApplyUltraQualityEffectsWithAutoExposure()
	{
		ApplyUltraQualityEffects();

		// --- Auto Exposure ON for configured scenes ---
		if (autoExposure != null)
			autoExposure.active = true;
	}

	private void EnsureCameraSupportsBloom()
	{
		Camera mainCamera = Camera.main;
		if (mainCamera == null)
		{
			GameObject mainCameraObject = GameObject.FindGameObjectWithTag("MainCamera");
			if (mainCameraObject != null)
				mainCamera = mainCameraObject.GetComponent<Camera>();
		}

		if (mainCamera == null)
			return;

		mainCamera.allowHDR = true;

		PostProcessLayer postProcessLayer = mainCamera.GetComponent<PostProcessLayer>();
		if (postProcessLayer != null)
			postProcessLayer.enabled = true;
	}
}
