using Photon.Pun;
using Photon.Realtime;
using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using ExitGames.Client.Photon;
using UnityEngine.SceneManagement;

/// <summary>
/// Base class game controller.
/// </summary>
public class GameController :MonoBehaviourPunCallbacks, IOnEventCallback
{
	[SerializeField] GameObject CountdownObject;
	[SerializeField] float CountdownTime = 3;
	[SerializeField] float DellayCountdownShowHide = 1;
	[SerializeField] List<Transform> CarPositions = new List<Transform>();
	[SerializeField] PositioningSystem m_PositioningSystem;

	[Header("Pre-Race Cinematic")]
	[SerializeField] PreRaceCinematic preRaceCinematic;

	[SerializeField] GameObject EndGameTimerHolder;
	[SerializeField, TextArea(1, 2)] string EndGameTextPrefix = "The first player finished.\nThe game will end in {0} seconds";

	[Space(10)]
	[SerializeField] GameBalance.RegimeSettings RegimeForDebug;

	public static GameController Instance;
	public static BaseRaceEntity RaceEntity;
	public static bool RaceIsStarted { get { return Instance.m_RaceIsStarted; } }
	public static CarController PlayerCar { get { return Instance.m_PlayerCar; } }
	public static List<CarController> AllCars { get { return Instance.m_AllCars; } }
	public static bool InGameScene { get { return Instance != null; } }
    public static bool InMainMenuScene { get { return SceneManager.GetActiveScene ().name == B.GameSettings.MainMenuSceneName; } }
	public static bool InPause { get { return Mathf.Approximately (Time.timeScale, 0); } }
	public static bool RaceIsEnded { get { return Instance.m_GameIsEnded; } }

	public PositioningSystem PositioningSystem { get { return m_PositioningSystem; } }
	public GameObject GetCountdownObject { get { return CountdownObject; } }

	bool m_GameIsEnded;
	bool m_RaceIsStarted;
	float m_RaceStartTime;

	public Action RatingOfPlayersChanged;
	public Action OnEndGameAction;
	public Action OnStartRaceAction;

	public Action FixedUpdateAction;

	List<CarController> m_AllCars = new List<CarController>();
	CarController m_PlayerCar;
	bool countdownEventReceived = false; // Flag for multiplayer countdown synchronization

	void Awake ()
	{
		if (!WorldLoading.HasLoadingParams)
		{
			WorldLoading.RegimeForDebug = RegimeForDebug;
			LoadingScreenUI.LoadScene (RegimeForDebug.RegimeSceneName, UnityEngine.SceneManagement.LoadSceneMode.Additive);
		}
		Instance = this;
		OnEndGameAction += () => m_GameIsEnded = true;
		OnEndGameAction += LogRaceCompletedToFirebase;

		// Open World multiplayer overlay (room name + player count).
		if (WorldLoading.IsOpenWorldSession)
		{
			gameObject.AddComponent<OpenWorldHud> ();
		}
		if (IsOpenWorldMode ())
		{
			gameObject.AddComponent<OpenWorldTimedInterstitialAd> ();
		}

		// Start cinematic ONLY in singleplayer (multiplayer has sync issues).
		// Open World mode (SkipCountdown) skips cinematic too.
		if (preRaceCinematic != null && !WorldLoading.IsMultiplayer && !WorldLoading.SkipCountdown)
		{
			StartCoroutine(StartCinematicCoroutine());
		}

		StartCoroutine (StartRaceCoroutine ());

		//Find all cars in current game.
		foreach (var car in GameObject.FindObjectsOfType<CarController> ())
		{
			if (car.GetComponent<UserControl> () != null)
			{
				if (m_PlayerCar != null)
				{
					Debug.LogErrorFormat ("CarControllers with UserControl script count > 1");
				}
				else
				{
					m_PlayerCar = car;
				}
			}
			m_AllCars.Add (car);
		}

		CarPositions.ForEach (p => p.SetActive (false));

		//Destroy All AudioListeners
		foreach (var car in m_AllCars)
		{
			var audioListener = car.GetComponent<AudioListener> ();
			if (audioListener != null)
			{
				Destroy (audioListener);
			}
		}

		//Multiplayer awake
		if (WorldLoading.IsMultiplayer)
		{
			m_AllCars.ForEach (c => Destroy(c.gameObject));
			m_AllCars.Clear ();

			InitRaceEntity ();

			StartCoroutine (InstantiateMultiplayerCar ());
			return;
		}

		//For debug load scene
		if (!WorldLoading.HasLoadingParams)
		{
			if (AllCars.All (c => c.GetComponent<UserControl> () == null))
			{
				var car = AllCars.First ();
				var userControl = car.gameObject.AddComponent<UserControl> ();
				m_PlayerCar = car;

				if (car.GetComponent<DriftAIControl> () != null)
				{
					userControl.enabled = false;
				}
			}

			if (m_PlayerCar != null)
			{
                m_PlayerCar.gameObject.AddComponent<AudioListener> ();
			}
			else
			{
				Debug.LogErrorFormat ("[Debug Scene] PlayerCar not found ");
			}

            AllCars.ForEach (c => SetDriftConfigForCar (c));

			InitRaceEntity ();
			return;
		}

		//Destroy all cars in scene if load from world loading.
		m_AllCars.ForEach (c => Destroy (c.gameObject));
		m_AllCars.Clear ();

		//Initialize player car
		m_PlayerCar = GameObject.Instantiate (WorldLoading.PlayerCar.CarPrefab);

        if (m_PlayerCar.GetComponent<UserControl> () == null)
		{
			m_PlayerCar.gameObject.AddComponent<UserControl> ();
		}

		m_PlayerCar.SetColor (WorldLoading.SelectedColor);
		m_AllCars.Add (m_PlayerCar);

		//Initialize AI cars
		for (int i = 0; i < WorldLoading.AIsCount; i++)
		{
			var carPreset = WorldLoading.AvailableCars.RandomChoice();
			var car = GameObject.Instantiate (carPreset.CarPrefab);

            car.gameObject.AddComponent<DriftAIControl> ();

			var userControl = car.GetComponent<UserControl> ();
			if (userControl != null)
			{
				Destroy (userControl);
			}

			car.SetColor (carPreset.GetRandomColor ());

			m_AllCars.Add (car);
		}

		//Set random start positions.
		for (int i = 0; i < m_AllCars.Count; i++)
		{
			int j = UnityEngine.Random.Range (0, m_AllCars.Count);
			var temp = m_AllCars[i];
			m_AllCars[i] = m_AllCars[j];
			m_AllCars[j] = temp;
		}

		m_PlayerCar.gameObject.AddComponent<AudioListener> ();

		if (m_AllCars.Count > CarPositions.Count)
		{
			Debug.LogErrorFormat ("CarPositions less loaded cars count: CarPositions: {0}, Loaded cars: {1}", CarPositions.Count, m_AllCars.Count);
			return;
		}

		for (int i = 0; i < m_AllCars.Count; i++)
		{
			m_AllCars[i].RB.MovePosition (CarPositions[i].position);
			m_AllCars[i].RB.MoveRotation (CarPositions[i].rotation);
            SetDriftConfigForCar (m_AllCars[i]);
        }

		ApplyFreeRoamSavedSpawn ();

        InitRaceEntity ();
	}

    void SetDriftConfigForCar (CarController car)
    {
        car.SetCarDriftConfig (WorldLoading.RegimeSettings.CarDriftConfig);
        car.GetFrontLeftWheel.UpdateFrictionConfig (WorldLoading.RegimeSettings.FrontWheelsConfig);
        car.GetFrontRightWheel.UpdateFrictionConfig (WorldLoading.RegimeSettings.FrontWheelsConfig);
        car.GetRearLeftWheel.UpdateFrictionConfig (WorldLoading.RegimeSettings.RearWheelsConfig);
        car.GetRearRightWheel.UpdateFrictionConfig (WorldLoading.RegimeSettings.RearWheelsConfig);
    }

	/// <summary>
	/// Free roam: if the player has a saved last-waypoint for this scene, override
	/// the player car's spawn from CarPositions[0] to that waypoint position.
	/// Pre-empts PositioningCar.Start() so the resume position is the source of truth.
	/// </summary>
	void ApplyFreeRoamSavedSpawn ()
	{
		if (!(WorldLoading.RegimeSettings is GameBalance.OpenWorldRegimeSettings)) return;
		if (m_PlayerCar == null || m_PositioningSystem == null) return;

		var circuit = m_PositioningSystem.GetPositioningAndAiPath;
		if (circuit == null || circuit.Waypoints == null || circuit.Waypoints.Count == 0) return;
		// circuit.Length is computed in WaypointCircuit.Awake — guard against pre-init access
		if (!circuit.IsOpenWorld && circuit.Length <= 0f) return;

		string sceneName = SceneManager.GetActiveScene ().name;
		bool hasSaved = OpenWorldSaveData.TryLoad (sceneName, out Vector3 savedPos, out Quaternion savedRot);

		Vector3 spawnPos;
		Quaternion spawnRot;
		if (hasSaved)
		{
			// Saved world pos/rot use karo — exact resume spot.
			spawnPos = savedPos;
			spawnRot = savedRot;
		}
		else if (circuit.IsOpenWorld)
		{
			// Pehli baar Open World load — nearest waypoint pe land karo.
			var rp = circuit.GetNearestWaypointRoutePoint (m_PlayerCar.transform.position);
			spawnPos = rp.position;
			spawnRot = Quaternion.LookRotation (rp.direction, Vector3.up);
		}
		else
		{
			return;
		}

		// Direct teleport — RB.MovePosition interpolates over the next physics step
		// for non-kinematic bodies, which would let PositioningCar's first
		// FixedUpdate sample a stale "nearest waypoint" off the original spawn and
		// overwrite the saved distance with the initial one. Setting position and
		// rotation directly on both transform and RB guarantees an instant snap.
		m_PlayerCar.transform.SetPositionAndRotation (spawnPos, spawnRot);
		m_PlayerCar.RB.position = spawnPos;
		m_PlayerCar.RB.rotation = spawnRot;
		m_PlayerCar.RB.velocity = Vector3.zero;
		m_PlayerCar.RB.angularVelocity = Vector3.zero;
	}

	/// <summary>
	/// Multiplayer variant: rewrites the spawn pos/rot to the saved free-roam
	/// waypoint before PhotonNetwork.Instantiate, so the car appears at the
	/// resume position from frame zero and remote clients see the correct
	/// location too. No-op if not free roam or nothing saved.
	/// </summary>
	void TryApplyFreeRoamSavedSpawnToMultiplayer (ref Vector3 pos, ref Quaternion rot)
	{
		if (!(WorldLoading.RegimeSettings is GameBalance.OpenWorldRegimeSettings)) return;
		if (m_PositioningSystem == null) return;

		var circuit = m_PositioningSystem.GetPositioningAndAiPath;
		if (circuit == null || circuit.Waypoints == null || circuit.Waypoints.Count == 0) return;

		string sceneName = SceneManager.GetActiveScene ().name;
		if (!OpenWorldSaveData.TryLoad (sceneName, out Vector3 savedPos, out Quaternion savedRot)) return;

		pos = savedPos;
		rot = savedRot;
	}

	void InitRaceEntity ()
	{
		if (WorldLoading.RegimeSettings is GameBalance.DriftRegimeSettings)
		{
			RaceEntity = new DriftRaceEntity (this);
		}
		else if (WorldLoading.RegimeSettings is GameBalance.OpenWorldRegimeSettings)
		{
			RaceEntity = new OpenWorldRaceEntity (this);
		}
		else
		{
			RaceEntity = new RaceEntity (this);
		}
	}

	bool IsOpenWorldMode ()
	{
		return WorldLoading.IsOpenWorldSession ||
			WorldLoading.RegimeSettings is GameBalance.OpenWorldRegimeSettings;
	}

	/// <summary>
	/// Start cinematic early (separate from race start)
	/// </summary>
	IEnumerator StartCinematicCoroutine()
	{
		// Wait for loading screen
		while (!LoadingScreenUI.IsLoaded)
		{
			yield return null;
		}

		// Wait for CameraController to initialize
		while (CameraController.Instance == null)
		{
			yield return null;
		}

		// Wait one more frame for camera positioning
		yield return null;

		#if UNITY_EDITOR
		Debug.Log("[GameController] Starting pre-race cinematic");
		#endif
		preRaceCinematic.StartCinematic();
	}

	/// <summary>
	/// Delay start the race and the inclusion of the countdown.
	/// </summary>
	IEnumerator StartRaceCoroutine ()
	{

		if (WorldLoading.IsMultiplayer)
		{
			PhotonNetwork.LocalPlayer.SetCustomProperties (C.IsLoaded, true, C.IsReady, false);
		}

		while (!LoadingScreenUI.IsLoaded)
		{
			yield return null;
		}

		// Wait for CameraController to initialize (important for cinematic)
		while (CameraController.Instance == null)
		{
			yield return null;
		}

		// Wait one more frame for camera to position behind car
		yield return null;

		// Open World mode: skip cinematic + 3-2-1 countdown, start race instantly.
		// Flag is one-shot so it doesn't leak into the next race.
		if (WorldLoading.SkipCountdown)
		{
			WorldLoading.SkipCountdown = false;
			OnStartRaceAction.SafeInvoke ();
			m_RaceIsStarted = true;
			m_RaceStartTime = Time.time;
			LogRaceStartedToFirebase ();
			yield break;
		}

		#if UNITY_EDITOR
		Debug.Log("[GameController] Waiting for cinematic to complete");
		#endif

		// Wait for cinematic to complete (ONLY in singleplayer - skip in multiplayer)
		if (preRaceCinematic != null && !WorldLoading.IsMultiplayer)
		{
			while (preRaceCinematic.IsCinematicPlaying)
			{
				yield return null;
			}
			
			#if UNITY_EDITOR
			Debug.Log("[GameController] Pre-race cinematic completed, starting countdown");
			#endif
		}
		else if (WorldLoading.IsMultiplayer)
		{
			#if UNITY_EDITOR
			Debug.Log("[GameController] Multiplayer mode - waiting for countdown synchronization");
			#endif
			
			// MULTIPLAYER: Wait for all players to load, then synchronize countdown start
			if (PhotonNetwork.IsMasterClient)
			{
				#if UNITY_EDITOR
				Debug.Log("[GameController] Master client - waiting for all players to load...");
				#endif
				
				// Wait for all players to set IsLoaded = true
				while (PhotonNetwork.CurrentRoom.Players.Values.Any(p => 
					!p.CustomProperties.ContainsKey(C.IsLoaded) || 
					!(bool)p.CustomProperties[C.IsLoaded]))
				{
					int loadedCount = PhotonNetwork.CurrentRoom.Players.Values.Count(p => 
						p.CustomProperties.ContainsKey(C.IsLoaded) && 
						(bool)p.CustomProperties[C.IsLoaded]);
					#if UNITY_EDITOR
					Debug.Log($"[GameController] Players loaded: {loadedCount}/{PhotonNetwork.CurrentRoom.PlayerCount}");
					#endif
					yield return new WaitForSeconds(0.5f);
				}
				
				#if UNITY_EDITOR
				Debug.Log("[GameController] All players loaded! Sending countdown start event...");
				#endif
				
				// Small delay for stability
				yield return new WaitForSeconds(0.5f);
				
				// Send countdown start event to all players
				PhotonNetwork.RaiseEvent(PE.StartCountdown, null, 
					new RaiseEventOptions() { Receivers = ReceiverGroup.All }, 
					SendOptions.SendReliable);
			}
			else
			{
				#if UNITY_EDITOR
				Debug.Log("[GameController] Client - waiting for master to signal countdown start...");
				#endif
			}
			
			// All players (including master) wait for PE.StartCountdown event
			while (!countdownEventReceived)
			{
				yield return null;
			}
			
			#if UNITY_EDITOR
			Debug.Log("[GameController] Countdown start event received! Starting synchronized countdown");
			#endif
		}
		else
		{
			#if UNITY_EDITOR
			Debug.Log("[GameController] No pre-race cinematic, starting countdown directly");
			#endif
		}

		var countDownObject = Instantiate(CountdownObject);
		countDownObject.SetActive (true);

		// Start countdown-synchronized cinematic (3-2-1 shots, 1 second each)
		if (preRaceCinematic != null && !WorldLoading.IsMultiplayer)
		{
			#if UNITY_EDITOR
			Debug.Log("[GameController] Starting countdown cinematic (3-2-1)");
			#endif
			preRaceCinematic.StartCountdownCinematic();
		}

		yield return new WaitForSeconds (CountdownTime);

		// Stop countdown cinematic before race starts
		if (preRaceCinematic != null && !WorldLoading.IsMultiplayer)
		{
			preRaceCinematic.StopCinematic();
			#if UNITY_EDITOR
			Debug.Log("[GameController] Countdown cinematic stopped, race starting");
			#endif
		}

		OnStartRaceAction.SafeInvoke ();
		m_RaceIsStarted = true;
		m_RaceStartTime = Time.time;
		LogRaceStartedToFirebase ();

		yield return new WaitForSeconds (DellayCountdownShowHide);

		CountdownObject.SetActive (false);
	}

	string GetRaceModeString ()
	{
		if (WorldLoading.IsOpenWorldSession) return "open_world_multiplayer";
		if (WorldLoading.RegimeSettings is GameBalance.OpenWorldRegimeSettings) return "open_world";
		if (WorldLoading.RegimeSettings is GameBalance.DriftRegimeSettings) return "drift";
		return WorldLoading.IsMultiplayer ? "race_multiplayer" : "race";
	}

	void LogRaceStartedToFirebase ()
	{
		if (FirebaseAnalyticsManager.instance == null) return;
		string trackName = WorldLoading.LoadingTrack != null ? WorldLoading.LoadingTrack.TrackName : SceneManager.GetActiveScene ().name;
		int trackId = WorldLoading.LoadingTrack != null && !string.IsNullOrEmpty (WorldLoading.LoadingTrack.SceneName) ? WorldLoading.LoadingTrack.SceneName.GetHashCode () : 0;
		string carName = WorldLoading.PlayerCar != null ? WorldLoading.PlayerCar.CarCaption : "Unknown";
		FirebaseAnalyticsManager.instance.LogRaceStarted (trackId, trackName, GetRaceModeString (), carName, 0);
	}

	void LogRaceCompletedToFirebase ()
	{
		if (FirebaseAnalyticsManager.instance == null) return;
		string trackName = WorldLoading.LoadingTrack != null ? WorldLoading.LoadingTrack.TrackName : SceneManager.GetActiveScene ().name;
		int trackId = WorldLoading.LoadingTrack != null && !string.IsNullOrEmpty (WorldLoading.LoadingTrack.SceneName) ? WorldLoading.LoadingTrack.SceneName.GetHashCode () : 0;
		long timeSeconds = (long)Mathf.Max (0f, Time.time - m_RaceStartTime);
		int position = m_PlayerCar != null ? Mathf.Max (1, PositioningSystem.GetCarPos (m_PlayerCar)) : 0;
		string result = (position == 1) ? "win" : "lose";
		FirebaseAnalyticsManager.instance.LogRaceCompleted (trackId, trackName, result, timeSeconds, position, 0);
	}

	#region Mulriplayer

	Coroutine FinishTimerCoroutine;
	List<MultiplayerCarController> MultiplayerCars = new List<MultiplayerCarController>();

	//Instantiate multiplayer car.
	IEnumerator InstantiateMultiplayerCar ()
	{
		//Wait other players
		while (!LoadingScreenUI.IsLoaded)
		{
			yield return null;
		}

		// Open World joins the room AFTER the scene loads (so cached instantiations
		// from existing players land in the correct scene). Wait until room is joined.
		// Log progress every second so a stuck Photon connection shows up in the
		// device log instead of failing silently with an empty, car-less world.
		float roomWait = 0f;
		int lastLoggedSecond = -1;
		while (!PhotonNetwork.InRoom)
		{
			roomWait += Time.unscaledDeltaTime;
			int sec = Mathf.FloorToInt (roomWait);
			if (sec != lastLoggedSecond && sec > 0)
			{
				lastLoggedSecond = sec;
				Debug.Log ($"[GameController] Waiting for Photon room ({sec}s) — state: {PhotonNetwork.NetworkClientState}, connected: {PhotonNetwork.IsConnected}");
			}
			yield return null;
		}

		Debug.Log ($"[GameController] Joined room '{PhotonNetwork.CurrentRoom?.Name}' with {PhotonNetwork.CurrentRoom?.PlayerCount} player(s) — spawning local car.");

		if (WorldLoading.PlayerCar == null || WorldLoading.PlayerCar.CarPrefab == null)
		{
			Debug.LogError ("[GameController] WorldLoading.PlayerCar (or its CarPrefab) is null — cannot spawn the multiplayer car.");
			yield break;
		}

		if (CarPositions == null || CarPositions.Count == 0)
		{
			Debug.LogError ("[GameController] CarPositions is empty — wire the spawn point transforms on the scene's GameController.");
			yield break;
		}

		//Find start pos — index = this player's order in the room, clamped to the
		//available spawn points so extra players don't index out of range.
		int index = 0;
		var orderedPlayers = PhotonNetwork.CurrentRoom.Players.OrderBy(p => p.Key);
		foreach (var player in orderedPlayers)
		{
			if (player.Value == PhotonNetwork.LocalPlayer)
			{
				break;
			}
			index++;
		}
		index = Mathf.Clamp (index, 0, CarPositions.Count - 1);

		Vector3 pos = CarPositions[index].position;
		Quaternion rot = CarPositions[index].rotation;

		// Open World multiplayer: resume at the player's last saved waypoint
		// instead of the fixed CarPositions[index] spawn point. Singleplayer
		// handles this via ApplyFreeRoamSavedSpawn(), but the multiplayer path
		// returns early in Awake() before that runs, so apply it here.
		TryApplyFreeRoamSavedSpawnToMultiplayer (ref pos, ref rot);

		var spawned = PhotonNetwork.Instantiate (WorldLoading.PlayerCar.CarPrefab.name, pos, rot);
		if (spawned == null)
		{
			Debug.LogError ($"[GameController] PhotonNetwork.Instantiate returned null for prefab '{WorldLoading.PlayerCar.CarPrefab.name}'. " +
				"Its CarPreset must be in MultiplayerSettings.AvailableCarsForMultiplayer (or the regime's car list) so CarPrefabPool can resolve it.");
		}
		else
		{
			Debug.Log ($"[GameController] Spawned local car '{spawned.name}' at spawn point #{index}.");
		}
	}

	/// <summary>
	/// To add a multiplayer car to the game controller.
	/// </summary>
	public virtual void AddMultiplayerCar (MultiplayerCarController multiplayerController)
	{
		// Prevent duplicate registration of the same car
		if (AllCars.Contains(multiplayerController.Car))
		{
			#if UNITY_EDITOR
			Debug.LogWarning($"[GameController] Car '{multiplayerController.Car.name}' already registered. Skipping duplicate AddMultiplayerCar call.");
			#endif
			return;
		}
		
		if (MultiplayerCars.Contains(multiplayerController))
		{
			#if UNITY_EDITOR
			Debug.LogWarning($"[GameController] MultiplayerCarController for '{multiplayerController.Car.name}' already registered. Skipping duplicate.");
			#endif
			return;
		}
		
        SetDriftConfigForCar (multiplayerController.Car);
        AllCars.Add (multiplayerController.Car);
		MultiplayerCars.Add (multiplayerController);
		if (multiplayerController.IsMine)
		{
			m_PlayerCar = multiplayerController.Car;
		}
		RaceEntity.AddMultiplayerCar (multiplayerController);
		
		#if UNITY_EDITOR
		Debug.Log($"[GameController] Successfully added car '{multiplayerController.Car.name}'. Total cars: {AllCars.Count}");
		#endif
	}

	/// <summary>
	/// Send a message about the finish of the race to other players.
	/// </summary>
	public static void SendFinishEvent ()
	{
		PhotonNetwork.RaiseEvent (PE.FinishRace, null, new RaiseEventOptions () { Receivers = ReceiverGroup.All }, SendOptions.SendReliable);
	}

	/// <summary>
	/// Receive multiplayer events (race finish, countdown start, etc.)
	/// </summary>
	public void OnEvent (EventData photonEvent)
	{
		if (photonEvent.Code == PE.FinishRace)
		{
			if (FinishTimerCoroutine == null)
			{
				FinishTimerCoroutine = StartCoroutine (StartFinishRaceTimer ());
			}
			var players = PhotonNetwork.CurrentRoom.Players;
			var finishedCar = MultiplayerCars.FirstOrDefault (c => players.ContainsKey(photonEvent.Sender) && c.PhotonView.Owner == players[photonEvent.Sender]);
			if (finishedCar != null)
			{
				finishedCar.Car.PositioningCar.ForceFinish ();
			}
		}
		else if (photonEvent.Code == PE.StartCountdown)
		{
			#if UNITY_EDITOR
			Debug.Log("[GameController] PE.StartCountdown event received!");
			#endif
			countdownEventReceived = true;
		}
	}

	IEnumerator StartFinishRaceTimer ()
	{
		var timer = B.MultiplayerSettings.SecondsToEndGame;
		var endGameTimerHolder = Instantiate(EndGameTimerHolder);
		endGameTimerHolder.SetActive (true);
		var endGameTimerText = endGameTimerHolder.GetComponentInChildren<TextMeshProUGUI>();
		while (timer >= 0 && AllCars.Any (c => c != null && !c.PositioningCar.IsFinished))
		{
			endGameTimerText.text = string.Format (EndGameTextPrefix, timer);
			timer--;
			yield return new WaitForSeconds (1);
		}

		if (!PlayerCar.PositioningCar.IsFinished)
		{
			PlayerCar.PositioningCar.ForceFinish ();
		}

		// Wait for all remaining cars — but treat null cars (destroyed on disconnect) as finished
		// to avoid hanging forever when a player's device goes offline.
		while (AllCars.Any (c => c != null && !c.PositioningCar.IsFinished))
		{
			yield return null;
		}

		endGameTimerHolder.SetActive (false);
		OnEndGameAction.SafeInvoke ();
	}

	public static void LeaveRoom ()
	{
		if (WorldLoading.IsMultiplayer)
		{
			PhotonNetwork.LeaveRoom ();
		}
	}

	public override void OnDisconnected (DisconnectCause cause)
	{
		System.Action onCloseAction = () =>
		{
			LoadingScreenUI.LoadScene (B.GameSettings.MainMenuSceneName);
		};
		// Pass onCloseAction so the player is actually taken to main menu after closing the popup.
		// For timeout/client causes ShowDisconnectCause calls it immediately; for others on Close click.
		B.MultiplayerSettings.ShowDisconnectCause (cause, onCloseAction);
	}

	/// <summary>
	/// Called on every client when another player leaves or disconnects from the room.
	/// </summary>
	public override void OnPlayerLeftRoom (Player otherPlayer)
	{
		#if UNITY_EDITOR
		Debug.Log($"[GameController] Player left: {otherPlayer.NickName}. Remaining: {PhotonNetwork.CurrentRoom.PlayerCount}");
		#endif

		// Force-finish their car so no waiting loops hang on them
		var leftCar = MultiplayerCars.FirstOrDefault (c => c.PhotonView != null && c.PhotonView.Owner == otherPlayer);
		if (leftCar != null && !leftCar.Car.PositioningCar.IsFinished)
		{
			leftCar.Car.PositioningCar.ForceFinish ();
		}

		if (!m_RaceIsStarted || m_GameIsEnded) return;

		// After the player left, check how many are still in the room
		int remaining = PhotonNetwork.CurrentRoom.PlayerCount;

		if (remaining <= 1 && !WorldLoading.IsOpenWorldSession)
		{
			// Only 1 player left — no point racing alone. Leave room and go to main menu.
			// EXCEPTION: in Open World sessions the player keeps driving solo and waits
			// for others to drop in.
			#if UNITY_EDITOR
			Debug.Log("[GameController] Only 1 player remaining — returning to main menu.");
			#endif
			PhototonNetwork_LeaveAndLoadMenu();
		}
		// else: 2+ players still in race — continue normally.
		// DO NOT start StartFinishRaceTimer here — that would show "one player finished"
		// even though this player just disconnected, not finished the race.
		// The finish timer starts naturally via PE.FinishRace when someone actually wins.
	}

	/// <summary>
	/// Leaves the Photon room and loads the main menu scene.
	/// </summary>
	void PhototonNetwork_LeaveAndLoadMenu ()
	{
		if (PhotonNetwork.InRoom)
			PhotonNetwork.LeaveRoom();
		LoadingScreenUI.LoadScene (B.GameSettings.MainMenuSceneName);
	}

	#endregion //Mulriplayer

	void Update () 
	{
		// Debug: Check Start button detection
		if (CrossPlatformInput.GetStartButton())
		{
			#if UNITY_EDITOR
			Debug.Log($"[GameController] Start button detected! RaceStarted: {m_RaceIsStarted}, GameEnded: {m_GameIsEnded}");
			#endif
		}
		
		// ESC key or Start button to pause/unpause during race
		if (m_RaceIsStarted && !m_GameIsEnded && (Input.GetKeyDown(KeyCode.Escape) || CrossPlatformInput.GetStartButton()))
		{
			#if UNITY_EDITOR
			Debug.Log("[GameController] Pause button pressed (ESC or Start button)");
			#endif
			
			// Find InGameMenu and toggle pause
			InGameMenu inGameMenu = FindObjectOfType<InGameMenu>();
			if (inGameMenu != null)
			{
				// Toggle pause through InGameMenu
				if (!InPause)
				{
					// Check if UI is hidden
					UIToggleController uiToggle = FindObjectOfType<UIToggleController>();
					if (uiToggle != null && !uiToggle.IsUIVisible())
					{
						// First unhide the UI
						uiToggle.ForceShowAllUI();
						#if UNITY_EDITOR
						Debug.Log("[GameController] UI was hidden - showing UI before pause");
						#endif
					}
					
					// Show pause menu
					#if UNITY_EDITOR
					Debug.Log("[GameController] Opening pause menu");
					#endif
					inGameMenu.SendMessage("Show", SendMessageOptions.DontRequireReceiver);
				}
				else
				{
					// Resume game (close menu)
					#if UNITY_EDITOR
					Debug.Log("[GameController] Resuming game");
					#endif
					WindowsController.Instance.OnBack();
				}
			}
			else
			{
				#if UNITY_EDITOR
				Debug.LogWarning("[GameController] InGameMenu not found!");
				#endif
			}
		}
	}
	void FixedUpdate () 
	{
		FixedUpdateAction.SafeInvoke ();
	}

}
