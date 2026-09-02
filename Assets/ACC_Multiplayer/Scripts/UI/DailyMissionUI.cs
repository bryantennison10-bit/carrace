using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using GameBalance;

/// <summary>
/// UI controller for the Daily Events panel.
///
/// Each MissionSlot (Inspector):
///   DescText         — TMP: mission title e.g. "Clear 5 Races"
///   ProgressText     — TMP: fraction e.g. "1/2"
///   ProgressSlider   — Slider (non-interactable, 0-1): progress bar
///   RewardIcon       — Image: assign coin/boost/powerup sprite in Inspector
///   RewardAmountText — TMP: e.g. "x500" / "x2" / "x1"
///   ActionButton     — Button: "Go" (incomplete) | "Claim" (complete) | "Claimed" (done)
///   ButtonText       — TMP inside ActionButton showing the above labels
///
/// Weekly section (Inspector):
///   weekDayIcons[7] — hexagon icons Mon-Sun (SetActive = day completed)
///   weekCountText   — TMP: "Completed: 1/7"
///   weekClaimButton — shown when 5+ days done and unclaimed
///   weekClaimedObject — shown after weekly claimed
///
/// Header:
///   resetTimerText  — TMP: "HH:MM:SS" (auto-updates every frame)
/// </summary>
public class DailyMissionUI : MonoBehaviour
{
    // ─── Mission Slot ─────────────────────────────────────────────────────────

    [Serializable]
    public class MissionSlot
    {
        public TextMeshProUGUI  DescText;
        public TextMeshProUGUI  ProgressText;    // "1/5"
        public Slider           ProgressSlider;  // non-interactable, value 0-1
        public Image            RewardIcon;       // sprite set from reward sprites below
        public TextMeshProUGUI  RewardAmountText; // "x500" / "x2" / "x1"
        public Button           ActionButton;    // single button, text changes
        public TextMeshProUGUI  ButtonText;      // text inside ActionButton
    }

    // ─── Car Icon Entry (for Grand Prize display) ─────────────────────────────

    [Serializable]
    public class CarIconEntry
    {
        public CarPreset car;    // drag CarPreset ScriptableObject here
        public Sprite    icon;   // drag car thumbnail sprite here
    }

    // ─── Inspector References ─────────────────────────────────────────────────

    [Header("Mission Slots (3 rows)")]
    [SerializeField] private MissionSlot[] slots = new MissionSlot[3];

    [Header("Reset Timer")]
    [SerializeField] private TextMeshProUGUI resetTimerText;  // "HH:MM:SS"

    [Header("Reward Sprites")]
    [SerializeField] private Sprite moneySprite;
    [SerializeField] private Sprite boostTokenSprite;
    [SerializeField] private Sprite freePowerupSprite;

    [Header("Career Tab Navigation (for Go button)")]
    [SerializeField] private FooterTabManager footerTabManager;
    [SerializeField] private int careerTabIndex = 4;

    [Header("Daily Events Tab Notification")]
    [SerializeField] private int dailyEventsTabIndex = 0; // Tab index for daily events tab

    [Header("Weekly Grand Prize")]
    [SerializeField] private GameObject[]    weekDayIcons = new GameObject[7]; // Mon[0]…Sun[6]
    [SerializeField] private GameObject[]    weekDayXIcons = new GameObject[7]; // X marks for incomplete days
    [SerializeField] private TextMeshProUGUI weekCountText;     // "Completed: 1/7"
    [SerializeField] private Button          weekClaimButton;
    [SerializeField] private GameObject      weekClaimedObject;

    [Header("Weekly Grand Prize - Car Display")]
    [SerializeField] private CarIconEntry[]      carIcons;            // one entry per car in WeeklyRewardManager.grandPrizeCars
    [SerializeField] private Sprite              allCarsOwnedSprite;  // shown when player owns every car
    [SerializeField] private Image               grandPrizeCarImage;  // Image showing this week's prize car
    [SerializeField] private TextMeshProUGUI     grandPrizeCarNameText; // car name label

    [Header("Footer Notification Alert")]
    [SerializeField] private Image               footerNotificationAlert; // notification alert image on footer

    // ─── Unity Lifecycle ──────────────────────────────────────────────────────

    private void OnEnable()
    {
        // Start the player's personal 7-day week from today if not already started
        WeeklyRewardManager.Instance?.EnsureWeekStarted();
        DailyMissionManager.OnMissionsUpdated += RefreshAll;
        WeeklyRewardManager.OnWeeklyUpdated   += RefreshWeekly;
        SetupButtons();
        RefreshAll();
    }

    private void OnDisable()
    {
        DailyMissionManager.OnMissionsUpdated -= RefreshAll;
        WeeklyRewardManager.OnWeeklyUpdated   -= RefreshWeekly;
    }

    private void Update()
    {
        if (resetTimerText == null) return;
        TimeSpan remaining = DateTime.Now.Date.AddDays(1) - DateTime.Now;
        resetTimerText.text = remaining.ToString(@"hh\:mm\:ss");
    }

    // ─── Setup ────────────────────────────────────────────────────────────────

    private void SetupButtons()
    {
        for (int i = 0; i < 3; i++)
        {
            // Lock slider so player can't drag it
            if (slots[i]?.ProgressSlider != null)
            {
                slots[i].ProgressSlider.interactable = false;
                slots[i].ProgressSlider.minValue = 0f;
                slots[i].ProgressSlider.maxValue = 1f;
                slots[i].ProgressSlider.wholeNumbers = false;
            }

            // Single action button — listener checks state at click time
            int captured = i;
            if (slots[captured]?.ActionButton != null)
            {
                slots[captured].ActionButton.onClick.RemoveAllListeners();
                slots[captured].ActionButton.onClick.AddListener(() => OnActionTapped(captured));
            }
        }

        if (weekClaimButton != null)
        {
            weekClaimButton.onClick.RemoveAllListeners();
            weekClaimButton.onClick.AddListener(OnWeeklyClaimTapped);
        }
    }

    // ─── Footer Notification Alert ────────────────────────────────────────────

    private void UpdateFooterNotification()
    {
        if (footerNotificationAlert == null) return;

        bool hasAvailableRewards = HasAvailableMissionRewards();
        footerNotificationAlert.gameObject.SetActive(hasAvailableRewards);

        // Update tab notification icon
        if (footerTabManager != null)
            footerTabManager.SetTabNotificationActive(dailyEventsTabIndex, hasAvailableRewards);
    }

    private bool HasAvailableMissionRewards()
    {
        // Check if any daily mission has a claimable reward
        if (DailyMissionManager.Instance != null)
        {
            for (int i = 0; i < 3; i++)
            {
                bool done = DailyMissionManager.Instance.IsMissionComplete(i);
                bool claimed = DailyMissionManager.Instance.IsMissionClaimed(i);
                if (done && !claimed) return true; // Claimable daily mission reward
            }
        }

        // Check if weekly mission has a claimable reward
        if (WeeklyRewardManager.Instance != null)
        {
            bool ready = WeeklyRewardManager.Instance.IsWeeklyComplete();
            bool claimed = WeeklyRewardManager.Instance.IsWeeklyClaimed();
            if (ready && !claimed) return true; // Claimable weekly mission reward
        }

        return false;
    }

    // ─── Refresh ──────────────────────────────────────────────────────────────

    private void RefreshAll()
    {
        if (DailyMissionManager.Instance == null) return;

        for (int i = 0; i < 3; i++)
            RefreshSlot(i);

        RefreshWeekly();
        UpdateFooterNotification();
    }

    private void RefreshSlot(int i)
    {
        if (DailyMissionManager.Instance == null) return;
        var s = slots[i];
        if (s == null) return;

        var   def     = DailyMissionManager.Instance.GetMissionDef(i);
        float prog    = DailyMissionManager.Instance.GetProgress(i);
        bool  claimed = DailyMissionManager.Instance.IsMissionClaimed(i);
        bool  done    = DailyMissionManager.Instance.IsMissionComplete(i);

        // Description
        if (s.DescText != null)
            s.DescText.text = def.Description;

        // Progress slider (non-interactable)
        if (s.ProgressSlider != null)
            s.ProgressSlider.value = def.Target > 0 ? Mathf.Clamp01(prog / def.Target) : 0f;

        // Progress fraction text  e.g. "1/5"  or  "1.2/5km"
        if (s.ProgressText != null)
        {
            if (def.Type == DailyMissionManager.MissionType.DistanceDriven)
                s.ProgressText.text = $"{(prog/1000f):F1}/{(def.Target/1000f):F0}km";
            else
                s.ProgressText.text = $"{Mathf.FloorToInt(prog)}/{Mathf.FloorToInt(def.Target)}";
        }

        // Reward icon — driven by randomly assigned slot reward
        if (s.RewardIcon != null)
        {
            var (rType, _) = DailyMissionManager.Instance.GetSlotReward(i);
            Sprite icon = rType == 1 ? boostTokenSprite
                        : rType == 2 ? freePowerupSprite
                        : moneySprite;
            if (icon != null) s.RewardIcon.sprite = icon;
        }

        // Reward amount text
        if (s.RewardAmountText != null)
        {
            var (rType, rMoney) = DailyMissionManager.Instance.GetSlotReward(i);
            s.RewardAmountText.text = rType == 1 ? "x1"
                                    : rType == 2 ? "x1"
                                    : $"x{rMoney}";
        }

        // Action button: "Go" | "Claim" | "Claimed"
        if (s.ActionButton != null)
        {
            if (claimed)
            {
                s.ActionButton.interactable = false;
                if (s.ButtonText != null) s.ButtonText.text = "Claimed";
            }
            else if (done)
            {
                s.ActionButton.interactable = true;
                if (s.ButtonText != null) s.ButtonText.text = "Claim";
            }
            else
            {
                s.ActionButton.interactable = true;
                if (s.ButtonText != null) s.ButtonText.text = "Go";
            }
        }
    }

    private void RefreshWeekly()
    {
        if (WeeklyRewardManager.Instance == null) return;

        bool[] status  = WeeklyRewardManager.Instance.GetWeekDayStatus();
        int    count   = WeeklyRewardManager.Instance.GetCompletedDaysCount();
        bool   ready   = WeeklyRewardManager.Instance.IsWeeklyComplete();
        bool   claimed = WeeklyRewardManager.Instance.IsWeeklyClaimed();

        // Hexagon day icons (completed days)
        for (int i = 0; i < weekDayIcons.Length && i < 7; i++)
            if (weekDayIcons[i] != null) weekDayIcons[i].SetActive(status[i]);

        // X icons for incomplete days (only for past days, not today or future)
        int currentDay = WeeklyRewardManager.TodayBitIndex();
        for (int i = 0; i < weekDayXIcons.Length && i < 7; i++)
            if (weekDayXIcons[i] != null) weekDayXIcons[i].SetActive(i < currentDay && !status[i]);

        // "Completed: X/7"
        if (weekCountText != null)
            weekCountText.text = $"{count}/7";

        // Claim button
        if (weekClaimButton != null)
            weekClaimButton.gameObject.SetActive(ready && !claimed);

        // Claimed overlay
        if (weekClaimedObject != null)
            weekClaimedObject.SetActive(claimed);

        // Grand prize car display — always keep visible regardless of claim state
        if (grandPrizeCarImage != null)
            grandPrizeCarImage.gameObject.SetActive(true);
        if (grandPrizeCarNameText != null)
            grandPrizeCarNameText.gameObject.SetActive(true);

        CarPreset prizeCar = WeeklyRewardManager.Instance.GetWeeklyPrizeCar();
        if (grandPrizeCarImage != null)
        {
            Sprite icon = allCarsOwnedSprite; // fallback: all cars owned
            if (prizeCar != null && carIcons != null)
            {
                foreach (var entry in carIcons)
                    if (entry.car == prizeCar) { icon = entry.icon; break; }
            }
            if (icon != null) grandPrizeCarImage.sprite = icon;
        }
        if (grandPrizeCarNameText != null)
            grandPrizeCarNameText.text = prizeCar != null ? prizeCar.CarCaption : "Grand Prize";

        UpdateFooterNotification();
    }

    // ─── Button Handlers ──────────────────────────────────────────────────────

    private void OnActionTapped(int i)
    {
        if (DailyMissionManager.Instance == null) return;

        bool claimed = DailyMissionManager.Instance.IsMissionClaimed(i);
        bool done    = DailyMissionManager.Instance.IsMissionComplete(i);

        if (claimed) return; // button should already be non-interactable, safety check

        if (done)
        {
            // Claim — reward type is fixed by mission definition
            DailyMissionManager.Instance.ClaimMission(i);
            RefreshSlot(i);
            RefreshWeekly();
            UpdateFooterNotification();
        }
        else
        {
            // Mission not done — navigate to career / race tab
            var ftm = footerTabManager != null
                ? footerTabManager
                : FindObjectOfType<FooterTabManager>();

            if (ftm != null)
                ftm.SelectTab(careerTabIndex);
            else
                Debug.LogWarning("[DailyMissionUI] FooterTabManager not found — assign it in Inspector.");
        }
    }

    private void OnWeeklyClaimTapped()
    {
        WeeklyRewardManager.Instance?.ClaimWeeklyReward();
        RefreshWeekly();
        UpdateFooterNotification();
    }
}
