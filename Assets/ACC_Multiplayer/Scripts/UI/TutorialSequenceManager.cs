using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Describes one step in the new-player tutorial pointer sequence.
/// </summary>
[Serializable]
public class TutorialPointerStep
{
    [Tooltip("Human-readable name shown in the Inspector (e.g. 'Play Button').")]
    public string stepName = "Step";

    [Tooltip("The button the pointer should sit on. When the player taps it, we advance to the next step.")]
    public Button targetButton;

    [Tooltip("The pointer Image GameObject (with GifAnimator) to show for this step.")]
    public GameObject pointerObject;

    [Tooltip("Offset from the button's world position. Positive Y = above the button.")]
    public Vector2 offsetFromButton = new Vector2(0f, 80f);

    [Tooltip("Unique PlayerPrefs key so each step is tracked independently.")]
    public string playerPrefKey = "Tutorial_Step0";
}

/// <summary>
/// Manages a sequence of animated tap-pointer tutorial steps for new players.
///
/// HOW TO USE
/// ──────────
/// 1. Place this GameObject in the Canvas and DISABLE it by default in the scene.
///    ChangeNickName will enable it automatically at the right moment.
/// 2. Set 'Steps' in the Inspector, one entry per button you want to highlight:
///      Step 0 → Play button
///      Step 1 → Select-Track button
///      Step 2 → Settings button
///      … etc.
/// 3. For each step:
///    a. Create a child Image GameObject in the Canvas, add GifAnimator, assign frames.
///    b. Assign that GameObject to pointerObject.
///    c. Assign the target Button.
///    d. Set a unique playerPrefKey (e.g. "Tutorial_Step0", "Tutorial_Step1", …).
///
/// The sequence resumes where it left off on subsequent launches (already-completed
/// steps are skipped). Once all steps are done, nothing is shown.
/// </summary>
public class TutorialSequenceManager : MonoBehaviour
{
    [Header("Pointer Steps (in order)")]
    public TutorialPointerStep[] steps;

    // ── internal state ──────────────────────────────────────────────────────
    private int _currentStepIndex = 0;
    // Buttons we temporarily disabled so only the pointed button works.
    private readonly List<Button> _disabledByTutorial = new List<Button>();
    
    /// <summary>
    /// Static property to check if tutorial is currently active.
    /// Other scripts can use this to disable their input during tutorial.
    /// </summary>
    public static bool IsTutorialActive { get; private set; } = false;

    // ────────────────────────────────────────────────────────────────────────

    private void Awake()
    {
        // ── KEY FIX ──────────────────────────────────────────────────────────
        // If this manager (or any of its pointer children) lives inside a Window
        // GameObject, it will be disabled when that Window closes (e.g. when the
        // player taps Play and the MainMenu window hides). We auto-reparent to the
        // root Canvas so this manager is NEVER turned off by window transitions.
        Window parentWindow = GetComponentInParent<Window>();
        if (parentWindow != null)
        {
            Canvas rootCanvas = null;
            foreach (var c in FindObjectsOfType<Canvas>())
            {
                if (c.isRootCanvas) { rootCanvas = c; break; }
            }
            if (rootCanvas != null)
            {
                transform.SetParent(rootCanvas.transform, true);
#if UNITY_EDITOR
                Debug.Log("[TutorialSequenceManager] Auto-moved to root Canvas to prevent being disabled by Window close.");
#endif
            }
        }
    }

    private void Start()
    {
        // Mark tutorial as active
        IsTutorialActive = true;
        
        // Hide all pointers initially.
        foreach (var step in steps)
            if (step.pointerObject != null)
                step.pointerObject.SetActive(false);

        // Find the first incomplete step and show it.
        // By the time Start() runs this manager has already been enabled by
        // ChangeNickName, so the nickname panel is guaranteed to be gone.
        _currentStepIndex = FindNextIncompleteStep(0);
        if (_currentStepIndex >= steps.Length)
        {
            // All done — write flag and disable immediately.
            IsTutorialActive = false;
            PlayerPrefs.SetInt("TutorialComplete", 1);
            PlayerPrefs.Save();
            gameObject.SetActive(false);
            return;
        }

        // Safety: if the nickname panel is still open when this manager starts
        // (e.g. the manager was not disabled in the scene), wait for it to close
        // before showing any pointer or disabling any buttons.
        if (ChangeNickName.IsPanelShowing)
        {
            ChangeNickName.OnPanelClosed += OnNicknamePanelClosed;
        }
        else
        {
            ShowStep(_currentStepIndex);
        }
    }

    private void OnNicknamePanelClosed()
    {
        ChangeNickName.OnPanelClosed -= OnNicknamePanelClosed;
        ShowStep(_currentStepIndex);
    }

    private void OnDestroy()
    {
        ChangeNickName.OnPanelClosed -= OnNicknamePanelClosed;
        // Mark tutorial as inactive when destroyed
        IsTutorialActive = false;
    }

    // ── Step display ─────────────────────────────────────────────────────────

    private void ShowStep(int index)
    {
        if (index >= steps.Length) return;

        TutorialPointerStep step = steps[index];
        if (step.targetButton == null || step.pointerObject == null)
        {
#if UNITY_EDITOR
            Debug.LogWarning($"[TutorialSequenceManager] Step '{step.stepName}' has a missing Button or PointerObject. Skipping.");
#endif
            AdvanceToNextStep(index);
            return;
        }

        // Position the pointer near the button.
        PositionPointer(step);
        step.pointerObject.SetActive(true);

        // Block all buttons except the target one.
        DisableOtherButtons(step.targetButton);

        // Listen for the tap, capturing index by value.
        int capturedIndex = index;
        UnityEngine.Events.UnityAction listener = null;
        listener = () => OnStepTapped(capturedIndex, listener);
        step.targetButton.onClick.AddListener(listener);
    }

    private void OnStepTapped(int index, UnityEngine.Events.UnityAction listener)
    {
        if (index >= steps.Length) return;

        TutorialPointerStep step = steps[index];

        // Mark complete.
        PlayerPrefs.SetInt(step.playerPrefKey, 1);
        PlayerPrefs.Save();

        // Hide pointer.
        if (step.pointerObject != null)
            step.pointerObject.SetActive(false);

        // Remove this specific listener.
        step.targetButton.onClick.RemoveListener(listener);

        // Restore all buttons before the next step / window opens.
        RestoreButtons();

        AdvanceToNextStep(index + 1);
    }

    private void AdvanceToNextStep(int fromIndex)
    {
        _currentStepIndex = FindNextIncompleteStep(fromIndex);
        if (_currentStepIndex < steps.Length)
        {
            StartCoroutine(ShowStepNextFrame(_currentStepIndex));
        }
        else
        {
            // All steps complete — write the global flag and shut down permanently.
            IsTutorialActive = false;
            PlayerPrefs.SetInt("TutorialComplete", 1);
            PlayerPrefs.Save();
            gameObject.SetActive(false);
        }
    }

    // Wait one frame so the next Window has time to open and activate its buttons
    // before we try to position and show the pointer on them.
    private System.Collections.IEnumerator ShowStepNextFrame(int index)
    {
        yield return null;
        ShowStep(index);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>Disables every interactable Button in the scene except <paramref name="keep"/>.</summary>
    private void DisableOtherButtons(Button keep)
    {
        _disabledByTutorial.Clear();
        // FindObjectsOfType with false = only currently active objects.
        foreach (var btn in FindObjectsOfType<Button>(false))
        {
            if (btn == keep) continue;
            if (!btn.interactable) continue; // already off — don't touch it
            btn.interactable = false;
            _disabledByTutorial.Add(btn);
        }
    }

    /// <summary>Re-enables every button that DisableOtherButtons turned off.</summary>
    private void RestoreButtons()
    {
        foreach (var btn in _disabledByTutorial)
            if (btn != null)
                btn.interactable = true;
        _disabledByTutorial.Clear();
    }

    private int FindNextIncompleteStep(int startFrom)
    {
        for (int i = startFrom; i < steps.Length; i++)
        {
            if (PlayerPrefs.GetInt(steps[i].playerPrefKey, 0) == 0)
                return i;
        }
        return steps.Length; // all done
    }

    private void PositionPointer(TutorialPointerStep step)
    {
        RectTransform buttonRect = step.targetButton.GetComponent<RectTransform>();
        RectTransform pointerRect = step.pointerObject.GetComponent<RectTransform>();
        if (buttonRect == null || pointerRect == null) return;

        // Match position, then apply offset.
        pointerRect.position = buttonRect.position;
        pointerRect.anchoredPosition += step.offsetFromButton;
    }

    // ── Editor helper: reset all steps (call from a test button or inspector context menu) ──
    [ContextMenu("Reset All Tutorial Steps (Dev Only)")]
    public void DevResetAllSteps()
    {
        foreach (var step in steps)
            PlayerPrefs.DeleteKey(step.playerPrefKey);
        PlayerPrefs.Save();
#if UNITY_EDITOR
        Debug.Log("[TutorialSequenceManager] All tutorial steps reset.");
#endif
    }
}
