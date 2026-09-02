using System;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Chat;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using AuthenticationValues = Photon.Chat.AuthenticationValues;

public class DriveZoneChatManager : MonoBehaviour, IChatClientListener, IOnEventCallback, IInRoomCallbacks
{
	public const string GlobalChannel = "global";
	public const string MarketplaceChannel = "marketplace";
	public const string SystemSender = "System";
	const string ChatUserIdKey = "DriveZoneChatUserId";
	const byte PunRoomChatEvent = 86;
	const string DefaultPhotonChatRegion = "asia";

	[SerializeField] bool connectOnStart = true;
	[SerializeField] int historyLengthToFetch = 0; // 0 = fresh start every session, no old messages from server
	[SerializeField] int maxMessageLength = 120;
	[SerializeField] float sendCooldown = 5f;

	public event Action<string> ChannelSelected;
	public event Action<string, int> ChannelUnreadChanged;
	public event Action<DriveZoneChatMessage> MessageReceived;
	public event Action<string> ConnectionStatusChanged;
	// fired when the active room channel changes (new room joined, or left room — null when no room)
	public event Action<string, string> RoomChannelChanged;
	// fired every time a fresh chat connection is established (app start, reconnect)
	public event Action OnNewSession;

	readonly Dictionary<string, int> unreadByChannel = new Dictionary<string, int>();
	readonly HashSet<string> subscribedChannels = new HashSet<string>();
	// Maps stable Photon Chat userId → display name, populated as messages arrive.
	// Used so join/leave notifications show a real name instead of the raw stable ID.
	readonly Dictionary<string, string> knownDisplayNames = new Dictionary<string, string>();

	ChatClient chatClient;
	string selectedChannel;
	string roomChannel;
	string previousRoomChannel;
	string lastLocalEchoChannel;
	string lastLocalEchoText;
	float lastLocalEchoTime;
	float lastSendTime;
	bool usePunRoomFallback;
	bool announcedLocalRoomJoin;
	bool chatAppInvalid;
	bool intentionalDisconnect;
	Coroutine reconnectCoroutine;
	const float ReconnectDelay = 5f;

	public string SelectedChannel { get { return selectedChannel; } }
	public bool IsConnected { get { return chatClient != null && chatClient.CanChat; } }
	public bool IsPunRoomFallback { get { return usePunRoomFallback; } }

	void Start ()
	{
		PhotonNetwork.AddCallbackTarget (this);
		RefreshRoomChannel ();
		selectedChannel = GlobalChannel;
		if (connectOnStart)
		{
			Connect ();
		}
	}

	void Update ()
	{
		if (chatClient != null)
		{
			chatClient.Service ();
		}

		RefreshRoomChannel ();
	}

	void OnDestroy ()
	{
		PhotonNetwork.RemoveCallbackTarget (this);
		Disconnect ();
	}

	void OnApplicationQuit ()
	{
		Disconnect ();
	}

	public void Connect ()
	{
		if (chatClient != null && chatClient.State != ChatState.Disconnected)
			return;

		intentionalDisconnect = false;

		var settings = BuildChatSettings ();
		if (settings == null || string.IsNullOrEmpty (settings.AppIdChat))
		{
			usePunRoomFallback = true;
			RefreshRoomChannel ();
			if (!string.IsNullOrEmpty (roomChannel))
			{
				SelectChannel (roomChannel);
			}
			SetStatus ("PUN Room Chat");
			Debug.LogWarning ("[DriveZoneChat] Photon Chat App ID missing. Using PUN room chat fallback.");
			return;
		}

		usePunRoomFallback = false;
		chatClient = new ChatClient (this);
#if !UNITY_WEBGL
		chatClient.UseBackgroundWorkerForSending = true;
#endif
		chatClient.AuthValues = new AuthenticationValues (BuildUserId ());
		chatClient.ConnectUsingSettings (settings);
		SetStatus ("Connecting");
	}

	public void Disconnect ()
	{
		intentionalDisconnect = true;
		if (reconnectCoroutine != null)
		{
			StopCoroutine (reconnectCoroutine);
			reconnectCoroutine = null;
		}
		if (chatClient != null)
		{
			chatClient.Disconnect ();
			chatClient = null;
		}
	}

	public void SelectGlobal ()
	{
		if (usePunRoomFallback || chatAppInvalid)
		{
			SetStatus ("Global needs Chat App ID");
			return;
		}
		SelectChannel (GlobalChannel);
	}

	public void SelectMarketplace ()
	{
		if (usePunRoomFallback)
		{
			SetStatus ("Marketplace needs Photon Chat App ID");
			return;
		}
		SelectChannel (MarketplaceChannel);
	}

	public void SelectRoom ()
	{
		RefreshRoomChannel ();
		if (!string.IsNullOrEmpty (roomChannel))
		{
			SelectChannel (roomChannel);
		}
		else
		{
			SetStatus ("Join a room for multiplayer chat");
		}
	}

	public void SelectChannel (string channel)
	{
		if (string.IsNullOrEmpty (channel))
			return;

		selectedChannel = channel;
		if (IsConnected)
		{
			SubscribeIfNeeded (selectedChannel);
		}
		SetUnread (selectedChannel, 0);
		ChannelSelected?.Invoke (selectedChannel);
	}

	public bool SendSelectedChannelMessage (string message)
	{
		return SendMessageToChannel (selectedChannel, message);
	}

	public bool SendMessageToChannel (string channel, string message)
	{
		if (string.IsNullOrEmpty (channel) || string.IsNullOrEmpty (message))
			return false;

		message = message.Trim ();
		if (message.Length == 0)
			return false;

		if (message.Length > maxMessageLength)
		{
			message = message.Substring (0, maxMessageLength);
		}

		if (Time.unscaledTime - lastSendTime < sendCooldown)
		{
			SetStatus ("Wait before sending again");
			return false;
		}

		if (ShouldUsePunRoomChat (channel))
		{
			return SendPunRoomMessage (channel, message);
		}

		if (!IsConnected)
		{
			SetStatus ("Chat not connected");
			return false;
		}

		SubscribeIfNeeded (channel);
		// Embed display name in payload so receivers always show the current name,
		// even if the player renamed after connecting. Format: object[] { name, text }
		if (!chatClient.PublishMessage (channel, new object[] { GetLocalDisplayName (), message }))
		{
			SetStatus ("Message not sent");
			return false;
		}

		lastSendTime = Time.unscaledTime;
		RememberLocalEcho (channel, message);
		MessageReceived?.Invoke (new DriveZoneChatMessage (channel, GetLocalDisplayName (), message, DateTime.Now));
		SetStatus ("Sent");
		return true;
	}

	public string GetRoomChannelName ()
	{
		RefreshRoomChannel ();
		return roomChannel;
	}

	public string GetDisplayName (string channel)
	{
		if (channel == GlobalChannel) return "Global Chat";
		if (channel == MarketplaceChannel) return "Marketplace";
		if (channel == roomChannel || channel == "room_chat") return "Multiplayer";
		return channel;
	}

	public int GetUnreadCount (string channel)
	{
		int count;
		return unreadByChannel.TryGetValue (channel, out count) ? count : 0;
	}

	public bool IsLocalSender (string sender)
	{
		string localName = GetLocalDisplayName ();
		return sender == localName || sender == SanitizeChannelPart (localName);
	}

	void SubscribeBaseChannels ()
	{
		SubscribeIfNeeded (GlobalChannel);
		RefreshRoomChannel ();
		if (!string.IsNullOrEmpty (roomChannel))
		{
			SubscribeIfNeeded (roomChannel);
		}
		SubscribeIfNeeded (selectedChannel);
		SelectChannel (selectedChannel);
	}

	void SubscribeIfNeeded (string channel)
	{
		if (chatClient == null || string.IsNullOrEmpty (channel) || subscribedChannels.Contains (channel))
			return;

		chatClient.Subscribe (channel, 0, historyLengthToFetch, GetChannelCreationOptions (channel));
		subscribedChannels.Add (channel);
	}

	void RefreshRoomChannel ()
	{
		string newRoomChannel = null;
		if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null)
		{
			newRoomChannel = "room_" + SanitizeChannelPart (PhotonNetwork.CurrentRoom.Name);
		}

		if (roomChannel == newRoomChannel)
			return;

		previousRoomChannel = roomChannel;
		roomChannel = newRoomChannel;

		// Clean up old room — unsubscribe from its channel and clear its unread count
		if (!string.IsNullOrEmpty (previousRoomChannel))
		{
			unreadByChannel.Remove (previousRoomChannel);
			ChannelUnreadChanged?.Invoke (previousRoomChannel, 0);
			if (IsConnected && chatClient != null)
			{
				chatClient.Unsubscribe (new [] { previousRoomChannel });
				subscribedChannels.Remove (previousRoomChannel);
			}
		}

		RoomChannelChanged?.Invoke (previousRoomChannel, roomChannel);

		if (!string.IsNullOrEmpty (roomChannel) && IsConnected)
		{
			SubscribeIfNeeded (roomChannel);
		}

		if (!string.IsNullOrEmpty (roomChannel) && ShouldAutoSwitchToRoomChannel ())
		{
			SetStatus ("Room Chat");
		}

		if (!string.IsNullOrEmpty (roomChannel) && !announcedLocalRoomJoin)
		{
			announcedLocalRoomJoin = true;
			EmitJoinedMessage (roomChannel, GetLocalDisplayName ());
		}
		else if (string.IsNullOrEmpty (roomChannel))
		{
			announcedLocalRoomJoin = false;
		}
	}

	bool ShouldAutoSwitchToRoomChannel ()
	{
		return string.IsNullOrEmpty (selectedChannel) ||
		       selectedChannel == previousRoomChannel;
	}

	bool ShouldUsePunRoomChat (string channel)
	{
		RefreshRoomChannel ();
		if (!PhotonNetwork.IsConnected || !PhotonNetwork.InRoom || string.IsNullOrEmpty (roomChannel))
			return usePunRoomFallback;

		return channel == roomChannel || channel == "room_chat";
	}

	bool SendPunRoomMessage (string channel, string message)
	{
		RefreshRoomChannel ();
		if (string.IsNullOrEmpty (roomChannel))
		{
			SetStatus ("Create or join room first");
			return false;
		}

		if (channel != roomChannel)
		{
			SelectChannel (roomChannel);
			channel = roomChannel;
		}

		if (!PhotonNetwork.IsConnected || !PhotonNetwork.InRoom)
		{
			SetStatus ("Create or join room first");
			return false;
		}

		lastSendTime = Time.unscaledTime;
		var data = new object[] { GetLocalDisplayName (), message };
		PhotonNetwork.RaiseEvent (
			PunRoomChatEvent,
			data,
			new RaiseEventOptions { Receivers = ReceiverGroup.Others },
			SendOptions.SendReliable);
		Debug.LogFormat ("[DriveZoneChat] Sent room message via PUN event in {0}: {1}", roomChannel, message);
		RememberLocalEcho (roomChannel, message);
		MessageReceived?.Invoke (new DriveZoneChatMessage (roomChannel, GetLocalDisplayName (), message, DateTime.Now));
		SetStatus ("Sent");
		return true;
	}

	void RememberLocalEcho (string channel, string message)
	{
		lastLocalEchoChannel = channel;
		lastLocalEchoText = message;
		lastLocalEchoTime = Time.unscaledTime;
	}

	bool IsRecentLocalEcho (string channel, string sender, string message)
	{
		if (Time.unscaledTime - lastLocalEchoTime > 3f)
			return false;

		return channel == lastLocalEchoChannel &&
		       message == lastLocalEchoText &&
		       IsLocalSender (sender);
	}

	string GetLocalDisplayName ()
	{
		if (!string.IsNullOrEmpty (PhotonNetwork.NickName))
			return PhotonNetwork.NickName;
		if (!string.IsNullOrEmpty (PlayerProfile.NickName))
			return PlayerProfile.NickName;
		return "Player";
	}

	static string GetRoomNameFromChannel (string channel)
	{
		const string prefix = "room_";
		if (!string.IsNullOrEmpty (channel) && channel.StartsWith (prefix))
			return channel.Substring (prefix.Length);
		return null;
	}

	string GetDisplayRoomNameForMessage (string channel)
	{
		if (channel == roomChannel && PhotonNetwork.IsConnected && PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null)
		{
			return GetPhotonRoomDisplayName (PhotonNetwork.CurrentRoom);
		}

		return GetRoomNameFromChannel (channel);
	}

	static string GetPhotonRoomDisplayName (Room room)
	{
		if (room.CustomProperties != null && room.CustomProperties.ContainsKey (C.RoomDisplayName))
		{
			string displayName = room.CustomProperties[C.RoomDisplayName] as string;
			if (!string.IsNullOrEmpty (displayName))
			{
				return displayName;
			}
		}

		return room.Name;
	}

	static string SanitizeChannelPart (string value)
	{
		if (string.IsNullOrEmpty (value))
			return "default";

		char[] chars = value.ToCharArray ();
		for (int i = 0; i < chars.Length; i++)
		{
			if (!char.IsLetterOrDigit (chars[i]) && chars[i] != '_' && chars[i] != '-')
			{
				chars[i] = '_';
			}
		}
		return new string (chars);
	}

	static string BuildUserId ()
	{
		// Use a stable per-device ID that does NOT include the nickname.
		// Previously the format was "{nickName}_{id}", which caused Photon Chat to
		// treat a renamed player as a completely new user (different userId = new subscriber).
		// Now the userId is just the stable random part, and the display name travels
		// inside each message payload instead.
		if (!PlayerPrefs.HasKey (ChatUserIdKey))
		{
			PlayerPrefs.SetString (ChatUserIdKey, Guid.NewGuid ().ToString ("N").Substring (0, 8));
		}

		return PlayerPrefs.GetString (ChatUserIdKey);
	}

	static string ToDisplaySender (string sender)
	{
		if (string.IsNullOrEmpty (sender))
			return "Player";

		int splitIndex = sender.LastIndexOf ('_');
		return splitIndex > 0 ? sender.Substring (0, splitIndex) : sender;
	}

	static ChatAppSettings BuildChatSettings ()
	{
		if (PhotonNetwork.PhotonServerSettings == null)
			return null;

		AppSettings appSettings = PhotonNetwork.PhotonServerSettings.AppSettings;
		string chatRegion = GetPhotonChatRegion (appSettings);
		return new ChatAppSettings
		{
			AppIdChat = appSettings.AppIdChat,
			AppVersion = appSettings.AppVersion,
			FixedRegion = chatRegion,
			NetworkLogging = appSettings.NetworkLogging,
			Protocol = appSettings.Protocol,
			EnableProtocolFallback = appSettings.EnableProtocolFallback,
			Server = appSettings.IsDefaultNameServer ? null : appSettings.Server,
			Port = (ushort)appSettings.Port,
			ProxyServer = appSettings.ProxyServer
		};
	}

	static string GetPhotonChatRegion (AppSettings appSettings)
	{
		if (appSettings == null)
			return DefaultPhotonChatRegion;

		string fixedRegion = appSettings.FixedRegion;
		if (string.IsNullOrEmpty (fixedRegion))
			return DefaultPhotonChatRegion;

		fixedRegion = fixedRegion.Trim ().ToLowerInvariant ();
		return fixedRegion == "in" ? DefaultPhotonChatRegion : fixedRegion;
	}

	static ChannelCreationOptions GetChannelCreationOptions (string channel)
	{
		return new ChannelCreationOptions
		{
			PublishSubscribers = channel == GlobalChannel || channel == MarketplaceChannel,
			MaxSubscribers = channel == GlobalChannel || channel == MarketplaceChannel ? ChatClient.DefaultMaxSubscribers : 0
		};
	}

	void EmitJoinedMessage (string channel, string userIdOrName)
	{
		if (string.IsNullOrEmpty (channel) || string.IsNullOrEmpty (userIdOrName))
			return;

		string displayName = ToDisplaySender (userIdOrName);
		string roomName = GetDisplayRoomNameForMessage (channel);
		string joinText = string.IsNullOrEmpty (roomName)
			? displayName + " joined"
			: displayName + " joined room \"" + roomName + "\"";

		var chatMessage = new DriveZoneChatMessage (
			channel,
			SystemSender,
			joinText,
			DateTime.Now);

		if (channel != selectedChannel)
		{
			SetUnread (channel, GetUnreadCount (channel) + 1);
		}

		MessageReceived?.Invoke (chatMessage);
	}

	void EmitLeftMessage (string channel, string userIdOrName)
	{
		if (string.IsNullOrEmpty (channel) || string.IsNullOrEmpty (userIdOrName))
			return;

		string displayName = ToDisplaySender (userIdOrName);
		string roomName = GetDisplayRoomNameForMessage (channel);
		string leftText = string.IsNullOrEmpty (roomName)
			? displayName + " left"
			: displayName + " left room \"" + roomName + "\"";

		var chatMessage = new DriveZoneChatMessage (channel, SystemSender, leftText, DateTime.Now);

		if (channel != selectedChannel)
		{
			SetUnread (channel, GetUnreadCount (channel) + 1);
		}

		MessageReceived?.Invoke (chatMessage);
	}

	void SetUnread (string channel, int value)
	{
		unreadByChannel[channel] = value;
		ChannelUnreadChanged?.Invoke (channel, value);
	}

	void SetStatus (string status)
	{
		ConnectionStatusChanged?.Invoke (status);
	}

	public void DebugReturn (DebugLevel level, string message)
	{
		Debug.LogFormat ("[DriveZoneChat] {0}: {1}", level, message);
		if (level == DebugLevel.ERROR && !string.IsNullOrEmpty (message) && message.Contains ("make sure it's for a Chat application"))
		{
			chatAppInvalid = true;
			usePunRoomFallback = true;
			SetStatus ("Global needs Chat App ID");
			if (chatClient != null)
			{
				chatClient.Disconnect ();
				chatClient = null;
			}
		}
	}

	public void OnConnected ()
	{
		SetStatus ("Connected");
		OnNewSession?.Invoke ();
		SubscribeBaseChannels ();
	}

	public void OnDisconnected ()
	{
		subscribedChannels.Clear ();
		SetStatus ("Disconnected");

		if (!intentionalDisconnect && !usePunRoomFallback && !chatAppInvalid)
		{
			reconnectCoroutine = StartCoroutine (ReconnectAfterDelay ());
		}
	}

	System.Collections.IEnumerator ReconnectAfterDelay ()
	{
		SetStatus ("Reconnecting...");
		yield return new WaitForSecondsRealtime (ReconnectDelay);
		reconnectCoroutine = null;
		Connect ();
	}

	public void OnChatStateChange (ChatState state)
	{
		SetStatus (state.ToString ());
	}

	public void OnGetMessages (string channelName, string[] senders, object[] messages)
	{
		for (int i = 0; i < messages.Length; i++)
		{
			string sender;
			string text;

			// New format: object[] { displayName, messageText } — name is embedded in payload
			// so it stays correct even after the sender renamed themselves.
			// Old format fallback: plain string message, extract name from legacy userId.
			var payload = messages[i] as object[];
			if (payload != null && payload.Length >= 2)
			{
				sender = payload[0] != null ? payload[0].ToString () : ToDisplaySender (senders[i]);
				text   = payload[1] != null ? payload[1].ToString () : string.Empty;
			}
			else
			{
				sender = ToDisplaySender (senders[i]);
				text   = messages[i] != null ? messages[i].ToString () : string.Empty;
			}

			// Cache the display name so join/leave events can show a real name later.
			if (!string.IsNullOrEmpty (senders[i]) && !string.IsNullOrEmpty (sender))
				knownDisplayNames[senders[i]] = sender;

			if (IsRecentLocalEcho (channelName, sender, text))
				continue;

			var chatMessage = new DriveZoneChatMessage (channelName, sender, text, DateTime.Now);

			if (channelName != selectedChannel)
			{
				SetUnread (channelName, GetUnreadCount (channelName) + 1);
			}

			MessageReceived?.Invoke (chatMessage);
		}
	}

	public void OnPrivateMessage (string sender, object message, string channelName)
	{
		var chatMessage = new DriveZoneChatMessage (
			channelName,
			ToDisplaySender (sender),
			message != null ? message.ToString () : string.Empty,
			DateTime.Now);

		MessageReceived?.Invoke (chatMessage);
	}

	public void OnSubscribed (string[] channels, bool[] results)
	{
		for (int i = 0; i < channels.Length; i++)
		{
			if (results != null && i < results.Length && !results[i])
				continue;

			if (!unreadByChannel.ContainsKey (channels[i]))
			{
				SetUnread (channels[i], 0);
			}

			if (channels[i] == GlobalChannel || channels[i] == MarketplaceChannel)
			{
				EmitJoinedMessage (channels[i], GetLocalDisplayName ());
			}
		}
	}

	public void OnUnsubscribed (string[] channels)
	{
		for (int i = 0; i < channels.Length; i++)
		{
			subscribedChannels.Remove (channels[i]);
		}
	}

	public void OnStatusUpdate (string user, int status, bool gotMessage, object message) { }
	public void OnUserSubscribed (string channel, string user)
	{
		if (user == BuildUserId ())
			return;

		if (channel == GlobalChannel || channel == MarketplaceChannel)
		{
			// Use the cached display name if we've received a message from this user before;
			// otherwise fall back to extracting a name from the userId string.
			string displayName;
			if (!knownDisplayNames.TryGetValue (user, out displayName))
				displayName = ToDisplaySender (user);
			EmitJoinedMessage (channel, displayName);
		}
	}
	public void OnUserUnsubscribed (string channel, string user) { }

	public void OnEvent (EventData photonEvent)
	{
		if (photonEvent.Code != PunRoomChatEvent)
			return;

		RefreshRoomChannel ();
		if (string.IsNullOrEmpty (roomChannel))
			return;

		var data = photonEvent.CustomData as object[];
		if (data == null || data.Length < 2)
			return;

		string sender = data[0] != null ? data[0].ToString () : "Player";
		string text = data[1] != null ? data[1].ToString () : string.Empty;
		Debug.LogFormat ("[DriveZoneChat] Received room message via PUN event in {0} from {1}: {2}", roomChannel, sender, text);
		var chatMessage = new DriveZoneChatMessage (roomChannel, sender, text, DateTime.Now);

		if (selectedChannel == "room_chat")
		{
			SelectChannel (roomChannel);
		}

		if (roomChannel != selectedChannel)
		{
			SetUnread (roomChannel, GetUnreadCount (roomChannel) + 1);
		}

		MessageReceived?.Invoke (chatMessage);
	}

	public void OnPlayerEnteredRoom (Player newPlayer)
	{
		RefreshRoomChannel ();
		if (string.IsNullOrEmpty (roomChannel) || newPlayer == null)
			return;

		EmitJoinedMessage (roomChannel, string.IsNullOrEmpty (newPlayer.NickName) ? newPlayer.UserId : newPlayer.NickName);
	}

	public void OnPlayerLeftRoom (Player otherPlayer)
	{
		RefreshRoomChannel ();
		if (string.IsNullOrEmpty (roomChannel) || otherPlayer == null)
			return;

		EmitLeftMessage (roomChannel, string.IsNullOrEmpty (otherPlayer.NickName) ? otherPlayer.UserId : otherPlayer.NickName);
	}
	public void OnRoomPropertiesUpdate (Hashtable propertiesThatChanged) { }
	public void OnPlayerPropertiesUpdate (Player targetPlayer, Hashtable changedProps) { }
	public void OnMasterClientSwitched (Player newMasterClient) { }
}

public struct DriveZoneChatMessage
{
	public readonly string Channel;
	public readonly string Sender;
	public readonly string Text;
	public readonly DateTime Time;

	public DriveZoneChatMessage (string channel, string sender, string text, DateTime time)
	{
		Channel = channel;
		Sender = sender;
		Text = text;
		Time = time;
	}
}
