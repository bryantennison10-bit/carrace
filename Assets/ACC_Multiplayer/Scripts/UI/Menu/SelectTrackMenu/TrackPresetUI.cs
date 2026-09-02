using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using GameBalance;

/// <summary>
/// Track Unlock Notification Panel UI
/// Displays track unlock details and provides a Play button to navigate to car selection
/// </summary>
public class TrackPresetUI : MonoBehaviour
{
	[Header("Track Info Display")]
	[SerializeField] TextMeshProUGUI TrackNameText;
	[SerializeField] TextMeshProUGUI LocationText;
	[SerializeField] TextMeshProUGUI DescriptionText;
	[SerializeField] TextMeshProUGUI LapsCountText;
	[SerializeField] Image BackgroundImage; // Loading image
	
	[Header("Buttons")]
	[SerializeField] Button PlayButton;
	[SerializeField] Button CloseButton;
	
	[Header("Panel Animation")]
	[SerializeField] GameObject NotificationPanel;
	[SerializeField] CanvasGroup CanvasGroup;
	[SerializeField] float AnimationDuration = 0.5f;
	
	[Header("Window References")]
	[SerializeField] Window SelectTrackWindow;
	
	private TrackPreset currentTrackPreset;
	private const string LapCaption = "Lap";
	private const string LapsCaption = "Laps";
	
	private void Awake()
	{
		// Setup button listeners
		if (PlayButton != null)
		{
			PlayButton.onClick.AddListener(OnPlayButtonClicked);
		}
		
		if (CloseButton != null)
		{
			CloseButton.onClick.AddListener(OnCloseButtonClicked);
		}
		
		// Initialize canvas group for animations
		if (CanvasGroup == null && NotificationPanel != null)
		{
			CanvasGroup = NotificationPanel.GetComponent<CanvasGroup>();
		}
	}
	
	/// <summary>
	/// Display the track unlock notification with all track details
	/// </summary>
	public void ShowUnlockedTrackNotification(TrackPreset trackPreset)
	{
		if (trackPreset == null)
		{
			Debug.LogError("[TrackPresetUI] ❌ ShowUnlockedTrackNotification called with NULL trackPreset!");
			return;
		}
		
		currentTrackPreset = trackPreset;
		
		// Update UI with track information
		UpdateTrackDisplay(trackPreset);
		
		// Show the panel with animation
		ShowPanel();
		
		Debug.Log($"[TrackPresetUI] ✅ Showing unlock notification for track: {trackPreset.TrackName}");
	}
	
	/// <summary>
	/// Update all display elements with track preset data
	/// </summary>
	private void UpdateTrackDisplay(TrackPreset trackPreset)
	{
		// Track Name
		if (TrackNameText != null)
		{
			TrackNameText.text = trackPreset.TrackName;
		}
		
		// Location
		if (LocationText != null)
		{
			LocationText.text = string.IsNullOrEmpty(trackPreset.Location)
				? "Not Specified"
				: trackPreset.Location;
		}
		
		// Description
		if (DescriptionText != null)
		{
			DescriptionText.text = string.IsNullOrEmpty(trackPreset.Description)
				? "Experience this exciting new track!"
				: trackPreset.Description;
		}
		
		// Laps Count
		if (LapsCountText != null)
		{
			string lapLabel = trackPreset.LapsCount == 1 ? LapCaption : LapsCaption;
			LapsCountText.text = $"{trackPreset.LapsCount} {lapLabel}";
		}
		
		// Background/Loading Image
		if (BackgroundImage != null)
		{
			if (trackPreset.LoadingImage != null)
			{
				BackgroundImage.sprite = trackPreset.LoadingImage;
				Debug.Log($"[TrackPresetUI] 🖼️ Set background image for {trackPreset.TrackName}");
			}
			else
			{
				Debug.LogWarning($"[TrackPresetUI] ⚠️ No loading image set for track {trackPreset.TrackName}");
			}
		}
	}
	
	/// <summary>
	/// Show the notification panel with fade-in animation
	/// </summary>
	private void ShowPanel()
	{
		if (NotificationPanel == null)
		{
			Debug.LogError("[TrackPresetUI] ❌ NotificationPanel is not assigned!");
			return;
		}
		
		NotificationPanel.SetActive(true);
		
		// Fade in animation
		if (CanvasGroup != null)
		{
			CanvasGroup.alpha = 0f;
			StartCoroutine(FadeInCoroutine());
		}
	}
	
	/// <summary>
	/// Hide the notification panel with fade-out animation
	/// </summary>
	private void HidePanel()
	{
		if (CanvasGroup != null)
		{
			StartCoroutine(FadeOutCoroutine());
		}
		else if (NotificationPanel != null)
		{
			NotificationPanel.SetActive(false);
		}
	}
	
	private IEnumerator FadeInCoroutine()
	{
		float elapsed = 0f;
		while (elapsed < AnimationDuration)
		{
			elapsed += Time.deltaTime;
			CanvasGroup.alpha = Mathf.Clamp01(elapsed / AnimationDuration);
			yield return null;
		}
		CanvasGroup.alpha = 1f;
	}
	
	private IEnumerator FadeOutCoroutine()
	{
		float elapsed = 0f;
		while (elapsed < AnimationDuration)
		{
			elapsed += Time.deltaTime;
			CanvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / AnimationDuration);
			yield return null;
		}
		CanvasGroup.alpha = 0f;
		if (NotificationPanel != null)
		{
			NotificationPanel.SetActive(false);
		}
	}
	
	/// <summary>
	/// Handle Play button click - navigates to track selection to handle download if needed
	/// </summary>
	private void OnPlayButtonClicked()
	{
		if (currentTrackPreset == null)
		{
			Debug.LogError("[TrackPresetUI] ❌ Play button clicked but no track preset is set!");
			return;
		}
		
		Debug.Log($"[TrackPresetUI] 🎮 Play button clicked for track: {currentTrackPreset.TrackName}");
		
		// Set the track to be loaded
		WorldLoading.LoadingTrack = currentTrackPreset;
		
		// Save the track index for later reference
		List<TrackPreset> allTracks = B.GameSettings.Tracks;
		int trackIndex = allTracks.IndexOf(currentTrackPreset);
		if (trackIndex >= 0)
		{
			PlayerPrefs.SetInt("LastPlayedTrackIndex", trackIndex);
			PlayerPrefs.Save();
			Debug.Log($"[TrackPresetUI] 💾 Saved track index: {trackIndex}");
		}
		
		// Hide the notification panel
		HidePanel();
		
		// Completely disable the TrackPresetUI component so it doesn't show again
		currentTrackPreset = null;
		this.gameObject.SetActive(false);
		
		// Navigate to track selection to handle download if needed
		if (SelectTrackWindow != null)
		{
			WindowsController.Instance.OpenWindow(SelectTrackWindow);
			Debug.Log("[TrackPresetUI] ✅ Opened track selection window for download/play handling");
		}
		else
		{
			Debug.LogError("[TrackPresetUI] ❌ SelectTrackWindow is not assigned!");
		}
	}
	
	/// <summary>
	/// Handle Close button click
	/// </summary>
	private void OnCloseButtonClicked()
	{
		Debug.Log("[TrackPresetUI] Closing track unlock notification");
		currentTrackPreset = null;
		this.gameObject.SetActive(false);
	}
	
	/// <summary>
	/// Get the current track preset being displayed
	/// </summary>
	public TrackPreset GetCurrentTrackPreset()
	{
		return currentTrackPreset;
	}
	
	/// <summary>
	/// Check if the panel is currently visible
	/// </summary>
	public bool IsPanelVisible()
	{
		return NotificationPanel != null && NotificationPanel.activeSelf;
	}
}
