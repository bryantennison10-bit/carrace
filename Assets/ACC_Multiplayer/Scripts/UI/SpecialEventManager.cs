using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;
using GameBalance;

/// <summary>
/// Manages weekly special events with day-gated race unlocks and a car reward.
///
/// SETUP:
///   1. Attach this to a DontDestroyOnLoad GameObject in your first/main scene.
///   2. Assign Event Track (TrackPreset) and Reward Car (CarPreset) in the Inspector.
///   3. Optionally adjust eventDurationDays and raceUnlockOnDay[] in the Inspector.
///
/// HOW IT WORKS:
///   - On first launch a new 7-day event starts.
///   - Race 1 unlocks on Day 1 (immediately), Race 2 on Day 3, Race 3 on Day 6.
///   - When the player completes all 3 races the reward car is permanently unlocked.
///   - When the event expires (7 days) a new event starts automatically.
///   - Race completion is detected via GameController.OnEndGameAction (fires in race scene).
/// </summary>
public class SpecialEventManager : MonoBehaviour
{
    public static SpecialEventManager Instance { get; private set; }

    // ── Inspector Fields ──────────────────────────────────────────────────────

    [Header("Event Configuration")]
    [Tooltip("Total duration of one event cycle in days.")]
    [SerializeField] private int eventDurationDays = 7;

    [Tooltip("Which calendar day each race unlocks (1-based).\n" +
             "Default: Race 1 = Day 1, Race 2 = Day 3, Race 3 = Day 6.")]
    [SerializeField] private int[] raceUnlockOnDay = { 1, 3, 6 };

    [Header("Track & Reward")]
    [Tooltip("The TrackPreset used for all special event races.")]
    [SerializeField] private TrackPreset eventTrack;

    [Tooltip("The CarPreset to unlock as reward when all races are completed.")]
    [SerializeField] private CarPreset rewardCar;

    [Header("Event End Panel")]
    [Tooltip("Panel enabled when the event is finished or the event timer expires.")]
    [SerializeField] private GameObject eventFinishedPanel;

    // ── PlayerPrefs Keys ──────────────────────────────────────────────────────

    private const string KEY_EVENT_START      = "SpecialEvent_StartDate";
    private const string KEY_RACE_COMPLETED   = "SpecialEvent_Race{0}_Completed";
    private const string KEY_REWARD_CLAIMED   = "SpecialEvent_RewardClaimed";
    private const string KEY_PENDING_RACE     = "SpecialEvent_PendingRaceIdx";
    private const string KEY_RACE_IN_PROGRESS = "SpecialEvent_RaceInProgress"; // 1 = we entered race scene

    // ── Events ────────────────────────────────────────────────────────────────

    /// <summary>Fired whenever event state changes (race completed, reward granted, etc.).</summary>
    public static event Action OnEventStateChanged;

    // ── Private State ─────────────────────────────────────────────────────────

    private DateTime eventStartDate;
    private bool eventLoaded;
    private bool subscribedToGameController;
    private bool wasInRaceScene;

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // If a pending race was saved from a previous session and we're not
        // in a race scene right now, mark it complete immediately.
        ResolvePendingRaceIfNeeded();

        LoadOrInitEvent();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Update()
    {
        if (eventLoaded && IsEventExpired())
        {
            ShowEventFinishedPanel();
            StartNewEvent();
            OnEventStateChanged?.Invoke();
        }

        bool inRaceNow = GameController.Instance != null;

        // ── Entered race scene ─────────────────────────────────────────────
        if (inRaceNow && !wasInRaceScene)
        {
            wasInRaceScene = true;
            PlayerPrefs.SetInt(KEY_RACE_IN_PROGRESS, 1);
            PlayerPrefs.Save();

            GameController.Instance.OnEndGameAction -= OnRaceEnded;
            GameController.Instance.OnEndGameAction += OnRaceEnded;
            subscribedToGameController = true;
            #if UNITY_EDITOR
            Debug.Log("[SpecialEventManager] Entered race scene. Subscribed to OnEndGameAction.");
            #endif
        }
        // ── Left race scene (returned to menu) ────────────────────────────
        else if (!inRaceNow && wasInRaceScene)
        {
            wasInRaceScene             = false;
            subscribedToGameController = false;
            ResolvePendingRaceIfNeeded();
        }
    }

    /// <summary>Called every time a scene finishes loading.</summary>
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Subscribe when regime scene loads (GameController is available)
        if (GameController.Instance != null && !subscribedToGameController)
        {
            GameController.Instance.OnEndGameAction -= OnRaceEnded;
            GameController.Instance.OnEndGameAction += OnRaceEnded;
            subscribedToGameController = true;
            wasInRaceScene = true;
            PlayerPrefs.SetInt(KEY_RACE_IN_PROGRESS, 1);
            PlayerPrefs.Save();
            #if UNITY_EDITOR
            Debug.Log("[SpecialEventManager] OnSceneLoaded: subscribed to GameController.");
            #endif
        }

        // Returning to a menu scene (no GameController) – fallback resolve
        if (GameController.Instance == null)
            ResolvePendingRaceIfNeeded();
    }

    /// <summary>
    /// If KEY_RACE_IN_PROGRESS is set and we are NOT in a race scene,
    /// the player has returned from the race – mark the pending race complete.
    /// Fully PlayerPrefs-based so it survives any instance/scene lifecycle.
    /// </summary>
    private void ResolvePendingRaceIfNeeded()
    {
        if (PlayerPrefs.GetInt(KEY_RACE_IN_PROGRESS, 0) != 1) return;
        if (GameController.Instance != null) return;  // still in race

        int pendingIdx = PlayerPrefs.GetInt(KEY_PENDING_RACE, -1);
        #if UNITY_EDITOR
        Debug.Log($"[SpecialEventManager] ResolvePending: raceInProgress=1, pendingIdx={pendingIdx}");
        #endif

        PlayerPrefs.SetInt(KEY_RACE_IN_PROGRESS, 0);

        if (pendingIdx >= 0 && pendingIdx < raceUnlockOnDay.Length)
        {
            MarkRaceCompleted(pendingIdx);
            PlayerPrefs.DeleteKey(KEY_PENDING_RACE);
        }

        PlayerPrefs.Save();
    }

    // ── Event Initialization ──────────────────────────────────────────────────

    private void LoadOrInitEvent()
    {
        if (PlayerPrefs.HasKey(KEY_EVENT_START))
        {
            string raw = PlayerPrefs.GetString(KEY_EVENT_START);
            if (DateTime.TryParse(raw, null, DateTimeStyles.RoundtripKind, out DateTime parsed))
            {
                eventStartDate = parsed;
                eventLoaded    = true;
            }
        }

        if (eventLoaded && IsEventExpired())
            ShowEventFinishedPanel();

        // Start fresh if no saved event or current event expired
        if (!eventLoaded || IsEventExpired())
        {
            StartNewEvent();
        }
    }

    private void StartNewEvent()
    {
        eventStartDate = DateTime.UtcNow;
        PlayerPrefs.SetString(KEY_EVENT_START, eventStartDate.ToString("o"));

        for (int i = 0; i < raceUnlockOnDay.Length; i++)
            PlayerPrefs.DeleteKey(string.Format(KEY_RACE_COMPLETED, i));

        PlayerPrefs.DeleteKey(KEY_REWARD_CLAIMED);
        PlayerPrefs.DeleteKey(KEY_PENDING_RACE);
        PlayerPrefs.Save();

        eventLoaded = true;
        #if UNITY_EDITOR
        Debug.Log($"[SpecialEventManager] New event started: {eventStartDate:O}");
        #endif
    }

    // ── Race Completion Detection ─────────────────────────────────────────────

    /// <summary>
    /// Called directly from RaceEndGameStatisticsUI when any race finishes.
    /// This is the PRIMARY and most reliable completion path.
    /// </summary>
    public void OnRaceEndedFromUI()
    {
        int pendingIdx = PlayerPrefs.GetInt(KEY_PENDING_RACE, -1);
        #if UNITY_EDITOR
        Debug.Log($"[SpecialEventManager] OnRaceEndedFromUI called. PendingRaceIdx={pendingIdx}");
        #endif

        if (pendingIdx < 0)
        {
            #if UNITY_EDITOR
            Debug.Log("[SpecialEventManager] No pending event race — ignoring.");
            #endif
            return;
        }

        // Clear the in-progress flag and complete the race
        PlayerPrefs.SetInt(KEY_RACE_IN_PROGRESS, 0);
        MarkRaceCompleted(pendingIdx);
        PlayerPrefs.DeleteKey(KEY_PENDING_RACE);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Hooked to GameController.OnEndGameAction - fires in the race scene when
    /// all cars have finished. Uses persistent KEY_PENDING_RACE to detect event races.
    /// </summary>
    private void OnRaceEnded()
    {
        int pendingIdx = PlayerPrefs.GetInt(KEY_PENDING_RACE, -1);
        #if UNITY_EDITOR
        Debug.Log($"[SpecialEventManager] OnRaceEnded called. Pending race index: {pendingIdx}");
        #endif

        if (pendingIdx < 0)
        {
            #if UNITY_EDITOR
            Debug.Log("[SpecialEventManager] Not a special event race — ignoring.");
            #endif
            return;
        }

        if (pendingIdx >= raceUnlockOnDay.Length)
        {
            #if UNITY_EDITOR
            Debug.LogWarning($"[SpecialEventManager] Pending race index {pendingIdx} out of range.");
            #endif
            PlayerPrefs.DeleteKey(KEY_PENDING_RACE);
            return;
        }

        MarkRaceCompleted(pendingIdx);
        PlayerPrefs.DeleteKey(KEY_PENDING_RACE);
        PlayerPrefs.Save();

        #if UNITY_EDITOR
        Debug.Log($"[SpecialEventManager] Event race {pendingIdx} completed. Total: {GetCompletedRacesCount()}/{raceUnlockOnDay.Length}");
        #endif
    }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>Returns true while the event is running (not expired).</summary>
    public bool IsEventActive() => eventLoaded && !IsEventExpired();

    /// <summary>Returns true when the 7-day window has elapsed.</summary>
    public bool IsEventExpired()
    {
        if (!eventLoaded) return true;
        return (DateTime.UtcNow - eventStartDate).TotalDays >= eventDurationDays;
    }

    /// <summary>How many whole days have passed since the event started.</summary>
    public int GetDaysElapsed() => eventLoaded ? (int)(DateTime.UtcNow - eventStartDate).TotalDays : 0;

    /// <summary>Remaining time until the event ends.</summary>
    public TimeSpan GetTimeRemaining()
    {
        if (!eventLoaded) return TimeSpan.Zero;
        TimeSpan remaining = eventStartDate.AddDays(eventDurationDays) - DateTime.UtcNow;
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    /// <summary>Total number of races in this event.</summary>
    public int GetTotalRaces() => raceUnlockOnDay.Length;

    /// <summary>
    /// Returns true if a race slot has been unlocked based on current day.
    /// e.g. raceUnlockOnDay[1] = 3 → unlocks when daysElapsed >= 2 (Day 3).
    /// </summary>
    public bool IsRaceUnlocked(int raceIndex)
    {
        if (raceIndex < 0 || raceIndex >= raceUnlockOnDay.Length) return false;
        if (!IsEventActive()) return false;
        return GetDaysElapsed() >= (raceUnlockOnDay[raceIndex] - 1);
    }

    /// <summary>Returns true if the player has already finished this race slot.</summary>
    public bool IsRaceCompleted(int raceIndex)
    {
        if (raceIndex < 0 || raceIndex >= raceUnlockOnDay.Length) return false;
        return PlayerPrefs.HasKey(string.Format(KEY_RACE_COMPLETED, raceIndex));
    }

    /// <summary>Total races completed in the current event.</summary>
    public int GetCompletedRacesCount()
    {
        int count = 0;
        for (int i = 0; i < raceUnlockOnDay.Length; i++)
            if (IsRaceCompleted(i)) count++;
        return count;
    }

    /// <summary>Returns true when the reward car has been granted.</summary>
    public bool IsRewardClaimed() => PlayerPrefs.HasKey(KEY_REWARD_CLAIMED);

    /// <summary>The track preset assigned for this event.</summary>
    public TrackPreset GetEventTrack() => eventTrack;

    /// <summary>The reward car preset.</summary>
    public CarPreset GetRewardCar() => rewardCar;

    /// <summary>
    /// Index of the next race that is unlocked but not yet completed.
    /// Returns -1 if no such race exists (all done or none unlocked yet).
    /// </summary>
    public int GetNextAvailableRaceIndex()
    {
        for (int i = 0; i < raceUnlockOnDay.Length; i++)
        {
            if (IsRaceUnlocked(i) && !IsRaceCompleted(i))
                return i;
        }
        return -1;
    }

    /// <summary>How many days until the next locked race slot becomes available.</summary>
    public int GetDaysUntilNextUnlock()
    {
        int daysElapsed = GetDaysElapsed();
        for (int i = 0; i < raceUnlockOnDay.Length; i++)
        {
            if (!IsRaceCompleted(i) && (raceUnlockOnDay[i] - 1) > daysElapsed)
                return (raceUnlockOnDay[i] - 1) - daysElapsed;
        }
        return 0;
    }

    /// <summary>
    /// Prepares WorldLoading for an event race and sets the in-memory tracking flag.
    /// Call this before opening the SelectCar window.
    /// </summary>
    public bool BeginEventRace(int raceIndex)
    {
        if (!IsRaceUnlocked(raceIndex) || IsRaceCompleted(raceIndex))
        {
            #if UNITY_EDITOR
            Debug.LogWarning($"[SpecialEventManager] Cannot begin race {raceIndex}: not unlocked or already completed.");
            #endif
            return false;
        }

        if (eventTrack == null)
        {
            Debug.LogError("[SpecialEventManager] No event track assigned in Inspector!");
            return false;
        }

        // Save pending race + in-progress flag persistently so it survives scene loads
        PlayerPrefs.SetInt(KEY_PENDING_RACE, raceIndex);
        PlayerPrefs.SetInt(KEY_RACE_IN_PROGRESS, 1);
        PlayerPrefs.Save();

        WorldLoading.IsMultiplayer = false;
        WorldLoading.LoadingTrack  = eventTrack;

        #if UNITY_EDITOR
        Debug.Log($"[SpecialEventManager] Beginning event race {raceIndex} on: {eventTrack.TrackName}. Pending key saved.");
        #endif
        return true;
    }

    /// <summary>
    /// Directly marks a race as completed and checks reward eligibility.
    /// Exposed publicly for external scripts or testing.
    /// </summary>
    public void MarkRaceCompleted(int raceIndex)
    {
        if (raceIndex < 0 || raceIndex >= raceUnlockOnDay.Length) return;
        if (IsRaceCompleted(raceIndex)) return;

        PlayerPrefs.SetInt(string.Format(KEY_RACE_COMPLETED, raceIndex), 1);
        PlayerPrefs.Save();

        #if UNITY_EDITOR
        Debug.Log($"[SpecialEventManager] Race {raceIndex} marked complete. Total: {GetCompletedRacesCount()}/{raceUnlockOnDay.Length}");
        #endif

        if (GetCompletedRacesCount() >= raceUnlockOnDay.Length)
            GrantReward();

        OnEventStateChanged?.Invoke();
    }

    private void GrantReward()
    {
        if (IsRewardClaimed()) return;

        PlayerPrefs.SetInt(KEY_REWARD_CLAIMED, 1);
        PlayerPrefs.Save();

        if (rewardCar != null)
            PlayerProfile.SetObjectAsBought(rewardCar);

        #if UNITY_EDITOR
        Debug.Log("[SpecialEventManager] All races completed! Reward car unlocked.");
        #endif

        ShowEventFinishedPanel();
    }

    private void ShowEventFinishedPanel()
    {
        if (eventFinishedPanel == null)
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[SpecialEventManager] Event finished panel is not assigned in Inspector.");
            #endif
            return;
        }

        Transform parent = eventFinishedPanel.transform.parent;
        while (parent != null)
        {
            if (!parent.gameObject.activeSelf)
                parent.gameObject.SetActive(true);

            parent = parent.parent;
        }

        eventFinishedPanel.SetActive(true);
    }

    // ── Editor / Testing Utilities ────────────────────────────────────────────

    [ContextMenu("DEBUG: Reset Event")]
    public void ResetEvent()
    {
        PlayerPrefs.DeleteKey(KEY_EVENT_START);
        PlayerPrefs.DeleteKey(KEY_REWARD_CLAIMED);
        PlayerPrefs.DeleteKey(KEY_PENDING_RACE);
        for (int i = 0; i < raceUnlockOnDay.Length; i++)
            PlayerPrefs.DeleteKey(string.Format(KEY_RACE_COMPLETED, i));
        PlayerPrefs.Save();

        eventLoaded = false;
        LoadOrInitEvent();

        OnEventStateChanged?.Invoke();
        #if UNITY_EDITOR
        Debug.Log("[SpecialEventManager] Event reset.");
        #endif
    }

    [ContextMenu("DEBUG: Advance Event By 1 Day")]
    public void DebugAdvanceOneDay()
    {
        eventStartDate = eventStartDate.AddDays(-1);
        PlayerPrefs.SetString(KEY_EVENT_START, eventStartDate.ToString("o"));
        PlayerPrefs.Save();
        OnEventStateChanged?.Invoke();
        #if UNITY_EDITOR
        Debug.Log($"[SpecialEventManager] Advanced -1 day. Days elapsed: {GetDaysElapsed()}");
        #endif
    }

    [ContextMenu("DEBUG: Complete Next Available Race")]
    public void DebugCompleteNextRace()
    {
        int idx = GetNextAvailableRaceIndex();
        if (idx >= 0)
        {
            MarkRaceCompleted(idx);
            #if UNITY_EDITOR
            Debug.Log($"[SpecialEventManager] DEBUG completed race {idx}.");
            #endif
        }
        else
        {
            #if UNITY_EDITOR
            Debug.Log("[SpecialEventManager] No available race to complete.");
            #endif
        }
    }

    [ContextMenu("DEBUG: Simulate Day 3 (unlock Race 2)")]
    public void DebugSimulateDay3()
    {
        int daysNeeded = raceUnlockOnDay.Length > 1 ? raceUnlockOnDay[1] - 1 : 2;
        eventStartDate = DateTime.UtcNow.AddDays(-daysNeeded);
        PlayerPrefs.SetString(KEY_EVENT_START, eventStartDate.ToString("o"));
        PlayerPrefs.Save();
        OnEventStateChanged?.Invoke();
        #if UNITY_EDITOR
        Debug.Log($"[SpecialEventManager] Simulated Day {daysNeeded + 1}. Days elapsed: {GetDaysElapsed()}");
        #endif
    }

    [ContextMenu("DEBUG: Simulate Day 6 (unlock Race 3)")]
    public void DebugSimulateDay6()
    {
        int daysNeeded = raceUnlockOnDay.Length > 2 ? raceUnlockOnDay[2] - 1 : 5;
        eventStartDate = DateTime.UtcNow.AddDays(-daysNeeded);
        PlayerPrefs.SetString(KEY_EVENT_START, eventStartDate.ToString("o"));
        PlayerPrefs.Save();
        OnEventStateChanged?.Invoke();
        #if UNITY_EDITOR
        Debug.Log($"[SpecialEventManager] Simulated Day {daysNeeded + 1}. Days elapsed: {GetDaysElapsed()}");
        #endif
    }
}
