using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using PG_Physics.Wheel;

/// <summary>
/// Wheel settings and update logic.
/// </summary>
[System.Serializable]
public struct Wheel
{
	public WheelCollider WheelCollider;
	public Transform WheelView;
	public bool IsLeftWheel; // True for left-side wheels
	public float SlipForGenerateParticle;
	public Vector3 TrailOffset;

	public float CurrentMaxSlip { get { return Mathf.Max (CurrentForwardSleep, CurrentSidewaysSleep); } }
	public float CurrentForwardSleep { get; private set; }
	public float CurrentSidewaysSleep { get; private set; }
	public WheelHit GetHit { get { return Hit; } }
	public bool StopEmitFX { get; set; }

	WheelHit Hit;
	TrailRenderer Trail;

	PG_WheelCollider m_PGWC;
	public PG_WheelCollider PG_WheelCollider
	{
		get
		{
			if (m_PGWC == null)
			{
				m_PGWC = WheelCollider.GetComponent<PG_WheelCollider> ();
			}
			if (m_PGWC == null)
			{
				m_PGWC = WheelCollider.gameObject.AddComponent<PG_WheelCollider> ();
				m_PGWC.CheckFirstEnable ();
			}
			return m_PGWC;
		}
	}

	FXController FXController { get { return FXController.Instance; } }
	Vector3 HitPoint;

	const int SmoothValuesCount = 3;

	/// <summary>
	/// Update gameplay logic.
	/// </summary>
	public void FixedUpdate ()
	{

		if (WheelCollider.GetGroundHit (out Hit))
		{
			var prevForwar = CurrentForwardSleep;
			var prevSide = CurrentSidewaysSleep;

			CurrentForwardSleep = (prevForwar + Mathf.Abs (Hit.forwardSlip)) / 2;
			CurrentSidewaysSleep = (prevSide + Mathf.Abs (Hit.sidewaysSlip)) / 2;
		}
		else
		{
			CurrentForwardSleep = 0;
			CurrentSidewaysSleep = 0;
		}
	}

	/// <summary>
	/// Update visual logic (Transform, FX).
	/// </summary>
	public void UpdateVisual (bool carIsVisible, bool emitSmoke = true, float smokeIntensity = 1f, bool allowSkidFX = true)
	{
		if (carIsVisible)
		{
			UpdateTransform ();
		}
		bool canEmitFX = !StopEmitFX && FXController && WheelCollider.isGrounded && Hit.collider != null;
		// Suppress skid trail/smoke at near-stationary speeds — small residual slip from
		// suspension settling or steering at a crawl would otherwise loop the skid FX.
		bool isSkidding = allowSkidFX && CurrentMaxSlip > SlipForGenerateParticle;
		bool isBurnoutSmoking = emitSmoke && smokeIntensity > 1.01f;

		if (canEmitFX && (isSkidding || isBurnoutSmoking))
		{
			int hitLayer = Hit.collider.gameObject.layer;
			var point = WheelCollider.transform.position;
			point.y = Hit.point.y;
			if (emitSmoke)
				FXController.EmitWheelSmoke (hitLayer, point, smokeIntensity);

			if (isSkidding && Trail == null)
			{
				//Get free or create trail.
				HitPoint = WheelCollider.transform.position;
				HitPoint.y = Hit.point.y;
				Trail = FXController.GetTrail (HitPoint);
				Trail.transform.SetParent (WheelCollider.transform);
				Trail.transform.localPosition += TrailOffset;
			}
		}
		else if (Trail != null)
		{
			//Set trail as free.
			FXController.SetFreeTrail (Trail);
			Trail = null;
		}
	}

	public void UpdateTransform ()
	{
		Vector3 pos;
		Quaternion quat;
		WheelCollider.GetWorldPose (out pos, out quat);
		WheelView.position = pos;
		
		// Apply 180-degree rotation for left wheels to fix visual orientation
		if (IsLeftWheel)
		{
			quat *= Quaternion.Euler(0, 180, 0);
		}
		
		WheelView.rotation = quat;
	}

	public void UpdateFrictionConfig (PG_WheelColliderConfig config)
	{
		PG_WheelCollider.UpdateConfig (config);
	}
}
