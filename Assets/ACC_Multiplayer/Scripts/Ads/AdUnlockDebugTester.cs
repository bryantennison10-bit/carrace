using System.Collections;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR

/// <summary>
/// DEBUG TESTING SCRIPT - For testing ad-unlock system in development.
/// Add this to a test button or debug menu for easy testing.
/// Only compiles in editor mode.
/// </summary>
public class AdUnlockDebugTester : MonoBehaviour
{
	/// <summary>
	/// Test: Simulate watching an ad for the first track.
	/// </summary>
	public static void SimulateAdWatch_FirstTrack()
	{
		if (B.GameSettings.Tracks.Count == 0)
		{
			Debug.LogError("No tracks available!");
			return;
		}

		var track = B.GameSettings.Tracks[0];
		if (track.GetUnlockType != LockedContent.UnlockType.UnlockByAds)
		{
			Debug.LogWarning($"Track '{track.name}' is not set to UnlockByAds!");
			return;
		}

		AdUnlockHelper.AddAdWatch(track);
		Debug.Log($"✓ Ad watched for '{track.name}' ({AdUnlockHelper.GetProgressString(track)})");
	}

	/// <summary>
	/// Test: Unlock first track immediately (simulate watching all required ads).
	/// </summary>
	public static void UnlockFirstTrackFast()
	{
		if (B.GameSettings.Tracks.Count == 0)
		{
			Debug.LogError("No tracks available!");
			return;
		}

		var track = B.GameSettings.Tracks[0];
		if (track.GetUnlockType != LockedContent.UnlockType.UnlockByAds)
		{
			Debug.LogWarning($"Track '{track.name}' is not set to UnlockByAds!");
			return;
		}

		for (int i = 0; i < track.GetAdsNeededCount; i++)
		{
			AdUnlockHelper.AddAdWatch(track);
		}

		Debug.Log($"✓ '{track.name}' unlocked! (All {track.GetAdsNeededCount} ads watched)");
		Debug.Log($"  Is Unlocked: {track.IsUnlocked}");
	}

	/// <summary>
	/// Test: Reset all ad tracking for a track (for fresh testing).
	/// </summary>
	public static void ResetFirstTrackAds()
	{
		if (B.GameSettings.Tracks.Count == 0)
		{
			Debug.LogError("No tracks available!");
			return;
		}

		var track = B.GameSettings.Tracks[0];
		AdUnlockHelper.ResetAdsWatched(track);
		Debug.Log($"✓ Ad watch reset for '{track.name}'");
	}

	/// <summary>
	/// Test: Print detailed info for all ad-unlock items.
	/// </summary>
	public static void PrintAllAdUnlockItems()
	{
		Debug.Log("===== ALL AD-UNLOCK ITEMS =====");

		var tracks = B.GameSettings.Tracks;
		int adUnlockCount = 0;

		foreach (var track in tracks)
		{
			if (track == null) continue;

			if (track.GetUnlockType == LockedContent.UnlockType.UnlockByAds)
			{
				adUnlockCount++;
				string progress = AdUnlockHelper.GetProgressString(track);
				string unlockStatus = track.IsUnlocked ? "✓ UNLOCKED" : "🔒 LOCKED";
				Debug.Log($"{adUnlockCount}. {track.TrackName}");
				Debug.Log($"   Status: {unlockStatus}");
				Debug.Log($"   Progress: {progress}");
			}
		}

		if (adUnlockCount == 0)
		{
			Debug.LogWarning("No ad-unlock tracks found. Configure some in GameSettings.");
		}
		else
		{
			Debug.Log($"\nTotal ad-unlock items: {adUnlockCount}");
		}

		Debug.Log("==============================");
	}

	/// <summary>
	/// Test: Get current ad stats for all items.
	/// </summary>
	public static void PrintAdStats()
	{
		Debug.Log("===== AD WATCH STATISTICS =====");

		var tracks = B.GameSettings.Tracks;
		int totalAdsWatched = 0;
		int totalAdsNeeded = 0;
		int itemsAtMax = 0;

		foreach (var track in tracks)
		{
			if (track == null) continue;
			if (track.GetUnlockType != LockedContent.UnlockType.UnlockByAds) continue;

			int watched = AdUnlockHelper.GetAdsWatched(track);
			int needed = track.GetAdsNeededCount;

			totalAdsWatched += watched;
			totalAdsNeeded += needed;

			if (watched >= needed)
				itemsAtMax++;

			Debug.Log($"{track.TrackName}: {watched}/{needed}");
		}

		Debug.Log($"\nTotal: {totalAdsWatched}/{totalAdsNeeded} ads watched");
		Debug.Log($"Fully Unlocked: {itemsAtMax} items");
		Debug.Log("==============================");
	}

	/// <summary>
	/// Test: Manually set ad watch count for first track (specify exact number).
	/// </summary>
	public static void SetFirstTrackAdsToExact(int count)
	{
		if (B.GameSettings.Tracks.Count == 0)
		{
			Debug.LogError("No tracks available!");
			return;
		}

		var track = B.GameSettings.Tracks[0];
		PlayerProfile.SetAdsWatchedForItem(track, count);
		Debug.Log($"✓ Set '{track.name}' ads to {count} ({AdUnlockHelper.GetProgressString(track)})");
	}

	/// <summary>
	/// Example: Using in a debug button click handler.
	/// </summary>
	public void OnDebugButtonClicked()
	{
		// Examples - uncomment what you want to test:

		// SimulateAdWatch_FirstTrack();
		// UnlockFirstTrackFast();
		// ResetFirstTrackAds();
		PrintAllAdUnlockItems();
		// PrintAdStats();
		// SetFirstTrackAdsToExact(2);
	}
}

#endif
