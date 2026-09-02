using System;
using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using Photon.Voice.Unity;
using UnityEngine;

/// <summary>
/// Thin wrapper over Photon Voice 2 (Recorder + PunVoiceClient).
/// Keeps the same public interface as before so DriveZoneVoiceChatRuntimeUI
/// does not need any changes.
/// </summary>
public class DriveZoneVoiceChatManager : MonoBehaviour
{
	public event Action StateChanged;

	[SerializeField] bool micEnabled = false;
	[SerializeField] bool speakerEnabled = true;

	Recorder recorder;
	WebRtcAudioDsp audioDsp;
	AudioListener aecReferenceListener;
	bool prevCanVoice;
	float nextSpeakerScanTime;
	readonly HashSet<AudioSource> registeredSpeakers = new HashSet<AudioSource> ();

	public bool MicEnabled { get { return micEnabled; } }
	public bool SpeakerEnabled { get { return speakerEnabled; } }
	public bool CanVoice { get { return PhotonNetwork.IsConnected && PhotonNetwork.InRoom; } }
	public bool HasMicrophone { get { return Microphone.devices != null && Microphone.devices.Length > 0; } }

	public string RoomLabel
	{
		get
		{
			if (!CanVoice)
				return "NO ROOM";

			Room room = PhotonNetwork.CurrentRoom;
			if (room == null || string.IsNullOrEmpty (room.Name))
				return "ROOM";

			string displayName = GetRoomDisplayName (room);
			return displayName.Length > 12 ? displayName.Substring (0, 12) : displayName;
		}
	}

	static string GetRoomDisplayName (Room room)
	{
		if (room.CustomProperties != null && room.CustomProperties.ContainsKey (C.RoomDisplayName))
		{
			string n = room.CustomProperties[C.RoomDisplayName] as string;
			if (!string.IsNullOrEmpty (n))
				return n;
		}

		return room.Name;
	}

	void Awake ()
	{
		recorder = GetComponent<Recorder> ();
		audioDsp = GetComponent<WebRtcAudioDsp> ();
		ApplyMicState ();
	}

	void Update ()
	{
		bool canVoice = CanVoice;
		if (canVoice != prevCanVoice)
		{
			prevCanVoice = canVoice;
			// In Open World, mic auto-enables so players don't need to press the button
			if (canVoice && WorldLoading.IsOpenWorldSession && !micEnabled)
				micEnabled = true;
			ApplyMicState ();
			StateChanged?.Invoke ();
		}

		// Scan every second for newly created remote Speaker components
		// and register their AudioSources with the game's volume system.
		if (Time.unscaledTime >= nextSpeakerScanTime)
		{
			nextSpeakerScanTime = Time.unscaledTime + 1f;
			ScanAndRegisterSpeakers ();
			EnsureAecReferenceListener ();
		}
	}

	public void ToggleMic ()
	{
		SetMicEnabled (!micEnabled);
	}

	public void ToggleSpeaker ()
	{
		SetSpeakerEnabled (!speakerEnabled);
	}

	public void SetMicEnabled (bool value)
	{
		if (micEnabled == value)
			return;

		micEnabled = value;
		ApplyMicState ();
		StateChanged?.Invoke ();
	}

	public void SetSpeakerEnabled (bool value)
	{
		if (speakerEnabled == value)
			return;

		speakerEnabled = value;
		ApplySpeakerState ();
		StateChanged?.Invoke ();
	}

	void ApplyMicState ()
	{
		if (recorder != null)
			recorder.TransmitEnabled = micEnabled && CanVoice;

		// Force the AEC reference to be re-checked next scan when the mic turns on,
		// so echo cancellation is armed against the current AudioListener promptly.
		aecReferenceListener = null;
	}

	// Keeps the WebRTC AEC reference signal (an AudioOutCapture on the AudioListener)
	// attached to the CURRENT listener. WebRtcAudioDsp only wires this up once, when
	// the local mic voice is first created. But this game swaps the AudioListener on
	// every scene/camera change (menu -> race -> open world). When the old listener is
	// destroyed, AEC loses its reference and can no longer cancel the remote voice that
	// the phone speaker plays back into the mic -> echo whenever BOTH sides have mic and
	// speaker on. Muting either side's mic or speaker breaks that loop, which is exactly
	// the reported symptom. Re-arming AEC re-attaches the capture to the live listener.
	void EnsureAecReferenceListener ()
	{
		if (audioDsp == null || !micEnabled || !CanVoice)
			return;

		AudioListener listener = FindObjectOfType<AudioListener> ();
		if (listener == null)
			return;

		bool listenerChanged = listener != aecReferenceListener;
		bool missingCapture = listener.GetComponent<AudioOutCapture> () == null;
		if (!listenerChanged && !missingCapture)
			return;

		aecReferenceListener = listener;

		// Toggle AEC off->on so WebRtcAudioDsp re-runs its internal setOutputListener()
		// and attaches a fresh AudioOutCapture to the current AudioListener.
		audioDsp.AEC = false;
		audioDsp.AEC = true;
	}

	void ApplySpeakerState ()
	{
		foreach (AudioSource src in registeredSpeakers)
		{
			if (src != null)
				src.mute = !speakerEnabled;
		}
	}

	// Finds any new Photon Voice Speaker components every second.
	// We intentionally do NOT call GameOptions.RegisterVoiceSource here because
	// GameOptions.ApplyAudioMuteStates() force-sets source.mute = false on all
	// registered voice sources, which overrides our speaker-off toggle.
	void ScanAndRegisterSpeakers ()
	{
		Speaker[] speakers = FindObjectsOfType<Speaker> ();
		foreach (Speaker s in speakers)
		{
			AudioSource src = s.GetComponent<AudioSource> ();
			if (src == null)
				continue;

			// Force 2D audio — Speaker is attached to the runner (world pos 0,0,0).
			// In Open World the player's car (and Audio Listener) moves far away, so
			// a 3D source becomes inaudible. spatialBlend = 0 means position-independent.
			src.spatialBlend = 0f;
			src.mute = !speakerEnabled;

			if (!registeredSpeakers.Contains (src))
				registeredSpeakers.Add (src);
		}

		registeredSpeakers.RemoveWhere (src => src == null);
	}
}
