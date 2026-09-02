using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// FX and sounds effects.
/// </summary>
public class FXController :Singleton<FXController>
{

	[Header("Particles settings")]
	[SerializeField] ParticleSystem AsphaltSmokeParticles;      //Asphalt smoke (Gray).
	[SerializeField] ParticleSystem GroundSmokeParticles;       //Ground smoke (Brown).
	[SerializeField] ParticleSystem SparkParticles;             //Sparks on collision.
	[SerializeField] LayerMask TrackMask;                       //Asphalt track mask.
	[SerializeField] LayerMask GroundMask;                      //Ground mask.
	[SerializeField] float MinCollisionSpeedForSparks = 5f;     //Min relative speed (m/s) to show sparks.
	[SerializeField] bool UseRuntimeWheelSmoke = true;          //Bypass scene/material overrides with generated smoke.
	[SerializeField] int WheelSmokeEmitCount = 2;

	[Header("Trail settings")]
	[SerializeField] TrailRenderer TrailRef;                    //Trail ref, The lifetime of the tracks is configured in it.
	[SerializeField] Transform TrailsHolder;                    //Parent for copy of TrailRef.

	[Header("Sound settings")]
	[SerializeField] AudioSource AudioSourceRef;                //AudioSource ref.
	[SerializeField] Transform SoundsHolder;                    //Parent for copy of AudioSourceRef.
	[SerializeField] int MaxAudioSources = 10;                  //Max pool AudioSources.
	[SerializeField] float MinTimeBetweenSounds = 1f;

	ParticleSystem RuntimeAsphaltSmokeParticles;
	ParticleSystem RuntimeGroundSmokeParticles;
	Material RuntimeSmokeMaterial;

	protected override void AwakeSingleton ()
	{
		//Hide ref objects.
		TrailRef.gameObject.SetActive (false);
		AudioSourceRef.gameObject.SetActive (false);
		EnsureParticleSystemReady (AsphaltSmokeParticles);
		EnsureParticleSystemReady (GroundSmokeParticles);
		CreateRuntimeWheelSmoke ();
	}

	#region Particles

	public ParticleSystem GetAspahaltParticles { get { return AsphaltSmokeParticles; } }
	public ParticleSystem GetGroundParticles { get { return GroundSmokeParticles; } }
	public ParticleSystem GetSparkParticles { get { return SparkParticles; } }

	/// <summary>
	/// Emits wheel smoke at the skid point and re-enables scene-overridden particle refs if needed.
	/// </summary>
	public void EmitWheelSmoke (int surfaceLayer, Vector3 position, float intensity = 1f)
	{
		var particles = GetSmokeParticles (surfaceLayer);
		if (!particles)
			return;

		EnsureParticleSystemReady (particles);
		intensity = Mathf.Clamp (intensity, 0.5f, 3f);

		var emitParams = new ParticleSystem.EmitParams ();
		emitParams.position = position;
		emitParams.velocity = new Vector3 (UnityEngine.Random.Range (-0.25f, 0.25f), UnityEngine.Random.Range (0.45f, 1.0f), UnityEngine.Random.Range (-0.25f, 0.25f)) * Mathf.Lerp (1f, 1.35f, (intensity - 1f) / 2f);
		emitParams.startSize = UnityEngine.Random.Range (0.85f, 1.45f) * Mathf.Lerp (1f, 1.45f, (intensity - 1f) / 2f);
		emitParams.startLifetime = UnityEngine.Random.Range (0.55f, 0.95f) * Mathf.Lerp (1f, 1.25f, (intensity - 1f) / 2f);

		int count = Mathf.Max (1, Mathf.RoundToInt (WheelSmokeEmitCount * intensity));

		particles.Emit (emitParams, count);
	}

	/// <summary>
	/// Returns a particle system based on the surface layer.
	/// </summary>
	/// <param name="layer">Surface layer</param>
	/// <returns></returns>
	public ParticleSystem GetParticles (int layer)
	{
		if (GroundMask.LayerInMask (layer))
		{
			return GroundSmokeParticles;
		}

		return AsphaltSmokeParticles;
	}

	ParticleSystem GetSmokeParticles (int layer)
	{
		if (!UseRuntimeWheelSmoke)
			return GetParticles (layer);

		if (GroundMask.LayerInMask (layer) && RuntimeGroundSmokeParticles)
			return RuntimeGroundSmokeParticles;

		if (RuntimeAsphaltSmokeParticles)
			return RuntimeAsphaltSmokeParticles;

		return GetParticles (layer);
	}

	void CreateRuntimeWheelSmoke ()
	{
		if (!UseRuntimeWheelSmoke)
			return;

		RuntimeSmokeMaterial = CreateRuntimeSmokeMaterial ();
		RuntimeAsphaltSmokeParticles = CreateRuntimeSmokeSystem ("Runtime Asphalt Smoke", new Color (0.88f, 0.88f, 0.86f, 0.24f));
		RuntimeGroundSmokeParticles = CreateRuntimeSmokeSystem ("Runtime Ground Smoke", new Color (0.78f, 0.74f, 0.66f, 0.26f));
	}

	Material CreateRuntimeSmokeMaterial ()
	{
		var shader = Shader.Find ("Legacy Shaders/Particles/Alpha Blended");
		if (shader == null)
			shader = Shader.Find ("Particles/Standard Unlit");
		if (shader == null)
			shader = Shader.Find ("Sprites/Default");
		if (shader == null)
			return null;

		var material = new Material (shader);
		material.name = "Runtime Wheel Smoke Material";
		material.renderQueue = 3000;
		return material;
	}

	ParticleSystem CreateRuntimeSmokeSystem (string systemName, Color color)
	{
		var smokeObject = new GameObject (systemName);
		smokeObject.transform.SetParent (transform, false);
		smokeObject.layer = gameObject.layer;

		var particles = smokeObject.AddComponent<ParticleSystem> ();
		var main = particles.main;
		main.loop = false;
		main.playOnAwake = false;
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.startLifetime = new ParticleSystem.MinMaxCurve (0.55f, 0.95f);
		main.startSpeed = new ParticleSystem.MinMaxCurve (0.15f, 0.45f);
		main.startSize = new ParticleSystem.MinMaxCurve (0.85f, 1.45f);
		main.startRotation = new ParticleSystem.MinMaxCurve (-Mathf.PI, Mathf.PI);
		main.startColor = color;
		main.maxParticles = 1200;

		var emission = particles.emission;
		emission.enabled = false;

		var shape = particles.shape;
		shape.enabled = true;
		shape.shapeType = ParticleSystemShapeType.Sphere;
		shape.radius = 0.15f;

		var velocity = particles.velocityOverLifetime;
		velocity.enabled = true;
		velocity.space = ParticleSystemSimulationSpace.World;
		velocity.y = new ParticleSystem.MinMaxCurve (0.25f, 0.75f);
		velocity.x = new ParticleSystem.MinMaxCurve (-0.15f, 0.15f);
		velocity.z = new ParticleSystem.MinMaxCurve (-0.15f, 0.15f);

		var colorOverLifetime = particles.colorOverLifetime;
		colorOverLifetime.enabled = true;
		var gradient = new Gradient ();
		gradient.SetKeys (
			new[] {
				new GradientColorKey (new Color (color.r, color.g, color.b), 0f),
				new GradientColorKey (new Color (color.r, color.g, color.b), 1f)
			},
			new[] {
				new GradientAlphaKey (0f, 0f),
				new GradientAlphaKey (color.a, 0.15f),
				new GradientAlphaKey (0f, 1f)
			}
		);
		colorOverLifetime.color = gradient;

		var sizeOverLifetime = particles.sizeOverLifetime;
		sizeOverLifetime.enabled = true;
		sizeOverLifetime.size = new ParticleSystem.MinMaxCurve (1f, AnimationCurve.EaseInOut (0f, 0.75f, 1f, 1.25f));

		var renderer = particles.GetComponent<ParticleSystemRenderer> ();
		renderer.renderMode = ParticleSystemRenderMode.Billboard;
		renderer.sortingOrder = 20;
		renderer.maxParticleSize = 2f;
		if (RuntimeSmokeMaterial != null)
			renderer.material = RuntimeSmokeMaterial;

		particles.Stop (true, ParticleSystemStopBehavior.StopEmittingAndClear);
		return particles;
	}

	void EnsureParticleSystemReady (ParticleSystem particles)
	{
		if (!particles)
			return;

		if (!particles.gameObject.activeSelf)
			particles.gameObject.SetActive (true);

		var main = particles.main;
		main.simulationSpace = ParticleSystemSimulationSpace.World;

		var renderer = particles.GetComponent<ParticleSystemRenderer> ();
		if (renderer != null && !renderer.enabled)
			renderer.enabled = true;
	}

	/// <summary>
	/// Play spark particles at collision point if speed is high enough.
	/// </summary>
	public void PlaySparkEffect (CarController car, Collision collision)
	{
		if (SparkParticles == null || !car.CarIsVisible || collision == null)
			return;

		if (collision.relativeVelocity.magnitude < MinCollisionSpeedForSparks)
			return;

		SparkParticles.transform.position = collision.contacts[0].point;
		int emitCount = Mathf.RoundToInt (Mathf.Clamp (collision.relativeVelocity.magnitude * 2f, 3, 20));
		SparkParticles.Emit (emitCount);
	}

	#endregion //Particles

	#region Trail

	Queue<TrailRenderer> FreeTrails = new Queue<TrailRenderer>();

	/// <summary>
	/// Get first free trail and set start position.
	/// </summary>
	public TrailRenderer GetTrail (Vector3 startPos)
	{
		TrailRenderer trail = null;
		if (FreeTrails.Count > 0)
		{
			trail = FreeTrails.Dequeue ();
		}
		else
		{
			trail = Instantiate (TrailRef, TrailsHolder);
		}

		trail.transform.position = startPos;
		trail.gameObject.SetActive (true);

		return trail;
	}

	/// <summary>
	/// Set trail as free and wait life time.
	/// </summary>
	public void SetFreeTrail (TrailRenderer trail)
	{
		StartCoroutine (WaitVisibleTrail (trail));
	}

	/// <summary>
	/// The trail is considered busy until it disappeared.
	/// </summary>
	private IEnumerator WaitVisibleTrail (TrailRenderer trail)
	{
		trail.transform.SetParent (TrailsHolder);
		yield return new WaitForSeconds (trail.time);
		trail.Clear ();
		trail.gameObject.SetActive (false);
		FreeTrails.Enqueue (trail);
	}

	#endregion //Trail

	#region Sounds

	HashSet<CarController> InPlayingCollissionCars = new HashSet<CarController>();
	Queue<AudioSource> FreeAudioSources = new Queue<AudioSource>();
	int SourceCount = 0;


	/// <summary>
	/// Play collision sound if has free audio source.
	/// </summary>
	public void PlayCollisionSound (CarController car, Collision collision)
	{

		if (GameOptions.SfxIsMute || !car.CarIsVisible || collision == null)
			return;

		var collisionLayer = collision.gameObject.layer;

		if (InPlayingCollissionCars.Contains (car))
			return;

		AudioSource source;
		if (FreeAudioSources.Count > 0)
		{
			source = FreeAudioSources.Dequeue ();
		}
		else if (SourceCount < MaxAudioSources)
		{
			source = Instantiate (AudioSourceRef, SoundsHolder);
			source.gameObject.SetActive (true);
			SourceCount++;
		}
		else
		{
			Debug.LogWarning ("No free SoundSources");
			return;
		}

		source.transform.position = collision.contacts[0].point;
		source.clip = B.SoundSettings.GetAudioClipCollision (collisionLayer);
		var volume = Mathf.Clamp01 (collision.relativeVelocity.magnitude / B.SoundSettings.CollisionSoundMultiplier);
		source.volume = volume;
		StartCoroutine (PlaySoundCoroutine (source));

		InPlayingCollissionCars.Add (car);
		StartCoroutine (RemoveLayerFromPlaying (car));
	}


	/// <summary>
	/// To prevent fast repetition of identical sounds.
	/// </summary>
	IEnumerator RemoveLayerFromPlaying (CarController car)
	{
		yield return new WaitForSeconds (MinTimeBetweenSounds);
		InPlayingCollissionCars.Remove (car);
	}

	/// <summary>
	/// Wait playing sound.
	/// </summary>
	IEnumerator PlaySoundCoroutine (AudioSource source)
	{
		if (source.clip != null)
		{
			source.Play ();
			yield return new WaitForSeconds (source.clip.length);
		}
		FreeAudioSources.Enqueue (source);
	}

	#endregion //Sounds

}
