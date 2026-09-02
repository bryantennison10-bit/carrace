using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Shows Boost Token and Free Powerup activation toggles on the car-select screen.
/// Place this component on any GameObject inside the SelectCarMenuUI panel.
///
/// Inspector setup:
///   BoostButton      — Button to toggle Boost Token on/off
///   BoostCountText   — "x2" token count
///   BoostActiveIcon  — Tick/glow shown when active
///   FreeButton       — Button to toggle Free Powerup on/off
///   FreeCountText    — "x1" count
///   FreeActiveIcon   — Tick/glow shown when active
/// </summary>
public class ActiveItemsBarUI : MonoBehaviour
{
    [Header("Boost Token")]
    [SerializeField] private Button    boostButton;
    [SerializeField] private TextMeshProUGUI boostCountText;
    [SerializeField] private GameObject boostActiveIcon;  // tick / glow

    [Header("Free Powerup (Nitro)")]
    [SerializeField] private Button    freeButton;
    [SerializeField] private TextMeshProUGUI freeCountText;
    [SerializeField] private GameObject freeActiveIcon;   // tick / glow

    // ─── Unity Lifecycle ──────────────────────────────────────────────────────

    private void Awake()
    {
        if (boostButton != null) boostButton.onClick.AddListener(OnBoostToggle);
        if (freeButton  != null) freeButton.onClick.AddListener(OnFreeToggle);
    }

    private void OnEnable()
    {
        DailyMissionManager.OnMissionsUpdated += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        DailyMissionManager.OnMissionsUpdated -= Refresh;
    }

    // ─── Refresh ──────────────────────────────────────────────────────────────

    private void Refresh()
    {
        if (DailyMissionManager.Instance == null) return;

        int  boostCount  = DailyMissionManager.Instance.GetBoostTokens();
        int  freeCount   = DailyMissionManager.Instance.GetFreePowerups();
        bool boostActive = DailyMissionManager.Instance.IsBoostActive();
        bool freeActive  = DailyMissionManager.Instance.IsFreeActive();

        // Boost Token
        if (boostCountText  != null) boostCountText.text = $"x{boostCount}";
        if (boostActiveIcon != null) boostActiveIcon.SetActive(boostActive);
        if (boostButton     != null) boostButton.interactable = boostCount > 0 || boostActive;

        // Free Powerup
        if (freeCountText   != null) freeCountText.text = $"x{freeCount}";
        if (freeActiveIcon  != null) freeActiveIcon.SetActive(freeActive);
        if (freeButton      != null) freeButton.interactable = freeCount > 0 || freeActive;
    }

    // ─── Button Handlers ──────────────────────────────────────────────────────

    private void OnBoostToggle() => DailyMissionManager.Instance?.ToggleBoostToken();
    private void OnFreeToggle()  => DailyMissionManager.Instance?.ToggleFreePowerup();
}
