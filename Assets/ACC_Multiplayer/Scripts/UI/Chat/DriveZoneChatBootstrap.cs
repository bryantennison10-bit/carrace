using System.Collections;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class DriveZoneChatBootstrap
{
	const string TargetSceneName = "MainMenuScene 1";
	const string ChatCanvasName = "DriveZoneChatCanvas";
	static bool initialized;
	static DriveZoneChatBootstrapRunner runner;
	static Canvas chatCanvas;
	static DriveZoneVoiceChatManager voiceManager;
	static float nextEnsureTime;
	static float nextVoiceReconnectTime;
	static bool interactionSuspended;
	static int interactionSuspendCount;

	public static bool IsInteractionSuspended
	{
		get { return interactionSuspended; }
	}

	public static DriveZoneVoiceChatManager VoiceManager
	{
		get
		{
			EnsureRunner ();
			return EnsureVoiceManager ();
		}
	}

	// True when the chat panel is fully open (not just the side toggle handle)
	public static bool IsChatPanelOpen { get; internal set; }

	// Returns true when player is actively typing in any chat input field
	public static bool IsTypingInChat
	{
		get
		{
			var es = UnityEngine.EventSystems.EventSystem.current;
			if (es == null) return false;
			var sel = es.currentSelectedGameObject;
			if (sel == null) return false;
			return sel.GetComponent<UnityEngine.UI.InputField> () != null ||
			       sel.GetComponent<TMPro.TMP_InputField> () != null;
		}
	}

	[RuntimeInitializeOnLoadMethod (RuntimeInitializeLoadType.AfterSceneLoad)]
	static void Initialize ()
	{
		if (initialized)
			return;

		initialized = true;
		EnsureRunner ();
		SceneManager.sceneLoaded += OnSceneLoaded;
		QueueCreateChatInScene (SceneManager.GetActiveScene ());
	}

	static void OnSceneLoaded (Scene scene, LoadSceneMode mode)
	{
		QueueCreateChatInScene (scene);
	}

	static void QueueCreateChatInScene (Scene scene)
	{
		EnsureRunner ();
		if (runner != null)
		{
			runner.StartCoroutine (CreateChatWhenReady (scene));
		}
	}

	static IEnumerator CreateChatWhenReady (Scene scene)
	{
		for (int i = 0; i < 120; i++)
		{
			if (CreateChatInScene (scene))
				yield break;

			yield return null;
		}
	}

	static bool CreateChatInScene (Scene scene)
	{
		if (!scene.IsValid ())
			return false;

		if (interactionSuspended)
		{
			SetChatCanvasActive (false);
			return true;
		}

		if (!ShouldShowChat ())
		{
			SetChatCanvasActive (false);
			return true;
		}

		Transform canvas = GetOrCreateChatCanvas ();
		if (canvas == null)
		{
			return false;
		}
		SetChatCanvasActive (true);

		DriveZoneChatRuntimeUI existingRuntimeUI = canvas.GetComponentInChildren<DriveZoneChatRuntimeUI> (true);
		if (existingRuntimeUI != null)
		{
			EnsureVoiceComponents (existingRuntimeUI.gameObject);
			return true;
		}

		var go = new GameObject ("RoomChat");
		go.transform.SetParent (canvas, false);

		var rt = go.AddComponent<RectTransform> ();
		// Full-screen container taaki child panel/preview screen-relative (left-center) anchor ho sakein
		rt.anchorMin = new Vector2 (0f, 0f);
		rt.anchorMax = new Vector2 (1f, 1f);
		rt.pivot = new Vector2 (0f, 1f);
		rt.anchoredPosition = Vector2.zero;
		rt.sizeDelta = Vector2.zero;

		go.AddComponent<DriveZoneChatManager> ();
		go.AddComponent<DriveZoneChatRuntimeUI> ();
		EnsureVoiceComponents (go);
		return true;
	}

	static void EnsureVoiceComponents (GameObject go)
	{
		if (go == null)
			return;

		EnsureVoiceManager ();

		if (go.GetComponent<DriveZoneVoiceChatRuntimeUI> () == null)
		{
			go.AddComponent<DriveZoneVoiceChatRuntimeUI> ();
		}
	}

	static DriveZoneVoiceChatManager EnsureVoiceManager ()
	{
		if (voiceManager != null)
			return voiceManager;

		EnsureRunner ();
		if (runner == null)
			return null;

		// PunVoiceClient must exist before Recorder (it is the VoiceConnection)
		var punVoiceClient = runner.GetComponent<Photon.Voice.PUN.PunVoiceClient> ();
		if (punVoiceClient == null)
		{
			punVoiceClient = runner.gameObject.AddComponent<Photon.Voice.PUN.PunVoiceClient> ();
		}

		// SpeakerPrefab — required to instantiate a playback object for each remote voice.
		// Without this PunVoiceClient logs "SpeakerPrefab is not set" and remote audio is silent.
		if (punVoiceClient.SpeakerPrefab == null)
		{
			var speakerPrefab = Resources.Load<GameObject> ("Speaker");
			if (speakerPrefab != null)
			{
				punVoiceClient.SpeakerPrefab = speakerPrefab;
			}
			else
			{
				Debug.LogError ("[Voice] Speaker prefab not found in Resources. Copy 'Photon/PhotonVoice/Demos/DemoVoicePun/Resources/Speaker.prefab' to any Resources folder in Assets.");
			}
		}

		// Recorder handles mic capture + Opus encoding + VAD
		var rec = runner.GetComponent<Photon.Voice.Unity.Recorder> ();
		if (rec == null)
		{
			rec = runner.gameObject.AddComponent<Photon.Voice.Unity.Recorder> ();
			// WebRtcAudioDsp (below) provides proper WebRTC VAD — disable the Recorder's
			// simple amplitude gate so speech is not double-gated (causes choppy/robotic audio).
			rec.VoiceDetection = false;
			rec.TransmitEnabled = false; // stays off until user presses mic button (or auto in OW)

			// MicType.Unity keeps Android in STREAM_MUSIC mode so phone volume buttons
			// control game audio, not call volume. MicType.Photon sets MODE_IN_COMMUNICATION
			// which hijacks the volume stream — wrong for a game.
			rec.MicrophoneType = Photon.Voice.Unity.Recorder.MicType.Unity;

			// Explicitly link Recorder to PunVoiceClient.
			// Without this call the Recorder stays unregistered and never transmits —
			// PunVoiceClient only auto-registers it if UsePrimaryRecorder is serialized true,
			// but that serialized field cannot be set from code before Start() runs.
			punVoiceClient.PrimaryRecorder = rec;
			punVoiceClient.AddRecorder (rec);
		}

		var dsp = runner.GetComponent<Photon.Voice.Unity.WebRtcAudioDsp> ();
		if (dsp == null)
		{
			dsp = runner.gameObject.AddComponent<Photon.Voice.Unity.WebRtcAudioDsp> ();
		}
		// AEC: cancels game audio (engine, music) that plays through phone speaker and bleeds
		// into mic. On Android, Photon automatically uses AECMobile (hardware-tuned algorithm).
		// AudioOutCapture is added to the AudioListener to feed the reference signal.
		// ReverseStreamDelayMs defaults to 120ms (adequate for phone built-in speaker).
		dsp.AEC = true;
		dsp.AecHighPass = true;       // additional HP on AEC reference path — removes bass rumble
		dsp.NoiseSuppression = true;  // suppress remaining mic background noise
		dsp.AGC = true;               // normalize mic volume — phone mic levels vary by device
		dsp.AgcCompressionGain = 9;   // default gain; 22 over-amplifies noise in gaps
		dsp.AgcTargetLevel = 3;
		dsp.HighPass = true;          // remove low-frequency handling vibration
		dsp.VAD = true;               // gate silence — don't transmit when no speech detected

		voiceManager = runner.GetComponent<DriveZoneVoiceChatManager> ();
		if (voiceManager == null)
		{
			voiceManager = runner.gameObject.AddComponent<DriveZoneVoiceChatManager> ();
		}

		return voiceManager;
	}

	static Transform GetOrCreateChatCanvas ()
	{
		if (chatCanvas != null)
			return chatCanvas.transform;

		var existing = GameObject.Find (ChatCanvasName);
		if (existing != null)
		{
			chatCanvas = existing.GetComponent<Canvas> ();
			if (chatCanvas != null)
				return chatCanvas.transform;
		}

		// Try loading prefab built by Tools > DriveZone > Build Chat Prefabs
		var prefab = Resources.Load<GameObject> ("Chat/DriveZoneChatCanvas");
		if (prefab != null)
		{
			var prefabInstance = Object.Instantiate (prefab);
			prefabInstance.name = ChatCanvasName;
			Object.DontDestroyOnLoad (prefabInstance);
			chatCanvas = prefabInstance.GetComponent<Canvas> ();
			if (chatCanvas != null)
				return chatCanvas.transform;
		}

		// Fallback: build canvas procedurally
		var go = new GameObject (ChatCanvasName);
		Object.DontDestroyOnLoad (go);

		chatCanvas = go.AddComponent<Canvas> ();
		chatCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
		chatCanvas.sortingOrder = 80;

		var scaler = go.AddComponent<CanvasScaler> ();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2 (1920f, 1080f);
		scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
		scaler.matchWidthOrHeight = 0.5f;

		go.AddComponent<GraphicRaycaster> ();
		return go.transform;
	}

	static void SetChatCanvasActive (bool active)
	{
		if (chatCanvas == null)
			return;

		bool wasActive = chatCanvas.gameObject.activeSelf;
		if (wasActive != active)
		{
			chatCanvas.gameObject.SetActive (active);
		}

		if (active && !wasActive)
		{
			DriveZoneChatRuntimeUI ui = chatCanvas.GetComponentInChildren<DriveZoneChatRuntimeUI> (true);
			if (ui != null)
			{
				ui.ClosePanel ();
			}
		}
	}

	public static void SetInteractionSuspended (bool suspended)
	{
		if (suspended)
		{
			interactionSuspendCount++;
		}
		else
		{
			interactionSuspendCount = Mathf.Max (0, interactionSuspendCount - 1);
		}

		bool shouldSuspend = interactionSuspendCount > 0;
		if (interactionSuspended == shouldSuspend)
			return;

		interactionSuspended = shouldSuspend;
		if (interactionSuspended)
		{
			ClearUiFocus ();
			SetChatCanvasActive (false);
			return;
		}

		QueueCreateChatInScene (SceneManager.GetActiveScene ());
	}

	static void ClearUiFocus ()
	{
		if (EventSystem.current != null)
		{
			GameObject selected = EventSystem.current.currentSelectedGameObject;
			if (selected != null)
			{
				InputField input = selected.GetComponent<InputField> ();
				if (input != null)
				{
					input.DeactivateInputField ();
				}

				TMPro.TMP_InputField tmpInput = selected.GetComponent<TMPro.TMP_InputField> ();
				if (tmpInput != null)
				{
					tmpInput.DeactivateInputField ();
				}
			}

			EventSystem.current.SetSelectedGameObject (null);
		}
	}

	static bool ShouldShowChat ()
	{
		Scene activeScene = SceneManager.GetActiveScene ();
		if (activeScene.IsValid () && activeScene.name == TargetSceneName)
			return true;

		return WorldLoading.IsMultiplayer;
	}

	static void EnsureRunner ()
	{
		if (runner != null)
			return;

		var go = new GameObject ("DriveZoneChatBootstrap");
		Object.DontDestroyOnLoad (go);
		runner = go.AddComponent<DriveZoneChatBootstrapRunner> ();
		// Voice manager is deferred — created only when a chat-eligible scene is active,
		// so Photon's Recorder doesn't trigger the Android mic permission dialog at boot.
	}

	// If PUN is in a room but the voice client has fully disconnected, reconnect it.
	// This covers the Open World region-switch case where FollowLeader() may be missed.
	static void EnsureVoiceIsConnected ()
	{
		if (!PhotonNetwork.InRoom || runner == null)
			return;

		if (Time.unscaledTime < nextVoiceReconnectTime)
			return;

		var pvc = runner.GetComponent<Photon.Voice.PUN.PunVoiceClient> ();
		if (pvc == null)
			return;

		var cs = pvc.ClientState;
		if (cs == ClientState.Disconnected || cs == ClientState.PeerCreated)
		{
			nextVoiceReconnectTime = Time.unscaledTime + 5f;
			pvc.ConnectAndJoinRoom ();
		}
	}

	class DriveZoneChatBootstrapRunner : MonoBehaviour
	{
		void Update ()
		{
			if (Time.unscaledTime < nextEnsureTime)
				return;

			nextEnsureTime = Time.unscaledTime + 0.5f;
			QueueCreateChatInScene (SceneManager.GetActiveScene ());
			EnsureVoiceIsConnected ();
		}
	}
}
