using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-shot signal: "user is mid-open-world and just hit Change Car — when main
/// menu loads, jump straight to SelectCarMenu and re-enter the same open world
/// after they confirm."
///
/// Why the one-frame defer: WindowsController.Start() runs AFTER sceneLoaded
/// and calls MainWindow.Open(), which would re-show the main menu on top of any
/// window we opened during sceneLoaded. So we wait one frame — Start phase
/// completes, MainWindow is showing, then OpenWindow(SelectCarMenu) cleanly
/// transitions and FooterTabManager hides the career tab panels.
/// </summary>
public static class OpenWorldReturnState
{
	public static bool IsPending;
	public static bool IsMultiplayer;

	// True from the moment the player taps "Change Car" inside Open World pause
	// until they confirm a car (which loads back into Open World) — while this
	// flag is set, ESC and back/home navigation are suppressed so the only way
	// out of SelectCarMenu is to pick a car and return to Open World.
	public static bool IsCarSelectActive;

	[RuntimeInitializeOnLoadMethod (RuntimeInitializeLoadType.BeforeSceneLoad)]
	static void Hook ()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		SceneManager.sceneLoaded += OnSceneLoaded;
	}

	static void OnSceneLoaded (Scene scene, LoadSceneMode mode)
	{
		if (!IsPending) return;
		if (scene.name != B.GameSettings.MainMenuSceneName) return;
		IsPending = false;

		var runner = new GameObject ("OpenWorldReturnRunner").AddComponent<DeferredRunner> ();
		Object.DontDestroyOnLoad (runner.gameObject);
		runner.StartCoroutine (TriggerNextFrame (runner));
	}

	static IEnumerator TriggerNextFrame (DeferredRunner runner)
	{
		yield return null;          // let WindowsController.Start run (opens MainWindow)
		yield return null;          // safety: let any deferred init settle

		var buttons = Object.FindObjectsOfType<OpenWorldButton> (true);
		foreach (var btn in buttons)
		{
			if (IsMultiplayer && btn.IsMultiplayer)
			{
				btn.LoadMultiplayerFromReturn ();
				IsMultiplayer = false;
				Object.Destroy (runner.gameObject);
				yield break;
			}

			if (!IsMultiplayer && btn.IsSingleplayer)
			{
				btn.LoadSingleplayer ();
				Object.Destroy (runner.gameObject);
				yield break;
			}
		}
		Debug.LogWarning ("[OpenWorldReturnState] No matching OpenWorldButton found in main menu scene.");
		IsMultiplayer = false;
		Object.Destroy (runner.gameObject);
	}

	class DeferredRunner :MonoBehaviour { }
}
