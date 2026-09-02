using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Photon.Pun;

public class DriveZoneVoiceChatRuntimeUI : MonoBehaviour
{
	const float LobbyBottomOffset = 184f;
	const float LobbyRightOffset = 96f;
	const float TrackBottomOffset = 10f;
	const float TrackRightOffset = 34f;
	const string MainMenuSceneFallbackName = "MainMenuScene 1";
	const int OpenWorldFooterTabIndex = 0;
	const int MultiplayerFooterTabIndex = 3;

	DriveZoneVoiceChatManager voiceManager;
	FooterTabManager footerTabs;
	GameObject rootObject;
	RectTransform rootRect;
	Button micButton;
	Button speakerButton;
	Image micIcon;
	Image speakerIcon;
	Text statusText;
	VoicePlacement currentPlacement = VoicePlacement.Hidden;
	static Sprite micSprite;
	static Sprite speakerSprite;

	enum VoicePlacement
	{
		Hidden,
		Lobby,
		Track
	}

	void Awake ()
	{
		voiceManager = DriveZoneChatBootstrap.VoiceManager;
		if (voiceManager == null)
		{
			voiceManager = FindObjectOfType<DriveZoneVoiceChatManager> ();
		}

		BuildUI ();
	}

	void OnEnable ()
	{
		if (voiceManager != null)
		{
			voiceManager.StateChanged += Refresh;
		}
		Refresh ();
	}

	void OnDisable ()
	{
		if (voiceManager != null)
		{
			voiceManager.StateChanged -= Refresh;
		}
	}

	void Update ()
	{
		ApplyPlacement ();
		Refresh ();
	}

	void BuildUI ()
	{
		Transform parent = transform.parent != null ? transform.parent : transform;

		// If VoiceChatControls already exists, UI was loaded from prefab — just wire up references
		var existing = parent.Find ("VoiceChatControls");
		if (existing != null)
		{
			WireFromHierarchy (existing);
			return;
		}

		var root = CreatePanel (parent, "VoiceChatControls", Vector2.zero, new Vector2 (292, 58), new Color (0f, 0f, 0f, 0f));
		rootObject = root;
		rootRect = root.GetComponent<RectTransform> ();
		ApplyPlacement (true);

		micButton = CreateIconButton (root.transform, "MicButton", CreateMicSprite (), new Vector2 (0, 0), new Vector2 (78, 48), new Color (0.02f, 0.72f, 0.92f, 0.88f), out micIcon);
		micButton.onClick.AddListener (() =>
		{
			if (voiceManager != null)
			{
				voiceManager.ToggleMic ();
				Refresh ();
			}
		});

		speakerButton = CreateIconButton (root.transform, "SpeakerButton", CreateSpeakerSprite (), new Vector2 (88, 0), new Vector2 (78, 48), new Color (0.02f, 0.72f, 0.92f, 0.88f), out speakerIcon);
		speakerButton.onClick.AddListener (() =>
		{
			if (voiceManager != null)
			{
				voiceManager.ToggleSpeaker ();
				Refresh ();
			}
		});

		statusText = CreateText (root.transform, "Status", "", new Vector2 (176, 0), new Vector2 (116, 48), 15, TextAnchor.MiddleCenter, new Color (0.85f, 0.95f, 1f, 1f));
	}

	// Called when UI was pre-built from prefab; finds named children and wires listeners + sprites
	void WireFromHierarchy (Transform root)
	{
		rootObject = root.gameObject;
		rootRect = root.GetComponent<RectTransform> ();

		var micTr = root.Find ("MicButton");
		if (micTr != null)
		{
			micButton = micTr.GetComponent<Button> ();
			micIcon = micTr.Find ("Icon")?.GetComponent<Image> ();
			if (micButton != null)
				micButton.onClick.AddListener (() =>
				{
					if (voiceManager != null)
					{
						voiceManager.ToggleMic ();
						Refresh ();
					}
				});
			if (micIcon != null) micIcon.sprite = CreateMicSprite ();
		}

		var spkTr = root.Find ("SpeakerButton");
		if (spkTr != null)
		{
			speakerButton = spkTr.GetComponent<Button> ();
			speakerIcon = spkTr.Find ("Icon")?.GetComponent<Image> ();
			if (speakerButton != null)
				speakerButton.onClick.AddListener (() =>
				{
					if (voiceManager != null)
					{
						voiceManager.ToggleSpeaker ();
						Refresh ();
					}
				});
			if (speakerIcon != null) speakerIcon.sprite = CreateSpeakerSprite ();
		}

		statusText = root.Find ("Status")?.GetComponent<Text> ();
		if (rootRect != null)
		{
			rootRect.sizeDelta = new Vector2 (292f, 58f);
		}
		if (statusText != null)
		{
			var statusRect = statusText.GetComponent<RectTransform> ();
			if (statusRect != null)
			{
				statusRect.sizeDelta = new Vector2 (116f, 48f);
			}
		}
		ApplyPlacement (true);
	}

	void ApplyPlacement (bool force = false)
	{
		if (rootObject == null || rootRect == null)
			return;

		VoicePlacement placement = GetPlacement ();
		if (!force && placement == currentPlacement)
			return;

		currentPlacement = placement;
		rootObject.SetActive (placement != VoicePlacement.Hidden);
		if (placement == VoicePlacement.Hidden)
			return;

		if (placement == VoicePlacement.Track)
		{
			rootRect.anchorMin = new Vector2 (1f, 0f);
			rootRect.anchorMax = new Vector2 (1f, 0f);
			rootRect.pivot = new Vector2 (1f, 0f);
			rootRect.anchoredPosition = new Vector2 (-TrackRightOffset, TrackBottomOffset);
		}
		else
		{
			rootRect.anchorMin = new Vector2 (1f, 0f);
			rootRect.anchorMax = new Vector2 (1f, 0f);
			rootRect.pivot = new Vector2 (1f, 0f);
			rootRect.anchoredPosition = new Vector2 (-LobbyRightOffset, LobbyBottomOffset);
		}
	}

	VoicePlacement GetPlacement ()
	{
		if (GameController.InGameScene)
		{
			return PhotonNetwork.InRoom && (WorldLoading.IsMultiplayer || WorldLoading.IsOpenWorldSession)
				? VoicePlacement.Track
				: VoicePlacement.Hidden;
		}

		Scene scene = SceneManager.GetActiveScene ();
		if (scene.IsValid () &&
		    (scene.name == B.GameSettings.MainMenuSceneName || scene.name == MainMenuSceneFallbackName))
		{
			return IsVoiceLobbyTabSelected () ? VoicePlacement.Lobby : VoicePlacement.Hidden;
		}

		return VoicePlacement.Hidden;
	}

	bool IsVoiceLobbyTabSelected ()
	{
		if (footerTabs == null)
		{
			footerTabs = FindObjectOfType<FooterTabManager> ();
		}

		if (footerTabs == null)
			return true;

		int currentTab = footerTabs.GetCurrentTabIndex ();
		if (currentTab == MultiplayerFooterTabIndex)
			return true;

		return false;
	}

	void Refresh ()
	{
		if (voiceManager == null || micButton == null || speakerButton == null)
			return;

		bool canVoice = voiceManager.CanVoice;
		SetButton (micButton, micIcon, canVoice && voiceManager.HasMicrophone, voiceManager.MicEnabled);
		SetButton (speakerButton, speakerIcon, canVoice, voiceManager.SpeakerEnabled);
		if (statusText != null)
		{
			if (!canVoice) statusText.text = "NO ROOM";
			else if (!voiceManager.HasMicrophone) statusText.text = "NO MIC";
			else statusText.text = voiceManager.RoomLabel;
		}
	}

	static void SetButton (Button button, Image icon, bool interactable, bool active)
	{
		button.interactable = interactable;
		if (icon != null)
		{
			if (!interactable) icon.color = new Color (0.55f, 0.55f, 0.55f, 1f);
			else icon.color = active ? Color.white : new Color (0.58f, 0.68f, 0.72f, 1f);
		}

		var image = button.GetComponent<Image> ();
		if (image != null)
		{
			if (!interactable) image.color = new Color (0.08f, 0.08f, 0.08f, 0.55f);
			else image.color = active ? new Color (0.02f, 0.72f, 0.92f, 0.92f) : new Color (0.02f, 0.04f, 0.05f, 0.88f);
		}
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

	static Button CreateIconButton (Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size, Color color, out Image icon)
	{
		var go = CreatePanel (parent, name, pos, size, color);
		var button = go.AddComponent<Button> ();
		var iconObject = new GameObject ("Icon");
		iconObject.transform.SetParent (go.transform, false);
		var rt = iconObject.AddComponent<RectTransform> ();
		rt.anchorMin = new Vector2 (0.5f, 0.5f);
		rt.anchorMax = new Vector2 (0.5f, 0.5f);
		rt.pivot = new Vector2 (0.5f, 0.5f);
		rt.anchoredPosition = Vector2.zero;
		rt.sizeDelta = new Vector2 (34f, 34f);
		icon = iconObject.AddComponent<Image> ();
		icon.sprite = sprite;
		icon.preserveAspect = true;
		icon.raycastTarget = false;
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
		text.verticalOverflow = VerticalWrapMode.Truncate;
		return text;
	}

	static Sprite CreateMicSprite ()
	{
		if (micSprite != null)
			return micSprite;

		Texture2D texture = CreateIconTexture ();
		Color color = Color.white;
		DrawRoundedRectOutline (texture, 23, 25, 40, 56, 8, color);
		DrawLine (texture, 18, 25, 18, 19, color, 3);
		DrawLine (texture, 45, 25, 45, 19, color, 3);
		DrawLine (texture, 18, 19, 25, 12, color, 3);
		DrawLine (texture, 45, 19, 38, 12, color, 3);
		DrawLine (texture, 32, 12, 32, 5, color, 4);
		DrawLine (texture, 22, 4, 42, 4, color, 4);
		texture.Apply ();
		micSprite = Sprite.Create (texture, new Rect (0f, 0f, texture.width, texture.height), new Vector2 (0.5f, 0.5f), 100f);
		return micSprite;
	}

	static Sprite CreateSpeakerSprite ()
	{
		if (speakerSprite != null)
			return speakerSprite;

		Texture2D texture = CreateIconTexture ();
		Color color = Color.white;
		DrawRectOutline (texture, 8, 26, 20, 38, color, 4);
		DrawLine (texture, 20, 26, 35, 14, color, 4);
		DrawLine (texture, 20, 38, 35, 50, color, 4);
		DrawLine (texture, 35, 14, 35, 50, color, 4);
		DrawArc (texture, 40, 32, 9, -48f, 48f, color, 3);
		DrawArc (texture, 43, 32, 16, -48f, 48f, color, 3);
		texture.Apply ();
		speakerSprite = Sprite.Create (texture, new Rect (0f, 0f, texture.width, texture.height), new Vector2 (0.5f, 0.5f), 100f);
		return speakerSprite;
	}

	static Texture2D CreateIconTexture ()
	{
		var texture = new Texture2D (64, 64, TextureFormat.RGBA32, false);
		texture.filterMode = FilterMode.Bilinear;
		Color clear = new Color (0f, 0f, 0f, 0f);
		for (int y = 0; y < texture.height; y++)
		{
			for (int x = 0; x < texture.width; x++)
			{
				texture.SetPixel (x, y, clear);
			}
		}
		return texture;
	}

	static void DrawRectOutline (Texture2D texture, int xMin, int yMin, int xMax, int yMax, Color color, int thickness)
	{
		DrawLine (texture, xMin, yMin, xMax, yMin, color, thickness);
		DrawLine (texture, xMax, yMin, xMax, yMax, color, thickness);
		DrawLine (texture, xMax, yMax, xMin, yMax, color, thickness);
		DrawLine (texture, xMin, yMax, xMin, yMin, color, thickness);
	}

	static void DrawRoundedRectOutline (Texture2D texture, int xMin, int yMin, int xMax, int yMax, int radius, Color color)
	{
		DrawLine (texture, xMin + radius, yMin, xMax - radius, yMin, color, 4);
		DrawLine (texture, xMin + radius, yMax, xMax - radius, yMax, color, 4);
		DrawLine (texture, xMin, yMin + radius, xMin, yMax - radius, color, 4);
		DrawLine (texture, xMax, yMin + radius, xMax, yMax - radius, color, 4);
		DrawArc (texture, xMin + radius, yMin + radius, radius, 180f, 270f, color, 4);
		DrawArc (texture, xMax - radius, yMin + radius, radius, 270f, 360f, color, 4);
		DrawArc (texture, xMax - radius, yMax - radius, radius, 0f, 90f, color, 4);
		DrawArc (texture, xMin + radius, yMax - radius, radius, 90f, 180f, color, 4);
	}

	static void DrawArc (Texture2D texture, int cx, int cy, int radius, float startDegrees, float endDegrees, Color color, int thickness)
	{
		int steps = Mathf.Max (8, Mathf.RoundToInt ((endDegrees - startDegrees) / 4f));
		Vector2 previous = Vector2.zero;
		for (int i = 0; i <= steps; i++)
		{
			float t = Mathf.Lerp (startDegrees, endDegrees, i / (float)steps) * Mathf.Deg2Rad;
			var current = new Vector2 (cx + Mathf.Cos (t) * radius, cy + Mathf.Sin (t) * radius);
			if (i > 0)
			{
				DrawLine (texture, Mathf.RoundToInt (previous.x), Mathf.RoundToInt (previous.y), Mathf.RoundToInt (current.x), Mathf.RoundToInt (current.y), color, thickness);
			}
			previous = current;
		}
	}

	static void DrawLine (Texture2D texture, int x0, int y0, int x1, int y1, Color color, int thickness)
	{
		int dx = Mathf.Abs (x1 - x0);
		int dy = Mathf.Abs (y1 - y0);
		int sx = x0 < x1 ? 1 : -1;
		int sy = y0 < y1 ? 1 : -1;
		int err = dx - dy;

		while (true)
		{
			DrawPoint (texture, x0, y0, color, thickness);
			if (x0 == x1 && y0 == y1)
				break;

			int e2 = 2 * err;
			if (e2 > -dy)
			{
				err -= dy;
				x0 += sx;
			}
			if (e2 < dx)
			{
				err += dx;
				y0 += sy;
			}
		}
	}

	static void DrawPoint (Texture2D texture, int cx, int cy, Color color, int thickness)
	{
		int radius = Mathf.Max (1, thickness / 2);
		for (int y = cy - radius; y <= cy + radius; y++)
		{
			for (int x = cx - radius; x <= cx + radius; x++)
			{
				if (x < 0 || x >= texture.width || y < 0 || y >= texture.height)
					continue;

				texture.SetPixel (x, y, color);
			}
		}
	}
}
