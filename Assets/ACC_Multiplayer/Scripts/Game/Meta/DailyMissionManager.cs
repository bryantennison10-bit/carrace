using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages daily missions — 3 random missions per day from a pool of 20.
/// Resets at midnight. Tracks per-race and cumulative progress.
/// Singleton, DontDestroyOnLoad.
/// </summary>
public class DailyMissionManager : MonoBehaviour
{
    public static DailyMissionManager Instance { get; private set; }

    // ─── Mission Type ─────────────────────────────────────────────────────────

    public enum MissionType
    {
        RacesCompleted,
        FirstPlaceFinish,
        PodiumFinish,
        DistanceDriven,        // cumulative today (meters)
        PowerUpsCollected,     // cumulative today
        PowerUpsUsedTotal,     // cumulative today
        SpecificPowerupInRace, // use specific powerup N times in ONE race (best race today)
        AnyPowerupsInRace,     // use any N powerups in ONE race (best race today)
        MultiplayerRace,
        DifferentTracks        // race on N different tracks today
    }

    // ─── Mission Definition ───────────────────────────────────────────────────

    public class MissionDef
    {
        public int           Id;
        public string        Description;
        public MissionType   Type;
        public PowerUpType   SpecificPowerUp;   // only for SpecificPowerupInRace
        public float         Target;
        public int           MoneyReward;
        public int           BoostTokenReward;  // 0 or 1
        public int           FreePowerupReward; // 0 or 1

        // Helper for UI — display progress as text
        public string FormatProgress(float progress)
        {
            if (Type == MissionType.DistanceDriven)
                return $"{(progress / 1000f):F1} / {(Target / 1000f):F1} km";
            return $"{Mathf.FloorToInt(progress)} / {Mathf.FloorToInt(Target)}";
        }
    }

    // ─── Mission Pool (20 missions) ───────────────────────────────────────────

    private static readonly MissionDef[] MissionPool = new MissionDef[]
    {
        // Races Completed
        new MissionDef { Id=0,  Description="Complete 2 races",                       Type=MissionType.RacesCompleted,        Target=2,     MoneyReward=300 },
        new MissionDef { Id=1,  Description="Complete 3 races",                       Type=MissionType.RacesCompleted,        Target=3,     BoostTokenReward=1 },
        new MissionDef { Id=2,  Description="Complete 5 races",                       Type=MissionType.RacesCompleted,        Target=5,     MoneyReward=600 },
        // 1st Place
        new MissionDef { Id=3,  Description="Finish 1st in any race",                 Type=MissionType.FirstPlaceFinish,      Target=1,     FreePowerupReward=1 },
        new MissionDef { Id=4,  Description="Finish 1st in 2 races",                  Type=MissionType.FirstPlaceFinish,      Target=2,     MoneyReward=700 },
        // Podium
        new MissionDef { Id=5,  Description="Finish top 3 in 2 races",                Type=MissionType.PodiumFinish,          Target=2,     BoostTokenReward=1 },
        new MissionDef { Id=6,  Description="Finish top 3 in 3 races",                Type=MissionType.PodiumFinish,          Target=3,     MoneyReward=500 },
        // Distance
        new MissionDef { Id=7,  Description="Drive 5 km today",                       Type=MissionType.DistanceDriven,        Target=5000,  MoneyReward=200 },
        new MissionDef { Id=8,  Description="Drive 10 km today",                      Type=MissionType.DistanceDriven,        Target=10000, BoostTokenReward=1 },
        new MissionDef { Id=9,  Description="Drive 15 km today",                      Type=MissionType.DistanceDriven,        Target=15000, MoneyReward=600 },
        // Per-race Powerup
        new MissionDef { Id=10, Description="Use Nitro 3 times in one race",          Type=MissionType.SpecificPowerupInRace, SpecificPowerUp=PowerUpType.Nitro,         Target=3, MoneyReward=300 },
        new MissionDef { Id=11, Description="Fire Homing Missile 2 times in one race", Type=MissionType.SpecificPowerupInRace, SpecificPowerUp=PowerUpType.Missile,       Target=2, FreePowerupReward=1 },
        new MissionDef { Id=12, Description="Use Shield 2 times in one race",          Type=MissionType.SpecificPowerupInRace, SpecificPowerUp=PowerUpType.Shield,        Target=2, MoneyReward=300 },
        new MissionDef { Id=13, Description="Use 4 powerups in a single race",         Type=MissionType.AnyPowerupsInRace,     Target=4,     BoostTokenReward=1 },
        // Cumulative Powerup
        new MissionDef { Id=14, Description="Collect 10 powerups today",              Type=MissionType.PowerUpsCollected,     Target=10,    MoneyReward=300 },
        new MissionDef { Id=15, Description="Collect 15 powerups today",              Type=MissionType.PowerUpsCollected,     Target=15,    FreePowerupReward=1 },
        new MissionDef { Id=16, Description="Use 5 powerups today",                   Type=MissionType.PowerUpsUsedTotal,     Target=5,     BoostTokenReward=1 },
        // Multiplayer
        new MissionDef { Id=17, Description="Complete a multiplayer race",            Type=MissionType.MultiplayerRace,       Target=1,     MoneyReward=500 },
        // Different Tracks
        new MissionDef { Id=18, Description="Race on 2 different tracks today",       Type=MissionType.DifferentTracks,       Target=2,     FreePowerupReward=1 },
        new MissionDef { Id=19, Description="Race on 3 different tracks today",       Type=MissionType.DifferentTracks,       Target=3,     MoneyReward=500 },
        // Triple Missile
        new MissionDef { Id=20, Description="Use Triple Missile in a race",           Type=MissionType.SpecificPowerupInRace, SpecificPowerUp=PowerUpType.TripleMissile, Target=1, BoostTokenReward=1 },
    };

    // ─── PlayerPrefs Keys ─────────────────────────────────────────────────────

    private const string KEY_DATE            = "DM_Date";
    private const string KEY_MISSION_ID      = "DM_MID_{0}";    // slot 0,1,2
    private const string KEY_PROGRESS        = "DM_PROG_{0}";   // slot 0,1,2
    private const string KEY_CLAIMED         = "DM_CLMD_{0}";   // slot 0,1,2
    private const string KEY_REWARD_TYPE     = "DM_RWRD_{0}";   // 0=Money 1=Boost 2=FreePowerup
    private const string KEY_REWARD_MONEY    = "DM_RWRD_M_{0}"; // money amount if type==0
    private const string KEY_START_DIST      = "DM_StartDist";
    private const string KEY_TRACKS_LIST     = "DM_Tracks";     // comma-separated
    private const string KEY_PR_POWERUP      = "DM_PR_{0}";     // per-race best by powerup int
    private const string KEY_PR_ANY          = "DM_PR_Any";

    public const string KEY_BOOST_TOKENS     = "BoostTokens";
    public const string KEY_FREE_POWERUPS    = "FreePowerups";
    public const string KEY_BOOST_ACTIVE     = "BoostTokenActive";
    public const string KEY_FREE_ACTIVE      = "FreePowerupActive";
    public const string KEY_PENDING_FREE     = "PendingFreePowerup";

    // ─── Runtime State ────────────────────────────────────────────────────────

    private int[]   todayMissionIds  = new int[3];
    private float[] todayProgress    = new float[3];
    private bool[]  todayClaimed     = new bool[3];
    private int[]   todayRewardTypes = new int[3];   // 0=Money 1=Boost 2=FreePowerup
    private int[]   todayRewardMoney = new int[3];   // amount when type==0

    // Cumulative today counters
    private float         todayStartDist;
    private int           todayRacesCompleted;
    private int           todayFirstPlace;
    private int           todayPodium;
    private int           todayPowerUpsCollected;
    private int           todayPowerUpsUsed;
    private int           todayMultiplayerRaces;
    private HashSet<string> todayTrackNames = new HashSet<string>();

    // Per-race counters (in-memory only, reset on race start)
    private Dictionary<PowerUpType, int> perRaceSpecific = new Dictionary<PowerUpType, int>();
    private int perRaceAny;

    // ─── Events for UI ────────────────────────────────────────────────────────

    public static event Action OnMissionsUpdated;
    public static void NotifyUpdated() => OnMissionsUpdated?.Invoke();

    // ─── Unity Lifecycle ──────────────────────────────────────────────────────

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        CheckMidnightReset();
        LoadTodayCounters();
    }

    // ─── Midnight Reset ───────────────────────────────────────────────────────

    private void CheckMidnightReset()
    {
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        if (PlayerPrefs.GetString(KEY_DATE, "") != today)
        {
            AssignNewDailyMissions(today);
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                todayMissionIds[i]  = PlayerPrefs.GetInt  (string.Format(KEY_MISSION_ID,   i), i);
                todayProgress[i]    = PlayerPrefs.GetFloat(string.Format(KEY_PROGRESS,     i), 0f);
                todayClaimed[i]     = PlayerPrefs.GetInt  (string.Format(KEY_CLAIMED,      i), 0) == 1;
                todayRewardTypes[i] = PlayerPrefs.GetInt  (string.Format(KEY_REWARD_TYPE,  i), 0);
                todayRewardMoney[i] = PlayerPrefs.GetInt  (string.Format(KEY_REWARD_MONEY, i), 300);
            }
        }
    }

    // ─── Mission Categories ───────────────────────────────────────────────────
    // Each category holds mission Ids. Daily: pick 3 unique categories, then 1 mission per category.

    private static readonly int[][] MissionCategories = new int[][]
    {
        new int[] { 0, 1, 2, 3, 4, 5, 6 },   // Race Performance
        new int[] { 7, 8, 9 },                 // Distance
        new int[] { 10, 11, 12, 20 },              // Specific Powerup in Race (Nitro / Homing Missile / Shield / Triple Missile)
        new int[] { 13, 14, 15, 16 },          // Powerup Usage
        new int[] { 17 },                       // Multiplayer
        new int[] { 18, 19 },                  // Different Tracks
    };

    private void AssignNewDailyMissions(string today)
    {
        // Hash the date string for a well-distributed seed (avoids sequential correlation)
        int seed = 0;
        foreach (char c in today)
            seed = seed * 31 + c;
        var rng = new System.Random(seed);

        // Pick 3 unique categories, then 1 random mission from each
        var availableCats = new List<int>(MissionCategories.Length);
        for (int i = 0; i < MissionCategories.Length; i++) availableCats.Add(i);

        for (int i = 0; i < 3; i++)
        {
            int catPick  = rng.Next(availableCats.Count);
            int catIndex = availableCats[catPick];
            availableCats.RemoveAt(catPick);

            int[] catMissions = MissionCategories[catIndex];
            int missionId     = catMissions[rng.Next(catMissions.Length)];

            todayMissionIds[i] = missionId;
            todayProgress[i]  = 0f;
            todayClaimed[i]   = false;

            // Random reward: 50% Money, 25% BoostToken, 25% FreePowerup
            int[] moneyAmounts = { 200, 300, 400, 500, 600, 700 };
            int rw = rng.Next(8); // 0-3=Money, 4-5=Boost, 6-7=FreePowerup
            todayRewardTypes[i] = rw < 4 ? 0 : rw < 6 ? 1 : 2;
            todayRewardMoney[i] = moneyAmounts[rng.Next(moneyAmounts.Length)];

            PlayerPrefs.SetInt  (string.Format(KEY_MISSION_ID,   i), todayMissionIds[i]);
            PlayerPrefs.SetFloat(string.Format(KEY_PROGRESS,     i), 0f);
            PlayerPrefs.SetInt  (string.Format(KEY_CLAIMED,      i), 0);
            PlayerPrefs.SetInt  (string.Format(KEY_REWARD_TYPE,  i), todayRewardTypes[i]);
            PlayerPrefs.SetInt  (string.Format(KEY_REWARD_MONEY, i), todayRewardMoney[i]);
        }

        PlayerPrefs.SetString(KEY_DATE, today);
        PlayerPrefs.SetFloat (KEY_START_DIST, PlayerPrefs.GetFloat("TotalDistance", 0f));
        PlayerPrefs.SetInt   ("DM_Races",  0);
        PlayerPrefs.SetInt   ("DM_First",  0);
        PlayerPrefs.SetInt   ("DM_Podium", 0);
        PlayerPrefs.SetInt   ("DM_PUC",    0);
        PlayerPrefs.SetInt   ("DM_PUU",    0);
        PlayerPrefs.SetInt   ("DM_MP",     0);
        PlayerPrefs.SetString(KEY_TRACKS_LIST, "");

        // Reset per-race bests
        foreach (PowerUpType pt in Enum.GetValues(typeof(PowerUpType)))
            PlayerPrefs.DeleteKey(string.Format(KEY_PR_POWERUP, (int)pt));
        PlayerPrefs.DeleteKey(KEY_PR_ANY);

        PlayerPrefs.Save();
    }

    private void LoadTodayCounters()
    {
        todayStartDist         = PlayerPrefs.GetFloat (KEY_START_DIST, PlayerPrefs.GetFloat("TotalDistance", 0f));
        todayRacesCompleted    = PlayerPrefs.GetInt   ("DM_Races",  0);
        todayFirstPlace        = PlayerPrefs.GetInt   ("DM_First",  0);
        todayPodium            = PlayerPrefs.GetInt   ("DM_Podium", 0);
        todayPowerUpsCollected = PlayerPrefs.GetInt   ("DM_PUC",    0);
        todayPowerUpsUsed      = PlayerPrefs.GetInt   ("DM_PUU",    0);
        todayMultiplayerRaces  = PlayerPrefs.GetInt   ("DM_MP",     0);

        string trackList = PlayerPrefs.GetString(KEY_TRACKS_LIST, "");
        todayTrackNames = new HashSet<string>(
            string.IsNullOrEmpty(trackList) ? new string[0] : trackList.Split(','));
    }

    // ─── Public Tracking API (called from game scripts) ───────────────────────

    /// <summary>Call from SelectCarMenuUI.OnSelect before loading race scene.</summary>
    public void OnRaceStarted()
    {
        perRaceSpecific.Clear();
        perRaceAny = 0;
    }

    /// <summary>Call from RaceEndGameStatisticsUI after all stats are saved.</summary>
    public void OnRaceFinished(int positionZeroIndexed, bool isMultiplayer, string trackSceneName)
    {
        todayRacesCompleted++;
        if (positionZeroIndexed == 0) todayFirstPlace++;
        if (positionZeroIndexed < 3)  todayPodium++;
        if (isMultiplayer)            todayMultiplayerRaces++;
        if (!string.IsNullOrEmpty(trackSceneName)) todayTrackNames.Add(trackSceneName);

        PlayerPrefs.SetInt   ("DM_Races",  todayRacesCompleted);
        PlayerPrefs.SetInt   ("DM_First",  todayFirstPlace);
        PlayerPrefs.SetInt   ("DM_Podium", todayPodium);
        PlayerPrefs.SetInt   ("DM_MP",     todayMultiplayerRaces);
        PlayerPrefs.SetString(KEY_TRACKS_LIST, string.Join(",", todayTrackNames));

        // Commit per-race bests to PlayerPrefs before reset
        CommitPerRaceBests();

        // Reset per-race counters for next race
        perRaceSpecific.Clear();
        perRaceAny = 0;

        UpdateAllMissions();
        WeeklyRewardManager.Instance?.CheckWeeklyStatus();
    }

    /// <summary>Call from PowerUpSystem when player collects a powerup.</summary>
    public void TrackPowerUpCollected(PowerUpType type)
    {
        todayPowerUpsCollected++;
        PlayerPrefs.SetInt("DM_PUC", todayPowerUpsCollected);
        UpdateAllMissions();
    }

    /// <summary>Call from PowerUpSystem when player uses a powerup.</summary>
    public void TrackPowerUpUsed(PowerUpType type)
    {
        // Normalize missile variants so they all count for the "Missile" mission
        PowerUpType tracked = NormalizeMissileType(type);

        todayPowerUpsUsed++;
        PlayerPrefs.SetInt("DM_PUU", todayPowerUpsUsed);

        // Per-race counters (in-memory)
        if (!perRaceSpecific.ContainsKey(tracked)) perRaceSpecific[tracked] = 0;
        perRaceSpecific[tracked]++;
        perRaceAny++;

        // Immediately persist per-race bests (live progress in UI during race)
        CommitPerRaceBests();

        UpdateAllMissions();
    }

    // ─── Internal ─────────────────────────────────────────────────────────────

    private static PowerUpType NormalizeMissileType(PowerUpType type)
    {
        if (type == PowerUpType.ShuntRed || type == PowerUpType.TripleMissile)
            return PowerUpType.Missile;
        return type;
    }

    private void CommitPerRaceBests()
    {
        foreach (var kvp in perRaceSpecific)
        {
            string key = string.Format(KEY_PR_POWERUP, (int)kvp.Key);
            if (kvp.Value > PlayerPrefs.GetInt(key, 0))
                PlayerPrefs.SetInt(key, kvp.Value);
        }
        if (perRaceAny > PlayerPrefs.GetInt(KEY_PR_ANY, 0))
            PlayerPrefs.SetInt(KEY_PR_ANY, perRaceAny);
    }

    private void UpdateAllMissions()
    {
        float totalDist = PlayerPrefs.GetFloat("TotalDistance", 0f);
        bool changed = false;

        for (int i = 0; i < 3; i++)
        {
            if (todayClaimed[i]) continue;
            var def = MissionPool[todayMissionIds[i]];
            float newProg = Mathf.Clamp(GetProgressForMission(def, totalDist), 0f, def.Target);

            if (!Mathf.Approximately(todayProgress[i], newProg))
            {
                todayProgress[i] = newProg;
                PlayerPrefs.SetFloat(string.Format(KEY_PROGRESS, i), newProg);
                changed = true;
            }
        }

        if (changed)
        {
            PlayerPrefs.Save();
            OnMissionsUpdated?.Invoke();
        }
    }

    private float GetProgressForMission(MissionDef def, float totalDist)
    {
        switch (def.Type)
        {
            case MissionType.RacesCompleted:    return todayRacesCompleted;
            case MissionType.FirstPlaceFinish:  return todayFirstPlace;
            case MissionType.PodiumFinish:      return todayPodium;
            case MissionType.DistanceDriven:    return totalDist - todayStartDist;
            case MissionType.PowerUpsCollected: return todayPowerUpsCollected;
            case MissionType.PowerUpsUsedTotal: return todayPowerUpsUsed;
            case MissionType.MultiplayerRace:   return todayMultiplayerRaces;
            case MissionType.DifferentTracks:   return todayTrackNames.Count;

            case MissionType.SpecificPowerupInRace:
                int savedPR  = PlayerPrefs.GetInt(string.Format(KEY_PR_POWERUP, (int)def.SpecificPowerUp), 0);
                int livePR   = perRaceSpecific.ContainsKey(def.SpecificPowerUp) ? perRaceSpecific[def.SpecificPowerUp] : 0;
                return Mathf.Max(savedPR, livePR);

            case MissionType.AnyPowerupsInRace:
                int savedAny = PlayerPrefs.GetInt(KEY_PR_ANY, 0);
                return Mathf.Max(savedAny, perRaceAny);

            default: return 0f;
        }
    }

    // ─── Claim Logic ──────────────────────────────────────────────────────────

    public bool IsMissionComplete(int slot) =>
        !todayClaimed[slot] && todayProgress[slot] >= MissionPool[todayMissionIds[slot]].Target;

    public bool IsMissionClaimed(int slot) => todayClaimed[slot];

    /// <param name="rewardChoice">0 = Coins, 1 = 2x Multiplier (Boost Token), 2 = Free Powerup</param>
    public void ClaimMission(int slot)
    {
        if (todayClaimed[slot] || !IsMissionComplete(slot)) return;

        todayClaimed[slot] = true;
        PlayerPrefs.SetInt(string.Format(KEY_CLAIMED, slot), 1);

        // Give reward based on randomly assigned slot reward type
        switch (todayRewardTypes[slot])
        {
            case 1: PlayerPrefs.SetInt(KEY_BOOST_TOKENS,  PlayerPrefs.GetInt(KEY_BOOST_TOKENS,  0) + 1); break;
            case 2: PlayerPrefs.SetInt(KEY_FREE_POWERUPS, PlayerPrefs.GetInt(KEY_FREE_POWERUPS, 0) + 1); break;
            default: PlayerProfile.Money += todayRewardMoney[slot]; break;
        }

        PlayerPrefs.Save();
        OnMissionsUpdated?.Invoke();

        // Check if all 3 missions claimed today → notify weekly manager
        if (todayClaimed[0] && todayClaimed[1] && todayClaimed[2])
            WeeklyRewardManager.Instance?.MarkDayCompleted();
    }

    // ─── Boost Token / Free Powerup activation ────────────────────────────────

    public int  GetBoostTokens()  => PlayerPrefs.GetInt(KEY_BOOST_TOKENS,  0);
    public int  GetFreePowerups() => PlayerPrefs.GetInt(KEY_FREE_POWERUPS, 0);
    public bool IsBoostActive()   => PlayerPrefs.GetInt(KEY_BOOST_ACTIVE,  0) == 1;
    public bool IsFreeActive()    => PlayerPrefs.GetInt(KEY_FREE_ACTIVE,   0) == 1;

    public void ToggleBoostToken()
    {
        bool current = IsBoostActive();
        if (!current && GetBoostTokens() <= 0) return; // Can't activate with 0 tokens
        PlayerPrefs.SetInt(KEY_BOOST_ACTIVE, current ? 0 : 1);
        PlayerPrefs.Save();
        OnMissionsUpdated?.Invoke();
    }

    public void ToggleFreePowerup()
    {
        bool current = IsFreeActive();
        if (!current && GetFreePowerups() <= 0) return;
        PlayerPrefs.SetInt(KEY_FREE_ACTIVE, current ? 0 : 1);
        PlayerPrefs.Save();
        OnMissionsUpdated?.Invoke();
    }

    // ─── Getters for UI ───────────────────────────────────────────────────────

    public MissionDef GetMissionDef(int slot) => MissionPool[todayMissionIds[slot]];

    /// <summary>Returns (rewardType, moneyAmount) for UI display. type: 0=Money 1=Boost 2=FreePowerup</summary>
    public (int type, int money) GetSlotReward(int slot) => (todayRewardTypes[slot], todayRewardMoney[slot]);
    public float      GetProgress(int slot)   => todayProgress[slot];
}
