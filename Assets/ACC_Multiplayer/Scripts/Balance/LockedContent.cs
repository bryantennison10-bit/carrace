using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GameBalance;

#if UNITY_EDITOR
using UnityEditor;
#endif


/// <summary>
/// Components that inherit from this class have unlock logic.
/// </summary>
public class LockedContent: ScriptableObject
{
	[SerializeField, HideInInspector] protected UnlockType Unlock;
	[SerializeField, HideInInspector] protected int Price;                            //Use if UnlockType == UnlockByMoney.
	[SerializeField, HideInInspector] protected TrackPreset CompleteTrackForUnlock;   //Use if UnlockType == UnlockByTrackComleted.
	[SerializeField, HideInInspector] protected int AdsNeededCount = 3;              //Use if UnlockType == UnlockByAds.

#if UNITY_EDITOR
	[HideInInspector] public bool ShowProperty;                             //For save show in inspector state.
#endif

	public UnlockType GetUnlockType { get { return Unlock; } }
	public int GetPrice { get { return Price; } }
	public TrackPreset GetCompleteTrackForUnlock { get { return CompleteTrackForUnlock; } }
	public int GetAdsNeededCount { get { return AdsNeededCount; } }

	public bool IsUnlocked
	{
		get
		{
			switch (Unlock)
			{
				case UnlockType.UnlockByMoney:
					return PlayerProfile.ObjectIsBought (this);
				case UnlockType.UnlockByTrackComleted:
					return PlayerProfile.TrackIsComplited (CompleteTrackForUnlock);
				case UnlockType.UnlockByTrackTop3:
					return PlayerProfile.TrackIsTop3Completed (CompleteTrackForUnlock);
				case UnlockType.UnlockAfter3TracksCompleted:
					return PlayerProfile.GetUnlockedTracksCount () >= 3;
				case UnlockType.UnlockAfter5TracksCompleted:
					return PlayerProfile.GetUnlockedTracksCount () >= 5;
				case UnlockType.UnlockAfterAllTracksCompleted:
					return PlayerProfile.GetUnlockedTracksCount () >= B.GameSettings.Tracks.Count;
				case UnlockType.UnlockByAds:
					return PlayerProfile.GetAdsWatchedForItem(this) >= AdsNeededCount;
				case UnlockType.ComingSoon:
					return false;
				default:
					return true;
			}

		}
	}

	public bool CanUnlock
	{
		get
		{
			if (Unlock == UnlockType.UnlockByMoney)
			{
				return PlayerProfile.Money >= Price;
			}
			if (Unlock == UnlockType.UnlockByAds)
			{
			if (Unlock == UnlockType.ComingSoon)
			{
				return false;
			}
				return PlayerProfile.GetAdsWatchedForItem(this) < AdsNeededCount;
			}
			return false;
		}
	}

	public bool TryUnlock ()
	{
		if (Unlock == UnlockType.UnlockByMoney && PlayerProfile.Money >= Price)
		{
			PlayerProfile.Money -= Price;
			PlayerProfile.SetObjectAsBought (this);
			return true;
		}
		return false;
	}

	/// <summary>
	/// Increments the ad watch count for this item and checks if it should be unlocked.
	/// </summary>
	public void OnAdWatched()
	{
		PlayerProfile.AddAdWatchForItem(this);
		if (PlayerProfile.GetAdsWatchedForItem(this) >= AdsNeededCount)
		{
			PlayerProfile.SetObjectAsBought(this);
		}
	}

	/// <summary>
	/// Returns how many more ads need to be watched to unlock this item (for UnlockByAds type).
	/// </summary>
	public int GetRemainingAdsNeeded()
	{
		if (Unlock != UnlockType.UnlockByAds)
			return 0;
		
		int watched = PlayerProfile.GetAdsWatchedForItem(this);
		int remaining = AdsNeededCount - watched;
		return remaining > 0 ? remaining : 0;
	}

	public enum UnlockType
	{
		Unlocked,
		UnlockByMoney,
		UnlockByTrackComleted,
		UnlockByTrackTop3,
		UnlockAfter3TracksCompleted,
		UnlockAfter5TracksCompleted,
		UnlockAfterAllTracksCompleted,
		UnlockByAds,
		ComingSoon,
	}
}


#if UNITY_EDITOR
[CustomEditor (typeof (LockedContent), true)]

public class UnlockContentEditor :Editor
{
	public override void OnInspectorGUI ()
	{
		base.OnInspectorGUI();

		var lockedContent = target as LockedContent;

		lockedContent.ShowProperty = EditorGUILayout.Foldout (lockedContent.ShowProperty, new GUIContent ("Unlock logic"));

		if (lockedContent.ShowProperty)
		{
			EditorGUI.BeginChangeCheck ();

			var unlockProperty = serializedObject.FindProperty ("Unlock");
			var priceProperty = serializedObject.FindProperty ("Price");
			var trackProperty = serializedObject.FindProperty ("CompleteTrackForUnlock");
			var adsCountProperty = serializedObject.FindProperty ("AdsNeededCount");
			var indent = EditorGUI.indentLevel;

			EditorGUI.indentLevel += 1;
			EditorGUILayout.PropertyField (unlockProperty, new GUIContent ("Lock Type"));

			switch (unlockProperty.enumValueIndex)
			{
				case 1:
					EditorGUILayout.PropertyField (priceProperty, new GUIContent ("Price"));
					break;
				case 2:
					EditorGUILayout.PropertyField (trackProperty, new GUIContent ("Complete Track For Unlock"));
					break;
				case 7: // UnlockByAds
					EditorGUILayout.PropertyField (adsCountProperty, new GUIContent ("Ads Needed to Unlock"));
					break;
			}
			EditorGUI.indentLevel = indent;

			if (EditorGUI.EndChangeCheck ())
			{
				serializedObject.ApplyModifiedProperties ();
			}
		}
	}
}

#endif
