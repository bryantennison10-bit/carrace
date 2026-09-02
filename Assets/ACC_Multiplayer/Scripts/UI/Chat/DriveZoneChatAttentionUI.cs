using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class DriveZoneChatAttentionUI : MonoBehaviour
{
	const int MaxMessagesPerChannel = 50;
	const float PanelWidth = 330f;
	const float InputHeight = 56f;
	const float BubbleSlotHeight = 58f;

	DriveZoneChatManager chatManager;
	GameObject overlayRoot;
	GameObject sidePanel;
	GameObject toggleButtonObject;
	Transform messageRoot;
	InputField input;
	Text globalUnreadText;
	Text marketplaceUnreadText;
	Text roomUnreadText;
	Text globalPreviewText;
	Text marketplacePreviewText;
	Text roomPreviewText;
	Text statusText;
	Button sendButton;
	string activeChannel;

	readonly Dictionary<string, List<DriveZoneChatMessage>> messagesByChannel = new Dictionary<string, List<DriveZoneChatMessage>> ();
	readonly List<GameObject> spawnedMessages = new List<GameObject> ();

	void Awake ()
	{
		chatManager = GetComponent<DriveZoneChatManager> ();
		if (chatManager == null)
		{
			chatManager = gameObject.AddComponent<DriveZoneChatManager> ();
		}

		BuildUI ();
	}

	void Start ()
	{
		StartCoroutine (SelectInitialChannel ());
	}

	IEnumerator SelectInitialChannel ()
	{
		yield return null;
		yield return null;

		if (!string.IsNullOrEmpty (chatManager.GetRoomChannelName ()))
		{
			chatManager.SelectRoom ();
		}
		else
		{
			chatManager.SelectGlobal ();
		}
	}

	void OnEnable ()
	{
		if (chatManager == null)
			return;

		chatManager.ChannelSelected += OnChannelSelected;
		chatManager.ChannelUnreadChanged += OnUnreadChanged;
		chatManager.MessageReceived += OnMessageReceived;
		chatManager.ConnectionStatusChanged += OnStatusChanged;
	}

	void OnDisable ()
	{
		if (chatManager == null)
			return;

		chatManager.ChannelSelected -= OnChannelSelected;
		chatManager.ChannelUnreadChanged -= OnUnreadChanged;
		chatManager.MessageReceived -= OnMessageReceived;
		chatManager.ConnectionStatusChanged -= OnStatusChanged;
	}

	void BuildUI ()
	{
		EnsureRectTransform ();
		transform.SetAsLastSibling ();

		overlayRoot = CreatePanel (transform, "ChatOverlay", Vector2.zero, Vector2.zero, new Color (0f, 0f, 0f, 0.58f));
		Stretch (overlayRoot.GetComponent<RectTransform> ());

		sidePanel = CreatePanel (overlayRoot.transform, "SidePanel", Vector2.zero, new Vector2 (PanelWidth, 0f), new Color (0f, 0f, 0f, 0.48f));
		var sideRT = sidePanel.GetComponent<RectTransform> ();
		sideRT.anchorMin = new Vector2 (0f, 0f);
		sideRT.anchorMax = new Vector2 (0f, 1f);
		sideRT.pivot = new Vector2 (0f, 0.5f);
		sideRT.anchoredPosition = Vector2.zero;
		sideRT.sizeDelta = new Vector2 (PanelWidth, 0f);

		CreateText (sidePanel.transform, "Header", "NEW MESSAGES", new Vector2 (22, -12), new Vector2 (180, 34), 18, TextAnchor.MiddleLeft, new Color (0.8f, 0.8f, 0.8f, 1f));
		statusText = CreateText (sidePanel.transform, "Status", "Connecting", new Vector2 (200, -12), new Vector2 (90, 34), 16, TextAnchor.MiddleRight, new Color (0.82f, 0.82f, 0.82f, 1f));
		CreateText (sidePanel.transform, "PlayerId", "ID: " + BuildShortPlayerId (), new Vector2 (22, -48), new Vector2 (240, 28), 15, TextAnchor.MiddleLeft, new Color (0.8f, 0.8f, 0.8f, 1f));

		CreateChannelRow ("GlobalRow", "G", "Global", new Vector2 (0, -88), new Color (0.05f, 0.62f, 0.95f, 1f), () => chatManager.SelectGlobal (), out globalPreviewText, out globalUnreadText);
		CreateChannelRow ("MarketplaceRow", "M", "Marketplace", new Vector2 (0, -176), new Color (0.04f, 0.72f, 0.86f, 1f), () => chatManager.SelectMarketplace (), out marketplacePreviewText, out marketplaceUnreadText);
		CreateChannelRow ("RoomRow", "RC", "Room Chat", new Vector2 (0, -264), new Color (1f, 0.78f, 0.05f, 1f), () => chatManager.SelectRoom (), out roomPreviewText, out roomUnreadText);

		messageRoot = CreatePanel (overlayRoot.transform, "Messages", new Vector2 (PanelWidth + 16f, 96f), new Vector2 (-PanelWidth - 64f, -210f), new Color (0f, 0f, 0f, 0f)).transform;
		var messageRT = messageRoot.GetComponent<RectTransform> ();
		messageRT.anchorMin = new Vector2 (0f, 0f);
		messageRT.anchorMax = new Vector2 (1f, 1f);
		messageRT.pivot = new Vector2 (0f, 0f);
		messageRT.offsetMin = new Vector2 (PanelWidth + 16f, 96f);
		messageRT.offsetMax = new Vector2 (-64f, -160f);

		input = CreateInput (overlayRoot.transform);
		sendButton = CreateButton (overlayRoot.transform, "SendButton", ">", Vector2.zero, new Vector2 (170, InputHeight), Color.white);
		var sendRT = sendButton.GetComponent<RectTransform> ();
		sendRT.anchorMin = new Vector2 (0f, 0f);
		sendRT.anchorMax = new Vector2 (0f, 0f);
		sendRT.pivot = new Vector2 (0f, 0f);
		sendRT.anchoredPosition = new Vector2 (PanelWidth + 410f, 28f);
		sendButton.GetComponentInChildren<Text> ().color = new Color (0.15f, 0.15f, 0.15f, 1f);
		sendButton.onClick.AddListener (Send);
		UpdateSendButtonState ();

		var closeButton = CreateButton (overlayRoot.transform, "CloseButton", "<", Vector2.zero, new Vector2 (56, 120), new Color (1f, 0.82f, 0.02f, 0.95f));
		var closeRT = closeButton.GetComponent<RectTransform> ();
		closeRT.anchorMin = new Vector2 (1f, 0.5f);
		closeRT.anchorMax = new Vector2 (1f, 0.5f);
		closeRT.pivot = new Vector2 (1f, 0.5f);
		closeRT.anchoredPosition = new Vector2 (0f, 0f);
		closeButton.onClick.AddListener (CloseOverlay);

		toggleButtonObject = CreateButton (transform, "ChatToggle", "!", Vector2.zero, new Vector2 (56, 56), new Color (0.9f, 0.02f, 0.18f, 0.96f)).gameObject;
		var toggleRT = toggleButtonObject.GetComponent<RectTransform> ();
		toggleRT.anchorMin = new Vector2 (1f, 1f);
		toggleRT.anchorMax = new Vector2 (1f, 1f);
		toggleRT.pivot = new Vector2 (1f, 1f);
		toggleRT.anchoredPosition = new Vector2 (-18f, -18f);
		toggleButtonObject.GetComponent<Button> ().onClick.AddListener (OpenOverlay);
		toggleButtonObject.SetActive (false);

		OpenOverlay ();
	}

	void CreateChannelRow (string name, string icon, string label, Vector2 pos, Color iconColor, UnityEngine.Events.UnityAction click, out Text previewText, out Text unreadText)
	{
		var row = CreatePanel (sidePanel.transform, name, pos, new Vector2 (PanelWidth, 88), new Color (0f, 0f, 0f, 0f));
		var button = row.AddComponent<Button> ();
		button.onClick.AddListener (click);

		CreatePanel (row.transform, "Icon", new Vector2 (20, -14), new Vector2 (62, 62), iconColor);
		CreateText (row.transform, "IconText", icon, new Vector2 (20, -14), new Vector2 (62, 62), 26, TextAnchor.MiddleCenter, Color.white);
		CreateText (row.transform, "Label", label, new Vector2 (96, -8), new Vector2 (160, 28), 17, TextAnchor.MiddleLeft, Color.white);
		previewText = CreateText (row.transform, "Preview", "", new Vector2 (96, -38), new Vector2 (175, 28), 16, TextAnchor.MiddleLeft, Color.white);
		unreadText = CreateText (row.transform, "Unread", "", new Vector2 (254, -42), new Vector2 (44, 24), 14, TextAnchor.MiddleCenter, Color.white);
		unreadText.transform.parent.gameObject.SetActive (false);
	}

	void Send ()
	{
		if (input == null || chatManager == null)
			return;

		if (string.IsNullOrWhiteSpace (input.text))
		{
			UpdateSendButtonState ();
			return;
		}

		if (chatManager.SendSelectedChannelMessage (input.text))
		{
			input.text = "";
			UpdateSendButtonState ();
		}

		FocusInput ();
	}

	void UpdateSendButtonState ()
	{
		if (sendButton != null)
		{
			sendButton.interactable = input != null && !string.IsNullOrWhiteSpace (input.text);
		}
	}

	void OnChannelSelected (string channel)
	{
		activeChannel = channel;
		RefreshChannelHighlights ();
		RedrawMessages ();
	}

	void OnUnreadChanged (string channel, int count)
	{
		RefreshUnreadLabels ();
	}

	void OnMessageReceived (DriveZoneChatMessage message)
	{
		AddToCache (message);
		RefreshPreview (message);
		RefreshUnreadLabels ();

		if (message.Channel == activeChannel)
		{
			AddBubble (message);
		}
	}

	void OnStatusChanged (string status)
	{
		if (statusText != null)
		{
			statusText.text = status;
		}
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
		while (messages.Count > MaxMessagesPerChannel)
		{
			messages.RemoveAt (0);
		}
	}

	void RedrawMessages ()
	{
		for (int i = 0; i < spawnedMessages.Count; i++)
		{
			if (spawnedMessages[i] != null)
			{
				Destroy (spawnedMessages[i]);
			}
		}
		spawnedMessages.Clear ();

		List<DriveZoneChatMessage> messages;
		if (!messagesByChannel.TryGetValue (activeChannel, out messages))
			return;

		for (int i = 0; i < messages.Count; i++)
		{
			AddBubble (messages[i]);
		}
	}

	void AddBubble (DriveZoneChatMessage message)
	{
		bool system = message.Sender == DriveZoneChatManager.SystemSender;
		bool mine = chatManager != null && chatManager.IsLocalSender (message.Sender);
		float width = system ? 420f : 360f;
		float height = system ? 42f : 58f;
		Color color = system ? new Color (0.25f, 0.2f, 0.05f, 0.9f) : mine ? new Color (0.02f, 0.45f, 0.68f, 0.96f) : new Color (0.18f, 0.18f, 0.18f, 0.96f);
		var bubble = CreatePanel (messageRoot, system ? "SystemMessage" : mine ? "MyMessage" : "OtherMessage", Vector2.zero, new Vector2 (width, height), color);
		string textValue = system ? message.Text : string.Format ("{0}\n{1}", mine ? "You" : message.Sender, message.Text);
		TextAnchor anchor = system ? TextAnchor.MiddleCenter : mine ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
		Color textColor = system ? new Color (1f, 0.85f, 0.35f, 1f) : Color.white;
		CreateText (bubble.transform, "Text", textValue, new Vector2 (10, -6), new Vector2 (width - 20f, height - 12f), 16, anchor, textColor);
		spawnedMessages.Add (bubble);
		RelayoutBubbles ();
	}

	void RelayoutBubbles ()
	{
		for (int i = 0; i < spawnedMessages.Count; i++)
		{
			GameObject bubble = spawnedMessages[i];
			if (bubble == null)
				continue;

			var rt = bubble.GetComponent<RectTransform> ();
			bool system = bubble.name.StartsWith ("SystemMessage");
			bool mine = bubble.name.StartsWith ("MyMessage");
			rt.anchorMin = new Vector2 (system ? 0.5f : mine ? 1f : 0f, 0f);
			rt.anchorMax = new Vector2 (system ? 0.5f : mine ? 1f : 0f, 0f);
			rt.pivot = new Vector2 (system ? 0.5f : mine ? 1f : 0f, 0f);
			rt.anchoredPosition = new Vector2 (system ? 0f : mine ? -24f : 24f, 12f + i * BubbleSlotHeight);
		}
	}

	void RefreshPreview (DriveZoneChatMessage message)
	{
		Text preview = GetPreviewText (message.Channel);
		if (preview != null)
		{
			preview.text = message.Text;
		}
	}

	void RefreshUnreadLabels ()
	{
		SetUnread (globalUnreadText, chatManager.GetUnreadCount (DriveZoneChatManager.GlobalChannel));
		SetUnread (marketplaceUnreadText, chatManager.GetUnreadCount (DriveZoneChatManager.MarketplaceChannel));
		string room = chatManager.GetRoomChannelName ();
		SetUnread (roomUnreadText, string.IsNullOrEmpty (room) ? 0 : chatManager.GetUnreadCount (room));
	}

	void RefreshChannelHighlights ()
	{
		SetRowColor ("GlobalRow", activeChannel == DriveZoneChatManager.GlobalChannel);
		SetRowColor ("MarketplaceRow", activeChannel == DriveZoneChatManager.MarketplaceChannel);
		string room = chatManager.GetRoomChannelName ();
		SetRowColor ("RoomRow", activeChannel == room || activeChannel == "room_chat");
	}

	void SetRowColor (string rowName, bool selected)
	{
		Transform row = sidePanel.transform.Find (rowName);
		if (row == null)
			return;

		var image = row.GetComponent<Image> ();
		if (image != null)
		{
			image.color = selected ? new Color (0.55f, 0.55f, 0.55f, 0.72f) : new Color (0f, 0f, 0f, 0f);
		}
	}

	Text GetPreviewText (string channel)
	{
		if (channel == DriveZoneChatManager.GlobalChannel) return globalPreviewText;
		if (channel == DriveZoneChatManager.MarketplaceChannel) return marketplacePreviewText;
		if (chatManager != null && channel == chatManager.GetRoomChannelName ()) return roomPreviewText;
		return null;
	}

	void SetUnread (Text text, int count)
	{
		if (text == null)
			return;

		text.gameObject.SetActive (count > 0);
		text.text = count > 99 ? "99+" : count.ToString ();
	}

	void OpenOverlay ()
	{
		if (DriveZoneChatBootstrap.IsInteractionSuspended)
			return;

		overlayRoot.SetActive (true);
		toggleButtonObject.SetActive (false);
		transform.SetAsLastSibling ();
		FocusInput ();
	}

	void CloseOverlay ()
	{
		overlayRoot.SetActive (false);
		toggleButtonObject.SetActive (true);
	}

	void FocusInput ()
	{
		if (input == null)
			return;

		StartCoroutine (FocusInputNextFrame ());
	}

	IEnumerator FocusInputNextFrame ()
	{
		yield return null;
		yield return null;

		if (DriveZoneChatBootstrap.IsInteractionSuspended)
			yield break;

		if (input == null || !input.gameObject.activeInHierarchy)
			yield break;

		input.Select ();
		input.ActivateInputField ();
		if (EventSystem.current != null)
		{
			EventSystem.current.SetSelectedGameObject (input.gameObject);
		}
#if UNITY_ANDROID || UNITY_IOS
		if (TouchScreenKeyboard.isSupported)
		{
			input.keyboardType = TouchScreenKeyboardType.Default;
			TouchScreenKeyboard.Open (input.text, TouchScreenKeyboardType.Default);
		}
#endif
	}

	InputField CreateInput (Transform parent)
	{
		var go = CreatePanel (parent, "MessageInput", Vector2.zero, new Vector2 (360, InputHeight), new Color (0.18f, 0.18f, 0.18f, 0.95f));
		var rt = go.GetComponent<RectTransform> ();
		rt.anchorMin = new Vector2 (0f, 0f);
		rt.anchorMax = new Vector2 (0f, 0f);
		rt.pivot = new Vector2 (0f, 0f);
		rt.anchoredPosition = new Vector2 (PanelWidth + 24f, 28f);

		var field = go.AddComponent<InputField> ();
		var text = CreateText (go.transform, "Text", "", new Vector2 (14, -6), new Vector2 (332, InputHeight - 12f), 18, TextAnchor.MiddleLeft, Color.white);
		var placeholder = CreateText (go.transform, "Placeholder", "Enter a message...", new Vector2 (14, -6), new Vector2 (332, InputHeight - 12f), 18, TextAnchor.MiddleLeft, new Color (0.7f, 0.7f, 0.7f, 1f));
		field.textComponent = text;
		field.placeholder = placeholder;
		field.onEndEdit.AddListener (value =>
		{
			if (Input.GetKeyDown (KeyCode.Return) || Input.GetKeyDown (KeyCode.KeypadEnter))
			{
				Send ();
			}
		});
		field.onValueChanged.AddListener (_ => UpdateSendButtonState ());
		return field;
	}

	static GameObject CreatePanel (Transform parent, string name, Vector2 pos, Vector2 size, Color color)
	{
		var go = new GameObject (name);
		go.transform.SetParent (parent, false);
		var rt = go.AddComponent<RectTransform> ();
		rt.anchorMin = new Vector2 (0f, 1f);
		rt.anchorMax = new Vector2 (0f, 1f);
		rt.pivot = new Vector2 (0f, 1f);
		rt.anchoredPosition = pos;
		rt.sizeDelta = size;
		var image = go.AddComponent<Image> ();
		image.color = color;
		return go;
	}

	static Button CreateButton (Transform parent, string name, string label, Vector2 pos, Vector2 size, Color color)
	{
		var go = CreatePanel (parent, name, pos, size, color);
		var button = go.AddComponent<Button> ();
		CreateText (go.transform, "Text", label, Vector2.zero, size, 28, TextAnchor.MiddleCenter, Color.white);
		return button;
	}

	static Text CreateText (Transform parent, string name, string value, Vector2 pos, Vector2 size, int fontSize, TextAnchor anchor, Color color)
	{
		var go = new GameObject (name);
		go.transform.SetParent (parent, false);
		var rt = go.AddComponent<RectTransform> ();
		rt.anchorMin = new Vector2 (0f, 1f);
		rt.anchorMax = new Vector2 (0f, 1f);
		rt.pivot = new Vector2 (0f, 1f);
		rt.anchoredPosition = pos;
		rt.sizeDelta = size;
		var text = go.AddComponent<Text> ();
		text.font = Resources.GetBuiltinResource<Font> ("LegacyRuntime.ttf");
		if (text.font == null) text.font = Resources.GetBuiltinResource<Font> ("Arial.ttf");
		text.text = value;
		text.fontSize = fontSize;
		text.alignment = anchor;
		text.color = color;
		text.horizontalOverflow = HorizontalWrapMode.Wrap;
		text.verticalOverflow = VerticalWrapMode.Overflow;
		return text;
	}

	static void Stretch (RectTransform rt)
	{
		rt.anchorMin = Vector2.zero;
		rt.anchorMax = Vector2.one;
		rt.pivot = new Vector2 (0.5f, 0.5f);
		rt.offsetMin = Vector2.zero;
		rt.offsetMax = Vector2.zero;
	}

	void EnsureRectTransform ()
	{
		var rt = GetComponent<RectTransform> ();
		if (rt == null)
		{
			rt = gameObject.AddComponent<RectTransform> ();
		}
		Stretch (rt);
	}

	static string BuildShortPlayerId ()
	{
		string id = SystemInfo.deviceUniqueIdentifier;
		if (string.IsNullOrEmpty (id))
			id = "PLAYER";
		id = id.Replace ("-", "").ToUpperInvariant ();
		return id.Length > 8 ? id.Substring (0, 8) : id;
	}
}
