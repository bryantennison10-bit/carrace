using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections;

/// <summary>
/// Automatic controller navigation for menus
/// Automatically selects first button when window opens
/// Ensures controller can navigate all menus
/// </summary>
public class ControllerMenuNavigation : MonoBehaviour
{
    [Header("Auto-Select Settings")]
    [SerializeField] private Selectable firstSelected; // First button to auto-select
    [SerializeField] private bool autoSelectOnEnable = true;
    [SerializeField] private float selectDelay = 0.1f; // Small delay for reliable selection
    
    [Header("Debug")]
    [SerializeField] private bool showDebugLogs = false;
    
    private EventSystem eventSystem;
    private bool hasSelectedThisFrame = false;

    private void Awake()
    {
        eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            Debug.LogError("[ControllerMenuNavigation] No EventSystem found in scene!");
        }
    }

    private void OnEnable()
    {
        if (autoSelectOnEnable)
        {
            StartCoroutine(SelectFirstButtonDelayed());
        }
    }

    private IEnumerator SelectFirstButtonDelayed()
    {
        // Wait a frame for UI to fully activate
        yield return new WaitForSeconds(selectDelay);
        
        SelectFirstButton();
    }

    public void SelectFirstButton()
    {
        // Only auto-select if controller is connected on desktop platform
        if (!CrossPlatformInput.ShouldUseControllerUI())
        {
            if (showDebugLogs)
            {
                Debug.Log("[ControllerNav] Controller not connected or not on desktop platform, skipping auto-select");
            }
            return;
        }
        
        if (eventSystem == null)
        {
            eventSystem = EventSystem.current;
            if (eventSystem == null) return;
        }

        // Find first button if not assigned
        if (firstSelected == null)
        {
            firstSelected = FindFirstInteractableButton();
        }

        if (firstSelected != null && firstSelected.interactable)
        {
            eventSystem.SetSelectedGameObject(firstSelected.gameObject);
            hasSelectedThisFrame = true;
            
            if (showDebugLogs)
            {
                Debug.Log($"[ControllerNav] Selected: {firstSelected.name}");
            }
        }
        else if (showDebugLogs)
        {
            Debug.LogWarning("[ControllerNav] No interactable button found to select!");
        }
    }

    private void Update()
    {
        // Only process controller input if controller is connected on desktop platform
        if (!CrossPlatformInput.ShouldUseControllerUI())
        {
            // Clear selected object if controller disconnects
            if (eventSystem != null && eventSystem.currentSelectedGameObject != null)
            {
                eventSystem.SetSelectedGameObject(null);
            }
            return;
        }
        
        // If no button is selected and user presses controller button, auto-select first
        if (eventSystem != null && eventSystem.currentSelectedGameObject == null)
        {
            // Detect any controller input
            if (IsAnyControllerInput() && !hasSelectedThisFrame)
            {
                SelectFirstButton();
                if (showDebugLogs)
                {
                    Debug.Log("[ControllerNav] Re-selecting first button due to controller input");
                }
            }
        }
        
        hasSelectedThisFrame = false;
    }

    private bool IsAnyControllerInput()
    {
        // Check for any controller button or axis input (cross-platform)
        return !Mathf.Approximately(Input.GetAxis("Horizontal"), 0) ||
               !Mathf.Approximately(Input.GetAxis("Vertical"), 0) ||
               CrossPlatformInput.IsAnyButtonPressed();
    }

    private Selectable FindFirstInteractableButton()
    {
        // Find all selectables in this window
        Selectable[] selectables = GetComponentsInChildren<Selectable>();
        
        foreach (Selectable selectable in selectables)
        {
            if (selectable.interactable && selectable.gameObject.activeInHierarchy)
            {
                // Prefer buttons over other selectables
                if (selectable is Button)
                {
                    return selectable;
                }
            }
        }
        
        // If no button found, return first interactable selectable
        foreach (Selectable selectable in selectables)
        {
            if (selectable.interactable && selectable.gameObject.activeInHierarchy)
            {
                return selectable;
            }
        }
        
        return null;
    }

    /// <summary>
    /// Manually set which button should be selected first
    /// </summary>
    public void SetFirstSelected(Selectable selectable)
    {
        firstSelected = selectable;
    }

    private void OnDisable()
    {
        hasSelectedThisFrame = false;
    }
}
