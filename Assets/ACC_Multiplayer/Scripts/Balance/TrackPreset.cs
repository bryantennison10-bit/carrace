using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GameBalance
{
	[CreateAssetMenu (fileName = "Track", menuName = "GameBalance/Game/TrackPreset")]
	public class TrackPreset :LockedContent
	{
		[SerializeField] string m_TrackName;
		[SerializeField] Sprite m_TrackIcon;
		[SerializeField] Sprite m_LoadingImage;   // Full-screen image shown on the loading screen for this track
		[SerializeField] string m_SceneName;
		[SerializeField] GameController m_GameController;
		[SerializeField] int m_LapsCount = 1;
		[SerializeField] int m_AIsCount = 3;
		[SerializeField] RegimeSettings m_RegimeSettings;
		[SerializeField] float m_MoneyForFirstPlace = 5000f;
	
	[Header("Track Display Info")]
	[SerializeField] string m_Location = "";  // Location of the track (e.g., "Mumbai, India")
	[SerializeField] string m_Description = ""; // Brief description of the track

	[Header("Downloadable Track Settings")]
	[Tooltip("Is this track downloadable from Firebase (vs. built-in)")]
	[SerializeField] bool m_IsDownloadable = false;
	[Tooltip("Addressable key for downloading this track (e.g., 'Track1Scene')")]
	[SerializeField] string m_AddressableKey = "";

	public string TrackName { get { return m_TrackName; } }
	public Sprite TrackIcon { get { return m_TrackIcon; } }
	public Sprite LoadingImage { get { return m_LoadingImage; } }
	public string SceneName { get { return m_SceneName; } }
	public GameController GameController { get { return m_GameController; } }
	public int LapsCount { get { return m_LapsCount; } }
	public int AIsCount { get { return m_AIsCount; } }
	public RegimeSettings RegimeSettings { get { return m_RegimeSettings; } }
	public float MoneyForFirstPlace { get { return m_MoneyForFirstPlace; } }
	public bool IsDownloadable { get { return m_IsDownloadable; } }
	public string AddressableKey { get { return m_AddressableKey; } }
	public string Location { get { return m_Location; } }
	public string Description { get { return m_Description; } }

		public TrackPreset (string trackName, Sprite trackIcon, string sceneName,
			GameController gameController, int lapsCount, int aisCount, RegimeSettings regimeSettings,
			int money, UnlockType unlock, int price, TrackPreset completeTrackForUnlock)
		{
			m_TrackName = trackName;
			m_TrackIcon = trackIcon;
			m_SceneName = sceneName;
			m_GameController = gameController;
			m_LapsCount = lapsCount;
			m_AIsCount = aisCount;
			m_RegimeSettings = regimeSettings;
			m_MoneyForFirstPlace = money;
			Unlock = unlock;
			Price = price;
			CompleteTrackForUnlock = completeTrackForUnlock;
		}
	}
}
