using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using TMPro;

/// <summary>
/// Logic for unlocking content in the main menu.
/// To unlock tracks and cars.
/// </summary>

public class WindowWithShopLogic :WindowWithShowHideAnimators
{
	[Header("Shop logic")]
	[SerializeField] GameObject LockedHolder;

	[SerializeField] GameObject PriceHolder;
	[SerializeField] TextMeshProUGUI PriceText;

	[SerializeField] GameObject CompleteTrackHolder;
	[SerializeField] TextMeshProUGUI CompleteTrackText;

	[SerializeField] GameObject Complete3TracksHolder;
	[SerializeField] TextMeshProUGUI Complete3TracksText;

	[SerializeField] GameObject Complete5TracksHolder;
	[SerializeField] TextMeshProUGUI Complete5TracksText;

	[SerializeField] GameObject CompleteAllTracksHolder;
	[SerializeField] TextMeshProUGUI CompleteAllTracksText;

	[SerializeField] GameObject AdsUnlockHolder;
	[SerializeField] TextMeshProUGUI AdsUnlockText;
	[SerializeField] Button WatchAdButton;

	[SerializeField] GameObject ComingSoonHolder;
	[SerializeField] TextMeshProUGUI ComingSoonText;

	[SerializeField] ButtonState UnlockedState;
	[SerializeField] ButtonState MoneyLockState;
	[SerializeField] ButtonState TrackLockState;
	[SerializeField] ButtonState AdsLockState;

	[Header("Feedback")]
	[SerializeField] TextMeshProUGUI MessageText;
	[SerializeField] string NotEnoughCoinsMessage = "Need more coins to unlock";
	[SerializeField] float MessageShowSeconds = 2f;

	[SerializeField] protected Button SelectButton;
	[SerializeField] TextMeshProUGUI ButtonText;

	protected virtual void OnSelect () { }

	protected LockedContent CurrentLockedContent;
	private GoogleAdsManager _adsManager;
	private Coroutine MessageCoroutine;

	protected virtual void RefreshButtonState (LockedContent lockContent)
	{
		CurrentLockedContent = lockContent;
		
		// Hide all holders first
		PriceHolder.SetActive (false);
		CompleteTrackHolder.SetActive (false);
		if (Complete3TracksHolder != null)  Complete3TracksHolder.SetActive (false);
		if (Complete5TracksHolder != null)  Complete5TracksHolder.SetActive (false);
		if (CompleteAllTracksHolder != null) CompleteAllTracksHolder.SetActive (false);
		if (AdsUnlockHolder != null)  AdsUnlockHolder.SetActive (false);
		if (ComingSoonHolder != null)  ComingSoonHolder.SetActive (false);

		if (lockContent.IsUnlocked)
		{
			LockedHolder.SetActive (false);
			SetButtonState (UnlockedState, OnSelect);
			SelectButton.interactable = true;
			return;
		}

		LockedHolder.SetActive (true);

		switch (lockContent.GetUnlockType)
		{
			case LockedContent.UnlockType.UnlockByMoney:
				PriceHolder.SetActive (true);
				PriceText.text = lockContent.GetPrice.ToString();
				SelectButton.interactable = true;
				UnityAction clickAction = () =>
				{
					if (lockContent.TryUnlock ())
					{
						RefreshButtonState (lockContent);
					}
					else
					{
						ShowMessage (NotEnoughCoinsMessage);
					}
				};
				SetButtonState (MoneyLockState, clickAction);
				break;

			case LockedContent.UnlockType.UnlockByTrackComleted:
			case LockedContent.UnlockType.UnlockByTrackTop3:
				CompleteTrackHolder.SetActive (true);
				if (lockContent.GetCompleteTrackForUnlock != null)
				{
					CompleteTrackText.text = lockContent.GetCompleteTrackForUnlock.TrackName;
				}
				SetButtonState (TrackLockState);
				SelectButton.interactable = false;
				break;

			case LockedContent.UnlockType.UnlockAfter3TracksCompleted:
				if (Complete3TracksHolder != null)
				{
					Complete3TracksHolder.SetActive (true);
					if (Complete3TracksText != null)
						Complete3TracksText.text = string.Format ("Unlock 3 Tracks ({0}/3)", PlayerProfile.GetUnlockedTracksCount ());
				}
				SetButtonState (TrackLockState);
				SelectButton.interactable = false;
				break;

			case LockedContent.UnlockType.UnlockAfter5TracksCompleted:
				if (Complete5TracksHolder != null)
				{
					Complete5TracksHolder.SetActive (true);
					if (Complete5TracksText != null)
						Complete5TracksText.text = string.Format ("Unlock 5 Tracks ({0}/5)", PlayerProfile.GetUnlockedTracksCount ());
				}
				SetButtonState (TrackLockState);
				SelectButton.interactable = false;
				break;

			case LockedContent.UnlockType.UnlockAfterAllTracksCompleted:
				if (CompleteAllTracksHolder != null)
				{
					CompleteAllTracksHolder.SetActive (true);
					if (CompleteAllTracksText != null)
						CompleteAllTracksText.text = string.Format ("Unlock All Tracks ({0}/{1})",
							PlayerProfile.GetUnlockedTracksCount (), B.GameSettings.Tracks.Count);
				}
				SetButtonState (TrackLockState);
				SelectButton.interactable = false;
				break;

			case LockedContent.UnlockType.UnlockByAds:
				if (AdsUnlockHolder != null)
				{
					AdsUnlockHolder.SetActive(true);
					int remaining = lockContent.GetRemainingAdsNeeded();
					if (AdsUnlockText != null)
						AdsUnlockText.text = string.Format("Watch {0} Ad{1} to Unlock", remaining, remaining == 1 ? "" : "s");
				}
				if (WatchAdButton != null)
				{
					WatchAdButton.interactable = true;
					WatchAdButton.onClick.RemoveAllListeners();
					WatchAdButton.onClick.AddListener(ShowAdForUnlock);
				}
				SetButtonState(AdsLockState ?? TrackLockState, null);
				SelectButton.interactable = false;
				break;

			case LockedContent.UnlockType.ComingSoon:
				if (ComingSoonHolder != null)
				{
					ComingSoonHolder.SetActive(true);
					if (ComingSoonText != null)
						ComingSoonText.text = "Coming Soon";
				}
				SetButtonState(TrackLockState);
				SelectButton.interactable = false;
				break;

			default:
				CompleteTrackHolder.SetActive (true);
				SetButtonState (TrackLockState);
				SelectButton.interactable = false;
				break;
		}
	}

	void ShowMessage (string message)
	{
		EnsureMessageText ();
		if (MessageText == null)
		{
			Debug.Log (message);
			return;
		}

		if (MessageCoroutine != null)
		{
			StopCoroutine (MessageCoroutine);
		}

		MessageCoroutine = StartCoroutine (ShowMessageCoroutine (message));
	}

	void EnsureMessageText ()
	{
		if (MessageText != null)
		{
			return;
		}

		var canvas = GetComponentInParent<Canvas> ();
		if (canvas == null)
		{
			return;
		}

		var messageObj = new GameObject ("ShopFeedbackMessage");
		messageObj.transform.SetParent (canvas.transform, false);

		MessageText = messageObj.AddComponent<TextMeshProUGUI> ();
		MessageText.fontSize = 28f;
		MessageText.alignment = TextAlignmentOptions.Center;
		MessageText.color = Color.clear;
		MessageText.raycastTarget = false;

		var rect = messageObj.GetComponent<RectTransform> ();
		rect.anchorMin = new Vector2 (0.5f, 0.5f);
		rect.anchorMax = new Vector2 (0.5f, 0.5f);
		rect.pivot = new Vector2 (0.5f, 0.5f);
		rect.anchoredPosition = new Vector2 (0f, -180f);
		rect.sizeDelta = new Vector2 (700f, 60f);

		messageObj.transform.SetAsLastSibling ();
	}

	IEnumerator ShowMessageCoroutine (string message)
	{
		MessageText.text = message;
		MessageText.color = Color.white;

		float timer = MessageShowSeconds;
		while (timer > 0f)
		{
			timer -= Time.deltaTime;
			float alpha = Mathf.Clamp01 (timer / Mathf.Max (0.01f, MessageShowSeconds));
			MessageText.color = new Color (1f, 1f, 1f, alpha);
			yield return null;
		}

		MessageText.color = Color.clear;
		MessageCoroutine = null;
	}

	void SetButtonState (ButtonState state, UnityAction onClickAction = null)
	{
		SelectButton.onClick.RemoveAllListeners ();
		if (onClickAction != null)
		{
			SelectButton.onClick.AddListener (onClickAction);
		}

		// SelectButton.colors = state.ColorBlock; // Commented out to allow manual hover color customization in Inspector
		
		// Add null check to prevent errors
		if (state != null && ButtonText != null)
		{
			ButtonText.text = state.ButtonStr;
		}
	}

	/// <summary>Shows a rewarded ad for unlocking. Called when "Watch Ad" button is clicked.</summary>
	protected void ShowAdForUnlock()
	{
		if (CurrentLockedContent == null || CurrentLockedContent.GetUnlockType != LockedContent.UnlockType.UnlockByAds)
		{
			Debug.LogWarning("ShowAdForUnlock: Current content is not set up for ad unlock!");
			return;
		}

		if (_adsManager == null)
		{
			_adsManager = GoogleAdsManager.instance;
		}

		if (_adsManager != null)
		{
			// Show rewarded ad and pass callback
			_adsManager.ShowRewardedAd(OnAdCompleted, "ItemUnlock");
		}
		else
		{
			Debug.LogError("GoogleAdsManager instance not found!");
		}
	}

	/// <summary>Called when rewarded ad completes successfully.</summary>
	protected void OnAdCompleted()
	{
		if (CurrentLockedContent != null)
		{
			CurrentLockedContent.OnAdWatched();
			
			// Fire event to notify other UI elements (like SelectTrackUI) to refresh immediately
			// This ensures the download panel refreshes instantly without waiting for OnApplicationFocus
			PlayerProfile.OnAdWatchedForItem?.Invoke(CurrentLockedContent);
			
			// Check if now unlocked
			if (CurrentLockedContent.IsUnlocked)
			{
				Debug.Log($"Item '{CurrentLockedContent.name}' unlocked via ads!");
				RefreshButtonState(CurrentLockedContent);
			}
			else
			{
				// Update UI to show remaining ads
				RefreshButtonState(CurrentLockedContent);
			}
		}
	}
}
