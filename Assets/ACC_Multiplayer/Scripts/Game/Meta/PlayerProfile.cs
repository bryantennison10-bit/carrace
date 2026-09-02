using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GameBalance;

/// <summary>
/// For save and load player results. TODO Add save/load file.
/// </summary>
public static class PlayerProfile
{
	static void MarkCloudSaveDirty ()
	{
		FirebaseCloudSaveManager.Instance?.QueueUpload ();
	}

	public static string NickName
	{
		get
		{
			if (!PlayerPrefs.HasKey (C.NickName))
			{
				PlayerPrefs.SetString (C.NickName, string.Format ("PLYR{0:00}", Random.Range (0, 100)));
			}
			return PlayerPrefs.GetString (C.NickName);
		}
		set
		{
			if (!string.IsNullOrEmpty (value))
			{
				PlayerPrefs.SetString (C.NickName, value);
				MarkCloudSaveDirty ();
			}
		}
	}

	public static string ServerToken
	{
		get
		{
			if (!PlayerPrefs.HasKey (C.ServerToken))
			{
				return string.Empty;
			}
			return PlayerPrefs.GetString (C.ServerToken);
		}
		set
		{
			PlayerPrefs.SetString (C.ServerToken, value);
			MarkCloudSaveDirty ();
		}
	}

	public static int TotalScore
	{
		get
		{
			return PlayerPrefs.GetInt (C.TotalScorePrefName, 0);
		}
		set
		{
			PlayerPrefs.SetInt (C.TotalScorePrefName, value);
			MarkCloudSaveDirty ();
		}
	}

	public static float RaceTime
	{
		get
		{
			return PlayerPrefs.GetFloat (C.TimeInRacePrefName, 0);
		}
		set
		{
			PlayerPrefs.SetFloat (C.TimeInRacePrefName, value);
			MarkCloudSaveDirty ();
		}
	}


	public static float TotalDistance
	{
		get
		{
			return PlayerPrefs.GetFloat (C.TotalDistance, 0);
		}
		set
		{
			PlayerPrefs.SetFloat (C.TotalDistance, value);
			MarkCloudSaveDirty ();
		}
	}

	public static void SetRaceTimeForTrack (TrackPreset track, float time)
	{
		PlayerPrefs.SetFloat (string.Format ("{0}_{1}", C.BestRaceTimePrefName, track.name), time);
		MarkCloudSaveDirty ();
	}

	public static float GetRaceTimeForTrack (TrackPreset track)
	{
		return PlayerPrefs.GetFloat (string.Format ("{0}_{1}", C.BestRaceTimePrefName, track.name));
	}

	public static void SetBestLapForTrack (TrackPreset track, float time)
	{
		PlayerPrefs.SetFloat (string.Format ("{0}_{1}", C.BestLapTimePrefName, track.name), time);
		MarkCloudSaveDirty ();
	}

	public static float GetBestLapForTrack (TrackPreset track)
	{
		return PlayerPrefs.GetFloat (string.Format ("{0}_{1}", C.BestLapTimePrefName, track.name));
	}

	public static void SetBestPositionForTrack (TrackPreset track, int position)
	{
		PlayerPrefs.SetInt (string.Format ("{0}_{1}", C.BestPositionPrefName, track.name), position);
		MarkCloudSaveDirty ();
	}

	public static int GetBestPositionForTrack (TrackPreset track)
	{
		return PlayerPrefs.GetInt (string.Format ("{0}_{1}", C.BestPositionPrefName, track.name), -1);
	}

	#region Unlocked logic

	// Unlocked and money prefs logic
	// !!!ATTENTION!!! the data is not protected.
	// TODO add save protected logic.
	public static int Money
	{
		get
		{
			return PlayerPrefs.GetInt (C.Money);
		}
		set
		{
			if (Money != value)
			{
				OnMoneyChanged.SafeInvoke (value);
				PlayerPrefs.SetInt (C.Money, value);
				MarkCloudSaveDirty ();
			}
		}

	}

	public static System.Action<int> OnMoneyChanged;

	/// <summary>
	/// Event fired when an ad is watched for unlocking an item.
	/// Allows UI elements to refresh immediately instead of waiting for OnApplicationFocus.
	/// Parameter: the LockedContent item that was just unlocked via ad.
	/// </summary>
	public static System.Action<LockedContent> OnAdWatchedForItem;

	public static void SetObjectAsBought (LockedContent obj)
	{
		PlayerPrefs.SetInt (string.Format("{0}_{1}", obj.name, C.Bought), 0);
		MarkCloudSaveDirty ();
	}

	public static bool ObjectIsBought (LockedContent obj)
	{
		return PlayerPrefs.HasKey (string.Format ("{0}_{1}", obj.name, C.Bought));
	}

	public static void SetTrackAsComplited (TrackPreset track)
	{
		PlayerPrefs.SetInt (string.Format ("{0}_{1}", track.name, C.Comleted), 0);
		MarkCloudSaveDirty ();
	}

	public static bool TrackIsComplited (TrackPreset track)
	{
		return PlayerPrefs.HasKey (string.Format ("{0}_{1}", track.name, C.Comleted));
	}

	public static void SetTrackAsTop3Completed (TrackPreset track)
	{
		PlayerPrefs.SetInt (string.Format ("{0}_{1}", track.name, C.Top3Completed), 0);
		MarkCloudSaveDirty ();
	}

	public static bool TrackIsTop3Completed (TrackPreset track)
	{
		return PlayerPrefs.HasKey (string.Format ("{0}_{1}", track.name, C.Top3Completed));
	}

	/// <summary>Returns how many tracks from GameSettings have been completed (1st place) by the player.</summary>
	public static int GetCompletedTracksCount ()
	{
		int count = 0;
		foreach (var track in B.GameSettings.Tracks)
		{
			if (track != null && TrackIsComplited (track))
				count++;
		}
		return count;
	}

	/// <summary>Returns how many tracks from GameSettings are currently unlocked (accessible) by the player.</summary>
	public static int GetUnlockedTracksCount ()
	{
		int count = 0;
		foreach (var track in B.GameSettings.Tracks)
		{
			if (track != null && track.IsUnlocked)
				count++;
		}
		return count;
	}

	private const string TracksPlayedKey = "TracksPlayedTotal";

	/// <summary>Returns total number of races the player has finished (any position).</summary>
	public static int GetTracksPlayedCount ()
	{
		return PlayerPrefs.GetInt (TracksPlayedKey, 0);
	}

	/// <summary>Increments the total races-played counter by 1. Call once per race finish regardless of position.</summary>
	public static void AddTracksPlayed ()
	{
		PlayerPrefs.SetInt (TracksPlayedKey, GetTracksPlayedCount () + 1);
		PlayerPrefs.Save ();
		MarkCloudSaveDirty ();
	}

	/// <summary>Gets the number of ads watched for a specific item (for ad-unlock system).</summary>
	public static int GetAdsWatchedForItem(LockedContent item)
	{
		return PlayerPrefs.GetInt(string.Format("{0}_{1}", item.name, "AdsWatched"), 0);
	}

	/// <summary>Increments the ad watch count for a specific item.</summary>
	public static void AddAdWatchForItem(LockedContent item)
	{
		int currentCount = GetAdsWatchedForItem(item);
		PlayerPrefs.SetInt(string.Format("{0}_{1}", item.name, "AdsWatched"), currentCount + 1);
		PlayerPrefs.Save();
		MarkCloudSaveDirty ();
	}

	/// <summary>Sets the ad watch count for a specific item (useful for testing or resetting).</summary>
	public static void SetAdsWatchedForItem(LockedContent item, int count)
	{
		PlayerPrefs.SetInt(string.Format("{0}_{1}", item.name, "AdsWatched"), Mathf.Max(0, count));
		PlayerPrefs.Save();
		MarkCloudSaveDirty ();
	}

	#endregion //Unlocked logic

	#region Best score

	public static int BestScore
	{
		get
		{
			return PlayerPrefs.GetInt (C.BestScorePrefName, 0);
		}
		set
		{
			PlayerPrefs.SetInt (C.BestScorePrefName, value);
			MarkCloudSaveDirty ();
		}
	}

	public static string BestScoreCar
	{
		get
		{
			return PlayerPrefs.GetString (C.BestScorePrefName + "_car", "--");
		}
		set
		{
			PlayerPrefs.SetString (C.BestScorePrefName + "_car", value);
			MarkCloudSaveDirty ();
		}
	}

	#endregion //Best score

	#region CarParams

	public static void SetCarColor (CarPreset car, CarColorPreset color)
	{
		PlayerPrefs.SetInt (string.Format ("{0}_{1}", C.CarColorIndex, car.name), car.AvailibleColors.IndexOf (color));
		MarkCloudSaveDirty ();
	}

	public static int GetCarColorIndex (CarPreset car)
	{
		return PlayerPrefs.GetInt (string.Format ("{0}_{1}", C.CarColorIndex, car.name), 0);
	}

	public static CarColorPreset GetCarColor (CarPreset car)
	{
		return car.AvailibleColors[GetCarColorIndex (car)];
	}

	#endregion //CarParams
}
