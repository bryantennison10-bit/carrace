using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class DriveZoneChatRuntimeUI : MonoBehaviour
{
	DriveZoneChatManager chatManager;
	GameObject panelRoot;
	Transform messageRoot;
	InputField input;
	Text titleText;
	Text statusText;
	Text globalUnreadText;
	Text roomUnreadText;
	Button chatToggleButton;
	GameObject collapsedPreviewObject;
	Text collapsedPreviewText;
	string collapsedPreviewChannel;
	Coroutine collapsedPreviewHideRoutine;
	GameObject backdropObject;
	readonly List<GameObject> messageBubbles = new List<GameObject> ();
	readonly Dictionary<string, List<DriveZoneChatMessage>> messagesByChannel = new Dictionary<string, List<DriveZoneChatMessage>> ();
	string lastStatus = "Join room first";
	bool suppressPreviewForSelectCar;
	const int MaxVisibleBubbles = 9;
	const int MaxCachedMessagesPerChannel = 50;
	const float PanelWidth = 360f;
	const float PanelHeight = 520f;
	const float MessageViewportWidth = 324f;
	const float MessageViewportHeight = 334f;
	const float CollapsedPreviewSeconds = 12f;
	const float CollapsedPreviewX = 80f;
	const float CollapsedPreviewBottomOffset = -280f;      // above footer tabs (main UI)
	const float CollapsedPreviewMultiplayerOffset = 450f;       // above Change Nickname — Windows/desktop
	const float CollapsedPreviewMultiplayerOffsetMobile = 370f; // same purpose, phone-safe (canvas crops at top)
	const float InGameBottomOffset = -10f;                 // below powerup panels in race scene
	const int OpenWorldFooterTabIndex = 0;
	const int MultiplayerFooterTabIndex = 3;

	void Awake ()
	{
		chatManager = GetComponent<DriveZoneChatManager> ();
		if (chatManager == null)
		{
			chatManager = gameObject.AddComponent<DriveZoneChatManager> ();
		}
		BuildUI ();
		SceneManager.sceneLoaded += OnSceneLoaded;
	}

	void OnDestroy ()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
	}

	void OnSceneLoaded (Scene scene, LoadSceneMode mode)
	{
		suppressPreviewForSelectCar = false;
		float y = GameController.InGameScene ? InGameBottomOffset : CollapsedPreviewBottomOffset;
		SetCollapsedPreviewY (y);
	}

	void OnEnable ()
	{
		if (chatManager == null)
			return;

		chatManager.ChannelSelected += OnChannelSelected;
		chatManager.ChannelUnreadChanged += OnUnreadChanged;
		chatManager.MessageReceived += OnMessageReceived;
		chatManager.ConnectionStatusChanged += OnStatusChanged;
		chatManager.RoomChannelChanged += OnRoomChannelChanged;
		chatManager.OnNewSession += OnNewSession;
		WindowsController.OnWindowOpened += OnWindowOpenedHandler;
		WindowsController.OnWindowClosed += OnWindowClosedHandler;
		FooterTabManager.OnTabSelected += OnFooterTabSelected;
	}

	void OnDisable ()
	{
		if (chatManager == null)
			return;

		chatManager.ChannelSelected -= OnChannelSelected;
		chatManager.ChannelUnreadChanged -= OnUnreadChanged;
		chatManager.MessageReceived -= OnMessageReceived;
		chatManager.ConnectionStatusChanged -= OnStatusChanged;
		chatManager.RoomChannelChanged -= OnRoomChannelChanged;
		chatManager.OnNewSession -= OnNewSession;
		WindowsController.OnWindowOpened -= OnWindowOpenedHandler;
		WindowsController.OnWindowClosed -= OnWindowClosedHandler;
		FooterTabManager.OnTabSelected -= OnFooterTabSelected;
		DriveZoneChatBootstrap.IsChatPanelOpen = false;
		if (backdropObject != null) backdropObject.SetActive (false);
	}

	void BuildUI ()
	{
		// If ChatPanel already exists as a child, UI was loaded from the prefab — just wire up references
		if (transform.Find ("ChatPanel") != null)
		{
			WireFromHierarchy ();
			return;
		}

		EnsureEventSystem ();
		EnsureRectTransform ();

		// Full-screen transparent backdrop — captures touch/click outside the chat panel
		if (transform.parent != null)
		{
			backdropObject = new GameObject ("ChatBackdrop");
			backdropObject.transform.SetParent (transform.parent, false);
			var brt = backdropObject.AddComponent<RectTransform> ();
			brt.anchorMin = Vector2.zero;
			brt.anchorMax = Vector2.one;
			brt.offsetMin = Vector2.zero;
			brt.offsetMax = Vector2.zero;
			var bimg = backdropObject.AddComponent<Image> ();
			bimg.color = new Color (0f, 0f, 0f, 0.01f); // nearly invisible but captures raycasts
			bimg.raycastTarget = true;
			var bbtn = backdropObject.AddComponent<Button> ();
			bbtn.transition = Selectable.Transition.None;
			bbtn.onClick.AddListener (ClosePanel);
			backdropObject.SetActive (false);
		}

		chatToggleButton = CreateSideHandle (transform);
		chatToggleButton.onClick.AddListener (TogglePanel);
		collapsedPreviewObject = CreateCollapsedPreview (transform.parent != null ? transform.parent : transform);

		panelRoot = CreatePanel (transform, "ChatPanel", new Vector2 (80, 0), new Vector2 (PanelWidth, PanelHeight), new Color (0f, 0f, 0f, 0.62f));
		transform.SetAsLastSibling ();
		var panelRT = panelRoot.GetComponent<RectTransform> ();
		panelRT.anchorMin = new Vector2 (0f, 0.5f);
		panelRT.anchorMax = new Vector2 (0f, 0.5f);
		panelRT.pivot = new Vector2 (0f, 0.5f);
		panelRoot.SetActive (false);
		chatToggleButton.gameObject.SetActive (false);
		collapsedPreviewObject.SetActive (true);

		var closeButton = CreateButton (panelRoot.transform, "CloseButton", "X", new Vector2 (306, -12), new Vector2 (36, 36), new Color (1f, 1f, 1f, 0.16f));
		closeButton.GetComponentInChildren<Text> ().color = new Color (1f, 0f, 0f, 1f);
		closeButton.onClick.AddListener (TogglePanel);

		titleText = CreateText (panelRoot.transform, "Title", "Global Chat", new Vector2 (16, -12), new Vector2 (150, 34), 20, TextAnchor.MiddleLeft, Color.white);
		statusText = CreateText (panelRoot.transform, "Status", "Connecting", new Vector2 (166, -14), new Vector2 (128, 30), 12, TextAnchor.MiddleRight, new Color (0.75f, 0.9f, 1f, 1f));

		CreateChannelTab ("GlobalTab", "Global", new Vector2 (18, -58), () => chatManager.SelectGlobal (), out globalUnreadText);
		CreateChannelTab ("RoomTab", "Multiplayer", new Vector2 (180, -58), () => chatManager.SelectRoom (), out roomUnreadText);

		var viewport = CreatePanel (panelRoot.transform, "Messages", new Vector2 (18, -118), new Vector2 (MessageViewportWidth, MessageViewportHeight), new Color (0f, 0f, 0f, 0.22f));
		viewport.AddComponent<RectMask2D> (); // clip messages within viewport — prevents overflow
		messageRoot = viewport.transform;

		input = CreateInput (panelRoot.transform, new Vector2 (18, -464), new Vector2 (236, 44));
		var sendButton = CreateButton (panelRoot.transform, "SendButton", "SEND", new Vector2 (266, -464), new Vector2 (76, 44), Color.white);
		sendButton.GetComponentInChildren<Text> ().color = Color.black;
		sendButton.onClick.AddListener (Send);
	}

	// Called when UI hierarchy was pre-built from prefab; finds named children and wires all listeners
	void WireFromHierarchy ()
	{
		EnsureEventSystem ();

		Transform canvas = transform.parent;

		if (canvas != null)
		{
			var backdropTr = canvas.Find ("ChatBackdrop");
			if (backdropTr != null)
			{
				backdropObject = backdropTr.gameObject;
				var btn = backdropObject.GetComponent<Button> ();
				if (btn != null) btn.onClick.AddListener (ClosePanel);
				backdropObject.SetActive (false);
			}

			var previewTr = canvas.Find ("ChatLatestPreview");
			if (previewTr != null)
			{
				collapsedPreviewObject = previewTr.gameObject;
				collapsedPreviewText = previewTr.Find ("LatestMessage")?.GetComponent<Text> ();
				var btn = collapsedPreviewObject.GetComponent<Button> ();
				if (btn != null) btn.onClick.AddListener (OpenCollapsedPreview);
				collapsedPreviewObject.SetActive (true);
			}
		}

		var toggleTr = transform.Find ("ChatToggle");
		if (toggleTr != null)
		{
			chatToggleButton = toggleTr.GetComponent<Button> ();
			if (chatToggleButton != null) chatToggleButton.onClick.AddListener (TogglePanel);
			chatToggleButton?.gameObject.SetActive (false);
		}

		var panelTr = transform.Find ("ChatPanel");
		if (panelTr != null)
		{
			panelRoot = panelTr.gameObject;
			panelRoot.SetActive (false);

			titleText = panelTr.Find ("Title")?.GetComponent<Text> ();
			statusText = panelTr.Find ("Status")?.GetComponent<Text> ();
			messageRoot = panelTr.Find ("Messages");

			var closeTr = panelTr.Find ("CloseButton");
			if (closeTr != null)
			{
				var btn = closeTr.GetComponent<Button> ();
				if (btn != null) btn.onClick.AddListener (TogglePanel);
			}

			var sendTr = panelTr.Find ("SendButton");
			if (sendTr != null)
			{
				var btn = sendTr.GetComponent<Button> ();
				if (btn != null) btn.onClick.AddListener (Send);
			}

			var inputTr = panelTr.Find ("MessageInput");
			if (inputTr != null)
			{
				input = inputTr.GetComponent<InputField> ();
				if (input != null)
				{
					input.onEndEdit.AddListener (value =>
					{
						if (Input.GetKeyDown (KeyCode.Return) || Input.GetKeyDown (KeyCode.KeypadEnter))
							Send ();
					});
					var trigger = inputTr.GetComponent<EventTrigger> ();
					if (trigger == null) trigger = inputTr.gameObject.AddComponent<EventTrigger> ();
					var clickEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
					clickEntry.callback.AddListener (_ => FocusInput ());
					trigger.triggers.Add (clickEntry);
				}
			}

			var globalTabTr = panelTr.Find ("GlobalTab");
			if (globalTabTr != null)
			{
				var btn = globalTabTr.GetComponent<Button> ();
				if (btn != null) btn.onClick.AddListener (() => chatManager.SelectGlobal ());
				var badgeTr = globalTabTr.Find ("GlobalTabUnreadBadge");
				globalUnreadText = badgeTr?.Find ("GlobalTabUnread")?.GetComponent<Text> ();
			}

			var roomTabTr = panelTr.Find ("RoomTab");
			if (roomTabTr != null)
			{
				var btn = roomTabTr.GetComponent<Button> ();
				if (btn != null) btn.onClick.AddListener (() => chatManager.SelectRoom ());
				var badgeTr = roomTabTr.Find ("RoomTabUnreadBadge");
				roomUnreadText = badgeTr?.Find ("RoomTabUnread")?.GetComponent<Text> ();
			}
		}

		transform.SetAsLastSibling ();
		float initY = GameController.InGameScene ? InGameBottomOffset : CollapsedPreviewBottomOffset;
		SetCollapsedPreviewY (initY);
	}

	void LateUpdate ()
	{
		if (chatToggleButton != null && chatToggleButton.gameObject.activeSelf)
		{
			chatToggleButton.gameObject.SetActive (false);
		}

		if (!suppressPreviewForSelectCar &&
		    panelRoot != null && !panelRoot.activeSelf &&
		    collapsedPreviewObject != null && !collapsedPreviewObject.activeSelf)
		{
			collapsedPreviewObject.SetActive (true);
		}
	}

	void TogglePanel ()
	{
		SetPanelOpen (panelRoot != null && !panelRoot.activeSelf);
	}

	void SetPanelOpen (bool open)
	{
		if (DriveZoneChatBootstrap.IsInteractionSuspended)
			return;

		if (panelRoot == null)
			return;

		panelRoot.SetActive (open);
		DriveZoneChatBootstrap.IsChatPanelOpen = open;
		if (backdropObject != null) backdropObject.SetActive (open);
		if (open)
		{
			// Backdrop behind chat UI, chat UI on top
			if (backdropObject != null) backdropObject.transform.SetSiblingIndex (transform.GetSiblingIndex ());
			transform.SetAsLastSibling ();
			panelRoot.transform.SetAsLastSibling ();
			FocusInput ();
		}

		if (chatToggleButton != null)
		{
			chatToggleButton.gameObject.SetActive (false);
		}

		if (collapsedPreviewObject != null)
		{
			collapsedPreviewObject.SetActive (!open);
		}
	}

	void CreateChannelTab (string name, string label, Vector2 pos, UnityEngine.Events.UnityAction click, out Text unreadText)
	{
		var tab = CreatePanel (panelRoot.transform, name, pos, new Vector2 (158, 46), new Color (1f, 1f, 1f, 0.08f));
		var button = tab.AddComponent<Button> ();
		button.onClick.AddListener (click);
		CreateText (tab.transform, name + "Label", label, new Vector2 (0, 0), new Vector2 (158, 46), 17, TextAnchor.MiddleCenter, Color.white);
		var unreadBadge = CreatePanel (tab.transform, name + "UnreadBadge", new Vector2 (126, -8), new Vector2 (26, 22), new Color (0.85f, 0.85f, 0.85f, 0.95f));
		unreadText = CreateText (unreadBadge.transform, name + "Unread", "", Vector2.zero, new Vector2 (26, 22), 12, TextAnchor.MiddleCenter, Color.black);
		unreadText.color = Color.black;
		unreadBadge.SetActive (false);
	}

	Button CreateSideHandle (Transform parent)
	{
		var go = CreatePanel (parent, "ChatToggle", new Vector2 (-2, -168), new Vector2 (84, 178), new Color (0.02f, 0.04f, 0.05f, 0.88f));
		var button = go.AddComponent<Button> ();

		CreatePanel (go.transform, "GlowRail", new Vector2 (0, 0), new Vector2 (8, 178), new Color (0f, 0.85f, 1f, 0.95f));
		CreatePanel (go.transform, "TopCut", new Vector2 (8, -8), new Vector2 (70, 4), new Color (0f, 0.9f, 1f, 0.95f));
		CreatePanel (go.transform, "BottomCut", new Vector2 (8, -166), new Vector2 (70, 4), new Color (0f, 0.9f, 1f, 0.95f));
		CreateText (go.transform, "Arrow", ">", new Vector2 (18, -20), new Vector2 (48, 44), 30, TextAnchor.MiddleCenter, new Color (0f, 0.9f, 1f, 1f));
		CreateText (go.transform, "Label", "CHAT", new Vector2 (12, -68), new Vector2 (62, 32), 16, TextAnchor.MiddleCenter, Color.white);
		CreateText (go.transform, "SubLabel", "GLOBAL", new Vector2 (12, -104), new Vector2 (62, 24), 10, TextAnchor.MiddleCenter, new Color (0.75f, 0.95f, 1f, 1f));

		return button;
	}

	GameObject CreateCollapsedPreview (Transform parent)
	{
		var go = CreatePanel (parent, "ChatLatestPreview", Vector2.zero, new Vector2 (520, 66), new Color (0f, 0f, 0f, 0f));
		var rt = go.GetComponent<RectTransform> ();
		rt.anchorMin = new Vector2 (0f, 0.5f);
		rt.anchorMax = new Vector2 (0f, 0.5f);
		rt.pivot = new Vector2 (0f, 0.5f);
		rt.anchoredPosition = new Vector2 (CollapsedPreviewX, CollapsedPreviewBottomOffset);

		var button = go.AddComponent<Button> ();
		button.transition = Selectable.Transition.None;
		button.onClick.AddListener (OpenCollapsedPreview);

		var iconBack = CreatePanel (go.transform, "IconBack", new Vector2 (0, -5), new Vector2 (64, 56), new Color (0f, 0f, 0f, 0.28f));
		var icon = CreatePanel (iconBack.transform, "Icon", new Vector2 (8, -6), new Vector2 (48, 44), new Color (1f, 1f, 1f, 1f));
		var iconImage = icon.GetComponent<Image> ();
		iconImage.sprite = LoadDmIconSprite ();
		iconImage.preserveAspect = true;
		iconImage.raycastTarget = false;
		collapsedPreviewText = CreateText (go.transform, "LatestMessage", "", new Vector2 (78, -8), new Vector2 (430, 52), 19, TextAnchor.MiddleLeft, new Color (0.9f, 0.9f, 0.9f, 0.92f));
		collapsedPreviewText.horizontalOverflow = HorizontalWrapMode.Wrap;
		collapsedPreviewText.verticalOverflow = VerticalWrapMode.Truncate;
		return go;
	}

	void OpenCollapsedPreview ()
	{
		if (chatManager != null && !string.IsNullOrEmpty (collapsedPreviewChannel))
		{
			chatManager.SelectChannel (collapsedPreviewChannel);
		}

		SetPanelOpen (true);
	}

	void Send ()
	{
		if (input == null || chatManager == null)
			return;

		if (string.IsNullOrWhiteSpace (input.text))
			return;

		if (chatManager.SendSelectedChannelMessage (input.text))
		{
			input.text = "";
		}
		else
		{
			ShowSystemMessage (string.IsNullOrEmpty (lastStatus) ? "Message not sent" : lastStatus);
		}
#if UNITY_ANDROID || UNITY_IOS
		// Mobile: send ke baad keyboard wapas mat kholo — warna close-then-reopen flicker hota hai.
		// User dobara input pe tap karke agla message type kar sakta hai.
		input.DeactivateInputField ();
		if (EventSystem.current != null)
		{
			EventSystem.current.SetSelectedGameObject (null);
		}
#else
		FocusInput ();
#endif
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

	void OnChannelSelected (string channel)
	{
		if (titleText != null && chatManager != null)
		{
			titleText.text = chatManager.GetDisplayName (channel);
		}

		RefreshChannelHighlights (channel);
		RedrawMessages ();
	}

	void OnUnreadChanged (string channel, int count)
	{
		if (chatManager == null)
			return;

		SetUnread (globalUnreadText, chatManager.GetUnreadCount (DriveZoneChatManager.GlobalChannel));
		string roomChannel = chatManager.GetRoomChannelName ();
		SetUnread (roomUnreadText, string.IsNullOrEmpty (roomChannel) ? 0 : chatManager.GetUnreadCount (roomChannel));
	}

	void OnMessageReceived (DriveZoneChatMessage message)
	{
		AddToCache (message);
		UpdateCollapsedPreview (message);

		if (chatManager == null || message.Channel != chatManager.SelectedChannel || messageRoot == null)
			return;

		AddMessageBubble (message);
	}

	void UpdateCollapsedPreview (DriveZoneChatMessage message)
	{
		if (collapsedPreviewText == null || string.IsNullOrEmpty (message.Text))
			return;

		collapsedPreviewChannel = message.Channel;
		if (message.Sender == DriveZoneChatManager.SystemSender)
		{
			collapsedPreviewText.text = TrimPreview (message.Text, 74);
		}
		else
		{
			string sender = chatManager != null && chatManager.IsLocalSender (message.Sender) ? "You" : message.Sender;
			collapsedPreviewText.text = TrimPreview (string.Format ("{0}  {1}", sender, message.Text), 74);
		}

		if (collapsedPreviewObject != null)
		{
			bool panelOpen = panelRoot != null && panelRoot.activeSelf;
			collapsedPreviewObject.SetActive (!panelOpen && !suppressPreviewForSelectCar);
		}

		if (chatToggleButton != null)
		{
			chatToggleButton.gameObject.SetActive (false);
		}

		if (collapsedPreviewHideRoutine != null)
		{
			StopCoroutine (collapsedPreviewHideRoutine);
		}
		collapsedPreviewHideRoutine = StartCoroutine (HideCollapsedPreviewAfterDelay ());
	}

	static string TrimPreview (string value, int maxLength)
	{
		if (string.IsNullOrEmpty (value) || value.Length <= maxLength)
			return value;

		return value.Substring (0, maxLength - 3) + "...";
	}

	IEnumerator HideCollapsedPreviewAfterDelay ()
	{
		yield return new WaitForSecondsRealtime (CollapsedPreviewSeconds);
		collapsedPreviewHideRoutine = null;
		HideCollapsedPreview ();
	}

	void HideCollapsedPreview ()
	{
		collapsedPreviewChannel = null;
		if (collapsedPreviewText != null)
		{
			collapsedPreviewText.text = "";
		}
		if (collapsedPreviewObject != null)
		{
			collapsedPreviewObject.SetActive (panelRoot == null || !panelRoot.activeSelf);
		}
		if (chatToggleButton != null)
		{
			chatToggleButton.gameObject.SetActive (false);
		}
	}

	void AddMessageBubble (DriveZoneChatMessage message)
	{
		if (message.Sender == DriveZoneChatManager.SystemSender)
		{
			ShowSystemMessage (message.Text);
			return;
		}

		bool mine = chatManager.IsLocalSender (message.Sender);
		string sender = mine ? "You" : message.Sender;
		AddChatBubble (string.Format ("{0}\n{1}", sender, message.Text), mine);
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
		while (messages.Count > MaxCachedMessagesPerChannel)
		{
			messages.RemoveAt (0);
		}
	}

	public void ClosePanel ()
	{
		SetPanelOpen (false);
	}

	void RedrawMessages ()
	{
		for (int i = messageBubbles.Count - 1; i >= 0; i--)
		{
			if (messageBubbles[i] != null)
			{
				Destroy (messageBubbles[i]);
			}
		}
		messageBubbles.Clear ();

		if (chatManager == null)
			return;

		List<DriveZoneChatMessage> messages;
		if (!messagesByChannel.TryGetValue (chatManager.SelectedChannel, out messages))
			return;

		int start = Mathf.Max (0, messages.Count - MaxVisibleBubbles);
		for (int i = start; i < messages.Count; i++)
		{
			AddMessageBubble (messages[i]);
		}
	}

	void RefreshChannelHighlights (string channel)
	{
		SetTabColor ("GlobalTab", channel == DriveZoneChatManager.GlobalChannel);
		string room = chatManager != null ? chatManager.GetRoomChannelName () : null;
		SetTabColor ("RoomTab", channel == room || channel == "room_chat");
	}

	void SetTabColor (string tabName, bool selected)
	{
		Transform tab = panelRoot != null ? panelRoot.transform.Find (tabName) : null;
		if (tab == null)
			return;

		var image = tab.GetComponent<Image> ();
		if (image != null)
		{
			image.color = selected ? new Color (0.03f, 0.65f, 0.88f, 0.82f) : new Color (0.05f, 0.05f, 0.05f, 0.78f);
		}
	}

	void ShowSystemMessage (string message)
	{
		if (messageRoot == null || string.IsNullOrEmpty (message))
			return;

		AddSystemBubble (message);
	}

	void AddChatBubble (string message, bool mine)
	{
		float width = 236f;
		float height = Mathf.Clamp (42f + Mathf.CeilToInt (message.Length / 28f) * 18f, 54f, 118f);
		float x = mine ? MessageViewportWidth - width - 10f : 10f;
		float y = -10f - messageRoot.childCount * (height + 8f);
		Color bubbleColor = mine ? new Color (0.02f, 0.45f, 0.68f, 0.96f) : new Color (0.16f, 0.16f, 0.16f, 0.96f);
		TextAnchor anchor = mine ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;

		var bubble = CreatePanel (messageRoot, mine ? "MyMessage" : "OtherMessage", new Vector2 (x, y), new Vector2 (width, height), bubbleColor);
		CreateText (bubble.transform, "Text", message, new Vector2 (10, -5), new Vector2 (width - 20f, height - 10f), 14, anchor, Color.white);
		RegisterBubble (bubble);
	}

	void AddSystemBubble (string message)
	{
		float width = 260f;
		float height = 30f;
		float x = (MessageViewportWidth - width) * 0.5f;
		float y = -10f - messageRoot.childCount * (height + 8f);
		var bubble = CreatePanel (messageRoot, "SystemMessage", new Vector2 (x, y), new Vector2 (width, height), new Color (0.25f, 0.2f, 0.05f, 0.9f));
		CreateText (bubble.transform, "Text", message, new Vector2 (10, -4), new Vector2 (width - 20f, height - 8f), 13, TextAnchor.MiddleCenter, new Color (1f, 0.85f, 0.35f, 1f));
		RegisterBubble (bubble);
	}

	void RegisterBubble (GameObject bubble)
	{
		messageBubbles.Add (bubble);
		while (messageBubbles.Count > MaxVisibleBubbles)
		{
			GameObject oldest = messageBubbles[0];
			messageBubbles.RemoveAt (0);
			if (oldest != null)
			{
				Destroy (oldest);
			}
		}

		RelayoutBubbles ();
	}

	void RelayoutBubbles ()
	{
		float bottomPadding = 10f;
		for (int i = messageBubbles.Count - 1; i >= 0; i--)
		{
			GameObject bubble = messageBubbles[i];
			if (bubble == null)
				continue;

			var rt = bubble.GetComponent<RectTransform> ();
			if (rt == null)
				continue;

			float bubbleHeight = rt.sizeDelta.y;
			rt.anchoredPosition = new Vector2 (rt.anchoredPosition.x, -MessageViewportHeight + bottomPadding + bubbleHeight);
			bottomPadding += bubbleHeight + 8f;
		}
	}

	void OnStatusChanged (string status)
	{
		lastStatus = status;
		if (statusText != null)
		{
			statusText.text = status;
		}
	}

	void OnWindowOpenedHandler (Window window)
	{
		ClosePanel ();
		if (window is SelectCarMenuUI || window is SelectTrackUI)
		{
			suppressPreviewForSelectCar = true;
			if (collapsedPreviewObject != null)
				collapsedPreviewObject.SetActive (false);
		}
	}

	void OnWindowClosedHandler (Window window)
	{
		ClosePanel ();
		if (window is SelectCarMenuUI || window is SelectTrackUI)
		{
			suppressPreviewForSelectCar = false;
			SetCollapsedPreviewY (CollapsedPreviewBottomOffset);
		}
	}

	void SetCollapsedPreviewY (float y)
	{
		if (collapsedPreviewObject == null) return;
		var rt = collapsedPreviewObject.GetComponent<RectTransform> ();
		if (rt != null)
			rt.anchoredPosition = new Vector2 (CollapsedPreviewX, y);
	}

	void OnFooterTabSelected (int tabIndex)
	{
		ClosePanel ();
		suppressPreviewForSelectCar = false;
		float y;
		if (tabIndex == MultiplayerFooterTabIndex)
		{
#if UNITY_ANDROID || UNITY_IOS
			y = CollapsedPreviewMultiplayerOffsetMobile;
#else
			y = CollapsedPreviewMultiplayerOffset;
#endif
		}
		else
		{
			y = CollapsedPreviewBottomOffset;
		}
		SetCollapsedPreviewY (y);
	}

	void OnNewSession ()
	{
		messagesByChannel.Clear ();
		if (collapsedPreviewHideRoutine != null)
		{
			StopCoroutine (collapsedPreviewHideRoutine);
			collapsedPreviewHideRoutine = null;
		}
		HideCollapsedPreview ();
		RedrawMessages ();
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
	}

	static void SetUnread (Text text, int count)
	{
		if (text == null)
			return;

		text.transform.parent.gameObject.SetActive (count > 0);
		text.text = count > 99 ? "99+" : count.ToString ();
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

	static Sprite LoadDmIconSprite ()
	{
		Texture2D texture = Resources.Load<Texture2D> ("UI/dmicon");
		if (texture == null)
			return null;

		return Sprite.Create (texture, new Rect (0f, 0f, texture.width, texture.height), new Vector2 (0.5f, 0.5f), 100f);
	}

	static Button CreateButton (Transform parent, string name, string label, Vector2 pos, Vector2 size, Color color)
	{
		var go = CreatePanel (parent, name, pos, size, color);
		var button = go.AddComponent<Button> ();
		CreateText (go.transform, "Text", label, Vector2.zero, size, 24, TextAnchor.MiddleCenter, Color.white);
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

	InputField CreateInput (Transform parent, Vector2 pos, Vector2 size)
	{
		var go = CreatePanel (parent, "MessageInput", pos, size, new Color (0.18f, 0.18f, 0.18f, 0.95f));
		var input = go.AddComponent<InputField> ();
		var text = CreateText (go.transform, "Text", "", new Vector2 (12, -6), new Vector2 (size.x - 24, size.y - 12), 16, TextAnchor.MiddleLeft, Color.white);
		var placeholder = CreateText (go.transform, "Placeholder", "Enter a message...", new Vector2 (12, -6), new Vector2 (size.x - 24, size.y - 12), 16, TextAnchor.MiddleLeft, new Color (0.72f, 0.72f, 0.72f, 1f));
		input.textComponent = text;
		input.placeholder = placeholder;
		input.onEndEdit.AddListener (value =>
		{
			if (Input.GetKeyDown (KeyCode.Return) || Input.GetKeyDown (KeyCode.KeypadEnter))
			{
				Send ();
			}
		});

		var trigger = go.AddComponent<EventTrigger> ();
		var clickEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
		clickEntry.callback.AddListener (eventData => FocusInput ());
		trigger.triggers.Add (clickEntry);
		return input;
	}

	void EnsureRectTransform ()
	{
		var rt = GetComponent<RectTransform> ();
		if (rt == null)
		{
			rt = gameObject.AddComponent<RectTransform> ();
		}

		// Full-screen container taaki child panel/preview screen-relative (left-center) anchor ho sakein
		rt.anchorMin = new Vector2 (0f, 0f);
		rt.anchorMax = new Vector2 (1f, 1f);
		rt.pivot = new Vector2 (0f, 1f);
		rt.anchoredPosition = Vector2.zero;
		rt.sizeDelta = Vector2.zero;
	}

	static void EnsureEventSystem ()
	{
		if (FindObjectOfType<EventSystem> () != null)
			return;

		var go = new GameObject ("EventSystem");
		go.AddComponent<EventSystem> ();
		go.AddComponent<StandaloneInputModule> ();
	}
}
