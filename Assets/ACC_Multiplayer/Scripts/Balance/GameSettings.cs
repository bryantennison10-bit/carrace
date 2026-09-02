using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GameBalance
{
	/// <summary>
	/// Gameplay settings. TODO Add new regimes.
	/// </summary>

	[CreateAssetMenu (fileName = "GameSettings", menuName = "GameBalance/Settings/GameSettings")]

	public class GameSettings :ScriptableObject
	{
		[SerializeField] string m_MainMenuSceneName = "MainMenuScene";
		[SerializeField] RegimeSettings m_DefaultRegimeSettings;
		[SerializeField] RegimeSettings m_RaceRegimeSettings;
		[SerializeField] DriftRegimeSettings m_DriftRegimeSettings;
		[SerializeField] List<TrackPreset> m_Tracks = new List<TrackPreset>();
		[SerializeField] List<string> m_BotNames = new List<string>()
		{
			"Aarav(b)", "Vivaan(b)", "Reyansh(b)", "Advik(b)",
			"Arjun(b)", "Kabir(b)", "Ishaan(b)", "Dhruv(b)",
			"Ayaan(b)", "Vihaan(b)", "Rudra(b)", "Atharv(b)",
			"Krishna(b)", "Aryan(b)", "Shaurya(b)", "Yuvan(b)",
			"Anaya(b)", "Aadhya(b)", "Kiara(b)", "Myra(b)",
			"Saanvi(b)", "Anika(b)", "Avni(b)", "Ira(b)",
			"Diya(b)", "Tara(b)", "Riya(b)", "Aarohi(b)",
			"Naira(b)", "Kavya(b)", "Meera(b)", "Siya(b)",
			"Arnav(b)", "Laksh(b)", "Neil(b)", "Rohan(b)",
			"Kian(b)", "Pranav(b)", "Dev(b)", "Veer(b)",
			"Tanvi(b)", "Navya(b)", "Ishita(b)", "Aanya(b)",
			"Mahika(b)", "Trisha(b)", "Vanya(b)", "Sara(b)",
		};

		public string MainMenuSceneName { get { return m_MainMenuSceneName; } }
		public RegimeSettings DefaultRegimeSettings { get { return m_DefaultRegimeSettings; } }
		public RegimeSettings RaceRegimeSettings { get { return m_RaceRegimeSettings; } }
		public DriftRegimeSettings DriftRegimeSettings { get { return m_DriftRegimeSettings; } }
		public List<string> BotNames { get { return m_BotNames; } }
		public List<TrackPreset> Tracks
		{
			get
			{
				m_Tracks.RemoveAll (t => t == null);
				return m_Tracks;
			}
		}

		public void AddAvailableTrack (TrackPreset track)
		{
			m_Tracks.Add (track);
			m_Tracks.RemoveAll (t => t == null);

#if UNITY_EDITOR

			UnityEditor.EditorUtility.SetDirty (this);
			UnityEditor.AssetDatabase.SaveAssets ();

#endif
		}
	}

}
