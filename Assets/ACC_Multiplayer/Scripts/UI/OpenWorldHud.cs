using Photon.Pun;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// In-game overlay for Open World multiplayer sessions.
/// Shows the current Photon room name and live player count in the top-center.
/// All UI is built at runtime — no prefab needed.
/// Spawned by GameController when WorldLoading.IsOpenWorldSession is true.
/// </summary>
public class OpenWorldHud : MonoBehaviour
{
	Text label;

	void Start ()
	{
		BuildUI ();
		Refresh ();
	}

	void Update ()
	{
		// Cheap enough to refresh every frame; could throttle to 1 Hz if needed.
		Refresh ();
	}

	void Refresh ()
	{
		if (label == null) return;

		string roomName = "—";
		int playerCount = 0;

		if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null)
		{
			roomName = GetRoomDisplayName ();
			playerCount = PhotonNetwork.CurrentRoom.PlayerCount;
		}

		label.text = string.Format ("ROOM: {0}   |   PLAYERS: {1}", roomName, playerCount);
	}

	string GetRoomDisplayName ()
	{
		var room = PhotonNetwork.CurrentRoom;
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

	void BuildUI ()
	{
		var canvasGO = new GameObject ("OpenWorldHudCanvas");
		canvasGO.transform.SetParent (transform, false);

		var canvas = canvasGO.AddComponent<Canvas> ();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 90;

		var scaler = canvasGO.AddComponent<CanvasScaler> ();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2 (1920, 1080);
		scaler.matchWidthOrHeight = 0.5f;

		canvasGO.AddComponent<GraphicRaycaster> ();

		var textGO = new GameObject ("RoomLabel");
		textGO.transform.SetParent (canvas.transform, false);

		var rt = textGO.AddComponent<RectTransform> ();
		rt.anchorMin = new Vector2 (0.5f, 1f);
		rt.anchorMax = new Vector2 (0.5f, 1f);
		rt.pivot = new Vector2 (0.5f, 1f);
		rt.anchoredPosition = new Vector2 (0, -30);
		rt.sizeDelta = new Vector2 (700, 60);

		label = textGO.AddComponent<Text> ();
		label.font = Resources.GetBuiltinResource<Font> ("LegacyRuntime.ttf");
		if (label.font == null)
		{
			label.font = Resources.GetBuiltinResource<Font> ("Arial.ttf");
		}
		label.alignment = TextAnchor.MiddleCenter;
		label.fontSize = 32;
		label.fontStyle = FontStyle.Bold;
		label.color = Color.white;

		var outline = textGO.AddComponent<Outline> ();
		outline.effectColor = Color.black;
		outline.effectDistance = new Vector2 (2, -2);
	}
}
