using UnityEngine;

/// <summary>
/// Manages Unity quality settings (shadows, textures, AA, etc.)
/// Post-process effects are handled by PostProcessQualityController in Track scene
/// </summary>
public class QualitySettingsManager : MonoBehaviour
{
	public enum QualityLevel
	{
		Low    = 0,
		Medium = 1,
		Ultra  = 2
	}

	// Event fired when quality changes (for PostProcessQualityController)
	public static event System.Action<int> OnQualityChanged;

	private static QualitySettingsManager instance;
	public static QualitySettingsManager Instance => instance;

	private void Awake()
	{
		if (instance == null)
		{
			instance = this;
			DontDestroyOnLoad(gameObject);
		}
		else if (instance != this)
		{
			Destroy(gameObject);
			return;
		}
	}

	// ----------------------------------------------------------
	// PUBLIC API
	// ----------------------------------------------------------

	public void SetLowQuality()    => SetQualityLevel((int)QualityLevel.Low);
	public void SetMediumQuality() => SetQualityLevel((int)QualityLevel.Medium);
	public void SetUltraQuality()  => SetQualityLevel((int)QualityLevel.Ultra);

	public void SetQualityLevel(int index)
	{
		if (QualitySettings.GetQualityLevel() != index)
			QualitySettings.SetQualityLevel(index, true);
		PlayerPrefs.SetInt(C.QualityPrefName, index);
		OnQualityChanged?.Invoke(index);
	}

	/// <summary>
	/// Canonical reader. Migrates legacy "QualityLevel" key on first call so existing installs
	/// don't lose their saved quality choice when the duplicate key was removed.
	/// </summary>
	public static int GetCurrentQualityLevel()
	{
		if (PlayerPrefs.HasKey(C.QualityPrefName))
			return PlayerPrefs.GetInt(C.QualityPrefName);
		// One-time migration from the old duplicate key.
		if (PlayerPrefs.HasKey("QualityLevel"))
		{
			int legacy = PlayerPrefs.GetInt("QualityLevel");
			PlayerPrefs.SetInt(C.QualityPrefName, legacy);
			PlayerPrefs.DeleteKey("QualityLevel");
			return legacy;
		}
		return (int)QualityLevel.Low;
	}
	public static string GetCurrentQualityName() => ((QualityLevel)GetCurrentQualityLevel()).ToString();

}
