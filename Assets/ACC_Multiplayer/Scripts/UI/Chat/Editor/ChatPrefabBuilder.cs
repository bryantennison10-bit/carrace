#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class ChatPrefabBuilder
{
	const string SavePath = "Assets/Resources/Chat/DriveZoneChatCanvas.prefab";

	[MenuItem ("Tools/DriveZone/Build Chat Prefabs")]
	public static void BuildChatPrefabs ()
	{
		string dir = Path.GetDirectoryName (SavePath);
		if (!Directory.Exists (dir))
			Directory.CreateDirectory (dir);

		var canvasGO = BuildHierarchy ();

		PrefabUtility.SaveAsPrefabAsset (canvasGO, SavePath);
		Object.DestroyImmediate (canvasGO);
		AssetDatabase.Refresh ();

		Debug.Log ("[ChatPrefabBuilder] Prefab saved to: " + SavePath);
	}

	static GameObject BuildHierarchy ()
	{
		// Root canvas
		var canvasGO = new GameObject ("DriveZoneChatCanvas");
		var canvas = canvasGO.AddComponent<Canvas> ();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 80;

		var scaler = canvasGO.AddComponent<CanvasScaler> ();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2 (1920f, 1080f);
		scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
		scaler.matchWidthOrHeight = 0.5f;

		canvasGO.AddComponent<GraphicRaycaster> ();

		// ChatBackdrop — full-screen invisible hit area (sibling of RoomChat, child of canvas)
		var backdrop = CreatePanel (canvasGO.transform, "ChatBackdrop", Vector2.zero, Vector2.zero, new Color (0f, 0f, 0f, 0.01f));
		var brt = backdrop.GetComponent<RectTransform> ();
		brt.anchorMin = Vector2.zero;
		brt.anchorMax = Vector2.one;
		brt.offsetMin = Vector2.zero;
		brt.offsetMax = Vector2.zero;
		backdrop.GetComponent<Image> ().raycastTarget = true;
		var bbtn = backdrop.AddComponent<Button> ();
		bbtn.transition = Selectable.Transition.None;
		backdrop.SetActive (false);

		// ChatLatestPreview (sibling of RoomChat, child of canvas)
		BuildCollapsedPreview (canvasGO.transform);

		// RoomChat — carries all chat components
		var roomChatGO = new GameObject ("RoomChat");
		roomChatGO.transform.SetParent (canvasGO.transform, false);
		var roomRT = roomChatGO.AddComponent<RectTransform> ();
		// Full-screen container taaki child panel/preview screen-relative (left-center) anchor ho sakein
		roomRT.anchorMin = new Vector2 (0f, 0f);
		roomRT.anchorMax = new Vector2 (1f, 1f);
		roomRT.pivot = new Vector2 (0f, 1f);
		roomRT.anchoredPosition = Vector2.zero;
		roomRT.sizeDelta = Vector2.zero;

		roomChatGO.AddComponent<DriveZoneChatManager> ();
		roomChatGO.AddComponent<DriveZoneChatRuntimeUI> ();
		roomChatGO.AddComponent<DriveZoneVoiceChatRuntimeUI> ();

		BuildChatUI (roomChatGO.transform);

		// VoiceChatControls (sibling of RoomChat, child of canvas, matching runtime behaviour)
		BuildVoiceUI (canvasGO.transform);

		return canvasGO;
	}

	static void BuildCollapsedPreview (Transform canvas)
	{
		var go = CreatePanel (canvas, "ChatLatestPreview", Vector2.zero, new Vector2 (520, 66), new Color (0f, 0f, 0f, 0f));
		var rt = go.GetComponent<RectTransform> ();
		// Preview button left-center pe anchor
		rt.anchorMin = new Vector2 (0f, 0.5f);
		rt.anchorMax = new Vector2 (0f, 0.5f);
		rt.pivot = new Vector2 (0f, 0.5f);
		rt.anchoredPosition = new Vector2 (80f, 0f);

		var btn = go.AddComponent<Button> ();
		btn.transition = Selectable.Transition.None;

		var iconBack = CreatePanel (go.transform, "IconBack", new Vector2 (0, -5), new Vector2 (64, 56), new Color (0f, 0f, 0f, 0.28f));
		var icon = CreatePanel (iconBack.transform, "Icon", new Vector2 (8, -6), new Vector2 (48, 44), Color.white);
		icon.GetComponent<Image> ().raycastTarget = false;

		var latestMsg = CreateText (go.transform, "LatestMessage", "", new Vector2 (78, -8), new Vector2 (430, 52), 19, TextAnchor.MiddleLeft, new Color (0.9f, 0.9f, 0.9f, 0.92f));
		latestMsg.horizontalOverflow = HorizontalWrapMode.Wrap;
		latestMsg.verticalOverflow = VerticalWrapMode.Truncate;
	}

	static void BuildChatUI (Transform roomChat)
	{
		const float PanelWidth = 360f;
		const float PanelHeight = 520f;
		const float MessageViewportWidth = 324f;
		const float MessageViewportHeight = 334f;

		// ChatToggle (side handle) — child of RoomChat
		var toggle = CreatePanel (roomChat, "ChatToggle", new Vector2 (-2, -168), new Vector2 (84, 178), new Color (0.02f, 0.04f, 0.05f, 0.88f));
		toggle.AddComponent<Button> ();
		CreatePanel (toggle.transform, "GlowRail", new Vector2 (0, 0), new Vector2 (8, 178), new Color (0f, 0.85f, 1f, 0.95f));
		CreatePanel (toggle.transform, "TopCut", new Vector2 (8, -8), new Vector2 (70, 4), new Color (0f, 0.9f, 1f, 0.95f));
		CreatePanel (toggle.transform, "BottomCut", new Vector2 (8, -166), new Vector2 (70, 4), new Color (0f, 0.9f, 1f, 0.95f));
		CreateText (toggle.transform, "Arrow", ">", new Vector2 (18, -20), new Vector2 (48, 44), 30, TextAnchor.MiddleCenter, new Color (0f, 0.9f, 1f, 1f));
		CreateText (toggle.transform, "Label", "CHAT", new Vector2 (12, -68), new Vector2 (62, 32), 16, TextAnchor.MiddleCenter, Color.white);
		CreateText (toggle.transform, "SubLabel", "GLOBAL", new Vector2 (12, -104), new Vector2 (62, 24), 10, TextAnchor.MiddleCenter, new Color (0.75f, 0.95f, 1f, 1f));
		toggle.SetActive (false);

		// ChatPanel — main panel, child of RoomChat
		var chatPanel = CreatePanel (roomChat, "ChatPanel", new Vector2 (80, 0), new Vector2 (PanelWidth, PanelHeight), new Color (0f, 0f, 0f, 0.62f));
		var panelRT = chatPanel.GetComponent<RectTransform> ();
		panelRT.anchorMin = new Vector2 (0f, 0.5f);
		panelRT.anchorMax = new Vector2 (0f, 0.5f);
		panelRT.pivot = new Vector2 (0f, 0.5f);
		chatPanel.SetActive (false);

		// Close button
		var closeGO = CreatePanel (chatPanel.transform, "CloseButton", new Vector2 (306, -12), new Vector2 (36, 36), new Color (1f, 1f, 1f, 0.16f));
		closeGO.AddComponent<Button> ();
		CreateText (closeGO.transform, "Text", "X", Vector2.zero, new Vector2 (36, 36), 24, TextAnchor.MiddleCenter, new Color (1f, 0f, 0f, 1f));

		// Title + Status
		CreateText (chatPanel.transform, "Title", "Global Chat", new Vector2 (16, -12), new Vector2 (150, 34), 20, TextAnchor.MiddleLeft, Color.white);
		CreateText (chatPanel.transform, "Status", "Connecting", new Vector2 (166, -14), new Vector2 (128, 30), 12, TextAnchor.MiddleRight, new Color (0.75f, 0.9f, 1f, 1f));

		// Channel tabs
		CreateChannelTab (chatPanel.transform, "GlobalTab", "Global", new Vector2 (18, -58));
		CreateChannelTab (chatPanel.transform, "RoomTab", "Multiplayer", new Vector2 (180, -58));

		// Messages viewport
		var viewport = CreatePanel (chatPanel.transform, "Messages", new Vector2 (18, -118), new Vector2 (MessageViewportWidth, MessageViewportHeight), new Color (0f, 0f, 0f, 0.22f));
		viewport.AddComponent<RectMask2D> ();

		// Message input
		var inputGO = CreatePanel (chatPanel.transform, "MessageInput", new Vector2 (18, -464), new Vector2 (236, 44), new Color (0.18f, 0.18f, 0.18f, 0.95f));
		var field = inputGO.AddComponent<InputField> ();
		var inputText = CreateText (inputGO.transform, "Text", "", new Vector2 (12, -6), new Vector2 (212, 32), 16, TextAnchor.MiddleLeft, Color.white);
		var placeholder = CreateText (inputGO.transform, "Placeholder", "Enter a message...", new Vector2 (12, -6), new Vector2 (212, 32), 16, TextAnchor.MiddleLeft, new Color (0.72f, 0.72f, 0.72f, 1f));
		field.textComponent = inputText;
		field.placeholder = placeholder;

		// Send button
		var sendGO = CreatePanel (chatPanel.transform, "SendButton", new Vector2 (266, -464), new Vector2 (76, 44), Color.white);
		sendGO.AddComponent<Button> ();
		CreateText (sendGO.transform, "Text", "SEND", Vector2.zero, new Vector2 (76, 44), 24, TextAnchor.MiddleCenter, Color.black);
	}

	static void CreateChannelTab (Transform parent, string name, string label, Vector2 pos)
	{
		var tab = CreatePanel (parent, name, pos, new Vector2 (158, 46), new Color (1f, 1f, 1f, 0.08f));
		tab.AddComponent<Button> ();
		CreateText (tab.transform, name + "Label", label, Vector2.zero, new Vector2 (158, 46), 17, TextAnchor.MiddleCenter, Color.white);
		var badge = CreatePanel (tab.transform, name + "UnreadBadge", new Vector2 (126, -8), new Vector2 (26, 22), new Color (0.85f, 0.85f, 0.85f, 0.95f));
		CreateText (badge.transform, name + "Unread", "", Vector2.zero, new Vector2 (26, 22), 12, TextAnchor.MiddleCenter, Color.black);
		badge.SetActive (false);
	}

	static void BuildVoiceUI (Transform canvas)
	{
		var root = CreatePanel (canvas, "VoiceChatControls", Vector2.zero, new Vector2 (292, 58), new Color (0f, 0f, 0f, 0f));
		var rt = root.GetComponent<RectTransform> ();
		rt.anchorMin = new Vector2 (1f, 0f);
		rt.anchorMax = new Vector2 (1f, 0f);
		rt.pivot = new Vector2 (1f, 0f);
		rt.anchoredPosition = new Vector2 (-96f, 184f);

		var micBtn = CreatePanel (root.transform, "MicButton", new Vector2 (0, 0), new Vector2 (78, 48), new Color (0.02f, 0.72f, 0.92f, 0.88f));
		micBtn.AddComponent<Button> ();
		var micIcon = CreateIcon (micBtn.transform);
		micIcon.raycastTarget = false;

		var spkBtn = CreatePanel (root.transform, "SpeakerButton", new Vector2 (88, 0), new Vector2 (78, 48), new Color (0.02f, 0.72f, 0.92f, 0.88f));
		spkBtn.AddComponent<Button> ();
		var spkIcon = CreateIcon (spkBtn.transform);
		spkIcon.raycastTarget = false;

		CreateText (root.transform, "Status", "", new Vector2 (176, 0), new Vector2 (116, 48), 15, TextAnchor.MiddleCenter, new Color (0.85f, 0.95f, 1f, 1f));
		root.SetActive (false);
	}

	static Image CreateIcon (Transform parent)
	{
		var go = new GameObject ("Icon");
		go.transform.SetParent (parent, false);
		var rt = go.AddComponent<RectTransform> ();
		rt.anchorMin = new Vector2 (0.5f, 0.5f);
		rt.anchorMax = new Vector2 (0.5f, 0.5f);
		rt.pivot = new Vector2 (0.5f, 0.5f);
		rt.anchoredPosition = Vector2.zero;
		rt.sizeDelta = new Vector2 (34f, 34f);
		return go.AddComponent<Image> ();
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
		var img = go.AddComponent<Image> ();
		img.color = color;
		return go;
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
		text.text = value;
		text.fontSize = fontSize;
		text.alignment = anchor;
		text.color = color;
		text.horizontalOverflow = HorizontalWrapMode.Wrap;
		text.verticalOverflow = VerticalWrapMode.Overflow;
		return text;
	}
}
#endif
