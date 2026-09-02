using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using GameBalance;

/// <summary>
/// Open World entry button for the main menu.
/// Two modes — pick per button in Inspector:
///   Singleplayer: builds a runtime TrackPreset, loads the scene directly,
///                 skips Select Track + Select Car + 3-2-1 countdown.
///   Multiplayer:  opens the existing Multiplayer Window (LobbyManager) with
///                 the Open World TrackPreset pre-selected; lobby flow handles
///                 room create/join; race start skips the 3-2-1 countdown.
///
/// Setup per button (Inspector):
///   1. Add Component -> Open World Button
///   2. Open World Btn -> auto-fills via Reset
///   3. Mode -> Singleplayer or Multiplayer
///
///   Singleplayer mode requires:
///     - Open World Scene Name (default "Open World"; must be in Build Settings)
///     - Regime (RegimeSettings asset, e.g. RaceRegimeSettings; needs at least
///       one CarPreset in AvailableCars)
///
///   Multiplayer mode requires:
///     - Multiplayer Window (drag the same Window the existing MULTIPLAYER button opens)
///     - Open World Track (real TrackPreset asset, also added to GameSettings.Tracks
///       so InRoomUI can find it by name)
/// </summary>
[RequireComponent(typeof(Button))]
public class OpenWorldButton : MonoBehaviour
{
	public enum Mode { Singleplayer, Multiplayer }

	[Header("Common")]
	[SerializeField] Button OpenWorldBtn;
	[SerializeField] Mode mode = Mode.Singleplayer;

	[Header("Singleplayer mode")]
	[SerializeField] string OpenWorldSceneName = "Open World";
	[SerializeField] RegimeSettings Regime;
	[Tooltip("Drag the same SelectCarMenu Window the regular PLAY flow uses.")]
	[SerializeField] Window SelectCarMenuWindow;

	[Header("Multiplayer mode")]
	[Tooltip("Open World TrackPreset asset. Must also be added to GameSettings.Tracks.")]
	[SerializeField] TrackPreset OpenWorldTrack;

	[Header("Addressables download (Singleplayer)")]
	[Tooltip("Addressable key for the Open World scene. Leave empty to skip the download flow and load the scene directly via SceneManager. Default matches the address in Assets/AddressableAssetsData/AssetGroups/Open World.asset.")]
	[SerializeField] string OpenWorldAddressableKey = "Assets/ACC_Multiplayer/Scenes/India.unity";
	[Tooltip("Optional: explicit panel reference. Falls back to OpenWorldDownloadPanel.Instance if left empty.")]
	[SerializeField] OpenWorldDownloadPanel DownloadPanel;

	void Reset ()
	{
		OpenWorldBtn = GetComponent<Button> ();
	}

	void Start ()
	{
		if (OpenWorldBtn == null) OpenWorldBtn = GetComponent<Button> ();
		if (OpenWorldBtn != null)
		{
			OpenWorldBtn.onClick.AddListener (OnClick);
		}
		// Note: the "Change Car" auto-resume is driven by OpenWorldReturnState's
		// sceneLoaded hook so it works even if this button's parent window is
		// inactive at scene load.
	}

	public bool IsSingleplayer { get { return mode == Mode.Singleplayer; } }
	public bool IsMultiplayer { get { return mode == Mode.Multiplayer; } }

	void OnClick ()
	{
		if (mode == Mode.Singleplayer) LoadSingleplayer ();
		else LoadMultiplayer ();
	}

	#region Singleplayer

	public void LoadSingleplayer ()
	{
		if (string.IsNullOrEmpty (OpenWorldSceneName))
		{
			Debug.LogError ("[OpenWorld/SP] Scene name is empty.");
			return;
		}
		if (Regime == null)
		{
			Debug.LogError ("[OpenWorld/SP] Regime not assigned.");
			return;
		}

		var cars = Regime.AvailableCars;
		if (cars == null || cars.Count == 0)
		{
			Debug.LogError ("[OpenWorld/SP] Regime has no AvailableCars.");
			return;
		}

		if (SelectCarMenuWindow == null)
		{
			Debug.LogError ("[OpenWorld/SP] SelectCarMenuWindow not assigned.");
			return;
		}

		var preset = BuildRuntimeTrackPreset ();
		if (preset == null) return;

		WorldLoading.IsMultiplayer = false;
		WorldLoading.LoadingTrack = preset;

		// Route through SelectCarMenu so the player picks a car. OnSelectCarAction
		// fires when they confirm — it sets the car, the SkipCountdown flag, and
		// loads the scene. SelectCarMenuUI.OnSelect already writes WorldLoading.PlayerCar.
		var menuUI = SelectCarMenuWindow.GetComponent<SelectCarMenuUI> ();
		if (menuUI == null)
		{
			Debug.LogError ("[OpenWorld/SP] SelectCarMenuWindow has no SelectCarMenuUI component.");
			return;
		}

		// preset.SceneName is the addressable key when downloads are enabled, else
		// the build-settings name. LoadingScreenUI.LoadScene routes accordingly.
		string sceneName = preset.SceneName;
		string regimeSceneName = Regime.RegimeSceneName;
		menuUI.OnSelectCarAction = (car) =>
		{
			WorldLoading.SkipCountdown = true;
			OpenWorldReturnState.IsCarSelectActive = false;
			LoadingScreenUI.LoadScene (sceneName, regimeSceneName);
			menuUI.OnSelectCarAction = null;   // one-shot — don't leak into next car-selection
		};

		// Gate the SelectCarMenu opening behind the download check. If the asset
		// is already cached the panel skips itself and onReady fires synchronously
		// — UX is identical to before. First-time players see the panel.
		GateOnDownload (OpenWorldAddressableKey, () =>
		{
			menuUI.IsOpenWorldFlow = true;
			WindowsController.Instance.OpenWindow (SelectCarMenuWindow);
		});
	}

	/// <summary>
	/// Runs <paramref name="onReady"/> once the addressable for <paramref name="key"/>
	/// is downloaded. Empty key or no panel reference falls through immediately.
	/// </summary>
	void GateOnDownload (string key, System.Action onReady)
	{
		if (string.IsNullOrEmpty (key))
		{
			onReady?.Invoke ();
			return;
		}

		var panel = DownloadPanel != null ? DownloadPanel : OpenWorldDownloadPanel.Instance;
		if (panel == null)
		{
			Debug.LogWarning ("[OpenWorld] No OpenWorldDownloadPanel in scene — proceeding without download gate.");
			onReady?.Invoke ();
			return;
		}

		panel.RequestDownload (key, onReady);
	}

	TrackPreset BuildRuntimeTrackPreset ()
	{
		var preset = ScriptableObject.CreateInstance<TrackPreset> ();
		if (preset == null) return null;
		preset.name = "OpenWorld_Runtime";

		bool useAddressables = !string.IsNullOrEmpty (OpenWorldAddressableKey);
		// When the scene is delivered via Addressables, the "scene name" passed to
		// LoadingScreenUI is the addressable key — that's what Addressables.LoadSceneAsync
		// resolves. The Build-Settings-style name is irrelevant in that path.
		string sceneName = useAddressables ? OpenWorldAddressableKey : OpenWorldSceneName;

		SetPrivateField (preset, "m_TrackName", "Open World");
		SetPrivateField (preset, "m_SceneName", sceneName);
		SetPrivateField (preset, "m_LapsCount", 99);
		SetPrivateField (preset, "m_AIsCount", 0);
		SetPrivateField (preset, "m_RegimeSettings", Regime);
		SetPrivateField (preset, "m_MoneyForFirstPlace", 0f);
		SetPrivateField (preset, "m_IsDownloadable", useAddressables);
		SetPrivateField (preset, "m_AddressableKey", useAddressables ? OpenWorldAddressableKey : "");
		SetPrivateField (preset, "Unlock", LockedContent.UnlockType.Unlocked);

		return preset;
	}

	static void SetPrivateField (object obj, string fieldName, object value)
	{
		var t = obj.GetType ();
		while (t != null)
		{
			var f = t.GetField (fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
			if (f != null) { f.SetValue (obj, value); return; }
			t = t.BaseType;
		}
		Debug.LogWarning ("[OpenWorld] Field not found: " + fieldName);
	}

	#endregion

	#region Multiplayer

	void LoadMultiplayer ()
	{
		if (OpenWorldTrack == null)
		{
			Debug.LogError ("[OpenWorld/MP] OpenWorldTrack (TrackPreset asset) not assigned. Must be in GameSettings.Tracks too.");
			return;
		}

		var regime = OpenWorldTrack.RegimeSettings;
		if (regime == null || regime.AvailableCars == null || regime.AvailableCars.Count == 0)
		{
			Debug.LogError ("[OpenWorld/MP] OpenWorldTrack regime has no AvailableCars.");
			return;
		}

		if (SelectCarMenuWindow == null)
		{
			var selectCarMenu = FindObjectOfType<SelectCarMenuUI> (true);
			if (selectCarMenu != null)
			{
				SelectCarMenuWindow = selectCarMenu;
			}
		}

		if (SelectCarMenuWindow == null)
		{
			Debug.LogWarning ("[OpenWorld/MP] SelectCarMenuWindow not assigned. Loading with current/default car.");
			if (WorldLoading.PlayerCar == null)
			{
				WorldLoading.PlayerCar = regime.AvailableCars[0];
			}
			OpenWorldMpConnector.Begin (OpenWorldTrack);
			return;
		}

		var menuUI = SelectCarMenuWindow.GetComponent<SelectCarMenuUI> ();
		if (menuUI == null)
		{
			Debug.LogError ("[OpenWorld/MP] SelectCarMenuWindow has no SelectCarMenuUI component.");
			return;
		}

		WorldLoading.IsMultiplayer = true;
		WorldLoading.LoadingTrack = OpenWorldTrack;

		menuUI.OnSelectCarAction = (car) =>
		{
			WorldLoading.PlayerCar = car;
			OpenWorldReturnState.IsCarSelectActive = false;
			OpenWorldMpConnector.Begin (OpenWorldTrack);
			menuUI.OnSelectCarAction = null;
		};

		// Same download gate as singleplayer — uses the asset's AddressableKey if
		// the MP TrackPreset is configured for downloads. If empty, falls through.
		string mpKey = OpenWorldTrack.IsDownloadable ? OpenWorldTrack.AddressableKey : null;
		GateOnDownload (mpKey, () =>
		{
			menuUI.IsOpenWorldFlow = true;
			WindowsController.Instance.OpenWindow (SelectCarMenuWindow);
		});
	}

	public void LoadMultiplayerFromReturn ()
	{
		LoadMultiplayer ();
	}

	#endregion
}
