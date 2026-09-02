using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// PositioningCar for calculate wrong direction.
/// </summary>
public class PositioningCar :MonoBehaviour
{
	public Action OnStartAction;                                //OnStartAction Invoked when crossing the finish line for the first time. TODO Add delay on start.
	public Action<int> OnFinishLapAction;                       //OnFinishLapAction Invoked every lap at the finish.
	public Action OnFinishRaceAction;                           //OnFinishLapAction Invoked at the finish last lap.
	public Action OnForceFinishRaceAction;                            //OnForceRaceAction Invoked for force finish.

	public bool IsFinished { get; private set; }
	public int CurrentLap { get; private set; }
	public bool IsWrongDirection { get; private set; }

	public WaypointCircuit Circuit { get { return PositioningSystem.PositioningAndAiPath; } }
	public WaypointCircuit AlternateCircuit { get { return PositioningSystem.AlternatePositioningRoute; } }
	public WaypointCircuit ActiveCircuit { get { return m_ActiveCircuit; } }
	public bool LastPointIsCorrect { get { return ProgressDistance >= LastCorrectProgressDistance; } }
	// Respawn uses the actual circuit the car is on for accurate positioning
	public WaypointCircuit.RoutePoint LastCorrectPosition
	{
		get
		{
			if (m_ActiveCircuit == null)
			{
				return new WaypointCircuit.RoutePoint (transform.position, transform.forward);
			}

			if (m_ActiveCircuit.IsOpenWorld)
			{
				return m_ActiveCircuit.GetNearestWaypointRoutePoint (transform.position);
			}

			float length = Mathf.Max (m_ActiveCircuit.Length, 0.001f);
			return m_ActiveCircuit.GetRoutePoint (m_LastCorrectActiveDist % length);
		}
	}
	public WaypointCircuit.RoutePoint ProgressPoint { get; private set; }
	public float ProgressDistance { get; private set; }          // Normalized to main circuit length
	public float LastCorrectProgressDistance { get; private set; }
	public float LapLength { get { return Circuit.Length; } }    // Always based on main circuit

	//Multiplayer properties.
	public bool IsLocalCar { get { return !WorldLoading.IsMultiplayer || MultiplayerCar == null || MultiplayerCar.IsMine; } }
	MultiplayerCarController MultiplayerCar;

	private CarController CarController;

	// Active circuit tracking (supports dual-route / branched tracks)
	private WaypointCircuit m_ActiveCircuit;                // Which circuit this car is currently on
	private float m_ActiveDist;                             // Raw cumulative distance on the active circuit
	private float m_LastCorrectActiveDist;                  // Raw dist at last correct position (for respawn)
	private WaypointCircuit.RoutePoint m_ActiveProgressPoint;
	private float m_ActiveDistToProgressPoint;
	private int m_CircuitSwitchCounter = 0;
	private const int CIRCUIT_SWITCH_CHECK_INTERVAL = 30;   // Check every N FixedUpdate frames
	private float m_LastCircuitSwitchTime = -999f;
	private const float CIRCUIT_SWITCH_COOLDOWN = 25f;      // Stay on new route for at least this many seconds

	void Awake ()
	{
		//For load the prefab in the select car menu.
		if (!GameController.InGameScene)
		{
			this.enabled = false;
			return;
		}

		IsWrongDirection = false;
		CurrentLap = 1;
		CarController = GetComponent<CarController> ();
	}

	void Start ()
	{
		if (m_ActiveCircuit == null) m_ActiveCircuit = Circuit;
		m_ActiveDist = 0f;
		m_LastCorrectActiveDist = 0f;
		m_ActiveProgressPoint = m_ActiveCircuit.GetRoutePoint (0);
		m_ActiveDistToProgressPoint = 0f;
		ProgressPoint = m_ActiveProgressPoint;
		MultiplayerCar = GetComponent<MultiplayerCarController> ();
		GameController.Instance.OnEndGameAction += ForceFinish;
	}

	/// <summary>
	/// Call this BEFORE Start() (e.g. in the AI's Awake/Start) to force-assign this car
	/// to a specific circuit from the beginning (used for dual-route distribution).
	/// </summary>
	public void SetInitialCircuit (WaypointCircuit circuit)
	{
		if (circuit == null) return;
		m_ActiveCircuit = circuit;
	}

	void FixedUpdate ()
	{
		if (!GameController.InPause)
		{
			if (IsFreeRoam) UpdateFreeRoamProgress ();
			else UpdateProgress ();
		}
	}

	/// <summary>
	/// Free roam: nearest-waypoint tracking. Direction-agnostic — drive any way you want.
	/// LastCorrectPosition follows the car so respawn always lands on the closest
	/// circuit point. No laps, no finish, no wrong-direction warning.
	/// Periodically persists position so next session resumes here.
	/// </summary>
	void UpdateFreeRoamProgress ()
	{
		// Throttle: nearest-point search runs every FREE_ROAM_UPDATE_INTERVAL frames.
		// Kept short so respawn anchor stays current — racing-mode's 30-frame
		// throttle was too long for free roam (left LastCorrect stale on first reset).
		m_FreeRoamUpdateCounter++;
		if (m_FreeRoamUpdateCounter < FREE_ROAM_UPDATE_INTERVAL) return;
		m_FreeRoamUpdateCounter = 0;

		float nearest;
		if (m_ActiveCircuit.IsOpenWorld)
		{
			int nearestWaypointIndex = m_ActiveCircuit.GetNearestWaypointIndex (transform.position);
			nearest = m_ActiveCircuit.GetWaypointDistance (nearestWaypointIndex);
		}
		else
		{
			float searchCenter = m_ActiveDist % m_ActiveCircuit.Length;
			nearest = FindNearestDistanceOnCircuit (m_ActiveCircuit, transform.position, searchCenter, 120f, 3f);
		}

		m_ActiveDist = nearest;
		m_LastCorrectActiveDist = m_ActiveDist;
		m_ActiveProgressPoint = m_ActiveCircuit.IsOpenWorld
			? m_ActiveCircuit.GetNearestWaypointRoutePoint (transform.position)
			: m_ActiveCircuit.GetRoutePoint (m_ActiveDist % m_ActiveCircuit.Length);
		m_ActiveDistToProgressPoint = (m_ActiveProgressPoint.position - transform.position).magnitude;
		ProgressPoint = m_ActiveProgressPoint;
		ProgressDistance = m_ActiveDist * (Mathf.Max (Circuit.Length, 0.001f) / Mathf.Max (m_ActiveCircuit.Length, 0.001f));
		LastCorrectProgressDistance = ProgressDistance;
		IsWrongDirection = false;

		// Persist every ~5s — counter ticks at FREE_ROAM_UPDATE_INTERVAL fixed frames
		if (IsLocalCar && CarController == GameController.PlayerCar)
		{
			m_FreeRoamSaveCounter++;
			if (m_FreeRoamSaveCounter >= FREE_ROAM_SAVE_INTERVAL)
			{
				m_FreeRoamSaveCounter = 0;
				OpenWorldSaveData.Save (
					UnityEngine.SceneManagement.SceneManager.GetActiveScene ().name,
					transform.position,
					transform.rotation);
			}
		}
	}

	private int m_FreeRoamUpdateCounter = 0;
	private const int FREE_ROAM_UPDATE_INTERVAL = 5;     // ~0.1s @ 50Hz physics
	private int m_FreeRoamSaveCounter = 0;
	private const int FREE_ROAM_SAVE_INTERVAL = 50;      // 50 * 5 fixed = ~5s

	void OnDisable ()
	{
		ForceSavePosition ();
	}

	void OnApplicationPause (bool pause)
	{
		// Android: home/recents button backgrounds the app — save before the OS
		// can kill us. OnDisable doesn't fire on backgrounding, only on destroy.
		if (pause) ForceSavePosition ();
	}

	void OnApplicationQuit ()
	{
		ForceSavePosition ();
	}

	/// <summary>
	/// Persists the player's current open-world circuit distance to PlayerPrefs.
	/// Safe to call from anywhere (scene unload, app pause, "Change Car" handoff).
	/// No-op outside free-roam, on remote/AI cars, or before tracking has started.
	/// </summary>
	public void ForceSavePosition ()
	{
		if (!IsFreeRoam) return;
		if (!IsLocalCar) return;
		if (CarController == null) return;
		// Skip if not the player car. GameController.Instance can be null during
		// scene-unload teardown — in that case fall through and save anyway since
		// we know IsLocalCar and we own this PositioningCar's data.
		if (GameController.Instance != null && CarController != GameController.PlayerCar) return;
		OpenWorldSaveData.Save (
			UnityEngine.SceneManagement.SceneManager.GetActiveScene ().name,
			transform.position,
			transform.rotation);
	}

	/// <summary>
	/// The script from the "Standard Assets" is taken and converted.
	/// Supports dual-route (branched) tracks via CheckAndSwitchCircuit.
	/// </summary>
	void UpdateProgress ()
	{
		// Periodically check whether the car has moved onto the alternate circuit
		m_CircuitSwitchCounter++;
		if (m_CircuitSwitchCounter >= CIRCUIT_SWITCH_CHECK_INTERVAL)
		{
			m_CircuitSwitchCounter = 0;
			CheckAndSwitchCircuit ();
		}

		Vector3 progressDelta = m_ActiveProgressPoint.position - transform.position;
		float dotProgressDelta = Vector3.Dot (progressDelta, m_ActiveProgressPoint.direction);

		if (dotProgressDelta < 0)
		{
			//Forward move direction logic
			while (dotProgressDelta < 0)
			{
				float step = Mathf.Max (0.5f, CarController.CurrentSpeed * Time.fixedDeltaTime);
				m_ActiveDist += step;
				m_ActiveProgressPoint = m_ActiveCircuit.GetRoutePoint (m_ActiveDist % m_ActiveCircuit.Length);
				progressDelta = m_ActiveProgressPoint.position - transform.position;
				dotProgressDelta = Vector3.Dot (progressDelta, m_ActiveProgressPoint.direction);
			}

			m_ActiveDistToProgressPoint = (m_ActiveProgressPoint.position - transform.position).magnitude;

			// Normalize to main circuit scale so all cars are comparable regardless of which route they took
			ProgressDistance = m_ActiveDist * (Circuit.Length / m_ActiveCircuit.Length);
			ProgressPoint = m_ActiveProgressPoint;

			if (ProgressDistance > LastCorrectProgressDistance)
			{
				LastCorrectProgressDistance = ProgressDistance;
				m_LastCorrectActiveDist = m_ActiveDist;
			}

			IsWrongDirection = false;
			if (ProgressDistance > LapLength * CurrentLap)
			{
				CrossedFinishLine ();
			}
		}
		else if (m_ActiveDist > 0 && ((m_ActiveDistToProgressPoint + 10) * (m_ActiveDistToProgressPoint + 10)) < progressDelta.sqrMagnitude)
		{
			//Wrong move direction logic
			dotProgressDelta = Vector3.Dot (progressDelta, -m_ActiveProgressPoint.direction);

			if (dotProgressDelta < 0f)
			{
				m_ActiveDist -= progressDelta.magnitude * 0.5f;
				m_ActiveProgressPoint = m_ActiveCircuit.GetRoutePoint (m_ActiveDist % m_ActiveCircuit.Length);
				IsWrongDirection = true;

				ProgressDistance = m_ActiveDist * (Circuit.Length / m_ActiveCircuit.Length);
				ProgressPoint = m_ActiveProgressPoint;
				m_ActiveDistToProgressPoint = (m_ActiveProgressPoint.position - transform.position).magnitude;
			}
		}
	}

	bool IsFreeRoam { get { return WorldLoading.RegimeSettings is GameBalance.OpenWorldRegimeSettings; } }

	/// <summary>
	/// Checks whether the car is physically closer to the alternate circuit than the current one
	/// and switches the active circuit if so. Only meaningful when AlternateCircuit is assigned.
	/// </summary>
	void CheckAndSwitchCircuit ()
	{
		if (AlternateCircuit == null) return;

		// Cooldown: once a car lands on any route, commit to it — don't oscillate back
		if (Time.time - m_LastCircuitSwitchTime < CIRCUIT_SWITCH_COOLDOWN) return;

		WaypointCircuit otherCircuit = (m_ActiveCircuit == Circuit) ? AlternateCircuit : Circuit;

		float distToCurrent = Vector3.Distance (transform.position, m_ActiveProgressPoint.position);

		// Estimate a search centre on the other circuit by using the same progress ratio
		float progressRatio = (m_ActiveDist % m_ActiveCircuit.Length) / m_ActiveCircuit.Length;
		float searchCenter = progressRatio * otherCircuit.Length;

		// Find the nearest point on the other circuit within ±200 m of the estimated position
		float nearestOtherDist = FindNearestDistanceOnCircuit (otherCircuit, transform.position, searchCenter, 200f, 5f);
		float distToOther = Vector3.Distance (transform.position, otherCircuit.GetRoutePosition (nearestOtherDist));

		const float switchThreshold = 15f; // only switch when clearly on the other path
		if (distToOther < distToCurrent - switchThreshold)
		{
			// Preserve lap count by offsetting the raw distance by the lap number
			float lapOffset = Mathf.Floor (m_ActiveDist / m_ActiveCircuit.Length) * otherCircuit.Length;
			m_ActiveCircuit = otherCircuit;
			m_ActiveDist = lapOffset + nearestOtherDist;
			m_LastCorrectActiveDist = m_ActiveDist;
			m_ActiveProgressPoint = m_ActiveCircuit.GetRoutePoint (m_ActiveDist % m_ActiveCircuit.Length);
			m_ActiveDistToProgressPoint = Vector3.Distance (transform.position, m_ActiveProgressPoint.position);
			ProgressPoint = m_ActiveProgressPoint;
			ProgressDistance = m_ActiveDist * (Circuit.Length / m_ActiveCircuit.Length);
			LastCorrectProgressDistance = ProgressDistance;
			m_LastCircuitSwitchTime = Time.time;   // Start cooldown — stay on this route
			Debug.Log ($"[PositioningCar] {name} switched to {m_ActiveCircuit.name} at dist {m_ActiveDist:F1}");
		}
	}

	/// <summary>
	/// Scans 'circuit' around 'centerDist' ± 'searchRange' with the given 'step' and returns
	/// the distance value whose route position is closest to 'worldPos'.
	/// </summary>
	float FindNearestDistanceOnCircuit (WaypointCircuit circuit, Vector3 worldPos, float centerDist, float searchRange, float step)
	{
		float bestDist = centerDist;
		float minSqDist = float.MaxValue;
		for (float d = centerDist - searchRange; d <= centerDist + searchRange; d += step)
		{
			Vector3 p = circuit.GetRoutePosition (d);
			float sq = (p - worldPos).sqrMagnitude;
			if (sq < minSqDist)
			{
				minSqDist = sq;
				bestDist = d;
			}
		}
		return bestDist;
	}

	//Finish logic
	private void CrossedFinishLine ()
	{
		if (IsFinished) { return; }

		OnFinishLapAction.SafeInvoke (CurrentLap);

		if (CurrentLap + 1 > PositioningSystem.LapsCount)
		{
			FinishRace ();
		}
		else
		{
			CurrentLap++;
		}

		CurrentLap = Mathf.Clamp (CurrentLap, 1, PositioningSystem.LapsCount);

	}

	public void ForceFinish ()
	{
		if (!IsFinished && IsLocalCar)
		{
			OnForceFinishRaceAction.SafeInvoke ();
			FinishRace ();
		}
		else
		{
			IsFinished = true;
		}
	}

	void FinishRace ()
	{
		if (!IsLocalCar || IsFinished) 
		{ 
			return; 
		}

		IsFinished = true;
		OnFinishRaceAction.SafeInvoke ();
		if (CarController == GameController.PlayerCar)
		{
			if (WorldLoading.IsMultiplayer)
			{
				GameController.SendFinishEvent ();
			}
			else
			{
				GameController.Instance.OnEndGameAction.SafeInvoke ();
			}
		}
	}

	private void OnDrawGizmosSelected ()
	{
		if (Application.isPlaying && m_ActiveCircuit != null)
		{
			Gizmos.color = Color.green;
			Gizmos.DrawWireSphere (m_ActiveCircuit.GetRoutePosition (m_ActiveDist % m_ActiveCircuit.Length), 1);
		}
	}
}
