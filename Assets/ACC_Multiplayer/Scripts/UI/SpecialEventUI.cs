using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// UI controller for the Special Event panel.
///
/// SETUP IN INSPECTOR:
///   1. Assign countdown text, track image/name, reward car image/name, progress text.
///   2. Assign weeklyProgressSlider — its handle is a Car icon.
///        Slider value automatically moves:  Day 1 = 0 → Day 3 = 0.5 → Day 6 = 1
///        based on how many races the player has completed.
///   3. Assign playButton and the SelectCar Window reference.
///   4. Optionally assign rewardClaimedPanel to show a celebration screen.
/// </summary>
public class SpecialEventUI : MonoBehaviour
{
    // ── Inspector Fields ──────────────────────────────────────────────────────

    [Header("Event Header")]
    [Tooltip("Countdown value text next to 'EVENT ENDS IN'.")]
    [SerializeField] private TextMeshProUGUI countdownText;

    [Header("Weekly Progress Scrollbar")]
    [Tooltip("Scrollbar whose handle is the car icon. Min=0, Max=1.\nDay 1 milestone = 0, Day 3 = 0.5, Day 6 = 1.")]
    [SerializeField] private Scrollbar weeklyProgressScrollbar;

    [Tooltip("Scrollbar values that map to each race milestone (must match raceUnlockOnDay order).\nDefault: {0, 0.5, 1}")]
    [SerializeField] private float[] milestoneSliderValues = { 0f, 0.5f, 1f };

    [Header("Reward Section")]
    [Tooltip("Image showing the reward car photo/render.")]
    [SerializeField] private Image rewardCarImage;

    [Tooltip("Text showing the reward car name, e.g. 'Bugatti'.")]
    [SerializeField] private TextMeshProUGUI rewardCarNameText;

    [Tooltip("Progress text, e.g. '1/3'.")]
    [SerializeField] private TextMeshProUGUI progressText;

    [Header("Track Section")]
    [Tooltip("Image showing the track thumbnail.")]
    [SerializeField] private Image trackImage;

    [Tooltip("Text showing the track name.")]
    [SerializeField] private TextMeshProUGUI trackNameText;

    [Header("Play Button")]
    [SerializeField] private Button playButton;

    [Tooltip("Status text below/beside the play button. e.g. 'Race Available!' or 'Race opens in 2 Days'.")]
    [SerializeField] private TextMeshProUGUI raceStatusText;

    [Header("Reward Claimed Panel")]
    [Tooltip("Optional panel/popup revealed when all 3 races are completed and the reward is granted.")]
    [SerializeField] private GameObject rewardClaimedPanel;

    [Header("Select Car Window")]
    [Tooltip("The SelectCarMenuUI Window to open when PLAY is pressed.")]
    [SerializeField] private Window selectCarWindow;

    [Header("Status Text Overrides")]
    [SerializeField] private string textRaceAvailable   = "Race Available!";
    [SerializeField] private string textRaceLockedDays  = "Race opens in {0} Day{1}"; // {0}=days, {1}=s or empty
    [SerializeField] private string textAllCompleted    = "All Races Completed!";
    [SerializeField] private string textEventExpired    = "Event Ended";
    [SerializeField] private string textRewardEarned    = "Reward Unlocked!";

    [Header("Footer Tab Integration")]
    [Tooltip("Index of the Special Events tab in FooterTabManager (0-based). Default is 2.")]
    [SerializeField] private int footerTabIndex = 2;

    // ── Private ───────────────────────────────────────────────────────────────

    private Coroutine countdownCoroutine;

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    private void Awake()
    {
        if (playButton != null)
            playButton.onClick.AddListener(OnPlayClicked);

        // Register early (works when panel is active at scene load)
        TryRegisterTabPanel();
    }

    private void Start()
    {
        // Fallback registration in case Awake ran while panel was inactive
        TryRegisterTabPanel();
    }

    private void TryRegisterTabPanel()
    {
        var tabManager = FindObjectOfType<FooterTabManager>();
        if (tabManager != null)
            tabManager.RegisterTabPanel(footerTabIndex, gameObject);
    }

    private void OnEnable()
    {
        SpecialEventManager.OnEventStateChanged += RefreshAll;

        if (SpecialEventManager.Instance != null)
        {
            int pending   = PlayerPrefs.GetInt("SpecialEvent_PendingRaceIdx", -1);
            int completed = SpecialEventManager.Instance.GetCompletedRacesCount();
            #if UNITY_EDITOR
            Debug.Log($"[SpecialEventUI] Panel opened. Completed races: {completed}/3. Pending race key: {pending}");
            #endif
            RefreshAll();
        }
        else
        {
            // Manager not ready yet — retry next frame
            StartCoroutine(RefreshWhenManagerReady());
        }

        StartCountdown();
    }

    private System.Collections.IEnumerator RefreshWhenManagerReady()
    {
        float timeout = 3f;
        while (SpecialEventManager.Instance == null && timeout > 0f)
        {
            yield return null;
            timeout -= Time.deltaTime;
        }
        RefreshAll();
    }

    private void OnDisable()
    {
        SpecialEventManager.OnEventStateChanged -= RefreshAll;
        StopCountdown();
    }

    // ── Full Refresh ──────────────────────────────────────────────────────────

    private void RefreshAll()
    {
        if (SpecialEventManager.Instance == null)
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[SpecialEventUI] SpecialEventManager.Instance is null. Is it in the scene?");
            #endif
            return;
        }

        var mgr = SpecialEventManager.Instance;

        PopulateStaticInfo(mgr);
        RefreshMilestones(mgr);
        RefreshProgress(mgr);
        RefreshPlaySection(mgr);
        RefreshRewardPanel(mgr);
    }

    /// <summary>Sets track image/name and reward car info from the manager once.</summary>
    private void PopulateStaticInfo(SpecialEventManager mgr)
    {
        var track = mgr.GetEventTrack();
        if (track != null)
        {
            if (trackImage != null && track.TrackIcon != null)
                trackImage.sprite = track.TrackIcon;

            if (trackNameText != null)
                trackNameText.text = track.TrackName;
        }

        var car = mgr.GetRewardCar();
        if (car != null)
        {
            if (rewardCarNameText != null)
                rewardCarNameText.text = car.CarCaption;
        }
    }

    // ── Weekly Progress Slider ────────────────────────────────────────────────

    /// <summary>
    /// Moves the car-handle slider to the milestone position matching
    /// how many races the player has completed:
    ///   0 completed → value 0   (Day 1)
    ///   1 completed → value 0.5 (Day 3)
    ///   2 completed → value 1   (Day 6)
    ///   3 completed → value 1   (clamped, all done)
    /// </summary>
    private void RefreshMilestones(SpecialEventManager mgr)
    {
        if (weeklyProgressScrollbar == null) return;

        int completed = mgr.GetCompletedRacesCount();
        int idx       = Mathf.Clamp(completed, 0, milestoneSliderValues.Length - 1);
        weeklyProgressScrollbar.value = milestoneSliderValues[idx];
    }

    // ── Progress ──────────────────────────────────────────────────────────────

    private void RefreshProgress(SpecialEventManager mgr)
    {
        if (progressText != null)
            progressText.text = $"{mgr.GetCompletedRacesCount()}/{mgr.GetTotalRaces()}";
    }

    // ── Play Section ──────────────────────────────────────────────────────────

    private void RefreshPlaySection(SpecialEventManager mgr)
    {
        if (!mgr.IsEventActive())
        {
            SetPlayInteractable(false);
            bool rewardEarned = mgr.GetCompletedRacesCount() >= mgr.GetTotalRaces();
            SetStatusText(rewardEarned ? textRewardEarned : textEventExpired);
            return;
        }

        bool allDone  = mgr.GetCompletedRacesCount() >= mgr.GetTotalRaces();
        int  nextRace = mgr.GetNextAvailableRaceIndex();

        if (allDone)
        {
            SetPlayInteractable(false);
            SetStatusText(textAllCompleted);
        }
        else if (nextRace >= 0)
        {
            SetPlayInteractable(true);
            SetStatusText(textRaceAvailable);
        }
        else
        {
            SetPlayInteractable(false);
            int days   = mgr.GetDaysUntilNextUnlock();
            string s   = days == 1 ? "" : "s";
            SetStatusText(string.Format(textRaceLockedDays, days, s));
        }
    }

    private void SetPlayInteractable(bool value)
    {
        if (playButton != null)
            playButton.interactable = value;
    }

    private void SetStatusText(string text)
    {
        if (raceStatusText != null)
            raceStatusText.text = text;
    }

    // ── Reward Panel ──────────────────────────────────────────────────────────

    private void RefreshRewardPanel(SpecialEventManager mgr)
    {
        if (rewardClaimedPanel == null) return;
        bool showReward = mgr.IsRewardClaimed();
        if (showReward)
            SetActiveWithParents(rewardClaimedPanel, true);
        else
            rewardClaimedPanel.SetActive(false);
    }

    private void SetActiveWithParents(GameObject target, bool active)
    {
        if (target == null) return;

        if (active)
        {
            Transform parent = target.transform.parent;
            while (parent != null)
            {
                if (!parent.gameObject.activeSelf)
                    parent.gameObject.SetActive(true);

                parent = parent.parent;
            }
        }

        target.SetActive(active);
    }

    // ── Countdown ─────────────────────────────────────────────────────────────

    private void StartCountdown()
    {
        StopCountdown();
        countdownCoroutine = StartCoroutine(CountdownRoutine());
    }

    private void StopCountdown()
    {
        if (countdownCoroutine != null)
        {
            StopCoroutine(countdownCoroutine);
            countdownCoroutine = null;
        }
    }

    private IEnumerator CountdownRoutine()
    {
        var wait = new WaitForSeconds(1f);
        while (true)
        {
            UpdateCountdownText();
            yield return wait;
        }
    }

    private void UpdateCountdownText()
    {
        if (countdownText == null) return;
        if (SpecialEventManager.Instance == null) return;

        var mgr = SpecialEventManager.Instance;

        if (!mgr.IsEventActive())
        {
            countdownText.text = "00:00:00";
            return;
        }

        TimeSpan t = mgr.GetTimeRemaining();

        if (t.TotalDays >= 1)
            countdownText.text = $"{(int)t.TotalDays}d {t.Hours:D2}h {t.Minutes:D2}m";
        else if (t.TotalHours >= 1)
            countdownText.text = $"{t.Hours:D2}h {t.Minutes:D2}m {t.Seconds:D2}s";
        else
            countdownText.text = $"{t.Minutes:D2}m {t.Seconds:D2}s";
    }

    // ── Play Button ───────────────────────────────────────────────────────────

    /// <summary>
    /// Called by the PLAY button onClick.
    /// Prepares the event race and opens the car selection window.
    /// </summary>
    public void OnPlayClicked()
    {
        var mgr = SpecialEventManager.Instance;
        if (mgr == null)
        {
            Debug.LogError("[SpecialEventUI] SpecialEventManager.Instance is NULL! Is it in the scene?");
            return;
        }

        int raceIndex = mgr.GetNextAvailableRaceIndex();
        if (raceIndex < 0)
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[SpecialEventUI] No race available to start.");
            #endif
            return;
        }

        bool began = mgr.BeginEventRace(raceIndex);
        if (!began) return;

        if (selectCarWindow != null && WindowsController.Instance != null)
        {
            WindowsController.Instance.OpenWindow(selectCarWindow);
        }
        else
        {
            // selectCarWindow not assigned — load the race scene directly
            #if UNITY_EDITOR
            Debug.Log("[SpecialEventUI] selectCarWindow not assigned — loading race scene directly.");
            #endif
            var track = mgr.GetEventTrack();
            if (track == null)
            {
                Debug.LogError("[SpecialEventUI] Event track is null! Assign it on SpecialEventManager.");
                return;
            }
            LoadingScreenUI.LoadScene(track.SceneName, WorldLoading.RegimeSettings.RegimeSceneName);
        }
    }
}
