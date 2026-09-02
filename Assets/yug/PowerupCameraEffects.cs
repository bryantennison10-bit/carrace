using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using System.Collections;

/// <summary>
/// Advanced camera effects for powerups - Motion blur, FOV changes, chromatic aberration
/// Makes powerups feel more impactful like in game "Blur"
/// </summary>
[RequireComponent(typeof(Camera))]
public class PowerupCameraEffects : MonoBehaviour
{
    [Header("Post Process Volume")]
    [SerializeField] private PostProcessVolume postProcessVolume;
    
    [Header("Nitro/Speed Effects")]
    [SerializeField] private bool enableSpeedEffects = true;
    [SerializeField] private float nitroFOVIncrease = 10f; // FOV increases during nitro
    [SerializeField] private float nitroMotionBlurAmount = 0.5f;
    [SerializeField] private float speedEffectTransitionSpeed = 5f;
    
    [Header("Hit/Impact Effects")]
    [SerializeField] private bool enableImpactEffects = true;
    [SerializeField] private float hitChromaticAberration = 0.8f;
    [SerializeField] private float hitChromaticDuration = 0.3f;
    [SerializeField] private AnimationCurve hitChromaticCurve = AnimationCurve.EaseInOut(0, 1, 1, 0);
    [SerializeField] private float hitFOVPunch = -5f; // FOV decreases briefly on hit
    [SerializeField] private float hitFOVPunchDuration = 0.2f;
    
    [Header("Shield Effects")]
    [SerializeField] private bool enableShieldEffects = true;
    [SerializeField] private float shieldLensDistortion = 0.3f;
    
    [Header("Camera Shake")]
    [SerializeField] private bool enableEnhancedShake = true;
    [SerializeField] private float baseShakeIntensity = 0.3f;
    [SerializeField] private float baseShakeDuration = 0.2f;
    
    [Header("Mobile Optimization")]
    [SerializeField] private bool disableEffectsOnMobile = false;
    [SerializeField] private bool mobileReduceQuality = true;
    [Tooltip("Disable expensive effects: Chromatic Aberration, Lens Distortion")]
    [SerializeField] private bool mobileDisableExpensiveEffects = true;
    [Tooltip("Reduce motion blur intensity by 50% on mobile")]
    [SerializeField] private float mobileMotionBlurMultiplier = 0.5f;
    
    private Camera mainCamera;
    private float baseFOV;
    private float targetFOV;
    private bool isSpeedBoostActive = false;
    private bool enableChromaticAberration = true;
    private bool enableLensDistortion = true;
    private float motionBlurIntensity = 1f;
    
    // Post-process effects
    private MotionBlur motionBlur;
    private ChromaticAberration chromaticAberration;
    private LensDistortion lensDistortion;
    
    private Coroutine currentChromaticCoroutine;
    private Coroutine currentFOVPunchCoroutine;
    private Coroutine pulseLensCoroutine;
    private Coroutine shakeCoroutine;

    // Cached at Awake — shake always relative to this so overlapping shakes don't drift.
    private Vector3 cachedRestLocalPos;

    void Awake()
    {
        mainCamera = GetComponent<Camera>();
        baseFOV = mainCamera.fieldOfView;
        targetFOV = baseFOV;
        cachedRestLocalPos = transform.localPosition;
        
        // Mobile optimization
#if UNITY_ANDROID || UNITY_IOS
        if (disableEffectsOnMobile)
        {
            enabled = false;
#if UNITY_EDITOR
            Debug.Log("[PowerupCameraEffects] Disabled on mobile for performance");
#endif
            return;
        }
        
        if (mobileReduceQuality)
        {
            if (mobileDisableExpensiveEffects)
            {
                enableChromaticAberration = false;
                enableLensDistortion = false;
#if UNITY_EDITOR
                Debug.Log("[PowerupCameraEffects] Disabled expensive effects on mobile");
#endif
            }
            motionBlurIntensity = mobileMotionBlurMultiplier;
#if UNITY_EDITOR
            Debug.Log("[PowerupCameraEffects] Reduced effect quality for mobile");
#endif
        }
#endif
        
        // Get or create post-process volume
        if (postProcessVolume == null)
        {
            postProcessVolume = GetComponent<PostProcessVolume>();
        }
        
        if (postProcessVolume == null)
        {
#if UNITY_EDITOR
            Debug.LogWarning("PowerupCameraEffects: No PostProcessVolume found! Creating one with default profile.");
#endif
            postProcessVolume = gameObject.AddComponent<PostProcessVolume>();
            postProcessVolume.isGlobal = true;
            postProcessVolume.weight = 1f;
        }
        
        // Get post-process effects
        if (postProcessVolume != null && postProcessVolume.profile != null)
        {
            postProcessVolume.profile.TryGetSettings(out motionBlur);
            postProcessVolume.profile.TryGetSettings(out chromaticAberration);
            postProcessVolume.profile.TryGetSettings(out lensDistortion);
            
            // Initialize effects as disabled
            if (motionBlur != null)
            {
                motionBlur.enabled.Override(false);
                motionBlur.shutterAngle.Override(0f);
            }
            
            if (chromaticAberration != null)
            {
                chromaticAberration.enabled.Override(false);
                chromaticAberration.intensity.Override(0f);
            }
            
            if (lensDistortion != null)
            {
                lensDistortion.enabled.Override(false);
                lensDistortion.intensity.Override(0f);
            }
            
#if UNITY_EDITOR
            Debug.Log("✅ PowerupCameraEffects initialized successfully!");
#endif
        }
        else
        {
#if UNITY_EDITOR
            Debug.LogWarning("⚠️ PowerupCameraEffects: PostProcess profile missing! Effects will be disabled.");
#endif
        }
    }

    private Coroutine fovLerpCoroutine;
    
    /// <summary>
    /// Smoothly lerp FOV to target value
    /// </summary>
    private IEnumerator LerpFOV(float target)
    {
        float startFOV = mainCamera.fieldOfView;
        float elapsed = 0f;
        float duration = 0.3f;
        
        while (elapsed < duration)
        {
            mainCamera.fieldOfView = Mathf.Lerp(startFOV, target, elapsed / duration);
            elapsed += Time.deltaTime;
            yield return null;
        }
        
        mainCamera.fieldOfView = target;
    }
    
    /// <summary>
    /// Update target FOV and start lerping
    /// </summary>
    private void SetTargetFOV(float target)
    {
        targetFOV = target;
        if (fovLerpCoroutine != null) StopCoroutine(fovLerpCoroutine);
        fovLerpCoroutine = StartCoroutine(LerpFOV(target));
    }

    #region Speed/Nitro Effects

    /// <summary>
    /// Activate speed boost effects (FOV increase, motion blur)
    /// </summary>
    public void ActivateSpeedBoost()
    {
        if (!enableSpeedEffects) return;
        
        isSpeedBoostActive = true;
        // FOV is now handled by SpeedBasedFOV.cs
        
        // Enable motion blur
        if (motionBlur != null)
        {
            motionBlur.enabled.Override(true);
            motionBlur.shutterAngle.Override(nitroMotionBlurAmount * motionBlurIntensity * 360f);
        }
        
#if UNITY_EDITOR
        Debug.Log("🚀 Speed boost camera effects activated!");
#endif
    }

    /// <summary>
    /// Deactivate speed boost effects
    /// </summary>
    public void DeactivateSpeedBoost()
    {
        if (!enableSpeedEffects) return;
        
        isSpeedBoostActive = false;
        // FOV is now handled by SpeedBasedFOV.cs
        
        // Disable motion blur
        if (motionBlur != null)
        {
            StartCoroutine(FadeOutMotionBlur());
        }
        
#if UNITY_EDITOR
        Debug.Log("🛑 Speed boost camera effects deactivated!");
#endif
    }

    private IEnumerator FadeOutMotionBlur()
    {
        if (motionBlur == null) yield break;
        
        float startAngle = motionBlur.shutterAngle.value;
        float elapsed = 0f;
        float duration = 0.5f;
        
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            motionBlur.shutterAngle.Override(Mathf.Lerp(startAngle, 0f, t));
            yield return null;
        }
        
        motionBlur.shutterAngle.Override(0f);
        motionBlur.enabled.Override(false);
    }

    #endregion

    #region Hit/Impact Effects

    /// <summary>
    /// Trigger hit impact effects (chromatic aberration, FOV punch, shake)
    /// </summary>
    public void TriggerHitEffect()
    {
        if (!enableImpactEffects) return;
        
        // Chromatic aberration flash (skip if disabled on mobile)
        if (chromaticAberration != null && enableChromaticAberration)
        {
            if (currentChromaticCoroutine != null)
            {
                StopCoroutine(currentChromaticCoroutine);
            }
            currentChromaticCoroutine = StartCoroutine(ChromaticAberrationFlash());
        }
        
        // FOV punch (brief zoom out)
        if (currentFOVPunchCoroutine != null)
        {
            StopCoroutine(currentFOVPunchCoroutine);
        }
        currentFOVPunchCoroutine = StartCoroutine(FOVPunch());
        
        // Camera shake — restart cleanly if a previous one is still running.
        if (enableEnhancedShake)
        {
            if (shakeCoroutine != null) StopCoroutine(shakeCoroutine);
            shakeCoroutine = StartCoroutine(CameraShake(baseShakeIntensity, baseShakeDuration));
        }
        
#if UNITY_EDITOR
        Debug.Log("💥 Hit camera effects triggered!");
#endif
    }

    private IEnumerator ChromaticAberrationFlash()
    {
        if (chromaticAberration == null) yield break;
        
        chromaticAberration.enabled.Override(true);
        
        float elapsed = 0f;
        
        while (elapsed < hitChromaticDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / hitChromaticDuration;
            float intensity = hitChromaticAberration * hitChromaticCurve.Evaluate(t);
            chromaticAberration.intensity.Override(intensity);
            yield return null;
        }
        
        chromaticAberration.intensity.Override(0f);
        chromaticAberration.enabled.Override(false);
    }

    private IEnumerator FOVPunch()
    {
        // FOV is now handled exclusively by SpeedBasedFOV.cs
        yield break;
    }

    private IEnumerator CameraShake(float intensity, float duration)
    {
        // Always shake relative to the cached rest position so overlapping shakes don't drift.
        Vector3 origin = cachedRestLocalPos;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float dampening = 1f - (elapsed / duration);
            float x = Random.Range(-1f, 1f) * intensity * dampening;
            float y = Random.Range(-1f, 1f) * intensity * dampening;

            transform.localPosition = origin + new Vector3(x, y, 0);

            yield return null;
        }

        transform.localPosition = origin;
        shakeCoroutine = null;
    }

    #endregion

    #region Shield Effects

    /// <summary>
    /// Activate shield visual effect (lens distortion)
    /// </summary>
    public void ActivateShieldEffect()
    {
        if (!enableShieldEffects || lensDistortion == null) return;

        lensDistortion.enabled.Override(true);

        // Restart cleanly so a stale pulse doesn't keep running.
        if (pulseLensCoroutine != null) StopCoroutine(pulseLensCoroutine);
        pulseLensCoroutine = StartCoroutine(PulseLensDistortion());

#if UNITY_EDITOR
        Debug.Log("🛡️ Shield camera effect activated!");
#endif
    }

    /// <summary>
    /// Deactivate shield visual effect
    /// </summary>
    public void DeactivateShieldEffect()
    {
        if (!enableShieldEffects || lensDistortion == null) return;

        // Stop ONLY the shield pulse — never StopAllCoroutines() (it killed shake/chromatic too).
        if (pulseLensCoroutine != null)
        {
            StopCoroutine(pulseLensCoroutine);
            pulseLensCoroutine = null;
        }
        lensDistortion.intensity.Override(0f);
        lensDistortion.enabled.Override(false);

#if UNITY_EDITOR
        Debug.Log("🛡️ Shield camera effect deactivated!");
#endif
    }

    private void OnDisable()
    {
        // Safety: kill the unbounded pulse if the component is disabled (scene unload, car destroyed, etc.)
        if (pulseLensCoroutine != null)
        {
            StopCoroutine(pulseLensCoroutine);
            pulseLensCoroutine = null;
        }
        if (lensDistortion != null)
        {
            lensDistortion.intensity.Override(0f);
            lensDistortion.enabled.Override(false);
        }
        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
            shakeCoroutine = null;
            transform.localPosition = cachedRestLocalPos;
        }
    }

    private IEnumerator PulseLensDistortion()
    {
        // Loop only while the component owns the coroutine. OnDisable clears the handle.
        while (lensDistortion != null && pulseLensCoroutine != null)
        {
            float pulse = Mathf.PingPong(Time.time * 2f, 1f);
            lensDistortion.intensity.Override(shieldLensDistortion * pulse * 0.5f);
            yield return null;
        }
    }

    #endregion

    #region Public Helpers

    /// <summary>
    /// Set custom FOV temporarily
    /// </summary>
    public void SetTemporaryFOV(float fov, float duration)
    {
        StartCoroutine(TemporaryFOVChange(fov, duration));
    }

    private IEnumerator TemporaryFOVChange(float fov, float duration)
    {
        float originalTarget = targetFOV;
        targetFOV = fov;
        
        yield return new WaitForSeconds(duration);
        
        targetFOV = originalTarget;
    }

    /// <summary>
    /// Reset all effects to default
    /// </summary>
    public void ResetAllEffects()
    {
        StopAllCoroutines();
        
        targetFOV = baseFOV;
        mainCamera.fieldOfView = baseFOV;
        
        if (motionBlur != null)
        {
            motionBlur.enabled.Override(false);
            motionBlur.shutterAngle.Override(0f);
        }
        
        if (chromaticAberration != null)
        {
            chromaticAberration.enabled.Override(false);
            chromaticAberration.intensity.Override(0f);
        }
        
        if (lensDistortion != null)
        {
            lensDistortion.enabled.Override(false);
            lensDistortion.intensity.Override(0f);
        }
    }

    #endregion
}
