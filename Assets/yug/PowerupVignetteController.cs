using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using System.Collections;

[System.Serializable]
public class PowerupVignetteSettings
{
    public Color color = Color.white;
    [Range(0f, 1f)]
    public float intensity = 0.4f;
    public float duration = 2f;
}

public class PowerupVignetteController : MonoBehaviour
{
    [Header("Global Volume Reference")]
    public PostProcessVolume globalVolume;

    [Header("Powerup Effects")]
    public PowerupVignetteSettings nitro;
    public PowerupVignetteSettings barge;
    public PowerupVignetteSettings shield;
    public PowerupVignetteSettings tripleMissile;
    public PowerupVignetteSettings mine;
    public PowerupVignetteSettings shunt;
    public PowerupVignetteSettings thunder;
    public PowerupVignetteSettings hit;

    [Header("General Settings")]
    public Color normalColor = Color.black;
    [Range(0f, 1f)]
    public float normalIntensity = 0.2f;
    public float transitionDuration = 0.5f;

    [Header("Testing (Inspector Test Buttons)")]
    public bool testNitro;
    public bool testBarge;
    public bool testShield;
    public bool testTripleMissile;
    public bool testMine;
    public bool testShunt;
    public bool testThunder;
    public bool testHit;

    private Vignette vignette;
    private Coroutine currentColorCoroutine;

    void Awake()
    {
        // Default values set karo agar inspector me set nahi kiye
        if (nitro == null) nitro = new PowerupVignetteSettings { color = Color.green, intensity = 0.5f, duration = 2f };
        if (barge == null) barge = new PowerupVignetteSettings { color = Color.yellow, intensity = 0.4f, duration = 1.5f };
        if (shield == null) shield = new PowerupVignetteSettings { color = Color.cyan, intensity = 0.35f, duration = 3f };
        if (tripleMissile == null) tripleMissile = new PowerupVignetteSettings { color = new Color(1f, 0.5f, 0f), intensity = 0.45f, duration = 1.5f };
        if (mine == null) mine = new PowerupVignetteSettings { color = new Color(0.5f, 0f, 1f), intensity = 0.4f, duration = 1f };
        if (shunt == null) shunt = new PowerupVignetteSettings { color = Color.red, intensity = 0.5f, duration = 1.2f };
        if (thunder == null) thunder = new PowerupVignetteSettings { color = new Color(1f, 1f, 0.3f), intensity = 0.5f, duration = 1f }; // Yellow-white
        if (hit == null) hit = new PowerupVignetteSettings { color = Color.red, intensity = 0.6f, duration = 0.8f };
    }

    void Start()
    {
        // Agar inspector me global volume assign nahi kiya to khud se dhundo
        if (globalVolume == null)
        {
            globalVolume = GetComponent<PostProcessVolume>();
        }

        if (globalVolume == null)
        {
            Debug.LogError("❌ Post Process Volume nahi mila! Script ko Global Volume object par attach karo.");
            return;
        }

#if UNITY_EDITOR
        Debug.Log("✅ Post Process Volume mil gaya!");
#endif

        // Vignette effect ko global volume se nikalo
        if (globalVolume.profile != null && globalVolume.profile.TryGetSettings<Vignette>(out vignette))
        {
            vignette.enabled.Override(true);
            vignette.color.Override(normalColor);
            vignette.intensity.Override(normalIntensity);
            
#if UNITY_EDITOR
            Debug.Log($"✅ Vignette initialized! Color: {vignette.color.value}, Intensity: {vignette.intensity.value}");
#endif
        }
        else
        {
            Debug.LogError("❌ Vignette effect nahi mila Post Process Profile me! Profile me Vignette effect add karo.");
        }
    }

#if UNITY_EDITOR
    // Test functionality - only runs in Unity Editor, not in builds
    void Update()
    {
        // Inspector testing ke liye
        if (testNitro) { testNitro = false; ActivateNitroEffect(); }
        if (testBarge) { testBarge = false; ActivateBargeEffect(); }
        if (testShield) { testShield = false; ActivateShieldEffect(); }
        if (testTripleMissile) { testTripleMissile = false; ActivateTripleMissileEffect(); }
        if (testMine) { testMine = false; ActivateMineEffect(); }
        if (testShunt) { testShunt = false; ActivateShuntEffect(); }
        if (testThunder) { testThunder = false; ActivateThunderEffect(); }
        if (testHit) { testHit = false; ActivateHitEffect(); }
    }
#endif

    // Nitro powerup ke liye
    public void ActivateNitroEffect()
    {
        ChangeVignetteColor(nitro);
    }

    // Barge powerup ke liye
    public void ActivateBargeEffect()
    {
        ChangeVignetteColor(barge);
    }

    // Shield powerup ke liye
    public void ActivateShieldEffect()
    {
        ChangeVignetteColor(shield);
    }

    // Triple Missile powerup ke liye
    public void ActivateTripleMissileEffect()
    {
        ChangeVignetteColor(tripleMissile);
    }

    // Mine powerup ke liye
    public void ActivateMineEffect()
    {
        ChangeVignetteColor(mine);
    }

    // Shunt powerup ke liye
    public void ActivateShuntEffect()
    {
        ChangeVignetteColor(shunt);
    }

    // Thunder powerup ke liye
    public void ActivateThunderEffect()
    {
        ChangeVignetteColor(thunder);
    }

    // Hit/Damage ke liye
    public void ActivateHitEffect()
    {
        ChangeVignetteColor(hit);
    }

    // Custom color ke liye (agar aur powerup add karna ho)
    public void ActivateCustomEffect(PowerupVignetteSettings customSettings)
    {
        ChangeVignetteColor(customSettings);
    }

    private void ChangeVignetteColor(PowerupVignetteSettings settings)
    {
        if (vignette == null)
        {
            Debug.LogError("❌ Vignette null hai! Start me properly initialize nahi hua.");
            return;
        }

#if UNITY_EDITOR
        Debug.Log($"🎨 Vignette Effect Activated!\n" +
                  $"Color: {settings.color}\n" +
                  $"Intensity: {settings.intensity}\n" +
                  $"Duration: {settings.duration}s");
#endif

        // Agar pehle se koi effect chal raha hai to use band karo
        if (currentColorCoroutine != null)
        {
            StopCoroutine(currentColorCoroutine);
        }

        currentColorCoroutine = StartCoroutine(VignetteColorTransition(settings));
    }

    private IEnumerator VignetteColorTransition(PowerupVignetteSettings settings)
    {
#if UNITY_EDITOR
        Debug.Log("⏩ Starting color transition...");
#endif
        
        // Current color se target color tak transition
        Color startColor = vignette.color.value;
        float startIntensity = vignette.intensity.value;
        float elapsed = 0f;

        // Fade in
        while (elapsed < transitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / transitionDuration;
            Color newColor = Color.Lerp(startColor, settings.color, t);
            float newIntensity = Mathf.Lerp(startIntensity, settings.intensity, t);
            
            vignette.color.Override(newColor);
            vignette.intensity.Override(newIntensity);
            yield return null;
        }

        vignette.color.Override(settings.color);
        vignette.intensity.Override(settings.intensity);
        
#if UNITY_EDITOR
        Debug.Log($"✅ Color set ho gaya: {settings.color}, Intensity: {settings.intensity}");
#endif

        // Effect ko kuch der tak dikhao
        yield return new WaitForSeconds(settings.duration);

#if UNITY_EDITOR
        Debug.Log("⏪ Fading back to normal...");
#endif

        // Fade out - normal color par wapas aao
        elapsed = 0f;
        startColor = settings.color;
        startIntensity = settings.intensity;

        while (elapsed < transitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / transitionDuration;
            Color newColor = Color.Lerp(startColor, normalColor, t);
            float newIntensity = Mathf.Lerp(startIntensity, normalIntensity, t);
            
            vignette.color.Override(newColor);
            vignette.intensity.Override(newIntensity);
            yield return null;
        }

        ResetVignette();
#if UNITY_EDITOR
        Debug.Log("✅ Effect complete - back to normal");
#endif
        currentColorCoroutine = null;
    }

    private void ResetVignette()
    {
        if (vignette != null)
        {
            vignette.color.Override(normalColor);
            vignette.intensity.Override(normalIntensity);
        }
    }

    // Effect ko immediately band karne ke liye
    public void StopEffect()
    {
        if (currentColorCoroutine != null)
        {
            StopCoroutine(currentColorCoroutine);
            currentColorCoroutine = null;
        }
        ResetVignette();
    }

    void OnDisable()
    {
        ResetVignette();
    }
}
