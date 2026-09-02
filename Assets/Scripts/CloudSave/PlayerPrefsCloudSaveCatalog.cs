using System.Collections.Generic;
using GameBalance;
using UnityEngine;

public static class PlayerPrefsCloudSaveCatalog
{
    public static List<PlayerPrefsCloudSaveEntry> CaptureCurrent()
    {
        var entries = new List<PlayerPrefsCloudSaveEntry>();
        var seen = new HashSet<string>();

        foreach (string key in BuildIntKeys())
            AddInt(entries, seen, key);

        foreach (string key in BuildFloatKeys())
            AddFloat(entries, seen, key);

        foreach (string key in BuildStringKeys())
            AddString(entries, seen, key);

        return entries;
    }

    public static void Apply(PlayerPrefsCloudSaveData data)
    {
        if (data == null || data.entries == null)
            return;

        foreach (var entry in data.entries)
        {
            if (entry == null || string.IsNullOrEmpty(entry.key))
                continue;

            switch (entry.type)
            {
                case PlayerPrefsCloudSaveValueType.Int:
                    PlayerPrefs.SetInt(entry.key, entry.intValue);
                    break;
                case PlayerPrefsCloudSaveValueType.Float:
                    PlayerPrefs.SetFloat(entry.key, entry.floatValue);
                    break;
                case PlayerPrefsCloudSaveValueType.String:
                    PlayerPrefs.SetString(entry.key, entry.stringValue ?? string.Empty);
                    break;
            }
        }

        PlayerPrefs.Save();
    }

    static IEnumerable<string> BuildIntKeys()
    {
        yield return C.MutePrefName;
        yield return C.SfxMutePrefName;
        yield return C.EnableAIName;
        yield return C.QualityPrefName;
        yield return C.ControlPrefName;
        yield return C.CameraIndexPrefName;
        yield return C.ArrowControlPrefName;
        yield return C.SteerControlPrefName;
        yield return C.AccelerometrControlPrefName;
        yield return C.TotalScorePrefName;
        yield return C.BestScorePrefName;
        yield return C.Money;
        yield return "SavedCarIndex";
        yield return "LastPlayedTrackIndex";
        yield return "TracksPlayedTotal";
        yield return "RacesCompleted";
        yield return "HasPlayedBefore";
        yield return "TutorialStarted";
        yield return "TutorialCompleted";
        yield return "TutorialComplete";
        yield return "NickNamePromptHandled";
        yield return "FPSCounterEnabled";
        yield return "BoostTokens";
        yield return "FreePowerups";
        yield return "BoostTokenActive";
        yield return "FreePowerupActive";
        yield return "PendingFreePowerup";
        yield return "WR_Days";
        yield return "WR_Claimed";
        yield return "DM_Races";
        yield return "DM_First";
        yield return "DM_Podium";
        yield return "DM_PUC";
        yield return "DM_PUU";
        yield return "DM_MP";
        yield return "DM_PR_Any";
        yield return "FreeReward.FirstRaceCompleted";
        yield return "SpecialEvent_RewardClaimed";
        yield return "SpecialEvent_PendingRaceIdx";
        yield return "SpecialEvent_RaceInProgress";
        yield return "HasDownloadedSharedAssets";
        yield return "SharedAssetsTrackFlagsBackfilled";

        for (int i = 0; i < 3; i++)
        {
            yield return string.Format("DM_MID_{0}", i);
            yield return string.Format("DM_CLMD_{0}", i);
            yield return string.Format("DM_RWRD_{0}", i);
            yield return string.Format("DM_RWRD_M_{0}", i);
        }

        for (int i = 0; i < 8; i++)
            yield return string.Format("DM_PR_{0}", i);

        for (int i = 0; i < 8; i++)
            yield return string.Format("SpecialEvent_Race{0}_Completed", i);

        foreach (var content in BuildKnownContent())
        {
            if (content == null)
                continue;

            yield return string.Format("{0}_{1}", content.name, C.Bought);
            yield return string.Format("{0}_{1}", content.name, "AdsWatched");
        }

        foreach (var track in BuildKnownTracks())
        {
            if (track == null)
                continue;

            yield return string.Format("{0}_{1}", track.name, C.Comleted);
            yield return string.Format("{0}_{1}", track.name, C.Top3Completed);
            yield return string.Format("{0}_{1}", C.BestPositionPrefName, track.name);

            if (!string.IsNullOrEmpty(track.AddressableKey))
                yield return "Track_Downloaded_" + track.AddressableKey;
        }

        foreach (var car in BuildKnownCars())
        {
            if (car == null)
                continue;

            yield return string.Format("{0}_{1}", C.CarColorIndex, car.name);
        }
    }

    static IEnumerable<string> BuildFloatKeys()
    {
        yield return C.TimeInRacePrefName;
        yield return C.TotalDistance;
        yield return "DM_StartDist";

        for (int i = 0; i < 3; i++)
            yield return string.Format("DM_PROG_{0}", i);

        foreach (var track in BuildKnownTracks())
        {
            if (track == null)
                continue;

            yield return string.Format("{0}_{1}", C.BestRaceTimePrefName, track.name);
            yield return string.Format("{0}_{1}", C.BestLapTimePrefName, track.name);
        }

        foreach (string key in BuildOpenWorldFloatKeys())
            yield return key;
    }

    static IEnumerable<string> BuildStringKeys()
    {
        yield return C.NickName;
        yield return C.ServerToken;
        yield return C.BestScorePrefName + "_car";
        yield return "WR_WeekStart";
        yield return "DM_Date";
        yield return "DM_Tracks";
        yield return "FreeReward.NextPopupUtcTicks";
        yield return "MainMenuUI_SeenUnlockedTracks_v1";
        yield return "SpecialEvent_StartDate";
    }

    static IEnumerable<string> BuildOpenWorldFloatKeys()
    {
        string[] modes = { "SinglePlayer", "Multiplayer", "OW" };
        string[] suffixes = { "_PX", "_PY", "_PZ", "_RX", "_RY", "_RZ", "_RW" };

        foreach (string mode in modes)
        {
            foreach (string suffix in suffixes)
                yield return "OpenWorld_Last_" + mode + suffix;
        }
    }

    static IEnumerable<TrackPreset> BuildKnownTracks()
    {
        if (B.GameSettings == null || B.GameSettings.Tracks == null)
            yield break;

        foreach (var track in B.GameSettings.Tracks)
            if (track != null)
                yield return track;
    }

    static IEnumerable<CarPreset> BuildKnownCars()
    {
        var seen = new HashSet<CarPreset>();

        if (B.GameSettings != null && B.GameSettings.DefaultRegimeSettings != null)
        {
            foreach (var car in B.GameSettings.DefaultRegimeSettings.AvailableCars)
                if (car != null && seen.Add(car))
                    yield return car;
        }

        if (B.MultiplayerSettings != null && B.MultiplayerSettings.AvailableCarsForMultiplayer != null)
        {
            foreach (var car in B.MultiplayerSettings.AvailableCarsForMultiplayer)
                if (car != null && seen.Add(car))
                    yield return car;
        }

        foreach (var track in BuildKnownTracks())
        {
            if (track.RegimeSettings == null || track.RegimeSettings.AvailableCars == null)
                continue;

            foreach (var car in track.RegimeSettings.AvailableCars)
                if (car != null && seen.Add(car))
                    yield return car;
        }
    }

    static IEnumerable<LockedContent> BuildKnownContent()
    {
        var seen = new HashSet<LockedContent>();

        foreach (var track in BuildKnownTracks())
            if (track != null && seen.Add(track))
                yield return track;

        foreach (var car in BuildKnownCars())
            if (car != null && seen.Add(car))
                yield return car;
    }

    static void AddInt(List<PlayerPrefsCloudSaveEntry> entries, HashSet<string> seen, string key)
    {
        if (string.IsNullOrEmpty(key) || !seen.Add(key) || !PlayerPrefs.HasKey(key))
            return;

        entries.Add(new PlayerPrefsCloudSaveEntry
        {
            key = key,
            type = PlayerPrefsCloudSaveValueType.Int,
            intValue = PlayerPrefs.GetInt(key)
        });
    }

    static void AddFloat(List<PlayerPrefsCloudSaveEntry> entries, HashSet<string> seen, string key)
    {
        if (string.IsNullOrEmpty(key) || !seen.Add(key) || !PlayerPrefs.HasKey(key))
            return;

        entries.Add(new PlayerPrefsCloudSaveEntry
        {
            key = key,
            type = PlayerPrefsCloudSaveValueType.Float,
            floatValue = PlayerPrefs.GetFloat(key)
        });
    }

    static void AddString(List<PlayerPrefsCloudSaveEntry> entries, HashSet<string> seen, string key)
    {
        if (string.IsNullOrEmpty(key) || !seen.Add(key) || !PlayerPrefs.HasKey(key))
            return;

        entries.Add(new PlayerPrefsCloudSaveEntry
        {
            key = key,
            type = PlayerPrefsCloudSaveValueType.String,
            stringValue = PlayerPrefs.GetString(key)
        });
    }
}
