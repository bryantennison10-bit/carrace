using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class DriveZoneChatPanelUI : MonoBehaviour
{
	[SerializeField] DriveZoneChatManager chatManager;
	[SerializeField] GameObject panelRoot;
	[SerializeField] Button openCloseButton;
	[SerializeField] Button globalButton;
	[SerializeField] Button marketplaceButton;
	[SerializeField] Button roomButton;
	[SerializeField] Text globalUnreadText;
	[SerializeField] Text marketplaceUnreadText;
	[SerializeField] Text roomUnreadText;
	[SerializeField] Text currentChannelText;
	[SerializeField] Text statusText;
	[SerializeField] InputField messageInput;
	[SerializeField] Button sendButton;
	[SerializeField] Transform messageContentRoot;
	[SerializeField] DriveZoneChatMessageItem messageItemPrefab;
	[SerializeField] int maxVisibleMessages = 80;

	readonly List<GameObject> spawnedMessages = new List<GameObject>();
	readonly Dictionary<string, List<DriveZoneChatMessage>> messagesByChannel = new Dictionary<string, List<DriveZoneChatMessage>>();
	bool isOpen;

	void Awake ()
	{
		if (chatManager == null)
		{
			chatManager = FindObjectOfType<DriveZoneChatManager> ();
		}

		if (openCloseButton != null) openCloseButton.onClick.AddListener (TogglePanel);
		if (globalButton != null) globalButton.onClick.AddListener (() => chatManager.SelectGlobal ());
		if (marketplaceButton != null) marketplaceButton.onClick.AddListener (() => chatManager.SelectMarketplace ());
		if (roomButton != null) roomButton.onClick.AddListener (() => chatManager.SelectRoom ());
		if (sendButton != null) sendButton.onClick.AddListener (SendCurrentMessage);
		if (messageInput != null)
		{
			messageInput.onEndEdit.AddListener (OnInputEndEdit);
			messageInput.onValueChanged.AddListener (_ => UpdateSendButtonState ());
		}
		UpdateSendButtonState ();
	}

	void OnEnable ()
	{
		if (chatManager == null)
			return;

		chatManager.ChannelSelected += OnChannelSelected;
		chatManager.ChannelUnreadChanged += OnChannelUnreadChanged;
		chatManager.MessageReceived += OnMessageReceived;
		chatManager.ConnectionStatusChanged += OnConnectionStatusChanged;
		chatManager.RoomChannelChanged += OnRoomChannelChanged;
		chatManager.OnNewSession += OnNewSession;
		WindowsController.OnWindowOpened += OnAnyWindowOpened;
		WindowsController.OnWindowClosed += OnAnyWindowOpened;
		FooterTabManager.OnTabSelected += OnFooterTabSelected;

		OnChannelSelected (chatManager.SelectedChannel);
		RefreshUnreadLabels ();
	}

	void OnDisable ()
	{
		if (chatManager == null)
			return;

		chatManager.ChannelSelected -= OnChannelSelected;
		chatManager.ChannelUnreadChanged -= OnChannelUnreadChanged;
		chatManager.MessageReceived -= OnMessageReceived;
		chatManager.ConnectionStatusChanged -= OnConnectionStatusChanged;
		chatManager.RoomChannelChanged -= OnRoomChannelChanged;
		chatManager.OnNewSession -= OnNewSession;
		WindowsController.OnWindowOpened -= OnAnyWindowOpened;
		WindowsController.OnWindowClosed -= OnAnyWindowOpened;
		FooterTabManager.OnTabSelected -= OnFooterTabSelected;
	}

	void Start ()
	{
		SetPanelOpen (false);
	}

	void TogglePanel ()
	{
		SetPanelOpen (!isOpen);
	}

	public void ClosePanel ()
	{
		SetPanelOpen (false);
	}

	void SetPanelOpen (bool open)
	{
		isOpen = open;
		if (panelRoot != null)
		{
			panelRoot.SetActive (isOpen);
		}
	}

	void SendCurrentMessage ()
	{
		if (chatManager == null || messageInput == null)
			return;

		if (string.IsNullOrWhiteSpace (messageInput.text))
		{
			UpdateSendButtonState ();
			return;
		}

		if (chatManager.SendSelectedChannelMessage (messageInput.text))
		{
			messageInput.text = string.Empty;
			UpdateSendButtonState ();
		}
		messageInput.ActivateInputField ();
	}

	void UpdateSendButtonState ()
	{
		if (sendButton != null)
		{
			sendButton.interactable = messageInput != null && !string.IsNullOrWhiteSpace (messageInput.text);
		}
	}

	void OnInputEndEdit (string value)
	{
		if (Input.GetKeyDown (KeyCode.Return) || Input.GetKeyDown (KeyCode.KeypadEnter))
		{
			SendCurrentMessage ();
		}
	}

	void OnChannelSelected (string channel)
	{
		if (currentChannelText != null && chatManager != null)
		{
			currentChannelText.text = chatManager.GetDisplayName (channel);
		}

		RedrawSelectedChannel ();
	}

	void OnChannelUnreadChanged (string channel, int count)
	{
		RefreshUnreadLabels ();
	}

	void RefreshUnreadLabels ()
	{
		if (chatManager == null)
			return;

		SetUnreadText (globalUnreadText, chatManager.GetUnreadCount (DriveZoneChatManager.GlobalChannel));
		SetUnreadText (marketplaceUnreadText, chatManager.GetUnreadCount (DriveZoneChatManager.MarketplaceChannel));

		string roomChannel = chatManager.GetRoomChannelName ();
		SetUnreadText (roomUnreadText, string.IsNullOrEmpty (roomChannel) ? 0 : chatManager.GetUnreadCount (roomChannel));
	}

	static void SetUnreadText (Text target, int count)
	{
		if (target == null)
			return;

		target.gameObject.SetActive (count > 0);
		target.text = count > 99 ? "99+" : count.ToString ();
	}

	void OnMessageReceived (DriveZoneChatMessage message)
	{
		AddToCache (message);

		if (chatManager != null && message.Channel != chatManager.SelectedChannel)
			return;

		AddMessage (message);
	}

	void AddToCache (DriveZoneChatMessage message)
	{
		List<DriveZoneChatMessage> messages;
		if (!messagesByChannel.TryGetValue (message.Channel, out messages))
		{
			messages = new List<DriveZoneChatMessage> ();
			messagesByChannel.Add (message.Channel, messages);
		}

		messages.Add (message);
		while (messages.Count > maxVisibleMessages)
		{
			messages.RemoveAt (0);
		}
	}

	void RedrawSelectedChannel ()
	{
		ClearSpawnedMessages ();

		if (chatManager == null)
			return;

		List<DriveZoneChatMessage> messages;
		if (!messagesByChannel.TryGetValue (chatManager.SelectedChannel, out messages))
			return;

		for (int i = 0; i < messages.Count; i++)
		{
			AddMessage (messages[i]);
		}
	}

	void ClearSpawnedMessages ()
	{
		for (int i = 0; i < spawnedMessages.Count; i++)
		{
			if (spawnedMessages[i] != null)
			{
				Destroy (spawnedMessages[i]);
			}
		}
		spawnedMessages.Clear ();
	}

	void AddMessage (DriveZoneChatMessage message)
	{
		if (messageContentRoot == null)
			return;

		GameObject itemGO;
		DriveZoneChatMessageItem item;

		if (messageItemPrefab != null)
		{
			item = Instantiate (messageItemPrefab, messageContentRoot);
			itemGO = item.gameObject;
		}
		else
		{
			itemGO = CreateFallbackMessageItem ();
			itemGO.transform.SetParent (messageContentRoot, false);
			item = itemGO.GetComponent<DriveZoneChatMessageItem> ();
		}

		item.Set (message);
		spawnedMessages.Add (itemGO);

		while (spawnedMessages.Count > maxVisibleMessages)
		{
			var oldest = spawnedMessages[0];
			spawnedMessages.RemoveAt (0);
			if (oldest != null)
			{
				Destroy (oldest);
			}
		}
	}

	static GameObject CreateFallbackMessageItem ()
	{
		var go = new GameObject ("ChatMessageItem");
		var text = go.AddComponent<Text> ();
		text.font = Resources.GetBuiltinResource<Font> ("LegacyRuntime.ttf");
		if (text.font == null)
		{
			text.font = Resources.GetBuiltinResource<Font> ("Arial.ttf");
		}
		text.fontSize = 24;
		text.color = Color.white;
		text.horizontalOverflow = HorizontalWrapMode.Wrap;
		text.verticalOverflow = VerticalWrapMode.Overflow;
		go.AddComponent<DriveZoneChatMessageItem> ().BindFallbackText (text);
		return go;
	}

	void OnConnectionStatusChanged (string status)
	{
		if (statusText != null)
		{
			statusText.text = status;
		}
	}

	void OnAnyWindowOpened (Window window)
	{
		ClosePanel ();
	}

	void OnFooterTabSelected (int tabIndex)
	{
		ClosePanel ();
	}

	void OnNewSession ()
	{
		messagesByChannel.Clear ();
		ClearSpawnedMessages ();
	}

	void OnRoomChannelChanged (string oldChannel, string newChannel)
	{
		// Remove stale messages for the old room — fresh start for every room
		if (!string.IsNullOrEmpty (oldChannel))
		{
			messagesByChannel.Remove (oldChannel);
		}

		// Switch to new room, or fall back to Global when leaving (works in PUN fallback mode too)
		string switchTo = !string.IsNullOrEmpty (newChannel) ? newChannel : DriveZoneChatManager.GlobalChannel;
		chatManager.SelectChannel (switchTo);

		RefreshUnreadLabels ();
	}
}
