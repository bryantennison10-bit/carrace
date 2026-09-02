using System.Collections;
using System.Collections.Generic;
using UnityEngine;


/// <summary>
/// For save and load all game options (Quality, control type, camera and others).
/// </summary>
public static class GameOptions
{

	/// <summary>
	/// Load parameters.
	/// </summary>
	[RuntimeInitializeOnLoadMethod (RuntimeInitializeLoadType.AfterSceneLoad)]
	static void OnLoadScene ()
	{
		UpdateAudioMixer ();
		CurrentQuality = CurrentQuality;
	}

	#region Control

	public static event System.Action<ControlType> OnControlChanged;

	/// <summary>
	/// Control type for mobile.
	/// </summary>
	public static ControlType CurrentControl
	{
		get
		{
			return (ControlType)PlayerPrefs.GetInt (C.ControlPrefName, 0);
		}
		set
		{
			PlayerPrefs.SetInt (C.ControlPrefName, (int)value);
			OnControlChanged.SafeInvoke (value);
		}
	}

	/// <summary>
	/// Last changed camera.
	/// </summary>
	public static int ActiveCameraIndex
	{
		get
		{
			return PlayerPrefs.GetInt (C.CameraIndexPrefName, 0);
		}
		set
		{
			PlayerPrefs.SetInt (C.CameraIndexPrefName, value);
		}
	}

	#endregion //Control

	#region Quality

	public static event System.Action OnQualityChanged;

	/// <summary>
	/// Last changed quality.
	/// </summary>
	public static int CurrentQuality
	{
		get
		{
			int value;
			if (PlayerPrefs.HasKey (C.QualityPrefName))
			{
				value = PlayerPrefs.GetInt (C.QualityPrefName);
			}
			else
			{
				value = QualitySettings.GetQualityLevel ();
			}
			return value;
		}
		set
		{
			PlayerPrefs.SetInt (C.QualityPrefName, value);
			OnQualityChanged.SafeInvoke ();
			// Apply Unity quality preset and notify PostProcessQualityController
			if (QualitySettingsManager.Instance != null)
				QualitySettingsManager.Instance.SetQualityLevel(value);
			else
				QualitySettings.SetQualityLevel(value, true);
			// Set targetFrameRate based on platform + quality — see GetTargetFrameRate.
			Application.targetFrameRate = GetTargetFrameRate (value);
			Shader.globalMaximumLOD = (value + 2) * 100;
		}
	}

	/// <summary>
	/// Returns the device's actual display refresh rate (60, 90, 120, 144...).
	/// Falls back to 60 if the platform can't report it. Used as the targetFrameRate cap
	/// so high-refresh-rate phones (Z Fold 4 / S22+ / iPhone 14 Pro etc.) get full speed.
	/// </summary>
	public static int GetDisplayHz()
	{
		int hz = (int)Screen.currentResolution.refreshRateRatio.value;
		if (hz <= 0)
			hz = Screen.currentResolution.refreshRate;
		if (hz < 60)
			hz = 60;
		return hz;
	}

	/// <summary>
	/// Canonical target frame rate for a quality level. Single source of truth so
	/// GameOptions / MobileOptimizer / PostProcessQualityController / DeviceQualityDetector
	/// can never drift out of sync.
	///   Mobile  : Low = 30 FPS (battery-friendly), Medium / Ultra = 60 FPS (correct speed feel).
	///             Capped at 60 even on 90/120/144 Hz panels — sustained high-refresh 3D
	///             rendering overheats phones and triggers thermal throttling, which ends up
	///             SLOWER and hotter than a steady 60. 60 is the safe mobile ceiling.
	///   Desktop : Low = 60 FPS, Medium / Ultra = -1 (uncapped, paced by monitor VSync).
	/// </summary>
	public static int GetTargetFrameRate (int quality)
	{
#if UNITY_ANDROID || UNITY_IOS
		return (quality == 0) ? 30 : 60;
#else
		return (quality == 0) ? 60 : -1;
#endif
	}

	#endregion //Quality

	#region Audio

	static readonly Dictionary<AudioSource, bool> SfxMuteOverrides = new Dictionary<AudioSource, bool>();
	static readonly Dictionary<AudioSource, bool> MusicMuteOverrides = new Dictionary<AudioSource, bool>();
	static readonly HashSet<AudioSource> MusicSources = new HashSet<AudioSource>();
	static readonly HashSet<AudioSource> VoiceSources = new HashSet<AudioSource>();
	static readonly List<AudioSource> DeadSources = new List<AudioSource>();
	static AudioMuteUpdater AudioMuteUpdaterInstance;

	/// <summary>
	/// Last changed music mute flag. Kept for old references to the mute button.
	/// </summary>
	public static bool SoundIsMute
	{
		get { return MusicIsMute; }
		set { MusicIsMute = value; }
	}

	public static event System.Action OnMusicMuteChanged;

	public static bool MusicIsMute
	{
		get
		{
			return PlayerPrefs.GetInt (C.MutePrefName, 0) == 1;
		}
		set
		{
			PlayerPrefs.SetInt (C.MutePrefName, value ? 1 : 0);
			UpdateAudioMixer ();
			OnMusicMuteChanged.SafeInvoke ();
		}
	}

	public static bool SfxIsMute
	{
		get
		{
			return PlayerPrefs.GetInt (C.SfxMutePrefName, 0) == 1;
		}
		set
		{
			PlayerPrefs.SetInt (C.SfxMutePrefName, value ? 1 : 0);
			UpdateAudioMixer ();
		}
	}

	public static void RegisterMusicSource (AudioSource source)
	{
		if (source == null)
			return;

		MusicSources.Add (source);
		EnsureAudioMuteUpdater ();
		ApplyAudioMuteStates ();
	}

	public static void UnregisterMusicSource (AudioSource source)
	{
		if (source == null)
			return;

		RestoreSourceMute (source, MusicMuteOverrides);
		MusicSources.Remove (source);
	}

	public static void RegisterVoiceSource (AudioSource source)
	{
		if (source == null)
			return;

		VoiceSources.Add (source);
		RestoreSourceMute (source, MusicMuteOverrides);
		RestoreSourceMute (source, SfxMuteOverrides);
		source.mute = false;
		EnsureAudioMuteUpdater ();
	}

	/// <summary>
	/// Set actual snapshot.
	/// </summary>
	public static void UpdateAudioMixer ()
	{

		var snapshot = B.SoundSettings.StandartSnapshot;

		AudioListener.volume = 1f;

		if (SfxIsMute)
		{
			snapshot = B.SoundSettings.MuteSnapshot;
		}
		else
		{
			if (Mathf.Approximately (Time.timeScale, 0))
			{
				snapshot = B.SoundSettings.PauseSnapshot;
			}
		}

		snapshot.TransitionTo (0.5f);
		EnsureAudioMuteUpdater ();
		ApplyAudioMuteStates ();
	}

	public static void ApplyAudioMuteStates ()
	{
		CleanupDeadSources (MusicMuteOverrides);
		CleanupDeadSources (SfxMuteOverrides);
		CleanupDeadMusicSources ();
		CleanupDeadVoiceSources ();

		var sources = Object.FindObjectsOfType<AudioSource> ();
		foreach (var source in sources)
		{
			if (source == null)
				continue;

			if (IsVoiceSource (source))
			{
				RestoreSourceMute (source, MusicMuteOverrides);
				RestoreSourceMute (source, SfxMuteOverrides);
				source.mute = false;
				continue;
			}

			if (IsMusicSource (source))
			{
				RestoreSourceMute (source, SfxMuteOverrides);
				ApplySourceMute (source, MusicIsMute, MusicMuteOverrides);
			}
			else
			{
				RestoreSourceMute (source, MusicMuteOverrides);
				ApplySourceMute (source, SfxIsMute, SfxMuteOverrides);
			}
		}
	}

	public static void PlaySfxOneShot (AudioSource source, AudioClip clip, float volumeScale = 1f)
	{
		if (SfxIsMute || source == null || clip == null)
			return;

		source.PlayOneShot (clip, volumeScale);
	}

	public static void PlaySfxAtPoint (AudioClip clip, Vector3 position, float volume = 1f)
	{
		if (SfxIsMute || clip == null)
			return;

		AudioSource.PlayClipAtPoint (clip, position, volume);
	}

	static bool IsMusicSource (AudioSource source)
	{
		return MusicSources.Contains (source);
	}

	static bool IsVoiceSource (AudioSource source)
	{
		return VoiceSources.Contains (source);
	}

	static void ApplySourceMute (AudioSource source, bool shouldMute, Dictionary<AudioSource, bool> overrides)
	{
		if (shouldMute)
		{
			if (!overrides.ContainsKey (source))
			{
				overrides.Add (source, source.mute);
			}
			source.mute = true;
		}
		else
		{
			RestoreSourceMute (source, overrides);
		}
	}

	static void RestoreSourceMute (AudioSource source, Dictionary<AudioSource, bool> overrides)
	{
		bool originalMute;
		if (source != null && overrides.TryGetValue (source, out originalMute))
		{
			source.mute = originalMute;
			overrides.Remove (source);
		}
	}

	static void CleanupDeadSources (Dictionary<AudioSource, bool> overrides)
	{
		DeadSources.Clear ();
		foreach (var source in overrides.Keys)
		{
			if (source == null)
			{
				DeadSources.Add (source);
			}
		}

		foreach (var source in DeadSources)
		{
			overrides.Remove (source);
		}
	}

	static void CleanupDeadMusicSources ()
	{
		DeadSources.Clear ();
		foreach (var source in MusicSources)
		{
			if (source == null)
			{
				DeadSources.Add (source);
			}
		}

		foreach (var source in DeadSources)
		{
			MusicSources.Remove (source);
		}
	}

	static void CleanupDeadVoiceSources ()
	{
		DeadSources.Clear ();
		foreach (var source in VoiceSources)
		{
			if (source == null)
			{
				DeadSources.Add (source);
			}
		}

		foreach (var source in DeadSources)
		{
			VoiceSources.Remove (source);
		}
	}

	static void EnsureAudioMuteUpdater ()
	{
		if (AudioMuteUpdaterInstance != null)
			return;

		var go = new GameObject ("Audio Options Updater");
		Object.DontDestroyOnLoad (go);
		AudioMuteUpdaterInstance = go.AddComponent<AudioMuteUpdater> ();
	}

	class AudioMuteUpdater : MonoBehaviour
	{
		// Re-scans the whole scene for AudioSources (FindObjectsOfType) every interval to catch
		// newly-spawned sources. 0.1s = 10 scans/sec was needless heat — mute state isn't
		// time-critical, so 0.5s (2 scans/sec) cuts that work 5x with no perceptible difference.
		const float ApplyInterval = 0.5f;
		float nextApplyTime;

		void Update ()
		{
			if (Time.unscaledTime < nextApplyTime)
				return;

			nextApplyTime = Time.unscaledTime + ApplyInterval;
			ApplyAudioMuteStates ();
		}
	}

	#endregion //Audio

	#region Other

	public static bool EnableAI
	{
		get
		{
			return PlayerPrefs.GetInt (C.EnableAIName, 1) == 1;
		}
		set
		{
			PlayerPrefs.SetInt (C.EnableAIName, value ? 1 : 0);
		}
	}

	#endregion //Other
}
