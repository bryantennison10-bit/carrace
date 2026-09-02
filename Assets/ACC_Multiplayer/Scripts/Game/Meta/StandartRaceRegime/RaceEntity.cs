using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;

/// <summary>
/// For standard racing regime.
/// </summary>
public class RaceEntity :BaseRaceEntity
{
	public CarStatistic PlayerStatistics { get; private set; }
	public List<CarStatistic> CarsStatistics { get; private set; }

	public RaceEntity (GameController controller): base(controller)
	{
		CarsStatistics = new List<CarStatistic> ();
		foreach (var car in AllCars)
		{
			CarStatistic statistic;

			if (car == PlayerCar)
			{
				statistic = new CarStatistic (car, WorldLoading.PlayerName);
				PlayerStatistics = statistic;
			}
			else
			{
				statistic = new CarStatistic (car, GetNameForBot ());
			}

			Controller.FixedUpdateAction += statistic.FixedUpdate;

			CarsStatistics.Add (statistic);
		}
		Controller.FixedUpdateAction += CheckRatingOfPlayers;
	}

	/// <summary>
	/// For create CarStatisticsDriftRegime and invoke UpdatePlayersList.
	/// </summary>
	public override void AddMultiplayerCar (MultiplayerCarController multiplayerController)
	{
		// Prevent duplicate registration - check if this car already has statistics
		if (CarsStatistics.Any(s => s.Car == multiplayerController.Car))
		{
			#if UNITY_EDITOR
			Debug.LogWarning($"[RaceEntity] Car '{multiplayerController.Car.name}' already has statistics. Skipping duplicate.");
			#endif
			return;
		}
		
		base.AddMultiplayerCar (multiplayerController);
		var statistic = new CarStatistic (multiplayerController.Car, multiplayerController.NickName, multiplayerController.IsMine);
		CarsStatistics.Add (statistic);
		if (multiplayerController.IsMine)
		{
			PlayerStatistics = statistic;
		}

		CheckRatingOfPlayers ();
		MultiplayerCarAdded.SafeInvoke ();
		
		#if UNITY_EDITOR
		Debug.Log($"[RaceEntity] Added car '{multiplayerController.Car.name}'. Total cars in statistics: {CarsStatistics.Count}");
		#endif
	}

	/// <summary>
	/// Sorting cars by distance. If the order changes, the leaderboard is updated.
	/// </summary>
	public override void CheckRatingOfPlayers ()
	{
		// Skip stats for destroyed cars (remote player disconnected — Photon destroys their GameObject)
		var active = CarsStatistics.Where(s => s.Car != null && s.PositioningCar != null).ToList();
		
		bool ratingChanged = false;
		for (int i = 1; i < active.Count; i++)
		{
			if (active[i].PositioningCar.ProgressDistance > active[i - 1].PositioningCar.ProgressDistance)
			{
				ratingChanged = true;
				break;
			}
		}

		if (ratingChanged)
		{
			CarsStatistics = CarsStatistics.OrderBy (s => s.Car != null ? -s.PositioningCar.ProgressDistance : float.MaxValue).ToList ();
			Controller.RatingOfPlayersChanged.SafeInvoke ();
		}
	}
}
