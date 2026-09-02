using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using System;

/// <summary>
/// PositioningSystem for create points and control all cars position in runtime.
/// TODO calculate cars anteriority.
/// </summary>
public class PositioningSystem :MonoBehaviour
{
	[SerializeField] WaypointCircuit m_PositioningAndAiPath;
	[SerializeField] WaypointCircuit m_AlternatePositioningRoute;   // Optional: second route for branched tracks
	[SerializeField] WaypointCircuit m_PathForVisual;

	static public PositioningSystem Instance;
	static public WaypointCircuit PositioningAndAiPath { get { return Instance.m_PositioningAndAiPath; } }
	static public WaypointCircuit AlternatePositioningRoute { get { return Instance.m_AlternatePositioningRoute; } }
	static public int LapsCount { get; private set; }

	public WaypointCircuit GetPathForVisual { get { return m_PathForVisual; } }
	// Non-static accessor: usable before PositioningSystem.Awake sets the Instance
	public WaypointCircuit GetPositioningAndAiPath { get { return m_PositioningAndAiPath; } }

	static public List<PositioningCar> OrderedCars;				//For order cars positions in race.

	private static readonly CarsComparer _comparer = new CarsComparer ();
	private int _sortFrameCounter;

	private void Awake ()
	{
		Instance = this;
		LapsCount = WorldLoading.LapsCount;
		// Reset AI route distribution counter each time the race scene loads
		DriftAIControl.ResetRouteCounter ();
	}

	void Start ()
	{
		OrderedCars = new List<PositioningCar> ();
		foreach (var car in GameController.AllCars)
		{
			OrderedCars.Add (car.PositioningCar);
		}
	}

	void Update ()
	{
		// Sort every 3 frames — position changes at 60fps don't need per-frame precision
		if (++_sortFrameCounter % 3 == 0)
			SortCars ();
	}

	void SortCars ()
	{
		OrderedCars.Sort (_comparer);
	}

	static public int GetCarPos (PositioningCar car)
	{
		return OrderedCars.IndexOf (car);
	}

	static public int GetCarPos (CarController car)
	{
		return GetCarPos (car.PositioningCar);
	}

	private class CarsComparer :IComparer<PositioningCar>
	{
		public int Compare (PositioningCar x, PositioningCar y)
		{
			if (x.ProgressDistance > y.ProgressDistance)
			{
				return -1;
			}
			else
			{
				return 1;
			}
		}
	}
}
