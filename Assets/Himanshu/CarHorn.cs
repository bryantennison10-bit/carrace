using Photon.Pun;
using UnityEngine;

/// <summary>
/// Plays a horn sound and lights up the brake lights WITHOUT braking the car.
/// Attach this to the car root (same object as <see cref="CarController"/> /
/// <see cref="CarLightController"/>). Drive it from a UI button via
/// <see cref="HornButtonUI"/> by calling <see cref="SetHorn"/>.
///
/// The horn never touches the car physics or input. The only side effects are:
///   1. an AudioSource that plays the horn clip while held, and
///   2. <see cref="CarLightController.ForceBrakeLight"/>, a pure visual override.
/// </summary>
[RequireComponent (typeof (CarLightController))]
public class CarHorn : MonoBehaviour
{
    [Header("Sound")]
    [SerializeField] private AudioClip hornClip;
    [Tooltip("Optional. If left empty an AudioSource is created automatically at runtime.")]
    [SerializeField] private AudioSource hornSource;
    [Range(0f, 1f)]
    [SerializeField] private float volume = 1f;
    [Tooltip("0 = 2D (always audible), 1 = fully 3D positioned.")]
    [Range(0f, 1f)]
    [SerializeField] private float spatialBlend = 0f;

    [Header("Brake Light")]
    [Tooltip("Light the brake lights while the horn is held (no actual braking).")]
    [SerializeField] private bool lightBrakesWithHorn = true;

    [Header("Desktop Input")]
    [Tooltip("Hold this key on Windows/desktop to honk. Ignored on mobile. " +
             "Default G — H is already taken by UI-toggle shortcuts.")]
    [SerializeField] private KeyCode hornKey = KeyCode.G;

    private CarLightController lightController;
    private PhotonView photonView;
    private bool isHonking;
    private bool isPlayerCar;

    private void Awake ()
    {
        lightController = GetComponent<CarLightController> ();
        photonView = GetComponent<PhotonView> ();

        if (hornSource == null)
        {
            hornSource = gameObject.AddComponent<AudioSource> ();
        }

        hornSource.playOnAwake = false;
        hornSource.loop = true;            // hold-to-honk
        hornSource.clip = hornClip;
        hornSource.volume = volume;
        hornSource.spatialBlend = spatialBlend;
    }

    private void Start ()
    {
        // GameController adds UserControl to the player car in its Awake(), which runs
        // before Start(). So by the time Start() fires here, UserControl is already on
        // the player car — not on AI or remote cars.
        isPlayerCar = GetComponent<UserControl> () != null;
    }

    private void Update ()
    {
        if (!CanReceiveLocalHornInput ())
            return;

        // Keyboard horn for Windows/desktop. The on-screen button drives mobile,
        // so skip key polling there (touch is exposed as mouse buttons otherwise).
        if (Application.isMobilePlatform || hornKey == KeyCode.None)
            return;

        if (Input.GetKeyDown (hornKey))
            SetHorn (true);
        else if (Input.GetKeyUp (hornKey))
            SetHorn (false);
    }

    /// <summary>
    /// Start (active = true) or stop (active = false) the horn.
    /// Safe to call repeatedly with the same value.
    /// </summary>
    public void SetHorn (bool active)
    {
        if (!CanReceiveLocalHornInput ())
            return;

        SetHornInternal (active, true);
    }

    private bool CanReceiveLocalHornInput ()
    {
        // Multiplayer: remote cars (not owned by local player) cannot honk locally.
        if (photonView != null && PhotonNetwork.IsConnected && !photonView.IsMine)
            return false;

        // Multiplayer: car without PhotonView should never honk.
        if (WorldLoading.IsMultiplayer && photonView == null)
            return false;

        // Singleplayer: only the player car (which has UserControl) can honk.
        // Without this check every AI car in the scene responds to the same key,
        // which lights up all cars' brake lights simultaneously.
        if (!WorldLoading.IsMultiplayer && !isPlayerCar)
            return false;

        return true;
    }

    private void SetHornInternal (bool active, bool syncNetwork)
    {
        if (active == isHonking)
            return;

        isHonking = active;

        if (active)
        {
            // Respect the game's SFX mute setting, just like GameOptions.PlaySfxOneShot.
            if (!GameOptions.SfxIsMute && hornSource != null && hornClip != null)
            {
                hornSource.Play ();
            }

            if (lightBrakesWithHorn && lightController != null)
            {
                lightController.ForceBrakeLight = true;
            }
        }
        else
        {
            if (hornSource != null && hornSource.isPlaying)
            {
                hornSource.Stop ();
            }

            if (lightController != null)
            {
                lightController.ForceBrakeLight = false;
            }
        }

        if (syncNetwork && photonView != null && PhotonNetwork.IsConnected && photonView.IsMine)
        {
            photonView.RPC (nameof (RPCSetHorn), RpcTarget.Others, active);
        }
    }

    [PunRPC]
    private void RPCSetHorn (bool active)
    {
        SetHornInternal (active, false);
    }

    // Convenience hooks if you'd rather wire Button OnClick / EventTrigger directly.
    public void HornDown () => SetHorn (true);
    public void HornUp () => SetHorn (false);

    private void OnDisable ()
    {
        // Make sure we never leave the horn ringing or the brake light stuck on.
        bool shouldSyncStop = photonView != null && PhotonNetwork.IsConnected && photonView.IsMine;
        SetHornInternal (false, shouldSyncStop);
    }
}
