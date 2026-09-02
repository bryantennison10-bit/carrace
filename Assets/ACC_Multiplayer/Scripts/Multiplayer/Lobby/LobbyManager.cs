using Photon.Pun;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Photon.Realtime;

/// <summary>
/// Control the logic of the multiplayer in the main menu.
/// </summary>

public class LobbyManager :WindowWithShowHideAnimators, ILobbyCallbacks, IMatchmakingCallbacks, IConnectionCallbacks
{

	[SerializeField] RoomListUI RoomListHolder;
	[SerializeField] InRoomUI InRoomHolder;
	[SerializeField] InRoomUI InRandomRoomHolder;
	[SerializeField] string LeaveRoomMessage = "leave the room?";
	[Header("Garage Car Control")]
	[SerializeField] bool HideGarageCarWhenClosed = true;
	[Header("Footer Tab Sync")]
	[SerializeField] FooterTabManager FooterTabs;
	[Header("Nickname Settings")]
	[SerializeField] Button ChangeNickNameButton;

	const int MultiplayerFooterTabIndex = 3;
	bool goHomeAfterLeavingRoom;
	Coroutine syncMultiplayerFooterTabCoroutine;

	public bool InRoom
	{
		get
		{
			return PhotonNetwork.IsConnectedAndReady && PhotonNetwork.InRoom;
		}
	}

	static public void ConnectToServer ()
	{
		if (PhotonNetwork.IsConnectedAndReady)
		{
			PhotonNetwork.Disconnect ();
		}

		PhotonNetwork.PhotonServerSettings.AppSettings.FixedRegion = PlayerProfile.ServerToken;
		PhotonNetwork.ConnectUsingSettings();
	}

    void Start ()
	{
        //Initialize custom back action.

        PhotonNetwork.EnableCloseConnection = true;

		System.Action leaveAction = () =>
		{
			PhotonNetwork.LeaveRoom ();
		};

		CustomBackAction = () =>
		{
			if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
			{
				if (!MessageBox.HasActiveMessageBox)
				{
					MessageBox.Show (LeaveRoomMessage, leaveAction, null, "Yes", "Cancel");
				}
			}
			else
			{
				WindowsController.Instance.OnBack (ignoreCustomBackAction: true);
			}
		};
		
		// Setup change nickname button
		SetupChangeNicknameButton();
	}

	public void ConfirmLeaveRoomAndGoHome ()
	{
		if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
		{
			if (!MessageBox.HasActiveMessageBox)
			{
				MessageBox.Show (LeaveRoomMessage, () =>
				{
					goHomeAfterLeavingRoom = true;
					PhotonNetwork.LeaveRoom ();
				}, null, "Yes", "Cancel");
			}
		}
		else if (WindowsController.Instance != null)
		{
			WindowsController.Instance.GoHome ();
		}
	}
	
	void SetupChangeNicknameButton()
	{
		if (ChangeNickNameButton != null && ChangeNickName.Instance != null)
		{
			ChangeNickNameButton.onClick.RemoveAllListeners();
			ChangeNickNameButton.onClick.AddListener(OnChangeNicknameClicked);
		}
	}
	
	void OnChangeNicknameClicked()
	{
		if (ChangeNickName.Instance != null)
		{
			ChangeNickName.Instance.Show();
		}
	}

	public void SetNicknameButtonInteractable(bool value)
	{
		if (ChangeNickNameButton != null)
			ChangeNickNameButton.interactable = value;
	}

	void OnEnable ()
	{
		// Always sync nickname with PlayerProfile when opening multiplayer
		if (PhotonNetwork.NickName != PlayerProfile.NickName)
		{
			PhotonNetwork.NickName = PlayerProfile.NickName;
#if UNITY_EDITOR
			Debug.Log($"[LobbyManager] Updated Photon nickname to: {PlayerProfile.NickName}");
#endif
		}

		if (!PhotonNetwork.IsConnectedAndReady)
		{
			ConnectToServer ();
		} 
		else if (!PhotonNetwork.InLobby)
		{
			PhotonNetwork.JoinLobby ();
		}

		PhotonNetwork.AddCallbackTarget (this);
		UpdateHolders ();
		
		// Register this window with the WindowsController so it knows to hide it when opening other windows
		if (gameObject.activeInHierarchy)
		{
			WindowsController.Instance.OpenWindow(this);
		}
		
		// Hide garage car when multiplayer window is closed (on room list screen)
		if (!PhotonNetwork.InRoom && HideGarageCarWhenClosed)
		{
			var garageSpawner = FindObjectOfType<GarageCarSpawner>();
			if (garageSpawner != null)
			{
				var spawnedCar = garageSpawner.GetSpawnedCar();
				if (spawnedCar != null)
				{
					spawnedCar.SetActive(false);
				}
			}
		}
	}

	void OnDisable ()
	{
		PhotonNetwork.RemoveCallbackTarget (this);
		
		// Refresh garage car when leaving multiplayer window
		// This will spawn the car that was selected in multiplayer
		if (HideGarageCarWhenClosed)
		{
			var garageSpawner = FindObjectOfType<GarageCarSpawner>();
			if (garageSpawner != null)
			{
				// Refresh to spawn the newly selected car (replaces old car)
				garageSpawner.RefreshSpawnedCar();
#if UNITY_EDITOR
				Debug.Log("[LobbyManager] Refreshed garage car to show selected multiplayer car");
#endif
			}
		}
	}

	public void CheckCurrentConnection ()
	{
		if (InRoom)
		{
			WindowsController.Instance.OpenWindow (this);
			SyncMultiplayerFooterTab ();

			if (PhotonNetwork.LocalPlayer.IsMasterClient)
			{
				PhotonNetwork.CurrentRoom.IsOpen = true;
				PhotonNetwork.CurrentRoom.IsVisible = true;
			}
		}
	}

	void SelectMultiplayerFooterTab ()
	{
		if (FooterTabs == null)
		{
			FooterTabs = FindObjectOfType<FooterTabManager> ();
		}

		if (FooterTabs != null)
		{
			FooterTabs.SelectTab (MultiplayerFooterTabIndex, closeOpenWindows: false);
		}
	}

	void SyncMultiplayerFooterTab ()
	{
		SelectMultiplayerFooterTab ();

		if (syncMultiplayerFooterTabCoroutine != null)
		{
			StopCoroutine (syncMultiplayerFooterTabCoroutine);
		}
		syncMultiplayerFooterTabCoroutine = StartCoroutine (SyncMultiplayerFooterTabRoutine ());
	}

	IEnumerator SyncMultiplayerFooterTabRoutine ()
	{
		yield return null;
		SelectMultiplayerFooterTab ();
		syncMultiplayerFooterTabCoroutine = null;
	}

	public void UpdateHolders ()
	{
		bool inRoom = PhotonNetwork.InRoom;
		bool inRandomRoom = inRoom && PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(C.RandomRoom);

		RoomListHolder.SetActive (!inRoom);
		InRoomHolder.SetActive (inRoom && !inRandomRoom);
		InRandomRoomHolder.SetActive (inRandomRoom);
		
		// Hide garage car when in room (multiplayer lobby)
		if (inRoom)
		{
			var garageSpawner = FindObjectOfType<GarageCarSpawner>();
			if (garageSpawner != null)
			{
				var spawnedCar = garageSpawner.GetSpawnedCar();
				if (spawnedCar != null)
				{
					spawnedCar.SetActive(false);
#if UNITY_EDITOR
					Debug.Log("[LobbyManager] Hiding garage car because player is in room");
#endif
				}
			}
		}
	}

	public void OnJoinedRoom ()
	{
#if UNITY_EDITOR
		Debug.Log ("On joined room");
#endif

		UpdateHolders ();
	}

	public void OnLeftRoom ()
	{
#if UNITY_EDITOR
		Debug.Log ("On left room");
#endif

		UpdateHolders ();

		InRoomHolder.RemoveAllPlayers ();

		if (goHomeAfterLeavingRoom)
		{
			goHomeAfterLeavingRoom = false;
			if (WindowsController.Instance != null)
			{
				WindowsController.Instance.BackToMainMenu ();
			}
		}
	}

	public void OnRoomListUpdate (List<RoomInfo> roomList)
	{
		if (RoomListHolder.gameObject.activeInHierarchy)
		{
			RoomListHolder.OnRoomListUpdate (roomList);
		}
	}

	public void OnCreateRoomFailed (short returnCode, string message)
	{
		Debug.LogErrorFormat ("Create room failed, error message: {0}", message);
		MessageBox.Show (message);
	}

	public void OnJoinRoomFailed (short returnCode, string message)
	{
		Debug.LogErrorFormat ("Join room failed, error message: {0}", message);
		MessageBox.Show (message);
	}

	public void OnJoinRandomFailed (short returnCode, string message)
	{
		//Create room if not found available
		if (returnCode == 32760)
		{
			RoomListHolder.CreateRandomRoom ();
		}
		else
		{
			Debug.LogErrorFormat ("Join random room failed, error message: {0}", message);
			MessageBox.Show (message);
		}
	}

	#region Callbacks for log

	public void OnCreatedRoom ()
	{
#if UNITY_EDITOR
		Debug.Log ("Room is created");
#endif
	}

	public void OnConnectedToMaster ()
	{
#if UNITY_EDITOR
		Debug.Log ("Connected to master");
#endif
		PhotonNetwork.JoinLobby ();
	}

	public void OnJoinedLobby ()
	{
#if UNITY_EDITOR
		Debug.Log ("On joined lobby");
#endif
	}

	public void OnLeftLobby ()
	{
#if UNITY_EDITOR
		Debug.Log ("On left lobby");
#endif
	}

	public void OnConnected ()
	{
#if UNITY_EDITOR
		Debug.Log ("Connected to Photon");
#endif
	}

	public void OnDisconnected (DisconnectCause cause)
	{
		// When user clicks OK on disconnect message, go back to career/main menu
		System.Action onCloseAction = () =>
		{
#if UNITY_EDITOR
			Debug.Log("[LobbyManager] Disconnect message closed - returning to career page");
#endif
			
			// Close multiplayer window
			WindowsController.Instance.BackToMainMenu();
		};
		
		B.MultiplayerSettings.ShowDisconnectCause (cause, onCloseAction);
        RoomListHolder.OnDisconnected();
    }

	#endregion //Callbacks for log

	#region EmptyCallbacks

	public void OnFriendListUpdate (List<FriendInfo> friendList)
	{
	}

	public void OnLobbyStatisticsUpdate (List<TypedLobbyInfo> lobbyStatistics)
	{
	}

	public void OnRegionListReceived (RegionHandler regionHandler)
	{
	}

	public void OnCustomAuthenticationResponse (Dictionary<string, object> data)
	{
	}

	public void OnCustomAuthenticationFailed (string debugMessage)
	{
	}

	#endregion //EmptyCallbacks
}
