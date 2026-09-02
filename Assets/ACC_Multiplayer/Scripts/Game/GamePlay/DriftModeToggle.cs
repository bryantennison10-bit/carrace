using UnityEngine;
using GameBalance;

/// <summary>
/// Runtime drift mode toggle — press T during race to switch between Normal Race and Drift mode.
///
/// HOW TO SET UP:
///   1. Is script RaceRegimeScene ke GameController GameObject pe attach karo.
///   2. Inspector mein DriftRegimeSettingsAsset field mein assign karo:
///      Assets > ACC_Multiplayer > Balance > Regimes > DriftRegimeSettings.asset
///   3. Normal race settings ke liye RaceRegimeSettingsAsset assign karo:
///      Assets > ACC_Multiplayer > Balance > Regimes > RaceRegimeSettings.asset
///   4. DriftModeUI field mein DriftPanelUI wala Canvas/Panel assign karo (optional).
///   5. RacePanelUI field mein normal HUD Panel assign karo (optional).
///   6. Play mode mein race shuru hone ke baad T dabao — drift mode on/off.
/// </summary>
public class DriftModeToggle : MonoBehaviour
{
    [Header("Regime Settings Assets")]
    [Tooltip("DriftRegimeSettings.asset — Balance/Regimes folder mein milega")]
    [SerializeField] DriftRegimeSettings DriftRegimeSettingsAsset;

    [Tooltip("RaceRegimeSettings.asset — Balance/Regimes folder mein milega")]
    [SerializeField] RegimeSettings NormalRegimeSettingsAsset;

    [Header("Toggle Key")]
    [Tooltip("Ye key dabaane se drift mode on/off hoga (default: T)")]
    [SerializeField] KeyCode ToggleKey = KeyCode.T;

    [Header("UI Panels (Optional)")]
    [Tooltip("DriftPanelUI wala parent GameObject. Race scene mein DriftRegime ka UI inactive hoga, ye us par switch karta hai.")]
    [SerializeField] GameObject DriftModeUI;

    [Tooltip("Normal RacePanelUI wala parent GameObject.")]
    [SerializeField] GameObject NormalModeUI;

    [Header("Screen Flash (Optional)")]
    [Tooltip("Mode switch hone par briefly screen flash karne ke liye ek full-screen Image ya Panel assign karo.")]
    [SerializeField] UnityEngine.UI.Image FlashOverlay;
    [SerializeField] float FlashDuration = 0.3f;

    // ── Internal state ──────────────────────────────────────────────
    bool m_IsDriftModeActive = false;
    RegimeSettings m_OriginalRegimeSettings;     // taaki revert kar sakein
    float m_FlashTimer = 0f;

    // ── Cache ────────────────────────────────────────────────────────
    GameController m_GameController;

    // ────────────────────────────────────────────────────────────────
    void Start()
    {
        m_GameController = GameController.Instance;

        if (m_GameController == null)
        {
            Debug.LogError("[DriftModeToggle] GameController.Instance not found. Is this script in the race scene?");
            enabled = false;
            return;
        }

        if (DriftRegimeSettingsAsset == null)
        {
            Debug.LogError("[DriftModeToggle] DriftRegimeSettingsAsset assign nahi ki! Inspector mein Balance/Regimes/DriftRegimeSettings.asset dalo.");
            enabled = false;
            return;
        }

        // Original settings store karo taaki wapas aa sakein
        m_OriginalRegimeSettings = WorldLoading.RegimeSettings;

        // Flash overlay ko transparent start karo
        if (FlashOverlay != null)
        {
            var c = FlashOverlay.color;
            c.a = 0f;
            FlashOverlay.color = c;
        }

        Debug.Log($"[DriftModeToggle] Ready. Press '{ToggleKey}' during race to toggle Drift Mode.");
    }

    // ────────────────────────────────────────────────────────────────
    void Update()
    {
        // Flash fade-out
        if (FlashOverlay != null && m_FlashTimer > 0f)
        {
            m_FlashTimer -= Time.deltaTime;
            float alpha = Mathf.Clamp01(m_FlashTimer / FlashDuration);
            var c = FlashOverlay.color;
            c.a = alpha * 0.6f;   // max 60% opacity
            FlashOverlay.color = c;
        }

        // Race shuru hone ke baad hi toggle kaam kare
        if (!GameController.RaceIsStarted || GameController.RaceIsEnded) return;

        if (Input.GetKeyDown (ToggleKey) && !DriveZoneChatBootstrap.IsTypingInChat)
        {
            ToggleDriftMode ();
        }
    }

    // ────────────────────────────────────────────────────────────────
    /// <summary>
    /// Normal ↔ Drift mode switch karta hai runtime mein.
    /// Car ki wheel friction aur drift config turant update ho jaati hai.
    /// </summary>
    public void ToggleDriftMode()
    {
        m_IsDriftModeActive = !m_IsDriftModeActive;

        RegimeSettings targetSettings = m_IsDriftModeActive
            ? (RegimeSettings)DriftRegimeSettingsAsset
            : (NormalRegimeSettingsAsset != null ? NormalRegimeSettingsAsset : m_OriginalRegimeSettings);

        // ── 1. Saari cars ke wheel friction aur drift config update karo ──
        foreach (var car in GameController.AllCars)
        {
            if (car == null) continue;

            car.SetCarDriftConfig(targetSettings.CarDriftConfig);
            car.SetDriftModeSmokeActive(m_IsDriftModeActive);
            car.GetFrontLeftWheel.UpdateFrictionConfig(targetSettings.FrontWheelsConfig);
            car.GetFrontRightWheel.UpdateFrictionConfig(targetSettings.FrontWheelsConfig);
            car.GetRearLeftWheel.UpdateFrictionConfig(targetSettings.RearWheelsConfig);
            car.GetRearRightWheel.UpdateFrictionConfig(targetSettings.RearWheelsConfig);
        }

        // ── 2. UI panels swap (agar assign kiye hain) ─────────────────────
        if (DriftModeUI != null)
            DriftModeUI.SetActive(m_IsDriftModeActive);

        if (NormalModeUI != null)
            NormalModeUI.SetActive(!m_IsDriftModeActive);

        // ── 3. Screen flash ────────────────────────────────────────────────
        if (FlashOverlay != null)
        {
            var c = FlashOverlay.color;
            // Drift ON = orange tint, Drift OFF = white tint
            c = m_IsDriftModeActive
                ? new Color(1f, 0.5f, 0f, 0.6f)
                : new Color(1f, 1f, 1f, 0.6f);
            FlashOverlay.color = c;
            m_FlashTimer = FlashDuration;
        }

        // ── 4. Log ─────────────────────────────────────────────────────────
        string modeName = m_IsDriftModeActive ? "DRIFT MODE 🔥" : "NORMAL RACE MODE";
        CheatCodeManager.ShowToast(m_IsDriftModeActive ? "Drift mode activated." : "RaceMode Activated");
        Debug.Log($"[DriftModeToggle] Switched to → {modeName}");
    }

    // ────────────────────────────────────────────────────────────────
    /// <summary>
    /// Scene se bahar jaane par original settings restore karo.
    /// </summary>
    void OnDestroy()
    {
        if (m_OriginalRegimeSettings != null && m_IsDriftModeActive)
        {
            // Cars destroy ho rahi hain, isliye sirf WorldLoading restore karo
            Debug.Log("[DriftModeToggle] Scene unloading — drift mode config cleaned up.");
        }
    }

    // ── Public helpers (UI Button se bhi call kar sakte ho) ──────────
    public bool IsDriftModeActive => m_IsDriftModeActive;

    /// <summary>
    /// Mobile button ke liye: directly drift ON karo.
    /// </summary>
    public void EnableDriftMode()
    {
        if (!m_IsDriftModeActive) ToggleDriftMode();
    }

    /// <summary>
    /// Mobile button ke liye: directly drift OFF karo.
    /// </summary>
    public void DisableDriftMode()
    {
        if (m_IsDriftModeActive) ToggleDriftMode();
    }
}
