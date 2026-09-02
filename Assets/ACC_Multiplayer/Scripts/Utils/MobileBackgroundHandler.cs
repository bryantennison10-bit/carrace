using UnityEngine;
using Photon.Pun;

/// <summary>
/// Stops the phone from cooking when the player minimises the game.
///
/// Default Unity behaviour on Android is to keep rendering at the configured
/// targetFrameRate and keep mixing audio even when the activity is in the
/// background — which heats the device for no reason.
///
/// This handler hooks Unity's OnApplicationPause / OnApplicationFocus and:
///   - drops targetFrameRate to 1 (render almost stopped → GPU idle)
///   - pauses the AudioListener (DSP CPU → 0)
///   - in single-player: also freezes Time.timeScale (Update / FixedUpdate idle)
///   - in Photon multiplayer (InRoom): leaves timeScale alone so the network
///     keeps ticking and the room session does not get the client kicked
///
/// Auto-bootstraps via RuntimeInitializeOnLoadMethod — no GameObject to wire up.
/// </summary>
public class MobileBackgroundHandler : MonoBehaviour
{
    private static MobileBackgroundHandler _instance;

    // Pre-pause snapshot — restored on resume.
    private float _savedTimeScale = 1f;
    private int   _savedTargetFrameRate;
    private bool  _wasMultiplayer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
#if UNITY_ANDROID || UNITY_IOS
        if (_instance != null) return;

        GameObject go = new GameObject("[MobileBackgroundHandler]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<MobileBackgroundHandler>();
#endif
    }

    private void OnApplicationPause(bool isPaused)
    {
#if UNITY_ANDROID || UNITY_IOS
        if (isPaused) EnterBackground();
        else          ExitBackground();
#endif
    }

    private void OnApplicationFocus(bool hasFocus)
    {
#if UNITY_ANDROID || UNITY_IOS
        // Same treatment as pause — covers notification-shade pull-down and split-screen
        // cases where OnApplicationPause does not fire but the app is no longer visible.
        if (!hasFocus) EnterBackground();
        else           ExitBackground();
#endif
    }

    private void EnterBackground()
    {
        // Snapshot (only if we're not already in background — avoid double-snapshot
        // when pause+focus both fire on the same minimise).
        if (Time.timeScale != 0f)
            _savedTimeScale = Time.timeScale;
        _savedTargetFrameRate = Application.targetFrameRate;
        _wasMultiplayer       = IsInMultiplayerRoom();

        // 1 FPS is enough to keep Unity's main loop alive without burning the GPU.
        Application.targetFrameRate = 1;
        AudioListener.pause         = true;

        // Solo / menu only — multiplayer must keep its network tick ticking.
        if (!_wasMultiplayer)
            Time.timeScale = 0f;
    }

    private void ExitBackground()
    {
        // Restore FPS via GameOptions so the quality-tier cap is honoured.
        int quality = PlayerPrefs.GetInt("Quality", 1);
        Application.targetFrameRate = GameOptions.GetTargetFrameRate(quality);

        AudioListener.pause = false;

        if (!_wasMultiplayer && Time.timeScale == 0f)
            Time.timeScale = _savedTimeScale > 0f ? _savedTimeScale : 1f;
    }

    private static bool IsInMultiplayerRoom()
    {
        // Photon is the only network layer in this project. PUN throws if accessed
        // before connect, so guard with IsConnected first.
        return PhotonNetwork.IsConnected && PhotonNetwork.InRoom;
    }
}
