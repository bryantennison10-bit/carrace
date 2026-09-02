using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;
using Photon.Pun;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;

/// <summary>
/// Loading screen. Loaded with any loading scene.
/// </summary>
public class LoadingScreenUI :MonoBehaviour
{

	[SerializeField] TextMeshProUGUI LoadedProcentText;
	[SerializeField] Image BackGroundInage;
	[SerializeField] float HideObjectsTime = 0.5f;

	IEnumerator PrepareMemoryForSceneLoad (string sceneName)
	{
		bool heavyOpenWorld = IsHeavyOpenWorldScene (sceneName);
		if (LoadedProcentText != null)
			LoadedProcentText.text = heavyOpenWorld ? "Preparing world..." : "Preparing...";

		// Await the cleanup operation before beginning the next scene load. Calling
		// Resources.UnloadUnusedAssets() without yielding lets the heavy scene start
		// while old menu/garage assets are still resident, which is risky on mobile.
		var unload = Resources.UnloadUnusedAssets ();
		while (!unload.isDone)
			yield return null;

		System.GC.Collect ();

		if (heavyOpenWorld && Application.isMobilePlatform)
		{
			// Keep the India open world inside a mobile-friendly envelope before its
			// textures and renderers activate. These are global quality knobs, so we
			// only clamp them downward for the heavy scene instead of forcing a tier.
			QualitySettings.globalTextureMipmapLimit = Mathf.Max (QualitySettings.globalTextureMipmapLimit, 1);
			QualitySettings.shadowDistance = Mathf.Min (QualitySettings.shadowDistance, 25f);
			QualitySettings.shadowCascades = Mathf.Min (QualitySettings.shadowCascades, 1);
			Application.targetFrameRate = Mathf.Min (GameOptions.GetTargetFrameRate (QualitySettings.GetQualityLevel ()), 45);
		}
	}

	IEnumerator StartSingleSceneLoadAfterCleanup (string sceneName, LoadSceneMode mode)
	{
		yield return PrepareMemoryForSceneLoad (sceneName);

		var asyncOperation = SceneManager.LoadSceneAsync (sceneName, mode);
		asyncOperation.allowSceneActivation = false;
		yield return LoadSceneCoroutine (asyncOperation);
	}

	IEnumerator StartTrackSceneLoadAfterCleanup (string sceneName, string regimeSceneName)
	{
		yield return PrepareMemoryForSceneLoad (sceneName);

		// Downloadable tracks: use Addressables to load (not in Build Settings)
		bool isAddressableTrack = WorldLoading.LoadingTrack != null
			&& WorldLoading.LoadingTrack.IsDownloadable
			&& !string.IsNullOrEmpty(WorldLoading.LoadingTrack.AddressableKey);

		if (isAddressableTrack)
		{
			string addressableKey = WorldLoading.LoadingTrack.AddressableKey;
			System.Action completeAction = () =>
			{
				var regimeOp = SceneManager.LoadSceneAsync(regimeSceneName, LoadSceneMode.Additive);
				regimeOp.allowSceneActivation = false;
				Instance.StartCoroutine(Instance.LoadSceneCoroutine(regimeOp, startProcent: 0.7f, procentMultiplier: 0.3f, needDestroyObject: true));
			};
			yield return LoadSceneAddressablesCoroutine(addressableKey, startProcent: 0, procentMultiplier: 0.7f, needDestroyObject: false, onCompleteAction: completeAction);
		}
		else
		{
			var asyncOperation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
			asyncOperation.allowSceneActivation = false;

			System.Action completeAction = () =>
			{
				asyncOperation = SceneManager.LoadSceneAsync(regimeSceneName, LoadSceneMode.Additive);
				asyncOperation.allowSceneActivation = false;
				Instance.StartCoroutine(Instance.LoadSceneCoroutine(asyncOperation, startProcent: 0.7f, procentMultiplier: 0.3f, needDestroyObject: true));
			};

			yield return LoadSceneCoroutine(asyncOperation, startProcent: 0, procentMultiplier: 0.7f, needDestroyObject: false, onCompleteAction: completeAction);
		}
	}

	IEnumerator LoadSceneCoroutine (AsyncOperation asyncOperation, float startProcent = 0, float procentMultiplier = 1f, bool needDestroyObject = true, System.Action onCompleteAction = null)
	{
		while (!asyncOperation.isDone)
		{
			var procent = startProcent * 100 + Mathf.RoundToInt ((asyncOperation.progress) * 100 * procentMultiplier);
			LoadedProcentText.text = string.Format ("Loading: {0}%", procent);
			if (asyncOperation.progress >= 0.9f)
			{
				asyncOperation.allowSceneActivation = true;
			}
			yield return null;
		}

		if (needDestroyObject)
		{
			//Wait other players (skip in Open World — drop-in / drop-out, no lockstep)
			if (WorldLoading.IsMultiplayer && SceneManager.sceneCount > 1 && PhotonNetwork.CurrentRoom != null && !WorldLoading.IsOpenWorldSession)
			{
				LoadedProcentText.text = "Wait other players...";
				while (PhotonNetwork.CurrentRoom != null && PhotonNetwork.CurrentRoom.Players.Any (p => !p.Value.CustomProperties.ContainsKey(C.IsLoaded) || !(bool)p.Value.CustomProperties[C.IsLoaded]))
				{
					yield return null;
				}
				yield return new WaitForSeconds (B.MultiplayerSettings.WaitOtherPlayersTime);
			}

			IsLoaded = true;

			// Open World MP: the scene is ready but the networked player car still
			// doesn't exist — hold the screen up until it actually spawns.
			yield return WaitForOpenWorldPlayerSpawn ();

			//Hide loading screen animation
			float timer = HideObjectsTime;
			while (timer > 0)
			{
				float newAlpha = timer / HideObjectsTime;
				BackGroundInage.SetAlpha (newAlpha);
				LoadedProcentText.SetAlpha (newAlpha);
				timer -= Time.deltaTime;
				yield return null;
			}

			DriveZoneChatBootstrap.SetInteractionSuspended (false);
			Destroy (gameObject);
			Instance = null;
		}

		onCompleteAction.SafeInvoke ();
	}

	IEnumerator LoadSceneAddressablesCoroutine (string addressableKey, float startProcent = 0, float procentMultiplier = 1f, bool needDestroyObject = true, System.Action onCompleteAction = null)
	{
		Debug.Log($"[LoadingScreen] 🚀 Starting Addressables scene load: '{addressableKey}'");

		AsyncOperationHandle<SceneInstance> handle;
		try
		{
			handle = Addressables.LoadSceneAsync(addressableKey, LoadSceneMode.Single, activateOnLoad: true);
		}
		catch (System.Exception e)
		{
			Debug.LogError($"[LoadingScreen] ❌ LoadSceneAsync threw exception: {e.Message}");
			yield break;
		}

		Debug.Log($"[LoadingScreen] Handle created, waiting for IsDone...");
		int frameCount = 0;
		while (!handle.IsDone)
		{
			frameCount++;
			if (frameCount % 30 == 0) // log every 30 frames
				Debug.Log($"[LoadingScreen] Progress: {handle.PercentComplete * 100f:F1}% Status: {handle.Status}");

			var procent = startProcent * 100 + Mathf.RoundToInt(handle.PercentComplete * 100 * procentMultiplier);
			LoadedProcentText.text = string.Format("Loading: {0}%", (int)procent);
			yield return null;
		}

		Debug.Log($"[LoadingScreen] Handle IsDone. Status: {handle.Status}, Exception: {handle.OperationException?.Message ?? "none"}");

		if (handle.Status != AsyncOperationStatus.Succeeded)
		{
			Debug.LogError($"[LoadingScreen] ❌ Scene load FAILED: {handle.OperationException?.Message}\nInnerException: {handle.OperationException?.InnerException?.Message}");
			yield break;
		}

		Debug.Log($"[LoadingScreen] ✅ Scene loaded successfully! needDestroyObject={needDestroyObject}");

		if (needDestroyObject)
		{
			if (WorldLoading.IsMultiplayer && SceneManager.sceneCount > 1 && PhotonNetwork.CurrentRoom != null && !WorldLoading.IsOpenWorldSession)
			{
				LoadedProcentText.text = "Wait other players...";
				while (PhotonNetwork.CurrentRoom != null && PhotonNetwork.CurrentRoom.Players.Any(p => !p.Value.CustomProperties.ContainsKey(C.IsLoaded) || !(bool)p.Value.CustomProperties[C.IsLoaded]))
				{
					yield return null;
				}
				yield return new WaitForSeconds(B.MultiplayerSettings.WaitOtherPlayersTime);
			}

			IsLoaded = true;

			// Open World MP: the scene is ready but the networked player car still
			// doesn't exist — hold the screen up until it actually spawns.
			yield return WaitForOpenWorldPlayerSpawn ();

			float timer = HideObjectsTime;
			while (timer > 0)
			{
				float newAlpha = timer / HideObjectsTime;
				BackGroundInage.SetAlpha(newAlpha);
				LoadedProcentText.SetAlpha(newAlpha);
				timer -= Time.deltaTime;
				yield return null;
			}

			DriveZoneChatBootstrap.SetInteractionSuspended (false);
			Destroy(gameObject);
			Instance = null;
		}

		Debug.Log($"[LoadingScreen] Invoking onCompleteAction (regime scene load)");
		onCompleteAction.SafeInvoke();
	}

	/// <summary>
	/// Open World multiplayer: by the time the gameplay + regime scenes finish
	/// loading the local player's car still doesn't exist. It's spawned
	/// asynchronously — only after Photon connects, the room is joined, and
	/// PhotonNetwork.Instantiate replicates the car back to us. Keep the loading
	/// screen up until that car actually exists so the player never drops into an
	/// empty world while the connection is still settling.
	///
	/// The timeout stops a failed / blocked Photon connection from hanging the
	/// loading screen forever — after it elapses the screen is dismissed and the
	/// reason is logged (visible in logcat on device).
	/// </summary>
	IEnumerator WaitForOpenWorldPlayerSpawn ()
	{
		if (!WorldLoading.IsMultiplayer || !WorldLoading.IsOpenWorldSession)
			yield break;

		LoadedProcentText.text = "Entering world...";

		const float Timeout = 30f;
		float elapsed = 0f;
		while (GameController.Instance == null || GameController.PlayerCar == null)
		{
			elapsed += Time.unscaledDeltaTime;
			if (elapsed >= Timeout)
			{
				Debug.LogError ($"[LoadingScreen] Open World car not spawned after {Timeout:F0}s " +
					$"(Photon state: {PhotonNetwork.NetworkClientState}, InRoom: {PhotonNetwork.InRoom}). " +
					"Dismissing loading screen — check the Photon connection.");
				break;
			}
			yield return null;
		}
	}

	#region Static region

	public static bool IsLoaded { get; private set; }

	static LoadingScreenUI Instance;

	static string CurrentLevelName;
	static string CurrentRegimeSceneName;

	public static void LoadScene (string sceneName, LoadSceneMode mode = LoadSceneMode.Single)
	{
		if (Instance != null)
		{
			Debug.LogError ("Loading in process!");
			return;
		}

		IsLoaded = false;
		DriveZoneChatBootstrap.SetInteractionSuspended (true);

		Instance = GameObject.Instantiate (B.ResourcesSettings.LoadingScreenUI);
		DontDestroyOnLoad (Instance);

		Instance.StartCoroutine (Instance.StartSingleSceneLoadAfterCleanup (sceneName, mode));
	}

	/// <summary>
	/// One-time bootstrap: subscribe to Android/iOS low-memory warnings so we can
	/// proactively free unused assets before the OS kills the app. Particularly
	/// useful at ~70% scene-activation phase on storage-tight devices where the
	/// OS first sends a low-memory warning and then SIGKILLs if ignored.
	/// </summary>
	[RuntimeInitializeOnLoadMethod (RuntimeInitializeLoadType.BeforeSceneLoad)]
	static void RegisterLowMemoryHandler ()
	{
		Application.lowMemory -= OnLowMemory;
		Application.lowMemory += OnLowMemory;
	}

	static void OnLowMemory ()
	{
		Debug.LogWarning ("[LoadingScreen] OS low-memory warning — releasing unused assets to avoid OOM kill.");
		Resources.UnloadUnusedAssets ();
		System.GC.Collect ();
	}

	public static void LoadScene (string sceneName, string regimeSceneName)
	{
		if (Instance != null)
		{
			Debug.LogError ("Loading in process!");
			return;
		}

		IsLoaded = false;
		DriveZoneChatBootstrap.SetInteractionSuspended (true);

		Instance = GameObject.Instantiate (B.ResourcesSettings.LoadingScreenUI);
		DontDestroyOnLoad (Instance);

		// Apply track-specific loading screen image if available
		var trackImage = WorldLoading.LoadingTrack != null ? WorldLoading.LoadingTrack.LoadingImage : null;
		if (trackImage != null)
			Instance.BackGroundInage.sprite = trackImage;

		CurrentLevelName = sceneName;
		CurrentRegimeSceneName = regimeSceneName;

		Instance.StartCoroutine (Instance.StartTrackSceneLoadAfterCleanup (sceneName, regimeSceneName));
	}

	public static void ReloadCurrentScene ()
	{
		LoadScene (CurrentLevelName, CurrentRegimeSceneName);
	}

	static bool IsHeavyOpenWorldScene (string sceneName)
	{
		if (string.IsNullOrEmpty (sceneName))
			return false;

		string lower = sceneName.ToLowerInvariant ();
		return lower == "india" || lower.Contains ("indiaopenworld") || (WorldLoading.IsOpenWorldSession && lower.Contains ("india"));
	}

	#endregion //Static region
}
