using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RaceRatingOfPlayersUI :MonoBehaviour
{

	[SerializeField] RaceRatingPlayerUI PlayerUIRef;
	[SerializeField] Vector2 FirstPanelPosition;
	[SerializeField] Vector2 OffsetToNextPosition;
	[SerializeField] float MovePanelSpeed = 400;
	[SerializeField] int MaxPanels = 6;

	RaceEntity RaceEntity { get { return GameController.RaceEntity as RaceEntity; } }
	GameController GameController { get { return GameController.Instance; } }
	Dictionary<CarStatistic, RaceRatingPlayerUI> PanelCarStatisticsDict = new Dictionary<CarStatistic, RaceRatingPlayerUI>();
	List<CarStatistic> AllCars { get { return RaceEntity.CarsStatistics; } }

	void Start ()
	{
		if (AllCars.Count <= 1 && !WorldLoading.IsMultiplayer)
		{
			gameObject.SetActive (false);
			return;
		}

		PlayerUIRef.SetActive (false);
		GameController.RatingOfPlayersChanged += UpdateRating;
		RaceEntity.MultiplayerCarAdded += UpdatePlayersList;

		UpdatePlayersList ();
	}

	void UpdatePlayersList ()
	{
		foreach (var carStat in AllCars)
		{
			if (!PanelCarStatisticsDict.ContainsKey (carStat))
			{
				var newPanel = Instantiate (PlayerUIRef, PlayerUIRef.transform.parent);
				newPanel.SetActive (true);
				PanelCarStatisticsDict.Add (carStat, newPanel);
			}
		}
		UpdateRating (true);
	}

	void UpdateRating ()
	{
		UpdateRating (forceSetPositions: false);
	}

	void UpdateRating (bool forceSetPositions = false)
	{
		StopAllCoroutines ();
		
		#if UNITY_EDITOR
		Debug.Log("=== UpdateRating Called ===");
		#endif
		for (int i = 0; i < AllCars.Count; i++)
		{
			#if UNITY_EDITOR
			Debug.Log($"Position {i+1}: {AllCars[i].PlayerName} - Progress: {AllCars[i].PositioningCar.ProgressDistance:F1}");
			#endif
		}
		
		for (int i = 0; i < AllCars.Count; i++)
		{
			RaceRatingPlayerUI panel;
			var car = AllCars[i];

			if (!PanelCarStatisticsDict.TryGetValue (car, out panel))
			{
				Debug.LogErrorFormat ("Panel for player({0}) not found", car.PlayerName);
				continue;
			}

			var targetPos = FirstPanelPosition + OffsetToNextPosition * i;
			
			#if UNITY_EDITOR
			Debug.Log($"Player {car.PlayerName} at position {i+1} should move to {targetPos}, current pos: {panel.Rect.anchoredPosition}");
			#endif

			panel.UpdateData (car.PlayerName, i + 1, "", car.CarName);
			panel.SetActive (i + 1 <= MaxPanels);

			if (!gameObject.activeInHierarchy || forceSetPositions)
			{
				panel.Rect.anchoredPosition = targetPos;
				continue;
			}
			else
			{
				StartCoroutine (AnimatePositionChange (panel, targetPos));
			}
		}
	}

	IEnumerator AnimatePositionChange (RaceRatingPlayerUI panel, Vector2 targetPos)
	{
		Vector2 startPos = panel.Rect.anchoredPosition;
		
		// Don't animate if already at target
		if (Vector2.Distance(startPos, targetPos) < 1f)
			yield break;
		
		float duration = 0.4f; // Animation duration
		float elapsed = 0f;
		
		while (elapsed < duration)
		{
			elapsed += Time.deltaTime;
			float t = elapsed / duration;
			
			// Smooth ease-in-out curve for racing feel
			float smoothT = t < 0.5f 
				? 2f * t * t 
				: 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
			
			// Smooth position movement only
			panel.Rect.anchoredPosition = Vector2.Lerp(startPos, targetPos, smoothT);
			
			yield return null;
		}
		
		// Ensure final position is exact
		panel.Rect.anchoredPosition = targetPos;
	}

	IEnumerator MoveToPosition (RaceRatingPlayerUI panel, Vector2 targetPos)
	{
		while (!Mathf.Approximately (panel.Rect.anchoredPosition.x, targetPos.x))
		{
			yield return null;
			panel.Rect.anchoredPosition = Vector2.MoveTowards (panel.Rect.anchoredPosition, targetPos, Time.deltaTime * MovePanelSpeed);
		}
	}
}
