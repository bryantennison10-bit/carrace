using Photon.Pun;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Professional AAA-quality car sound controller with layered engine sounds and smooth transitions
/// </summary>

[RequireComponent (typeof (CarController))]
public class CarSoundController :MonoBehaviour
{
	[System.Serializable]
	public class EngineLayer
	{
		public AudioClip OnClip;
		public AudioClip OffClip;
		[HideInInspector] public AudioSource OnSource;
		[HideInInspector] public AudioSource OffSource;
		public float MinRPM;
		public float MaxRPM;
		[Range(0f, 1f)] public float BaseVolume = 1f;
	}

	[Header("Engine Sound Layers")]
	[SerializeField] AudioClip StartupClip;
	[SerializeField] [Range(0f, 1f)] float StartupVolume = 1f;
	[SerializeField] EngineLayer IdleLayer;
	[SerializeField] EngineLayer LowLayer;
	[SerializeField] EngineLayer HighLayer;
	[SerializeField] EngineLayer MaxRPMLayer;
	
	[Header("Engine Settings")]
	[SerializeField] AudioClip EngineBackFireClip;
	[SerializeField] float CrossfadeSpeed = 8f; // Smoother transitions to reduce noise
	[SerializeField] float ThrottleResponseSpeed = 6f; // Balanced throttle response
	[SerializeField] float PitchVariation = 0.2f;
	[SerializeField] float MinPitch = 0.75f; // Slightly higher for cleaner idle
	[SerializeField] float MaxPitch = 1.3f; // Further reduced to tame high RPM
	[SerializeField] [Range(1f, 3f)] float PitchCurveExponent = 1.5f; // Even softer curve
	[SerializeField] [Range(1f, 3f)] float VolumeCurveExponent = 1.4f; // Gentler volume curve

	[Header("Volume Boost (use AudioMixer)")]
	[SerializeField] AudioMixerGroup EngineMixerGroup;
	[SerializeField, Range(0f, 3f)] float CarVolumeMultiplier = 1f;

	[Header("Slip sounds")]
	[SerializeField] AudioSource SlipSource;
	[SerializeField] float MinSlipSound = 0.15f;
	[SerializeField] float MaxSlipForSound = 1f;
	[SerializeField, Range(0f, 3f)] float SlipVolumeMultiplier = 1f;
	// Below this speed (KPH) the skid sound is suppressed, otherwise tiny residual
	// wheel slip at a crawl keeps the screech loop playing constantly.
	[SerializeField] float MinSpeedForSlipSoundKph = 5f;

	CarController CarController;
	List<EngineLayer> AllLayers;
	float[] NormalizedBlends; // cached scratch buffer — per-frame normalized layer blends, avoids GC
	AudioSource StartupSource;
	AudioSource BackfireSource;
	
	float CurrentThrottleInput;
	bool HasPlayedStartup;
	bool IsLocalPlayer;
	float VolumeMultiplier = 1f;

	float MaxRPM { get { return CarController.GetMaxRPM; } }
	float EngineRPM { get { return CarController.EngineRPM; } }

	private void Awake ()
	{
		//For load the prefab in the select car menu.
		if (GameController.InMainMenuScene)
		{
			// Stop all audio sources on this object
			AudioSource[] allSources = GetComponentsInChildren<AudioSource>();
			foreach (var source in allSources)
			{
				source.Stop();
				source.enabled = false;
			}
			this.enabled = false;
			return;
		}

		CarController = GetComponent<CarController> ();
		CarController.BackFireAction += PlayBackfire;
		
		// Check if this is the local player
		// AI cars = no UserControl component; remote photon cars = !photonView.IsMine
		PhotonView photonView = GetComponent<PhotonView>();
		bool hasUserControl = GetComponent<UserControl>() != null;
		IsLocalPlayer = hasUserControl || (photonView != null && photonView.IsMine);
		
		// AI/remote cars: 50% volume (half of player)
		VolumeMultiplier = IsLocalPlayer ? 1f : 0.5f;
		
		// Configure SlipSource 3D range for AI cars
		if (!IsLocalPlayer && SlipSource != null)
		{
			SlipSource.spatialBlend = 1f;
			SlipSource.minDistance = 1f;
			SlipSource.maxDistance = 10f;
			SlipSource.rolloffMode = AudioRolloffMode.Logarithmic;
		}
		
		// Initialize engine layers
		InitializeEngineLayers();
	}
	
	void Start()
	{
		// Only play sounds during actual gameplay, not in menus
		if (GameController.InMainMenuScene)
		{
			return;
		}
		
		// Wait for cinematic to complete before playing startup sound
		StartCoroutine(WaitForCinematicThenStartup());
	}
	
	IEnumerator WaitForCinematicThenStartup()
	{
		// Find PreRaceCinematic in the scene
		PreRaceCinematic cinematic = FindObjectOfType<PreRaceCinematic>();
		
		float timeout = 10f; // Safety timeout
		float elapsed = 0f;
		
		if (cinematic != null)
		{
			// Wait while cinematic is playing (with timeout)
			while (cinematic.IsCinematicPlaying && elapsed < timeout)
			{
				elapsed += Time.deltaTime;
				yield return null;
			}
			
			// Wait a bit more for smooth transition
			yield return new WaitForSeconds(0.3f);
		}
		
		// Always start engine sounds
		if (StartupClip != null && !HasPlayedStartup)
		{
			yield return StartCoroutine(PlayStartupSound());
		}
		else
		{
			// No startup clip or already played, start engine layers immediately
			yield return StartCoroutine(StartEngineLayers());
		}
	}

	void InitializeEngineLayers()
	{
		AllLayers = new List<EngineLayer>();
		
		// RPM ranges — each pair overlaps by exactly one 20%-wide fade zone so the
		// linear normalization below produces a perfect 1:1 crossfade with no gap.
		//   Idle  : 0   – 35 %   fade zone 0–7 % and 28–35 %
		//   Low   : 28  – 63 %   fade zone 28–35 % and 56–63 %
		//   High  : 56  – 91 %   fade zone 56–63 % and 84–91 %
		//   MaxRPM: 84  – 119 %  fade zone 84–91 % (matches High fade-out exactly)
		// Previously MaxRPM started at 88 %, leaving a 4 % gap (84–88 %) where only
		// the High layer played but got normalized to 1.0 — audible as a stall before
		// MaxRPM kicked in. Starting at 84 % removes that gap entirely.
		SetupLayer(IdleLayer,    0f,              MaxRPM * 0.35f);
		SetupLayer(LowLayer,     MaxRPM * 0.28f,  MaxRPM * 0.63f);
		SetupLayer(HighLayer,    MaxRPM * 0.56f,  MaxRPM * 0.91f);
		SetupLayer(MaxRPMLayer,  MaxRPM * 0.84f,  MaxRPM * 1.19f);
		
		// Create startup and backfire sources
		if (StartupClip != null)
		{
			StartupSource = CreateAudioSource("Startup", false);
			StartupSource.clip = StartupClip;
		}
		
		if (EngineBackFireClip != null)
		{
			BackfireSource = CreateAudioSource("Backfire", false);
		}
	}

	void SetupLayer(EngineLayer layer, float minRPM, float maxRPM)
	{
		if (layer == null) return;
		
		// Set RPM ranges if not manually configured
		if (layer.MinRPM == 0 && layer.MaxRPM == 0)
		{
			layer.MinRPM = minRPM;
			layer.MaxRPM = maxRPM;
		}
		
		// Create audio sources for on and off clips (don't play yet - wait for cinematic)
		if (layer.OnClip != null)
		{
			layer.OnSource = CreateAudioSource("On", true);
			layer.OnSource.clip = layer.OnClip;
			layer.OnSource.volume = 0;
			// Don't play yet - will start after cinematic
		}
		
		if (layer.OffClip != null)
		{
			layer.OffSource = CreateAudioSource("Off", true);
			layer.OffSource.clip = layer.OffClip;
			layer.OffSource.volume = 0;
			// Don't play yet - will start after cinematic
		}
		
		AllLayers.Add(layer);
	}

	AudioSource CreateAudioSource(string name, bool loop)
	{
		GameObject go = new GameObject("Engine_" + name);
		go.transform.SetParent(transform);
		go.transform.localPosition = Vector3.zero;
		
		AudioSource source = go.AddComponent<AudioSource>();
		source.loop = loop;
		source.playOnAwake = false;
		source.spatialBlend = 1f; // Full 3D sound for realistic distance effect
		source.minDistance = IsLocalPlayer ? 1f : 1f;
		source.maxDistance = IsLocalPlayer ? 50f : 10f; // AI cars only audible when very close
		source.rolloffMode = AudioRolloffMode.Logarithmic; // More realistic falloff
		source.dopplerLevel = 0.3f;
		source.spread = 45f; // Add some spread for realism
		
		if (EngineMixerGroup != null)
			source.outputAudioMixerGroup = EngineMixerGroup;
		
		return source;
	}

	IEnumerator PlayStartupSound()
	{
		HasPlayedStartup = true;
		
		if (StartupSource != null && StartupClip != null)
		{
			StartupSource.volume = StartupVolume * VolumeMultiplier * CarVolumeMultiplier;
			StartupSource.Play();
			yield return new WaitForSeconds(StartupClip.length);
		}
		
		// Start engine layers after startup sound completes
		yield return StartCoroutine(StartEngineLayers());
	}
	
	IEnumerator StartEngineLayers()
	{
		HasPlayedStartup = true;
		
		// Start all engine layer audio sources
		if (AllLayers != null && AllLayers.Count > 0)
		{
			foreach (var layer in AllLayers)
			{
				if (layer == null) continue;
				
				if (layer.OnSource != null) 
				{
					layer.OnSource.volume = 0f; // Start at 0, will lerp up
					layer.OnSource.Play();
				}
				if (layer.OffSource != null) 
				{
					layer.OffSource.volume = 0f; // Start at 0, will lerp up
					layer.OffSource.Play();
				}
			}
		}
		
		yield return null;
	}

	void Update ()
	{
		if (!HasPlayedStartup) return;
		if (CarController == null) return;
		
		// Get throttle input (CurrentAcceleration from CarController)
		float targetThrottle = Mathf.Abs(CarController.GetCurrentAcceleration);
		CurrentThrottleInput = Mathf.Lerp(CurrentThrottleInput, targetThrottle, ThrottleResponseSpeed * Time.deltaTime);
		
		// Update engine layers
		UpdateEngineLayers();
		
		// Update slip sounds
		UpdateSlipSounds();
	}

	void UpdateEngineLayers()
	{
		float rpmPercent = EngineRPM / MaxRPM;
		int count = AllLayers.Count;

		// Cache scratch buffer sized to current layer list (rare reallocation).
		if (NormalizedBlends == null || NormalizedBlends.Length < count)
			NormalizedBlends = new float[count];

		// Pass 1 — raw per-layer blend from RPM ranges + sum.
		// This number alone is unreliable: if two layer ranges overlap (and they
		// do, intentionally, for smooth handover), two layers can both report 1.0
		// in the overlap → audible "double sound" at full volume. Normalization
		// below fixes that regardless of how the per-car inspector ranges look.
		float totalRaw = 0f;
		for (int i = 0; i < count; i++)
		{
			var layer = AllLayers[i];
			if (layer == null) { NormalizedBlends[i] = 0f; continue; }
			float raw = CalculateLayerBlend(EngineRPM, layer.MinRPM, layer.MaxRPM);
			NormalizedBlends[i] = raw;
			totalRaw += raw;
		}

		// Pass 2 — linear normalize so sum of volumes = 1.0 at every RPM point.
		// Equal-power (sqrt) pushed two overlapping layers to 70.7% each = 141% total,
		// which was audible as simultaneous layer bleed. Linear keeps the sum at 1.0.
		if (totalRaw > 1e-6f)
		{
			float inv = 1f / totalRaw;
			for (int i = 0; i < count; i++)
				NormalizedBlends[i] = NormalizedBlends[i] * inv;
		}

		// Pass 3 — apply normalized blend to each source's volume/pitch.
		float throttleCurve = Mathf.Pow(CurrentThrottleInput, VolumeCurveExponent);
		float offThrottle = 1f - CurrentThrottleInput;

		for (int i = 0; i < count; i++)
		{
			var layer = AllLayers[i];
			if (layer == null) continue;

			float layerBlend = NormalizedBlends[i];

			if (layer.OnSource != null)
			{
				float onVolume = layerBlend * throttleCurve * layer.BaseVolume * VolumeMultiplier * CarVolumeMultiplier;
				layer.OnSource.volume = Mathf.Lerp(layer.OnSource.volume, onVolume, CrossfadeSpeed * Time.deltaTime);
				layer.OnSource.pitch = CalculatePitch(rpmPercent, layer);
			}

			if (layer.OffSource != null)
			{
				float offVolume = layerBlend * offThrottle * layer.BaseVolume * VolumeMultiplier * CarVolumeMultiplier;
				layer.OffSource.volume = Mathf.Lerp(layer.OffSource.volume, offVolume, CrossfadeSpeed * Time.deltaTime);
				layer.OffSource.pitch = CalculatePitch(rpmPercent, layer);
			}
		}
	}

	float CalculateLayerBlend(float currentRPM, float minRPM, float maxRPM)
	{
		// 20% fade zone for every layer — combined with the RPM ranges above this
		// makes adjacent layer fade-out and fade-in zones identical in width and
		// position, so their raw blends always sum to exactly 1.0 in any transition
		// region (no normalization correction needed, but kept as a safety net).
		float fadeZone = (maxRPM - minRPM) * 0.2f;

		if (currentRPM < minRPM)
		{
			return 0f;
		}
		else if (currentRPM < minRPM + fadeZone)
		{
			// Fade in
			return (currentRPM - minRPM) / fadeZone;
		}
		else if (currentRPM < maxRPM - fadeZone)
		{
			// Full volume
			return 1f;
		}
		else if (currentRPM < maxRPM)
		{
			// Fade out
			return (maxRPM - currentRPM) / fadeZone;
		}
		else
		{
			return 0f;
		}
	}

	float CalculatePitch(float rpmPercent, EngineLayer layer)
	{
		// Apply exponential curve for more realistic RPM feel
		float exponentialRPM = Mathf.Pow(rpmPercent, PitchCurveExponent);
		float basePitch = Mathf.Lerp(MinPitch, MaxPitch, exponentialRPM);
		
		// Layer-specific pitch variations for smoother sound
		float layerVariation = 1f;
		if (layer == IdleLayer) layerVariation = 0.92f; // Cleaner idle
		else if (layer == LowLayer) layerVariation = 0.96f;
		else if (layer == HighLayer) layerVariation = 1.03f;
		else if (layer == MaxRPMLayer) layerVariation = 1.02f; // Minimal variation to avoid irritation
		
		// No per-frame random variation — 0.2% range is imperceptible and wastes CPU
		return basePitch * layerVariation;
	}

	void UpdateSlipSounds()
	{
		//Slip sound logic
		if (CarController.CurrentMaxSlip > MinSlipSound && CarController.SpeedInHour > MinSpeedForSlipSoundKph)
		{
			if (B.LayerSettings.BrakingGroundMask.LayerInMask (CarController.Wheels[CarController.CurrentMaxSlipWheelIndex].GetHit.collider.gameObject.layer))
			{
				SlipSource.clip = B.SoundSettings.GroundSlip;
			}
			else
			{
				SlipSource.clip = B.SoundSettings.AsphaltSlip;
			}

			if (!SlipSource.isPlaying)
			{
				SlipSource.Play ();
			}
			// Clamp01 so big slip values don't push the multiplied volume past 1
			// (Unity clamps the AudioSource value itself, but the unclamped chain
			// makes the multiplier knobs misleading and saturates audibly).
			var slipVolumeProcent = Mathf.Clamp01(CarController.CurrentMaxSlip / MaxSlipForSound);
			// Global skid attenuation — skids were dominating the engine + ambient
			// mix at full slip. Halving here applies uniformly across every car
			// without having to edit each prefab's SlipVolumeMultiplier.
			const float SkidLoudnessCeiling = 0.5f;
			SlipSource.volume = Mathf.Lerp(SlipSource.volume, slipVolumeProcent * SkidLoudnessCeiling * SlipVolumeMultiplier * VolumeMultiplier * CarVolumeMultiplier, Time.deltaTime * 5f);
			SlipSource.pitch = Mathf.Clamp (slipVolumeProcent, 0.75f, 1);
		}
		else
		{
			if (SlipSource.isPlaying)
			{
				SlipSource.volume = Mathf.Lerp(SlipSource.volume, 0f, Time.deltaTime * 8f);
				if (SlipSource.volume < 0.01f)
				{
					SlipSource.Stop();
				}
			}
		}
	}

	void PlayBackfire ()
	{
		if (BackfireSource != null && EngineBackFireClip != null)
		{
			GameOptions.PlaySfxOneShot(BackfireSource, EngineBackFireClip, 0.7f * VolumeMultiplier * CarVolumeMultiplier);
		}
	}
}
