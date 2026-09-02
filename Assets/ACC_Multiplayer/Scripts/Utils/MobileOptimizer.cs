using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

/// <summary>
/// Applies global performance settings optimized for mobile at runtime.
/// Attach this to any persistent or early-loaded GameObject (e.g. GameController or a dedicated Optimizer object).
/// Unity will strip the mobile branches automatically in PC/console builds via platform defines.
/// </summary>
public class MobileOptimizer : MonoBehaviour
{
    [Header("Frame Rate")]
    [Tooltip("Target FPS for mobile. 30 is the safest choice; raise to 60 only on flagship devices.")]
    [SerializeField] private int mobileTargetFPS = 30;
    [SerializeField] private int desktopTargetFPS = 60;

    [Header("Physics")]
    [Tooltip("Fixed timestep on mobile (seconds). 0.033 = 30 Hz, 0.025 = 40 Hz. "
           + "Lower Hz = fewer FixedUpdate calls per second = less CPU load.")]
    [SerializeField] private float mobileFixedTimestep  = 0.033f;  // 30 Hz — safe for car physics
    [SerializeField] private float desktopFixedTimestep = 0.02f;   // 50 Hz (Unity default)

    [Tooltip("Maximum allowed timestep before physics simulation is throttled (seconds). "
           + "0.1 = 10 FPS floor before time clamping kicks in. Lower values (e.g. 0.05) cause "
           + "slow-motion on weak Android devices when render FPS dips below the inverse of this value.")]
    [SerializeField] private float mobileMaxAllowedTimestep  = 0.1f;
    [SerializeField] private float desktopMaxAllowedTimestep = 0.0333f;

    [Header("GPU / Rendering")]
    [Tooltip("Drop skin weights to 2-bone on mobile (cheaper vertex shader). NOTE: this does NOT toggle GPU skinning — that's a Player Settings flag set at build time.")]
    [FormerlySerializedAs("disableGPUSkinningOnMobile")]
    [SerializeField] private bool useReducedSkinWeightsOnMobile = true;

    [Header("Memory / GC")]
    [Tooltip("Run a one-shot GC after setup so allocations during initialization don't spike mid-race.")]
    [SerializeField] private bool gcCollectAfterSetup = true;

    // -------------------------------------------------------------------------

    private void Awake()
    {
        DeduplicateSceneSystems();
        ApplySettings();
    }

    // -------------------------------------------------------------------------
    // Global auto-bootstrap
    //
    // The MobileOptimizer COMPONENT only lives on a few GameController prefabs, so
    // most scenes (menus, garage, and ~15 race tracks) never got these settings —
    // they ran physics at Unity's 50 Hz default instead of 30 Hz and kept HDR/MSAA
    // on every camera. This static hook guarantees the performance settings are
    // applied in EVERY scene and build, with or without the component present.
    //
    // It's fully idempotent and additive: scenes that DO have the component just
    // re-apply the same values harmlessly (the component still honours its own
    // serialized inspector values, so those 4 prefabs behave exactly as before).
    // -------------------------------------------------------------------------

    private static bool _bootstrapped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_bootstrapped) return;
        _bootstrapped = true;

        ApplyGlobalPerformanceSettings();
        ApplyCameraBandwidthSettings();

        // HDR / MSAA are per-Camera and reset on every scene load — re-kill them each time.
        SceneManager.sceneLoaded += (scene, mode) => ApplyCameraBandwidthSettings();
    }

    /// <summary>
    /// Frame rate, physics tick rate and skin weights. These are global engine state — set
    /// once and they persist across every scene for the rest of the session.
    /// </summary>
    private static void ApplyGlobalPerformanceSettings()
    {
        int quality = PlayerPrefs.GetInt("Quality", 1);
        Application.targetFrameRate = GameOptions.GetTargetFrameRate(quality);

#if UNITY_ANDROID || UNITY_IOS
        QualitySettings.vSyncCount  = 0;
        // 30 Hz physics — halves FixedUpdate/WheelCollider work vs Unity's 50 Hz default.
        Time.fixedDeltaTime         = 0.033f;
        // 0.1s = 10 FPS floor for deltaTime clamping. With 0.05 (20 FPS floor) weak
        // devices running Low quality dropped into slow-motion as render FPS dipped.
        Time.maximumDeltaTime       = 0.1f;
        QualitySettings.skinWeights = SkinWeights.TwoBones; // cheaper vertex skinning
#else
        QualitySettings.vSyncCount  = 1;
        Time.fixedDeltaTime         = 0.02f;
        Time.maximumDeltaTime       = 0.0333f;
        QualitySettings.skinWeights = SkinWeights.FourBones;
#endif
    }

    /// <summary>
    /// MSAA is killed everywhere on mobile (tile-bandwidth heavy, not worth the cost).
    /// HDR is killed only on Low quality. Medium/Ultra keep HDR so Bloom can pick up
    /// emission pixels >1.0 — without HDR the framebuffer clamps to 1.0 and emissive
    /// materials look flat on Android even when Bloom is active (Windows parity).
    /// Must run per scene because these are per-Camera flags.
    /// </summary>
    private static void ApplyCameraBandwidthSettings()
    {
#if UNITY_ANDROID || UNITY_IOS
        bool keepHDR = PlayerPrefs.GetInt("Quality", 1) >= 1; // Medium(1) + Ultra(2) get HDR
        Camera[] cams = Camera.allCameras;
        for (int i = 0; i < cams.Length; i++)
        {
            if (cams[i] == null) continue;
            cams[i].allowHDR  = keepHDR;
            cams[i].allowMSAA = false;
        }
#endif
    }

    /// <summary>
    /// Destroys duplicate AudioListeners and EventSystems in the scene.
    /// Multiple AudioListeners cause Unity to log an error every frame.
    /// Multiple EventSystems cause Unity to log a warning every Update.
    /// Both are serious performance killers at 999+ logs per race.
    /// </summary>
    private void DeduplicateSceneSystems()
    {
        // --- AudioListeners: keep only one ---
        AudioListener[] listeners = FindObjectsOfType<AudioListener>();
        if (listeners.Length > 1)
        {
            // Prefer the one on the main camera; otherwise keep the first
            AudioListener keep = null;
            foreach (var l in listeners)
            {
                if (l.GetComponent<Camera>() != null) { keep = l; break; }
            }
            if (keep == null) keep = listeners[0];

            foreach (var l in listeners)
            {
                if (l != keep) Destroy(l);
            }
        }

        // --- EventSystems: keep only one ---
        UnityEngine.EventSystems.EventSystem[] eventSystems =
            FindObjectsOfType<UnityEngine.EventSystems.EventSystem>();
        if (eventSystems.Length > 1)
        {
            // Keep the first, destroy the rest
            for (int i = 1; i < eventSystems.Length; i++)
            {
                Destroy(eventSystems[i].gameObject);
            }
        }
    }

    private void ApplySettings()
    {
#if UNITY_ANDROID || UNITY_IOS
        ApplyMobileSettings();
#else
        ApplyDesktopSettings();
#endif
    }

    // -------------------------------------------------------------------------
    // Mobile
    // -------------------------------------------------------------------------

    private void ApplyMobileSettings()
    {
        // ----- Frame rate -----
        // Low = 30 FPS (battery-friendly). Medium / Ultra = 60 FPS.
        // Capped at 60 even on high-refresh panels — see GameOptions.GetTargetFrameRate.
        int savedQuality = PlayerPrefs.GetInt("Quality", 1);
        Application.targetFrameRate = GameOptions.GetTargetFrameRate(savedQuality);
        // Vsync must be 0; mobile VSync can introduce variable-rate latency.
        QualitySettings.vSyncCount = 0;

        // ----- Camera flags: MSAA off always; HDR on for Medium/Ultra (Bloom needs it) -----
        // MSAA is too costly on tile-based mobile GPUs. HDR is kept on Medium/Ultra so
        // emission materials can exceed 1.0 and Bloom picks them up — same as Windows.
        bool keepHDR = savedQuality >= 1;
        Camera[] cams = Camera.allCameras;
        for (int i = 0; i < cams.Length; i++)
        {
            cams[i].allowHDR  = keepHDR;
            cams[i].allowMSAA = false;
        }

        // ----- Physics -----
        Time.fixedDeltaTime       = mobileFixedTimestep;
        Time.maximumDeltaTime     = mobileMaxAllowedTimestep;

        // ----- Skin weights -----
        if (useReducedSkinWeightsOnMobile)
            QualitySettings.skinWeights = SkinWeights.TwoBones; // 2-bone blend is cheap

        // ----- Texture budget (optional safety net) -----
        // QualitySettings.streamingMipmapsActive = true; // Only if you're using texture streaming

        // ----- One-time GC pass to clean initialization allocations -----
        if (gcCollectAfterSetup)
        {
            System.GC.Collect();
        }

        #if UNITY_EDITOR
        Debug.Log($"[MobileOptimizer] Applied mobile settings: {mobileTargetFPS} FPS, "
                + $"fixedDT={mobileFixedTimestep:F4}s, shadows={(QualitySettings.shadows)}");
        #endif
    }

    // -------------------------------------------------------------------------
    // Desktop / Console
    // -------------------------------------------------------------------------

    private void ApplyDesktopSettings()
    {
        // Respect quality setting: Low(0) = 60 FPS cap, High(1+) = uncapped (monitor Hz via VSync)
        int savedQuality = PlayerPrefs.GetInt("Quality", 1);
        Application.targetFrameRate = GameOptions.GetTargetFrameRate(savedQuality);
        QualitySettings.vSyncCount  = 1;

        Time.fixedDeltaTime   = desktopFixedTimestep;
        Time.maximumDeltaTime = desktopMaxAllowedTimestep;

        QualitySettings.skinWeights = SkinWeights.FourBones;
    }
}
