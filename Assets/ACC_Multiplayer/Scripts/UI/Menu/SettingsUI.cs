using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.PostProcessing;


/// <summary>
/// Settings window. TODO Add window for others platforms.
/// </summary>
public class SettingsUI :WindowWithShowHideAnimators
{
	[Header("Main Menu Control")]
	[Tooltip("Main menu window to disable when settings opens")]
	[SerializeField] GameObject mainMenuWindow;
	
	[Tooltip("Buttons to disable when settings opens (fallback if mainMenuWindow not assigned)")]
	[SerializeField] Button[] mainMenuButtons;
	
	private CanvasGroup mainMenuCanvasGroup;
	private bool wasMainMenuInteractable = true;

	[Header("Control Panel GameObjects")]
	[Tooltip("Controls panel shown on mobile devices")]
	[SerializeField] GameObject mobileControlsPanel;

	[Tooltip("Controls panel shown on PC when a controller is connected")]
	[SerializeField] GameObject controllerControlsPanel;

	[Tooltip("Controls panel shown on PC when no controller is connected (keyboard)")]
	[SerializeField] GameObject keyboardControlsPanel;

	[SerializeField] AudioClip ClickClip;

	[SerializeField] TMP_Dropdown QualityDropDown;

	[SerializeField] Button ArrowsControlButton;
	[SerializeField] Button SteerWheelControlButton;
	[SerializeField] Button AccelerometrControlButton;

	[SerializeField] Toggle MuteSoundToogle;
	[SerializeField] Toggle SfxSoundToogle;
	[SerializeField] Toggle EnableAiToogle;

	[SerializeField] Button ChangeNickNameButton;

	// Post-process references (auto-found)
	private PostProcessVolume postProcessVolume;
	private Bloom bloom;
	private MotionBlur motionBlur;
	private ChromaticAberration chromaticAberration;
	private Vignette vignette;
	private ColorGrading colorGrading;

	void Start ()
	{
		// Find post-process volume for direct control
		FindPostProcessEffects();
		
		StartQualityDropDown ();
		StartControlButtons ();
		StartSoundSettings ();
		StartOther ();
		UpdateControlPanelVisibility();
		
		// Get or create CanvasGroup for main menu
		if (mainMenuWindow != null)
		{
			mainMenuCanvasGroup = mainMenuWindow.GetComponent<CanvasGroup>();
			if (mainMenuCanvasGroup == null)
			{
				mainMenuCanvasGroup = mainMenuWindow.AddComponent<CanvasGroup>();
			}
		}
	}

	void FindPostProcessEffects()
	{
		postProcessVolume = FindObjectOfType<PostProcessVolume>();
		
		if (postProcessVolume != null && postProcessVolume.profile != null)
		{
			postProcessVolume.profile.TryGetSettings(out bloom);
			postProcessVolume.profile.TryGetSettings(out motionBlur);
			postProcessVolume.profile.TryGetSettings(out chromaticAberration);
			postProcessVolume.profile.TryGetSettings(out vignette);
			postProcessVolume.profile.TryGetSettings(out colorGrading);
			Debug.Log("[SettingsUI] Post-process effects found and ready");
		}
		else
		{
			Debug.LogWarning("[SettingsUI] PostProcessVolume not found - quality changes won't affect post-process");
		}
	}

	// Throttle controller-detect to ~2 Hz instead of every frame — Input.GetJoystickNames()
	// allocates a string[] on every call, was hot allocator in PC settings menu.
	private float _nextJoystickPollTime;

	// Tracks the runtime-spawned "Dropdown List" so we can force its height once when it appears.
	private Transform _qualityDropdownListGO;

	void Update()
	{
		if (!Application.isMobilePlatform && Time.unscaledTime >= _nextJoystickPollTime)
		{
			_nextJoystickPollTime = Time.unscaledTime + 0.5f;
			UpdateControlPanelVisibility();
		}

		// Force the spawned dropdown list height to 350 the moment it appears.
		// TMP_Dropdown auto-calculates a height from item count × item template height
		// which can come out smaller than what we want — this overrides it.
		if (QualityDropDown != null)
		{
			Transform listGO = QualityDropDown.transform.Find("Dropdown List");
			if (listGO != null && listGO != _qualityDropdownListGO)
			{
				_qualityDropdownListGO = listGO;
				RectTransform listRT = listGO as RectTransform;
				if (listRT != null)
					listRT.sizeDelta = new Vector2(listRT.sizeDelta.x, 350f);
			}
			else if (listGO == null)
			{
				_qualityDropdownListGO = null;
			}
		}
	}

	void UpdateControlPanelVisibility()
	{
		if (Application.isMobilePlatform)
		{
			// Mobile: show mobile panel only
			SetPanelActive(mobileControlsPanel,     true);
			SetPanelActive(controllerControlsPanel, false);
			SetPanelActive(keyboardControlsPanel,   false);
		}
		else
		{
			// PC: detect gamepad via legacy Input (same approach as ControlUI)
			string[] joysticks = Input.GetJoystickNames();
			bool controllerConnected = joysticks.Length > 0 && !string.IsNullOrEmpty(joysticks[0]);
			SetPanelActive(mobileControlsPanel,     false);
			SetPanelActive(controllerControlsPanel, controllerConnected);
			SetPanelActive(keyboardControlsPanel,   !controllerConnected);
		}
	}

	void SetPanelActive(GameObject panel, bool active)
	{
		if (panel != null && panel.activeSelf != active)
			panel.SetActive(active);
	}
	
	public override void Open()
	{
		// Disable main menu interaction
		DisableMainMenu();
		
		// Call base to do the normal opening animation
		base.Open();
		
		// Clear EventSystem selection to prevent main menu buttons from responding
		if (EventSystem.current != null)
		{
			EventSystem.current.SetSelectedGameObject(null);
		}
		
		Debug.Log("[SettingsUI] Opened - main menu disabled");
	}
	
	public override void Close()
	{
		// Re-enable main menu interaction
		EnableMainMenu();
		
		// Call base to do the normal closing animation
		base.Close();
		
		Debug.Log("[SettingsUI] Closed - main menu re-enabled");
	}
	
	private void DisableMainMenu()
	{
		// Disable using CanvasGroup (cleanest approach)
		if (mainMenuCanvasGroup != null)
		{
			wasMainMenuInteractable = mainMenuCanvasGroup.interactable;
			mainMenuCanvasGroup.interactable = false;
			mainMenuCanvasGroup.blocksRaycasts = false;
			Debug.Log("[SettingsUI] Main menu CanvasGroup disabled");
		}
		// Fallback: disable individual buttons
		else if (mainMenuButtons != null && mainMenuButtons.Length > 0)
		{
			foreach (var btn in mainMenuButtons)
			{
				if (btn != null)
				{
					btn.interactable = false;
				}
			}
			Debug.Log($"[SettingsUI] Disabled {mainMenuButtons.Length} main menu buttons");
		}
		else
		{
			Debug.LogWarning("[SettingsUI] No main menu reference assigned - buttons may still be interactable");
		}
	}
	
	private void EnableMainMenu()
	{
		// Re-enable using CanvasGroup
		if (mainMenuCanvasGroup != null)
		{
			mainMenuCanvasGroup.interactable = wasMainMenuInteractable;
			mainMenuCanvasGroup.blocksRaycasts = true;
			Debug.Log("[SettingsUI] Main menu CanvasGroup re-enabled");
		}
		// Fallback: re-enable individual buttons
		else if (mainMenuButtons != null && mainMenuButtons.Length > 0)
		{
			foreach (var btn in mainMenuButtons)
			{
				if (btn != null)
				{
					btn.interactable = true;
				}
			}
			Debug.Log($"[SettingsUI] Re-enabled {mainMenuButtons.Length} main menu buttons");
		}
	}

	#region Quality

	void StartQualityDropDown ()
	{
		var options = new List<TMP_Dropdown.OptionData> ();

		// Use Unity's quality settings names (Medium, High, Ultra etc.)
		string[] qualityNames = QualitySettings.names;
		for (int i = 0; i < qualityNames.Length; i++)
		{
			options.Add(new TMP_Dropdown.OptionData(qualityNames[i]));
		}

		QualityDropDown.ClearOptions ();
		QualityDropDown.AddOptions (options);

		// Force dropdown popup on top + tall enough to show every option.
		// Without this, only the currently-selected option was visible (clipped/hidden).
		EnsureDropdownTemplateOnTop(QualityDropDown);

		// Single canonical accessor — handles legacy "QualityLevel" key migration too.
		int currentQuality = QualitySettingsManager.GetCurrentQualityLevel();
		
		// Clamp to valid dropdown range. After the 4-tier → 3-tier collapse, an existing user
		// who had Ultra at old index 3 would otherwise reset to Low — clamp to top instead.
		if (currentQuality >= options.Count)
			currentQuality = options.Count - 1;
		if (currentQuality < 0)
			currentQuality = 0;
			
		QualityDropDown.value = currentQuality;
		
		// Apply current settings on start
		SetQuality(currentQuality);

		QualityDropDown.onValueChanged.RemoveAllListeners ();
		QualityDropDown.onValueChanged.AddListener (SetQuality);
		QualityDropDown.onValueChanged.AddListener ((value) => { SoundControllerInUI.PlayAudioClip (ClickClip); });
	}

	void SetQuality (int newValue)
	{
		// Single entry point: GameOptions handles PlayerPrefs (both keys), QualitySettings,
		// targetFrameRate, QualitySettingsManager, and all events.
		GameOptions.CurrentQuality = newValue;
	}

	/// <summary>
	/// Configures the dropdown's options Template completely at runtime — no Inspector edits needed.
	///   • Adds Canvas (overrideSorting=true, sortingOrder=30000) so the popup renders on top
	///     of every panel including Settings BG / Sound panel mask.
	///   • Adds GraphicRaycaster so clicks on options still register.
	///   • Anchors the template at the dropdown row's bottom edge (stretch X) with top pivot,
	///     so the popup always grows DOWNWARD predictably.
	///   • Sets a generous height that fits 3 options.
	///   • Makes the Item template short enough that all 3 options always fit visibly.
	///   • Enables Vertical scrolling on the ScrollRect so any future overflow scrolls instead
	///     of getting clipped.
	/// </summary>
	static void EnsureDropdownTemplateOnTop(TMP_Dropdown dropdown)
	{
		if (dropdown == null || dropdown.template == null) return;

		var templateGO = dropdown.template.gameObject;

		// ── 1. Canvas + sort order (stays above any panel/mask) ──────────────
		var canvas = templateGO.GetComponent<Canvas>();
		if (canvas == null)
			canvas = templateGO.AddComponent<Canvas>();
		canvas.overrideSorting = true;
		canvas.sortingOrder    = 30000;

		if (templateGO.GetComponent<GraphicRaycaster>() == null)
			templateGO.AddComponent<GraphicRaycaster>();

		// ── 2. Template RectTransform — anchor at bottom-stretch, pivot top ──
		// Pos Y = +100 lifts the whole popup up so it overlaps the dropdown row itself
		// instead of spilling into the MUTE MUSIC / SFX rows below.
		var templateRT = (RectTransform)templateGO.transform;
		templateRT.anchorMin       = new Vector2(0f, 0f);
		templateRT.anchorMax       = new Vector2(1f, 0f);
		templateRT.pivot           = new Vector2(0.5f, 1f);
		templateRT.anchoredPosition = new Vector2(0f, 100f);
		// 3 items × 80px + chrome — proper button-sized rows, not cramped.
		templateRT.sizeDelta       = new Vector2(0f, 350f);

		// ── 3. Item height — full button size so options aren't squished ────
		var itemRT = templateGO.transform.Find("Viewport/Content/Item") as RectTransform;
		if (itemRT != null)
		{
			itemRT.sizeDelta = new Vector2(itemRT.sizeDelta.x, 80f);
			var itemLE = itemRT.GetComponent<LayoutElement>();
			if (itemLE != null)
			{
				itemLE.minHeight       = 80f;
				itemLE.preferredHeight = 80f;
			}
		}

		// ── 4. Enable Vertical scrolling on the ScrollRect ──────────────────
		var scrollRect = templateGO.GetComponent<ScrollRect>();
		if (scrollRect != null)
		{
			scrollRect.vertical   = true;
			scrollRect.horizontal = false;
		}
	}

	#endregion //Quality

	#region Control

	public static event System.Action OnControlChanged;

	void StartControlButtons ()
	{
		ArrowsControlButton.onClick.AddListener (OnArrowsControl);
		SteerWheelControlButton.onClick.AddListener (OnSteerWheelControl);
		AccelerometrControlButton.onClick.AddListener (OnAccelerometrControl);
		UpdateButtons ();
	}

	void UpdateButtons ()
	{
		ArrowsControlButton.interactable = GameOptions.CurrentControl != ControlType.Arrows;
		SteerWheelControlButton.interactable = GameOptions.CurrentControl != ControlType.SteerWheel;
		AccelerometrControlButton.interactable = GameOptions.CurrentControl != ControlType.Accelerometr;
	}

	void OnArrowsControl ()
	{
		GameOptions.CurrentControl = ControlType.Arrows;
		UpdateButtons ();
	}

	void OnSteerWheelControl ()
	{
		GameOptions.CurrentControl = ControlType.SteerWheel;
		UpdateButtons ();
	}

	void OnAccelerometrControl ()
	{
		GameOptions.CurrentControl = ControlType.Accelerometr;
		UpdateButtons ();
	}

	#endregion //Control

	#region Sound

	void StartSoundSettings ()
	{
		if (MuteSoundToogle != null)
		{
			MuteSoundToogle.isOn = GameOptions.MusicIsMute;
			MuteSoundToogle.onValueChanged.RemoveAllListeners ();
			MuteSoundToogle.onValueChanged.AddListener (OnChangeMute);
			MuteSoundToogle.onValueChanged.AddListener ((value) => { SoundControllerInUI.PlayAudioClip (ClickClip); });
		}

		if (SfxSoundToogle == null)
		{
			SfxSoundToogle = FindSfxToggle ();
		}

		if (SfxSoundToogle != null)
		{
			SfxSoundToogle.isOn = GameOptions.SfxIsMute;
			SfxSoundToogle.onValueChanged.RemoveAllListeners ();
			SfxSoundToogle.onValueChanged.AddListener (OnChangeSfx);
			SfxSoundToogle.onValueChanged.AddListener ((value) => { SoundControllerInUI.PlayAudioClip (ClickClip); });
		}
		
		// Ensure audio mixer is in correct state on start
		GameOptions.UpdateAudioMixer();
	}

	void OnChangeMute (bool value)
	{
		GameOptions.MusicIsMute = value;
		// Explicitly ensure audio mixer is updated
		GameOptions.UpdateAudioMixer();
		Debug.Log($"Music Mute Changed: {value}");
	}

	void OnChangeSfx (bool value)
	{
		GameOptions.SfxIsMute = value;
		GameOptions.UpdateAudioMixer();
		Debug.Log($"SFX Mute Changed: {value}");
	}

	Toggle FindSfxToggle ()
	{
		var toggles = GetComponentsInChildren<Toggle> (true);
		foreach (var toggle in toggles)
		{
			if (toggle != null &&
				toggle != MuteSoundToogle &&
				toggle.gameObject.name.IndexOf ("sfx", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return toggle;
			}
		}

		return null;
	}

	#endregion //Sound

	#region Other

	void StartOther ()
	{
		if (EnableAiToogle)
		{
			EnableAiToogle.isOn = GameOptions.EnableAI;
			EnableAiToogle.onValueChanged.RemoveAllListeners ();
			EnableAiToogle.onValueChanged.AddListener(OnChangeAI);
		}

		if (ChangeNickNameButton != null && ChangeNickName.Instance != null)
		{
			ChangeNickNameButton.onClick.AddListener (ChangeNickName.Instance.Show);
		}
	}

	void OnChangeAI (bool value)
	{
		GameOptions.EnableAI = value;
	}

	#endregion //Other
}
