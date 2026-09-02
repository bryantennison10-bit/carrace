using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Changes the color of a UI element or sprite when hovering over it.
/// Works with Image, RawImage, SpriteRenderer, or Text components.
/// </summary>
public class HoverColorChanger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Color Settings")]
    [Tooltip("Color when not hovering")]
    [SerializeField] private Color normalColor = Color.white;
    
    [Tooltip("Color when hovering")]
    [SerializeField] private Color hoverColor = Color.yellow;
    
    [Header("Transition Settings")]
    [Tooltip("Speed of color transition (0 = instant)")]
    [SerializeField] private float transitionSpeed = 10f;
    
    [Tooltip("Use smooth color transition")]
    [SerializeField] private bool useSmoothTransition = true;

    [Header("Component Detection")]
    [Tooltip("If checked, will try to find component automatically")]
    [SerializeField] private bool autoDetectComponent = true;
    
    [Tooltip("Target component to change color (leave empty for auto-detect)")]
    [SerializeField] private Component targetComponent;

    private Image image;
    private RawImage rawImage;
    private SpriteRenderer spriteRenderer;
    private Text text;
    private TextMesh textMesh;
    
    private Color currentTargetColor;
    private bool isHovering = false;
    private Selectable selectableComponent; // Reference to Button/Toggle/etc

    void Start()
    {
        if (autoDetectComponent || targetComponent == null)
        {
            DetectComponent();
        }
        else
        {
            AssignComponent(targetComponent);
        }
        
        // Try to get Selectable component (Button, Toggle, etc.)
        selectableComponent = GetComponent<Selectable>();

        // Set initial color
        currentTargetColor = normalColor;
        ApplyColor(normalColor);
    }

    void Update()
    {
        if (useSmoothTransition && transitionSpeed > 0)
        {
            Color currentColor = GetCurrentColor();
            if (currentColor != currentTargetColor)
            {
                Color newColor = Color.Lerp(currentColor, currentTargetColor, Time.deltaTime * transitionSpeed);
                ApplyColor(newColor);
            }
        }
    }

    /// <summary>
    /// Automatically detects which component to use for color changes
    /// </summary>
    private void DetectComponent()
    {
        image = GetComponent<Image>();
        if (image != null) return;

        rawImage = GetComponent<RawImage>();
        if (rawImage != null) return;

        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) return;

        text = GetComponent<Text>();
        if (text != null) return;

        textMesh = GetComponent<TextMesh>();
        if (textMesh != null) return;

#if UNITY_EDITOR
        Debug.LogWarning($"HoverColorChanger on {gameObject.name}: No compatible component found (Image, RawImage, SpriteRenderer, Text, or TextMesh)");
#endif
    }

    /// <summary>
    /// Assigns a specific component to change color
    /// </summary>
    private void AssignComponent(Component component)
    {
        if (component is Image)
            image = component as Image;
        else if (component is RawImage)
            rawImage = component as RawImage;
        else if (component is SpriteRenderer)
            spriteRenderer = component as SpriteRenderer;
        else if (component is Text)
            text = component as Text;
        else if (component is TextMesh)
            textMesh = component as TextMesh;
#if UNITY_EDITOR
        else
            Debug.LogWarning($"HoverColorChanger: Component type {component.GetType()} is not supported");
#endif
    }

    /// <summary>
    /// Gets the current color of the component
    /// </summary>
    private Color GetCurrentColor()
    {
        if (image != null) return image.color;
        if (rawImage != null) return rawImage.color;
        if (spriteRenderer != null) return spriteRenderer.color;
        if (text != null) return text.color;
        if (textMesh != null) return textMesh.color;
        return Color.white;
    }

    /// <summary>
    /// Applies color to the detected component
    /// </summary>
    private void ApplyColor(Color color)
    {
        if (image != null)
            image.color = color;
        else if (rawImage != null)
            rawImage.color = color;
        else if (spriteRenderer != null)
            spriteRenderer.color = color;
        else if (text != null)
            text.color = color;
        else if (textMesh != null)
            textMesh.color = color;
    }

    /// <summary>
    /// Called when the pointer enters the object
    /// </summary>
    public void OnPointerEnter(PointerEventData eventData)
    {
        // Don't apply hover effect if button is not interactable
        if (selectableComponent != null && !selectableComponent.interactable)
        {
            return;
        }
        
        isHovering = true;
        currentTargetColor = hoverColor;
        
        if (!useSmoothTransition || transitionSpeed <= 0)
        {
            ApplyColor(hoverColor);
        }
    }

    /// <summary>
    /// Called when the pointer exits the object
    /// </summary>
    public void OnPointerExit(PointerEventData eventData)
    {
        // Don't apply hover effect if button is not interactable
        if (selectableComponent != null && !selectableComponent.interactable)
        {
            return;
        }
        
        isHovering = false;
        currentTargetColor = normalColor;
        
        if (!useSmoothTransition || transitionSpeed <= 0)
        {
            ApplyColor(normalColor);
        }
    }

    /// <summary>
    /// Sets the normal color (can be called from code)
    /// </summary>
    public void SetNormalColor(Color color)
    {
        normalColor = color;
        if (!isHovering)
        {
            currentTargetColor = normalColor;
            if (!useSmoothTransition)
            {
                ApplyColor(normalColor);
            }
        }
    }

    /// <summary>
    /// Sets the hover color (can be called from code)
    /// </summary>
    public void SetHoverColor(Color color)
    {
        hoverColor = color;
        if (isHovering)
        {
            currentTargetColor = hoverColor;
            if (!useSmoothTransition)
            {
                ApplyColor(hoverColor);
            }
        }
    }

    /// <summary>
    /// Forces the component to refresh (useful if component changes at runtime)
    /// </summary>
    public void RefreshComponent()
    {
        DetectComponent();
    }

    #if UNITY_EDITOR
    /// <summary>
    /// Editor helper to set normal color to current color
    /// </summary>
    [ContextMenu("Set Normal Color to Current")]
    private void SetNormalColorToCurrent()
    {
        if (Application.isPlaying) return;
        
        DetectComponent();
        normalColor = GetCurrentColor();
        Debug.Log($"Normal color set to {normalColor}");
    }
    #endif
}
