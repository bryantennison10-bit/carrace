#if UNITY_ANDROID
using UnityEngine;
using UnityEngine.Android;

/// <summary>
/// Requests Android runtime permissions (microphone) at app startup so the
/// system dialog appears once — on first launch — rather than mid-gameplay
/// when the player first tries to use voice chat.
///
/// Auto-bootstraps via RuntimeInitializeOnLoadMethod; no scene setup needed.
/// </summary>
public class AndroidPermissionRequester : MonoBehaviour
{
	[RuntimeInitializeOnLoadMethod (RuntimeInitializeLoadType.AfterSceneLoad)]
	static void Bootstrap ()
	{
		// Already granted — nothing to do.
		if (Permission.HasUserAuthorizedPermission (Permission.Microphone))
			return;

		// Spawn a temporary MonoBehaviour so we can defer the dialog to Start(),
		// by which point Unity's activity is fully focused and Android will show
		// the permission dialog correctly.
		var go = new GameObject ("[AndroidPermissionRequester]");
		Object.DontDestroyOnLoad (go);
		go.AddComponent<AndroidPermissionRequester> ();
	}

	void Start ()
	{
		if (!Permission.HasUserAuthorizedPermission (Permission.Microphone))
		{
			Permission.RequestUserPermission (Permission.Microphone);
		}

		// Self-destruct — one-shot, not needed after the dialog fires.
		Destroy (gameObject);
	}
}
#endif
