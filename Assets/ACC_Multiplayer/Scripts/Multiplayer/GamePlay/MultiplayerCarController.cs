using Photon.Pun;
using Photon.Realtime;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

/// <summary>
/// The main script for synchronizing cars.
/// </summary>
[RequireComponent (typeof(CarController))]
public class MultiplayerCarController :MonoBehaviourPunCallbacks, IPunObservable {

	[Header("Player Name Settings")]
	[SerializeField] private float playerNameFontSize = 2f; // Size of player name text above car

	TextMeshPro NickNameText;		//Nickname in world
	ICarControl UserControl;		//UserControl, or AIControl for debug.
	
	private bool isInitialized = false;  // Flag to prevent duplicate initialization

	public string NickName { get { return PhotonView.Owner != null? PhotonView.Owner.NickName: string.Empty; } }
	public CarController Car { get; private set; }
	public PhotonView PhotonView { get; private set; }

	public bool IsMine { get { return PhotonView.IsMine; } }

	Rigidbody RB { get { return Car.RB; } }

	float SqrDistanceFastLerp;
	float SqrDistanceTeleport;
	bool HasRemoteOpenWorldState;
	Vector3 RemoteOpenWorldPosition;
	Quaternion RemoteOpenWorldRotation;
	Vector3 RemoteOpenWorldVelocity;
	float RemoteOpenWorldAngularVelocity;
	float TimeSinceLastRemotePacket;
	const float OpenWorldRemotePositionLerp = 16f;
	const float OpenWorldRemoteRotationLerp = 18f;
	const float OpenWorldMaxExtrapolationTime = 0.5f;
	bool OpenWorldRemoteConfigured;

	// Disabled: previously kinematic remote cars caused dynamic local cars to launch
	// into the air on contact (kinematic-vs-dynamic collision). Open world now uses
	// the same dynamic-physics sync as race mode so car-vs-car bumping (GTA-style)
	// works naturally without flying.
	bool UseOpenWorldRemoteSmoothing
	{
		get { return false; }
	}

	void Start () 
	{
		// Prevent duplicate initialization
		if (isInitialized)
		{
#if UNITY_EDITOR
			Debug.LogWarning($"[MultiplayerCarController] Start() called again on already initialized car '{gameObject.name}'. Skipping duplicate initialization.");
#endif
			return;
		}
		
		//For load the prefab in the select car menu or debug mode.
		if (!WorldLoading.HasLoadingParams || !GameController.InGameScene)
		{
			Destroy (PhotonView);
			Destroy (this);
			return;
		}

		PhotonView = GetComponent<PhotonView> ();

		if (PhotonView == null)
		{
			Debug.LogError ("GameObject without PhotonView");
			Destroy (this);
			return;
		}

		//Destroy multiplayer components in a singleplayer game.
		if (!WorldLoading.IsMultiplayer || !WorldLoading.HasLoadingParams)
		{
			Destroy (PhotonView);
			Destroy (this);
			return;
		}

		Car = GetComponent<CarController> ();
		if (Car.RB != null)
		{
			Car.RB.interpolation = RigidbodyInterpolation.Interpolate;
		}

		if (IsMine)
		{
			//For debug with AI
			if (B.MultiplayerSettings.EnableAiForDebug)
			{
				var userControl = gameObject.AddComponent<UserControl> ();
				userControl.enabled = false;
				UserControl = gameObject.AddComponent<DriftAIControl> ();
			}
			else
			{
				UserControl = gameObject.AddComponent<UserControl> ();
			}

			// Only add AudioListener if none already exists (avoids "3 audio listeners" spam)
			if (FindObjectsOfType<AudioListener>().Length == 0)
			{
				gameObject.AddComponent<AudioListener> ();
			}
		}
		else if (UseOpenWorldRemoteSmoothing)
		{
			ConfigureOpenWorldRemoteCar ();
		}

		if (GameController.Instance == null)
		{
			Debug.LogError ("GameController not found");
			return;
		}

		if (PhotonView.Owner != null &&
			PhotonView.Owner.CustomProperties != null && 
			PhotonView.Owner.CustomProperties.ContainsKey (C.CarName) && 
			PhotonView.Owner.CustomProperties.ContainsKey (C.CarColorIndex))
		{
			var carPreset = WorldLoading.AvailableCars.Find (c => c.CarCaption == (string)PhotonView.Owner.CustomProperties[C.CarName]);
			var color = carPreset.AvailibleColors[(int)PhotonView.Owner.CustomProperties[C.CarColorIndex]];
			Car.SetColor (color);
		}

		//Adding the current car to GameController.
		GameController.Instance.AddMultiplayerCar (this);

		if (IsMine && SpeedBasedFOV.instance != null)
		{
			SpeedBasedFOV.instance.SetCarController (Car);
		}

		//Start for regimes methods invoke.
		StartDriftRegime ();
		StartRaceRegime ();

		//Calculate sqr fields.
		SqrDistanceFastLerp = B.MultiplayerSettings.DistanceFastSync * B.MultiplayerSettings.DistanceFastSync;
		SqrDistanceTeleport = B.MultiplayerSettings.DistanceTeleport * B.MultiplayerSettings.DistanceTeleport;

		//Init nickname in world
		NickNameText = Instantiate (B.MultiplayerSettings.NickNameInWorld, transform);
		NickNameText.text = PhotonView.Owner.NickName;
		
		if (PhotonNetwork.CurrentRoom.Players.ContainsValue (PhotonView.Owner)) {
			int colorIndex = PhotonNetwork.CurrentRoom.Players.FirstOrDefault (p => p.Value == PhotonView.Owner).Key - 1;
			colorIndex = MathExtentions.LoopClamp (colorIndex, 0, B.MultiplayerSettings.NickNameColors.Count);
			NickNameText.color = B.MultiplayerSettings.NickNameColors[colorIndex];
		}
		
		// Keep as child of car (position follows automatically), just fix height
		NickNameText.transform.SetLocalY (B.MultiplayerSettings.NickNameY);
		
		NickNameText.gameObject.SetActive (!IsMine);
		
		// Mark as initialized to prevent duplicate Start() calls
		isInitialized = true;
#if UNITY_EDITOR
		Debug.Log($"[MultiplayerCarController] Successfully initialized car '{gameObject.name}' for player '{NickName}'");
#endif
	}

#region DriftRegime

	CarStatisticsDriftRegime StatisticsDrift;

	/// <summary>
	/// We Find GameController. And subscribe to the event of changing TotalScore, to set TotalScore for all players.
	/// </summary>
	void StartDriftRegime ()
	{
		var driftRaceEntity = GameController.RaceEntity as DriftRaceEntity;
		if (driftRaceEntity != null)
		{
			StatisticsDrift = driftRaceEntity.DriftStatistics.FirstOrDefault (s => s.Car == Car);
			StatisticsDrift.TotalScoreChanged += UpdateTotalScore;
		}

	}

	/// <summary>
	/// Set TotalScore for all players
	/// </summary>
	void UpdateTotalScore () {
		if (IsMine && StatisticsDrift != null)
		{
			PhotonView.RPC ("UpdateTotalScore", RpcTarget.Others, StatisticsDrift.TotalScore);
		}
	}

	[PunRPC]
	void UpdateTotalScore (float totalScore)
	{
		if (StatisticsDrift != null)
		{
			StatisticsDrift.UpdateScore (totalScore);
		}
	}

	#endregion //DriftRegime

#region RaceRegime

	CarStatistic StatisticsRace;

	void StartRaceRegime ()
	{
		var raceEntity = GameController.RaceEntity as RaceEntity;
		if (raceEntity != null)
		{
			StatisticsRace = raceEntity.CarsStatistics.FirstOrDefault (s => s.Car == Car);
			StatisticsRace.PositioningCar.OnFinishRaceAction += OnFinishRace;
		}

	}

	void OnFinishRace ()
	{
		if (IsMine && StatisticsRace != null)
		{
			PhotonView.RPC ("RPCOnFinishRace", RpcTarget.Others, StatisticsRace.TotalRaceTime);
		}
	}

	[PunRPC]
	void RPCOnFinishRace (float time)
	{
		StatisticsRace.SetRaceTime (time);
	}

	#endregion //RaceRegime

	/// <summary>
	/// Reliable notification to other clients that this car just respawned.
	/// Without this, observers only learn about the teleport via the next
	/// unreliable serialize packet and their extrapolation drives the car in
	/// the wrong direction with stale velocity in the meantime.
	/// </summary>
	public void NotifyRespawn (Vector3 pos, Quaternion rot)
	{
		if (PhotonView != null && IsMine)
		{
			PhotonView.RPC ("RPCRespawn", RpcTarget.Others, pos, rot);
		}
	}

	[PunRPC]
	void RPCRespawn (Vector3 pos, Quaternion rot)
	{
		RemoteOpenWorldPosition = pos;
		RemoteOpenWorldRotation = rot;
		RemoteOpenWorldVelocity = Vector3.zero;
		RemoteOpenWorldAngularVelocity = 0f;
		HasRemoteOpenWorldState = true;
		TimeSinceLastRemotePacket = 0f;

		if (RB != null)
		{
			RB.position = pos;
			RB.rotation = rot;
			if (!RB.isKinematic)
			{
				RB.velocity = Vector3.zero;
				RB.angularVelocity = Vector3.zero;
			}
		}
	}

	/// <summary>
	/// Synchronization of RigidBody, and control commands.
	/// </summary>

	public void OnPhotonSerializeView (PhotonStream stream, PhotonMessageInfo info)
	{
		if (Car == null) return;

		if (stream.IsWriting)
		{
			stream.SendNext (Car.RB.position);
			stream.SendNext (Car.RB.rotation);
			stream.SendNext (Car.RB.velocity);
			stream.SendNext (Car.RB.angularVelocity.y);

			stream.SendNext (UserControl.Horizontal);
			stream.SendNext (UserControl.Vertical);
			stream.SendNext (UserControl.Brake);
		}
		else
		{
			var pos = (Vector3)stream.ReceiveNext ();
			var rot = (Quaternion)stream.ReceiveNext ();
			var velocity = (Vector3)stream.ReceiveNext ();
			var angularVelocity = (float)stream.ReceiveNext ();
			var horizontal = (float)stream.ReceiveNext ();
			var vertical = (float)stream.ReceiveNext ();
			var brake = (bool)stream.ReceiveNext ();

			//Lag compensation
			var lag = Mathf.Abs((float) (PhotonNetwork.Time - info.SentServerTime));
			pos += velocity * lag;
			rot *= Quaternion.AngleAxis (angularVelocity * lag, Vector3.up);

			if (UseOpenWorldRemoteSmoothing)
			{
				if (!HasRemoteOpenWorldState)
				{
					RB.position = pos;
					RB.rotation = rot;
				}

				RemoteOpenWorldPosition = pos;
				RemoteOpenWorldRotation = rot;
				RemoteOpenWorldVelocity = velocity;
				RemoteOpenWorldAngularVelocity = angularVelocity;
				HasRemoteOpenWorldState = true;
				TimeSinceLastRemotePacket = 0f;
			}
			else
			{
				SyncRigidbody (pos, rot, velocity, angularVelocity);
			}

			if (UseOpenWorldRemoteSmoothing)
			{
				Car.UpdateControls (horizontal, 0f, false);
			}
			else
			{
				Car.UpdateControls (horizontal, vertical, brake);
			}
		}
	}

	void FixedUpdate ()
	{
		if (UseOpenWorldRemoteSmoothing && !OpenWorldRemoteConfigured)
		{
			ConfigureOpenWorldRemoteCar ();
		}

		if (UseOpenWorldRemoteSmoothing && HasRemoteOpenWorldState && RB != null)
		{
			SyncOpenWorldRemoteRigidbody ();
		}
	}

	void SyncOpenWorldRemoteRigidbody ()
	{
		TimeSinceLastRemotePacket += Time.fixedDeltaTime;

		// Extrapolate the remote target by its last known velocity each fixed step,
		// so the car keeps moving smoothly between network packets instead of
		// freezing at the last received pose. Capped to avoid runaway on packet loss.
		if (TimeSinceLastRemotePacket < OpenWorldMaxExtrapolationTime)
		{
			RemoteOpenWorldPosition += RemoteOpenWorldVelocity * Time.fixedDeltaTime;
			RemoteOpenWorldRotation = Quaternion.AngleAxis (RemoteOpenWorldAngularVelocity * Time.fixedDeltaTime, Vector3.up) * RemoteOpenWorldRotation;
		}

		float sqrMagnitude = (RemoteOpenWorldPosition - RB.position).sqrMagnitude;
		if (sqrMagnitude >= SqrDistanceTeleport)
		{
			RB.MovePosition (RemoteOpenWorldPosition);
			RB.MoveRotation (RemoteOpenWorldRotation);
		}
		else
		{
			float posT = Mathf.Clamp01 (OpenWorldRemotePositionLerp * Time.fixedDeltaTime);
			float rotT = Mathf.Clamp01 (OpenWorldRemoteRotationLerp * Time.fixedDeltaTime);
			RB.MovePosition (Vector3.Lerp (RB.position, RemoteOpenWorldPosition, posT));
			RB.MoveRotation (Quaternion.Slerp (RB.rotation, RemoteOpenWorldRotation, rotT));
		}
	}

	void ConfigureOpenWorldRemoteCar ()
	{
		if (Car == null || Car.RB == null) return;

		Car.RB.isKinematic = true;
		Car.RB.useGravity = false;
		Car.RB.interpolation = RigidbodyInterpolation.Interpolate;
		OpenWorldRemoteConfigured = true;
	}

	/// <summary>
	/// Synchronization RigidBody.
	/// </summary>
	/// <param name="pos">World position</param>
	/// <param name="rot">World rotation</param>
	/// <param name="velocity">Velocity of RigidBody</param>
	/// <param name="angularVelocity">AngularVelocity of RigidBody</param>
	public void SyncRigidbody (Vector3 pos, Quaternion rot, Vector3 velocity, float angularVelocity)
	{
		var sqrMagnitude = (pos - RB.position).sqrMagnitude;

		//The closer the car is to the synchronization point, the smoother it moves.
		if (sqrMagnitude < SqrDistanceFastLerp)
		{
			RB.MovePosition (Vector3.Lerp (RB.position, pos, B.MultiplayerSettings.SlowPosSyncLerp));
			RB.MoveRotation (Quaternion.Lerp (RB.rotation, rot, B.MultiplayerSettings.SlowRotSyncLerp));
		}
		else if (sqrMagnitude < SqrDistanceTeleport)
		{
			RB.MovePosition (Vector3.Lerp (RB.position, pos, B.MultiplayerSettings.FastPosSyncLerp));
			RB.MoveRotation (Quaternion.Lerp (RB.rotation, rot, B.MultiplayerSettings.FastRotSyncLerp));
		}
		else
		{
			RB.MovePosition (pos);
			RB.MoveRotation (rot);
		}

		RB.velocity = velocity;
		RB.angularVelocity = new Vector3 (RB.angularVelocity.x, angularVelocity, RB.angularVelocity.z);
	}

	/// <summary>
	/// Only nickname text in world logic.
	/// </summary>
	void Update ()
	{
		// Nickname visibility is configured once during initialization.
	}
}
