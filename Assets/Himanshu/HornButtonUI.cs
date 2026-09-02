using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// On-screen horn button. Attach to a UI object that also has a
/// <see cref="CustomButton"/> (the same button type the other mobile controls use).
///
/// While the button is held: the player car's <see cref="CarHorn"/> plays the horn
/// sound and lights the brake lights. Releasing the button stops both. The car is
/// never braked — this only drives the horn.
/// </summary>
[RequireComponent (typeof (CustomButton))]
public class HornButtonUI : MonoBehaviour
{
    private CustomButton button;
    private CarHorn currentHorn;

    private void Awake ()
    {
        button = GetComponent<CustomButton> ();
        button.onPointerDown += OnDown;
        button.onPointerUp += OnUp;
    }

    private void OnDestroy ()
    {
        if (button != null)
        {
            button.onPointerDown -= OnDown;
            button.onPointerUp -= OnUp;
        }
    }

    private void OnDown (PointerEventData _)
    {
        // Resolve the player car lazily — it may spawn after this UI exists.
        currentHorn = ResolveHorn ();
        if (currentHorn != null)
            currentHorn.SetHorn (true);
    }

    private void OnUp (PointerEventData _)
    {
        if (currentHorn != null)
        {
            currentHorn.SetHorn (false);
            currentHorn = null;
        }
    }

    private static CarHorn ResolveHorn ()
    {
        // GameController.PlayerCar dereferences GameController.Instance directly,
        // so guard against scenes where no GameController exists yet.
        if (GameController.Instance == null)
            return null;

        CarController playerCar = GameController.PlayerCar;
        if (playerCar == null)
            return null;

        // CarHorn lives on the car root next to CarController; allow children too.
        return playerCar.GetComponent<CarHorn> () ?? playerCar.GetComponentInChildren<CarHorn> ();
    }
}
