using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>
/// SUPER SIMPLE - Auto-hides ALL UI at runtime with one button press
/// Just attach to any GameObject and press H key!
/// </summary>
public class SimpleUIToggle : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private KeyCode toggleKey = KeyCode.H;
    [SerializeField] private float fadeSpeed = 10f;
    
    [Header("Optional Eye Button (Leave empty if not needed)")]
    [SerializeField] private Button eyeButton;
    [SerializeField] private Image eyeIcon;
    [SerializeField] private Sprite eyeOpenSprite;
    [SerializeField] private Sprite eyeClosedSprite;
    
    private bool uiVisible = true;
    private List<CanvasGroup> allUI = new List<CanvasGroup>();
    private CanvasGroup eyeButtonGroup;

    void Start()
    {
        // Find ALL UI automatically
        #if UNITY_EDITOR
        Debug.Log("🔍 Finding ALL UI elements...");
        #endif
        
        // Get eye button's CanvasGroup first
        if (eyeButton != null)
        {
            eyeButton.onClick.AddListener(Toggle);
            eyeButtonGroup = eyeButton.GetComponentInParent<CanvasGroup>();
            if (eyeButtonGroup == null)
            {
                eyeButtonGroup = eyeButton.gameObject.AddComponent<CanvasGroup>();
            }
        }
        
        // Find ALL Canvas in scene
        Canvas[] canvases = FindObjectsOfType<Canvas>(true);
        #if UNITY_EDITOR
        Debug.Log($"Found {canvases.Length} Canvas objects");
        #endif
        
        foreach (Canvas c in canvases)
        {
            // Skip eye button's canvas
            if (eyeButton != null && c.transform.IsChildOf(eyeButton.transform.root))
            {
                #if UNITY_EDITOR
                Debug.Log($"⏭️ Skipping: {c.name} (eye button canvas)");
                #endif
                continue;
            }
            
            // Add CanvasGroup
            CanvasGroup cg = c.GetComponent<CanvasGroup>();
            if (cg == null)
            {
                cg = c.gameObject.AddComponent<CanvasGroup>();
            }
            
            allUI.Add(cg);
            #if UNITY_EDITOR
            Debug.Log($"✅ Will hide: {c.name}");
            #endif
        }
        
        #if UNITY_EDITOR
        Debug.Log($"🎯 Total UI elements: {allUI.Count}");
        #endif
        #if UNITY_EDITOR
        Debug.Log($"Press '{toggleKey}' to hide ALL UI!");
        #endif
    }

    void Update()
    {
        // Toggle on key press — skip if player is typing in chat
        if (Input.GetKeyDown(toggleKey) && !DriveZoneChatBootstrap.IsTypingInChat)
        {
            Toggle();
        }
        
        // Smooth fade
        float target = uiVisible ? 1f : 0f;
        foreach (CanvasGroup cg in allUI)
        {
            if (cg != null)
            {
                cg.alpha = Mathf.Lerp(cg.alpha, target, Time.deltaTime * fadeSpeed);
                cg.interactable = uiVisible;
                cg.blocksRaycasts = uiVisible;
            }
        }
        
        // Keep eye button visible
        if (eyeButtonGroup != null)
        {
            eyeButtonGroup.alpha = 1f;
            eyeButtonGroup.interactable = true;
            eyeButtonGroup.blocksRaycasts = true;
        }
    }

    public void Toggle()
    {
        uiVisible = !uiVisible;
        #if UNITY_EDITOR
        Debug.Log($"🎮 UI {(uiVisible ? "VISIBLE" : "HIDDEN")}");
        #endif
        
        // Update eye icon
        if (eyeIcon != null)
        {
            if (uiVisible && eyeOpenSprite != null)
                eyeIcon.sprite = eyeOpenSprite;
            else if (!uiVisible && eyeClosedSprite != null)
                eyeIcon.sprite = eyeClosedSprite;
        }
    }
}
