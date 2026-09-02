using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Rear Mirror Toggle Controller
/// 
/// Handles input to toggle the rear-view mirror on/off.
/// 
/// Keyboard  : R
/// Controller: LB (Left Bumper)
///   - Xbox   : joystick button 4
///   - PS4/PS5: L1 (joystick button 4)
///   - Generic: joystick button 4
/// 
/// SETUP:
/// 1. Attach this script to any active GameObject in the Race scene.
/// 2. Assign the RearViewMirror reference in the Inspector,
///    OR it will be auto-found in the scene.
/// 3. (Optional) Assign the toggle button UI for on-screen feedback.
/// </summary>
public class RearMirrorToggle : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The RearViewMirror script to toggle. Auto-found if not assigned.")]
    [SerializeField] private RearViewMirror rearViewMirror;

    [Header("Input Settings")]
    [Tooltip("Keyboard key to toggle rear mirror")]
    [SerializeField] private KeyCode keyboardToggleKey = KeyCode.R;

    [Header("UI Feedback (Optional)")]
    [Tooltip("UI button indicator that shows mirror ON/OFF state (optional)")]
    [SerializeField] private GameObject mirrorOnIndicator;
    [SerializeField] private GameObject mirrorOffIndicator;

    // Controller button indices for LB/L1 on different controllers
    // Unity maps controller buttons as joystick buttons.
    // LB (Xbox) / L1 (PlayStation) = joystick button 4 (most common)
    // Some generic controllers may use button 6, so we check both.
    private static readonly KeyCode[] controllerLBKeys = new KeyCode[]
    {
        KeyCode.JoystickButton4,  // Xbox LB, PS4/PS5 L1, most generic
        KeyCode.JoystickButton6,  // Some generic controllers
    };

    private bool mirrorState = false;

    private void Start()
    {
        // Auto-find RearViewMirror if not assigned
        if (rearViewMirror == null)
        {
            rearViewMirror = FindObjectOfType<RearViewMirror>();
            if (rearViewMirror == null)
            {
                Debug.LogWarning("[RearMirrorToggle] No RearViewMirror found in scene. Please assign it in the Inspector.");
            }
        }

        // Sync initial state
        if (rearViewMirror != null)
        {
            mirrorState = rearViewMirror.IsMirrorEnabled();
            UpdateUI();
        }
    }

    private void Update()
    {
        if (rearViewMirror == null) return;

        // Keyboard toggle (R key)
        if (Input.GetKeyDown(keyboardToggleKey))
        {
            Toggle();
            return;
        }

        // Controller LB / L1 toggle (works across Xbox, PS4, PS5, generic controllers)
        foreach (KeyCode lbKey in controllerLBKeys)
        {
            if (Input.GetKeyDown(lbKey))
            {
                Toggle();
                return;
            }
        }
    }

    /// <summary>
    /// Flips the mirror on/off state.
    /// Can also be called directly from a UI Button's OnClick event.
    /// </summary>
    public void Toggle()
    {
        mirrorState = !mirrorState;
        rearViewMirror.ToggleMirror(mirrorState);
        UpdateUI();
        Debug.Log($"[RearMirrorToggle] Rear Mirror {(mirrorState ? "ON" : "OFF")}");
    }

    /// <summary>
    /// Set mirror state explicitly (for UI Toggle components).
    /// </summary>
    public void SetMirror(bool state)
    {
        mirrorState = state;
        rearViewMirror.ToggleMirror(mirrorState);
        UpdateUI();
    }

    private void UpdateUI()
    {
        if (mirrorOnIndicator != null)
            mirrorOnIndicator.SetActive(mirrorState);

        if (mirrorOffIndicator != null)
            mirrorOffIndicator.SetActive(!mirrorState);
    }
}
