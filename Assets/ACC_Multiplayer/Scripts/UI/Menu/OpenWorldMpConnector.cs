using System.Collections;
using ExitGames.Client.Photon;
using Photon.Pun;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Photon.Realtime;
using UnityEngine;
using GameBalance;

/// <summary>
/// Headless multiplayer connector for Open World mode (no lobby UI).
///
/// Region forced to IndiaRegion ("in") — every India MP player connects to the
/// same Photon master server. Without this, players on different
/// PlayerProfile.ServerToken regions can never see each other's rooms (rooms
/// are scoped to a master server) and auto-merge cannot fix it cross-region.
/// If the player is already connected to the regular lobby on a different
/// region, BeginConnect forces a disconnect so the reconnect lands on "in".
///
/// Join strategy — atomic fill-or-create:
///   JoinRandomOrCreateRoom (FillRoom + "OW" filter). Server-side atomic
///   operation — eliminates the race where N players hit "no room" at the
///   same moment and each creates their own.
///
/// Auto-merge — consolidates accidentally split rooms:
///   Master client checks CountOfRooms every MergeCheckInterval seconds.
///   If multiple rooms exist, room isn't full, and room is old enough, master
///   broadcasts MergeEventCode. Every player leaves and rejoins via
///   JoinRandomOrCreateRoom (FillRoom) → funnels into the largest existing room.
/// </summary>
public class OpenWorldMpConnector : MonoBehaviourPunCallbacks, IOnEventCallback
{
	static OpenWorldMpConnector instance;

	// Custom room property key that marks a room as an open-world session.
	const string OwKey = "OW";
	const byte MergeEventCode = 87;
	const byte OwMaxPlayers = 16;
	// Force every India MP player onto the same Photon master server ("in" = Asia/India
	// cluster). Without this, players on different PlayerProfile.ServerToken regions
	// land on different master servers and JoinRandomOrCreateRoom can never match
	// them — they end up in separate rooms with no way for auto-merge to consolidate.
	const string IndiaRegion = "in";
	const float MergeCheckInterval = 3f;
	const float MergeMinRoomAge = 5f;       // don't merge rooms that just started
	const float MergeNonMasterDelay = 1.5f; // non-master players wait before leaving

	static readonly Hashtable OwFilter = new Hashtable { { OwKey, true } };

	TrackPreset pendingTrack;
	TrackPreset sessionTrack;               // kept for the whole session (not cleared on join)
	bool sceneReady;
	bool joinTriggered;
	bool sessionStarted;
	bool photonRatesApplied;
	int previousSendRate;
	int previousSerializationRate;
	Coroutine joinWatchdogCoroutine;
	Coroutine retryJoinCoroutine;
	Coroutine mergeCheckerCoroutine;
	float lastJoinAttemptRealtime;
	float roomJoinedRealtime;
	const float JoinWatchdogInterval = 0.5f;
	const float JoinRetryDelay = 2f;
	const float JoinAttemptTimeout = 12f;

	public static void Begin (TrackPreset track)
	{
		if (track == null)
		{
			Debug.LogError ("[OpenWorldMP] track is null.");
			return;
		}

		if (instance == null)
		{
			var go = new GameObject ("OpenWorldMpConnector");
			DontDestroyOnLoad (go);
			instance = go.AddComponent<OpenWorldMpConnector> ();
		}
		instance.StartFlow (track);
	}

	void StartFlow (TrackPreset track)
	{
		pendingTrack = track;
		sessionTrack = track;
		sceneReady = false;
		joinTriggered = false;
		sessionStarted = true;
		lastJoinAttemptRealtime = 0f;
		roomJoinedRealtime = 0f;

		StopAllManagedCoroutines ();

		WorldLoading.IsMultiplayer = true;
		WorldLoading.LoadingTrack = track;

		var regime = track.RegimeSettings;
		if (WorldLoading.PlayerCar == null && regime != null && regime.AvailableCars != null && regime.AvailableCars.Count > 0)
		{
			WorldLoading.PlayerCar = regime.AvailableCars[0];
		}

		if (regime != null)
		{
			CarPrefabPool.RegisterCars (regime.AvailableCars);
		}

		if (WorldLoading.PlayerCar != null)
		{
			PhotonNetwork.LocalPlayer.SetCustomProperties (
				C.CarName, WorldLoading.PlayerCar.CarCaption,
				C.CarColorIndex, PlayerProfile.GetCarColorIndex (WorldLoading.PlayerCar),
				C.IsReady, false);
		}

		WorldLoading.SkipCountdown = true;
		WorldLoading.IsOpenWorldSession = true;
		ApplyOpenWorldPhotonRates ();

		PhotonNetwork.NickName = PlayerProfile.NickName;
		PhotonNetwork.AutomaticallySyncScene = false;

		string regimeSceneName = regime != null ? regime.RegimeSceneName : "RaceRegimeScene";
		LoadingScreenUI.LoadScene (track.SceneName, regimeSceneName);

		StartCoroutine (WaitForSceneReady ());
		BeginConnect ();
		joinWatchdogCoroutine = StartCoroutine (JoinWatchdog ());
	}

	void StopAllManagedCoroutines ()
	{
		if (joinWatchdogCoroutine != null) { StopCoroutine (joinWatchdogCoroutine); joinWatchdogCoroutine = null; }
		if (retryJoinCoroutine != null) { StopCoroutine (retryJoinCoroutine); retryJoinCoroutine = null; }
		if (mergeCheckerCoroutine != null) { StopCoroutine (mergeCheckerCoroutine); mergeCheckerCoroutine = null; }
	}

	IEnumerator WaitForSceneReady ()
	{
		while (GameController.Instance == null || !LoadingScreenUI.IsLoaded)
			yield return null;
		sceneReady = true;
		TryJoin ();
	}

	void BeginConnect ()
	{
		bool connected = PhotonNetwork.IsConnected;
		bool inRoom = PhotonNetwork.InRoom;
		bool onMaster = PhotonNetwork.Server == ServerConnection.MasterServer;

		// If the player is already connected from the regular lobby on a different
		// region, disconnect — only after reconnecting on IndiaRegion can they share
		// a room with other India MP players.
		if (connected && !IsOnIndiaRegion ())
		{
			PhotonNetwork.Disconnect ();
			return;
		}

		if (connected && onMaster && !inRoom) return;
		if (connected && inRoom) { PhotonNetwork.LeaveRoom (); return; }
		if (!connected) { ConnectToPhoton (); return; }
	}

	static bool IsOnIndiaRegion ()
	{
		var region = PhotonNetwork.NetworkingClient != null ? PhotonNetwork.NetworkingClient.CloudRegion : null;
		if (string.IsNullOrEmpty (region)) return false;
		// CloudRegion can come back as "in" or "in/*" (cluster suffix). Match prefix only.
		int slash = region.IndexOf ('/');
		string baseRegion = slash >= 0 ? region.Substring (0, slash) : region;
		return string.Equals (baseRegion, IndiaRegion, System.StringComparison.OrdinalIgnoreCase);
	}

	IEnumerator JoinWatchdog ()
	{
		while (sessionStarted && pendingTrack != null && !PhotonNetwork.InRoom)
		{
			if (joinTriggered && lastJoinAttemptRealtime > 0f &&
			    Time.realtimeSinceStartup - lastJoinAttemptRealtime > JoinAttemptTimeout)
			{
				Debug.LogWarning ("[OpenWorldMP] Join attempt timed out; retrying connection.");
				joinTriggered = false;

				if (PhotonNetwork.IsConnected)
				{
					PhotonNetwork.Disconnect ();
					yield return new WaitForSecondsRealtime (JoinWatchdogInterval);
					continue;
				}
			}

			if (!joinTriggered)
			{
				BeginConnect ();
				TryJoin ();
			}

			yield return new WaitForSecondsRealtime (JoinWatchdogInterval);
		}

		joinWatchdogCoroutine = null;
	}

	void ConnectToPhoton ()
	{
		if (PhotonNetwork.NetworkClientState != ClientState.PeerCreated &&
		    PhotonNetwork.NetworkClientState != ClientState.Disconnected)
			return;

		// India MP forces region instead of using PlayerProfile.ServerToken so all
		// players land on the same master server. See IndiaRegion constant comment.
		PhotonNetwork.PhotonServerSettings.AppSettings.FixedRegion = IndiaRegion;
		PhotonNetwork.ConnectUsingSettings ();
	}

	void TryJoin ()
	{
		if (!sessionStarted) return;
		if (!sceneReady) return;
		if (joinTriggered) return;
		if (pendingTrack == null) return;
		if (!PhotonNetwork.IsConnectedAndReady) return;
		if (PhotonNetwork.Server != ServerConnection.MasterServer) return;
		if (PhotonNetwork.InRoom) return;

		joinTriggered = true;
		lastJoinAttemptRealtime = Time.realtimeSinceStartup;

		// Atomic on the master server: join the largest matching OW room OR create one.
		// Eliminates the JoinRandomRoom-then-CreateRoom race where simultaneous joiners
		// each get "no rooms" and end up creating their own.
		string roomName = "OW_" + Application.version + "_" + Random.Range (1000, 9999);
		int roomNumber = Mathf.Max (1, PhotonNetwork.CountOfRooms + 1);
		var props = new Hashtable
		{
			{ OwKey, true },
			{ C.RoomDisplayNumber, roomNumber },
			{ C.RoomDisplayName, "Room no. " + roomNumber }
		};
		var options = new RoomOptions
		{
			MaxPlayers = OwMaxPlayers,
			IsOpen = true,
			IsVisible = true,           // must be visible so matchmaking can discover it
			CleanupCacheOnLeave = true,
			PublishUserId = true,
			EmptyRoomTtl = 0,           // delete empty rooms immediately
			PlayerTtl = 0,              // don't keep ghost slots for disconnected players
			CustomRoomProperties = props,
			CustomRoomPropertiesForLobby = new[] { OwKey, C.RoomDisplayName, C.RoomDisplayNumber },
		};

		PhotonNetwork.JoinRandomOrCreateRoom (
			OwFilter, 0, MatchmakingMode.FillRoom, TypedLobby.Default, null,
			roomName, options);
	}

	// ── Merge ─────────────────────────────────────────────────────────────────

	void StartMergeChecker ()
	{
		if (mergeCheckerCoroutine != null) return;
		mergeCheckerCoroutine = StartCoroutine (MergeChecker ());
	}

	void StopMergeChecker ()
	{
		if (mergeCheckerCoroutine == null) return;
		StopCoroutine (mergeCheckerCoroutine);
		mergeCheckerCoroutine = null;
	}

	IEnumerator MergeChecker ()
	{
		while (PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient)
		{
			yield return new WaitForSecondsRealtime (MergeCheckInterval);

			if (!PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient) break;

			var room = PhotonNetwork.CurrentRoom;
			bool roomFull = room.PlayerCount >= room.MaxPlayers;
			bool roomOld = Time.realtimeSinceStartup - roomJoinedRealtime > MergeMinRoomAge;
			bool multipleRooms = PhotonNetwork.CountOfRooms > 1;

			if (!roomFull && roomOld && multipleRooms)
			{
				Debug.Log ($"[OpenWorldMP] {PhotonNetwork.CountOfRooms} rooms detected — triggering merge.");
				TriggerMerge ();
				yield break;
			}
		}
		mergeCheckerCoroutine = null;
	}

	void TriggerMerge ()
	{
		// Notify every player in this room (including self) to vacate and rejoin.
		// Non-master players delay MergeNonMasterDelay so the master leaves first
		// and the destination room already exists when they try to join.
		var eventOptions = new RaiseEventOptions { Receivers = ReceiverGroup.All };
		PhotonNetwork.RaiseEvent (MergeEventCode, null, eventOptions, SendOptions.SendReliable);
	}

	public void OnEvent (EventData photonEvent)
	{
		if (photonEvent.Code != MergeEventCode) return;

		float delay = PhotonNetwork.IsMasterClient ? 0f : MergeNonMasterDelay;
		StartCoroutine (LeaveForMerge (delay));
	}

	IEnumerator LeaveForMerge (float delay)
	{
		if (delay > 0f)
			yield return new WaitForSecondsRealtime (delay);

		if (!PhotonNetwork.InRoom) yield break;

		// Restore pendingTrack so OnLeftRoom knows this is a merge, not a session end.
		pendingTrack = sessionTrack;
		PhotonNetwork.LeaveRoom ();
		// OnLeftRoom → TryJoin → JoinRandomRoom(FillRoom) → largest existing OW room
	}

	// ── Photon callbacks ───────────────────────────────────────────────────────

	public override void OnConnectedToMaster ()
	{
		TryJoin ();
	}

	public override void OnLeftRoom ()
	{
		StopMergeChecker ();

		if (sessionStarted && pendingTrack != null)
		{
			joinTriggered = false;
			TryJoin ();
		}
		else
		{
			WorldLoading.IsOpenWorldSession = false;
			RestorePhotonRates ();
			sessionStarted = false;
		}
	}

	public override void OnJoinedRoom ()
	{
		roomJoinedRealtime = Time.realtimeSinceStartup;
		pendingTrack = null;
		joinTriggered = false;
		lastJoinAttemptRealtime = 0f;

		if (retryJoinCoroutine != null) { StopCoroutine (retryJoinCoroutine); retryJoinCoroutine = null; }

		if (PhotonNetwork.IsMasterClient)
			StartMergeChecker ();
	}

	public override void OnMasterClientSwitched (Player newMasterClient)
	{
		if (newMasterClient.IsLocal)
			StartMergeChecker ();
		else
			StopMergeChecker ();
	}

	public override void OnJoinRandomFailed (short returnCode, string message)
	{
		// With JoinRandomOrCreateRoom this should not fire (server falls back to create).
		// If it does, the create attempt failed — schedule a retry.
		Debug.LogWarning ("[OpenWorldMP] JoinRandomOrCreate fallback failed: " + message);
		joinTriggered = false;
		ScheduleJoinRetry ();
	}

	public override void OnJoinRoomFailed (short returnCode, string message)
	{
		Debug.LogError ("[OpenWorldMP] Join failed: " + message);
		joinTriggered = false;
		ScheduleJoinRetry ();
	}

	public override void OnCreateRoomFailed (short returnCode, string message)
	{
		Debug.LogError ("[OpenWorldMP] Create failed: " + message);
		joinTriggered = false;
		ScheduleJoinRetry ();
	}

	public override void OnDisconnected (DisconnectCause cause)
	{
		Debug.LogWarning ("[OpenWorldMP] Disconnected: " + cause);
		joinTriggered = false;

		if (sessionStarted && pendingTrack != null)
			ConnectToPhoton ();
		else
			RestorePhotonRates ();
	}

	// ── Helpers ────────────────────────────────────────────────────────────────

	void ScheduleJoinRetry ()
	{
		if (!sessionStarted || pendingTrack == null) return;
		if (retryJoinCoroutine != null) return;
		retryJoinCoroutine = StartCoroutine (RetryJoinAfterDelay ());
	}

	IEnumerator RetryJoinAfterDelay ()
	{
		yield return new WaitForSecondsRealtime (JoinRetryDelay);
		retryJoinCoroutine = null;

		if (!sessionStarted || pendingTrack == null || PhotonNetwork.InRoom) yield break;

		BeginConnect ();
		TryJoin ();
	}

	void ApplyOpenWorldPhotonRates ()
	{
		if (photonRatesApplied) return;

		previousSendRate = PhotonNetwork.SendRate;
		previousSerializationRate = PhotonNetwork.SerializationRate;
		PhotonNetwork.SendRate = Mathf.Max (PhotonNetwork.SendRate, 30);
		PhotonNetwork.SerializationRate = Mathf.Max (PhotonNetwork.SerializationRate, 20);
		photonRatesApplied = true;
	}

	void RestorePhotonRates ()
	{
		if (!photonRatesApplied) return;

		PhotonNetwork.SendRate = previousSendRate;
		PhotonNetwork.SerializationRate = previousSerializationRate;
		photonRatesApplied = false;
	}

	void OnDestroy ()
	{
		RestorePhotonRates ();
		if (instance == this) instance = null;
	}
}
