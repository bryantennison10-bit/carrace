using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Clears the EventSystem selection immediately after any mouse click.
///
/// WHY THIS IS NEEDED:
/// Unity's EventSystem keeps the last-clicked UI button "selected/focused".
/// When the player then presses Space (or Enter), Unity treats it as a
/// "Submit" input which re-fires a click on whatever button is selected.
/// This caused mouse-clicked buttons (powerups, Hide UI, etc.) to also
/// activate on Space during gameplay.
///
/// HOW TO USE:
/// Attach this component to any persistent GameObject in EVERY scene that
/// has in-game UI (e.g., attach it to the EventSystem GameObject, or to a
/// HUD/Canvas manager). It will automatically deselect after mouse clicks.
/// </summary>
public class UIDeselectOnMouseClick : MonoBehaviour
{
    private void Update()
    {
        // Any mouse button pressed — immediately clear the focused UI element
        if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
        {
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            {
                GameObject selected = EventSystem.current.currentSelectedGameObject;
                if (selected.GetComponent<InputField>() != null ||
                    selected.GetComponent<TMP_InputField>() != null)
                {
                    return;
                }

                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
