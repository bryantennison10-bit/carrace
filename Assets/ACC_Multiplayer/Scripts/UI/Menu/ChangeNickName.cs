using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;

public class ChangeNickName : Singleton<ChangeNickName> {

	const string NickNamePromptHandledKey = "NickNamePromptHandled";

	[SerializeField] GameObject Holder;
	[SerializeField] Button ApplyButton;
	[SerializeField] Button CancelButton;
	[SerializeField] TMP_InputField InputField;
	
	// Event triggered when nickname is changed
	public static event System.Action OnNicknameChanged;
	// Fired when the panel closes (Apply OR Cancel) — used by TutorialSequenceManager.
	public static event System.Action OnPanelClosed;
	// True while the panel Holder is visible.
	public static bool IsPanelShowing { get; private set; }

	protected override void AwakeSingleton ()
	{
		if (ShouldShowInitialPrompt ())
		{
			Show ();
		}
		else
		{
			Holder.SetActive (false);
			// Nickname already exists (returning player) – start tutorial immediately.
			EnableTutorialManager ();
		}
		ApplyButton.onClick.AddListener (OnApplyNickname);
		CancelButton.onClick.AddListener (OnCancel);
		InputField.onValueChanged.AddListener (OnInputChanged);
		RefreshButtonsInteractable ();
	}

	void OnInputChanged (string value)
	{
		RefreshButtonsInteractable ();
	}

	void RefreshButtonsInteractable ()
	{
		bool hasText = !string.IsNullOrWhiteSpace (InputField.text);
		ApplyButton.interactable = hasText;
		CancelButton.interactable = hasText;
	}

	public void Show ()
	{
		IsPanelShowing = true;
		InputField.text = PlayerProfile.NickName;
		Holder.SetActive (true);
		RefreshButtonsInteractable ();
		StartCoroutine (ActivateInputFieldNextFrame ());
	}

	IEnumerator ActivateInputFieldNextFrame ()
	{
		// Wait two frames: first frame lets the panel activate, second lets any
		// lingering touch-up / EventSystem deselect events flush before we grab focus.
		yield return null;
		yield return null;
		InputField.ActivateInputField ();
		InputField.Select ();
#if UNITY_ANDROID || UNITY_IOS
		// On mobile, Unity sometimes needs an explicit TouchScreenKeyboard open call
		// in addition to ActivateInputField, especially on Android.
		if (TouchScreenKeyboard.isSupported)
		{
			InputField.keyboardType = TouchScreenKeyboardType.Default;
			TouchScreenKeyboard.Open (InputField.text, TouchScreenKeyboardType.Default);
		}
#endif
	}

	void OnApplyNickname ()
	{
		// Check if the entered text is a cheat code — if yes, activate it and don't save as nickname
		if (CheatCodeManager.Instance != null && CheatCodeManager.Instance.TryActivateExact(InputField.text))
		{
			// Restore the previous nickname in the field so it stays unchanged
			InputField.text = PlayerProfile.NickName;
			Holder.SetActive (false);
			IsPanelShowing = false;
			OnPanelClosed?.Invoke ();
			return;
		}

		PlayerProfile.NickName = InputField.text;
		MarkPromptHandled ();
		
		// Update Photon nickname if connected
		if (PhotonNetwork.IsConnected)
		{
			PhotonNetwork.NickName = InputField.text;
			Debug.Log($"[ChangeNickName] Updated Photon nickname to: {InputField.text}");
		}
		
		Holder.SetActive (false);
		IsPanelShowing = false;
		EnableTutorialManager ();
		OnPanelClosed?.Invoke ();
		
		// Trigger event to notify listeners (like InRoomUI)
		OnNicknameChanged?.Invoke();
	}

	void OnCancel ()
	{
		MarkPromptHandled ();
		Holder.SetActive (false);
		IsPanelShowing = false;
		EnableTutorialManager ();
		OnPanelClosed?.Invoke ();
	}

	bool ShouldShowInitialPrompt ()
	{
		if (PlayerPrefs.GetInt (NickNamePromptHandledKey, 0) == 1) return false;
		if (!PlayerPrefs.HasKey (C.NickName)) return true;

		if (IsGeneratedDefaultNickName (PlayerPrefs.GetString (C.NickName)))
		{
			return true;
		}

		// Migration for existing installs: a custom saved nickname means the player
		// has already handled this prompt before this explicit flag existed.
		MarkPromptHandled ();
		return false;
	}

	void MarkPromptHandled ()
	{
		PlayerPrefs.SetInt (NickNamePromptHandledKey, 1);
		PlayerPrefs.Save ();
	}

	bool IsGeneratedDefaultNickName (string value)
	{
		if (string.IsNullOrEmpty (value)) return false;

		string prefix = null;
		if (value.StartsWith ("PLYR")) prefix = "PLYR";
		else if (value.StartsWith ("Plyr")) prefix = "Plyr";
		else if (value.StartsWith ("Player ")) prefix = "Player ";
		else return false;

		for (int i = prefix.Length; i < value.Length; i++)
		{
			if (!char.IsDigit (value[i])) return false;
		}
		return value.Length > prefix.Length;
	}

	// Finds the TutorialSequenceManager in the scene (even if disabled) and activates it.
	void EnableTutorialManager ()
	{
		// If the tutorial was already fully completed on a previous session, never show it again.
		if (PlayerPrefs.GetInt ("TutorialComplete", 0) == 1) return;

		var managers = Resources.FindObjectsOfTypeAll<TutorialSequenceManager>();
		foreach (var mgr in managers)
		{
			// Skip prefab assets — only act on scene objects.
			if (mgr.gameObject.scene.IsValid () && !mgr.gameObject.activeInHierarchy)
			{
				mgr.gameObject.SetActive (true);
			}
		}
	}
}
