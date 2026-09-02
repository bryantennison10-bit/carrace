using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Helper class for managing ad-unlock functionality.
/// Provides static methods for easy access to ad-unlock operations.
/// </summary>
public static class AdUnlockHelper
{
	/// <summary>
	/// Gets the total ads watched for a specific item.
	/// </summary>
	public static int GetAdsWatched(LockedContent item)
	{
		return PlayerProfile.GetAdsWatchedForItem(item);
	}

	/// <summary>
	/// Gets how many more ads are needed to unlock an item.
	/// </summary>
	public static int GetRemainingAds(LockedContent item)
	{
		return item.GetRemainingAdsNeeded();
	}

	/// <summary>
	/// Returns true if item can be unlocked by watching ads.
	/// </summary>
	public static bool IsUnlockableByAds(LockedContent item)
	{
		return item.GetUnlockType == LockedContent.UnlockType.UnlockByAds;
	}

	/// <summary>
	/// Returns true if item is already unlocked via ads.
	/// </summary>
	public static bool IsUnlockedByAds(LockedContent item)
	{
		return item.IsUnlocked && item.GetUnlockType == LockedContent.UnlockType.UnlockByAds;
	}

	/// <summary>
	/// Returns progress as a string like "1/3 ads watched".
	/// </summary>
	public static string GetProgressString(LockedContent item)
	{
		if (item.GetUnlockType != LockedContent.UnlockType.UnlockByAds)
			return "";

		int watched = GetAdsWatched(item);
		int needed = item.GetAdsNeededCount;
		return string.Format("{0}/{1} ads watched", watched, needed);
	}

	/// <summary>
	/// Manually add an ad watch (for testing purposes - consider wrapping in #if UNITY_EDITOR).
	/// </summary>
	public static void AddAdWatch(LockedContent item)
	{
		item.OnAdWatched();
	}

	/// <summary>
	/// Reset ad watch count for an item (for testing).
	/// </summary>
	public static void ResetAdsWatched(LockedContent item)
	{
		PlayerProfile.SetAdsWatchedForItem(item, 0);
	}

	/// <summary>
	/// Log detailed ad unlock information for debugging.
	/// </summary>
	public static void LogDebugInfo(LockedContent item)
	{
		if (item == null)
		{
			Debug.LogError("AdUnlockHelper: Item is null!");
			return;
		}

		Debug.Log($"===== AD UNLOCK DEBUG INFO: {item.name} =====");
		Debug.Log($"Unlock Type: {item.GetUnlockType}");
		
		if (item.GetUnlockType == LockedContent.UnlockType.UnlockByAds)
		{
			int watched = GetAdsWatched(item);
			int needed = item.GetAdsNeededCount;
			bool isUnlocked = item.IsUnlocked;
			
			Debug.Log($"Ads Watched: {watched}/{needed}");
			Debug.Log($"Is Unlocked: {isUnlocked}");
			Debug.Log($"Can Watch Ad: {!isUnlocked && watched < needed}");
		}
		Debug.Log("=====================================");
	}
}
