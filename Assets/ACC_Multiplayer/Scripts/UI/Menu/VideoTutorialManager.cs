using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;

/// <summary>
/// Video Tutorial Manager - Handles fullscreen video playback with skip functionality
/// When video finishes or is skipped, returns to main menu
/// </summary>
public class VideoTutorialManager : MonoBehaviour
{
    [Header("Video Settings")]
    [Tooltip("The video clip to play")]
    [SerializeField] private VideoClip tutorialVideoClip;
    
    [Tooltip("URL to video file (alternative to VideoClip)")]
    [SerializeField] private string videoURL;
    
    [Header("UI References")]
    [Tooltip("Main Canvas for video tutorial UI (will be enabled/disabled automatically)")]
    [SerializeField] private Canvas videoCanvas;
    
    [Tooltip("Video Player component")]
    [SerializeField] private VideoPlayer videoPlayer;
    
    [Tooltip("Raw Image to display video")]
    [SerializeField] private RawImage videoDisplay;
    
    [Tooltip("Panel containing all video UI elements")]
    [SerializeField] private GameObject videoPanel;
    
    [Tooltip("Skip button")]
    [SerializeField] private Button skipButton;
    
    [Tooltip("Play/Pause button (optional)")]
    [SerializeField] private Button playPauseButton;
    
    [Tooltip("Close button (optional alternative to skip)")]
    [SerializeField] private Button closeButton;
    
    [Tooltip("Progress slider (optional)")]
    [SerializeField] private Slider progressSlider;
    
    [Tooltip("Time display text (optional)")]
    [SerializeField] private TextMeshProUGUI timeText;
    
    [Header("Control Settings")]
    [Tooltip("Show video controls (play/pause, progress bar)")]
    [SerializeField] private bool showControls = true;
    
    [Tooltip("Allow skipping the video")]
    [SerializeField] private bool allowSkip = true;
    
    [Tooltip("Auto-hide controls after seconds (0 = never hide)")]
    [SerializeField] private float autoHideControlsTime = 3f;
    
    [Header("Return Settings")]
    [Tooltip("Window to return to after video (usually Main Menu)")]
    [SerializeField] private Window returnToWindow;
    
    [Tooltip("Close current window before playing video")]
    [SerializeField] private bool closeCurrentWindow = true;
    
    private RenderTexture renderTexture;
    private bool isPlaying = false;
    private bool isPaused = false;
    private Coroutine hideControlsCoroutine;
    
    // Audio management - stores original mute state of all other AudioSources
    private Dictionary<AudioSource, bool> originalMuteStates = new Dictionary<AudioSource, bool>();
    
    private void Awake()
    {
        // Setup video player if not assigned
        if (videoPlayer == null)
        {
            videoPlayer = GetComponent<VideoPlayer>();
            if (videoPlayer == null)
            {
                videoPlayer = gameObject.AddComponent<VideoPlayer>();
            }
        }
        
        // Setup button listeners
        if (skipButton != null)
        {
            skipButton.onClick.AddListener(OnSkipClicked);
        }
        
        if (playPauseButton != null)
        {
            playPauseButton.onClick.AddListener(OnPlayPauseClicked);
        }
        
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(OnSkipClicked);
        }
        
        if (progressSlider != null)
        {
            progressSlider.onValueChanged.AddListener(OnProgressSliderChanged);
        }
        
        // Hide video canvas and panel initially
        if (videoCanvas != null)
        {
            videoCanvas.gameObject.SetActive(false);
        }
        
        if (videoPanel != null)
        {
            videoPanel.SetActive(false);
        }
        
        // Configure video player
        videoPlayer.playOnAwake = false;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.aspectRatio = VideoAspectRatio.FitVertically;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
        videoPlayer.skipOnDrop = true;
        videoPlayer.loopPointReached += OnVideoFinished;
        
        Debug.Log("[VideoTutorialManager] Video player configured in Awake");
        
        // Setup render texture
        SetupRenderTexture();
    }
    
    private void SetupRenderTexture()
    {
        // Create render texture for video output
        renderTexture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
        renderTexture.antiAliasing = 1;
        renderTexture.Create();
        videoPlayer.targetTexture = renderTexture;
        
        if (videoDisplay != null)
        {
            videoDisplay.texture = renderTexture;
            Debug.Log("[VideoTutorialManager] RenderTexture assigned to RawImage");
        }
        else
        {
            Debug.LogError("[VideoTutorialManager] VideoDisplay (RawImage) is NULL!");
        }
    }
    
    /// <summary>
    /// Call this method to start playing the video tutorial
    /// </summary>
    public void PlayVideoTutorial()
    {
        // Enable canvas first
        if (videoCanvas != null)
        {
            videoCanvas.gameObject.SetActive(true);
        }
        
        if (videoPanel != null)
        {
            videoPanel.SetActive(true);
        }
        
        // Close current window if specified
        if (closeCurrentWindow && WindowsController.Instance != null)
        {
            var currentWindow = WindowsController.Instance.CurrentWindow;
            if (currentWindow != null && currentWindow != this.GetComponent<Window>())
            {
                // Don't add to history, we'll handle return manually
                currentWindow.gameObject.SetActive(false);
            }
        }
        
        // Setup video source
        if (tutorialVideoClip != null)
        {
            videoPlayer.source = VideoSource.VideoClip;
            videoPlayer.clip = tutorialVideoClip;
            Debug.Log($"[VideoTutorialManager] Video source set to VideoClip: {tutorialVideoClip.name}");
        }
        else if (!string.IsNullOrEmpty(videoURL))
        {
            videoPlayer.source = VideoSource.Url;
            videoPlayer.url = videoURL;
            Debug.Log($"[VideoTutorialManager] Video source set to URL: {videoURL}");
        }
        else
        {
            Debug.LogError("[VideoTutorialManager] No video clip or URL assigned! Please assign a video in the Inspector.");
            ReturnToMenu();
            return;
        }
        
        // Always force-enable the video display (RawImage)
        if (videoDisplay != null)
        {
            videoDisplay.gameObject.SetActive(true);
            videoDisplay.enabled = true;
            videoDisplay.color = Color.white; // Ensure full opacity
            Debug.Log("[VideoTutorialManager] VideoDisplay (RawImage) force-enabled");
        }
        
        // Configure UI - skip button is always enabled when video tutorial opens
        if (skipButton != null)
        {
            skipButton.gameObject.SetActive(true);
            skipButton.enabled = true;
            Debug.Log("[VideoTutorialManager] Skip button force-enabled");
        }
        
        if (playPauseButton != null)
        {
            playPauseButton.gameObject.SetActive(showControls);
        }
        
        if (progressSlider != null)
        {
            progressSlider.gameObject.SetActive(showControls);
            progressSlider.value = 0;
        }
        
        // Mute all other audio sources before playing
        MuteAllOtherAudio();
        
        // Prepare and play
        videoPlayer.Prepare();
        StartCoroutine(WaitForPrepareAndPlay());
        
        isPlaying = true;
        isPaused = false;
        
        // Start auto-hide controls
        if (autoHideControlsTime > 0 && showControls)
        {
            ResetAutoHideControls();
        }
        
        Debug.Log("[VideoTutorialManager] Starting video tutorial");
    }
    
    private IEnumerator WaitForPrepareAndPlay()
    {
        Debug.Log("[VideoTutorialManager] Waiting for video to prepare...");
        
        float timeout = 10f; // 10 second timeout
        float elapsed = 0f;
        
        while (!videoPlayer.isPrepared && elapsed < timeout)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
        
        if (!videoPlayer.isPrepared)
        {
            Debug.LogError("[VideoTutorialManager] Video failed to prepare after 10 seconds! Check your video file format.");
            ReturnToMenu();
            yield break;
        }
        
        Debug.Log($"[VideoTutorialManager] Video prepared successfully! Duration: {videoPlayer.length} seconds");
        
        // Re-assign render texture after preparation to ensure it's properly linked
        videoPlayer.targetTexture = renderTexture;
        if (videoDisplay != null)
        {
            videoDisplay.gameObject.SetActive(true);
            videoDisplay.enabled = true;
            videoDisplay.texture = renderTexture;
            videoDisplay.color = Color.white; // Ensure alpha is 1
            Debug.Log("[VideoTutorialManager] RenderTexture re-assigned after prepare");
        }
        
        // Ensure skip button is still active after prepare
        if (skipButton != null)
        {
            skipButton.gameObject.SetActive(true);
            skipButton.enabled = true;
        }
        
        videoPlayer.Play();
        Debug.Log("[VideoTutorialManager] Video.Play() called - video should now be playing");
    }
    
    private void Update()
    {
        if (!isPlaying) return;
        
        // Update progress slider
        if (progressSlider != null && videoPlayer.length > 0)
        {
            // Don't update if user is dragging
            if (!progressSlider.IsInteractable() || !Input.GetMouseButton(0))
            {
                progressSlider.value = (float)(videoPlayer.time / videoPlayer.length);
            }
        }
        
        // Update time text
        if (timeText != null && videoPlayer.length > 0)
        {
            int currentMinutes = (int)(videoPlayer.time / 60);
            int currentSeconds = (int)(videoPlayer.time % 60);
            int totalMinutes = (int)(videoPlayer.length / 60);
            int totalSeconds = (int)(videoPlayer.length % 60);
            
            timeText.text = string.Format("{0:00}:{1:00} / {2:00}:{3:00}", 
                currentMinutes, currentSeconds, totalMinutes, totalSeconds);
        }
        
        // Allow ESC, Space, or Enter key to skip
        if (allowSkip && (Input.GetKeyDown(KeyCode.Escape)
                       || Input.GetKeyDown(KeyCode.Space)
                       || Input.GetKeyDown(KeyCode.Return)))
        {
            OnSkipClicked();
        }
        
        // Show controls on mouse movement
        if (autoHideControlsTime > 0 && Input.GetAxis("Mouse X") != 0 || Input.GetAxis("Mouse Y") != 0)
        {
            ResetAutoHideControls();
        }
    }
    
    private void OnSkipClicked()
    {
        Debug.Log("[VideoTutorialManager] Video skipped");
        StopVideo();
        ReturnToMenu();
    }
    
    private void OnPlayPauseClicked()
    {
        if (isPaused)
        {
            videoPlayer.Play();
            isPaused = false;
            Debug.Log("[VideoTutorialManager] Video resumed");
        }
        else
        {
            videoPlayer.Pause();
            isPaused = true;
            Debug.Log("[VideoTutorialManager] Video paused");
        }
        
        // Update button text if it has TextMeshProUGUI
        if (playPauseButton != null)
        {
            var buttonText = playPauseButton.GetComponentInChildren<TextMeshProUGUI>();
            if (buttonText != null)
            {
                buttonText.text = isPaused ? "Play" : "Pause";
            }
        }
    }
    
    private void OnProgressSliderChanged(float value)
    {
        if (videoPlayer.length > 0)
        {
            videoPlayer.time = value * videoPlayer.length;
        }
    }
    
    private void OnVideoFinished(VideoPlayer vp)
    {
        Debug.Log("[VideoTutorialManager] Video finished");
        StopVideo();
        ReturnToMenu();
    }
    
    private void StopVideo()
    {
        if (videoPlayer.isPlaying)
        {
            videoPlayer.Stop();
        }
        
        isPlaying = false;
        isPaused = false;
        
        // Restore all other audio sources
        RestoreAllAudio();
        
        if (videoPanel != null)
        {
            videoPanel.SetActive(false);
        }
        
        // Disable canvas when video stops
        if (videoCanvas != null)
        {
            videoCanvas.gameObject.SetActive(false);
        }
    }
    
    private void MuteAllOtherAudio()
    {
        originalMuteStates.Clear();
        
        AudioSource[] allAudioSources = FindObjectsOfType<AudioSource>();
        foreach (AudioSource source in allAudioSources)
        {
            // Skip audio sources that belong to the VideoPlayer itself
            if (source.gameObject == videoPlayer.gameObject) continue;
            
            // Save original mute state and mute
            originalMuteStates[source] = source.mute;
            source.mute = true;
        }
        
        Debug.Log($"[VideoTutorialManager] Muted {originalMuteStates.Count} audio source(s) for video playback");
    }
    
    private void RestoreAllAudio()
    {
        foreach (var kvp in originalMuteStates)
        {
            if (kvp.Key != null)
            {
                kvp.Key.mute = kvp.Value; // Restore original mute state
            }
        }
        
        Debug.Log($"[VideoTutorialManager] Restored {originalMuteStates.Count} audio source(s)");
        originalMuteStates.Clear();
    }
    
    private void ReturnToMenu()
    {
        Debug.Log("[VideoTutorialManager] Returning to menu");
        
        // Return to specified window
        if (returnToWindow != null && WindowsController.Instance != null)
        {
            WindowsController.Instance.OpenWindow(returnToWindow);
        }
        else
        {
            // Fallback: try to find main menu
            var mainMenu = FindObjectOfType<MainMenuUI>();
            if (mainMenu != null && WindowsController.Instance != null)
            {
                WindowsController.Instance.OpenWindow(mainMenu);
            }
            else
            {
                Debug.LogWarning("[VideoTutorialManager] No return window specified and couldn't find MainMenuUI!");
            }
        }
    }
    
    private void ResetAutoHideControls()
    {
        if (hideControlsCoroutine != null)
        {
            StopCoroutine(hideControlsCoroutine);
        }
        
        // Show controls
        ShowControls(true);
        
        hideControlsCoroutine = StartCoroutine(AutoHideControls());
    }
    
    private IEnumerator AutoHideControls()
    {
        yield return new WaitForSeconds(autoHideControlsTime);
        ShowControls(false);
    }
    
    private void ShowControls(bool show)
    {
        if (skipButton != null && allowSkip)
        {
            skipButton.gameObject.SetActive(show);
        }
        
        if (playPauseButton != null && showControls)
        {
            playPauseButton.gameObject.SetActive(show);
        }
        
        if (progressSlider != null && showControls)
        {
            progressSlider.gameObject.SetActive(show);
        }
        
        if (timeText != null && showControls)
        {
            timeText.gameObject.SetActive(show);
        }
        
        if (closeButton != null)
        {
            closeButton.gameObject.SetActive(show);
        }
    }
    
    /// <summary>
    /// Call this in Unity Editor to check if everything is set up correctly
    /// Check the Console for diagnostic information
    /// </summary>
    [ContextMenu("Check Setup")]
    public void CheckSetup()
    {
        Debug.Log("========== VIDEO TUTORIAL SETUP DIAGNOSTIC ==========");
        
        // Check Canvas
        if (videoCanvas == null)
            Debug.LogError("❌ Video Canvas is NOT assigned!");
        else
            Debug.Log($"✅ Video Canvas assigned: {videoCanvas.name}");
        
        // Check Video Player
        if (videoPlayer == null)
            Debug.LogError("❌ Video Player is NULL!");
        else
            Debug.Log($"✅ Video Player found: {videoPlayer.name}");
        
        // Check Video Display
        if (videoDisplay == null)
            Debug.LogError("❌ Video Display (RawImage) is NOT assigned!");
        else
            Debug.Log($"✅ Video Display assigned: {videoDisplay.name}");
        
        // Check Video Panel
        if (videoPanel == null)
            Debug.LogError("❌ Video Panel is NOT assigned!");
        else
            Debug.Log($"✅ Video Panel assigned: {videoPanel.name}");
        
        // Check Video Source
        if (tutorialVideoClip == null && string.IsNullOrEmpty(videoURL))
            Debug.LogError("❌ NO VIDEO ASSIGNED! Please assign either a VideoClip or URL!");
        else if (tutorialVideoClip != null)
            Debug.Log($"✅ Video Clip assigned: {tutorialVideoClip.name}");
        else
            Debug.Log($"✅ Video URL assigned: {videoURL}");
        
        // Check Skip Button
        if (skipButton == null)
            Debug.LogWarning("⚠️ Skip Button is not assigned (optional but recommended)");
        else
            Debug.Log($"✅ Skip Button assigned: {skipButton.name}");
        
        // Check Return Window
        if (returnToWindow == null)
            Debug.LogWarning("⚠️ Return Window is not assigned - will try to find MainMenuUI");
        else
            Debug.Log($"✅ Return Window assigned: {returnToWindow.name}");
        
        // Check RenderTexture
        if (renderTexture == null)
            Debug.LogWarning("⚠️ RenderTexture not created yet (will be created in Awake)");
        else
            Debug.Log($"✅ RenderTexture exists: {renderTexture.width}x{renderTexture.height}");
        
        Debug.Log("===================================================");
    }
    
    private void OnDestroy()
    {
        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
        }
        
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= OnVideoFinished;
        }
    }
}
