using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Hover effect that changes two components: one to white, one to black
/// </summary>
public class DualColorHoverEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Component References")]
    [Tooltip("Components that will turn white on hover")]
    [SerializeField] private Graphic[] componentsToWhite = new Graphic[0]; // Can be Image, Text, RawImage, etc.
    
    [Tooltip("Components that will turn black on hover")]
    [SerializeField] private Graphic[] componentsToBlack = new Graphic[0]; // Can be Image, Text, RawImage, etc.

    [Header("Color Settings")]
    [SerializeField] private Color whiteColor = Color.white;
    [SerializeField] private Color blackColor = Color.black;
    [SerializeField] private bool smoothTransition = true;
    [SerializeField] private float transitionSpeed = 10f;

    private Color[] originalColorsWhite;
    private Color[] originalColorsBlack;
    private Color[] targetColorsWhite;
    private Color[] targetColorsBlack;
    private bool isHovering = false;
    private bool isInitialized = false;
    private bool isLocked = false; // When locked, pointer events are ignored
    private Selectable selectableComponent; // Reference to Button/Toggle/etc
    private FooterTab footerTab;

    private void Awake()
    {
        InitializeColors();
        
        // Try to get Selectable component (Button, Toggle, etc.)
        selectableComponent = GetComponent<Selectable>();
        footerTab = GetComponent<FooterTab>();
    }

    private void InitializeColors()
    {
        if (isInitialized) return;

        // Initialize arrays for colors that turn white
        originalColorsWhite = new Color[componentsToWhite.Length];
        targetColorsWhite = new Color[componentsToWhite.Length];
        for (int i = 0; i < componentsToWhite.Length; i++)
        {
            if (componentsToWhite[i] != null)
            {
                originalColorsWhite[i] = componentsToWhite[i].color;
                targetColorsWhite[i] = originalColorsWhite[i];
            }
        }

        // Initialize arrays for colors that turn black
        originalColorsBlack = new Color[componentsToBlack.Length];
        targetColorsBlack = new Color[componentsToBlack.Length];
        for (int i = 0; i < componentsToBlack.Length; i++)
        {
            if (componentsToBlack[i] != null)
            {
                originalColorsBlack[i] = componentsToBlack[i].color;
                targetColorsBlack[i] = originalColorsBlack[i];
            }
        }

        isInitialized = true;
    }

    private void Update()
    {
        if (footerTab != null && !footerTab.IsCurrentManagerTab() && isLocked)
        {
            ForceUnhover();
        }

        if (smoothTransition)
        {
            // Smoothly lerp all white components to target colors
            for (int i = 0; i < componentsToWhite.Length; i++)
            {
                if (componentsToWhite[i] != null)
                {
                    componentsToWhite[i].color = Color.Lerp(
                        componentsToWhite[i].color,
                        targetColorsWhite[i],
                        Time.deltaTime * transitionSpeed
                    );
                }
            }

            // Smoothly lerp all black components to target colors
            for (int i = 0; i < componentsToBlack.Length; i++)
            {
                if (componentsToBlack[i] != null)
                {
                    componentsToBlack[i].color = Color.Lerp(
                        componentsToBlack[i].color,
                        targetColorsBlack[i],
                        Time.deltaTime * transitionSpeed
                    );
                }
            }
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        // Check if locked or if button is not interactable
        if (isLocked || (selectableComponent != null && !selectableComponent.interactable))
        {
            return; // Ignore pointer events when locked or disabled
        }

        if (footerTab != null && !footerTab.IsCurrentManagerTab())
        {
            ForceUnhover();
            return;
        }
        
        InitializeColors();
        isHovering = true;

        if (smoothTransition)
        {
            // Set target colors for smooth transition
            for (int i = 0; i < targetColorsWhite.Length; i++)
            {
                targetColorsWhite[i] = whiteColor;
            }
            for (int i = 0; i < targetColorsBlack.Length; i++)
            {
                targetColorsBlack[i] = blackColor;
            }
        }
        else
        {
            // Instant color change
            for (int i = 0; i < componentsToWhite.Length; i++)
            {
                if (componentsToWhite[i] != null)
                {
                    componentsToWhite[i].color = whiteColor;
                }
            }

            for (int i = 0; i < componentsToBlack.Length; i++)
            {
                if (componentsToBlack[i] != null)
                {
                    componentsToBlack[i].color = blackColor;
                }
            }
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        // Check if locked or if button is not interactable
        if (isLocked || (selectableComponent != null && !selectableComponent.interactable))
        {
            return; // Ignore pointer events when locked or disabled
        }
        
        isHovering = false;

        if (smoothTransition)
        {
            // Set target colors back to original
            for (int i = 0; i < targetColorsWhite.Length; i++)
            {
                targetColorsWhite[i] = originalColorsWhite[i];
            }
            for (int i = 0; i < targetColorsBlack.Length; i++)
            {
                targetColorsBlack[i] = originalColorsBlack[i];
            }
        }
        else
        {
            // Instant color change back
            for (int i = 0; i < componentsToWhite.Length; i++)
            {
                if (componentsToWhite[i] != null)
                {
                    componentsToWhite[i].color = originalColorsWhite[i];
                }
            }

            for (int i = 0; i < componentsToBlack.Length; i++)
            {
                if (componentsToBlack[i] != null)
                {
                    componentsToBlack[i].color = originalColorsBlack[i];
                }
            }
        }
    }

    // Public methods to manually trigger hover effects
    public void ForceHover()
    {
        InitializeColors();
        isLocked = false; // Temporarily unlock to apply
        OnPointerEnter(null);
    }

    public void ForceUnhover()
    {
        InitializeColors();
        isLocked = false; // Temporarily unlock to apply
        OnPointerExit(null);
    }

    /// <summary>
    /// Lock the hover effect in its current state (pointer events ignored)
    /// </summary>
    public void LockState()
    {
        if (footerTab != null && !footerTab.IsCurrentManagerTab())
        {
            ForceUnhover();
            return;
        }

        isLocked = true;
    }

    /// <summary>
    /// Unlock the hover effect to respond to pointer events
    /// </summary>
    public void UnlockState()
    {
        isLocked = false;
    }

    // Get hover state
    public bool IsHovering()
    {
        return isHovering;
    }
}
