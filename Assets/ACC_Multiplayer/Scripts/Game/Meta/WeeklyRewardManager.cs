using System;
using System.Collections.Generic;
using UnityEngine;
using GameBalance;

/// <summary>
/// Tracks weekly mission completion. Rewards player when all 3 daily missions
/// are completed on at least 5 out of 7 days in the current week (Mon-Sun).
/// Singleton, DontDestroyOnLoad.
/// </summary>
public class WeeklyRewardManager : MonoBehaviour
{
    public static WeeklyRewardManager Instance { get; private set; }

    // ─── Grand Prize Cars ─────────────────────────────────────────────────────

    /// <summary>All cars eligible as weekly grand prize. Assign in Inspector.</summary>
    [SerializeField] private CarPreset[] grandPrizeCars;

    // ─── Reward Constants ─────────────────────────────────────────────────────

    public const int REQUIRED_DAYS         = 5;
    public const int WEEKLY_MONEY          = 2000;
    public const int WEEKLY_BOOST_TOKENS   = 3;
    public const int WEEKLY_FREE_POWERUPS  = 1;

    // ─── PlayerPrefs Keys ─────────────────────────────────────────────────────

    private const string KEY_WEEK_START = "WR_WeekStart"; // personal start date "yyyy-MM-dd" (set on first unlock)
    private const string KEY_WEEK_DAYS  = "WR_Days";      // bitmask: bit0=day1 … bit6=day7
    private const string KEY_CLAIMED    = "WR_Claimed";   // 0 or 1

    // ─── Events ───────────────────────────────────────────────────────────────

    public static event Action OnWeeklyUpdated;

    // ─── Unity Lifecycle ──────────────────────────────────────────────────────

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        CheckWeekReset();
    }

    // ─── Week Reset ───────────────────────────────────────────────────────────

    private void CheckWeekReset()
    {
        string startStr = PlayerPrefs.GetString(KEY_WEEK_START, "");
        if (!string.IsNullOrEmpty(startStr) &&
            DateTime.TryParse(startStr, out DateTime weekStart) &&
            (DateTime.Now.Date - weekStart.Date).Days >= 7)
        {
            // Personal 7-day week expired — reset
            PlayerPrefs.SetString(KEY_WEEK_START, DateTime.Now.Date.ToString("yyyy-MM-dd"));
            PlayerPrefs.SetInt   (KEY_WEEK_DAYS,  0);
            PlayerPrefs.SetInt   (KEY_CLAIMED,     0);
            PlayerPrefs.Save();
        }
    }

    private static string GetCurrentWeekMonday()
    {
        DateTime today       = DateTime.Now.Date;
        int daysFromMonday   = ((int)today.DayOfWeek + 6) % 7; // Monday=0
        return today.AddDays(-daysFromMonday).ToString("yyyy-MM-dd");
    }

    public static int TodayBitIndex()
    {
        string startStr = PlayerPrefs.GetString("WR_WeekStart", "");
        if (!string.IsNullOrEmpty(startStr) && DateTime.TryParse(startStr, out DateTime weekStart))
        {
            int dayOffset = (DateTime.Now.Date - weekStart.Date).Days;
            return Mathf.Clamp(dayOffset, 0, 6);
        }
        // Fallback: calendar-based (should not normally reach here)
        return ((int)DateTime.Now.DayOfWeek + 6) % 7;
    }

    // ─── Public API ───────────────────────────────────────────────────────────

    /// <summary>
    /// Call once when Daily Events first unlocks (panel opens for the first time).
    /// Sets the player's personal week start to today. Idempotent — safe to call every OnEnable.
    /// </summary>
    public void EnsureWeekStarted()
    {
        if (PlayerPrefs.HasKey(KEY_WEEK_START)) return;
        PlayerPrefs.SetString(KEY_WEEK_START, DateTime.Now.Date.ToString("yyyy-MM-dd"));
        PlayerPrefs.SetInt   (KEY_WEEK_DAYS,  0);
        PlayerPrefs.SetInt   (KEY_CLAIMED,    0);
        PlayerPrefs.Save();
        OnWeeklyUpdated?.Invoke();
    }

    /// <summary>Called by DailyMissionManager when all 3 daily missions are claimed.</summary>
    public void MarkDayCompleted()
    {
        int days = PlayerPrefs.GetInt(KEY_WEEK_DAYS, 0);
        int bit  = 1 << TodayBitIndex();
        if ((days & bit) != 0) return; // Already marked today

        days |= bit;
        PlayerPrefs.SetInt(KEY_WEEK_DAYS, days);
        PlayerPrefs.Save();
        OnWeeklyUpdated?.Invoke();
    }

    /// <summary>Called by DailyMissionManager after a race to refresh UI.</summary>
    public void CheckWeeklyStatus() => OnWeeklyUpdated?.Invoke();

    public int  GetCompletedDaysCount()
    {
        int days = PlayerPrefs.GetInt(KEY_WEEK_DAYS, 0);
        int count = 0;
        for (int i = 0; i < 7; i++)
            if ((days & (1 << i)) != 0) count++;
        return count;
    }

    public bool   IsWeeklyComplete() => GetCompletedDaysCount() >= REQUIRED_DAYS;
    public bool   IsWeeklyClaimed()  => PlayerPrefs.GetInt(KEY_CLAIMED, 0) == 1;

    /// <summary>Returns true for each day (Mon=0 … Sun=6) that was completed this week.</summary>
    public bool[] GetWeekDayStatus()
    {
        int days   = PlayerPrefs.GetInt(KEY_WEEK_DAYS, 0);
        bool[] out_ = new bool[7];
        for (int i = 0; i < 7; i++) out_[i] = (days & (1 << i)) != 0;
        return out_;
    }

    // ─── Fallback Reward (all cars owned) ────────────────────────────────────

    public const int FALLBACK_MONEY         = 1000;
    public const int FALLBACK_BOOST_TOKENS  = 2;
    public const int FALLBACK_FREE_POWERUPS = 2;

    public void ClaimWeeklyReward()
    {
        if (!IsWeeklyComplete() || IsWeeklyClaimed()) return;

        CarPreset prizeCar = GetWeeklyPrizeCar();

        if (prizeCar != null)
        {
            // Normal reward: only the car
            PlayerProfile.SetObjectAsBought(prizeCar);
        }
        else
        {
            // Fallback reward: all cars already owned
            PlayerProfile.Money += WEEKLY_MONEY + FALLBACK_MONEY;
            PlayerPrefs.SetInt(DailyMissionManager.KEY_BOOST_TOKENS,
                PlayerPrefs.GetInt(DailyMissionManager.KEY_BOOST_TOKENS,  0) + WEEKLY_BOOST_TOKENS  + FALLBACK_BOOST_TOKENS);
            PlayerPrefs.SetInt(DailyMissionManager.KEY_FREE_POWERUPS,
                PlayerPrefs.GetInt(DailyMissionManager.KEY_FREE_POWERUPS, 0) + WEEKLY_FREE_POWERUPS + FALLBACK_FREE_POWERUPS);
        }

        PlayerPrefs.SetInt(KEY_CLAIMED, 1);
        PlayerPrefs.Save();
        OnWeeklyUpdated?.Invoke();
    }

    /// <summary>
    /// Returns a random unowned car from grandPrizeCars, seeded by this week's Monday
    /// so the same car is shown all week. Returns null if all cars are already owned.
    /// </summary>
    public CarPreset GetWeeklyPrizeCar()
    {
        if (grandPrizeCars == null || grandPrizeCars.Length == 0) return null;

        var unowned = new List<CarPreset>();
        foreach (var car in grandPrizeCars)
            if (car != null && !car.IsUnlocked)
                unowned.Add(car);

        if (unowned.Count == 0) return null;

        // Seed by week start string so selection is stable for the whole week
        string weekKey = PlayerPrefs.GetString(KEY_WEEK_START, DateTime.Now.Date.ToString("yyyy-MM-dd"));
        var rng = new System.Random(weekKey.GetHashCode());
        return unowned[rng.Next(0, unowned.Count)];
    }
}
