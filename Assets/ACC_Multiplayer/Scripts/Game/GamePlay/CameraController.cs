using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Move and rotation camera controller
/// </summary>

public class CameraController :Singleton<CameraController>
{
	[SerializeField] List<CameraPreset> CamerasPreset = new List<CameraPreset>();   //Camera presets
    [SerializeField] CarController OverrideCar;

	[Header("Nitro Framing")]
	[SerializeField] float NitroForwardFrameDistance = 1.1f;
	[SerializeField] float NitroFrameInSmoothTime = 0.75f;
	[SerializeField] float NitroFrameOutSmoothTime = 0.9f;

	int ActivePresetIndex = -1;
	public CameraPreset ActivePreset { get; private set; }

	CarController TargetCar { get { return OverrideCar?? GameController.PlayerCar; } }
	GameController GameController { get { return GameController.Instance; } }

	float SqrMinDistance;
	int CurrentFrame = 0;

	// Smoothed velocity for jitter-free look-ahead
	Vector3 m_SmoothedVelocity;
	// SmoothDamp reference velocity for position
	Vector3 m_PositionDampVelocity;
	float m_NitroFrameAmount;
	float m_NitroFrameVelocity;
	bool m_NitroFrameActive;

	const float MaxCameraDeltaTime = 0.05f;

	// The target point uses smoothed velocity so high-speed jitter is eliminated
	Vector3 m_TargetPoint;
	Vector3 TargetPoint
	{
		get
		{
			if (CurrentFrame != Time.frameCount)
			{
				if (!OverrideCar && GameController == null || TargetCar == null)
				{
					return transform.position;
				}
				Vector3 lookAhead = m_SmoothedVelocity * ActivePreset.VelocityMultiplier;
				if (ActivePreset.MaxVelocityLookAhead > 0f)
				{
					lookAhead = Vector3.ClampMagnitude (lookAhead, ActivePreset.MaxVelocityLookAhead);
				}

				m_TargetPoint = lookAhead;
				m_TargetPoint += TargetCar.transform.position;
				if (m_NitroFrameAmount > 0.001f)
				{
					m_TargetPoint -= TargetCar.transform.forward * m_NitroFrameAmount;
				}

				CurrentFrame = Time.frameCount;
			}
			return m_TargetPoint;
		}
	}

	protected override void AwakeSingleton ()
	{
		CamerasPreset.ForEach (c => c.CameraHolder.SetActive (false));

		ActivePresetIndex = GameOptions.ActiveCameraIndex;
		UpdateActiveCamera ();
	}

	private IEnumerator Start ()
	{
		while (!OverrideCar && (GameController == null || TargetCar == null))
		{
			yield return null;
		}
		m_SmoothedVelocity = TargetCar.RB.velocity;
		transform.position = TargetPoint;
		ActivePreset.CameraHolder.rotation = TargetCar.transform.rotation;
	}

	// Input polling stays in Update so key detection is not missed
	private void Update ()
	{
	}

	// LateUpdate runs AFTER physics & car movement — eliminates one-frame lag jitter
	private void LateUpdate ()
	{
		if (!OverrideCar && (GameController == null || TargetCar == null)) return;
		if (ActivePreset == null) return;

		float deltaTime = Mathf.Min (Time.deltaTime, MaxCameraDeltaTime);
		UpdateNitroFraming (deltaTime);

		// Smooth raw velocity before using it as look-ahead offset.
		// VelocitySmoothing: lower = smoother (less twitchy), higher = more responsive.
		// Exponential smoothing keeps the same feel at 30/60 FPS and during heavy-track frame spikes.
		float velocityT = 1f - Mathf.Exp (-ActivePreset.VelocitySmoothing * deltaTime);
		m_SmoothedVelocity = Vector3.Lerp (
			m_SmoothedVelocity,
			TargetCar.RB.velocity,
			velocityT);
		CurrentFrame = -1;

		if (ActivePreset.EnableRotation)
		{
			var position = transform.position.ZeroHeight ();
			var target = TargetPoint.ZeroHeight ();

			if ((position - target).sqrMagnitude >= SqrMinDistance)
			{
				Quaternion rotation = Quaternion.LookRotation (target - position, Vector3.up);
				float rotationT = 1f - Mathf.Exp (-ActivePreset.SetRotationSpeed * deltaTime);
				ActivePreset.CameraHolder.rotation = Quaternion.Lerp (
					ActivePreset.CameraHolder.rotation,
					rotation,
					rotationT);
			}
		}

		Vector3 targetPoint = TargetPoint;

		// SmoothDamp gives physically smooth follow without overshoot or frame-rate dependency
		transform.position = Vector3.SmoothDamp (
			transform.position,
			targetPoint,
			ref m_PositionDampVelocity,
			ActivePreset.PositionSmoothTime,
			ActivePreset.MaxFollowSpeed,
			deltaTime);

		ClampCameraLag (targetPoint);
	}

	void UpdateNitroFraming (float deltaTime)
	{
		float targetAmount = m_NitroFrameActive ? NitroForwardFrameDistance : 0f;
		float smoothTime = m_NitroFrameActive ? NitroFrameInSmoothTime : NitroFrameOutSmoothTime;
		m_NitroFrameAmount = Mathf.SmoothDamp (
			m_NitroFrameAmount,
			targetAmount,
			ref m_NitroFrameVelocity,
			Mathf.Max (0.01f, smoothTime),
			Mathf.Infinity,
			deltaTime);

		if (!m_NitroFrameActive && m_NitroFrameAmount < 0.01f)
		{
			m_NitroFrameAmount = 0f;
			m_NitroFrameVelocity = 0f;
		}
	}

	void ClampCameraLag (Vector3 targetPoint)
	{
		if (ActivePreset.MaxPositionLag <= 0f)
		{
			return;
		}

		Vector3 offset = transform.position - targetPoint;
		float distance = offset.magnitude;
		if (distance <= ActivePreset.MaxPositionLag)
		{
			return;
		}

		transform.position = targetPoint + offset.normalized * ActivePreset.MaxPositionLag;
		m_PositionDampVelocity = Vector3.zero;
	}

	public void SetNextCamera ()
	{
		ActivePresetIndex = MathExtentions.LoopClamp (ActivePresetIndex + 1, 0, CamerasPreset.Count);
		GameOptions.ActiveCameraIndex = ActivePresetIndex;
		UpdateActiveCamera ();
	}

	public void SetNitroFramingActive (bool active)
	{
		m_NitroFrameActive = active;
		CurrentFrame = -1;
	}

	public void UpdateActiveCamera ()
	{
		if (ActivePreset != null)
		{
			ActivePreset.CameraHolder.SetActive (false);
		}

		ActivePreset = CamerasPreset[ActivePresetIndex];
		ActivePreset.CameraHolder.SetActive (true);

		SqrMinDistance = ActivePreset.MinDistanceForRotation * ActivePreset.MinDistanceForRotation;
		m_PositionDampVelocity = Vector3.zero;
		if (TargetCar != null)
		{
			m_SmoothedVelocity = TargetCar.RB.velocity;
		}

		if (ActivePreset.EnableRotation && (TargetPoint - transform.position).sqrMagnitude >= SqrMinDistance)
		{
			Quaternion rotation = Quaternion.LookRotation (TargetPoint - transform.position, Vector3.up);
			ActivePreset.CameraHolder.rotation = rotation;
		}
	}

	private void OnDrawGizmosSelected ()
	{
        if (Application.isPlaying)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere (TargetPoint, 1);
            Gizmos.color = Color.white;
        }
	}

	[System.Serializable]
	public class CameraPreset
	{
		public Transform CameraHolder;                      // Parent of camera.

		[Header("Position Following")]
		[Tooltip("SmoothDamp time in seconds. Lower = tighter follow (0.05), Higher = floatier (0.3)")]
		public float PositionSmoothTime = 0.12f;            // Replaces SetPositionSpeed — more physically accurate
		[Tooltip("Max speed the camera can travel. Prevents rubber-banding on teleport.")]
		public float MaxFollowSpeed = 120f;
		[Tooltip("Maximum root lag from the car target. Keeps acceleration from opening a visible gap.")]
		public float MaxPositionLag = 0.35f;

		[Header("Look-ahead")]
		[Tooltip("How far ahead of the car the camera looks (based on velocity).")]
		public float VelocityMultiplier = 0.15f;
		[Tooltip("Caps speed look-ahead so FPS drops do not make the camera pulse closer/farther.")]
		public float MaxVelocityLookAhead = 18f;
		[Tooltip("How fast the look-ahead velocity smooths out. Lower = smoother (3), Higher = snappier (10).")]
		public float VelocitySmoothing = 5f;

		[Header("Rotation")]
		public bool EnableRotation;
		public float MinDistanceForRotation = 0.1f;         // Min distance to avoid spin at rest.
		public float SetRotationSpeed = 3f;

		// Legacy field kept so existing serialized data isn't lost in the Inspector
		[HideInInspector] public float SetPositionSpeed = 1;
	}
}
