using UnityEngine;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
using Firebase;
using Firebase.Analytics;
using Firebase.Extensions;
#endif

public class FirebaseAnalyticsManager : MonoBehaviour
{
    public static FirebaseAnalyticsManager instance { get; private set; }

    // ── Ad Placement Constants ──────────────────────────────────────────────
    public const string AD_PLACEMENT_INGAME             = "InGame";
    public const string AD_PLACEMENT_INGAME_LEVEL_END   = "InGame_Level_End";
    public const string AD_PLACEMENT_INGAME_LEVEL_START = "InGame_Level_Start";
    public const string AD_PLACEMENT_PLAY_POPUP         = "PlayPopUp";
    public const string AD_PLACEMENT_WIN_SCREEN         = "WinScreen";
    public const string AD_PLACEMENT_PAUSE_MENU         = "PauseMenu";
    public const string AD_PLACEMENT_MAIN_MENU          = "MainMenu";

    // ── Ad Type Constants ───────────────────────────────────────────────────
    public const string AD_TYPE_INTERSTITIAL = "interstitial";
    public const string AD_TYPE_REWARDED     = "rewarded";
    public const string AD_TYPE_BANNER       = "banner";

    // ── Car Classes & Types ─────────────────────────────────────────────────
    public const string CAR_CLASS_STREET   = "street";
    public const string CAR_CLASS_SPORT    = "sport";
    public const string CAR_CLASS_SUPER    = "super";
    public const string CAR_CLASS_EXTREME  = "extreme";

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void Start()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.Result == DependencyStatus.Available)
            {
                FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);
            }
            else
            {
                Debug.LogError("Firebase dependencies not available: " + task.Result);
            }
        });
#else
#if UNITY_EDITOR
        Debug.Log("Firebase Analytics: Skipped in Editor.");
#endif
#endif
    }

    // ── Level Events ────────────────────────────────────────────────────────

    public void LogLevelStart(int levelNumber, string gameMode = "Normal")
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("level_start",
            new Parameter(FirebaseAnalytics.ParameterLevel, (long)levelNumber),
            new Parameter("level_number", (long)levelNumber),
            new Parameter("game_mode", gameMode));
#endif
    }

    /// <summary>Called on level complete or fail.</summary>
    /// <param name="result">"win" or "lose"</param>
    public void LogLevelEnd(int levelNumber, string result, int score, float timeSeconds, string gameMode = "Normal")
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("level_end",
            new Parameter(FirebaseAnalytics.ParameterLevel, (long)levelNumber),
            new Parameter("level_number", (long)levelNumber),
            new Parameter("result",       result),
            new Parameter("score",        (long)score),
            new Parameter("time",         (long)timeSeconds),
            new Parameter("game_mode",    gameMode));
#endif
    }

    public void LogWinScreen(int levelNumber, string winPopupType)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("win_screen_open",
            new Parameter("level_number",   (long)levelNumber),
            new Parameter("win_popup_type", winPopupType));
#endif
    }

    // ── Ad Events ───────────────────────────────────────────────────────────

    /// <summary>Revenue hit — fire when ad impression value is known.</summary>
    public void LogAdPaid(string placement, string adType, string network, double revenue, string precision = "estimated", string currency = "USD")
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("ad_paid",
            new Parameter(FirebaseAnalytics.ParameterAdSource,  network),
            new Parameter(FirebaseAnalytics.ParameterAdFormat,  adType),
            new Parameter("placement",  placement),
            new Parameter("type",       adType),
            new Parameter("source",     network),
            new Parameter("result",     precision),
            new Parameter(FirebaseAnalytics.ParameterCurrency, currency),
            new Parameter(FirebaseAnalytics.ParameterValue,    revenue));
#endif
    }

    public void LogAdShown(string adType, string network, string placement)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("ad_shown",
            new Parameter("type",      adType),
            new Parameter("source",    network),
            new Parameter("placement", placement));
#endif
    }

    public void LogAdOpened(string adType, string network, string placement)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("ad_opened",
            new Parameter("type",      adType),
            new Parameter("source",    network),
            new Parameter("placement", placement));
#endif
    }

    public void LogAdClosed(string adType, string network, string placement)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("ad_closed",
            new Parameter("type",      adType),
            new Parameter("source",    network),
            new Parameter("placement", placement));
#endif
    }

    public void LogAdClicked(string adType, string network, string placement)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("ad_clicked",
            new Parameter("type",      adType),
            new Parameter("source",    network),
            new Parameter("placement", placement));
#endif
    }

    public void LogAdCancelled(string adType, string network, string placement)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("ad_cancelled",
            new Parameter("type",      adType),
            new Parameter("source",    network),
            new Parameter("placement", placement));
#endif
    }

    public void LogAdLoading(string adType)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("ad_loading",
            new Parameter("type", adType));
#endif
    }

    public void LogAdLoaded(string adType, string network)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("ad_loaded",
            new Parameter("type",   adType),
            new Parameter("source", network));
#endif
    }

    public void LogAdLoadError(string adType, string network, string error)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("ad_load_error",
            new Parameter("type",   adType),
            new Parameter("source", network),
            new Parameter("result", error));
#endif
    }

    public void LogAdViewError(string adType, string network, string error)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("ad_view_error",
            new Parameter("type",   adType),
            new Parameter("source", network),
            new Parameter("result", error));
#endif
    }

    // ── IAP Events ──────────────────────────────────────────────────────────

    public void LogIapPaid(string transactionId, string productId, string name, string source, double value, string currency = "USD")
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("iap_paid",
            new Parameter("transaction_id", transactionId),
            new Parameter("item_id",        productId),
            new Parameter("name",   name),
            new Parameter("source", source),
            new Parameter(FirebaseAnalytics.ParameterCurrency, currency),
            new Parameter(FirebaseAnalytics.ParameterValue,    value));
#endif
    }

    // ── Currency Events ─────────────────────────────────────────────────────

    public void LogCurrencySpend(int amount, string source)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("currency_spend",
            new Parameter("amount", (long)amount),
            new Parameter("source", source));
#endif
    }

    public void LogCurrencyEarn(int amount, string source)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("currency_earn",
            new Parameter("amount", (long)amount),
            new Parameter("source", source));
#endif
    }

    // ── UI / Navigation Events ───────────────────────────────────────────────

    public void LogButtonHit(string buttonName, string buttonCategory)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("button_hit",
            new Parameter("name",     buttonName),
            new Parameter("category", buttonCategory));
#endif
    }

    public void LogScreenView(string screenName)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent(FirebaseAnalytics.EventScreenView,
            new Parameter(FirebaseAnalytics.ParameterScreenName, screenName));
#endif
    }

    // ── Login Event ─────────────────────────────────────────────────────────

    public void LogLogin(string platform)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent(FirebaseAnalytics.EventLogin,
            new Parameter(FirebaseAnalytics.ParameterMethod, platform));
#endif
    }

    public void LogLogout()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("logout");
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 🎮 GAME EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogTutorialBegin()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("tutorial_begin");
#endif
    }

    public void LogTutorialComplete()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("tutorial_complete");
#endif
    }

    public void LogPostScore(long score, int level = 0)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("post_score",
            new Parameter(FirebaseAnalytics.ParameterScore, score),
            new Parameter(FirebaseAnalytics.ParameterLevel, (long)level));
#endif
    }

    public void LogUnlockAchievement(string achievementId, string achievementName)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("unlock_achievement",
            new Parameter("achievement_id", achievementId),
            new Parameter("achievement_name", achievementName));
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 🏎️ RACE RELATED EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogRaceStarted(int trackId, string trackName, string raceMode, string carName, int playerLevel)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("race_started",
            new Parameter("track_id", (long)trackId),
            new Parameter("track_name", trackName),
            new Parameter("race_mode", raceMode),
            new Parameter("car_name", carName),
            new Parameter("player_level", (long)playerLevel));
#endif
    }

    public void LogRaceCompleted(int trackId, string trackName, string result, long timeSeconds, int position, int carUsed)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("race_completed",
            new Parameter("track_id", (long)trackId),
            new Parameter("track_name", trackName),
            new Parameter("result", result),
            new Parameter("time_seconds", timeSeconds),
            new Parameter("position", (long)position),
            new Parameter("car_used", (long)carUsed));
#endif
    }

    public void LogRaceAbandoned(int trackId, string trackName, long timeInRace)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("race_abandoned",
            new Parameter("track_id", (long)trackId),
            new Parameter("track_name", trackName),
            new Parameter("time_in_race", timeInRace));
#endif
    }

    public void LogRaceFailed(int trackId, string trackName, string failReason)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("race_failed",
            new Parameter("track_id", (long)trackId),
            new Parameter("track_name", trackName),
            new Parameter("fail_reason", failReason));
#endif
    }

    public void LogPositionFinished(int position, long timeSeconds, int trackId)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("position_finished",
            new Parameter("position", (long)position),
            new Parameter("time_seconds", timeSeconds),
            new Parameter("track_id", (long)trackId));
#endif
    }

    public void LogNitroUsed(int trackId, int nitroCount)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("nitro_used",
            new Parameter("track_id", (long)trackId),
            new Parameter("nitro_count", (long)nitroCount));
#endif
    }

    public void LogCrashOccurred(int trackId, string obstacleType, int lapNumber)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("crash_occurred",
            new Parameter("track_id", (long)trackId),
            new Parameter("obstacle_type", obstacleType),
            new Parameter("lap_number", (long)lapNumber));
#endif
    }

    public void LogBestLapRecorded(int trackId, long lapTimeMs)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("best_lap_recorded",
            new Parameter("track_id", (long)trackId),
            new Parameter("lap_time_ms", lapTimeMs));
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 🚗 CAR & GARAGE EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogCarPurchased(string carName, string carClass, long price, string currency = "USD")
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("car_purchased",
            new Parameter("car_name", carName),
            new Parameter("car_class", carClass),
            new Parameter(FirebaseAnalytics.ParameterValue, (double)price),
            new Parameter(FirebaseAnalytics.ParameterCurrency, currency));
#endif
    }

    public void LogCarUpgraded(string carName, string upgradePart, int upgradeLevel, long creditSpent)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("car_upgraded",
            new Parameter("car_name", carName),
            new Parameter("upgrade_part", upgradePart),
            new Parameter("upgrade_level", (long)upgradeLevel),
            new Parameter("credit_spent", creditSpent));
#endif
    }

    public void LogCarSelected(string carName, string carClass)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("car_selected",
            new Parameter("car_name", carName),
            new Parameter("car_class", carClass));
#endif
    }

    public void LogCarUnlocked(string carName, string carClass, string unlockType)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("car_unlocked",
            new Parameter("car_name", carName),
            new Parameter("car_class", carClass),
            new Parameter("unlock_type", unlockType)); // "level", "reward", "purchase"
#endif
    }

    public void LogBlueprintCollected(string carName, int blueprintCount)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("blueprint_collected",
            new Parameter("car_name", carName),
            new Parameter("blueprint_count", (long)blueprintCount));
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 💰 ECONOMY & STORE EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogInAppPurchase(string itemId, string itemName, double value, string currency = "USD")
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent(FirebaseAnalytics.EventPurchase,
            new Parameter(FirebaseAnalytics.ParameterItemID, itemId),
            new Parameter(FirebaseAnalytics.ParameterItemName, itemName),
            new Parameter(FirebaseAnalytics.ParameterValue, value),
            new Parameter(FirebaseAnalytics.ParameterCurrency, currency));
#endif
    }

    public void LogCreditsSpent(long creditsAmount, string spentOn)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("credits_spent",
            new Parameter("credits_amount", creditsAmount),
            new Parameter("spent_on", spentOn));
#endif
    }

    public void LogTokensSpent(long tokensAmount, string spentOn)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("tokens_spent",
            new Parameter("tokens_amount", tokensAmount),
            new Parameter("spent_on", spentOn));
#endif
    }

    public void LogDailyRewardClaimed(long rewardAmount, string rewardType)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("daily_reward_claimed",
            new Parameter("reward_amount", rewardAmount),
            new Parameter("reward_type", rewardType)); // "credits", "tokens", "blueprint"
#endif
    }

    public void LogAdWatchedForReward(long rewardAmount, string rewardType)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("ad_watched_for_reward",
            new Parameter("reward_amount", rewardAmount),
            new Parameter("reward_type", rewardType));
#endif
    }

    public void LogOfferViewed(string offerId, string offerName, double offerValue)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("offer_viewed",
            new Parameter("offer_id", offerId),
            new Parameter("offer_name", offerName),
            new Parameter(FirebaseAnalytics.ParameterValue, offerValue));
#endif
    }

    public void LogOfferPurchased(string offerId, string offerName, double offerValue, string currency = "USD")
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("offer_purchased",
            new Parameter("offer_id", offerId),
            new Parameter("offer_name", offerName),
            new Parameter(FirebaseAnalytics.ParameterValue, offerValue),
            new Parameter(FirebaseAnalytics.ParameterCurrency, currency));
#endif
    }

    public void LogPackOpened(string packType, int itemsCount)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("pack_opened",
            new Parameter("pack_type", packType),
            new Parameter("items_count", (long)itemsCount));
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 👥 MULTIPLAYER EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogMultiplayerJoined(string raceType, int playersCount)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("multiplayer_joined",
            new Parameter("race_type", raceType),
            new Parameter("players_count", (long)playersCount));
#endif
    }

    public void LogMultiplayerCompleted(string raceType, int finalPosition, long raceTimeSeconds)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("multiplayer_completed",
            new Parameter("race_type", raceType),
            new Parameter("final_position", (long)finalPosition),
            new Parameter("race_time_seconds", raceTimeSeconds));
#endif
    }

    public void LogMultiplayerLeft(string raceType, long timeInRace)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("multiplayer_left",
            new Parameter("race_type", raceType),
            new Parameter("time_in_race", timeInRace));
#endif
    }

    public void LogFriendChallenged(string friendId, int level)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("friend_challenged",
            new Parameter("friend_id", friendId),
            new Parameter(FirebaseAnalytics.ParameterLevel, (long)level));
#endif
    }

    public void LogClubJoined(string clubName, int clubId)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("club_joined",
            new Parameter("club_name", clubName),
            new Parameter("club_id", (long)clubId));
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 📱 ENGAGEMENT EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogSettingsOpened()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("settings_opened");
#endif
    }

    public void LogShareTriggered(string shareContent)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent(FirebaseAnalytics.EventShare,
            new Parameter("content_type", shareContent));
#endif
    }

    public void LogPushNotificationReceived(string notificationTitle)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("push_notification_received",
            new Parameter("notification_title", notificationTitle));
#endif
    }

    public void LogPushNotificationOpened(string notificationTitle)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("push_notification_opened",
            new Parameter("notification_title", notificationTitle));
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 👤 USER PROPERTIES
    // ═══════════════════════════════════════════════════════════════════════════

    public void SetUserId(string id)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.SetUserId(id);
#endif
    }

    public void SetUserProperty(string name, string value)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.SetUserProperty(name, value);
#endif
    }

    public void SetPlayerLevel(int level)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        SetUserProperty("player_level", level.ToString());
#endif
    }

    public void SetIsVipUser(bool isVip)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        SetUserProperty("is_vip_user", isVip.ToString());
#endif
    }

    public void SetPreferredCarClass(string carClass)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        SetUserProperty("preferred_car_class", carClass);
#endif
    }

    public void SetTotalRaces(int raceCount)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        SetUserProperty("total_races", raceCount.ToString());
#endif
    }

    public void SetCountry(string countryCode)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        SetUserProperty("country", countryCode);
#endif
    }

    public void SetDeviceType(string deviceType)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        SetUserProperty("device_type", deviceType);
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // ⚡ POWERUP EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogPowerUpCollected(string powerUpType, int trackId, long powerUpPosition)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("powerup_collected",
            new Parameter("powerup_type", powerUpType), // nitro, shield, missile, mine, shunt, barge, thunder
            new Parameter("track_id", (long)trackId),
            new Parameter("position", powerUpPosition));
#endif
    }

    public void LogPowerUpUsed(string powerUpType, string targetType, int trackId)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("powerup_used",
            new Parameter("powerup_type", powerUpType),
            new Parameter("target_type", targetType), // enemy, obstacle, none
            new Parameter("track_id", (long)trackId));
#endif
    }

    public void LogPowerUpActivated(string powerUpType, string activationMethod)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("powerup_activated",
            new Parameter("powerup_type", powerUpType),
            new Parameter("activation_method", activationMethod)); // tap, automatic, collision
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 🗺️ OPEN WORLD & EXPLORATION EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogOpenWorldEntered(string mapName, string gameMode)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("open_world_entered",
            new Parameter("map_name", mapName),
            new Parameter("game_mode", gameMode)); // free_roam, challenge, exploration
#endif
    }

    public void LogOpenWorldExited(string mapName, long timeSpentSeconds, int distanceTraveled)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("open_world_exited",
            new Parameter("map_name", mapName),
            new Parameter("time_spent_seconds", timeSpentSeconds),
            new Parameter("distance_traveled", (long)distanceTraveled));
#endif
    }

    public void LogPointOfInterestDiscovered(string poiName, string poiType, string mapName)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("poi_discovered",
            new Parameter("poi_name", poiName),
            new Parameter("poi_type", poiType), // landmark, shortcut, collectible, challenge
            new Parameter("map_name", mapName));
#endif
    }

    public void LogCollectibleCollected(string collectibleType, string mapName, long totalCollected)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("collectible_collected",
            new Parameter("collectible_type", collectibleType),
            new Parameter("map_name", mapName),
            new Parameter("total_collected", totalCollected));
#endif
    }

    public void LogMapUnlocked(string mapName, string unlockType)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("map_unlocked",
            new Parameter("map_name", mapName),
            new Parameter("unlock_type", unlockType)); // level_reward, purchase, event
#endif
    }

    public void LogShortcutDiscovered(string shortcutName, string mapName)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("shortcut_discovered",
            new Parameter("shortcut_name", shortcutName),
            new Parameter("map_name", mapName));
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 🎨 CAR CUSTOMIZATION & PAINT EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogCarPaintChanged(string carName, string colorName, bool isPremium)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("car_paint_changed",
            new Parameter("car_name", carName),
            new Parameter("color_name", colorName),
            new Parameter("is_premium", isPremium ? "yes" : "no"));
#endif
    }

    public void LogCarLiveryApplied(string carName, string liveryName, bool isPremium)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("car_livery_applied",
            new Parameter("car_name", carName),
            new Parameter("livery_name", liveryName),
            new Parameter("is_premium", isPremium ? "yes" : "no"));
#endif
    }

    public void LogCarModApplied(string carName, string modType, int modLevel)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("car_mod_applied",
            new Parameter("car_name", carName),
            new Parameter("mod_type", modType), // engine, suspension, turbo, body
            new Parameter("mod_level", (long)modLevel));
#endif
    }

    public void LogWheelChanged(string carName, string wheelName, bool isPremium)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("wheel_changed",
            new Parameter("car_name", carName),
            new Parameter("wheel_name", wheelName),
            new Parameter("is_premium", isPremium ? "yes" : "no"));
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 🏆 CHALLENGE & TOURNAMENT EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogChallengeStarted(string challengeName, string challengeType, int difficultyLevel)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("challenge_started",
            new Parameter("challenge_name", challengeName),
            new Parameter("challenge_type", challengeType), // time_trial, elimination, combo, drift
            new Parameter("difficulty_level", (long)difficultyLevel));
#endif
    }

    public void LogChallengeCompleted(string challengeName, bool success, long timeSeconds, int score)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("challenge_completed",
            new Parameter("challenge_name", challengeName),
            new Parameter("success", success ? "yes" : "no"),
            new Parameter("time_seconds", timeSeconds),
            new Parameter("score", (long)score));
#endif
    }

    public void LogChallegeFailed(string challengeName, string failReason, long timeSeconds)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("challenge_failed",
            new Parameter("challenge_name", challengeName),
            new Parameter("fail_reason", failReason),
            new Parameter("time_seconds", timeSeconds));
#endif
    }

    public void LogTournamentJoined(string tournamentName, int tournamentId, int entryFee)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("tournament_joined",
            new Parameter("tournament_name", tournamentName),
            new Parameter("tournament_id", (long)tournamentId),
            new Parameter("entry_fee", (long)entryFee));
#endif
    }

    public void LogTournamentCompleted(string tournamentName, int finalPosition, long prizeAmount)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("tournament_completed",
            new Parameter("tournament_name", tournamentName),
            new Parameter("final_position", (long)finalPosition),
            new Parameter("prize_amount", prizeAmount));
#endif
    }

    public void LogTournamentAbandoned(string tournamentName, long timeInTournament)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("tournament_abandoned",
            new Parameter("tournament_name", tournamentName),
            new Parameter("time_in_tournament", timeInTournament));
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 🎯 GARAGE & CUSTOMIZATION EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogGarageOpened(string fromScreen)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("garage_opened",
            new Parameter("from_screen", fromScreen)); // mainmenu, race_select, pause_menu
#endif
    }

    public void LogGarageSectionViewed(string sectionName)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("garage_section_viewed",
            new Parameter("section_name", sectionName)); // cars, upgrades, customization, paint
#endif
    }

    public void LogEngineUpgraded(string carName, int upgradeLevel, long creditSpent)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("engine_upgraded",
            new Parameter("car_name", carName),
            new Parameter("upgrade_level", (long)upgradeLevel),
            new Parameter("credit_spent", creditSpent));
#endif
    }

    public void LogSuspensionUpgraded(string carName, int upgradeLevel, long creditSpent)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("suspension_upgraded",
            new Parameter("car_name", carName),
            new Parameter("upgrade_level", (long)upgradeLevel),
            new Parameter("credit_spent", creditSpent));
#endif
    }

    public void LogArmorUpgraded(string carName, int upgradeLevel, long creditSpent)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("armor_upgraded",
            new Parameter("car_name", carName),
            new Parameter("upgrade_level", (long)upgradeLevel),
            new Parameter("credit_spent", creditSpent));
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 📊 PERFORMANCE & STATISTICS EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogHighScoreAchieved(long newHighScore, string trackName)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("high_score_achieved",
            new Parameter("high_score", newHighScore),
            new Parameter("track_name", trackName));
#endif
    }

    public void LogAchievementUnlocked(string achievementId, string achievementName)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("achievement_unlocked",
            new Parameter("achievement_id", achievementId),
            new Parameter("achievement_name", achievementName));
#endif
    }

    public void LogMilestoneReached(string milestoneType, int milestoneValue)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("milestone_reached",
            new Parameter("milestone_type", milestoneType), // races_won, cars_unlocked, level
            new Parameter("milestone_value", (long)milestoneValue));
#endif
    }

    public void LogSessionEndWithStats(long totalTimeSeconds, int racesCompleted, long totalScores, int carsUsed)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("session_end_stats",
            new Parameter("total_time_seconds", totalTimeSeconds),
            new Parameter("races_completed", (long)racesCompleted),
            new Parameter("total_scores", totalScores),
            new Parameter("cars_used", (long)carsUsed));
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 💬 SOCIAL & COMMUNICATION EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogFriendAdded(string friendId)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("friend_added",
            new Parameter("friend_id", friendId));
#endif
    }

    public void LogMessageSent(string messageType)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("message_sent",
            new Parameter("message_type", messageType)); // text, invite, challenge
#endif
    }

    public void LogInviteSent(string inviteType, string recipientId)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("invite_sent",
            new Parameter("invite_type", inviteType), // race, tournament, club
            new Parameter("recipient_id", recipientId));
#endif
    }

    public void LogInviteAccepted(string inviteType)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("invite_accepted",
            new Parameter("invite_type", inviteType));
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 🎁 REWARDS & SEASONAL EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogSeasonStarted(string seasonName, int seasonNumber)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("season_started",
            new Parameter("season_name", seasonName),
            new Parameter("season_number", (long)seasonNumber));
#endif
    }

    public void LogSeasonPassPurchased(string seasonName, double price)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("season_pass_purchased",
            new Parameter("season_name", seasonName),
            new Parameter(FirebaseAnalytics.ParameterValue, price));
#endif
    }

    public void LogSeasonRewardClaimed(string seasonName, string rewardType, long rewardValue)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("season_reward_claimed",
            new Parameter("season_name", seasonName),
            new Parameter("reward_type", rewardType), // car, credits, tokens, paint
            new Parameter("reward_value", rewardValue));
#endif
    }

    public void LogEventParticipated(string eventName, string eventType)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("event_participated",
            new Parameter("event_name", eventName),
            new Parameter("event_type", eventType)); // limited_time, special, seasonal
#endif
    }

    public void LogEventCompleted(string eventName, bool success, long timeSeconds)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("event_completed",
            new Parameter("event_name", eventName),
            new Parameter("success", success ? "yes" : "no"),
            new Parameter("time_seconds", timeSeconds));
#endif
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // 🔧 GAME PERFORMANCE & DEBUG EVENTS
    // ═══════════════════════════════════════════════════════════════════════════

    public void LogPerformanceIssue(string issueType, float fpsValue, string deviceName)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("performance_issue",
            new Parameter("issue_type", issueType), // low_fps, lag, crash, stutter
            new Parameter("fps_value", (long)fpsValue),
            new Parameter("device_name", deviceName));
#endif
    }

    public void LogGameCrashed(string crashReason, string stackTrace)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("game_crashed",
            new Parameter("crash_reason", crashReason),
            new Parameter("stack_trace", stackTrace.Substring(0, Mathf.Min(100, stackTrace.Length))));
#endif
    }

    public void LogFeatureToggled(string featureName, bool isEnabled)
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseAnalytics.LogEvent("feature_toggled",
            new Parameter("feature_name", featureName),
            new Parameter("is_enabled", isEnabled ? "yes" : "no"));
#endif
    }
}
