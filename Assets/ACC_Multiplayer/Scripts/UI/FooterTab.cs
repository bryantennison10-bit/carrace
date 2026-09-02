using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Individual footer tab behavior
/// Handles selection state and integrates with DualColorHoverEffect
/// </summary>
[RequireComponent(typeof(Button))]
public class FooterTab : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("References")]
    [Tooltip("Optional: Dual color hover effect component")]
    [SerializeField] private DualColorHoverEffect hoverEffect;

    [Header("Visual Settings")]
    [Tooltip("Optional: Image to highlight when selected")]
    [SerializeField] private Image selectionIndicator;
    
    [Tooltip("Optional: Scale effect when selected")]
    [SerializeField] private bool useScaleEffect = false;
    [SerializeField] private float selectedScale = 1.1f;
    [SerializeField] private float normalScale = 1f;
    [SerializeField] private float scaleTransitionSpeed = 10f;

    private Button button;
    private FooterTabManager tabManager;
    private int tabIndex;
    private bool isSelected = false;
    private bool isHovering = false;
    private bool isLocked = false;
    private Vector3 targetScale;

    private void Awake()
    {
        button = GetComponent<Button>();
        
        // Try to get DualColorHoverEffect if not assigned
        if (hoverEffect == null)
        {
            hoverEffect = GetComponent<DualColorHoverEffect>();
        }

        targetScale = transform.localScale;

        // Add button click listener
        if (button != null)
        {
            button.onClick.AddListener(OnTabClicked);
        }
    }

    private void Update()
    {
        // Smooth scale transition
        if (useScaleEffect)
        {
            transform.localScale = Vector3.Lerp(
                transform.localScale,
                targetScale,
                Time.deltaTime * scaleTransitionSpeed
            );
        }
    }

    /// <summary>
    /// Initialize the tab with manager reference
    /// </summary>
    public void Initialize(FooterTabManager manager, int index)
    {
        tabManager = manager;
        tabIndex = index;
    }

    /// <summary>
    /// Called when tab is clicked
    /// </summary>
    private void OnTabClicked()
    {
        if (isLocked)
        {
#if UNITY_EDITOR
            Debug.Log($"Tab {tabIndex} is locked and cannot be clicked.");
#endif
            if (tabManager != null) tabManager.ShowLockWarning(tabIndex);
            return;
        }

        if (tabManager != null)
        {
            tabManager.SelectTab(tabIndex);
        }
    }

    /// <summary>
    /// Select this tab
    /// </summary>
    public void Select()
    {
        isSelected = true;

        // Enable hover effect permanently when selected and lock it
        if (hoverEffect != null)
        {
            hoverEffect.ForceHover();
            hoverEffect.LockState(); // Lock to prevent pointer events from changing it
        }

        // Show selection indicator
        if (selectionIndicator != null)
        {
            selectionIndicator.enabled = true;
        }

        // Scale effect
        if (useScaleEffect)
        {
            targetScale = Vector3.one * selectedScale;
        }
    }

    /// <summary>
    /// Deselect this tab
    /// </summary>
    public void Deselect(bool forceUnhover = false)
    {
        isSelected = false;

        // Unlock and disable hover effect when deselected
        if (hoverEffect != null)
        {
            hoverEffect.UnlockState(); // Unlock to allow normal hover behavior
            if (forceUnhover)
            {
                isHovering = false;
                hoverEffect.ForceUnhover();
            }
            else if (!isHovering)
            {
                hoverEffect.ForceUnhover();
            }
        }

        // Hide selection indicator
        if (selectionIndicator != null)
        {
            selectionIndicator.enabled = false;
        }

        // Scale effect
        if (useScaleEffect)
        {
            targetScale = Vector3.one * normalScale;
        }
    }

    /// <summary>
    /// Pointer enter handler
    /// </summary>
    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovering = true;

        // Don't show hover effect if tab is locked
        if (isLocked)
        {
            return;
        }

        // If not selected, show hover effect
        if (!isSelected && hoverEffect != null)
        {
            hoverEffect.ForceHover();
        }
    }

    /// <summary>
    /// Pointer exit handler
    /// </summary>
    public void OnPointerExit(PointerEventData eventData)
    {
        isHovering = false;

        // If not selected, hide hover effect (with a small delay to avoid click interference)
        if (!isSelected && hoverEffect != null)
        {
            StartCoroutine(DelayedUnhover());
        }
    }

    private System.Collections.IEnumerator DelayedUnhover()
    {
        yield return new WaitForEndOfFrame();
        
        // Double-check we're still not selected after the frame
        if (!isSelected && !isHovering && hoverEffect != null)
        {
            hoverEffect.ForceUnhover();
        }
    }

    /// <summary>
    /// Check if this tab is currently selected
    /// </summary>
    public bool IsSelected()
    {
        return isSelected;
    }

    public bool IsCurrentManagerTab()
    {
        return tabManager != null && tabManager.GetCurrentTab() == this;
    }
    
    /// <summary>
    /// Set the locked state of this tab
    /// </summary>
    public void SetLocked(bool locked)
    {
        isLocked = locked;

        // Keep button interactable even when locked so OnTabClicked fires
        // and we can show the lock warning panel. Visual lock state is handled
        // by the lock icon / logo alpha set in FooterTabManager.
        if (button != null)
            button.interactable = true;

        // If locked, force unhover
        if (locked && hoverEffect != null)
            hoverEffect.ForceUnhover();
    }
    
    /// <summary>
    /// Check if this tab is locked
    /// </summary>
    public bool IsLocked()
    {
        return isLocked;
    }
}
